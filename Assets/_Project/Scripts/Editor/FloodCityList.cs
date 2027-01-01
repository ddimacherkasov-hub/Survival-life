using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Список Элиаса» (<see cref="CityList"/>): касса с журналом, места людей, спящие вокруг Марты, сети Лукаса, подарки навсегда и задания.
    /// Меню: Survival Life → Flood → Build City List. Сцену города не трогает: префаб ставит себя сам.
    /// Перенёс дом или прилавок в городе — проверь, что места ниже свободны.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string CityListPath = "Assets/_Project/Resources/CityList.prefab", CityNetPath = CityFolder + "FishingNet.asset";

        // Касса у перекрёстка, лицом к главной улице. Марта — дальняя комната дома F. Лукас — дальний угол холодильного склада
        private static readonly Vector3 ListBooth = new Vector3(-57.6f, 0f, -95f), MartaPlace = new Vector3(-82.6f, 0f, -86.8f), LucasPlace = new Vector3(133.8f, 0f, -85f), LucasWay = new Vector3(88f, 0f, -70f);

        /// <summary>Кто спит под водой у дома Марты. К северу от дома их больше, по улице с востока пройти можно, никого не разбудив.</summary>
        private static readonly Vector3[] MartaDead =
        {
            new Vector3(-89f, 0f, -79.4f), new Vector3(-83f, 0f, -78.2f), new Vector3(-77f, 0f, -80.4f), new Vector3(-96.6f, 0f, -86f), new Vector3(-75.4f, 0f, -98f), new Vector3(-84f, 0f, -104f),
        };

        /// <summary>Сети: в крытом зале, у белой машины, южнее зала (западнее — провал, вода там остаётся). За стеной не прятать: камера смотрит с юго-запада.</summary>
        private static readonly Vector3[] LucasNets = { new Vector3(68f, 0f, -90.5f), new Vector3(100f, 0f, -104f), new Vector3(62f, 0f, -109f) };

        [MenuItem("Survival Life/Flood/Build City List (Список Элиаса)")]
        public static void BuildCityList()
        {
            QuestsMenu.CreateDefaultQuests();
            BuildLastingGifts();
            BuildFlareGun();
            EventIcon("Assets/_Project/Resources/UI/MapIcons/net.png");
            EventIcon("Assets/_Project/Resources/UI/MapIcons/key.png");
            var root = new GameObject("CityList");
            var booth = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + BoothModel + ".prefab"), root.transform);
            booth.transform.SetPositionAndRotation(ListBooth, Quaternion.Euler(0f, BoothYaw, 0f) * booth.transform.rotation);
            Bounds size = BoundsOf(booth);
            var block = new GameObject("BoothBlock");
            block.transform.SetParent(root.transform, false);
            block.transform.position = new Vector3(size.center.x, 0f, size.center.z);
            var hole = block.AddComponent<NavMeshObstacle>();
            hole.center = new Vector3(0f, 1.2f, 0f);
            hole.size = new Vector3(size.size.x, 2.4f, size.size.z);
            hole.carving = true;
            if (booth.GetComponentInChildren<Collider>() == null)
            {
                var box = block.AddComponent<BoxCollider>();
                box.center = hole.center;
                box.size = hole.size;
            }
            GameObject page = CityPage(root.transform, "Log", new Vector3(size.center.x, 0f, size.min.z - 0.9f), 0.95f);
            // Спасательный круг на стене: по нему кассу парома и узнают
            var ring = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CityFolder + "FerryRing.prefab"), root.transform);
            Bounds loop = BoundsOf(ring);
            ring.transform.localScale *= 1f / Mathf.Max(loop.size.x, loop.size.y, loop.size.z);
            if (loop.size.y < loop.size.x * 0.5f)
                ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f) * ring.transform.rotation; // лежал плашмя — поставить на ребро
            loop = BoundsOf(ring);
            ring.transform.position += new Vector3(size.min.x + 1.1f, 0.75f, size.min.z + 0.02f) - loop.center;

            Transform marta = Mark(root.transform, "MartaPlace", MartaPlace, 200f), lucas = Mark(root.transform, "LucasPlace", LucasPlace, 225f);
            var dead = new GameObject("MartaDead");
            dead.transform.SetParent(root.transform, false);
            var drowned = AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Drowned.prefab");
            foreach (Vector3 at in MartaDead)
            {
                var spot = new GameObject("Sleeper");
                spot.transform.SetParent(dead.transform, false);
                spot.transform.position = at;
                spot.AddComponent<DrownedSpot>().SetupInEditor(drowned, WaterBubbles(spot.transform), WaterSplash(spot.transform), 1f);
            }

            var nets = new List<HoldSpot>();
            Mesh mesh = FishingNet();
            Material[] paint = { GetOrCreateMaterial("CityNetRope", new Color(0.86f, 0.77f, 0.55f)), GetOrCreateMaterial("CityNetFloat", new Color(0.92f, 0.42f, 0.13f)) };
            foreach (Vector3 at in LucasNets)
            {
                var net = new GameObject("Net");
                net.transform.SetParent(root.transform, false);
                net.transform.position = at;
                var look = new GameObject("Look", typeof(MeshFilter), typeof(MeshRenderer));
                look.transform.SetParent(net.transform, false);
                look.GetComponent<MeshFilter>().sharedMesh = mesh;
                look.GetComponent<MeshRenderer>().sharedMaterials = paint;
                GroundItemsMenu.AddHalo(net.transform);
                nets.Add(net.AddComponent<HoldSpot>().SetupInEditor(3f, 2.2f, 3.2f, 17f, false, 1.9f, "ui.raid.net_start", ""));
            }

            GameObject ropes = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            GameObject bang = Object.Instantiate(ropes.transform.Find("Bang").gameObject, root.transform);
            bang.name = "Sign";
            bang.transform.localPosition = Vector3.down * 20f; // образец: копия встаёт над Мартой
            bang.GetComponent<Renderer>().sharedMaterial = GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));

            var list = root.AddComponent<CityList>();
            list.SetupInEditor(page.transform, marta, dead, Roofer("", -76.2f, -9.6f, 200f, WorkPose.Heal, walkTo: new Vector3(-73f, 0f, -16f)),
                lucas, LucasWay, nets.ToArray(), Roofer("", -60f, -50.6f, 180f, walkTo: new Vector3(-76f, 0f, -50f)), SurvivorsMenu.GetOrCreateLooks(), bang);
            ListCrane(root.transform, list);
            ListCage(root.transform, list);
            ListPump(root.transform, list);
            ListEvening(root.transform, list);
            PrefabUtility.SaveAsPrefabAsset(root, CityListPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Список Элиаса собран: " + CityListPath);
        }

        private const string BoothModel = "Hospital/Booth";
        private const float BoothYaw = 0f; // знаки больницы — к северу, от камеры

        private static Transform Mark(Transform root, string name, Vector3 at, float yaw)
        {
            Transform mark = new GameObject(name).transform;
            mark.SetParent(root, false);
            mark.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return mark;
        }

        /// <summary>Подарки навсегда: сила каждого. Готовый ассет не переписывает, только добавляет недостающие.</summary>
        internal static void BuildLastingGifts()
        {
            const string path = "Assets/_Project/Resources/" + LastingGifts.ResourcePath + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<LastingGifts>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LastingGifts>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var all = new List<LastingGifts.Gift>(asset.Gifts);
            foreach (var (id, quest, value) in new[] { (LastingGifts.CityMap, "city_list", 1f), (LastingGifts.MartaBag, "city_marta", 0.5f), (LastingGifts.Waders, "city_lucas", 0.5f),
                         (LastingGifts.LoadBelt, "city_gordon", 2f), (LastingGifts.RiverPump, "city_irene", 0.5f), (LastingGifts.BennoToken, "city_benno", 1f), (LastingGifts.FlareGun, "city_evening", 1f),
                         (LastingGifts.TomKeys, "shift_page", 1f), (LastingGifts.TomLamp, NightShift.DriverQuest, 1f / 3f), (LastingGifts.HomeRun, NightShift.GateQuest, 6f),
                         (LastingGifts.CompanyRadio, SevenNames.FolderQuest, 60f), (LastingGifts.YardLight, SevenNames.DoyleQuest, 60f), (LastingGifts.Apc, SevenNames.CallQuest, 40f) })
                if (!all.Exists(g => g.id == id))
                    all.Add(new LastingGifts.Gift { id = id, questId = quest, value = value });
            asset.SetupInEditor(all.ToArray());
            EditorUtility.SetDirty(asset);
        }

        // ---------- Сеть ----------

        /// <summary>Скомканная сеть с поплавками: верёвки крест-накрест по горке, кольцо каната по краю, шесть поплавков.</summary>
        private static Mesh FishingNet()
        {
            var points = new List<Vector3>();
            var ropes = new List<int>();
            var floats = new List<int>();
            const float radius = 0.85f;
            Vector3 Heap(float x, float z)
            {
                float r = Mathf.Sqrt(x * x + z * z) / radius, bump = Mathf.PerlinNoise(x * 3.1f + 7f, z * 3.1f + 3f);
                return new Vector3(x, 0.05f + Mathf.Max(0f, 1f - r * r) * (0.4f + 0.45f * bump), z);
            }
            void Rope(Vector3 a, Vector3 b, float w)
            {
                Vector3 along = (b - a).normalized, side = Vector3.Cross(Vector3.up, along).normalized * w, up = Vector3.up * (w * 1.3f);
                int n = points.Count;
                points.AddRange(new[] { a - side, a + up, a + side, b - side, b + up, b + side });
                ropes.AddRange(new[] { n, n + 4, n + 1, n, n + 3, n + 4, n + 1, n + 5, n + 2, n + 1, n + 4, n + 5 });
            }
            const int lines = 9, steps = 7;
            for (int way = 0; way < 2; way++)
                for (int i = 0; i < lines; i++)
                {
                    float across = Mathf.Lerp(-0.92f, 0.92f, i / (lines - 1f)) * radius, half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - across * across));
                    Vector3 At(int k)
                    {
                        float along = Mathf.Lerp(-half, half, k / (float)steps);
                        return way == 0 ? Heap(across * 0.71f + along * 0.71f, across * -0.71f + along * 0.71f) : Heap(across * 0.71f - along * 0.71f, across * 0.71f + along * 0.71f);
                    }
                    for (int k = 0; k < steps; k++)
                        Rope(At(k), At(k + 1), 0.04f);
                }
            const int ring = 18;
            Vector3 Edge(int k)
            {
                float a = k * Mathf.PI * 2f / ring, r = radius * (1f + 0.08f * Mathf.Sin(k * 2.3f));
                return new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);
            }
            for (int k = 0; k < ring; k++)
                Rope(Edge(k), Edge((k + 1) % ring), 0.07f);
            foreach (var (x, z) in new[] { (0.55f, 0.6f), (-0.75f, 0.3f), (-0.3f, -0.8f), (0.8f, -0.25f), (0.1f, 0.15f), (-0.2f, 0.85f) })
            {
                Vector3 c = Heap(x, z) + Vector3.up * 0.06f;
                int n = points.Count;
                const int seg = 8, rows = 4;
                for (int v = 0; v <= rows; v++)
                    for (int u = 0; u < seg; u++)
                    {
                        float t = v * Mathf.PI / rows, a = u * Mathf.PI * 2f / seg;
                        points.Add(c + new Vector3(Mathf.Sin(t) * Mathf.Cos(a), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(a)) * 0.17f);
                    }
                for (int v = 0; v < rows; v++)
                    for (int u = 0; u < seg; u++)
                    {
                        int a = n + v * seg + u, b = n + v * seg + (u + 1) % seg;
                        floats.AddRange(new[] { a, b, b + seg, a, b + seg, a + seg });
                    }
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(CityNetPath);
            bool made = mesh == null;
            mesh = made ? new Mesh { name = "FishingNet" } : mesh;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(ropes, 0);
            mesh.SetTriangles(floats, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (made)
                AssetDatabase.CreateAsset(mesh, CityNetPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
