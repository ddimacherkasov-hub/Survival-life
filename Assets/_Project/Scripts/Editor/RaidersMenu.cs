using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Raiders — создаёт Data/Raiders/RaiderSettings.asset (угроза, гонец, дань, торг),
    /// если его ещё нет. Существующий не трогает (баланс правится в Inspector). Вызывается генератором базы.
    /// </summary>
    public static class RaidersMenu
    {
        private const string Folder = "Assets/_Project/Data/Raiders";
        private const string SettingsPath = Folder + "/RaiderSettings.asset";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        [MenuItem("Survival Life/Create Default Raiders")]
        public static void CreateDefaultRaiders()
        {
            GetOrCreateSettings();
        }

        public static RaiderSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RaiderSettings>(SettingsPath);
            if (settings != null)
            {
                // Ассет из 9.1 — без трофеев (9.2), до 9.6 — без чёрного рынка: дописать, остальное не трогать
                bool dirty = settings.trophies.Count == 0 && AddTrophies(settings);
                dirty |= settings.marketLots.Count == 0 && AddMarketLots(settings);
                if (dirty)
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }
                return settings;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Raiders");
            }
            settings = ScriptableObject.CreateInstance<RaiderSettings>();
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            ItemData fuel = items != null ? items.GetById("fuel") : null;
            if (fuel != null)
            {
                settings.extraValuables.Add(fuel);
            }
            AddTrophies(settings);
            AddMarketLots(settings);
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Созданы настройки рейдеров " + SettingsPath);
            return settings;
        }

        /// <summary>Трофеи с убитых рейдеров (отбили налёт): что они носят.</summary>
        private static bool AddTrophies(RaiderSettings settings)
        {
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (items == null)
            {
                return false;
            }
            foreach ((string id, int count) in new[]
                     {
                         ("ammo_pistol", 15), ("ammo_shotgun", 6), ("ammo_rifle", 8), ("bandage", 2), ("molotov", 1), ("pistol", 1),
                     })
            {
                ItemData item = items.GetById(id);
                if (item != null)
                {
                    settings.trophies.Add(new ItemStack(item, count));
                }
            }
            return settings.trophies.Count > 0;
        }

        /// <summary>
        /// Чёрный рынок (9.6): то, чего нет у торговца (особые патроны, кислотные гранаты, фрагменты оружия),
        /// по курсу хуже торговца. По одному лоту каждого вида за визит. id лотов — в сохранениях, не менять.
        /// </summary>
        private static bool AddMarketLots(RaiderSettings settings)
        {
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (items == null)
            {
                return false;
            }
            AddLot(settings, items, "bm_ammo_pistol_ap", "ammo_pistol_ap", 15, ("metal", 8), ("parts", 3));
            AddLot(settings, items, "bm_ammo_rifle_ap", "ammo_rifle_ap", 10, ("metal", 12), ("parts", 4));
            AddLot(settings, items, "bm_ammo_rifle_inc", "ammo_rifle_inc", 10, ("fuel", 6), ("parts", 4));
            AddLot(settings, items, "bm_ammo_shotgun_inc", "ammo_shotgun_inc", 8, ("fuel", 5), ("metal", 6));
            AddLot(settings, items, "bm_acid_grenade", "acid_grenade", 2, ("fuel", 4), ("parts", 4), ("medkit", 1));
            AddLot(settings, items, "bm_rifle_fragment", "rifle_fragment", 1, ("metal", 15), ("parts", 6));
            AddLot(settings, items, "bm_assault_rifle_fragment", "assault_rifle_fragment", 1, ("metal", 20), ("parts", 8), ("fuel", 4));
            return settings.marketLots.Count > 0;
        }

        private static void AddLot(RaiderSettings settings, ItemDatabase items, string id, string getId, int getCount,
            params (string item, int count)[] give)
        {
            ItemData get = items.GetById(getId);
            if (get == null)
            {
                Debug.LogWarning("[Survival Life] Чёрный рынок: нет предмета " + getId);
                return;
            }
            var lot = new TraderBarter { id = id, get = new ItemStack(get, getCount), stock = 1 };
            foreach ((string itemId, int count) in give)
            {
                ItemData item = items.GetById(itemId);
                if (item == null)
                {
                    Debug.LogWarning("[Survival Life] Чёрный рынок: нет предмета " + itemId);
                    return;
                }
                lot.give.Add(new ItemStack(item, count));
            }
            settings.marketLots.Add(lot);
        }
    }
}
