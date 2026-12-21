using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Укрытия из мешков в лагере мародёров Свалки (Art/Models/Props/Sandbags, исходники — RaidProps/Sandbags): секции по 2 м
    /// и торцы по 1 м поверх кубиков Sandbags. Кубики остаются невидимыми коллайдерами 1,6 × 1,2 м, движение, пули и NavMesh
    /// не меняются. Лицевая сторона секций обращена к игровой камере. Мешки Карьера и Больницы не затронуты.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Sandbags.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string SandbagFolder = "Assets/_Project/Art/Models/Props/Sandbags/";
        private const string SandbagRunName = "Sandbags_Model";

        /// <summary>Порядок секций слева направо по длине укрытия в метрах (секций на две меньше, чем метров пополам).</summary>
        private static readonly Dictionary<int, string[]> SandbagRuns = new()
        {
            [18] = new[] { "A", "Wire", "Board", "B", "Torn", "Slit", "Wire", "Sheet" },
            [16] = new[] { "Tarp", "B", "Slit", "A", "Sheet", "Wire", "Torn" },
            [14] = new[] { "B", "Sheet", "A", "Tarp", "Slit", "Wire" },
        };

        [MenuItem("Survival Life/Models/Dress Junkyard Sandbags")]
        public static void DressJunkyardSandbagsInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkSandbags(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: укрытия из мешков — " + count + ".");
        }

        /// <summary>Заменяет вид кубиков Sandbags секциями. Повторный вызов пересобирает.</summary>
        private static int DressJunkSandbags(Transform environment)
        {
            Transform camp = environment.Find("MarauderCamp");
            if (!camp)
                throw new System.InvalidOperationException("No MarauderCamp district in the junkyard environment");
            foreach (Transform old in camp.Cast<Transform>().Where(t => t.name == SandbagRunName).ToList())
                Object.DestroyImmediate(old.gameObject);

            var walls = camp.Cast<Transform>().Where(t => t.name == "Sandbags").ToList();
            foreach (Transform wall in walls)
            {
                int length = Mathf.RoundToInt(wall.lossyScale.x);
                if (!SandbagRuns.TryGetValue(length, out string[] ids))
                    ids = Enumerable.Range(0, Mathf.Max(0, length / 2 - 1)).Select(i => i % 2 == 0 ? "A" : "B").ToArray();

                var run = new GameObject(SandbagRunName).transform;
                run.SetParent(camp, false);
                run.position = new Vector3(wall.position.x, 0f, wall.position.z);
                run.rotation = Quaternion.LookRotation(Mathf.Abs(wall.right.x) > 0.7f ? Vector3.back : Vector3.left); // к камере
                PlaceSandbags("EndL", -length * 0.5f + 0.5f, run);
                for (int i = 0; i < ids.Length; i++)
                    PlaceSandbags(ids[i], -length * 0.5f + 2f + i * 2f, run);
                PlaceSandbags("EndR", length * 0.5f - 0.5f, run);
                MarkStatic(run.gameObject);
                wall.GetComponent<MeshRenderer>().enabled = false; // коллайдер остаётся
            }
            return walls.Count;
        }

        private static void PlaceSandbags(string id, float x, Transform run)
        {
            string path = SandbagFolder + "Bags_" + id + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab)
                throw new System.InvalidOperationException("Missing " + path);
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, run);
            piece.transform.localPosition = new Vector3(-x, 0f, 0f);
        }
    }
}
