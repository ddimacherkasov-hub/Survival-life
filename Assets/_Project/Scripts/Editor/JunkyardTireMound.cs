using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Горы покрышек Свалки (Art/Models/Props/TireMound, исходники — RaidProps/TireMound).
    /// Ступенчатые цилиндры Layer_k у TireMound_1…7 остаются невидимыми коллайдерами (движение, пули, NavMesh не меняются),
    /// поверх ставится модель горы из наших шин: низкая A на трёхъярусную гору, высокие B и C по очереди на четырёхъярусные.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Tire Mounds.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string TireMoundFolder = "Assets/_Project/Art/Models/Props/TireMound/";
        private const string TireMoundPrefix = "TireMound_";

        [MenuItem("Survival Life/Models/Dress Junkyard Tire Mounds")]
        public static void DressJunkyardTireMoundsInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkTireMounds(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: горы покрышек — " + count + ".");
        }

        /// <summary>Заменяет вид ступенчатых цилиндров моделями гор. Повторный вызов пересобирает модели.</summary>
        private static int DressJunkTireMounds(Transform environment)
        {
            var prefabs = new Dictionary<string, GameObject>();
            foreach (string id in new[] { "TireMound_A", "TireMound_B", "TireMound_C" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TireMoundFolder + id + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + TireMoundFolder + id + ".prefab");
                prefabs[id] = prefab;
            }

            var mounds = environment.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith(TireMoundPrefix) && t.Find("Layer_0") && int.TryParse(t.name.Substring(TireMoundPrefix.Length), out _))
                .OrderBy(t => int.Parse(t.name.Substring(TireMoundPrefix.Length)))
                .ToList();
            if (mounds.Count != 7)
                Debug.LogWarning("[Survival Life] Свалка: ожидалось 7 гор покрышек, найдено " + mounds.Count + ".");

            int tall = 0;
            foreach (var mound in mounds)
            {
                var layers = new List<Transform>();
                var old = new List<GameObject>();
                foreach (Transform child in mound)
                {
                    if (child.name.StartsWith("Layer_"))
                        layers.Add(child);
                    else if (prefabs.ContainsKey(child.name))
                        old.Add(child.gameObject);
                }
                foreach (var g in old)
                    Object.DestroyImmediate(g);

                // Без общего rng: поворот и форма зависят только от номера и числа ярусов.
                int index = int.Parse(mound.name.Substring(TireMoundPrefix.Length));
                string id = layers.Count <= 3 ? "TireMound_A" : (tall++ % 2 == 0 ? "TireMound_B" : "TireMound_C");
                var heap = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[id], mound);
                heap.transform.localPosition = Vector3.zero;
                heap.transform.localRotation = Quaternion.Euler(0f, index * 137.5f % 360f, 0f);
                MarkStatic(heap);

                foreach (var layer in layers)
                {
                    var r = layer.GetComponent<MeshRenderer>();
                    if (r)
                        r.enabled = false; // коллайдер яруса остаётся как был
                }
            }
            return mounds.Count;
        }
    }
}
