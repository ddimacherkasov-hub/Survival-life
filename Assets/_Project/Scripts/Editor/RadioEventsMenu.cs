using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Radio Events — создаёт недостающие события радиовышки (Data/RadioEvents/RE_*.asset)
    /// и настройки RadioEventSettings. Существующие ассеты не трогает (правятся в Inspector). Вызывается генератором базы.
    /// id событий хранятся в сохранениях — не менять.
    /// </summary>
    public static class RadioEventsMenu
    {
        private const string Folder = "Assets/_Project/Data/RadioEvents";
        private const string SettingsPath = Folder + "/RadioEventSettings.asset";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private class Spec
        {
            public string Id;
            public string DevName;
            public string File;
            public RadioEventType Type;
            public int MinTowerLevel = 1;
            public int Weight = 10;
            public float AnswerHours = 12f;
            public float TripHours = 4f;
            public float Injury = 0.3f;
            public int Rescued;
            public (string item, int count)[] Rewards = new (string, int)[0];
        }

        [MenuItem("Survival Life/Create Default Radio Events")]
        public static void CreateDefaultRadioEvents()
        {
            GetOrCreateSettings();
        }

        public static RadioEventSettings GetOrCreateSettings()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "RadioEvents");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);

            var specs = new List<Spec>
            {
                new Spec
                {
                    Id = "distress_station", DevName = "Бедствие: заправка", File = "RE_Distress_Station",
                    Type = RadioEventType.Distress, TripHours = 3f, Injury = 0.25f, Rescued = 1,
                    Rewards = new[] { ("food_can", 2) },
                },
                new Spec
                {
                    Id = "distress_pharmacy", DevName = "Бедствие: аптека", File = "RE_Distress_Pharmacy",
                    Type = RadioEventType.Distress, TripHours = 4f, Injury = 0.3f, Rescued = 1,
                    Rewards = new[] { ("bandage", 3), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "caravan_bridge", DevName = "Караван у моста", File = "RE_Caravan_Bridge",
                    Type = RadioEventType.Caravan, TripHours = 5f, Injury = 0.35f,
                    Rewards = new[] { ("food_can", 8), ("water", 6), ("fuel", 4) },
                },
                new Spec
                {
                    Id = "caravan_truck", DevName = "Фура с инструментом", File = "RE_Caravan_Truck",
                    Type = RadioEventType.Caravan, MinTowerLevel = 2, TripHours = 6f, Injury = 0.4f,
                    Rewards = new[] { ("metal", 10), ("parts", 6) },
                },
                new Spec
                {
                    Id = "cache_hunter", DevName = "Тайник охотника", File = "RE_Cache_Hunter",
                    Type = RadioEventType.Cache, AnswerHours = 48f, Weight = 8,
                    Rewards = new[] { ("ammo_shotgun", 12), ("ammo_pistol", 30), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "cache_military", DevName = "Военный схрон", File = "RE_Cache_Military",
                    Type = RadioEventType.Cache, MinTowerLevel = 2, AnswerHours = 48f, Weight = 6,
                    Rewards = new[] { ("ammo_rifle", 20), ("grenade", 2), ("armor_scavenger", 1) },
                },
            };

            var settings = AssetDatabase.LoadAssetAtPath<RadioEventSettings>(SettingsPath);
            bool changed = false;
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<RadioEventSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                changed = true;
            }
            foreach (Spec spec in specs)
            {
                string path = Folder + "/" + spec.File + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<RadioEventData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<RadioEventData>();
                    data.id = spec.Id;
                    data.devName = spec.DevName;
                    data.titleKey = "radio_event." + spec.Id + ".title";
                    data.textKey = "radio_event." + spec.Id + ".text";
                    data.type = spec.Type;
                    data.minTowerLevel = spec.MinTowerLevel;
                    data.weight = spec.Weight;
                    data.answerHours = spec.AnswerHours;
                    data.tripHours = spec.TripHours;
                    data.injuryChance = spec.Injury;
                    data.rescued = spec.Rescued;
                    foreach (var (id, count) in spec.Rewards)
                    {
                        ItemData item = items != null ? items.GetById(id) : null;
                        if (item != null)
                        {
                            data.rewards.Add(new ItemStack(item, count));
                        }
                        else
                        {
                            Debug.LogWarning($"[Survival Life] Событие вышки {spec.Id}: нет предмета {id}");
                        }
                    }
                    AssetDatabase.CreateAsset(data, path);
                    Debug.Log("[Survival Life] Создано событие вышки " + path);
                }
                if (!settings.events.Contains(data))
                {
                    settings.events.Add(data);
                    changed = true;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            return settings;
        }
    }
}
