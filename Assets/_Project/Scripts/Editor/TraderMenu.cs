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
                return settings;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Trader");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            settings = ScriptableObject.CreateInstance<TraderSettings>();

            // id, что получаешь, сколько, запас на приезд, что отдаёшь
            Add(settings, items, "ammo_pistol", "ammo_pistol", 20, 3, ("metal", 4), ("parts", 1));
            Add(settings, items, "ammo_shotgun", "ammo_shotgun", 8, 3, ("metal", 5), ("parts", 2));
            Add(settings, items, "ammo_rifle", "ammo_rifle", 10, 2, ("metal", 6), ("parts", 3));
            Add(settings, items, "bandage", "bandage", 3, 3, ("cloth", 4));
            Add(settings, items, "medkit", "medkit", 1, 2, ("cloth", 4), ("parts", 2));
            Add(settings, items, "molotov", "molotov", 2, 2, ("fuel", 3), ("cloth", 2));
            Add(settings, items, "grenade", "grenade", 1, 2, ("metal", 6), ("fuel", 2));
            Add(settings, items, "fuel", "fuel", 4, 3, ("wood", 12));
            Add(settings, items, "metal", "metal", 6, 3, ("wood", 15));
            Add(settings, items, "parts", "parts", 3, 3, ("metal", 6));

            foreach (string id in new[] { "shotgun", "rifle", "assault_rifle", "uzi_dual" })
            {
                AddItem(settings.specialWeapons, items, id);
            }
            foreach (string id in new[] { "helmet_scavenger", "armor_scavenger", "pants_scavenger", "boots_scavenger" })
            {
                AddItem(settings.specialArmor, items, id);
            }

            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан торговец " + SettingsPath);
            return settings;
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
