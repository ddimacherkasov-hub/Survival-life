using System;
using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Оружие героя: редкость, уровни из Мастерской и места под обвесы. Меню Survival Life → Weapons → Build Weapons.
    /// Ассет первого уровня (W_Shotgun) настраивается руками и не перезаписывается; уровни 2 и 3 (W_Shotgun2, W_Shotgun3)
    /// каждый раз считаются из него заново. Поменял числа ствола — запусти меню.
    /// </summary>
    public static partial class WeaponsMenu
    {
        private const string Folder = "Assets/_Project/Data/Items/";

        // Что даёт каждый уровень (числа — Docs/02_Design/Balance.md, «Оружие по уровням»)
        [NoAutoStaticsCleanup] private static readonly float[] LevelDamage = { 1f, 1.08f, 1.15f };
        [NoAutoStaticsCleanup] private static readonly float[] LevelReload = { 1f, 0.93f, 0.87f };
        [NoAutoStaticsCleanup] private static readonly float[] LevelSpread = { 1f, 0.92f, 0.85f };

        internal class Gun
        {
            public string Id;
            public string DevName;
            /// <summary>Редкость первого уровня; каждый следующий — на ступень выше.</summary>
            public ItemRarity Rarity;
            public int Levels = 3;
            public AttachmentSlot[] Slots = new AttachmentSlot[0];
            /// <summary>Патронов с увеличенным и быстросъёмным магазином (обвесы).</summary>
            public int Extended;
            public int Quick;
            /// <summary>Числа первого уровня: только для стволов, которых ещё нет в Data/Items.</summary>
            public Action<WeaponData> Setup;
            /// <summary>Чьи вспышка и гильзы.</summary>
            public string EffectsOf;
            public string Ammo;
            public string[] AltAmmo = new string[0];
            /// <summary>Чем ещё лучше второй уровень, кроме общих прибавок (LevelDamage и остальных).</summary>
            public Action<WeaponData> Better;
        }

        [NoAutoStaticsCleanup] internal static readonly Gun[] Guns =
        {
            new Gun { Id = "pistol", DevName = "Пистолет", Levels = 1, Quick = 18, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "shotgun", DevName = "Дробовик", Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Grip } }, // патроны в трубке под стволом: магазинов нет
            new Gun { Id = "uzi_dual", DevName = "Два УЗИ", Extended = 96, Quick = 120, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "rifle", DevName = "Винтовка", Extended = 8, Quick = 10, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "assault_rifle", DevName = "Автомат", Extended = 45, Quick = 60, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Grip, AttachmentSlot.Magazine } },
            new Gun
            {
                Id = "compact_smg", DevName = "ПП «Оса»", Rarity = ItemRarity.Uncommon, EffectsOf = "UziDual", Ammo = "ammo_pistol", AltAmmo = new[] { "ammo_pistol_ap" },
                Extended = 75, Quick = 90, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine },
                Setup = w => Numbers(w, 12f, 13f, 50, 2.1f, 6f, 16f, 45f, 16f, 0.06f),
            },
            new Gun
            {
                Id = "battle_rifle", DevName = "Штурмовая винтовка «Шрам»", Rarity = ItemRarity.Rare, EffectsOf = "AssaultRifle", Ammo = "ammo_rifle", AltAmmo = new[] { "ammo_rifle_ap", "ammo_rifle_inc" },
                Extended = 35, Quick = 45, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Grip, AttachmentSlot.Magazine },
                Setup = w => Numbers(w, 36f, 5f, 20, 2.3f, 2.5f, 26f, 60f, 28f, 0.12f),
            },
            new Gun
            {
                Id = "combat_shotgun", DevName = "Боевой дробовик «Кочерга»", Rarity = ItemRarity.Rare, EffectsOf = "Shotgun", Ammo = "ammo_shotgun", AltAmmo = new[] { "ammo_shotgun_inc" },
                Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Grip }, // тоже заряжается в трубку
                Setup = w => { Numbers(w, 13f, 2f, 8, 2.9f, 18f, 12f, 35f, 26f, 0.04f); w.pelletsPerShot = 8; w.legshotChance = 0.08f; },
            },
            new Gun
            {
                // Награда за задания завода: обвесов нет, в Мастерской не делают, улучшает один раз Нора
                Id = "arc_shotgun", DevName = "Дробовик «Разряд»", Rarity = ItemRarity.Legendary, Levels = 2, EffectsOf = "Shotgun", Ammo = "ammo_shotgun",
                Slots = new AttachmentSlot[0],
                Setup = w =>
                {
                    Numbers(w, 14f, 1.6f, 6, 2.8f, 17f, 12f, 38f, 26f, 0.04f);
                    w.pelletsPerShot = 8;
                    w.legshotChance = 0.08f;
                    w.arc = new WeaponData.ArcSettings { targets = 3, share = 0.35f, fullTargets = 6 };
                },
                Better = w => { w.arc.targets = 4; w.arc.chargeShots = 3; w.arc.fullTargets = 8; },
            },
            new Gun
            {
                // Награда за Седьмого: обвесов нет, в Мастерской не делают, улучшает один раз Нора
                Id = "nail_rifle", DevName = "Рельсовая винтовка «Гвоздь»", Rarity = ItemRarity.Legendary, Levels = 2, EffectsOf = "Rifle", Ammo = "ammo_rifle",
                Slots = new AttachmentSlot[0],
                Setup = w =>
                {
                    Numbers(w, 280f, 0.75f, 4, 3f, 0f, 32f, 60f, 34f, 0.12f);
                    w.automatic = true; // спуск держат: копится заряд
                    w.headshotMultiplier = 1.5f;
                    w.legshotChance = 0f;
                    w.rail = new WeaponData.RailSettings { chargeTime = 0.95f };
                    w.shellEffect = null;
                },
                Better = w => { w.rail.chargeTime = 0.7f; w.magazineSize = 5; },
            },
            new Gun
            {
                Id = "grenade_launcher", DevName = "Гранатомёт", Rarity = ItemRarity.Epic, Levels = 2, EffectsOf = "Shotgun", Ammo = "ammo_grenade",
                Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Grip }, // в барабан больше четырёх снарядов не лезет
                Setup = w =>
                {
                    Numbers(w, 150f, 0.9f, 4, 3.6f, 3f, 18f, 22f, 30f, 0f);
                    w.legshotChance = 0f;
                    w.blastRadius = 3.5f;
                    w.projectile = AssetDatabase.LoadAssetAtPath<ThrownProjectile>(ArsenalMenu.ShellPath);
                    w.shellEffect = null; // гильзы остаются в барабане
                },
            },
        };

        private static void Numbers(WeaponData w, float damage, float rate, int magazine, float reload, float spread, float range, float speed, float noise, float headshot)
        {
            w.damage = damage;
            w.fireRate = rate;
            w.magazineSize = magazine;
            w.reloadTime = reload;
            w.spreadAngle = spread;
            w.range = range;
            w.bulletSpeed = speed;
            w.noiseRadius = noise;
            w.headshotChance = headshot;
        }

        internal static string LevelId(string id, int level) => level == 1 ? id : id + "_" + level;

        [MenuItem("Survival Life/Weapons/Build Weapons")]
        public static void BuildWeapons()
        {
            ItemsMenu.CreateDefaultItems();
            ArsenalMenu.BuildModels();
            Dictionary<string, ItemData> items = AssetDatabase.FindAssets("t:ItemData", new[] { Folder.TrimEnd('/') })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(item => item.id);
            foreach (Gun gun in Guns)
            {
                string basePath = Folder + "W_" + ItemsMenu.ToPascal(gun.Id) + ".asset";
                var first = AssetDatabase.LoadAssetAtPath<WeaponData>(basePath);
                if (first == null && gun.Setup != null)
                {
                    first = CreateFirst(gun, basePath, items);
                }
                if (first == null)
                {
                    Debug.LogWarning("[Weapons] Нет " + basePath);
                    continue;
                }
                first.family = gun.Id;
                first.level = 1;
                first.attachmentSlots = gun.Slots;
                first.extendedMagazine = gun.Extended;
                first.quickMagazine = gun.Quick;
                EditorUtility.SetDirty(first);
                for (int level = 1; level <= gun.Levels; level++)
                {
                    ItemData item = items[LevelId(gun.Id, level)];
                    item.weapon = level == 1 ? first : BuildLevel(first, item, level, gun.Better);
                    item.rarity = (ItemRarity)Mathf.Min((int)gun.Rarity + level - 1, (int)ItemRarity.Legendary);
                    EditorUtility.SetDirty(item);
                }
            }
            MeleeMenu.Build(items);
            AttachmentsMenu.Build(items);
            AssetDatabase.SaveAssets();
            Debug.Log("[Weapons] Готово: стволов " + Guns.Length + ", ближнего боя " + MeleeMenu.Tools.Length + ".");
        }

        private static WeaponData CreateFirst(Gun gun, string path, Dictionary<string, ItemData> items)
        {
            var data = ScriptableObject.CreateInstance<WeaponData>();
            var donor = AssetDatabase.LoadAssetAtPath<WeaponData>(Folder + "W_" + gun.EffectsOf + ".asset");
            data.nameKey = "item." + gun.Id + ".name";
            data.muzzleEffect = donor.muzzleEffect;
            data.shellEffect = donor.shellEffect;
            data.gripPosition = Vector3.zero;
            data.ammoItem = items[gun.Ammo];
            data.altAmmoItems = gun.AltAmmo.Select(id => items[id]).ToList();
            data.model = ArsenalMenu.Prefab(gun.Id);
            gun.Setup(data);
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static WeaponData BuildLevel(WeaponData first, ItemData item, int level, Action<WeaponData> better)
        {
            string path = Folder + "W_" + ItemsMenu.ToPascal(item.id) + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, path);
            }
            string assetName = data.name;
            EditorUtility.CopySerialized(first, data);
            data.name = assetName;
            data.level = level;
            data.nameKey = item.nameKey;
            data.damage = Round(first.damage * LevelDamage[level - 1]);
            data.reloadTime = Round(first.reloadTime * LevelReload[level - 1]);
            data.spreadAngle = Round(first.spreadAngle * LevelSpread[level - 1]);
            better?.Invoke(data);
            EditorUtility.SetDirty(data);
            return data;
        }

        private static float Round(float value) => (float)Math.Round(value, 2);
    }
}
