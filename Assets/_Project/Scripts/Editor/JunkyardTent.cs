using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Палатки лагеря мародёров Свалки (Art/Models/Props/MarauderTent, исходники — RaidProps/MarauderTent).
    /// Наклонные стенки Side_L / Side_R у Tent_1…4 остаются невидимыми коллайдерами (движение, пули, NavMesh не меняются):
    /// брезент модели лежит внутри их толщины, оба торца открыты, как и раньше. Варианты A, B, C и снова A.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Tents.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string TentFolder = "Assets/_Project/Art/Models/Props/MarauderTent/";
        private static readonly string[] TentVariants = { "Tent_A", "Tent_B", "Tent_C", "Tent_A" };

        [MenuItem("Survival Life/Models/Dress Junkyard Tents")]
        public static void DressJunkyardTentsInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkTents(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: палатки мародёров — " + count + ".");
        }

        /// <summary>Ставит модель палатки в каждый Tent_N лагеря. Повторный вызов пересобирает.</summary>
        private static int DressJunkTents(Transform environment)
        {
            Transform camp = environment.Find("MarauderCamp");
            if (!camp)
                throw new System.InvalidOperationException("No MarauderCamp district in the junkyard environment");
            int count = 0;
            for (int i = 0; i < 16; i++)
            {
                Transform tent = camp.Find("Tent_" + (i + 1));
                if (!tent)
                    break;
                Transform left = tent.Find("Side_L"), right = tent.Find("Side_R");
                if (!left || !right)
                    continue;
                for (int c = tent.childCount - 1; c >= 0; c--)
                {
                    var child = tent.GetChild(c);
                    if (child.name.StartsWith("Tent_"))
                        Object.DestroyImmediate(child.gameObject);
                }
                string id = TentVariants[i % TentVariants.Length];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TentFolder + id + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + TentFolder + id + ".prefab");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, tent);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                MarkStatic(model);
                left.GetComponent<MeshRenderer>().enabled = false;   // коллайдеры стенок остаются как были
                right.GetComponent<MeshRenderer>().enabled = false;
                count++;
            }
            return count;
        }
    }
}
