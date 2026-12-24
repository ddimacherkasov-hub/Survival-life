using System.Collections.Generic;
using SurvivalLife.Core;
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
            EnsureIntro();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>().SetDatabaseInEditor(GetItemDatabase());

            BuildMenuFarm(scene);

            new GameObject("MainMenu").AddComponent<MainMenuScreen>();
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AddSceneToBuildSettingsFirst(MainMenuScenePath);
            Debug.Log("[Survival Life] Главное меню создано: " + MainMenuScenePath + " (первая сцена в Build Settings). Нажми Play.");
        }

        /// <summary>Пауза на сцене (рейд — выход = провал рейда; база — сохранить и выйти, Esc там не трогаем).</summary>
        internal static void AddPauseMenu(bool isRaid, bool escapeOpens)
        {
            var pause = new GameObject("PauseMenu").AddComponent<PauseMenu>();
            var so = new SerializedObject(pause);
            so.FindProperty("isRaid").boolValue = isRaid;
            so.FindProperty("escapeOpens").boolValue = escapeOpens;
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

        private const string IntroPath = "Assets/_Project/Resources/Intro.asset";

        /// <summary>Вступление при новой игре (тексты — ключи intro.*; картинки комикса — позже, в Inspector).</summary>
        [MenuItem("Survival Life/Create Intro (story)")]
        public static void EnsureIntro()
        {
            if (AssetDatabase.LoadAssetAtPath<IntroData>(IntroPath) != null)
            {
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }
            var intro = ScriptableObject.CreateInstance<IntroData>();
            var light = new Color(0.92f, 0.9f, 0.85f);
            intro.slides.Add(new IntroSlide { textKey = "intro.1", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.2", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.3", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.4", textColor = new Color(0.85f, 0.12f, 0.1f), big = true, flash = true });
            intro.slides.Add(new IntroSlide { textKey = "intro.5", textColor = light });
            AssetDatabase.CreateAsset(intro, IntroPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Вступление создано: " + IntroPath);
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
