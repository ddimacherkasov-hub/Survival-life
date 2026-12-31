using System.Linq;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Сюжет Научного комплекса: локация и задания (недостающие), страницы журнала Хейла и все шесть сцен в списке сцен игры.
    /// Меню: Survival Life → Science → Build Story. Правила — <see cref="LabStory"/>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // −1 погрузчики, −2 детская спальня, −3 архив, −4 пост перед стеклом
        private static readonly Vector3[] HalePages = { new Vector3(26f, 0f, 11f), new Vector3(-8f, 0f, 7f), new Vector3(-24f, 0f, 35f), new Vector3(-3f, 0f, 38f) };

        [MenuItem("Survival Life/Science/Build Story (задания и журнал)")]
        public static void BuildScienceStory()
        {
            LocationsMenu.CreateDefaultLocations();
            QuestsMenu.CreateDefaultQuests();
            BuildHaleLog();
            AddSceneToBuildSettings(LabScenePath);
            foreach (int floor in Enumerable.Range(1, LabFloors.Count))
                AddSceneToBuildSettings("Assets/_Project/Scenes/" + LabFloors.Scene(floor) + ".unity");
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Карьер-4: сюжет собран, сцен в игре " + EditorBuildSettings.scenes.Length + ".");
        }

        private static void BuildHaleLog()
        {
            var root = new GameObject("HaleLog", typeof(HaleLog));
            var page = new GameObject("Page").transform;
            page.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Props/Works/works_log.fbx"));
            model.transform.SetParent(page, false);
            model.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            model.transform.localRotation = Quaternion.Euler(0f, 40f, 0f) * model.transform.localRotation;
            model.transform.localScale *= 1.5f;
            GroundItemsMenu.AddHalo(page);
            page.Find("Halo").localPosition = new Vector3(0f, 0.05f, 0f);
            root.GetComponent<HaleLog>().SetupInEditor(HalePages, page);
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/_Project/Resources/HaleLog.prefab");
            Object.DestroyImmediate(root);
        }
    }
}
