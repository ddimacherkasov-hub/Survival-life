using System.Collections.Generic;
using SurvivalLife.Camp;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Комнаты пробы бункера: бетонная коробка без передней стены и обстановка. Мебель — готовые модели Дома, свалки и этажей
    /// «Карьера-4»; грядки под лампами и наковальня собраны кодом (<see cref="SlabMesh"/>).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private sealed class BunkerFit
        {
            public BunkerRoom Room;
            public Transform Place;
            public WorksSite Site;
            public LabThings Things;
            public BunkerProbe.Stage Stage;

            private const float Half = RoomW * 0.5f;
            private Color wall, floor, lamp;
            private float power = 1f;

            public void Build(string stage)
            {
                switch (Room.Kind)
                {
                    case "workshop": wall = Rgb(0.66f, 0.75f, 0.80f); floor = Rgb(0.62f, 0.62f, 0.62f); lamp = Rgb(1f, 0.93f, 0.80f); break;
                    case "living": wall = Rgb(0.90f, 0.78f, 0.62f); floor = Rgb(0.76f, 0.60f, 0.46f); lamp = Rgb(1f, 0.84f, 0.60f); break;
                    case "garden": wall = Rgb(0.68f, 0.80f, 0.66f); floor = Rgb(0.60f, 0.63f, 0.60f); lamp = Rgb(1f, 0.86f, 0.94f); break;
                    default: wall = Rgb(0.42f, 0.41f, 0.39f); floor = Rgb(0.36f, 0.35f, 0.33f); lamp = Rgb(0.62f, 0.70f, 0.80f); power = 0.34f; break;
                }
                Shell();
                switch (Room.Kind)
                {
                    case "workshop": Workshop(); break;
                    case "living": Living(); break;
                    case "garden": Garden(); break;
                    default: Empty(); break;
                }
                if (power > 0.5f)
                {
                    var light = new GameObject("Light", typeof(Light)).GetComponent<Light>();
                    light.transform.SetParent(Place, false);
                    light.transform.localPosition = new Vector3(0f, 2.3f, 0.9f);
                    light.type = LightType.Point;
                    light.range = 6.2f;
                    light.intensity = 3.5f;
                    light.color = lamp;
                    light.shadows = LightShadows.None;
                }
                Stage.signs.Add(new BunkerProbe.Sign { key = Name, at = Place.position + new Vector3(-Half + 0.12f, RoomH + RoomSlab * 0.5f, 0f) });
            }

            private string Name => Room.Kind == "workshop" ? "building.workshop.name" : "ui.bunker.room." + Room.Kind;

            private Color Lit(Vector3 p, Vector3 n)
            {
                float sum = 0.20f;
                foreach (float x in new[] { -2.1f, 2.1f })
                {
                    Vector3 to = new Vector3(x, RoomH - 0.25f, 2.1f) - p;
                    float away = to.magnitude;
                    sum += (0.30f + 0.70f * Mathf.Clamp01(Vector3.Dot(n, to / Mathf.Max(0.01f, away)))) * 1.0f / (1f + away * away / 5.5f);
                }
                float Corner(float gap) => 1f - 0.42f * Mathf.Exp(-Mathf.Max(0f, gap) / 0.34f);
                if (Mathf.Abs(n.x) < 0.5f) sum *= Corner(Half - Mathf.Abs(p.x));
                if (Mathf.Abs(n.y) < 0.5f) sum *= Corner(p.y) * Corner(RoomH - p.y);
                if (Mathf.Abs(n.z) < 0.5f) sum *= Corner(RoomD - p.z);
                return Color.Lerp(Color.white, lamp, 0.55f) * (sum * Mathf.Lerp(0.9f, 2.1f, power)); // картинка бетона тёмная
            }

            /// <summary>Стены, пол и потолок; проёмы к лифту и к соседям открыты спереди, чтобы было видно, как люди проходят.</summary>
            private void Shell()
            {
                var s = new BunkerShell { Light = Lit, Tile = 5f };
                Color ceiling = Color.Lerp(wall, Rgb(0.45f, 0.45f, 0.44f), 0.6f), low = wall * 0.70f, trim = Rgb(0.30f, 0.29f, 0.28f);
                low.a = 1f;
                Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
                s.Panel(new Vector3(-Half, 0f, 0f), X * RoomW, Z * RoomD, Vector3.up, floor);
                s.Panel(new Vector3(-Half, RoomH, 0f), X * RoomW, Z * RoomD, Vector3.down, ceiling);
                s.Panel(new Vector3(-Half, 1.15f, RoomD), X * RoomW, Y * (RoomH - 1.15f), Vector3.back, wall);
                s.Panel(new Vector3(-Half, 0f, RoomD), X * RoomW, Y * 1.1f, Vector3.back, low);
                s.Box(new Vector3(-Half, 1.1f, RoomD - 0.05f), new Vector3(Half, 1.16f, RoomD), trim);
                foreach (float side in new[] { -1f, 1f })
                {
                    bool open = !(Room.Last && side == Mathf.Sign(Room.Column));
                    Vector3 inward = new Vector3(-side, 0f, 0f);
                    float from = open ? DoorZ : 0f;
                    s.Panel(new Vector3(side * Half, 1.1f, from), Z * (RoomD - from), Y * (RoomH - 1.1f), inward, wall);
                    s.Panel(new Vector3(side * Half, 0f, from), Z * (RoomD - from), Y * 1.1f, inward, low);
                    if (open)
                        s.Panel(new Vector3(side * Half, DoorH, 0f), Z * DoorZ, Y * (RoomH - DoorH), inward, wall);
                }
                foreach (float x in new[] { -3.3f, 0f, 3.3f }) // балки под потолком
                    s.Box(new Vector3(x - 0.13f, RoomH - 0.20f, 0.02f), new Vector3(x + 0.13f, RoomH, RoomD), ceiling * 0.85f);
                string id = Room.Kind + (Room.Last ? Room.Column > 0 ? "_R" : "_L" : "");
                s.Place(Place, "Shell", "Room_" + id, BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png"));

                // Срез перекрытий и стен: светлее породы, как на чертеже
                var cut = new BunkerShell { Tile = 5f, Cell = 1f };
                cut.Light = (p, n) => Color.white * (n.y > 0.5f ? 1.7f : n.y < -0.5f ? 0.7f : Mathf.Abs(n.x) > 0.5f ? 1.1f : 1.75f);
                Color slab = Rgb(0.58f, 0.57f, 0.54f);
                float inner = -Mathf.Sign(Room.Column); // к лифту
                float x0 = -Half - (inner < 0f ? RoomWall : 0f), x1 = Half + (inner > 0f ? RoomWall : 0f);
                if (Room.Last)
                    if (inner < 0f) x1 += RoomWall; else x0 -= RoomWall;
                cut.Panel(new Vector3(x0, RoomH, 0f), X * (x1 - x0), Y * RoomSlab, Vector3.back, slab);
                cut.Panel(new Vector3(x0, -RoomSlab, 0f), X * (x1 - x0), Y * RoomSlab, Vector3.back, slab);
                cut.Box(new Vector3(x0, -0.07f, -0.05f), new Vector3(x1, 0f, 0.02f), Rgb(0.34f, 0.33f, 0.32f));
                foreach (float side in new[] { -1f, 1f })
                {
                    bool outer = Room.Last && side != inner;
                    if (side != inner && !outer)
                        continue; // стену рисует сосед
                    float a = side > 0f ? Half : -Half - RoomWall;
                    float bottom = outer ? 0f : DoorH;
                    cut.Panel(new Vector3(a, bottom, 0f), X * RoomWall, Y * (RoomH - bottom), Vector3.back, slab);
                    if (outer)
                        continue;
                    cut.Panel(new Vector3(a, 0f, 0f), X * RoomWall, Z * DoorZ, Vector3.up, slab * 0.8f);
                    cut.Panel(new Vector3(a, DoorH, 0f), X * RoomWall, Z * DoorZ, Vector3.down, slab);
                    cut.Panel(new Vector3(a, 0f, DoorZ), X * RoomWall, Y * DoorH, Vector3.back, slab * 0.62f);
                    // Рама проёма
                    Color frame = Rgb(0.86f, 0.62f, 0.18f);
                    cut.Box(new Vector3(a - 0.04f, DoorH - 0.12f, -0.04f), new Vector3(a + RoomWall + 0.04f, DoorH, DoorZ), frame);
                    cut.Box(new Vector3(a - 0.04f, 0f, DoorZ - 0.10f), new Vector3(a + RoomWall + 0.04f, DoorH, DoorZ + 0.01f), Rgb(0.34f, 0.34f, 0.34f));
                    cut.Box(new Vector3(side > 0f ? a - 0.05f : a + RoomWall - 0.07f, 0f, DoorZ - 0.13f), new Vector3(side > 0f ? a + 0.07f : a + RoomWall + 0.05f, DoorH, DoorZ), frame);
                    if (Mathf.Abs(Room.Column) == 1)
                        cut.Panel(new Vector3(a + (side > 0f ? RoomWall : 0f), DoorH, 0f), Z * 3f, Y * (RoomStorey - DoorH), Vector3.right * side, slab * 1.1f); // со стороны шахты
                }
                cut.Place(Place, "Cut", "Cut_" + (Room.Last ? "Last" : "Mid") + (Room.Column > 0 ? "_R" : "_L"), BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png"));
                foreach (float x in new[] { -2.1f, 2.1f })
                {
                    Renderer bulb = MilBulb(Place, new Vector3(x, RoomH - 0.26f, 2.1f), new Vector3(1.5f, 0.10f, 0.24f), power > 0.5f ? MilLampOn : MilLampOff);
                    bulb.gameObject.isStatic = true;
                }
            }

            // ---------- Обстановка ----------

            private void Spot(float x, float z, float yaw, BunkerPose pose, string doing, string trade = "") => Stage.spots.Add(new BunkerSpot
            {
                At = Place.position + new Vector3(x, 0f, z), Yaw = yaw, Floor = Room.Floor, Pose = pose, RoomKey = Name, DoingKey = "ui.bunker.do." + doing, Trade = trade,
            });

            /// <summary>Готовая модель: середина по x, спиной к задней стене с зазором gap. Возвращает верх модели.</summary>
            private float Prop(string id, float x, float gap, float yaw = 180f, float y = 0f, float scale = 1f)
            {
                Bounds b = Turned(Site.Size(id), yaw, scale);
                GameObject go = Oil(Place, id, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
                go.transform.localPosition = new Vector3(x - b.center.x, y - b.min.y, RoomD - gap - b.max.z);
                Shadow(x, RoomD - gap - b.extents.z, b.size, y);
                return y + b.size.y;
            }

            /// <summary>Вещь из кода (LabThings).</summary>
            private float Thing(string id, float x, float gap, float yaw = 0f, float y = 0f)
            {
                Bounds b = Turned(Things.Shape(id).bounds, yaw, 1f);
                GameObject go = Things.Put(id, 0f, 0f, yaw, 10f);
                go.transform.SetParent(Place, false);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                go.transform.localPosition = new Vector3(x - b.center.x, y - b.min.y, RoomD - gap - b.max.z);
                Shadow(x, RoomD - gap - b.extents.z, b.size, y);
                return y + b.size.y;
            }

            private void Shadow(float x, float z, Vector3 size, float y)
            {
                if (y > 0.1f || size.y < 0.15f)
                    return;
                BunkerBlob(Place, "Shade", new Vector2(size.x * 1.12f + 0.45f, size.z * 1.12f + 0.55f), 0.8f, true).transform.localPosition = new Vector3(x, 0.02f, z - 0.06f);
            }

            private static Bounds Turned(Bounds b, float yaw, float scale)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                var result = new Bounds(turn * b.center * scale, Vector3.zero);
                for (int i = 0; i < 8; i++)
                    result.Encapsulate(turn * (b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1))) * scale);
                return result;
            }

            private void Workshop()
            {
                Prop("Workbench/Bench_A", -2.3f, 0.12f);
                Prop("Works/Locker", -0.25f, 0.05f);
                Prop("Works/Lathe", 1.75f, 0.15f, 180f, 0f, 0.92f);
                Prop("Works/Welder", 3.2f, 0.9f, 180f, 0f, 0.9f);
                Made("Anvil", -0.75f, 1.75f, 20f);
                Spot(-1.25f, 1.55f, 75f, BunkerPose.Repair, "repair", "workshop");
                Spot(2.1f, 1.9f, 20f, BunkerPose.Stand, "look");
            }

            private void Living()
            {
                Prop("Rooms/furn_bed_a", -2.45f, 0.2f, 90f);
                Thing("Sofa", 0.75f, 0.15f);
                Thing("Tv", 3.05f, 1.3f, 60f);
                Thing("Rug", 1.0f, 1.7f);
                Prop("Rooms/furn_shelves", 2.6f, 0.05f);
                Spot(0.1f, 2.35f, 150f, BunkerPose.Stand, "rest");
                Spot(1.6f, 2.2f, 215f, BunkerPose.Stand, "rest");
                Spot(-1.0f, 2.2f, 160f, BunkerPose.Heal, "heal", "infirmary");
            }

            private void Garden()
            {
                Made("GrowRack", -2.35f, 3.75f, 0f);
                Made("GrowRack", 0.35f, 3.75f, 0f);
                Made("WaterTank", 2.95f, 3.7f, 0f);
                Made("GrowBed", -1.2f, 2.35f, 0f);
                Spot(0.75f, 2.1f, -80f, BunkerPose.Dig, "dig", "garden");
                Spot(2.3f, 2.2f, 30f, BunkerPose.Stand, "water");
            }

            private void Empty()
            {
                Prop("Military/Rubble", -2.2f, 0.3f, 160f);
                Prop("MeatPlant/Pallets_A", 1.9f, 0.4f, 170f);
                Spot(0.6f, 2f, 200f, BunkerPose.Stand, "plan");
            }

            // ---------- Чего среди моделей нет ----------

            private void Made(string id, float x, float z, float yaw)
            {
                Mesh mesh = Shape(id).Save(BunkerFolder + id + ".asset");
                GameObject go = LabModel(Place, id, mesh, BunkerMaterial("M_BunkerPlain", null));
                go.transform.localPosition = new Vector3(x, 0f, z);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Vector3 size = mesh.bounds.size;
                Shadow(x, z, size, 0f);
            }

            private static SlabMesh Shape(string id)
            {
                var m = new SlabMesh { Grounded = false };
                void B(Color c, float x0, float y0, float z0, float x1, float y1, float z1)
                {
                    m.Tint = c;
                    m.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), y0 > 0.2f);
                }
                void T(Color c, float r, params Vector3[] path)
                {
                    m.Tint = c;
                    int sides = r > 0.2f ? 20 : 10;
                    m.Tube(path, r, sides, 0f, Color.white);
                    m.Disc(path[0], path[0] - path[1], r, sides);
                    m.Disc(path[path.Length - 1], path[path.Length - 1] - path[path.Length - 2], r, sides);
                }
                Color steel = Rgb(0.46f, 0.49f, 0.51f), dark = Rgb(0.20f, 0.21f, 0.23f), white = Rgb(0.74f, 0.77f, 0.76f), soil = Rgb(0.27f, 0.19f, 0.13f), wood = Rgb(0.50f, 0.35f, 0.21f);
                var dice = new System.Random(id.Length * 31);
                float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
                void Plant(float x, float y, float z, float high, int kind)
                {
                    Color leaf = kind == 0 ? Rgb(0.36f, 0.66f, 0.22f) : kind == 1 ? Rgb(0.24f, 0.52f, 0.20f) : Rgb(0.52f, 0.72f, 0.26f);
                    int blades = kind == 1 ? 7 : 6;
                    float spin = R(0f, 6f);
                    for (int i = 0; i < blades; i++)
                    {
                        float a = spin + i * Mathf.PI * 2f / blades, lean = R(0.45f, 0.8f), tall = high * R(0.75f, 1.1f);
                        Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-way.z, 0f, way.x) * high * 0.24f, root = new Vector3(x, y, z);
                        Vector3 middle = root + way * tall * lean * 0.55f + Vector3.up * tall * 0.62f, tip = root + way * tall * lean + Vector3.up * tall * (kind == 1 ? 0.95f : 0.6f);
                        m.Tint = leaf * R(0.82f, 1.1f);
                        foreach (float face in new[] { 1f, -1f })
                        {
                            Vector3 up = Vector3.Cross(side, middle - root).normalized * face;
                            m.Quad(root - side * 0.15f, root + side * 0.15f, middle + side, middle - side, up);
                            m.Quad(middle - side, middle + side, tip + side * 0.1f, tip - side * 0.1f, up);
                        }
                    }
                    if (kind == 1)
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 at = new Vector3(x + R(-0.12f, 0.12f), y + high * R(0.3f, 0.7f), z - R(0.06f, 0.14f));
                            m.Tint = Rgb(0.86f, 0.20f, 0.12f);
                            Ball(at, 0.045f);
                        }
                }
                void Ball(Vector3 at, float r)
                {
                    Vector3 On(int i, int k)
                    {
                        float a = i * Mathf.PI / 3f, h = k * Mathf.PI / 4f - Mathf.PI * 0.5f;
                        return at + new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h)) * r;
                    }
                    for (int i = 0; i < 6; i++)
                        for (int k = 1; k < 3; k++)
                            m.Quad(On(i, k), On(i, k + 1), On(i + 1, k + 1), On(i + 1, k), On(i, k) + On(i + 1, k + 1) - at * 2f);
                }
                switch (id)
                {
                    case "GrowRack": // две полки: салат внизу, помидоры сверху, над каждой лампа
                        foreach (float x in new[] { -1.2f, 1.12f })
                            foreach (float z in new[] { -0.42f, 0.34f })
                                B(steel, x, 0f, z, x + 0.08f, 2.5f, z + 0.08f);
                        for (int shelf = 0; shelf < 2; shelf++)
                        {
                            float y = 0.45f + shelf * 1.05f;
                            B(white, -1.18f, y, -0.44f, 1.18f, y + 0.20f, 0.42f);
                            B(soil, -1.12f, y + 0.20f, -0.38f, 1.12f, y + 0.215f, 0.36f);
                            for (int i = 0; i < 6; i++)
                                foreach (float z in new[] { -0.2f, 0.18f })
                                    Plant(-0.95f + i * 0.38f + R(-0.04f, 0.04f), y + 0.2f, z, shelf == 0 ? 0.30f : 0.46f, shelf == 0 ? (i % 2) * 2 : 1);
                            B(dark, -1.1f, y + 0.92f, -0.12f, 1.1f, y + 0.98f, 0.10f);
                            B(Rgb(1f, 0.62f, 0.92f) * 1.6f, -1.05f, y + 0.895f, -0.09f, 1.05f, y + 0.92f, 0.07f);
                        }
                        T(Rgb(0.25f, 0.45f, 0.62f), 0.035f, new Vector3(-1.25f, 0.1f, 0.3f), new Vector3(-1.25f, 2.3f, 0.3f));
                        break;
                    case "GrowBed": // низкая грядка: здесь рыхлят тяпкой
                        B(wood, -1.5f, 0f, -0.45f, 1.5f, 0.24f, -0.38f);
                        B(wood, -1.5f, 0f, 0.38f, 1.5f, 0.24f, 0.45f);
                        B(wood, -1.5f, 0f, -0.45f, -1.43f, 0.24f, 0.45f);
                        B(wood, 1.43f, 0f, -0.45f, 1.5f, 0.24f, 0.45f);
                        B(soil, -1.43f, 0f, -0.38f, 1.43f, 0.18f, 0.38f);
                        for (int i = 0; i < 6; i++)
                            foreach (float z in new[] { -0.16f, 0.18f })
                                Plant(-1.25f + i * 0.34f, 0.17f, z, 0.30f + (i % 3) * 0.05f, i % 2 * 2);
                        break;
                    case "WaterTank":
                        T(Rgb(0.30f, 0.52f, 0.68f), 0.62f, new Vector3(0f, 0.12f, 0f), new Vector3(0f, 1.75f, 0f));
                        T(Rgb(0.24f, 0.43f, 0.57f), 0.65f, new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0.63f, 0f));
                        T(Rgb(0.24f, 0.43f, 0.57f), 0.65f, new Vector3(0f, 1.25f, 0f), new Vector3(0f, 1.33f, 0f));
                        T(steel, 0.24f, new Vector3(0f, 1.75f, 0f), new Vector3(0f, 1.9f, 0f));
                        B(dark, -0.7f, 0f, -0.7f, 0.7f, 0.12f, 0.7f);
                        T(steel, 0.05f, new Vector3(-0.3f, 0.3f, -0.5f), new Vector3(-0.3f, 0.3f, -0.8f), new Vector3(-0.3f, 0.18f, -0.85f));
                        T(steel, 0.05f, new Vector3(0f, 1.85f, 0f), new Vector3(0f, 2.5f, 0.1f), new Vector3(-1.2f, 2.55f, 0.3f));
                        break;
                    case "Anvil":
                        T(wood, 0.26f, Vector3.zero, new Vector3(0f, 0.52f, 0f));
                        B(dark, -0.16f, 0.52f, -0.12f, 0.16f, 0.60f, 0.12f);
                        B(dark, -0.09f, 0.60f, -0.07f, 0.09f, 0.70f, 0.07f);
                        B(Rgb(0.34f, 0.36f, 0.38f), -0.26f, 0.70f, -0.10f, 0.24f, 0.82f, 0.10f);
                        B(Rgb(0.34f, 0.36f, 0.38f), 0.24f, 0.74f, -0.05f, 0.42f, 0.81f, 0.05f);
                        break;
                }
                return m;
            }
        }
    }
}
