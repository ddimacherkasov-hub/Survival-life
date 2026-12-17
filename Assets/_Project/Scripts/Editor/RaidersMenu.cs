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
                // Ассет из 9.1 — без трофеев (9.2): дописать, остальное не трогать
                if (settings.trophies.Count == 0 && AddTrophies(settings))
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
    }
}
