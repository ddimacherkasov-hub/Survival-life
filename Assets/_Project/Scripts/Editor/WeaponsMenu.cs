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
        }

        [NoAutoStaticsCleanup] internal static readonly Gun[] Guns =
        {
            new Gun { Id = "pistol", DevName = "Пистолет", Levels = 1, Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "shotgun", DevName = "Дробовик", Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Grip, AttachmentSlot.Magazine } },
            new Gun { Id = "uzi_dual", DevName = "Два УЗИ", Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "rifle", DevName = "Винтовка", Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Magazine } },
            new Gun { Id = "assault_rifle", DevName = "Автомат", Slots = new[] { AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Grip, AttachmentSlot.Magazine } },
        };

        internal static string LevelId(string id, int level) => level == 1 ? id : id + "_" + level;

        [MenuItem("Survival Life/Weapons/Build Weapons")]
        public static void BuildWeapons()
        {
            ItemsMenu.CreateDefaultItems();
            Dictionary<string, ItemData> items = AssetDatabase.FindAssets("t:ItemData", new[] { Folder.TrimEnd('/') })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(item => item.id);
            foreach (Gun gun in Guns)
            {
                string basePath = Folder + "W_" + ItemsMenu.ToPascal(gun.Id) + ".asset";
                var first = AssetDatabase.LoadAssetAtPath<WeaponData>(basePath);
                if (first == null)
                {
                    Debug.LogWarning("[Weapons] Нет " + basePath);
                    continue;
                }
                first.family = gun.Id;
                first.level = 1;
                first.attachmentSlots = gun.Slots;
                EditorUtility.SetDirty(first);
                for (int level = 1; level <= gun.Levels; level++)
                {
                    ItemData item = items[LevelId(gun.Id, level)];
                    item.weapon = level == 1 ? first : BuildLevel(first, item, level);
                    item.rarity = gun.Rarity + level - 1;
                    EditorUtility.SetDirty(item);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Weapons] Готово: стволов " + Guns.Length + ".");
        }

        private static WeaponData BuildLevel(WeaponData first, ItemData item, int level)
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
            EditorUtility.SetDirty(data);
            return data;
        }

        private static float Round(float value) => (float)Math.Round(value, 2);
    }
}
