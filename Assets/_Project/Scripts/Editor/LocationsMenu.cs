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
            /// <summary>id локации, которую надо пройти до этой.</summary>
            public string After;
            public bool AllRadioParts;
            public string Reward;
            public bool Boss;
            /// <summary>Вернулся живым — закрыта насовсем.</summary>
            public bool Once;
            /// <summary>Пока не открыта — в списке её нет.</summary>
            public bool Hidden;
            /// <summary>Без выбора уровня опасности.</summary>
            public bool OneDanger;
        }

        // Порядок = сложность. Следующая открывается, когда предыдущая пройдена: побеждён её босс (на ферме босса нет — вернуться живым)
        private static Spec[] DefaultLocations()
        {
            return new[]
            {
                new Spec { Id = "farm_outskirts", DevName = "Окрестности фермы", Scene = "Raid_Prototype", Once = true },
                new Spec { Id = "junkyard", DevName = "Автосвалка", Scene = "Raid_Junkyard", Boss = true, After = "farm_outskirts", Reward = "radio_power_unit" },
                new Spec { Id = "meat_plant", DevName = "Мясокомбинат", Boss = true, After = "junkyard", Reward = "radio_copper_coil" },
                new Spec { Id = "hospital", DevName = "Больница", Boss = true, After = "meat_plant", Reward = "radio_amplifier" },
                new Spec { Id = "oil_depot", DevName = "Нефтебаза", Boss = true, After = "hospital", Reward = "radio_antenna_cable" },
                new Spec { Id = "treatment_plant", DevName = "Очистные сооружения", Boss = true, After = "oil_depot", Reward = "radio_decoder" },
                new Spec { Id = "amusement_park", DevName = "Луна-парк", Boss = true, After = "treatment_plant", AllRadioParts = true },
                // Не в цепочке: открывается, когда выжившие выследят лагерь (GameSession.IsRaiderCampFound, 9.5)
                new Spec { Id = "raider_camp", DevName = "Старый карьер (лагерь рейдеров)", Scene = "Raid_RaiderCamp", Boss = true },
                // После финала: появляется в списке, когда Луна-парк пройден
                new Spec { Id = "industrial_zone", DevName = "Промышленный район", Scene = "Raid_Industrial", Boss = true, After = "amusement_park", Hidden = true },
                new Spec { Id = "military_sector", DevName = "Военный сектор", Scene = "Raid_Military", Boss = true, After = "industrial_zone", Hidden = true },
                new Spec { Id = "flooded_city", DevName = "Затопленный город", Scene = "Raid_FloodedCity", Boss = true, After = "military_sector", Hidden = true },
                // Ещё нужна дорога: город сухой или лодка Ады починена (CityStory.RoadOpen)
                new Spec { Id = "science_complex", DevName = "Научный комплекс", Scene = "Raid_ScienceComplex", Boss = true, After = "flooded_city", Hidden = true, OneDanger = true },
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
                data.requiredLocationId = spec.After ?? string.Empty;
                data.requiresAllRadioParts = spec.AllRadioParts;
                data.oneTime = spec.Once;
                data.hiddenUntilOpen = spec.Hidden;
                data.oneDanger = spec.OneDanger;
                data.radioPartReward = Item(items, spec.Reward, spec.Id);
                AssetDatabase.CreateAsset(data, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            LocationDatabase database = RefreshDatabase();
            Debug.Log($"[Survival Life] Локации: создано {created}, в базе {database.Locations.Count}.");
        }

        /// <summary>Уровни опасности: создаёт Resources/RaidDanger.asset, если его нет. Дальше числа правятся в самом ассете.</summary>
        [MenuItem("Survival Life/Create Raid Danger Settings")]
        public static void CreateRaidDanger()
        {
            const string path = "Assets/_Project/Resources/" + RaidDangerSettings.ResourcePath + ".asset";
            if (AssetDatabase.LoadAssetAtPath<RaidDangerSettings>(path) != null)
            {
                Debug.Log("[Survival Life] Уровни опасности уже есть: " + path);
                return;
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            var settings = ScriptableObject.CreateInstance<RaidDangerSettings>();
            foreach (string id in new[]
            {
                "rifle_fragment", "assault_rifle_fragment", "armor_plate", "medkit", "serum", "grenade",
            })
            {
                settings.valuables.Add(Item(items, id, RaidDangerSettings.ResourcePath));
            }
            settings.valuables.RemoveAll(item => item == null);
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Уровни опасности созданы: " + path);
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
