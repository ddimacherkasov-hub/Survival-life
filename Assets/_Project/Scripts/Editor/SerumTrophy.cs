using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Трофей Восьмого: треснувшая колба с остатком чистой R-7 на латунной треноге. Модель строит код, её зовёт
    /// Survival Life → Trophies → Build. Лицом колба смотрит в комнату (−Z). Дерево, латунь, бумага и пластырь —
    /// четыре четверти картинки trophy_science_complex.png; жидкость, стекло и блики светятся сами, цвет у них в вершинах.
    /// </summary>
    internal static class SerumTrophy
    {
        private const float Ball = 0.092f, BallY = 0.172f, Neck = 0.031f, NeckTop = 0.352f, Level = 0.158f;
        private static readonly Rect Wood = new Rect(0.02f, 0.52f, 0.46f, 0.46f), Brass = new Rect(0.52f, 0.52f, 0.46f, 0.46f),
            Tag = new Rect(0.02f, 0.02f, 0.46f, 0.46f), Plaster = new Rect(0.52f, 0.02f, 0.46f, 0.46f);
        private static readonly Color Serum = new Color(0.16f, 0.90f, 0.26f);

        private sealed class Shape
        {
            public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int>[] parts = { new List<int>(), new List<int>() };

            public int Add(Vector3 point, Vector3 normal, Vector2 uv, Color color)
            {
                points.Add(point);
                normals.Add(normal.normalized);
                uvs.Add(uv);
                colors.Add(color);
                return points.Count - 1;
            }

            /// <summary>Треугольник лицом туда, куда смотрят нормали его вершин.</summary>
            public void Face(int part, int a, int b, int c)
            {
                bool flip = Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a] + normals[b] + normals[c]) < 0f;
                parts[part].AddRange(flip ? new[] { a, c, b } : new[] { a, b, c });
            }

            public void Quad(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect uv, Color color)
            {
                int i = Add(a, normal, new Vector2(uv.xMin, uv.yMin), color);
                Add(b, normal, new Vector2(uv.xMax, uv.yMin), color);
                Add(c, normal, new Vector2(uv.xMax, uv.yMax), color);
                Add(d, normal, new Vector2(uv.xMin, uv.yMax), color);
                Face(part, i, i + 1, i + 2);
                Face(part, i, i + 2, i + 3);
            }
        }

        public static GameObject Build(string path, Material solid, Vector3 at, float height, float turn)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            bool created = mesh == null;
            mesh = created ? new Mesh() : mesh;
            mesh.Clear();
            mesh.name = "trophy_science_complex";
            Shape shape = Draw();
            mesh.SetVertices(shape.points);
            mesh.SetNormals(shape.normals);
            mesh.SetUVs(0, shape.uvs);
            mesh.SetColors(shape.colors);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(shape.parts[0], 0);
            mesh.SetTriangles(shape.parts[1], 1);
            mesh.RecalculateBounds();
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path + ".asset");
            }
            EditorUtility.SetDirty(mesh);

            var view = new GameObject("science_complex", typeof(MeshFilter), typeof(MeshRenderer));
            view.GetComponent<MeshFilter>().sharedMesh = mesh;
            view.GetComponent<MeshRenderer>().sharedMaterials = new[] { solid, Light(path) };
            view.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            view.transform.localPosition = at;
            view.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            view.transform.localScale = Vector3.one * (height / NeckTop);
            return view;
        }

        /// <summary>Свечение, жидкость и стекло: без освещения, цвет и прозрачность из вершин.</summary>
        private static Material Light(string path)
        {
            path = path.Substring(0, path.LastIndexOf('/') + 1) + "M_home_eight_glow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Vector3 Way(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, -Mathf.Cos(degrees * Mathf.Deg2Rad)); // 0 — в комнату

        /// <summary>Радиус стекла на высоте y: шар плавно переходит в горлышко.</summary>
        private static float Glass(float y)
        {
            float ball = Mathf.Sqrt(Mathf.Max(0f, Ball * Ball - (y - BallY) * (y - BallY)));
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BallY + 0.062f, BallY + 0.098f, y));
            return Mathf.Lerp(ball, Neck, blend);
        }

        private static Vector3 OnGlass(float degrees, float y, float off = 0.0015f) => Way(degrees) * (Glass(y) + off) + Vector3.up * y;

        private static Shape Draw()
        {
            var s = new Shape();
            Color warm = new Color(1f, 1f, 1f), lit = new Color(0.80f, 1.12f, 0.78f); // низ подсвечен сывороткой
            // Подставка: деревянный круг со скосом, латунная табличка
            Lathe(s, 0, 28, Wood, _ => warm * 0.82f, 0f, new Vector2(0.104f, 0f), new Vector2(0.104f, 0.020f));
            Lathe(s, 0, 28, Wood, _ => warm, 0f, new Vector2(0.104f, 0.020f), new Vector2(0.092f, 0.032f));
            Lathe(s, 0, 28, Wood, y => lit, 0f, new Vector2(0.092f, 0.032f), new Vector2(0.050f, 0.0322f), new Vector2(0.001f, 0.0322f));
            // Тренога: кольцо и три ножки
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = Way(60f + 120f * i);
                Rod(s, way * 0.080f + Vector3.up * 0.030f, way * 0.073f + Vector3.up * 0.118f, 0.0052f, lit);
                Rod(s, way * 0.073f + Vector3.up * 0.118f, way * 0.097f + Vector3.up * 0.150f, 0.0046f, warm);
                Lathe(s, 0, 10, Brass, _ => warm, 0f, way * 0.080f, new Vector2(0.012f, 0.032f), new Vector2(0.009f, 0.040f), new Vector2(0.001f, 0.041f));
            }
            const int ring = 28;
            for (int i = 0; i < ring; i++)
            {
                Rod(s, Way(360f * i / ring) * 0.0745f + Vector3.up * 0.116f, Way(360f * (i + 1) / ring) * 0.0745f + Vector3.up * 0.116f, 0.0046f, lit, 6);
            }

            // Сияние позади колбы, жидкость, стекло, блики — в таком порядке их и рисует видеокарта
            Halo(s, new Vector3(0f, 0.150f, 0.02f), 0.205f);
            Fluid(s);
            GlassWall(s);
            Shine(s);

            Crack(s, new[] { 14f, 23f, 12f, 25f, 15f, 27f, 19f }, new[] { 0.318f, 0.292f, 0.268f, 0.240f, 0.212f, 0.180f, 0.150f }, 0.0034f);
            Crack(s, new[] { 25f, 42f, 47f, 62f }, new[] { 0.240f, 0.226f, 0.204f, 0.190f }, 0.0024f);
            Crack(s, new[] { 15f, 0f, -5f, -19f }, new[] { 0.212f, 0.196f, 0.178f, 0.170f }, 0.0024f);
            Strip(s, 4f, 0.236f, 40f, 0.203f);
            Strip(s, 6f, 0.200f, 37f, 0.238f);
            Label(s);
            return s;
        }

        private static void Lathe(Shape s, int part, int sides, Rect uv, Func<float, Color> color, float from, params Vector2[] line) =>
            Lathe(s, part, sides, uv, color, from, Vector3.zero, line);

        /// <summary>Тело вращения: line — радиус и высота снизу вверх, от края к оси.</summary>
        private static void Lathe(Shape s, int part, int sides, Rect uv, Func<float, Color> color, float from, Vector3 at, params Vector2[] line)
        {
            int start = s.points.Count;
            for (int k = 0; k < line.Length; k++)
            {
                Vector2 along = line[Mathf.Min(k + 1, line.Length - 1)] - line[Mathf.Max(k - 1, 0)];
                for (int i = 0; i <= sides; i++)
                {
                    Vector3 way = Way(from + 360f * i / sides);
                    var place = new Vector2(uv.x + uv.width * Mathf.PingPong(4f * i / sides, 1f), uv.y + uv.height * (line.Length > 1 ? k / (line.Length - 1f) : 0f));
                    s.Add(at + way * line[k].x + Vector3.up * line[k].y, way * along.y - Vector3.up * along.x, place, color(line[k].y));
                }
            }
            Weave(s, part, start, line.Length, sides);
        }

        private static void Weave(Shape s, int part, int start, int rows, int sides)
        {
            for (int k = 0; k < rows - 1; k++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int a = start + k * (sides + 1) + i, b = a + sides + 1;
                    s.Face(part, a, a + 1, b);
                    s.Face(part, a + 1, b + 1, b);
                }
            }
        }

        private static void Rod(Shape s, Vector3 a, Vector3 b, float radius, Color color, int sides = 8)
        {
            Vector3 along = (b - a).normalized, side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, along);
            int start = s.points.Count;
            for (int k = 0; k < 2; k++)
            {
                for (int i = 0; i <= sides; i++)
                {
                    float turn = Mathf.PI * 2f * i / sides;
                    Vector3 way = side * Mathf.Cos(turn) + up * Mathf.Sin(turn);
                    s.Add((k == 0 ? a : b) + way * radius, way, new Vector2(Brass.x + Brass.width * k, Brass.y + Brass.height * Mathf.PingPong(2f * i / sides, 1f)), color);
                }
            }
            Weave(s, 0, start, 2, sides);
        }

        private static void Halo(Shape s, Vector3 at, float radius)
        {
            const int sides = 28;
            Color core = Serum, edge = Serum;
            core.a = 0.26f;
            edge.a = 0f;
            int middle = s.Add(at, Vector3.back, Vector2.one * 0.5f, core), start = s.points.Count;
            for (int ring = 1; ring <= 3; ring++)
            {
                float share = ring / 3f;
                for (int i = 0; i <= sides; i++)
                {
                    float turn = Mathf.PI * 2f * i / sides;
                    s.Add(at + new Vector3(Mathf.Sin(turn), Mathf.Cos(turn), 0f) * (radius * share), Vector3.back, Vector2.one * 0.5f, Color.Lerp(core, edge, 1f - (1f - share) * (1f - share)));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                s.Face(1, middle, start + i, start + i + 1);
            }
            Weave(s, 1, start, 3, sides);
        }

        private static void Fluid(Shape s)
        {
            const int rows = 9, sides = 28;
            int start = s.points.Count;
            for (int k = 0; k < rows; k++)
            {
                float y = Mathf.Lerp(BallY - Ball + 0.005f, Level, k / (rows - 1f)), radius = Mathf.Max(0.002f, Glass(y) - 0.004f);
                for (int i = 0; i <= sides; i++)
                {
                    Vector3 way = Way(360f * i / sides);
                    // Ярче в глубине посередине, темнее к краям и ко дну
                    float bright = Mathf.Clamp01(-way.z) * 0.55f + 0.45f * k / (rows - 1f);
                    s.Add(way * radius + Vector3.up * y, way * radius + Vector3.up * (y - BallY), Vector2.one * 0.5f, Color.Lerp(new Color(0.01f, 0.20f, 0.07f, 0.97f), new Color(0.14f, 0.84f, 0.20f, 0.97f), bright));
                }
            }
            Weave(s, 1, start, rows, sides);
            Lathe(s, 1, sides, Tag, _ => new Color(0.36f, 0.95f, 0.36f, 1f), 0f, new Vector2(Glass(Level) - 0.004f, Level), new Vector2(0.001f, Level + 0.0002f));
            foreach (Vector3 b in new[] { new Vector3(-28f, 0.118f, 0.0060f), new Vector3(-12f, 0.142f, 0.0042f), new Vector3(-36f, 0.146f, 0.0034f), new Vector3(8f, 0.122f, 0.0036f) }) // пузырьки
            {
                Vector3 way = Way(b.x), at = OnGlass(b.x, b.y, -0.001f), right = Vector3.Cross(Vector3.up, way);
                int middle = s.Add(at, way, Vector2.one * 0.5f, new Color(0.93f, 1f, 0.90f, 0.95f));
                for (int i = 0; i <= 8; i++)
                {
                    float turn = Mathf.PI * 0.25f * i;
                    s.Add(at + (right * Mathf.Cos(turn) + Vector3.up * Mathf.Sin(turn)) * b.z, way, Vector2.one * 0.5f, new Color(0.55f, 1f, 0.55f, 0.80f));
                    if (i > 0)
                    {
                        s.Face(1, middle, middle + i, middle + i + 1);
                    }
                }
            }
        }

        /// <summary>Стекло: прозрачное посередине, плотнее по краям; горлышко отбито зубьями.</summary>
        private static void GlassWall(Shape s)
        {
            const int rows = 22, sides = 28;
            float[] chip = { 0f, 0.012f, 0.004f, 0.022f, 0.040f, 0.030f, 0.052f, 0.026f, 0.034f, 0.010f, 0.016f, 0.002f, 0.008f, 0f };
            float Top(int i) => NeckTop - chip[i % sides % chip.Length];
            int start = s.points.Count;
            for (int k = 0; k < rows; k++)
            {
                for (int i = 0; i <= sides; i++)
                {
                    float y = Mathf.Lerp(BallY - Ball + 0.002f, Top(i), k / (rows - 1f)), radius = Glass(y) + (y > NeckTop - 0.016f ? 0.005f : 0f);
                    float slope = (Glass(y + 0.002f) - Glass(y - 0.002f)) / 0.004f;
                    Vector3 way = Way(360f * i / sides), normal = (way - Vector3.up * slope).normalized;
                    float edge = 1f - Mathf.Clamp01(-normal.z);
                    s.Add(way * radius + Vector3.up * y, normal, Vector2.one * 0.5f, new Color(0.80f, 0.96f, 0.92f, 0.14f + 0.50f * edge * edge + (k == rows - 1 ? 0.4f : 0f)));
                }
            }
            Weave(s, 1, start, rows, sides);
        }

        private static void Shine(Shape s)
        {
            Glint(s, -44f, 0.150f, 0.222f, 8f, 0.85f);
            Glint(s, -29f, 0.196f, 0.222f, 4f, 0.60f);
            Glint(s, -34f, 0.272f, 0.326f, 13f, 0.75f);
        }

        private static void Glint(Shape s, float turn, float low, float high, float wide, float strength)
        {
            const int rows = 9;
            int start = s.points.Count;
            for (int k = 0; k < rows; k++)
            {
                float share = k / (rows - 1f), y = Mathf.Lerp(low, high, share), half = wide * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.06f, 0.94f, share));
                for (int i = 0; i < 2; i++)
                {
                    float at = turn + (i == 0 ? -half : half);
                    s.Add(OnGlass(at, y, 0.002f), Way(at), Vector2.one * 0.5f, new Color(1f, 1f, 1f, strength));
                }
            }
            Weave(s, 1, start, rows, 1);
        }

        private static void Crack(Shape s, float[] turns, float[] heights, float width)
        {
            int start = s.points.Count;
            for (int k = 0; k < turns.Length; k++)
            {
                float half = width * 0.5f * (k == turns.Length - 1 ? 0.1f : 1f);
                Vector3 at = OnGlass(turns[k], heights[k], 0.003f), way = Way(turns[k]);
                Vector3 along = OnGlass(turns[Mathf.Min(k + 1, turns.Length - 1)], heights[Mathf.Min(k + 1, turns.Length - 1)]) - OnGlass(turns[Mathf.Max(k - 1, 0)], heights[Mathf.Max(k - 1, 0)]);
                Vector3 side = Vector3.Cross(along, way).normalized * half;
                s.Add(at - side, way, Vector2.one * 0.5f, new Color(0.96f, 1f, 0.98f, 0.95f));
                s.Add(at + side, way, Vector2.one * 0.5f, new Color(0.96f, 1f, 0.98f, 0.95f));
            }
            Weave(s, 1, start, turns.Length, 1);
        }

        /// <summary>Полоска пластыря по стеклу от одной точки до другой.</summary>
        private static void Strip(Shape s, float turnA, float heightA, float turnB, float heightB)
        {
            const int steps = 6;
            int start = s.points.Count;
            for (int k = 0; k <= steps; k++)
            {
                float share = k / (float)steps, turn = Mathf.Lerp(turnA, turnB, share), y = Mathf.Lerp(heightA, heightB, share);
                Vector3 way = Way(turn), side = Vector3.Cross(OnGlass(turnB, heightB) - OnGlass(turnA, heightA), way).normalized;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at = OnGlass(turn, y, 0f) + side * (i == 0 ? -0.0085f : 0.0085f);
                    at = Way(Mathf.Atan2(at.x, -at.z) * Mathf.Rad2Deg) * (Glass(at.y) + 0.0045f) + Vector3.up * at.y;
                    s.Add(at, way, new Vector2(Plaster.x + Plaster.width * share, Plaster.y + Plaster.height * i), Color.white);
                }
            }
            Weave(s, 0, start, steps + 1, 1);
        }

        /// <summary>Бирка с девяткой: висит на нитке с горлышка.</summary>
        private static void Label(Shape s)
        {
            Vector3 knot = OnGlass(-22f, 0.262f, 0.004f), hole = new Vector3(-0.052f, 0.196f, -0.108f);
            var rope = new Color(0.62f, 0.50f, 0.34f);
            const int steps = 12;
            for (int i = 0; i < steps; i++) // нитка вокруг горлышка
            {
                Rod(s, OnGlass(360f * i / steps, 0.262f, 0.002f), OnGlass(360f * (i + 1) / steps, 0.262f, 0.002f), 0.0022f, rope, 5);
            }
            Rod(s, knot, hole, 0.0018f, rope, 5);
            Vector3 right = Quaternion.Euler(0f, 16f, -9f) * Vector3.right, up = Quaternion.Euler(0f, 16f, -9f) * new Vector3(0f, 1f, -0.10f).normalized, normal = Vector3.Cross(up, right).normalized;
            Vector3 low = hole - up * 0.066f + up * 0.010f;
            Vector3 a = low - right * 0.022f, b = low + right * 0.022f, c = b + up * 0.066f, d = a + up * 0.066f;
            normal = normal.z > 0f ? -normal : normal;
            s.Quad(0, a, b, c, d, normal, Tag, Color.white);
            s.Quad(0, a, b, c, d, -normal, Plaster, Color.white * 0.8f);
        }
    }
}
