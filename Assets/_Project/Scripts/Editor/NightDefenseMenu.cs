using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Бой с ордой на базе. Меню Survival Life → Night Defense → Build Kit собирает рейдового героя с HUD и кнопками в
    /// Resources/NightDefenseKit.prefab прямо из сцены Raid_Prototype и дописывает состав орды в NightAttackSettings
    /// (если он пустой). Поменялся герой рейда — запустить ещё раз. Сцены не трогает.
    /// </summary>
    public static class NightDefenseMenu
    {
        private const string RaidScene = "Assets/_Project/Scenes/Raid_Prototype.unity";
        private const string KitPath = "Assets/_Project/Resources/NightDefenseKit.prefab";
        private const string SettingsPath = "Assets/_Project/Data/Defense/NightAttackSettings.asset";
        private const string Prefabs = "Assets/_Project/Prefabs/";

        [MenuItem("Survival Life/Night Defense/Build Kit")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(RaidScene, OpenSceneMode.Additive);
            try
            {
                var kit = new GameObject("NightDefenseKit");
                SceneManager.MoveGameObjectToScene(kit, scene);
                var canvases = new List<Canvas>();
                GameObject hero = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name != "Player" && root.name != "HUD" && root.name != "TouchControls" && root.name != "AimTargetMarker")
                    {
                        continue;
                    }
                    root.transform.SetParent(kit.transform, true);
                    if (root.name == "Player")
                    {
                        hero = root;
                    }
                    else if (root.TryGetComponent(out Canvas canvas))
                    {
                        canvases.Add(canvas);
                    }
                }
                canvases.Sort((a, b) => (a.name == "HUD" ? 0 : 1).CompareTo(b.name == "HUD" ? 0 : 1));
                // Чего на базе нет: провал рейда, опыт до выхода, обыск, выходы, рюкзак
                Remove<PlayerDeath>(kit);
                Remove<RaidXp>(kit);
                Remove<ExtractionPointer>(kit);
                Remove<SearchProgressHud>(kit);
                foreach (string name in new[] { "ExitArrow", "ExtractionText", "SearchBar", "BagButton" })
                {
                    foreach (Transform part in kit.GetComponentsInChildren<Transform>(true))
                    {
                        if (part != null && part.name == name)
                        {
                            Object.DestroyImmediate(part.gameObject);
                            break;
                        }
                    }
                }
                hero.transform.position = Vector3.up;
                var home = new SerializedObject(hero.GetComponent<PlayerMovement>());
                home.FindProperty("cameraTransform").objectReferenceValue = null; // камера у базы своя
                home.ApplyModifiedPropertiesWithoutUndo();
                kit.AddComponent<NightDefenseKit>().SetupInEditor(hero, canvases.ToArray());
                PrefabUtility.SaveAsPrefabAsset(kit, KitPath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true); // сама сцена рейда не изменилась
            }
            FillHorde();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Собран " + KitPath);
        }

        private static void Remove<T>(GameObject root) where T : Component
        {
            foreach (T part in root.GetComponentsInChildren<T>(true))
            {
                Object.DestroyImmediate(part);
            }
        }

        /// <summary>Состав орды — только если ещё не задан: числа потом правят в ассете.</summary>
        private static void FillHorde()
        {
            var settings = AssetDatabase.LoadAssetAtPath<NightAttackSettings>(SettingsPath);
            if (settings.horde.Count == 0)
            {
                Add(settings, "P_Zombie_Walker", 1f, 1f);
                Add(settings, "P_Zombie_Runner", 0.3f, 0.7f);
                Add(settings, "P_Zombie_Police", 0.05f, 0.35f);
                Add(settings, "P_Zombie_Armored", 0f, 0.12f);
                Add(settings, "P_Zombie_Brute", 0f, 0.08f);
            }
            EditorUtility.SetDirty(settings);
        }

        private static void Add(NightAttackSettings settings, string prefab, float weight, float fullWeight)
        {
            settings.horde.Add(new HordeMember
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab"), weight = weight, fullWeight = fullWeight,
            });
        }
    }
}
