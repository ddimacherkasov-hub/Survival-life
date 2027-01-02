using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ближний бой в слот экипировки: бита с гвоздями, топор, бензопила, острога, катана. Собирается вместе со стволами
    /// (Survival Life → Weapons → Build Weapons). Числа есть и в таблице Docs/02_Design/Balance.md, раздел «Оружие».
    /// </summary>
    public static partial class MeleeMenu
    {
        private const string Folder = "Assets/_Project/Data/Items/";

        internal class Tool
        {
            public string Id;
            public string DevName;
            public ItemRarity Rarity;
            public Action<MeleeWeaponData> Setup;
        }

        [NoAutoStaticsCleanup]
        internal static readonly Tool[] Tools =
        {
            new Tool
            {
                Id = "bat_nails", DevName = "Бита с гвоздями", Rarity = ItemRarity.Uncommon,
                Setup = m =>
                {
                    Hit(m, 44f, 1.95f, 130f, 3, 0.9f, 3f);
                    Time(m, 0.24f, 0.55f, 0.8f);
                    m.hitSound = "nails_hit";
                    m.backPosition = new Vector3(0.12f, 0.1f, -0.23f);
                    m.backRotation = new Vector3(5f, 0f, 150f);
                },
            },
            new Tool
            {
                Id = "fire_axe", DevName = "Пожарный топор", Rarity = ItemRarity.Rare,
                Setup = m =>
                {
                    Hit(m, 90f, 2.2f, 170f, 6, 1.2f, 5f);
                    Time(m, 0.42f, 0.86f, 1.35f);
                    m.swing = MeleeSwing.Chop;
                    m.handGap = 0.13f;
                    m.swingSound = "axe_swing";
                    m.swingPeak = 0.2f;
                    m.hitSound = "axe_hit";
                    // Лезвием вбок, головой над плечом
                    m.backPosition = new Vector3(0.14f, -0.28f, -0.2f);
                    m.backRotation = Quaternion.LookRotation(new Vector3(-0.93f, -0.36f, 0f), new Vector3(-0.36f, 0.93f, 0f)).eulerAngles;
                },
            },
            new Tool
            {
                Id = "chainsaw", DevName = "Бензопила", Rarity = ItemRarity.Epic,
                Setup = m =>
                {
                    m.kind = MeleeKind.Saw;
                    Hit(m, 36f, 2.2f, 80f, 3, 0.15f, 24f);
                    Time(m, 0f, 0.2f, 0.2f);
                    m.fuelSeconds = 6f;
                    m.bossDamage = 0.5f;
                    m.moveSpeed = 0.8f;
                    m.hitSound = "saw_hit"; // мотор — SawSound
                    // Плашмя на спине, шиной вверх и влево
                    m.backPosition = new Vector3(0.12f, -0.22f, -0.25f);
                    m.backRotation = Quaternion.LookRotation(new Vector3(-0.42f, 0.9f, 0f), new Vector3(0.9f, 0.42f, 0f)).eulerAngles;
                },
            },
            // Награда за боссов Затопленного города: рецепта и лута нет, второй уровень делает Нора
            new Tool
            {
                Id = "harpoon", DevName = "Острога", Rarity = ItemRarity.Epic,
                Setup = m => Harpoon(m, 75f, 0f),
            },
            new Tool
            {
                Id = "harpoon_2", DevName = "Острога, ур. 2", Rarity = ItemRarity.Legendary,
                Setup = m => Harpoon(m, 85f, 0.5f),
            },
            // Подарок по коду (Survival Life → Promo Codes): рецепта, лута и торговца для неё нет нарочно
            new Tool
            {
                Id = "katana", DevName = "Катана", Rarity = ItemRarity.Legendary,
                Setup = m =>
                {
                    Hit(m, 46f, 2.15f, 140f, 3, 0.3f, 2f);
                    Time(m, 0.17f, 0.42f, 0.5f);
                    m.swing = MeleeSwing.Slash;
                    m.bleedDps = 12f;
                    m.bleedTime = 4f;
                    m.bossDamage = 0.6f;
                    m.swingSound = "slash_swing";
                    m.swingPeak = 0.075f;
                    m.hitSound = "slash_hit";
                    m.sheath = ArsenalMenu.Prefab("katana_sheath");
                    m.lowHand = -0.145f;
                    m.maxHandGap = 0.17f;
                    // Рукоять над правым плечом, изгиб от спины
                    m.backPosition = new Vector3(0.2f, 0.29f, -0.2f);
                    m.backRotation = Quaternion.LookRotation(new Vector3(0.82f, -0.57f, 0f), new Vector3(-0.57f, -0.82f, 0f)).eulerAngles;
                },
            },
        };

        private static void Harpoon(MeleeWeaponData m, float damage, float stun)
        {
            Hit(m, damage, 3.2f, 40f, 4, 0.6f, 4f);
            Time(m, 0.27f, 0.68f, 1f);
            m.swing = MeleeSwing.Thrust;
            m.lineWidth = 0.7f;
            m.pierce = 0.5f;
            m.stunTime = stun;
            m.bossDamage = 0.8f; // достаёт издалека, иначе босс не успевает ответить
            m.swingSound = "slash_swing";
            m.swingPeak = 0.075f;
            m.hitSound = "slash_hit";
            // Наискось за спиной, остриём над правым плечом
            m.backPosition = new Vector3(-0.3f, -0.56f, -0.21f);
            m.backRotation = Quaternion.LookRotation(new Vector3(0.92f, -0.39f, 0f), new Vector3(0.39f, 0.92f, 0f)).eulerAngles;
        }

        private static void Hit(MeleeWeaponData m, float damage, float reach, float arc, int targets, float push, float noise)
        {
            m.damage = damage;
            m.reach = reach;
            m.arc = arc;
            m.maxTargets = targets;
            m.push = push;
            m.noiseRadius = noise;
        }

        private static void Time(MeleeWeaponData m, float hit, float swing, float cooldown)
        {
            m.hitTime = hit;
            m.swingTime = swing;
            m.cooldown = cooldown;
        }

        internal static void Build(Dictionary<string, ItemData> items)
        {
            foreach (Tool tool in Tools)
            {
                string path = Folder + "ME_" + ItemsMenu.ToPascal(tool.Id) + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<MeleeWeaponData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<MeleeWeaponData>();
                    tool.Setup(data);
                    data.model = ArsenalMenu.Prefab(tool.Id);
                    AssetDatabase.CreateAsset(data, path);
                }
                ItemData item = items[tool.Id];
                item.melee = data;
                item.equipSlot = EquipmentSlot.Melee;
                item.rarity = tool.Rarity;
                EditorUtility.SetDirty(item);
            }
        }
    }
}
