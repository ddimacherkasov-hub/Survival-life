using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Меню для предметов:
    /// Survival Life → Create Default Items — создаёт НЕДОСТАЮЩИЕ предметы стартового набора
    /// (уже существующие не трогает — их значения можно спокойно менять в Inspector);
    /// Survival Life → Refresh Item Database — собирает все предметы проекта в ItemDatabase.
    /// </summary>
    public static class ItemsMenu
    {
        private const string ItemsFolder = "Assets/_Project/Data/Items";
        private const string DatabasePath = ItemsFolder + "/ItemDatabase.asset";

        private struct ItemSpec
        {
            public string Id;
            public string DevName;
            public ItemCategory Category;
            public int MaxStack;
            public float LootWeight;
            public float Heal;
            public Color Color;

            public ItemSpec(string id, string devName, ItemCategory category, int maxStack,
                float lootWeight, float heal, Color color)
            {
                Id = id;
                DevName = devName;
                Category = category;
                MaxStack = maxStack;
                LootWeight = lootWeight;
                Heal = heal;
                Color = color;
            }
        }

        // Стартовый набор по Docs/02_Design/Economy_and_Progression.md
        private static ItemSpec[] DefaultItems()
        {
            return new[]
            {
                new ItemSpec("ammo_pistol", "Патроны 9 мм", ItemCategory.Ammo, 60, 0.8f, 0f, new Color(0.95f, 0.80f, 0.20f)),
                new ItemSpec("medkit", "Аптечка", ItemCategory.Medical, 3, 0.15f, 50f, new Color(0.90f, 0.25f, 0.25f)),
                new ItemSpec("bandage", "Бинт", ItemCategory.Medical, 5, 0.45f, 15f, new Color(0.95f, 0.95f, 0.90f)),
                new ItemSpec("food_can", "Консервы", ItemCategory.Food, 10, 0.5f, 5f, new Color(0.75f, 0.55f, 0.35f)),
                new ItemSpec("water", "Вода", ItemCategory.Food, 10, 0.5f, 0f, new Color(0.35f, 0.65f, 0.95f)),
                new ItemSpec("wood", "Дерево", ItemCategory.Resource, 20, 0.9f, 0f, new Color(0.55f, 0.38f, 0.22f)),
                new ItemSpec("metal", "Металл", ItemCategory.Resource, 20, 0.6f, 0f, new Color(0.60f, 0.63f, 0.68f)),
                new ItemSpec("cloth", "Ткань", ItemCategory.Resource, 20, 0.6f, 0f, new Color(0.80f, 0.70f, 0.85f)),
                new ItemSpec("fuel", "Топливо", ItemCategory.Resource, 10, 0.25f, 0f, new Color(0.25f, 0.45f, 0.25f)),
                new ItemSpec("parts", "Детали", ItemCategory.Resource, 15, 0.3f, 0f, new Color(0.40f, 0.40f, 0.45f)),
                new ItemSpec("grenade", "Граната", ItemCategory.Throwable, 3, 0.12f, 0f, new Color(0.20f, 0.32f, 0.18f)),
                new ItemSpec("ammo_shotgun", "Патроны 12 кал.", ItemCategory.Ammo, 24, 0.5f, 0f, new Color(0.85f, 0.30f, 0.20f)),
                new ItemSpec("ammo_rifle", "Патроны 7.62", ItemCategory.Ammo, 30, 0.4f, 0f, new Color(0.75f, 0.70f, 0.40f)),
                new ItemSpec("shotgun", "Дробовик", ItemCategory.Weapon, 1, 0.06f, 0f, new Color(0.35f, 0.22f, 0.15f)),
                new ItemSpec("rifle", "Винтовка", ItemCategory.Weapon, 1, 0.05f, 0f, new Color(0.25f, 0.28f, 0.22f)),
                new ItemSpec("assault_rifle", "Автомат", ItemCategory.Weapon, 1, 0.04f, 0f, new Color(0.20f, 0.20f, 0.20f)),
                new ItemSpec("uzi_dual", "Два УЗИ", ItemCategory.Weapon, 1, 0.05f, 0f, new Color(0.15f, 0.15f, 0.30f)),
                new ItemSpec("molotov", "Коктейль Молотова", ItemCategory.Throwable, 3, 0.12f, 0f, new Color(0.95f, 0.45f, 0.10f)),
                new ItemSpec("acid_grenade", "Кислотная граната", ItemCategory.Throwable, 3, 0.10f, 0f, new Color(0.55f, 0.95f, 0.20f)),
                new ItemSpec("ammo_pistol_ap", "Бронебойные 9 мм", ItemCategory.Ammo, 60, 0.2f, 0f, new Color(0.55f, 0.60f, 0.75f)),
                new ItemSpec("ammo_rifle_ap", "Бронебойные 7.62", ItemCategory.Ammo, 30, 0.15f, 0f, new Color(0.45f, 0.50f, 0.70f)),
                new ItemSpec("ammo_rifle_inc", "Зажигательные 7.62", ItemCategory.Ammo, 30, 0.15f, 0f, new Color(0.95f, 0.35f, 0.15f)),
                new ItemSpec("ammo_shotgun_inc", "Зажигательные 12 кал.", ItemCategory.Ammo, 24, 0.15f, 0f, new Color(1.00f, 0.55f, 0.10f)),
                // Детали для радио (сюжет): падают с боссов, усиливают сигнал → открывают следующую локацию
                new ItemSpec("radio_power_unit", "Блок питания (радио)", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.95f, 0.85f, 0.30f)),
                new ItemSpec("radio_copper_coil", "Медная обмотка (радио)", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.85f, 0.50f, 0.25f)),
                new ItemSpec("radio_amplifier", "Усилитель сигнала (радио)", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.40f, 0.85f, 0.95f)),
                new ItemSpec("radio_antenna_cable", "Антенный кабель (радио)", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.30f, 0.30f, 0.35f)),
                new ItemSpec("radio_decoder", "Декодер (радио)", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.65f, 0.40f, 0.90f)),
                // Судьба деда (финал): Сыворотка — первая доза лечения (лут Больницы, напарник), наушники — память о деде
                new ItemSpec("serum", "Сыворотка", ItemCategory.Quest, 3, 0.01f, 0f, new Color(0.55f, 0.90f, 0.75f)),
                new ItemSpec("grandpa_headphones", "Дедовы наушники", ItemCategory.Quest, 1, 0.01f, 0f, new Color(0.35f, 0.30f, 0.25f)),
                // Крафт в Мастерской (база). Пистолет-предмет = стартовый пистолет (W_Pistol); позже — варианты по редкости
                new ItemSpec("pistol", "Пистолет", ItemCategory.Weapon, 1, 0.05f, 0f, new Color(0.30f, 0.30f, 0.32f)),
                // Экипировка: сет «Мародёр» (обычная редкость). Броня в рейде пока не действует
                new ItemSpec("helmet_scavenger", "Шлем мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.45f, 0.50f, 0.40f)),
                new ItemSpec("armor_scavenger", "Броня мародёра", ItemCategory.Equipment, 1, 0.03f, 0f, new Color(0.40f, 0.45f, 0.35f)),
                new ItemSpec("pants_scavenger", "Штаны мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.35f, 0.40f, 0.45f)),
                new ItemSpec("boots_scavenger", "Ботинки мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.35f, 0.28f, 0.22f)),
                // Фрагменты оружия: падают в рейде (шанс — в таблицах лута рейда), 8 шт. → оружие в Мастерской ур. 4
                new ItemSpec("assault_rifle_fragment", "Фрагмент автомата", ItemCategory.WeaponFragment, 8, 0.05f, 0f, new Color(0.30f, 0.30f, 0.30f)),
                new ItemSpec("rifle_fragment", "Фрагмент винтовки", ItemCategory.WeaponFragment, 8, 0.05f, 0f, new Color(0.35f, 0.38f, 0.30f)),
            };
        }

        [MenuItem("Survival Life/Create Default Items")]
        public static void CreateDefaultItems()
        {
            int created = 0;
            int skipped = 0;

            foreach (ItemSpec spec in DefaultItems())
            {
                string path = ItemsFolder + "/I_" + ToPascal(spec.Id) + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item != null)
                {
                    // Старые ассеты: вода — питьё (свой ящик на складе)
                    if (spec.Id == "water" && !item.drink)
                    {
                        item.drink = true;
                        EditorUtility.SetDirty(item);
                    }
                    skipped++;
                    continue;
                }

                item = ScriptableObject.CreateInstance<ItemData>();

                item.id = spec.Id;
                item.devName = spec.DevName;
                item.nameKey = "item." + spec.Id + ".name";
                item.descriptionKey = "item." + spec.Id + ".desc";
                item.category = spec.Category;
                item.maxStack = spec.MaxStack;
                item.lootWeight = spec.LootWeight;
                item.healAmount = spec.Heal;
                item.prototypeColor = spec.Color;
                item.drink = spec.Id == "water";
                ConfigureAmmo(item);
                ConfigureEquipment(item);
                if (item.id == "pistol")
                {
                    item.weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(ItemsFolder + "/W_Pistol.asset");
                }

                AssetDatabase.CreateAsset(item, path);
                created++;
            }

            AssetDatabase.SaveAssets();
            ItemDatabase database = RefreshDatabase();

            Selection.activeObject = database;
            EditorGUIUtility.PingObject(database);
            Debug.Log($"[Survival Life] Предметы: создано {created}, уже были {skipped}. " +
                      $"В базе всего {database.Items.Count}.");
        }

        /// <summary>Свойства особых патронов (только для только что созданных предметов).</summary>
        private static void ConfigureAmmo(ItemData item)
        {
            switch (item.id)
            {
                case "ammo_pistol_ap":
                case "ammo_rifle_ap":
                    item.ammoType = AmmoType.ArmorPiercing;
                    item.ammoDamageMultiplier = 1.1f;
                    item.ammoPierce = 1;
                    break;
                case "ammo_rifle_inc":
                    item.ammoType = AmmoType.Incendiary;
                    item.ammoDamageMultiplier = 1.05f;
                    item.ammoBurnDps = 10f;
                    item.ammoBurnDuration = 3f;
                    break;
                case "ammo_shotgun_inc":
                    item.ammoType = AmmoType.Incendiary;
                    item.ammoDamageMultiplier = 1.05f;
                    item.ammoBurnDps = 6f; // на дробину, горение не суммируется — берётся сильнейшее
                    item.ammoBurnDuration = 3f;
                    break;
            }
        }

        /// <summary>Слот, броня и сет экипировки (только для только что созданных предметов).</summary>
        private static void ConfigureEquipment(ItemData item)
        {
            switch (item.id)
            {
                case "helmet_scavenger": Equip(item, EquipmentSlot.Head, 0.05f, "scavenger"); break;
                case "armor_scavenger": Equip(item, EquipmentSlot.Body, 0.12f, "scavenger"); break;
                case "pants_scavenger": Equip(item, EquipmentSlot.Legs, 0.06f, "scavenger"); break;
                case "boots_scavenger": Equip(item, EquipmentSlot.Feet, 0.03f, "scavenger"); break;
            }
        }

        private static void Equip(ItemData item, EquipmentSlot slot, float armor, string setId)
        {
            item.equipSlot = slot;
            item.armor = armor;
            item.setId = setId;
            item.rarity = ItemRarity.Common;
        }

        [MenuItem("Survival Life/Refresh Item Database")]
        private static void RefreshDatabaseMenu()
        {
            ItemDatabase database = RefreshDatabase();
            Selection.activeObject = database;
            Debug.Log("[Survival Life] ItemDatabase обновлена: " + database.Items.Count + " предметов.");
        }

        public static ItemDatabase RefreshDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<ItemDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }

            List<ItemData> all = AssetDatabase.FindAssets("t:" + nameof(ItemData))
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(item => item != null)
                .OrderBy(item => item.category)
                .ThenBy(item => item.id)
                .ToList();

            foreach (IGrouping<string, ItemData> duplicate in all.GroupBy(i => i.id).Where(g => g.Count() > 1))
            {
                Debug.LogError("[Survival Life] Одинаковый id «" + duplicate.Key + "» у предметов: " +
                               string.Join(", ", duplicate.Select(i => i.name)));
            }

            database.SetItems(all);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            return database;
        }

        private static string ToPascal(string id)
        {
            return string.Concat(id.Split('_').Where(p => p.Length > 0)
                .Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        }
    }
}
