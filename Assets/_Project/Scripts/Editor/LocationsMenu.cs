using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Core;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Locations — создаёт НЕДОСТАЮЩИЕ локации по Docs/02_Design/Locations_and_Bosses.md
    /// (существующие не трогает — их можно настраивать в Inspector) и собирает LocationDatabase.
    /// Сцену у будущей локации пропиши в её ассете (sceneName), когда рейд её сделает.
    /// </summary>
    public static class LocationsMenu
    {
        private const string Folder = "Assets/_Project/Data/Locations";
        private const string DatabasePath = Folder + "/LocationDatabase.asset";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private class Spec
        {
            public string Id;
            public string DevName;
            public string Scene;
            public string Requires;
            public string Reward;
            public bool Boss;
        }

        // Порядок = сложность. Каждая следующая открывается деталью радио, которую охраняет босс предыдущей
        private static Spec[] DefaultLocations()
        {
            return new[]
            {
                new Spec { Id = "farm_outskirts", DevName = "Окрестности фермы", Scene = "Raid_Prototype" },
                new Spec { Id = "junkyard", DevName = "Автосвалка", Scene = "Raid_Junkyard", Boss = true, Reward = "radio_power_unit" },
                new Spec { Id = "meat_plant", DevName = "Мясокомбинат", Boss = true, Requires = "radio_power_unit", Reward = "radio_copper_coil" },
                new Spec { Id = "hospital", DevName = "Больница", Boss = true, Requires = "radio_copper_coil", Reward = "radio_amplifier" },
                new Spec { Id = "oil_depot", DevName = "Нефтебаза", Boss = true, Requires = "radio_amplifier", Reward = "radio_antenna_cable" },
                new Spec { Id = "treatment_plant", DevName = "Очистные сооружения", Boss = true, Requires = "radio_antenna_cable", Reward = "radio_decoder" },
                new Spec { Id = "amusement_park", DevName = "Луна-парк", Boss = true, Requires = "radio_decoder" },
                // Не в цепочке радио: открывается, когда выжившие выследят лагерь (GameSession.IsRaiderCampFound, 9.5)
                new Spec { Id = "raider_camp", DevName = "Старый карьер (лагерь рейдеров)", Scene = "Raid_RaiderCamp", Boss = true },
            };
        }

        [MenuItem("Survival Life/Create Default Locations")]
        public static void CreateDefaultLocations()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Locations");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            Spec[] specs = DefaultLocations();
            int created = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                Spec spec = specs[i];
                string path = Folder + "/L_" + ToPascal(spec.Id) + ".asset";
                if (AssetDatabase.LoadAssetAtPath<LocationData>(path) != null)
                {
                    continue;
                }
                var data = ScriptableObject.CreateInstance<LocationData>();
                data.id = spec.Id;
                data.devName = spec.DevName;
                data.nameKey = "location." + spec.Id + ".name";
                data.descriptionKey = "location." + spec.Id + ".desc";
                data.bossNameKey = spec.Boss ? "location." + spec.Id + ".boss" : string.Empty;
                data.order = i;
                data.sceneName = spec.Scene ?? string.Empty;
                data.requiredRadioPart = Item(items, spec.Requires, spec.Id);
                data.radioPartReward = Item(items, spec.Reward, spec.Id);
                AssetDatabase.CreateAsset(data, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            LocationDatabase database = RefreshDatabase();
            Debug.Log($"[Survival Life] Локации: создано {created}, в базе {database.Locations.Count}.");
        }

        public static LocationDatabase GetOrCreateDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<LocationDatabase>(DatabasePath);
            if (database == null || database.Locations.Count == 0)
            {
                CreateDefaultLocations();
                database = AssetDatabase.LoadAssetAtPath<LocationDatabase>(DatabasePath);
            }
            return database;
        }

        public static LocationDatabase RefreshDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<LocationDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<LocationDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }
            List<LocationData> all = AssetDatabase.FindAssets("t:" + nameof(LocationData))
                .Select(guid => AssetDatabase.LoadAssetAtPath<LocationData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(l => l != null)
                .OrderBy(l => l.order)
                .ThenBy(l => l.id)
                .ToList();
            database.SetLocations(all);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            return database;
        }

        private static ItemData Item(ItemDatabase items, string id, string location)
        {
            if (string.IsNullOrEmpty(id) || items == null)
            {
                return null;
            }
            ItemData item = items.GetById(id);
            if (item == null)
            {
                Debug.LogWarning("[Survival Life] Нет предмета " + id + " для локации " + location);
            }
            return item;
        }

        private static string ToPascal(string id)
        {
            return string.Concat(id.Split('_').Where(p => p.Length > 0)
                .Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        }
    }
}
