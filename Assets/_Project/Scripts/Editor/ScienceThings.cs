using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Мелкая обстановка этажей «Карьера-4», которой нет среди готовых моделей: чемоданы, рамки досмотра, холодильники, тренажёры,
    /// диван, детские рисунки. Всё собрано кодом (<see cref="SlabMesh"/>), сетки лежат в Props/ScienceFloors.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string LabFloorsFolder = PropsFolder + "ScienceFloors/";

        private sealed class LabThings
        {
            private readonly WorksSite s;
            private readonly Material paint;
            private readonly Dictionary<string, Mesh> ready = new Dictionary<string, Mesh>();

            public LabThings(WorksSite site)
            {
                s = site;
                paint = LabMaterial("M_LabPaint.mat", null);
                if (!AssetDatabase.IsValidFolder(LabFloorsFolder.TrimEnd('/')))
                    AssetDatabase.CreateFolder(PropsFolder.TrimEnd('/'), "ScienceFloors");
            }

            private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            private static Color C(float r, float g, float b) => new Color(r, g, b);

            /// <summary>Одна сетка без коллайдера: колба и створка собираются из частей.</summary>
            public Mesh Shape(string id)
            {
                if (!ready.TryGetValue(id, out Mesh mesh))
                    ready[id] = mesh = Make(id).Save(LabFloorsFolder + id + ".asset");
                return mesh;
            }

            /// <summary>Поставить вещь: лицо модели смотрит в −z (на камеру), yaw 0 — так и стоит.</summary>
            public GameObject Put(string id, float x, float z, float yaw = 0f, float y = 0f)
            {
                Mesh mesh = Shape(id);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                GameObject go = LabModel(s.Root, id, mesh, paint);
                go.transform.SetPositionAndRotation(V(x, y, z), turn);
                Vector3 solid = Solid(id);
                if (solid.x > 0f && y < 0.5f)
                {
                    HospSupport(s.Solids, V(x, solid.y * 0.5f, z), solid, yaw);
                    float c = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), n = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
                    float w = solid.x * c + solid.z * n, d = solid.x * n + solid.z * c;
                    s.Take(id, new Rect(x - w * 0.5f, z - d * 0.5f, w, d));
                }
                return go;
            }

            /// <summary>Рамка: пройти можно, стойки твёрдые.</summary>
            public void Frame(float x, float z)
            {
                Put("Frame", x, z);
                foreach (float side in new[] { -1.15f, 1.15f })
                    HospSupport(s.Solids, V(x + side, 1.2f, z), V(0.4f, 2.4f, 0.8f));
                s.Free.Add(new Rect(x - 1f, z - 3f, 2f, 6f));
            }

            private static Vector3 Solid(string id)
            {
                switch (id)
                {
                    case "Case_A": case "Case_B": case "Case_C": return V(0.8f, 0.6f, 0.34f);
                    case "Scanner": return V(1.5f, 1.7f, 5f);
                    case "Fridge": return V(1.15f, 2.1f, 0.85f);
                    case "Counter": return V(3f, 0.95f, 0.9f);
                    case "Treadmill": return V(0.95f, 1.2f, 1.9f);
                    case "BenchPress": return V(1.9f, 1.2f, 1.6f);
                    case "Dumbbells": return V(2.2f, 1f, 0.6f);
                    case "Bag": return V(0.8f, 2f, 0.8f);
                    case "Sofa": return V(2.7f, 0.85f, 1.05f);
                    case "Armchair": return V(1.15f, 0.85f, 1.05f);
                    case "Tv": return V(1.9f, 1.5f, 0.55f);
                    case "PingPong": return V(2.75f, 0.85f, 1.55f);
                    case "MonitorWall": return V(6.2f, 3.1f, 0.8f);
                    case "OfficeChair": return V(0.7f, 1f, 0.7f);
                    case "WarpDoor": return V(4.8f, 3.4f, 0.7f);
                    case "GlassWall": return V(4f, 3f, 0.4f);
                    case "ButtonPost": return V(0.6f, 1.2f, 0.5f);
                    case "HallColumn": return V(1.6f, 4f, 1.6f);
                    case "ControlDesk": return V(3.2f, 1.1f, 1.2f);
                    case "FlaskDead": return V(1.9f, 2.9f, 1.9f);
                    case "SmallFlasks": return V(2.4f, 1.6f, 0.9f);
                    case "PipeStand": return V(2.4f, 2f, 0.8f);
                    case "BigScreen": return V(5f, 3f, 0.5f);
                    default: return Vector3.zero; // коврики, рисунки, рамки
                }
            }

            private static SlabMesh Make(string id)
            {
                var m = new SlabMesh { Grounded = false };
                void B(Color c, float x0, float y0, float z0, float x1, float y1, float z1)
                {
                    m.Tint = c;
                    m.Box(V(x0, y0, z0), V(x1, y1, z1), y0 > 0.3f);
                }
                void T(Color c, float r, int sides, params Vector3[] path)
                {
                    m.Tint = c;
                    m.Tube(path, r, sides, 0f, Color.white);
                    m.Disc(path[0], path[0] - path[1], r, sides);
                    m.Disc(path[path.Length - 1], path[path.Length - 1] - path[path.Length - 2], r, sides);
                }
                Color steel = C(0.62f, 0.65f, 0.67f), dark = C(0.16f, 0.17f, 0.19f), white = C(0.86f, 0.87f, 0.85f), brass = C(0.78f, 0.62f, 0.28f), wood = C(0.52f, 0.36f, 0.22f), black = C(0.09f, 0.09f, 0.10f);
                void FlaskFrame(bool pipe)
                {
                    Color body = C(0.36f, 0.42f, 0.44f), trim = C(0.22f, 0.26f, 0.28f);
                    T(body, 0.95f, 18, V(0f, 0f, 0f), V(0f, 0.72f, 0f));
                    T(trim, 1.0f, 18, V(0f, 0f, 0f), V(0f, 0.14f, 0f));
                    T(steel, 0.88f, 18, V(0f, 0.72f, 0f), V(0f, 0.86f, 0f));
                    B(C(0.50f, 0.55f, 0.55f), -0.55f, 0.12f, -1.12f, 0.55f, 0.66f, -0.7f); // пульт на тумбе
                    B(C(0.24f, 0.52f, 0.48f), -0.45f, 0.38f, -1.14f, -0.02f, 0.60f, -1.12f);
                    for (int i = 0; i < 6; i++)
                        B(i == 1 ? C(0.88f, 0.14f, 0.10f) : i == 4 ? C(0.92f, 0.72f, 0.20f) : white, 0.08f + i % 3 * 0.14f, 0.28f + i / 3 * 0.15f, -1.14f, 0.17f + i % 3 * 0.14f, 0.37f + i / 3 * 0.15f, -1.12f);
                    foreach (float turn in new[] { 45f, 135f, 225f, 315f }) // стойки
                    {
                        float x = Mathf.Sin(turn * Mathf.Deg2Rad) * 0.83f, z = Mathf.Cos(turn * Mathf.Deg2Rad) * 0.83f;
                        T(steel, 0.055f, 8, V(x, 0.8f, z), V(x, 2.9f, z));
                    }
                    T(trim, 0.92f, 18, V(0f, 2.84f, 0f), V(0f, 3.0f, 0f));
                    T(body, 0.80f, 18, V(0f, 3.0f, 0f), V(0f, 3.16f, 0f));
                    T(body, 0.52f, 14, V(0f, 3.16f, 0f), V(0f, 3.32f, 0f));
                    m.Tint = C(0.60f, 0.22f, 0.17f); // труба от крышки в стену
                    m.Tube(pipe ? new[] { V(0f, 3.3f, 0f), V(0f, 3.62f, 0.05f), V(0f, 3.76f, 0.25f), V(0f, 3.78f, 0.6f), V(0f, 3.78f, 2.4f) }
                        : new[] { V(0f, 3.3f, 0f), V(0f, 3.46f, 0.08f), V(0f, 3.52f, 0.3f), V(0f, 3.5f, 0.9f), V(0f, 3.36f, 1.2f), V(0f, 3f, 1.3f), V(0f, 0f, 1.3f) }, 0.15f, 10, 0f, Color.white);
                }
                void Teeth()
                {
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI / 7f, w = Mathf.PI / 14f, high = 0.86f + 0.18f + 0.34f * Mathf.Abs(Mathf.Sin(i * 2.3f));
                        Vector3 Edge(float turn, float y) => V(Mathf.Cos(turn) * 0.72f, y, Mathf.Sin(turn) * 0.72f);
                        m.Tint = C(0.66f, 0.80f, 0.80f);
                        foreach (float face in new[] { 1f, -1f })
                            m.Quad(Edge(a - w, 0.84f), Edge(a - w * 0.2f, high), Edge(a + w * 0.1f, high - 0.05f), Edge(a + w, 0.84f), V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * face);
                    }
                }
                switch (id)
                {
                    case "Case_A": Case(C(0.46f, 0.27f, 0.15f), C(0.28f, 0.16f, 0.09f), 0.40f, 0.56f); break;
                    case "Case_B": Case(C(0.24f, 0.36f, 0.46f), C(0.13f, 0.19f, 0.25f), 0.36f, 0.62f); break;
                    case "Case_C": Case(C(0.60f, 0.18f, 0.14f), C(0.34f, 0.10f, 0.08f), 0.32f, 0.46f); break;
                    case "Frame":
                        B(white, -1.35f, 0f, -0.4f, -0.95f, 2.4f, 0.4f);
                        B(white, 0.95f, 0f, -0.4f, 1.35f, 2.4f, 0.4f);
                        B(white, -1.35f, 2.4f, -0.4f, 1.35f, 2.85f, 0.4f);
                        B(C(0.20f, 0.36f, 0.42f), -1.0f, 2.48f, -0.44f, 1.0f, 2.77f, -0.40f);
                        B(C(0.95f, 0.16f, 0.10f), 0.55f, 2.54f, -0.48f, 0.85f, 2.71f, -0.43f);
                        foreach (float x in new[] { -1.37f, 0.93f })
                            for (int i = 0; i < 3; i++)
                                B(brass, x, 0.05f + i * 0.24f, -0.43f, x + 0.44f, 0.17f + i * 0.24f, -0.39f);
                        break;
                    case "Scanner":
                        B(steel, -0.55f, 0f, -2.5f, 0.55f, 0.72f, 2.5f);
                        B(black, -0.45f, 0.72f, -2.5f, 0.45f, 0.77f, 2.5f);
                        for (float z = -2.3f; z < 2.4f; z += 0.42f)
                            B(C(0.22f, 0.22f, 0.24f), -0.45f, 0.77f, z, 0.45f, 0.785f, z + 0.05f);
                        B(white, -0.75f, 0.3f, -0.95f, 0.75f, 1.7f, 0.95f);
                        B(black, -0.42f, 0.80f, -0.98f, 0.42f, 1.36f, -0.94f);
                        B(C(0.20f, 0.36f, 0.42f), -0.78f, 0.62f, -0.7f, -0.74f, 1.3f, 0.7f);
                        B(brass, -0.6f, 1.48f, -0.98f, 0.6f, 1.6f, -0.94f);
                        break;
                    case "Fridge":
                        B(white, -0.55f, 0f, -0.38f, 0.55f, 2.1f, 0.4f);
                        B(C(0.93f, 0.94f, 0.92f), -0.52f, 0.12f, -0.43f, 0.52f, 1.32f, -0.38f);
                        B(C(0.93f, 0.94f, 0.92f), -0.52f, 1.36f, -0.43f, 0.52f, 2.06f, -0.38f);
                        B(steel, 0.36f, 0.75f, -0.49f, 0.42f, 1.25f, -0.43f);
                        B(steel, 0.36f, 1.42f, -0.49f, 0.42f, 1.8f, -0.43f);
                        B(C(0.52f, 0.30f, 0.18f), -0.44f, 0.12f, -0.436f, -0.24f, 0.36f, -0.43f); // ржавчина
                        B(C(0.92f, 0.80f, 0.30f), -0.30f, 1.62f, -0.436f, -0.06f, 1.86f, -0.43f); // записка
                        break;
                    case "Counter":
                        B(C(0.40f, 0.46f, 0.46f), -1.5f, 0f, -0.42f, 1.5f, 0.86f, 0.42f);
                        B(steel, -1.55f, 0.86f, -0.47f, 1.55f, 0.94f, 0.47f);
                        for (int i = 0; i < 3; i++)
                            B(C(0.50f, 0.57f, 0.56f), -1.42f + i * 0.97f, 0.1f, -0.45f, -0.54f + i * 0.97f, 0.8f, -0.42f);
                        T(C(0.72f, 0.74f, 0.74f), 0.26f, 10, V(-0.95f, 0.94f, 0f), V(-0.95f, 1.30f, 0f));
                        T(C(0.55f, 0.20f, 0.14f), 0.2f, 10, V(-0.3f, 0.94f, 0.08f), V(-0.3f, 1.16f, 0.08f));
                        B(C(0.62f, 0.44f, 0.26f), 0.35f, 0.94f, -0.25f, 1.05f, 0.98f, 0.2f);
                        B(C(0.80f, 0.42f, 0.16f), 0.5f, 0.98f, -0.1f, 0.72f, 1.08f, 0.06f);
                        break;
                    case "Treadmill":
                        B(dark, -0.42f, 0f, -0.9f, 0.42f, 0.18f, 0.9f);
                        B(black, -0.3f, 0.18f, -0.88f, 0.3f, 0.21f, 0.75f);
                        foreach (float x in new[] { -0.42f, 0.36f })
                            B(steel, x, 0.18f, 0.66f, x + 0.06f, 1.12f, 0.74f);
                        B(dark, -0.46f, 1.05f, 0.58f, 0.46f, 1.32f, 0.74f);
                        B(C(0.35f, 0.80f, 0.72f), -0.2f, 1.12f, 0.565f, 0.2f, 1.26f, 0.58f);
                        foreach (float x in new[] { -0.44f, 0.38f })
                            B(C(0.70f, 0.16f, 0.12f), x, 0.92f, 0.0f, x + 0.06f, 0.99f, 0.66f);
                        break;
                    case "BenchPress":
                        B(C(0.58f, 0.13f, 0.11f), -0.2f, 0.42f, -0.8f, 0.2f, 0.54f, 0.6f);
                        B(dark, -0.14f, 0f, -0.7f, 0.14f, 0.42f, -0.58f);
                        B(dark, -0.14f, 0f, 0.4f, 0.14f, 0.42f, 0.52f);
                        foreach (float x in new[] { -0.55f, 0.47f })
                            B(steel, x, 0f, 0.42f, x + 0.08f, 1.12f, 0.52f);
                        T(steel, 0.025f, 8, V(-1.05f, 1.12f, 0.44f), V(1.05f, 1.12f, 0.44f));
                        foreach (float x in new[] { -0.92f, 0.80f })
                            T(black, 0.3f, 14, V(x, 1.12f, 0.44f), V(x + 0.12f, 1.12f, 0.44f));
                        break;
                    case "Dumbbells":
                        B(dark, -1.1f, 0f, -0.26f, -1.0f, 0.95f, 0.26f);
                        B(dark, 1.0f, 0f, -0.26f, 1.1f, 0.95f, 0.26f);
                        foreach (float y in new[] { 0.36f, 0.84f })
                        {
                            B(steel, -1.0f, y - 0.05f, -0.24f, 1.0f, y, 0.24f);
                            for (int i = 0; i < 5; i++)
                            {
                                float x = -0.8f + i * 0.4f;
                                T(steel, 0.02f, 6, V(x, y + 0.1f, -0.2f), V(x, y + 0.1f, 0.2f));
                                T(black, 0.09f, 8, V(x, y + 0.1f, -0.22f), V(x, y + 0.1f, -0.1f));
                                T(black, 0.09f, 8, V(x, y + 0.1f, 0.1f), V(x, y + 0.1f, 0.22f));
                            }
                        }
                        break;
                    case "Bag":
                        B(dark, -0.5f, 0f, 0.3f, 0.5f, 0.08f, 0.9f);
                        B(steel, -0.05f, 0f, 0.56f, 0.05f, 2.5f, 0.66f);
                        B(steel, -0.05f, 2.42f, -0.06f, 0.05f, 2.5f, 0.66f);
                        T(steel, 0.02f, 6, V(0f, 2.42f, 0f), V(0f, 2.0f, 0f));
                        T(C(0.55f, 0.14f, 0.11f), 0.24f, 12, V(0f, 2.0f, 0f), V(0f, 0.75f, 0f));
                        break;
                    case "Sofa": Seat(1.3f, 3, C(0.26f, 0.42f, 0.42f), C(0.33f, 0.52f, 0.50f)); break;
                    case "Armchair": Seat(0.55f, 1, C(0.60f, 0.40f, 0.18f), C(0.72f, 0.50f, 0.24f)); break;
                    case "Tv":
                        B(wood, -0.95f, 0f, -0.26f, 0.95f, 0.5f, 0.26f);
                        B(C(0.40f, 0.27f, 0.16f), -0.88f, 0.07f, -0.28f, -0.05f, 0.43f, -0.26f);
                        B(C(0.40f, 0.27f, 0.16f), 0.05f, 0.07f, -0.28f, 0.88f, 0.43f, -0.26f);
                        B(black, -0.72f, 0.58f, -0.08f, 0.72f, 1.46f, 0.08f);
                        B(C(0.24f, 0.33f, 0.38f), -0.66f, 0.64f, -0.10f, 0.66f, 1.40f, -0.08f);
                        B(black, -0.18f, 0.5f, -0.1f, 0.18f, 0.6f, 0.1f);
                        break;
                    case "PingPong":
                        B(C(0.12f, 0.36f, 0.30f), -1.37f, 0.72f, -0.76f, 1.37f, 0.78f, 0.76f);
                        foreach (float z in new[] { -0.76f, -0.015f, 0.73f })
                            B(white, -1.37f, 0.78f, z, 1.37f, 0.785f, z + 0.03f);
                        foreach (float x in new[] { -1.37f, 1.34f })
                            B(white, x, 0.78f, -0.76f, x + 0.03f, 0.785f, 0.76f);
                        B(C(0.80f, 0.82f, 0.80f), -0.015f, 0.78f, -0.84f, 0.015f, 0.93f, 0.84f);
                        foreach (float x in new[] { -1.1f, 1.0f })
                            foreach (float z in new[] { -0.6f, 0.5f })
                                B(dark, x, 0f, z, x + 0.1f, 0.72f, z + 0.1f);
                        T(C(0.75f, 0.18f, 0.12f), 0.09f, 10, V(0.7f, 0.785f, 0.2f), V(0.7f, 0.81f, 0.2f));
                        T(white, 0.03f, 6, V(-0.4f, 0.785f, -0.3f), V(-0.4f, 0.84f, -0.3f));
                        break;
                    case "Mat":
                        B(C(0.20f, 0.34f, 0.52f), -1.9f, 0f, -1.2f, -0.02f, 0.06f, 1.2f);
                        B(C(0.62f, 0.20f, 0.15f), 0.02f, 0f, -1.2f, 1.9f, 0.06f, 1.2f);
                        break;
                    case "Rug":
                        B(C(0.48f, 0.16f, 0.14f), -2.2f, 0f, -1.5f, 2.2f, 0.025f, 1.5f);
                        B(C(0.74f, 0.60f, 0.36f), -1.95f, 0.02f, -1.25f, 1.95f, 0.03f, 1.25f);
                        B(C(0.40f, 0.14f, 0.13f), -1.7f, 0.025f, -1.0f, 1.7f, 0.035f, 1.0f);
                        break;
                    case "Drawing_House": // дом, солнце и трава
                        Sheet();
                        Flat(C(0.30f, 0.62f, 0.24f), -0.42f, 0.04f, 0.42f, 0.13f);
                        Flat(C(0.82f, 0.34f, 0.20f), -0.26f, 0.13f, 0.10f, 0.36f);
                        Flat(C(0.30f, 0.50f, 0.80f), -0.15f, 0.20f, -0.03f, 0.30f);
                        Roof(C(0.46f, 0.24f, 0.14f), -0.31f, 0.36f, 0.15f, 0.52f);
                        Flat(C(0.96f, 0.78f, 0.16f), 0.24f, 0.42f, 0.38f, 0.56f);
                        break;
                    case "Drawing_Family": // трое за руки, у четвёртого лица нет
                        Sheet();
                        foreach (var (x, h, c) in new[] { (-0.28f, 0.40f, C(0.22f, 0.38f, 0.72f)), (-0.08f, 0.34f, C(0.80f, 0.24f, 0.42f)), (0.09f, 0.22f, C(0.90f, 0.66f, 0.18f)), (0.30f, 0.46f, C(0.12f, 0.12f, 0.13f)) })
                        {
                            Flat(c, x - 0.055f, 0.06f, x + 0.055f, h - 0.1f);
                            Flat(c == C(0.12f, 0.12f, 0.13f) ? c : C(0.93f, 0.72f, 0.55f), x - 0.05f, h - 0.1f, x + 0.05f, h);
                        }
                        break;
                    case "Drawing_Monster": // зелёный великан в клетке
                        Sheet();
                        Flat(C(0.34f, 0.58f, 0.26f), -0.18f, 0.06f, 0.18f, 0.42f);
                        Flat(C(0.34f, 0.58f, 0.26f), -0.10f, 0.42f, 0.10f, 0.54f);
                        Flat(C(0.90f, 0.12f, 0.08f), -0.07f, 0.46f, -0.02f, 0.50f, 0.006f);
                        Flat(C(0.90f, 0.12f, 0.08f), 0.02f, 0.46f, 0.07f, 0.50f, 0.006f);
                        for (int i = 0; i < 6; i++)
                            Flat(C(0.10f, 0.10f, 0.12f), -0.36f + i * 0.14f, 0.03f, -0.335f + i * 0.14f, 0.58f, 0.010f);
                        break;
                    case "MonitorWall": // пост наблюдения: сами экраны светятся, их ставит FurnishFloor3
                        B(dark, -3.1f, 0f, -0.1f, 3.1f, 3.1f, 0.4f);
                        B(steel, -3.15f, 0.72f, -0.55f, 3.15f, 0.82f, 0.1f);
                        B(C(0.30f, 0.33f, 0.35f), -3.1f, 0f, -0.4f, 3.1f, 0.72f, -0.1f);
                        for (int i = 0; i < 12; i++) // ручки и лампочки на пульте
                            B(i % 4 == 1 ? C(0.86f, 0.16f, 0.10f) : i % 3 == 0 ? brass : white, -2.9f + i * 0.5f, 0.82f, -0.42f, -2.78f + i * 0.5f, 0.88f, -0.3f);
                        for (int i = 0; i < 4; i++)
                            for (int k = 0; k < 2; k++)
                                B(black, -3.02f + i * 1.53f, 0.98f + k * 1.04f, -0.2f, -1.57f + i * 1.53f, 1.94f + k * 1.04f, -0.1f);
                        break;
                    case "OfficeChair":
                        T(dark, 0.05f, 8, V(0f, 0.1f, 0f), V(0f, 0.48f, 0f));
                        for (int i = 0; i < 5; i++)
                        {
                            float a = i * Mathf.PI * 0.4f;
                            T(dark, 0.035f, 6, V(0f, 0.11f, 0f), V(Mathf.Sin(a) * 0.32f, 0.05f, Mathf.Cos(a) * 0.32f));
                        }
                        B(C(0.24f, 0.29f, 0.33f), -0.28f, 0.48f, -0.28f, 0.28f, 0.58f, 0.26f);
                        B(C(0.24f, 0.29f, 0.33f), -0.25f, 0.66f, 0.2f, 0.25f, 1.16f, 0.28f);
                        B(dark, -0.05f, 0.5f, 0.26f, 0.05f, 0.8f, 0.31f);
                        break;
                    case "WarpDoor": // выгнутая дверь: из щели тянутся руки
                        B(C(0.40f, 0.41f, 0.40f), -2.4f, 0f, -0.3f, -1.8f, 3.4f, 0.35f);
                        B(C(0.40f, 0.41f, 0.40f), 1.8f, 0f, -0.3f, 2.4f, 3.4f, 0.35f);
                        B(C(0.40f, 0.41f, 0.40f), -2.4f, 2.9f, -0.3f, 2.4f, 3.4f, 0.35f);
                        for (int i = 0; i < 8; i++)
                            B(i % 2 == 0 ? C(0.90f, 0.68f, 0.14f) : black, -1.8f + i * 0.45f, 2.95f, -0.33f, -1.35f + i * 0.45f, 3.2f, -0.29f);
                        B(black, -1.8f, 0f, 0.1f, 1.8f, 2.9f, 0.3f);
                        foreach (float side in new[] { -1f, 1f }) // створки выдавило наружу: у щели дальше всего
                        {
                            Color leaf = C(0.44f, 0.20f, 0.16f), edge = C(0.30f, 0.14f, 0.12f);
                            float[] far = { 0.02f, -0.12f, -0.30f, -0.44f }, at = { 1.8f, 1.25f, 0.7f, 0.24f };
                            for (int i = 0; i < 3; i++)
                                for (int k = 0; k < 3; k++)
                                {
                                    float y0 = k * 0.96f, y1 = y0 + 0.96f, b0 = Mathf.Sin((k + 0.02f) / 3f * Mathf.PI), b1 = Mathf.Sin((k + 0.98f) / 3f * Mathf.PI);
                                    float In(int c, float b) => 0.02f + (far[c] - 0.02f) * (0.35f + 0.65f * b);
                                    Vector3 p0 = V(side * at[i], y0, In(i, b0)), p1 = V(side * at[i], y1, In(i, b1)), p2 = V(side * (at[i + 1] - b1 * 0.05f), y1, In(i + 1, b1)), p3 = V(side * (at[i + 1] - b0 * 0.05f), y0, In(i + 1, b0));
                                    m.Tint = (i + k) % 2 == 0 ? leaf : leaf * 0.9f;
                                    m.Quad(p0, p1, p2, p3, Vector3.back);
                                    if (i == 2)
                                    {
                                        m.Tint = edge;
                                        m.Quad(p3, p2, p2 + V(0f, 0f, 0.3f), p3 + V(0f, 0f, 0.3f), V(-side, 0f, 0f));
                                    }
                                }
                        }
                        foreach (float y in new[] { 0.62f, 2.34f }) // заварили снаружи
                            T(C(0.48f, 0.30f, 0.18f), 0.06f, 6, V(-1.95f, y - 0.1f, -0.34f), V(-0.4f, y, -0.6f), V(0.4f, y + 0.06f, -0.6f), V(1.95f, y + 0.14f, -0.34f));
                        Arm(1.86f, -0.08f, -0.46f, 1.62f, 1.05f);
                        Arm(1.62f, 0.10f, 0.42f, 1.30f, 1.18f);
                        Arm(1.36f, -0.06f, -0.22f, 0.92f, 1.28f);
                        Arm(1.10f, 0.08f, 0.52f, 0.72f, 0.98f);
                        Arm(2.10f, 0.02f, 0.18f, 2.16f, 1.02f);
                        break;
                    case "GlassWall": // рама: само стекло прозрачное, его ставит LabGlass
                        B(C(0.36f, 0.40f, 0.42f), -2f, 0f, -0.2f, 2f, 0.85f, 0.2f);
                        B(steel, -2f, 0.85f, -0.24f, 2f, 0.95f, 0.24f);
                        B(C(0.36f, 0.40f, 0.42f), -2f, 2.75f, -0.2f, 2f, 3.05f, 0.2f);
                        foreach (float x in new[] { -2f, -0.05f, 1.9f })
                            B(steel, x, 0.95f, -0.12f, x + 0.1f, 2.75f, 0.12f);
                        for (int i = 0; i < 8; i++)
                            B(i % 2 == 0 ? C(0.90f, 0.68f, 0.14f) : black, -2f + i * 0.5f, 0.55f, -0.215f, -1.5f + i * 0.5f, 0.74f, -0.2f);
                        break;
                    case "Hand": // отпечаток на стекле: ладонь и смазанный след вниз
                        Flat(C(0.42f, 0.05f, 0.04f), -0.07f, 0f, 0.07f, 0.14f);
                        for (int i = 0; i < 4; i++)
                            Flat(C(0.42f, 0.05f, 0.04f), -0.072f + i * 0.038f, 0.14f, -0.044f + i * 0.038f, 0.23f + (i == 1 || i == 2 ? 0.03f : 0f));
                        Flat(C(0.42f, 0.05f, 0.04f), 0.07f, 0.05f, 0.13f, 0.08f);
                        Flat(C(0.34f, 0.05f, 0.04f), -0.05f, -0.34f, 0.03f, 0f, 0.002f);
                        break;
                    case "ButtonPost": // та самая красная кнопка
                        B(C(0.30f, 0.33f, 0.35f), -0.28f, 0f, -0.2f, 0.28f, 1.0f, 0.22f);
                        B(C(0.90f, 0.68f, 0.14f), -0.3f, 1.0f, -0.24f, 0.3f, 1.08f, 0.24f);
                        T(C(0.92f, 0.12f, 0.08f), 0.17f, 14, V(0f, 1.08f, 0f), V(0f, 1.2f, 0f));
                        B(C(0.70f, 0.82f, 0.84f), -0.26f, 1.08f, 0.2f, 0.26f, 1.5f, 0.24f); // колпак откинут
                        break;
                    case "Grate": // решётчатый пол, под ним темно
                        B(C(0.05f, 0.06f, 0.06f), -2f, 0f, -1f, 2f, 0.012f, 1f);
                        for (int i = 0; i <= 16; i++)
                            B(C(0.44f, 0.46f, 0.46f), -2f + i * 0.245f, 0.012f, -1f, -1.93f + i * 0.245f, 0.05f, 1f);
                        foreach (float z in new[] { -1f, -0.04f, 0.92f })
                            B(C(0.36f, 0.38f, 0.38f), -2f, 0.02f, z, 2f, 0.055f, z + 0.08f);
                        break;
                    case "Numbers": // лист на стене Хейла: 1–7 зачёркнуты, восьмой обведён
                        B(C(0.88f, 0.86f, 0.78f), -0.95f, 0f, -0.03f, 0.95f, 1.1f, 0.01f);
                        for (int i = 0; i < 8; i++)
                        {
                            float x = -0.66f + i % 4 * 0.44f, y = 0.62f - i / 4 * 0.46f;
                            B(C(0.16f, 0.16f, 0.18f), x - 0.09f, y, -0.04f, x + 0.09f, y + 0.30f, -0.03f);
                            if (i < 7)
                            {
                                m.Tint = C(0.80f, 0.10f, 0.08f);
                                m.Quad(V(x - 0.19f, y - 0.03f, -0.05f), V(x - 0.13f, y - 0.05f, -0.05f), V(x + 0.19f, y + 0.33f, -0.05f), V(x + 0.13f, y + 0.35f, -0.05f), V(0f, 0f, -1f));
                            }
                            else
                                for (int k = 0; k < 4; k++)
                                {
                                    bool flat = k % 2 == 0;
                                    float cx = x + (flat ? 0f : (k - 2) * 0.19f), cy = y + 0.15f + (flat ? (k - 1) * 0.23f : 0f);
                                    B(C(0.80f, 0.10f, 0.08f), cx - (flat ? 0.20f : 0.02f), cy - (flat ? 0.02f : 0.24f), -0.05f, cx + (flat ? 0.20f : 0.02f), cy + (flat ? 0.02f : 0.24f), -0.04f);
                                }
                        }
                        break;
                    case "FlaskBody": // колба R-7 из комикса: тумба с пультом, стальные стойки, крышка с трубой
                        FlaskFrame(true);
                        break;
                    case "FlaskBodyLow": // у низкой стены: труба ушла в пол
                        FlaskFrame(false);
                        break;
                    case "FlaskFluid": // ось внизу: когда пьют, столб опускается
                        T(white, 0.62f, 18, V(0f, 0f, 0f), V(0f, 1.75f, 0f));
                        break;
                    case "FlaskGlass":
                        T(white, 0.72f, 18, V(0f, 0.84f, 0f), V(0f, 2.86f, 0f));
                        break;
                    case "FlaskBubble":
                        m.Tint = white;
                        m.Prism(-0.05f, 0.05f, new Vector2(-0.05f, 0f), new Vector2(0f, 0.05f), new Vector2(0.05f, 0f), new Vector2(0f, -0.05f));
                        break;
                    case "FlaskShards": // осталось от стекла: зубья по кругу
                        Teeth();
                        break;
                    case "FlaskDead": // пустая, давно разбитая
                        FlaskFrame(true);
                        Teeth();
                        B(C(0.30f, 0.03f, 0.04f), -0.42f, 0.84f, -0.42f, 0.42f, 0.90f, 0.42f);
                        break;
                    case "SmallFlasks": // пробы на стойке: шесть малых колб, две ещё красные
                        B(C(0.34f, 0.38f, 0.40f), -1.2f, 0f, -0.4f, 1.2f, 0.82f, 0.4f);
                        B(steel, -1.25f, 0.82f, -0.45f, 1.25f, 0.88f, 0.45f);
                        for (int i = 0; i < 3; i++)
                            B(C(0.44f, 0.49f, 0.50f), -1.12f + i * 0.76f, 0.1f, -0.43f, -0.42f + i * 0.76f, 0.74f, -0.40f);
                        for (int i = 0; i < 6; i++)
                        {
                            float x = -1f + i * 0.4f;
                            T(dark, 0.13f, 10, V(x, 0.88f, 0f), V(x, 0.96f, 0f));
                            T(i % 3 == 1 ? C(0.78f, 0.08f, 0.08f) : C(0.62f, 0.74f, 0.75f), 0.10f, 10, V(x, 0.96f, 0f), V(x, 1.42f, 0f));
                            T(steel, 0.13f, 10, V(x, 1.42f, 0f), V(x, 1.54f, 0f));
                        }
                        break;
                    case "ControlDesk": // пульт: наклонная доска с кнопками и два экрана
                        B(C(0.36f, 0.40f, 0.41f), -1.6f, 0f, -0.35f, 1.6f, 0.80f, 0.55f);
                        B(C(0.24f, 0.27f, 0.29f), -1.52f, 0.12f, -0.38f, 1.52f, 0.30f, -0.35f);
                        m.Tint = C(0.52f, 0.56f, 0.56f);
                        m.Quad(V(-1.6f, 0.80f, -0.55f), V(-1.6f, 1.06f, 0.10f), V(1.6f, 1.06f, 0.10f), V(1.6f, 0.80f, -0.55f), V(0f, 1f, -0.4f));
                        B(C(0.36f, 0.40f, 0.41f), -1.6f, 0.66f, -0.55f, 1.6f, 0.80f, -0.35f);
                        for (int i = 0; i < 22; i++) // кнопки по доске
                        {
                            float x = -1.42f + i % 11 * 0.285f, up = i / 11 * 0.30f;
                            Color key = i % 7 == 2 ? C(0.86f, 0.14f, 0.10f) : i % 5 == 0 ? C(0.92f, 0.72f, 0.20f) : i % 3 == 0 ? C(0.36f, 0.66f, 0.60f) : C(0.80f, 0.80f, 0.76f);
                            B(key, x - 0.07f, 0.855f + up * 0.4f, -0.44f + up, x + 0.07f, 0.905f + up * 0.4f, -0.32f + up);
                        }
                        foreach (float x in new[] { -0.82f, 0.82f })
                        {
                            B(dark, x - 0.62f, 1.04f, 0.14f, x + 0.62f, 1.86f, 0.46f);
                            B(steel, x - 0.12f, 0.8f, 0.2f, x + 0.12f, 1.04f, 0.4f);
                        }
                        break;
                    case "BigScreen": // большой экран на стене: рамка, сам экран светится отдельно
                        B(dark, -2.5f, 0.62f, -0.16f, 2.5f, 3.05f, 0.2f);
                        B(steel, -2.6f, 3.05f, -0.2f, 2.6f, 3.17f, 0.22f);
                        B(steel, -2.6f, 0.5f, -0.2f, 2.6f, 0.62f, 0.22f);
                        break;
                    case "PipeStand": // коллектор: три трубы с вентилями к колбам
                        for (int i = 0; i < 3; i++)
                        {
                            float x = -0.8f + i * 0.8f;
                            T(i == 1 ? C(0.62f, 0.20f, 0.16f) : C(0.40f, 0.46f, 0.47f), 0.17f, 10, V(x, 0f, 0f), V(x, 1.9f, 0f));
                            T(steel, 0.23f, 10, V(x, 0.85f, 0f), V(x, 1.05f, 0f));
                            T(brass, 0.05f, 6, V(x, 0.95f, -0.2f), V(x, 0.95f, -0.42f));
                            T(C(0.80f, 0.14f, 0.10f), 0.19f, 12, V(x, 0.95f, -0.40f), V(x, 0.95f, -0.45f));
                        }
                        T(C(0.40f, 0.46f, 0.47f), 0.2f, 10, V(-1.2f, 1.9f, 0f), V(1.2f, 1.9f, 0f));
                        break;
                    case "HallColumn": // круглая колонна зала: кольца, кабели, жёлто-чёрный пояс
                        T(C(0.62f, 0.63f, 0.61f), 0.78f, 18, V(0f, 0f, 0f), V(0f, 4.2f, 0f));
                        T(C(0.44f, 0.46f, 0.46f), 0.98f, 18, V(0f, 0f, 0f), V(0f, 0.34f, 0f));
                        for (int i = 0; i < 12; i++)
                        {
                            float a = i * Mathf.PI / 6f, w = Mathf.PI / 12f;
                            Vector3 Edge(float turn, float y) => V(Mathf.Cos(turn) * 0.82f, y, Mathf.Sin(turn) * 0.82f);
                            m.Tint = i % 2 == 0 ? C(0.90f, 0.68f, 0.14f) : C(0.12f, 0.12f, 0.12f);
                            m.Quad(Edge(a - w, 0.9f), Edge(a - w + 0.16f, 1.45f), Edge(a + w + 0.16f, 1.45f), Edge(a + w, 0.9f), V(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                        }
                        T(steel, 0.86f, 18, V(0f, 2.5f, 0f), V(0f, 2.66f, 0f));
                        T(steel, 0.86f, 18, V(0f, 3.8f, 0f), V(0f, 4.0f, 0f));
                        T(C(0.62f, 0.20f, 0.16f), 0.08f, 8, V(-0.84f, 0.3f, -0.2f), V(-0.84f, 4.1f, -0.2f));
                        T(dark, 0.06f, 8, V(-0.2f, 0.3f, -0.84f), V(-0.2f, 4.1f, -0.84f));
                        T(dark, 0.06f, 8, V(-0.03f, 0.3f, -0.86f), V(-0.03f, 4.1f, -0.86f));
                        break;
                    case "GateFrame": // проём хора в стене зала: косяки с полосами и табличка
                        foreach (float x in new[] { -1.65f, 1.35f })
                        {
                            B(C(0.30f, 0.33f, 0.35f), x, 0f, -0.42f, x + 0.3f, 3f, 0.02f);
                            for (int i = 0; i < 5; i++)
                                B(i % 2 == 0 ? C(0.90f, 0.68f, 0.14f) : black, x - 0.01f, 0.1f + i * 0.3f, -0.45f, x + 0.31f, 0.4f + i * 0.3f, -0.42f);
                        }
                        B(C(0.30f, 0.33f, 0.35f), -1.65f, 2.75f, -0.42f, 1.65f, 3.1f, 0.02f);
                        B(C(0.72f, 0.12f, 0.10f), -0.7f, 2.80f, -0.45f, 0.7f, 3.02f, -0.42f);
                        break;
                    case "GateHole":
                        m.Tint = black;
                        m.Quad(V(-1.4f, 0f, -0.1f), V(-1.4f, 2.8f, -0.1f), V(1.4f, 2.8f, -0.1f), V(1.4f, 0f, -0.1f), V(0f, 0f, -1f));
                        break;
                    case "GatePanel": // уходит в пол
                        B(C(0.50f, 0.54f, 0.55f), -1.36f, 0f, -0.30f, 1.36f, 2.78f, -0.14f);
                        for (int i = 0; i < 4; i++)
                            B(C(0.38f, 0.42f, 0.43f), -1.2f, 0.2f + i * 0.64f, -0.34f, 1.2f, 0.68f + i * 0.64f, -0.30f);
                        B(C(0.90f, 0.68f, 0.14f), -1.36f, 0f, -0.345f, 1.36f, 0.14f, -0.30f);
                        B(black, -0.35f, 1.55f, -0.355f, 0.35f, 1.9f, -0.33f);
                        break;
                    case "CrateChunk": // груз, который швыряет Бугай: середина в нуле
                        m.Tint = C(0.58f, 0.42f, 0.25f);
                        m.Box(V(-0.46f, -0.46f, -0.46f), V(0.46f, 0.46f, 0.46f), true);
                        foreach (float a in new[] { -0.5f, 0.38f })
                            foreach (float b in new[] { -0.5f, 0.38f })
                            {
                                m.Tint = C(0.38f, 0.26f, 0.15f);
                                m.Box(V(a, b, -0.5f), V(a + 0.12f, b + 0.12f, 0.5f), true);
                                m.Box(V(a, -0.5f, b), V(a + 0.12f, 0.5f, b + 0.12f), true);
                                m.Box(V(-0.5f, a, b), V(0.5f, a + 0.12f, b + 0.12f), true);
                            }
                        break;
                    default: throw new System.InvalidOperationException("Нет вещи " + id);
                }
                return m;

                // Рука из щели: плечо внутри, локоть, кисть с растопыренными пальцами
                void Arm(float y, float x, float toX, float toY, float reach)
                {
                    Color skin = C(0.52f, 0.58f, 0.46f), sleeve = C(0.70f, 0.70f, 0.66f);
                    Vector3 from = V(x, y, 0.1f), hand = V(toX, toY, -0.3f - reach * 0.75f), elbow = Vector3.Lerp(from, hand, 0.5f) + V(0f, -0.10f, 0f), way = (hand - elbow).normalized;
                    T(sleeve, 0.075f, 7, from, elbow);
                    T(skin, 0.05f, 7, elbow - way * 0.03f, hand);
                    T(skin, 0.065f, 7, hand - way * 0.02f, hand + way * 0.10f);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 root = hand + way * 0.09f + V((i - 1.5f) * 0.032f, 0f, 0f), mid = root + way * 0.08f + V((i - 1.5f) * 0.02f, 0.03f, 0f);
                        T(skin, 0.016f, 5, root, mid, mid + way * 0.05f + V(0f, -0.05f, 0f));
                    }
                    T(skin, 0.018f, 5, hand + V(0.05f, 0f, 0f), hand + way * 0.05f + V(0.12f, 0.02f, 0f));
                }
                void Case(Color skin, Color strap, float half, float h)
                {
                    B(skin, -half, 0f, -0.13f, half, h, 0.13f);
                    foreach (float x in new[] { -half * 0.55f, half * 0.55f })
                        B(strap, x - 0.035f, 0f, -0.145f, x + 0.035f, h + 0.012f, 0.145f);
                    B(strap, -0.12f, h, -0.02f, -0.09f, h + 0.07f, 0.02f);
                    B(strap, 0.09f, h, -0.02f, 0.12f, h + 0.07f, 0.02f);
                    B(strap, -0.12f, h + 0.06f, -0.025f, 0.12f, h + 0.095f, 0.025f);
                    B(brass, -0.05f, h * 0.72f, -0.15f, 0.05f, h * 0.84f, -0.13f);
                    B(C(0.90f, 0.86f, 0.74f), half * 0.12f, h * 0.22f, -0.137f, half * 0.12f + 0.13f, h * 0.44f, -0.13f); // бирка с именем
                }
                void Seat(float half, int cushions, Color body, Color pad)
                {
                    B(body, -half, 0f, -0.48f, half, 0.32f, 0.5f);
                    B(body, -half, 0.32f, 0.24f, half, 0.88f, 0.5f);
                    B(body, -half, 0.32f, -0.5f, -half + 0.2f, 0.6f, 0.5f);
                    B(body, half - 0.2f, 0.32f, -0.5f, half, 0.6f, 0.5f);
                    float w = (half * 2f - 0.4f) / cushions;
                    for (int i = 0; i < cushions; i++)
                    {
                        float x = -half + 0.2f + i * w;
                        B(pad, x + 0.02f, 0.32f, -0.5f, x + w - 0.02f, 0.48f, 0.22f);
                        B(pad, x + 0.02f, 0.48f, 0.1f, x + w - 0.02f, 0.84f, 0.25f);
                    }
                }
                void Sheet() => Flat(C(0.93f, 0.91f, 0.84f), -0.46f, 0f, 0.46f, 0.62f, 0f);
                void Flat(Color c, float x0, float y0, float x1, float y1, float up = 0.003f)
                {
                    m.Tint = c;
                    m.Quad(V(x0, y0, -up), V(x0, y1, -up), V(x1, y1, -up), V(x1, y0, -up), Vector3.back);
                }
                void Roof(Color c, float x0, float y0, float x1, float y1)
                {
                    float x = (x0 + x1) * 0.5f;
                    m.Tint = c;
                    m.Quad(V(x0, y0, -0.004f), V(x - 0.02f, y1, -0.004f), V(x + 0.02f, y1, -0.004f), V(x1, y0, -0.004f), Vector3.back);
                }
            }
        }

        /// <summary>Прозрачное стекло в раме GlassWall, лицом на юг.</summary>
        private static void LabGlass(LabRig r, float x, float z)
        {
            r.Things.Put("GlassWall", x, z);
            GameObject pane = CreateBox("Glass", new Vector3(x, 1.85f, z), new Vector3(3.8f, 1.8f, 0.04f), LabGlassMaterial(), r.Site.Root);
            Object.DestroyImmediate(pane.GetComponent<Collider>());
            pane.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material LabGlassMaterial(string file = "M_LabGlass.mat", float alpha = 0.20f)
        {
            string path = LabFloorsFolder + file;
            var glass = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!glass)
            {
                glass = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent };
                glass.SetFloat("_Surface", 1f);
                glass.SetFloat("_ZWrite", 0f);
                glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                glass.SetOverrideTag("RenderType", "Transparent");
                glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                AssetDatabase.CreateAsset(glass, path);
            }
            glass.SetColor("_BaseColor", new Color(0.52f, 0.72f, 0.74f, alpha));
            return glass;
        }

        /// <summary>Отстойник: бетонный борт и кислота внутри. Зайти нельзя, стрелять поверх можно.</summary>
        private static void LabBasin(LabRig r, float x, float z, float width, float depth)
        {
            WorksSite s = r.Site;
            string name = "Basin_" + width.ToString("0") + "x" + depth.ToString("0");
            float w = width * 0.5f, d = depth * 0.5f;
            const float rim = 0.45f, high = 0.7f;
            var m = new SlabMesh { Grounded = false, Tint = new Color(0.50f, 0.52f, 0.49f) };
            m.Box(new Vector3(-w, 0f, -d), new Vector3(w, high, -d + rim));
            m.Box(new Vector3(-w, 0f, d - rim), new Vector3(w, high, d));
            m.Box(new Vector3(-w, 0f, -d + rim), new Vector3(-w + rim, high, d - rim));
            m.Box(new Vector3(w - rim, 0f, -d + rim), new Vector3(w, high, d - rim));
            for (int i = 0; i * 1f + 0.5f < width; i++) // жёлтая кромка пунктиром
            {
                m.Tint = i % 2 == 0 ? new Color(0.90f, 0.68f, 0.14f) : new Color(0.12f, 0.12f, 0.12f);
                m.Box(new Vector3(-w + i, high - 0.18f, -d - 0.015f), new Vector3(Mathf.Min(w, -w + i + 1f), high + 0.01f, -d + 0.06f));
            }
            GameObject body = LabModel(s.Root, name, m.Save(LabFloorsFolder + name + ".asset"), LabMaterial("M_LabPaint.mat", null));
            body.transform.position = new Vector3(x, 0f, z);

            string path = LabFloorsFolder + name + "_Acid.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
                AssetDatabase.CreateAsset(mesh = new Mesh(), path);
            mesh.Clear();
            mesh.name = name + "_Acid";
            var half = new Vector2(w - rim, d - rim);
            Vector2[] corners = { new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y), new Vector2(half.x, half.y), new Vector2(half.x, -half.y) };
            mesh.SetVertices(System.Array.ConvertAll(corners, c => new Vector3(c.x, 0f, c.y)));
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, new[] { half, half, half, half });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            GameObject sheet = LabModel(s.Root, name + "_Acid", mesh, AssetDatabase.LoadAssetAtPath<Material>(PlantFolder + "M_PlantAcid.mat"));
            sheet.transform.position = new Vector3(x, 0.46f, z);
            sheet.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            HospSupport(s.Solids, new Vector3(x, high * 0.5f, z), new Vector3(width, high, depth));
            s.Take("Отстойник", new Rect(x - w, z - d, width, depth));
            s.Lit(new Vector3(x, 0.9f, z), 6.5f, new Color(0.45f, 1f, 0.35f) * 0.55f, 9, false);
            s.Air("FX_WorksHaze", x, 0.5f, z, true);
        }

        /// <summary>Ящик, который швыряет Бугай «Карьера-4»: префаб без коллайдера.</summary>
        private static GameObject LabCrateChunk(LabThings things, WorksSite s)
        {
            GameObject made = things.Put("CrateChunk", 0f, 0f);
            made.transform.SetParent(null);
            made.isStatic = false;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(made, LabFloorsFolder + "CrateChunk.prefab");
            Object.DestroyImmediate(made);
            return prefab;
        }
    }
}
