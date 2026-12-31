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

            /// <summary>Поставить вещь: лицо модели смотрит в −z (на камеру), yaw 0 — так и стоит.</summary>
            public GameObject Put(string id, float x, float z, float yaw = 0f, float y = 0f)
            {
                if (!ready.TryGetValue(id, out Mesh mesh))
                    ready[id] = mesh = Make(id).Save(LabFloorsFolder + id + ".asset");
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
