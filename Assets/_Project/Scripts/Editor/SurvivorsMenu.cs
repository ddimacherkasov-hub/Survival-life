using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Survivor Settings — создаёт Data/Survivors/SurvivorSettings.asset, если его нет
    /// (существующий не трогает — баланс настраивается в Inspector). Вызывается и генератором сцены базы.
    /// </summary>
    public static class SurvivorsMenu
    {
        private const string Folder = "Assets/_Project/Data/Survivors";
        private const string SettingsPath = Folder + "/SurvivorSettings.asset";
        private const string DayCyclePath = Folder + "/DayCycleSettings.asset";
        private const string ChatterPath = Folder + "/SurvivorChatter.asset";
        private const string ExpeditionsPath = Folder + "/ExpeditionSettings.asset";
        private const string ExpeditionLootFolder = Folder + "/ExpeditionLoot";
        private const string LocationDatabasePath = "Assets/_Project/Data/Locations/LocationDatabase.asset";

        /// <summary>Сколько реплик каждой темы в Loc.cs (chatter.work.1..N и т.д.).</summary>
        private const int WorkLines = 20, ReplyLines = 10, UnhappyLines = 6, SleepLines = 12, GuardLines = 8;
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private static readonly string[] DefaultNames =
        {
            "Аня", "Борис", "Вера", "Гриша", "Даша", "Егор", "Жанна", "Зоя", "Игорь", "Катя",
            "Лёша", "Маша", "Никита", "Оля", "Паша", "Рита", "Саша", "Таня", "Уля", "Федя",
            "Христя", "Юра", "Яна", "Остап", "Богдана", "Тарас", "Оксана", "Степан", "Злата", "Матвей",
        };

        [MenuItem("Survival Life/Create Survivor Settings")]
        private static void CreateMenu()
        {
            Selection.activeObject = GetOrCreateSettings();
        }

        /// <summary>Сутки базы (Data/Survivors/DayCycleSettings.asset): создать, если нет.</summary>
        public static DayCycleSettings GetOrCreateDayCycle()
        {
            var settings = AssetDatabase.LoadAssetAtPath<DayCycleSettings>(DayCyclePath);
            if (settings != null)
            {
                return settings;
            }
            EnsureFolder();
            settings = ScriptableObject.CreateInstance<DayCycleSettings>();
            AssetDatabase.CreateAsset(settings, DayCyclePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + DayCyclePath);
            return settings;
        }

        /// <summary>
        /// Вылазки (Data/Survivors/ExpeditionSettings.asset) и их добыча (Data/Survivors/ExpeditionLoot/LT_Exp_*.asset):
        /// создать, если нет; маршруты — на все локации с боссом, которых ещё нет в списке.
        /// </summary>
        public static ExpeditionSettings GetOrCreateExpeditions()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ExpeditionSettings>(ExpeditionsPath);
            bool created = settings == null;
            if (created)
            {
                EnsureFolder();
                settings = ScriptableObject.CreateInstance<ExpeditionSettings>();
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            var locations = AssetDatabase.LoadAssetAtPath<SurvivalLife.Core.LocationDatabase>(LocationDatabasePath);
            bool changed = false;
            if (items != null && locations != null)
            {
                foreach (SurvivalLife.Core.LocationData location in locations.Locations)
                {
                    if (location == null || string.IsNullOrEmpty(location.bossNameKey) || settings.RouteTo(location.id) != null)
                    {
                        continue;
                    }
                    ExpeditionRoute route = DefaultRoute(location, items);
                    if (route != null)
                    {
                        settings.routes.Add(route);
                        changed = true;
                    }
                }
                settings.routes.Sort((a, b) => (a.location != null ? a.location.order : 0).CompareTo(b.location != null ? b.location.order : 0));
            }
            if (created)
            {
                AssetDatabase.CreateAsset(settings, ExpeditionsPath);
                Debug.Log("[Survival Life] Создан " + ExpeditionsPath);
            }
            else if (changed)
            {
                EditorUtility.SetDirty(settings);
            }
            AssetDatabase.SaveAssets();
            return settings;
        }

        /// <summary>Маршрут по умолчанию: часы, шанс ранения и добыча — по характеру локации.</summary>
        private static ExpeditionRoute DefaultRoute(SurvivalLife.Core.LocationData location, ItemDatabase items)
        {
            (string id, int min, int max, float weight)[] loot;
            float hours;
            float injury;
            int minRolls = 3, maxRolls = 4;
            switch (location.id)
            {
                case "junkyard":
                    hours = 4f; injury = 0.3f;
                    loot = new[] { ("metal", 2, 4, 3f), ("parts", 1, 2, 2f), ("wood", 2, 4, 2f), ("assault_rifle_fragment", 1, 1, 0.3f) };
                    break;
                case "meat_plant":
                    hours = 5f; injury = 0.35f;
                    loot = new[] { ("food_can", 2, 3, 3f), ("cloth", 1, 3, 2f), ("fuel", 1, 1, 1f) };
                    break;
                case "hospital":
                    hours = 6f; injury = 0.4f; minRolls = 3; maxRolls = 3;
                    loot = new[] { ("bandage", 1, 2, 3f), ("medkit", 1, 1, 1f), ("cloth", 2, 3, 2f) };
                    break;
                case "oil_depot":
                    hours = 6f; injury = 0.4f;
                    loot = new[] { ("fuel", 2, 3, 3f), ("metal", 2, 3, 2f), ("parts", 1, 1, 1f) };
                    break;
                case "treatment_plant":
                    hours = 7f; injury = 0.45f;
                    loot = new[] { ("water", 2, 4, 3f), ("parts", 1, 2, 2f), ("metal", 1, 2, 1f) };
                    break;
                case "amusement_park":
                    hours = 8f; injury = 0.5f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("wood", 2, 4, 2f), ("cloth", 2, 3, 2f), ("parts", 1, 2, 2f), ("ammo_pistol", 6, 12, 1f) };
                    break;
                default:
                    hours = 6f; injury = 0.4f;
                    loot = new[] { ("metal", 1, 3, 2f), ("wood", 1, 3, 2f), ("cloth", 1, 2, 1f) };
                    break;
            }
            if (!AssetDatabase.IsValidFolder(ExpeditionLootFolder))
            {
                AssetDatabase.CreateFolder(Folder, "ExpeditionLoot");
            }
            string path = ExpeditionLootFolder + "/LT_Exp_" + location.id + ".asset";
            var table = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LootTable>();
                table.minRolls = minRolls;
                table.maxRolls = maxRolls;
                foreach (var (id, min, max, weight) in loot)
                {
                    ItemData item = items.GetById(id);
                    if (item != null)
                    {
                        table.entries.Add(new LootTable.Entry { item = item, minAmount = min, maxAmount = max, weight = weight });
                    }
                }
                AssetDatabase.CreateAsset(table, path);
            }
            return new ExpeditionRoute { location = location, hours = hours, loot = table, injuryChance = injury };
        }

        /// <summary>Реплики выживших (Data/Survivors/SurvivorChatter.asset): создать, если нет; пустые списки — заполнить.</summary>
        public static SurvivorChatter GetOrCreateChatter()
        {
            var chatter = AssetDatabase.LoadAssetAtPath<SurvivorChatter>(ChatterPath);
            bool created = chatter == null;
            if (created)
            {
                EnsureFolder();
                chatter = ScriptableObject.CreateInstance<SurvivorChatter>();
            }
            bool changed = Fill(chatter.workKeys, "work", WorkLines) | Fill(chatter.replyKeys, "reply", ReplyLines) |
                           Fill(chatter.unhappyKeys, "unhappy", UnhappyLines) | Fill(chatter.sleepKeys, "sleep", SleepLines) |
                           Fill(chatter.guardKeys, "guard", GuardLines);
            if (created)
            {
                AssetDatabase.CreateAsset(chatter, ChatterPath);
                Debug.Log("[Survival Life] Создан " + ChatterPath);
            }
            else if (changed)
            {
                EditorUtility.SetDirty(chatter);
            }
            AssetDatabase.SaveAssets();
            return chatter;
        }

        private static bool Fill(List<string> keys, string topic, int count)
        {
            if (keys.Count > 0)
            {
                return false;
            }
            for (int i = 1; i <= count; i++)
            {
                keys.Add("chatter." + topic + "." + i);
            }
            return true;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Survivors");
            }
        }

        public static SurvivorSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SurvivorSettings>(SettingsPath);
            if (settings != null)
            {
                // Поля, добавленные позже (настройки в Inspector не трогаем — только пустые)
                var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
                bool dirty = false;
                if (settings.fuel == null)
                {
                    settings.fuel = db != null ? db.GetById("fuel") : null;
                    dirty = true;
                }
                if (settings.gear.Count == 0)
                {
                    FillGear(settings, db);
                    dirty = settings.gear.Count > 0 || dirty;
                }
                if (dirty)
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }
                return settings;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Survivors");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            settings = ScriptableObject.CreateInstance<SurvivorSettings>();
            settings.food = items != null ? items.GetById("food_can") : null;
            settings.water = items != null ? items.GetById("water") : null;
            settings.fuel = items != null ? items.GetById("fuel") : null;
            settings.names = new List<string>(DefaultNames);
            FillGear(settings, items);
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + SettingsPath);
            return settings;
        }

        /// <summary>Бонусы вещей выжившим по умолчанию: экипировка мародёра — +1 к стату, оружие — меткость/сила и сила в охране.</summary>
        private static void FillGear(SurvivorSettings settings, ItemDatabase items)
        {
            if (items == null)
            {
                return;
            }
            void Add(string id, SurvivorStat stat, int bonus, int guardPower)
            {
                ItemData item = items.GetById(id);
                if (item != null)
                {
                    settings.gear.Add(new SurvivorGearBonus { item = item, stat = stat, bonus = bonus, guardPower = guardPower });
                }
            }
            Add("helmet_scavenger", SurvivorStat.Wits, 1, 0);
            Add("armor_scavenger", SurvivorStat.Strength, 1, 0);
            Add("pants_scavenger", SurvivorStat.Endurance, 1, 0);
            Add("boots_scavenger", SurvivorStat.Endurance, 1, 0);
            Add("pistol", SurvivorStat.Aim, 1, 2);
            Add("shotgun", SurvivorStat.Strength, 1, 4);
            Add("uzi_dual", SurvivorStat.Aim, 1, 4);
            Add("rifle", SurvivorStat.Aim, 2, 5);
            Add("assault_rifle", SurvivorStat.Aim, 2, 6);
        }
    }
}
