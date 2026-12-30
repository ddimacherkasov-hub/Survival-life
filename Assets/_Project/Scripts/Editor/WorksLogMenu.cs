using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>Survival Life → Raid → Build Works Log: страницы журнала для задания завода (<see cref="WorksLog"/>).</summary>
    public static class WorksLogMenu
    {
        private const string Model = "Assets/_Project/Art/Models/Props/Works/works_log.fbx";
        private const string Prefab = "Assets/_Project/Resources/WorksLog.prefab";

        // Проходная, химический цех, котельная: три разных конца завода
        private static readonly Vector3[] Spots = { new Vector3(-105f, 0f, -228f), new Vector3(-20f, 0f, 4f), new Vector3(-29.5f, 0f, -82.5f) };

        [MenuItem("Survival Life/Raid/Build Works Log")]
        public static void Build()
        {
            var root = new GameObject("WorksLog", typeof(WorksLog));
            var page = new GameObject("Page");
            page.transform.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            model.transform.SetParent(page.transform, false);
            model.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            model.transform.localScale *= 1.5f;
            GroundItemsMenu.AddHalo(page.transform);
            page.transform.Find("Halo").localPosition = new Vector3(0f, 0.05f, 0f);
            root.GetComponent<WorksLog>().SetupInEditor(Spots, page);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            string icon = "Assets/_Project/Resources/UI/MapIcons/page.png";
            if (AssetImporter.GetAtPath(icon) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            Debug.Log("[Works] Журнал смены собран");
        }
    }
}
