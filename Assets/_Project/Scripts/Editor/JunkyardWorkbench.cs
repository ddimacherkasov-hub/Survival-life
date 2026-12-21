using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Верстаки автосервиса Свалки (Art/Models/Props/Workbench, исходники — RaidProps/Workbench).
    /// Кубики Workbench_0…3 гаража (4 × 0,9 × 1,2 м) остаются невидимыми коллайдерами того же размера, что и стол;
    /// поверх ставятся четыре разные модели Bench_A…D. Середина столешниц пустая — на Workbench_2 может лежать ключ от тайника.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Workbenches.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string WorkbenchFolder = "Assets/_Project/Art/Models/Props/Workbench/";
        private const string WorkbenchPrefix = "Workbench_";
        private const string WorkbenchModelSuffix = "_Model";

        [MenuItem("Survival Life/Models/Dress Junkyard Workbenches")]
        public static void DressJunkyardWorkbenchesInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkWorkbenches(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: верстаки — " + count + ".");
        }

        /// <summary>Заменяет вид кубиков верстаков моделями. Повторный вызов пересобирает модели.</summary>
        private static int DressJunkWorkbenches(Transform environment)
        {
            Transform garage = environment.Find("AutoService/Garage");
            if (!garage)
                throw new System.InvalidOperationException("No AutoService/Garage in the junkyard environment");
            foreach (var old in garage.Cast<Transform>().Where(t => t.name.StartsWith(WorkbenchPrefix) && t.name.EndsWith(WorkbenchModelSuffix)).ToList())
                Object.DestroyImmediate(old.gameObject);

            string[] ids = { "Bench_A", "Bench_B", "Bench_C", "Bench_D" };
            int count = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                Transform box = garage.Find(WorkbenchPrefix + i);
                if (!box)
                {
                    Debug.LogWarning("[Survival Life] Свалка: нет верстака " + WorkbenchPrefix + i + ".");
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorkbenchFolder + ids[i] + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + WorkbenchFolder + ids[i] + ".prefab");

                // Рядом с кубиком, а не внутри: у кубика неравномерный масштаб.
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, garage);
                model.name = box.name + WorkbenchModelSuffix;
                Vector3 p = box.localPosition;
                model.transform.localPosition = new Vector3(p.x, p.y - box.localScale.y * 0.5f, p.z);
                model.transform.localRotation = Quaternion.identity; // перед модели смотрит на −Z, спина к стене гаража
                MarkStatic(model);
                box.GetComponent<MeshRenderer>().enabled = false;    // коллайдер остаётся
                count++;
            }
            return count;
        }
    }
}
