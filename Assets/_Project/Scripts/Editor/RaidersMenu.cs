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
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Созданы настройки рейдеров " + SettingsPath);
            return settings;
        }
    }
}
