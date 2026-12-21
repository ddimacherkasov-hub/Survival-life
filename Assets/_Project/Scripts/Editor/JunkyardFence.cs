using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ржавый сетчатый забор Свалки (Art/Models/Props/ChainFence, исходники — RaidProps/ChainFence).
    /// 23 кубика ограды (периметр, перегородки районов, арена Бугая) остаются невидимыми коллайдерами для движения,
    /// пуль и NavMesh толщиной 0,3 м (по сетке). Поверх ставятся пролёты по 3 м (варианты A/B/C) и концевой столб.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Fences.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ChainFenceFolder = "Assets/_Project/Art/Models/Props/ChainFence/";
        private const float ChainSpan = 3f;     // длина пролёта модели между столбами
        private const float ChainHeight = 2.2f; // высота модели до верхней трубы
        private const string ChainRunSuffix = "_Chain";
        private const float ChainColliderThickness = 0.3f; // столбы и сетка; раньше кубики были 0,6–1 м

        [MenuItem("Survival Life/Models/Dress Junkyard Fences")]
        public static void DressJunkyardFencesInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int spans = DressJunkFences(environment.transform);
            PrebakeNavMesh(JunkyardScenePath); // коллайдеры ограды стали тоньше — пересобираем навигацию
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: сетчатый забор — пролётов " + spans + ".");
        }

        /// <summary>Заменяет вид кубиков ограды пролётами сетки. Повторный вызов пересобирает пролёты.</summary>
        private static int DressJunkFences(Transform environment)
        {
            var prefabs = new Dictionary<string, GameObject>();
            foreach (string id in new[] { "Fence_A", "Fence_B", "Fence_C", "Fence_Post" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChainFenceFolder + id + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + ChainFenceFolder + id + ".prefab");
                prefabs[id] = prefab;
            }
            // Пролёт держит свой столб на одном конце (сторона зависит от осей FBX); свободный конец ряда закрывает Fence_Post.
            var lod0 = prefabs["Fence_A"].GetComponent<LODGroup>().GetLODs()[0].renderers[0].GetComponent<MeshFilter>().sharedMesh;
            float postSide = Mathf.Sign(lod0.bounds.center.x);

            var pieces = new List<Transform>();
            var old = new List<GameObject>();
            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(ChainRunSuffix))
                    old.Add(t.gameObject);
                else if ((t.name.StartsWith("Fence_") || t.name.StartsWith("Divider_") || t.name.StartsWith("ArenaFence_"))
                         && t.GetComponent<BoxCollider>() && t.GetComponent<MeshRenderer>())
                    pieces.Add(t);
            }
            foreach (var g in old)
                Object.DestroyImmediate(g);
            if (pieces.Count != 23)
                Debug.LogWarning("[Survival Life] Свалка: ожидалось 23 участка ограды, найдено " + pieces.Count + ".");

            int spans = 0;
            foreach (var piece in pieces)
            {
                // Свой генератор на участок: не трогаем общий rng, от которого зависит добыча и расстановка.
                var rnd = new System.Random(StableHash(piece.name));
                Vector3 size = piece.lossyScale;
                bool alongX = size.x >= size.z;
                float length = alongX ? size.x : size.z;
                int n = Mathf.Max(1, Mathf.RoundToInt(length / ChainSpan));
                float stretch = length / (n * ChainSpan);
                float lift = Mathf.Max(1f, size.y / ChainHeight); // периметр 2,5 м и арена 3 м выше перегородок

                var run = new GameObject(piece.name + ChainRunSuffix).transform;
                run.SetParent(piece.parent, false);
                Vector3 center = piece.localPosition;
                run.localPosition = new Vector3(center.x, center.y - size.y * 0.5f, center.z);
                run.localRotation = Quaternion.Euler(0f, alongX ? 0f : -90f, 0f); // локальная X ряда идёт вдоль забора
                run.gameObject.isStatic = true;

                string prev = "";
                for (int i = 0; i < n; i++)
                {
                    prev = PickChainSpan(rnd, prev);
                    var span = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prev], run);
                    span.transform.localPosition = new Vector3((i + 0.5f - n * 0.5f) * ChainSpan * stretch, 0f, 0f);
                    span.transform.localScale = new Vector3(stretch, lift, 1f);
                    MarkStatic(span);
                    spans++;
                }
                var post = (GameObject)PrefabUtility.InstantiatePrefab(prefabs["Fence_Post"], run);
                post.transform.localPosition = new Vector3(-postSide * n * 0.5f * ChainSpan * stretch, 0f, 0f);
                post.transform.localScale = new Vector3(1f, lift, 1f);
                MarkStatic(post);

                // Кубик остаётся невидимым коллайдером для движения, пуль и NavMesh, толщиной как сетка со столбами.
                piece.GetComponent<MeshRenderer>().enabled = false;
                var box = piece.GetComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = alongX
                    ? new Vector3(1f, 1f, Mathf.Min(1f, ChainColliderThickness / size.z))
                    : new Vector3(Mathf.Min(1f, ChainColliderThickness / size.x), 1f, 1f);
            }
            return spans;
        }

        /// <summary>Чаще всего целая провисшая сетка, реже заплатки и пролом; два пролома подряд не ставим.</summary>
        private static string PickChainSpan(System.Random rnd, string prev)
        {
            while (true)
            {
                double r = rnd.NextDouble();
                string id = r < 0.58 ? "Fence_A" : r < 0.82 ? "Fence_C" : "Fence_B";
                if (id != prev || id == "Fence_A")
                    return id;
            }
        }

        private static void MarkStatic(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = true;
        }

        /// <summary>Стабильный хеш строки (string.GetHashCode разный от запуска к запуску).</summary>
        private static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s)
                    h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }
    }
}
