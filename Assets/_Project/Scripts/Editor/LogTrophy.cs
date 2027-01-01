using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Журнал Элиаса на камине в доме деда: открытая книга на деревянной подставке, пять имён вычеркнуты. Модель строит код, её зовёт
    /// Survival Life → Trophies → Build. Страницами смотрит в комнату (−Z). Картинка elias_log.png: сверху две страницы,
    /// снизу кожа, дерево и обрез бумаги.
    /// </summary>
    internal static class LogTrophy
    {
        private const float PageWide = 0.150f, PageHigh = 0.205f, Thick = 0.016f, Lean = 17f;
        private const int Steps = 7;
        private static readonly Rect Left = new Rect(0.004f, 0.404f, 0.492f, 0.592f), Right = new Rect(0.504f, 0.404f, 0.492f, 0.592f),
            Leather = new Rect(0.01f, 0.01f, 0.31f, 0.37f), Wood = new Rect(0.345f, 0.01f, 0.31f, 0.37f), Edge = new Rect(0.68f, 0.01f, 0.31f, 0.37f);

        private static readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Faces = new List<int>();

        public static GameObject Build(string path, string name, Material material, Vector3 at, float turn)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            bool created = mesh == null;
            mesh = created ? new Mesh() : mesh;
            mesh.Clear();
            mesh.name = name;
            Points.Clear();
            Normals.Clear();
            Uvs.Clear();
            Faces.Clear();
            Draw();
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            var white = new Color[Points.Count];
            System.Array.Fill(white, Color.white);
            mesh.colors = white;
            mesh.SetTriangles(Faces, 0);
            mesh.RecalculateBounds();
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path + ".asset");
            }
            EditorUtility.SetDirty(mesh);

            var view = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            view.GetComponent<MeshFilter>().sharedMesh = mesh;
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
            view.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.transform.localPosition = at;
            view.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            var touch = view.GetComponent<BoxCollider>(); // ловит касание: больше книги, чтобы попасть пальцем
            touch.center = new Vector3(0f, 0.13f, 0f);
            touch.size = new Vector3(0.40f, 0.34f, 0.16f);
            return view;
        }

        private static void Draw()
        {
            // Подставка: полка с бортиком и упор сзади
            Box(new Vector3(0f, 0.010f, 0.012f), new Vector3(0.250f, 0.020f, 0.090f), Quaternion.identity, Wood);
            Box(new Vector3(0f, 0.026f, -0.030f), new Vector3(0.250f, 0.014f, 0.010f), Quaternion.identity, Wood);
            Quaternion lean = Quaternion.Euler(Lean, 0f, 0f);
            Vector3 foot = new Vector3(0f, 0.021f, -0.008f);
            Box(foot + lean * new Vector3(0f, 0.080f, 0.018f), new Vector3(0.120f, 0.160f, 0.010f), lean, Wood);
            // Обложка и две половины страниц
            Box(foot + lean * new Vector3(0f, 0.1075f, 0.009f), new Vector3(0.314f, 0.215f, 0.007f), lean, Leather);
            Half(foot, lean, -1, Left);
            Half(foot, lean, 1, Right);
            // Закладка спускается от корешка на бортик
            Box(foot + lean * new Vector3(0.006f, 0.040f, -0.010f), new Vector3(0.010f, 0.100f, 0.002f), lean * Quaternion.Euler(0f, 0f, 4f), Leather);
        }

        /// <summary>Высота бумаги над обложкой: у корешка ложбинка, дальше горб, к краю сходит.</summary>
        private static float Rise(float share) => Thick * (0.30f + 0.85f * Mathf.Sin(Mathf.PI * Mathf.Pow(share, 0.55f)) * (1f - 0.35f * share)) * Mathf.Lerp(1f, 0.75f, share);

        private static void Half(Vector3 foot, Quaternion lean, int side, Rect page)
        {
            const float back = 0.0055f, low = 0.005f;
            for (int i = 0; i < Steps; i++)
            {
                float a = i / (float)Steps, b = (i + 1f) / Steps, za = back - Rise(a), zb = back - Rise(b), xa = side * a * PageWide, xb = side * b * PageWide;
                Vector3 na = Slope(a, side), nb = Slope(b, side);
                float ua = side < 0 ? page.xMax - page.width * a : page.xMin + page.width * a, ub = side < 0 ? page.xMax - page.width * b : page.xMin + page.width * b;
                // Страница
                Quad(foot, lean, new Vector3(xa, low, za), new Vector3(xb, low, zb), new Vector3(xb, low + PageHigh, zb), new Vector3(xa, low + PageHigh, za), na, nb,
                    new Vector2(ua, page.yMin), new Vector2(ub, page.yMin), new Vector2(ub, page.yMax), new Vector2(ua, page.yMax));
                // Обрез сверху и снизу
                float ea = Edge.xMin + Edge.width * a, eb = Edge.xMin + Edge.width * b;
                foreach (float y in new[] { low + PageHigh, low })
                {
                    Vector3 up = y > low ? Vector3.up : Vector3.down;
                    Quad(foot, lean, new Vector3(xa, y, za), new Vector3(xb, y, zb), new Vector3(xb, y, back), new Vector3(xa, y, back), up, up,
                        new Vector2(ea, Edge.yMin), new Vector2(eb, Edge.yMin), new Vector2(eb, Edge.yMin + 0.1f), new Vector2(ea, Edge.yMin + 0.1f));
                }
            }
            float x = side * PageWide, z = back - Rise(1f);
            Vector3 outside = Vector3.right * side;
            Quad(foot, lean, new Vector3(x, low, z), new Vector3(x, low, back), new Vector3(x, low + PageHigh, back), new Vector3(x, low + PageHigh, z), outside, outside,
                new Vector2(Edge.xMin, Edge.yMin), new Vector2(Edge.xMin, Edge.yMin + 0.1f), new Vector2(Edge.xMax, Edge.yMin + 0.1f), new Vector2(Edge.xMax, Edge.yMin));
        }

        private static Vector3 Slope(float share, int side)
        {
            float d = (Rise(Mathf.Min(1f, share + 0.02f)) - Rise(Mathf.Max(0f, share - 0.02f))) / (0.04f * PageWide);
            return new Vector3(-d * side * 0.6f, 0f, -1f).normalized;
        }

        private static void Box(Vector3 center, Vector3 size, Quaternion turn, Rect uv)
        {
            foreach (Vector3 n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u), half = size * 0.5f;
                Vector3 mid = Vector3.Scale(n, half), du = Vector3.Scale(u, half), dv = Vector3.Scale(v, half);
                Quad(center, turn, mid - du - dv, mid + du - dv, mid + du + dv, mid - du + dv, n, n,
                    new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin));
            }
        }

        /// <summary>Четырёхугольник лицом по нормали: at и turn переносят его на место; n1 — нормаль у a и d, n2 — у b и c.</summary>
        private static void Quad(Vector3 at, Quaternion turn, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n1, Vector3 n2, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = Points.Count;
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n1 + n2) < 0f;
            Points.AddRange(new[] { at + turn * a, at + turn * b, at + turn * c, at + turn * d });
            Normals.AddRange(new[] { turn * n1, turn * n2, turn * n2, turn * n1 });
            Uvs.AddRange(new[] { ua, ub, uc, ud });
            Faces.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
    }
}
