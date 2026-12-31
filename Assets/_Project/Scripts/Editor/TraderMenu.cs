using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Trader — создаёт Data/Trader/TraderSettings.asset (расписание, обмены,
    /// спецпредложения), если его ещё нет. Существующий не трогает (баланс правится в Inspector). Вызывается генератором базы.
    /// id обменов хранятся в сохранениях — не менять.
    /// </summary>
    public static class TraderMenu
    {
        private const string Folder = "Assets/_Project/Data/Trader";
        private const string SettingsPath = Folder + "/TraderSettings.asset";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        [MenuItem("Survival Life/Create Default Trader")]
        public static void CreateDefaultTrader()
        {
            GetOrCreateSettings();
        }

        public static TraderSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<TraderSettings>(SettingsPath);
            if (settings != null)
            {
                SyncBarters(settings); // новые обмены (17.12: еда, вода, металл из деталей) — в старый ассет
                return settings;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Trader");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            settings = ScriptableObject.CreateInstance<TraderSettings>();
            settings.barterSlots = 5;
            AddDefaultBarters(settings, items);

            // Готового оружия у торговца нет: дробовик — со Свалки, остальное собирают в мастерской
            foreach (var (id, count) in new[]
            {
                ("ammo_shotgun", 12), ("ammo_pistol_ap", 20), ("ammo_rifle", 20), ("rifle_fragment", 1), ("assault_rifle_fragment", 1), ("armor_plate", 2),
            })
            {
                ItemData item = Find(items, id);
                if (item != null)
                {
                    settings.specialSupplies.Add(new ItemStack(item, count));
                }
            }
            foreach (string id in new[] { "helmet_scavenger", "armor_scavenger", "pants_scavenger", "boots_scavenger" })
            {
                AddItem(settings.specialArmor, items, id);
            }

            AssetDatabase.CreateAsset(settings, SettingsPath);
            SyncBarters(settings); // товар «Причала»
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан торговец " + SettingsPath);
            return settings;
        }

        /// <summary>
        /// Обмены по умолчанию (баланс — Docs/02_Design/Balance.md, «Торговец»). Лишнее (дерево с дровяника, ткань,
        /// детали) — на дефицитное (металл, топливо, патроны); еда и вода — дорого, на чёрный день, а не вместо огорода.
        /// </summary>
        private static void AddDefaultBarters(TraderSettings settings, ItemDatabase items)
        {
            // id, что получаешь, сколько, запас на приезд, что отдаёшь
            Add(settings, items, "ammo_pistol", "ammo_pistol", 20, 3, ("metal", 4), ("parts", 1));
            Add(settings, items, "ammo_shotgun", "ammo_shotgun", 8, 3, ("metal", 5), ("parts", 2));
            Add(settings, items, "ammo_rifle", "ammo_rifle", 10, 2, ("metal", 6), ("parts", 3));
            Add(settings, items, "bandage", "bandage", 3, 3, ("cloth", 4));
            Add(settings, items, "medkit", "medkit", 1, 2, ("cloth", 4), ("parts", 2));
            Add(settings, items, "molotov", "molotov", 2, 2, ("fuel", 3), ("cloth", 2));
            Add(settings, items, "grenade", "grenade", 1, 2, ("metal", 6), ("fuel", 2));
            Add(settings, items, "fuel", "fuel", 4, 4, ("wood", 12));
            Add(settings, items, "metal", "metal", 6, 3, ("wood", 15));
            Add(settings, items, "parts", "parts", 3, 3, ("metal", 6));
            // 17.12: под новую экономику базы
            Add(settings, items, "food", "food_can", 3, 2, ("cloth", 6));
            Add(settings, items, "water", "water", 3, 2, ("cloth", 4), ("wood", 3));
            Add(settings, items, "metal_scrap", "metal", 4, 2, ("parts", 3));
        }

        /// <summary>Товар «Причала» (Затопленный город, воду оставили): чуть выгоднее обычного.</summary>
        private static void AddPierBarters(TraderSettings settings, ItemDatabase items)
        {
            Add(settings, items, "pier_fish", "food_can", 5, 2, ("cloth", 6));
            Add(settings, items, "pier_water", "water", 5, 2, ("wood", 6));
            Add(settings, items, "pier_ap", "ammo_rifle_ap", 15, 2, ("metal", 6), ("parts", 2));
            Add(settings, items, "pier_fuel", "fuel", 5, 2, ("wood", 10));
        }

        /// <summary>Добавить в существующий ассет обмены, которых в нём ещё нет (по id); имеющиеся не трогает.</summary>
        private static void SyncBarters(TraderSettings settings)
        {
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            var defaults = ScriptableObject.CreateInstance<TraderSettings>();
            AddDefaultBarters(defaults, items);
            int added = 0;
            foreach (TraderBarter barter in defaults.barters)
            {
                if (settings.GetBarter(barter.id) == null)
                {
                    settings.barters.Add(barter);
                    added++;
                }
            }
            defaults.barters.Clear();
            AddPierBarters(defaults, items);
            foreach (TraderBarter barter in defaults.barters)
            {
                if (settings.GetBarter(barter.id) == null)
                {
                    settings.pierBarters.Add(barter);
                    added++;
                }
            }
            Object.DestroyImmediate(defaults);
            if (added > 0)
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Survival Life] Торговец: добавлены обмены ({added})");
            }
        }

        private static void Add(TraderSettings settings, ItemDatabase items, string id, string getId, int getCount, int stock,
            params (string item, int count)[] give)
        {
            ItemData get = Find(items, getId);
            if (get == null)
            {
                return;
            }
            var barter = new TraderBarter { id = id, get = new ItemStack(get, getCount), stock = stock };
            foreach (var (item, count) in give)
            {
                ItemData data = Find(items, item);
                if (data == null)
                {
                    return;
                }
                barter.give.Add(new ItemStack(data, count));
            }
            settings.barters.Add(barter);
        }

        private static void AddItem(System.Collections.Generic.List<ItemData> list, ItemDatabase items, string id)
        {
            ItemData item = Find(items, id);
            if (item != null)
            {
                list.Add(item);
            }
        }

        private static ItemData Find(ItemDatabase items, string id)
        {
            ItemData item = items != null ? items.GetById(id) : null;
            if (item == null)
            {
                Debug.LogWarning("[Survival Life] Торговец: нет предмета " + id);
            }
            return item;
        }
    }
}
