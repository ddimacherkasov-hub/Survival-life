using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Главное меню: сцена MainMenu (первая в Build Settings) — лагерь деда на закате из настоящих моделей базы (MainMenuFarm.cs).
    /// Интерфейс строит <see cref="MainMenuScreen"/>.
    /// Ещё создаёт Resources/GraphicsPresets.asset (пресеты графики для настроек) и даёт паузу рейду и базе.
    /// Меню: Survival Life → Create Main Menu Scene.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string GraphicsPresetsPath = "Assets/_Project/Resources/GraphicsPresets.asset";

        [MenuItem("Survival Life/Create Main Menu Scene")]
        public static void CreateMainMenuScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EnsureGraphicsPresets();
            ComicMenu.EnsureComics();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            BuildMenuFarm(scene);

            // SessionBootstrap тут не нужен: прохождение открывает база, когда игрок его выбрал
            new GameObject("MainMenu").AddComponent<MainMenuScreen>().SetupInEditor(
                AssetDatabase.LoadAssetAtPath<LocationDatabase>("Assets/_Project/Data/Locations/LocationDatabase.asset"),
                AssetDatabase.LoadAssetAtPath<QuestDatabase>("Assets/_Project/Data/Quests/QuestDatabase.asset"),
                AssetDatabase.LoadAssetAtPath<DayCycleSettings>("Assets/_Project/Data/Survivors/DayCycleSettings.asset"),
                AssetDatabase.LoadAssetAtPath<SeasonSettings>("Assets/_Project/Data/Seasons/SeasonSettings.asset"));
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AddSceneToBuildSettingsFirst(MainMenuScenePath);
            Debug.Log("[Survival Life] Главное меню создано: " + MainMenuScenePath + " (первая сцена в Build Settings). Нажми Play.");
        }

        /// <summary>Пауза на сцене (рейд — выход = провал рейда; база — сохранить и выйти, Esc там не трогаем).</summary>
        internal static void AddPauseMenu(bool isRaid)
        {
            var pause = new GameObject("PauseMenu").AddComponent<PauseMenu>();
            var so = new SerializedObject(pause);
            so.FindProperty("isRaid").boolValue = isRaid;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Обучение в рейде (10А, шаги 1–2): карточка Вилли, рамка у кнопок, стрелка к ящику и выходу.</summary>
        private static void AddRaidTutorial(List<ExtractionZone> exits)
        {
            var tutorial = new GameObject("RaidTutorial").AddComponent<RaidTutorial>();
            var so = new SerializedObject(tutorial);
            SerializedProperty arr = so.FindProperty("exits");
            arr.arraySize = exits.Count;
            for (int i = 0; i < exits.Count; i++)
            {
                arr.GetArrayElementAtIndex(i).objectReferenceValue = exits[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureGraphicsPresets()
        {
            if (AssetDatabase.LoadAssetAtPath<GraphicsPresets>(GraphicsPresetsPath) != null)
            {
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GraphicsPresets>(), GraphicsPresetsPath);
            AssetDatabase.SaveAssets();
        }

        private static void AddSceneToBuildSettingsFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true)); // с меню стартует игра
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
