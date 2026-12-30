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
    /// Меню для предметов:
    /// Survival Life → Create Default Items — создаёт НЕДОСТАЮЩИЕ предметы стартового набора
    /// (уже существующие не трогает — их значения можно спокойно менять в Inspector);
    /// Survival Life → Refresh Item Database — собирает все предметы проекта в ItemDatabase.
    /// </summary>
    [NoAutoStaticsCleanup] // только таблица брони, между запусками не меняется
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
                new ItemSpec("ammo_grenade", "Снаряды 40 мм", ItemCategory.Ammo, 6, 0.02f, 0f, new Color(0.35f, 0.40f, 0.22f)),
                // Энергоячейки «Разряда» и «Гвоздя»: делает только Нора, в добыче, у торговцев и в подарках их нет
                new ItemSpec("ammo_cell", "Энергоячейки", ItemCategory.Ammo, 24, 0.01f, 0f, new Color(0.25f, 0.65f, 0.95f)),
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
                // Экипировка: сет «Мародёр». Уровни 2–3 каждой вещи — в ArmorItems
                new ItemSpec("helmet_scavenger", "Шлем мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.45f, 0.50f, 0.40f)),
                new ItemSpec("armor_scavenger", "Броня мародёра", ItemCategory.Equipment, 1, 0.03f, 0f, new Color(0.40f, 0.45f, 0.35f)),
                new ItemSpec("pants_scavenger", "Штаны мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.35f, 0.40f, 0.45f)),
                new ItemSpec("boots_scavenger", "Ботинки мародёра", ItemCategory.Equipment, 1, 0.04f, 0f, new Color(0.35f, 0.28f, 0.22f)),
                // Бронепластины: штурмовая броня и её улучшения; падают с Нефтебазы и дальше
                new ItemSpec("armor_plate", "Бронепластина", ItemCategory.WeaponFragment, 8, 0.05f, 0f, new Color(0.35f, 0.42f, 0.38f)),
                // Фрагменты оружия: падают в рейде (шанс — в таблицах лута рейда), 6 шт. → оружие в Мастерской ур. 4
                new ItemSpec("assault_rifle_fragment", "Фрагмент автомата", ItemCategory.WeaponFragment, 8, 0.05f, 0f, new Color(0.30f, 0.30f, 0.30f)),
                new ItemSpec("rifle_fragment", "Фрагмент винтовки", ItemCategory.WeaponFragment, 8, 0.05f, 0f, new Color(0.35f, 0.38f, 0.30f)),
            };
        }

        // Броня (25.12.2026): вещь, слот, доля защиты на 1–3 уровне. Уровень — отдельный предмет: id, id_2, id_3
        private static readonly (string id, string devName, EquipmentSlot slot, float[] armor, Color color)[] ArmorItems =
        {
            ("helmet_scavenger", "Шлем мародёра", EquipmentSlot.Head, new[] { 0.05f, 0.06f, 0.07f }, new Color(0.45f, 0.50f, 0.40f)),
            ("armor_scavenger", "Броня мародёра", EquipmentSlot.Body, new[] { 0.12f, 0.14f, 0.16f }, new Color(0.40f, 0.45f, 0.35f)),
            ("pants_scavenger", "Штаны мародёра", EquipmentSlot.Legs, new[] { 0.06f, 0.07f, 0.08f }, new Color(0.35f, 0.40f, 0.45f)),
            ("boots_scavenger", "Ботинки мародёра", EquipmentSlot.Feet, new[] { 0.03f, 0.04f, 0.05f }, new Color(0.35f, 0.28f, 0.22f)),
            ("helmet_assault", "Штурмовой шлем", EquipmentSlot.Head, new[] { 0.08f, 0.09f, 0.10f }, new Color(0.22f, 0.27f, 0.25f)),
            ("armor_assault", "Штурмовая броня", EquipmentSlot.Body, new[] { 0.18f, 0.20f, 0.22f }, new Color(0.20f, 0.25f, 0.23f)),
            ("pants_assault", "Штурмовые штаны", EquipmentSlot.Legs, new[] { 0.09f, 0.10f, 0.11f }, new Color(0.23f, 0.26f, 0.27f)),
            ("boots_assault", "Штурмовые ботинки", EquipmentSlot.Feet, new[] { 0.05f, 0.06f, 0.07f }, new Color(0.16f, 0.16f, 0.17f)),
        };

        /// <summary>id вещи 1 уровня: у helmet_assault_3 — helmet_assault. Иконка и модель на земле у всех уровней общие.</summary>
        public static string BaseId(string id) =>
            ArmorItems.Any(a => id == a.id + "_2" || id == a.id + "_3") ||
            WeaponsMenu.Guns.Any(g => id == g.Id + "_2" || id == g.Id + "_3") ? id.Substring(0, id.Length - 2) : id;

        [MenuItem("Survival Life/Create Default Items")]
        public static void CreateDefaultItems()
        {
            int created = 0;
            int skipped = 0;

            var specs = new List<ItemSpec>(DefaultItems());
            foreach (var a in ArmorItems)
            {
                for (int level = 1; level <= a.armor.Length; level++)
                {
                    string id = level == 1 ? a.id : a.id + "_" + level;
                    if (!specs.Exists(s => s.Id == id))
                    {
                        specs.Add(new ItemSpec(id, level == 1 ? a.devName : a.devName + ", ур. " + level,
                            ItemCategory.Equipment, 1, 0.04f, 0f, a.color));
                    }
                }
            }

            // Уровни оружия: числа и редкость ставит Survival Life → Weapons → Build Weapons
            foreach (WeaponsMenu.Gun gun in WeaponsMenu.Guns)
            {
                for (int level = 1; level <= gun.Levels; level++)
                {
                    string id = WeaponsMenu.LevelId(gun.Id, level);
                    if (!specs.Exists(s => s.Id == id))
                    {
                        specs.Add(new ItemSpec(id, level == 1 ? gun.DevName : gun.DevName + ", ур. " + level,
                            ItemCategory.Weapon, 1, 0.01f, 0f, new Color(0.22f, 0.22f, 0.24f)));
                    }
                }
            }

            foreach (MeleeMenu.Tool tool in MeleeMenu.Tools)
            {
                specs.Add(new ItemSpec(tool.Id, tool.DevName, ItemCategory.Equipment, 1, 0.01f, 0f, new Color(0.45f, 0.28f, 0.18f)));
            }

            foreach (AttachmentsMenu.Spec spec in AttachmentsMenu.Specs)
            {
                specs.Add(new ItemSpec(spec.Id, spec.DevName, ItemCategory.Attachment, 5, 0.01f, 0f, new Color(0.25f, 0.25f, 0.27f)));
            }

            foreach (ItemSpec spec in specs)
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
                item.foundFromLocation = item.id == "assault_rifle_fragment" ? "hospital" : item.id == "armor_plate" ? "oil_depot" : string.Empty;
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
                case "ammo_cell":
                    item.craftOnly = true;
                    break;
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
            string baseId = BaseId(item.id);
            int index = System.Array.FindIndex(ArmorItems, a => a.id == baseId);
            if (index < 0)
            {
                return;
            }
            int level = item.id == baseId ? 1 : item.id[item.id.Length - 1] - '0';
            item.equipSlot = ArmorItems[index].slot;
            item.armor = ArmorItems[index].armor[level - 1];
            item.setId = baseId.Substring(baseId.IndexOf('_') + 1);
            item.rarity = item.setId == "assault" ? ItemRarity.Rare : ItemRarity.Common;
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

        internal static string ToPascal(string id)
        {
            return string.Concat(id.Split('_').Where(p => p.Length > 0)
                .Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        }
    }
}
