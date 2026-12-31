using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Карьер-4»: бункер, гермодверь с анимацией (<see cref="HermeticGate"/>), кабели, генератор и щитки. Бункер, створки и кабели
    /// собраны кодом (<see cref="SlabMesh"/>), картинки GateDoor.png, Bunker.png и BunkerRoof.png лежат в Props/Science.
    /// Вид — с первого кадра вступительного комикса: серый бетон, скошенные контрфорсы, красная дверь, башня с радаром.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string LabFolder = PropsFolder + "Science/";
        private const float LabDoorZ = -15.2f, LabDoorHalf = 5f, LabDoorHeight = 5.4f; // проём 10 × 5,4 м
        private const int LabPowerGroup = 1, LabAlarmGroup = 2, LabInsideGroup = 3, LabBoardGroup = 10; // группы ночных ламп

        /// <summary>Что собирают по ходу расстановки и связывают в конце.</summary>
        private sealed class LabWorks
        {
            public LowerPower Power;
            public HermeticGate Gate;
            public readonly List<Renderer> Bulbs = new List<Renderer>();
            public readonly List<LabSwitch> Boards = new List<LabSwitch>();
            public readonly List<GameObject> Sparks = new List<GameObject>();
        }

        private static Material LabMaterial(string file, string texture, bool cutout = false)
        {
            string path = LabFolder + file;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                AssetDatabase.CopyAsset(PropsFolder + "Military/M_Military.mat", path);
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            material.SetTexture("_BaseMap", texture == null ? null : GroundTexture(LabFolder + texture, true, texture == "GateDoor.png" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 1024));
            material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (cutout)
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cutoff", 0.02f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject LabModel(Transform parent, string name, Mesh mesh, Material material, bool isStatic = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = isStatic };
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // ---------- Бункер ----------

        private static void LabBunker(WorksSite s)
        {
            Material concrete = LabMaterial("M_Bunker.mat", "Bunker.png"), paint = LabMaterial("M_LabPaint.mat", null);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            Color wall = new Color(0.86f, 0.86f, 0.84f), ledge = new Color(0.74f, 0.74f, 0.72f), beam = new Color(0.66f, 0.66f, 0.64f);
            var c = new SlabMesh { Tile = 7f, Tint = wall };
            // Рама двери: створки уходят внутрь этих блоков
            c.Box(V(-11.5f, 0f, -16.4f), V(-LabDoorHalf, 6.5f, -13.6f));
            c.Box(V(LabDoorHalf, 0f, -16.4f), V(11.5f, 6.5f, -13.6f));
            c.Box(V(-LabDoorHalf, LabDoorHeight, -16.4f), V(LabDoorHalf, 6.5f, -13.6f), true);
            c.Tint = ledge;
            c.Box(V(-12f, 6.5f, -16.9f), V(12f, 6.95f, -13.2f), true);
            c.Tint = new Color(0.90f, 0.89f, 0.87f);
            foreach (float x in new[] { -11.8f, -6.7f, 5.1f, 10.2f }) // скошенные контрфорсы, как на комиксе
                c.Prism(x, x + 1.6f, new Vector2(-16.35f, 0f), new Vector2(-19.6f, 0f), new Vector2(-17.5f, 7.5f), new Vector2(-16.35f, 7.5f));
            c.Tint = wall;
            // Крылья и задняя часть
            c.Box(V(-23f, 0f, -14.6f), V(-8f, 3.6f, 14f));
            c.Box(V(8f, 0f, -14.6f), V(23f, 5f, 14f));
            c.Box(V(-23f, 0f, 4f), V(23f, 5f, 26f));
            c.Tint = ledge;
            c.Box(V(-23.35f, 3.6f, -14.95f), V(-8f, 3.95f, 4f), true);
            c.Box(V(8f, 5f, -14.95f), V(23.35f, 5.35f, 4f), true);
            c.Box(V(-23.35f, 5f, 3.65f), V(23.35f, 5.35f, 26.35f), true);
            // Пилястры на западной и южной стенах: стена не гладкая
            // Крыша: балки сеткой, световые колодцы, люки
            c.Tint = beam;
            for (float x = -20f; x < 23f; x += 8f)
                c.Box(V(x, 5.35f, 4.4f), V(x + 0.5f, 5.62f, 26.3f));
            for (float z = 9f; z < 26f; z += 8f)
                c.Box(V(-23.3f, 5.35f, z), V(23.3f, 5.6f, z + 0.5f));
            foreach (float z in new[] { -9.6f, -3f })
                c.Box(V(-23.3f, 3.95f, z), V(-8f, 4.2f, z + 0.5f));
            foreach (float z in new[] { -9.6f, -3f })
                c.Box(V(8f, 5.35f, z), V(23.3f, 5.6f, z + 0.5f));
            c.Tint = ledge;
            for (float z = -11f; z < 26f; z += 6f)
                c.Box(V(-23.45f, 0f, z), V(-23f, z < 3f ? 3.6f : 5f, z + 0.9f));
            foreach (float x in new[] { -21.5f, -16.6f, 15.7f, 20.6f })
                c.Box(V(x, 0f, -15.05f), V(x + 0.9f, x < 0f ? 3.6f : 5f, -14.6f));
            GameObject bunker = LabModel(s.Root, "Bunker", c.Save(LabFolder + "BunkerWalls.asset"), concrete);

            // Металл: рельс створок, поручни на крыше, козырёк с лампами
            var m = new SlabMesh { Grounded = false, Tint = new Color(0.30f, 0.31f, 0.33f) };
            m.Box(V(-10.4f, 0f, LabDoorZ - 0.62f), V(10.4f, 0.035f, LabDoorZ - 0.42f));
            m.Box(V(-10.4f, 0f, LabDoorZ + 0.42f), V(10.4f, 0.035f, LabDoorZ + 0.62f));
            m.Box(V(-2.9f, 5.62f, -16.62f), V(2.9f, 6.36f, -16.4f), true);
            m.Tint = new Color(0.38f, 0.36f, 0.33f);
            void Rail(Vector3 a, Vector3 b)
            {
                Vector3 d = b - a;
                int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / 2.2f));
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = a + d * (i / (float)n);
                    m.Box(p + V(-0.05f, 0f, -0.05f), p + V(0.05f, 1.05f, 0.05f));
                }
                foreach (float y in new[] { 0.55f, 1.0f })
                    m.Box(Vector3.Min(a, b) + V(-0.035f, y, -0.035f), Vector3.Max(a, b) + V(0.035f, y + 0.07f, 0.035f), true);
            }
            Rail(V(-23.1f, 3.95f, -14.7f), V(-12f, 3.95f, -14.7f));
            Rail(V(-23.1f, 3.95f, -14.7f), V(-23.1f, 3.95f, 3.6f));
            Rail(V(12.2f, 5.35f, -14.7f), V(23.1f, 5.35f, -14.7f));
            Rail(V(-23.1f, 5.35f, 3.9f), V(-23.1f, 5.35f, 26f));
            Rail(V(-23.1f, 5.35f, 3.9f), V(-8.4f, 5.35f, 3.9f));
            // Окна верхнего света и трубы на крыше
            foreach (var (x, y, z) in new[] { (-15.6f, 5.35f, 11f), (0.4f, 5.35f, 11.4f), (-4.6f, 5.35f, 19.6f), (16.6f, 5.35f, 11.6f), (17f, 5.35f, -11f), (-20f, 3.95f, -13f) })
            {
                m.Tint = new Color(0.20f, 0.21f, 0.22f);
                m.Box(V(x - 1.7f, y, z - 1.2f), V(x + 1.7f, y + 0.55f, z + 1.2f));
                m.Tint = new Color(0.22f, 0.32f, 0.36f);
                foreach (float dx in new[] { -1.5f, 0.1f })
                    m.Box(V(x + dx, y + 0.55f, z - 1f), V(x + dx + 1.4f, y + 0.6f, z + 1f));
            }
            m.Tint = new Color(0.42f, 0.22f, 0.15f); // ржавые трубы
            foreach (float dz in new[] { 0f, 0.7f })
            {
                m.Tube(new[] { V(-22.4f, 4.5f, 1.8f + dz), V(-9.4f, 4.5f, 1.8f + dz), V(-9f, 4.6f, 2f + dz), V(-9f, 5.9f, 4.4f + dz), V(-8.8f, 6f, 5f + dz), V(6f, 6f, 5f + dz) }, 0.2f, 8, 0f, Color.white);
                m.Tube(new[] { V(9f + dz, 5.75f, -13.4f), V(9f + dz, 5.75f, 3.4f), V(9f + dz, 5.9f, 14f) }, 0.2f, 8, 0f, Color.white);
            }
            LabModel(s.Root, "BunkerMetal", m.Save(LabFolder + "BunkerMetal.asset"), paint);

            void Solid(float x0, float z0, float x1, float z1, float h, bool take = true)
            {
                HospSupport(s.Solids, V((x0 + x1) * 0.5f, h * 0.5f, (z0 + z1) * 0.5f), V(x1 - x0, h, z1 - z0));
                if (take)
                    s.Take("Бункер", Rect.MinMaxRect(x0, z0, x1, z1));
            }
            Solid(-11.5f, -16.4f, -5f, -13.6f, 6.5f);
            Solid(5f, -16.4f, 11.5f, -13.6f, 6.5f);
            Solid(-23.4f, -15f, -8f, 14f, 3.8f);
            Solid(8f, -15f, 23.4f, 14f, 5.2f);
            Solid(-23.4f, 4f, 23.4f, 26.4f, 5.2f);
            foreach (float x in new[] { -11.8f, -6.7f, 5.1f, 10.2f })
                Solid(x, -19.3f, x + 1.6f, -16.35f, 5f);

            // Крыша: башня, радар, вентиляция
            void Roof(string id, float x, float y, float z, float yaw = 180f) => Oil(s.Root, id, V(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            Roof(Ml + "ControlTower", 4.6f, 0.4f, 17.5f);
            Roof(Ml + "Radar", -13f, 5.35f, 17f, 200f);
            Roof(Ml + "VentHead", -17.6f, 3.95f, -5.6f);
            Roof(Wk + "Blower2", 13.4f, 5.35f, -5.6f);
            Oil(s.Root, Wk + "Cooler", V(17f, 5.35f, 20f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 0.72f); // градирня: её видно с любого края карты
            Roof(Wk + "Blower2", 18.6f, 5.35f, -5.6f);
            Roof(Wk + "Duct", -2f, 5.35f, 23f);
            Roof(Wk + "Duct", -14.6f, 5.35f, 23f);
            Roof("Quarry/Siren", 10.2f, 6.95f, -14f);
            Roof("OilDepot/LampMast", -21f, 0f, 24.6f);
            s.Air("FX_WorksVent", -17.6f, 5.6f, -5.6f, true);

            // Шлюз: пол, грузовой лифт, пульт
            Material floor = LabFloor("M_LabShop.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            s.Rooms.Add(LabAirlock);
            MeatFloor(s.Root, "Floor_LabAirlock", LabAirlock, 0.012f, floor);
            MeatFloor(s.Root, "Floor_LabDoorway", Rect.MinMaxRect(-LabDoorHalf, -16.4f, LabDoorHalf, -13.6f), 0.012f, floor);
            s.Put(Ml + "LiftTop", 0f, 1.2f);
            s.Put(Ml + "Console", -5.8f, 2.6f);
            s.Put(Ml + "Server", 6.6f, 2.8f);
            s.Put(Wk + "Locker", -6.6f, -8f, 90f);
            s.Crate(6.6f, -11.6f);
            s.Crate(6.6f, -3f);
            s.Free.Add(LabAirlock);
            var lift = new GameObject("LabLift");
            lift.transform.SetParent(s.Environment, false);
            lift.transform.position = V(0f, 0f, 0.4f);
            lift.AddComponent<HoldSpot>().SetupInEditor(1.6f, 1.9f, 2.6f, 0f, true, 3.4f);
            lift.AddComponent<LabLift>();
        }

        /// <summary>Гермодверь: створки, засовы, лампы, маяки, крыша шлюза, пар и ведущий.</summary>
        private static HermeticGate LabGate(WorksSite s)
        {
            Material door = LabMaterial("M_GateDoor.mat", "GateDoor.png"), paint = LabMaterial("M_LabPaint.mat", null), lid = LabMaterial("M_BunkerRoof.mat", "BunkerRoof.png", true);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            Transform root = new GameObject("LabGate").transform;
            root.SetParent(s.Environment, false);
            root.position = V(0f, 0f, LabDoorZ);
            Transform block = new GameObject("Leaves").transform;
            block.SetParent(root, false);
            var obstacle = block.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = V(0f, 1.5f, 0f);
            obstacle.size = V(LabDoorHalf * 2f, 3f, 1.4f);
            obstacle.carving = true;

            // Створка: лицо с картинкой, пояс и край у шва выступают — видна толщина
            Transform Leaf(string name, float side)
            {
                var b = new SlabMesh { Grounded = false };
                float w = LabDoorHalf + 0.1f, h = LabDoorHeight + 0.05f;
                void Plate(float u0, float u1, float v0, float v1, float front, float back)
                {
                    // u — доля двери от левого края (0…1), v — снизу вверх
                    float X(float u) => (u - 0.5f) * 2f * w;
                    Vector3 lo = V(X(u0), v0 * h, front), hi = V(X(u1), v1 * h, back);
                    var red = new Rect(0.11f, 0.68f, 0.03f, 0.03f);
                    b.Quad(V(lo.x, lo.y, front), V(lo.x, hi.y, front), V(hi.x, hi.y, front), V(hi.x, lo.y, front), Vector3.back, Rect.MinMaxRect(u0, v0, u1, v1));
                    b.Tint = new Color(0.82f, 0.82f, 0.82f);
                    b.Quad(V(lo.x, hi.y, front), V(hi.x, hi.y, front), V(hi.x, hi.y, back), V(lo.x, hi.y, back), Vector3.up, red);
                    b.Tint = new Color(0.62f, 0.62f, 0.62f);
                    b.Quad(V(lo.x, lo.y, front), V(lo.x, hi.y, front), V(lo.x, hi.y, back), V(lo.x, lo.y, back), Vector3.left, red);
                    b.Quad(V(hi.x, lo.y, front), V(hi.x, hi.y, front), V(hi.x, hi.y, back), V(hi.x, lo.y, back), Vector3.right, red);
                    b.Quad(V(lo.x, lo.y, back), V(lo.x, hi.y, back), V(hi.x, hi.y, back), V(hi.x, lo.y, back), Vector3.forward, red);
                    b.Tint = Color.white;
                }
                bool left = side < 0f;
                Plate(left ? 0f : 0.5f, left ? 0.5f : 1f, 0f, 1f, -0.45f, 0.5f);
                Plate(left ? 0f : 0.559f, left ? 0.441f : 1f, 0.474f, 0.569f, -0.62f, -0.45f);
                Plate(left ? 0.442f : 0.5f, left ? 0.5f : 0.558f, 0f, 1f, -0.58f, -0.45f);
                Plate(left ? 0f : 0.559f, left ? 0.441f : 1f, 0f, 0.093f, -0.56f, -0.45f);
                GameObject leaf = LabModel(block, name, b.Save(LabFolder + name + ".asset"), door, false);
                var solid = leaf.AddComponent<BoxCollider>();
                solid.center = V(side * w * 0.5f, h * 0.5f, 0f);
                solid.size = V(w, h, 1f);
                return leaf.transform;
            }
            Transform leftLeaf = Leaf("GateLeft", -1f), rightLeaf = Leaf("GateRight", 1f);

            // Три засова поперёк шва и скобы под них
            var clamp = new SlabMesh { Grounded = false, Tint = new Color(0.27f, 0.27f, 0.29f) };
            clamp.Box(V(-0.2f, -0.34f, -0.98f), V(0.2f, 0.34f, -0.45f), true);
            Mesh clampMesh = clamp.Save(LabFolder + "GateClamp.asset");
            var bar = new SlabMesh { Grounded = false, Tint = new Color(0.62f, 0.60f, 0.56f) };
            bar.Tube(new[] { V(-1.55f, 0f, -0.78f), V(-1.5f, 0f, -0.78f), V(1.5f, 0f, -0.78f), V(1.55f, 0f, -0.78f) }, 0.19f, 8, 0f, Color.white);
            bar.Tint = new Color(0.80f, 0.60f, 0.14f);
            foreach (float x in new[] { -1.62f, 1.48f })
                bar.Box(V(x, -0.24f, -1.02f), V(x + 0.16f, 0.24f, -0.54f), true);
            Mesh barMesh = bar.Save(LabFolder + "GateBolt.asset");
            var bolts = new List<Transform>();
            foreach (float y in new[] { 1.05f, 2.05f, 4.1f })
            {
                foreach (float x in new[] { -1.05f, 1.05f })
                    LabModel(x < 0f ? leftLeaf : rightLeaf, "Clamp", clampMesh, paint, false).transform.localPosition = V(x, y, 0f);
                Transform bolt = LabModel(leftLeaf, "Bolt", barMesh, paint, false).transform;
                bolt.localPosition = V(0f, y, 0f);
                bolts.Add(bolt);
            }

            Renderer[] lamps = new[] { -1.9f, 0f, 1.9f }.Select(x => MilBulb(root, V(x, 5.99f, -1.5f), V(1f, 0.46f, 0.22f), MilLampOff)).ToArray();
            Renderer[] beacons = new[] { -8.3f, 8.3f }.Select(x => MilBulb(root, V(x, 7.25f, -1.1f), V(0.5f, 0.6f, 0.5f), MilLampOff)).ToArray();
            foreach (float x in new[] { -8.3f, 8.3f })
                s.Lit(V(x, 6.6f, LabDoorZ - 3.4f), 9f, new Color(1f, 0.16f, 0.10f) * 1.2f, LabAlarmGroup, false);
            var inside = new List<Renderer>();
            foreach (var (at, size, lamp) in new[]
                     {
                         (V(7.86f, 3.4f, -9.6f), V(0.2f, 0.3f, 1.5f), V(5.4f, 3.4f, -9.6f)), (V(7.86f, 3.4f, -3.4f), V(0.2f, 0.3f, 1.5f), V(4.6f, 3.4f, -4f)), (V(-4.6f, 3.4f, 3.86f), V(1.5f, 0.3f, 0.2f), V(-4f, 3.4f, 0.6f)),
                     })
            {
                Renderer bulb = MilBulb(s.Environment, at, size, MilLampOff);
                bulb.name = "LabInside_" + (inside.Count + 1);
                s.Lit(lamp, 9.5f, new Color(0.86f, 0.95f, 1f) * 0.95f, LabInsideGroup + inside.Count, false);
                inside.Add(bulb);
            }

            // Крыша шлюза
            var top = new SlabMesh { Tile = 7f, Grounded = false };
            top.Tint = new Color(0.74f, 0.74f, 0.72f);
            top.Box(V(-8f, 3.95f, -13.6f), V(8f, 5.05f, 4f));
            top.Tint = new Color(0.62f, 0.62f, 0.60f);
            foreach (float z in new[] { -10f, -5.4f, -0.8f })
                top.Box(V(-8f, 5.05f, z), V(8f, 5.3f, z + 0.5f));
            Renderer roof = LabModel(s.Environment, "LabRoof", top.Save(LabFolder + "GateRoof.asset"), lid, false).GetComponent<Renderer>();

            Transform steam = new GameObject("Steam").transform;
            steam.SetParent(root, false);
            void Puff(string effect, Vector3 at, Quaternion turn)
            {
                var fx = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorksEffects + effect + ".prefab"), steam);
                fx.transform.localPosition = at;
                fx.transform.localRotation = turn;
            }
            Puff("FX_WorksSteam", V(-0.2f, 0.5f, -0.9f), Quaternion.Euler(0f, 205f, 0f));
            Puff("FX_WorksSteam", V(0.2f, 2.8f, -0.9f), Quaternion.Euler(0f, 150f, 0f));
            Puff("FX_WorksVent", V(-3.4f, 0.1f, -1.2f), Quaternion.identity);
            Puff("FX_WorksVent", V(3.4f, 0.1f, -1.2f), Quaternion.identity);

            Transform look = new GameObject("CameraAt").transform;
            look.SetParent(root, false);
            look.localPosition = V(0f, 1f, -1.5f);
            var gate = root.gameObject.AddComponent<HermeticGate>();
            gate.SetupInEditor(leftLeaf, rightLeaf, 4.75f, bolts.ToArray(), lamps, beacons, inside.ToArray(), MilLampOff, MilLampRed, MilLampGreen, MilLampOn, roof, steam.gameObject, obstacle, look);
            return gate;
        }

        // ---------- Кабели ----------

        /// <summary>Путь по земле: плавная кривая через точки с мелкими изгибами.</summary>
        private static List<Vector3> LabPath(int seed, Vector3[] points)
        {
            var path = new List<Vector3>();
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector3 a = points[Mathf.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Mathf.Min(i + 2, points.Length - 1)];
                int n = Mathf.Max(2, Mathf.CeilToInt((c - b).magnitude / 0.8f));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n;
                    Vector3 p = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
                    if (p.y < 0.3f && p.y > -0.05f)
                    {
                        float bend = Mathf.Min(1f, Mathf.Min(k + i * 8, 8f) / 8f);
                        p += new Vector3(Mathf.PerlinNoise(path.Count * 0.13f, seed) - 0.5f, 0f, Mathf.PerlinNoise(seed, path.Count * 0.13f) - 0.5f) * (1.5f * bend);
                    }
                    path.Add(p);
                }
            }
            path.Add(points[points.Length - 1]);
            return path;
        }

        private static void LabCables(WorksSite s, LabWorks works)
        {
            Material paint = LabMaterial("M_LabPaint.mat", null);
            Vector3 G(float x, float z, float y = 0.09f) => new Vector3(x, y, z);
            foreach (float x in new[] { -14.4f, 14.4f }) // отсюда провода выходят из бункера
                s.Put(Ml + "PowerBoard", x, -15.6f);
            var black = new Color(0.13f, 0.13f, 0.14f);

            List<Vector3> Lay(string name, Color color, int seed, params Vector3[] points)
            {
                List<Vector3> path = LabPath(seed, points);
                var mesh = new SlabMesh { Grounded = false, Tint = color };
                mesh.Tube(path, 0.1f, 6, 2.6f, black);
                GameObject cable = LabModel(s.Root, name, mesh.Save(LabFolder + name + ".asset"), paint);
                cable.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (int i = 0; i < path.Count; i += 2)
                    if (path[i].y > -0.05f)
                        s.Free.Add(new Rect(path[i].x - 0.7f, path[i].z - 0.7f, 1.4f, 1.4f));
                return path;
            }
            // Живой: к дизельной
            Lay("CableDiesel", new Color(0.86f, 0.62f, 0.10f), 3, G(14.9f, -16f, 1f), G(15.4f, -16.9f), G(20f, -19.5f), G(28f, -21f), G(34f, -10f), G(35f, 12f), G(34f, 34f), G(40f, 47f), G(54f, 51.5f), G(62f, 54f), G(63f, 60f), G(63f, 67.4f));
            // Обманные
            Torn(Lay("CableDigger", new Color(0.72f, 0.24f, 0.12f), 11, G(-14.9f, -16f, 1f), G(-15.4f, -16.9f), G(-20f, -20f), G(-26f, -20f), G(-28f, -6f), G(-27f, 10f), G(-27.6f, 22f), G(-29f, 28.4f)), "ui.raid.lab_torn_digger");
            Torn(Lay("CablePole", new Color(0.22f, 0.42f, 0.58f), 17, G(-13.9f, -16f, 1f), G(-13.6f, -17f), G(-16f, -24f), G(-20f, -36f), G(-29f, -43f), G(-31.4f, -47.4f)), "ui.raid.lab_torn_pole");
            List<Vector3> hanging = Lay("CablePit", new Color(0.36f, 0.50f, 0.24f), 23, G(13.9f, -16f, 1f), G(13.6f, -17f), G(17f, -28f), G(21f, -42f), G(22f, -54f), G(23f, -58.8f, 0.12f), G(23.3f, -60.6f, 0.55f), G(23.4f, -62.4f, 0.3f), G(23.6f, -62.9f, -2.2f), G(23.4f, -63.1f, -5.6f));
            Torn(hanging, "ui.raid.lab_torn_pit", new Vector3(22.6f, 0f, -58f));

            void Torn(List<Vector3> path, string line, Vector3? sayAt = null)
            {
                Vector3 end = path[path.Count - 1], way = (end - path[path.Count - 3]).normalized;
                var copper = new SlabMesh { Grounded = false, Tint = new Color(0.80f, 0.42f, 0.16f) };
                var dice = new System.Random(StableHash(line));
                for (int i = 0; i < 5; i++) // растрёпанные жилы
                {
                    Vector3 off = new Vector3((float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() * 0.6f, (float)dice.NextDouble() - 0.5f) * 0.55f;
                    copper.Tube(new[] { end - way * 0.05f, end + way * 0.22f + off * 0.35f, end + way * 0.42f + off }, 0.03f, 4, 0f, Color.white);
                }
                LabModel(s.Root, "Torn" + works.Sparks.Count, copper.Save(LabFolder + "Torn" + works.Sparks.Count + ".asset"), paint);
                var spark = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorksEffects + "FX_WorksSparks.prefab"), s.Environment);
                spark.name = "LabSpark_" + (works.Sparks.Count + 1);
                spark.transform.position = end - way * 0.7f + new Vector3(-0.2f, 0.35f, -0.2f); // не под ковшом и столбом
                spark.transform.localScale = Vector3.one * 1.8f;
                works.Sparks.Add(spark);
                LabNotice(s, "LabTorn_" + works.Sparks.Count, sayAt ?? new Vector3(end.x, 0f, end.z), 3f, line);
            }

            // Экскаватор перебил кабель ковшом, столб упал на второй; у каждого обрыва — находка
            s.Put("Quarry/Excavator", -30.4f, 34f, 170f);
            s.Crate(-25.6f, 30.4f);
            GameObject pole = Oil(s.Root, Wk + "WkLight", new Vector3(-37.4f, 0.2f, -50.6f), Quaternion.Euler(0f, 62f, 0f) * Quaternion.Euler(86f, 0f, 0f));
            pole.name = "FallenPole";
            HospSupport(s.Solids, new Vector3(-34.9f, 0.4f, -49.3f), new Vector3(0.5f, 0.8f, 5.6f), 62f);
            s.Take("Столб", new Rect(-37.5f, -50.8f, 5.2f, 3f));
            s.Crate(-29.2f, -50.4f);
            s.Crate(26f, -57.6f);
        }

        private static void LabNotice(WorksSite s, string name, Vector3 at, float near, params string[] lines)
        {
            var spot = new GameObject("Notice_" + name); // приставка обязательна: карта подписывает район по имени объекта (RaidMap)
            spot.transform.SetParent(s.Environment, false);
            spot.transform.position = at;
            spot.AddComponent<NoticeSpot>().SetupInEditor(near, 5f, "", "", lines);
        }

        // ---------- Генератор, щитки, свет ----------

        private static void LabGenerator(WorksSite s, LabWorks works, Vector3 at)
        {
            var root = new GameObject("LabGenerator");
            root.transform.SetParent(s.Environment, false);
            root.transform.position = at;
            Transform body = MilLoose(root.transform, "Quarry/Generator", at).transform;
            var solid = root.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 1f, 0f);
            solid.size = new Vector3(3.9f, 2f, 1.7f);
            s.Take("Quarry/Generator", new Rect(at.x - 2f, at.z - 0.95f, 4f, 1.9f));
            s.Free.Add(new Rect(at.x - 2.6f, at.z - 4.4f, 5.2f, 3.4f));
            works.Bulbs.Add(MilBulb(root.transform, new Vector3(1.3f, 1.7f, -1f), new Vector3(0.26f, 0.26f, 0.14f), MilLampOff));
            root.AddComponent<HoldSpot>().SetupInEditor(8f, 3f, 5f, 45f, false, 3.1f, "ui.raid.lab_power_start", "ui.raid.lab_power_lost", new Vector3(0f, 0f, -1.4f));
            works.Power = root.AddComponent<LowerPower>();
            s.Lit(new Vector3(at.x, 3.6f, at.z - 2.2f), 10f, new Color(1f, 0.82f, 0.52f), LabPowerGroup, false);
        }

        /// <summary>Щиток у дальней стены постройки и лампа над её дверью.</summary>
        private static void LabBoard(WorksSite s, LabWorks works, Rect house, float x, Vector3 overDoor)
        {
            var at = new Vector3(x, 0f, house.yMax - 0.95f);
            s.Put(Ml + "Breaker", at.x, at.z);
            s.Free.Add(new Rect(at.x - 1.3f, at.z - 3.4f, 2.6f, 3f));
            var root = new GameObject("LabSwitch_" + (works.Boards.Count + 1));
            root.transform.SetParent(s.Environment, false);
            root.transform.position = at;
            Renderer board = MilBulb(root.transform, new Vector3(0f, 2.5f, -0.62f), new Vector3(0.3f, 0.3f, 0.14f), MilLampOff);
            bool west = overDoor.x < house.xMin; // лампа на западной стене смотрит на запад
            Renderer lamp = MilBulb(root.transform, overDoor - at, west ? new Vector3(0.34f, 0.46f, 0.8f) : new Vector3(0.8f, 0.46f, 0.34f), MilLampOff);
            int group = LabBoardGroup + works.Boards.Count;
            s.Lit(overDoor + (west ? Vector3.left : Vector3.back) * 0.9f, 7f, new Color(1f, 0.74f, 0.16f) * 1.15f, group, false);
            root.AddComponent<HoldSpot>().SetupInEditor(2.5f, 2.2f, 3.2f, 14f, false, 3.9f, "ui.raid.lab_switch_start", "", new Vector3(0f, 0f, -1.5f));
            var one = root.AddComponent<LabSwitch>();
            one.SetupInEditor(lamp, board, group, MilLampOff, LabLampYellow, MilLampGreen);
            works.Boards.Add(one);
        }

        private static Material LabLampYellow => GetOrCreateUnlitMaterial("LabLampYellow", new Color(1f, 0.80f, 0.20f));

        /// <summary>Фонарь площадки: ждёт генератора, потом светит и днём.</summary>
        private static void LabLamp(WorksSite s, LabWorks works, Transform bulbs, float x, float z, float yaw)
        {
            s.Put(Wk + "WkLight", x, z, yaw);
            Vector3 head = new Vector3(x, 5.0f, z) + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.45f;
            works.Bulbs.Add(MilBulb(bulbs, head, new Vector3(0.42f, 0.14f, 0.42f), MilLampOff));
            s.Lit(head + Vector3.up * 0.05f, 10f, new Color(1f, 0.80f, 0.50f), LabPowerGroup, false);
        }

        private static void LabFinish(WorksSite s, LabWorks works)
        {
            Transform bulbs = JunkDistrict(s.Environment, "LabBulbs");
            foreach (var (x, z, yaw) in new[]
                     {
                         (-21.6f, -22f, 160f), (22.4f, -22.4f, 200f), (-34.4f, -46f, 90f), (-34.2f, -70f, 90f), (40.4f, -34f, 270f), (40.4f, 0f, 270f), (40.4f, 26f, 270f), (28f, 41f, 180f), (-20f, 41.2f, 180f),
                         (-45f, -30f, 90f), (-45f, 4f, 90f), (-45.6f, 47f, 90f), (71.4f, -48f, 250f), (47.6f, 52.4f, 180f),
                     })
                LabLamp(s, works, bulbs, x, z, yaw);
            works.Gate = LabGate(s);
            works.Power.SetupInEditor(LabPowerGroup, LabDiesel, works.Power.GetComponentsInChildren<LODGroup>().Select(g => g.transform).First(), works.Bulbs.ToArray(), MilLampOn, "ui.raid.lab_power_on");
            var site = new GameObject("LabSite").AddComponent<LabSite>();
            site.transform.SetParent(s.Environment, false);
            site.SetupInEditor(works.Power, works.Gate, works.Boards.ToArray(), works.Sparks.ToArray());
            LabNotice(s, "LabWelcome", LabStart, 6f, "ui.raid.lab_welcome");
        }
    }
}
