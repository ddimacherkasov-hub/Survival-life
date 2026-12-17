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

        public static SurvivorSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SurvivorSettings>(SettingsPath);
            if (settings != null)
            {
                // Поля, добавленные позже (настройки в Inspector не трогаем — только пустые)
                if (settings.fuel == null)
                {
                    var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
                    settings.fuel = db != null ? db.GetById("fuel") : null;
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
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + SettingsPath);
            return settings;
        }
    }
}
