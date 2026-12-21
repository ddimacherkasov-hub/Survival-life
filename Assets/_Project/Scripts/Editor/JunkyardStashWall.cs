using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стены тайника Свалки (Art/Models/Props/StashWall, исходники — RaidProps/StashWall): бетонные плиты с ромбами,
    /// сверху профлист на сварной раме и колючка, наклонённая наружу. Пять кубиков StashWall_* района Stash остаются
    /// невидимыми коллайдерами для движения, пуль и NavMesh, но толщиной 0,3 м, как плита со столбами (было 0,6 м). Секции по 4 м (A целая, B со сколом, C с заплаткой),
    /// столб Wall_Post на каждом стыке, в углах двора — один общий.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Stash Walls.
    /// Тайники других локаций строит тот же StashBuilder, их стены здесь не трогаются.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string StashWallFolder = "Assets/_Project/Art/Models/Props/StashWall/";
        private const float StashSection = 4f;
        private const float StashWallHeight = 3f;
        private const string StashRunSuffix = "_Wall";
        private const float StashColliderThickness = 0.3f; // плита 0,14 м и столбы 0,26 м; кубики были 0,6 м

        [MenuItem("Survival Life/Models/Dress Junkyard Stash Walls")]
        public static void DressJunkyardStashWallsInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int sections = DressJunkStashWalls(environment.transform);
            PrebakeNavMesh(JunkyardScenePath); // стены стали тоньше — пересобираем навигацию
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: стены тайника — секций " + sections + ".");
        }

        /// <summary>Заменяет вид кубиков стен тайника секциями. Повторный вызов пересобирает секции.</summary>
        private static int DressJunkStashWalls(Transform environment)
        {
            var prefabs = new Dictionary<string, GameObject>();
            foreach (string id in new[] { "Wall_A", "Wall_B", "Wall_C", "Wall_Post" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StashWallFolder + id + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + StashWallFolder + id + ".prefab");
                prefabs[id] = prefab;
            }
            // Колючка наклонена к внешней стороне; после осей FBX это локальная ±Z — берём знак по столбу.
            var postMesh = prefabs["Wall_Post"].GetComponent<LODGroup>().GetLODs()[0].renderers[0].GetComponent<MeshFilter>().sharedMesh;
            float outSign = Mathf.Sign(postMesh.bounds.center.z);

            Transform district = environment.Find("Stash");
            if (!district)
                throw new System.InvalidOperationException("No Stash district in the junkyard environment");
            var walls = new List<Transform>();
            var old = new List<GameObject>();
            foreach (Transform t in district)
            {
                if (t.name.EndsWith(StashRunSuffix))
                    old.Add(t.gameObject);
                else if (t.name.StartsWith("StashWall_") && t.GetComponent<BoxCollider>() && t.GetComponent<MeshRenderer>())
                    walls.Add(t);
            }
            foreach (var g in old)
                Object.DestroyImmediate(g);
            walls = walls.OrderBy(t => t.name).ToList();
            if (walls.Count != 5)
                Debug.LogWarning("[Survival Life] Свалка: ожидалось 5 стен тайника, найдено " + walls.Count + ".");
            if (walls.Count == 0)
                return 0;

            // Середина двора: от неё «наружу».
            var yard = walls[0].GetComponent<BoxCollider>().bounds;
            foreach (var w in walls)
                yard.Encapsulate(w.GetComponent<BoxCollider>().bounds);
            Vector3 centre = yard.center;

            var posts = new List<Vector3>();
            int sections = 0;
            foreach (var piece in walls)
            {
                // Свой генератор на стену: не трогаем общий rng, от которого зависит добыча и расстановка.
                var rnd = new System.Random(StableHash(piece.name));
                Vector3 size = piece.lossyScale;
                bool alongX = size.x >= size.z;
                float length = alongX ? size.x : size.z;
                Vector3 c = piece.localPosition;
                Vector3 outward = alongX
                    ? new Vector3(0f, 0f, Mathf.Sign(piece.position.z - centre.z))
                    : new Vector3(Mathf.Sign(piece.position.x - centre.x), 0f, 0f);
                int n = Mathf.Max(1, Mathf.RoundToInt(length / StashSection));
                float stretch = length / (n * StashSection);
                float lift = Mathf.Max(1f, size.y / StashWallHeight);

                var run = new GameObject(piece.name + StashRunSuffix).transform;
                run.SetParent(piece.parent, false);
                run.localPosition = new Vector3(c.x, c.y - size.y * 0.5f, c.z);
                run.rotation = Quaternion.LookRotation(outward * outSign, Vector3.up);
                run.gameObject.isStatic = true;

                string prev = "";
                for (int i = 0; i < n; i++)
                {
                    prev = PickStashSection(rnd, prev);
                    var s = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prev], run);
                    s.transform.localPosition = new Vector3((i + 0.5f - n * 0.5f) * StashSection * stretch, 0f, 0f);
                    s.transform.localScale = new Vector3(stretch, lift, 1f);
                    MarkStatic(s);
                    sections++;
                }
                for (int i = 0; i <= n; i++)
                {
                    Vector3 at = run.TransformPoint(new Vector3((i - n * 0.5f) * StashSection * stretch, 0f, 0f));
                    if (posts.Any(p => (p - at).sqrMagnitude < 0.09f))
                        continue; // угол двора: столб уже стоит от соседней стены
                    posts.Add(at);
                    var post = (GameObject)PrefabUtility.InstantiatePrefab(prefabs["Wall_Post"], run);
                    post.transform.position = at;
                    post.transform.localScale = new Vector3(1f, lift, 1f);
                    MarkStatic(post);
                }

                // Кубик остаётся невидимым коллайдером, толщиной как плита со столбами: герой не упирается в воздух у стены.
                piece.GetComponent<MeshRenderer>().enabled = false;
                var box = piece.GetComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = alongX
                    ? new Vector3(1f, 1f, Mathf.Min(1f, StashColliderThickness / size.z))
                    : new Vector3(Mathf.Min(1f, StashColliderThickness / size.x), 1f, 1f);
            }
            return sections;
        }

        /// <summary>Чаще целая плита, реже с заплаткой и со сколом; два скола подряд не ставим.</summary>
        private static string PickStashSection(System.Random rnd, string prev)
        {
            while (true)
            {
                double r = rnd.NextDouble();
                string id = r < 0.55 ? "Wall_A" : r < 0.8 ? "Wall_C" : "Wall_B";
                if (id != prev || id == "Wall_A")
                    return id;
            }
        }
    }
}
