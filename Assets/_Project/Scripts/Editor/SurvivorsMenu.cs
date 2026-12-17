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
