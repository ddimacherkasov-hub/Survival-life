using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Трава и кусты локации. В сцене хранятся только точки, сетки собираются при загрузке: одна на квадрат карты,
    /// поэтому это несколько отрисовок в кадре, а не тысячи объектов. Коллайдеров нет, на игру трава не влияет.
    /// </summary>
    [ExecuteAlways]
    public class PlantField : MonoBehaviour
    {
        [SerializeField] private Material material;
        [Tooltip("Сторона квадрата, который рисуется одной сеткой, м")]
        [SerializeField] private float chunk = 25f;
        [Tooltip("x, z — место; y — размер; w — вид: 0 сухая трава, 1 зелёная, 2 куст")]
        [SerializeField] private Vector4[] plants = new Vector4[0];
        [Tooltip("Кукурузные поля: x, y — юго-западный угол (X, Z), z, w — северо-восточный")]
        [SerializeField] private Vector4[] corn = new Vector4[0];
        [Tooltip("Проплешины в кукурузе: x, y — место (X, Z), z — радиус")]
        [SerializeField] private Vector3[] cornGaps = new Vector3[0];

        private readonly List<GameObject> built = new List<GameObject>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private System.Random rng;
        private Color tinted = Color.white;

        private void OnEnable() => Build();
        private void OnDisable() => Clear();

        public void Setup(Material plantMaterial, Vector4[] places)
        {
            material = plantMaterial;
            plants = places;
            Clear();
            Build();
        }

        /// <summary>Кукуруза: край поля густой и подробный, середина реже и проще.</summary>
        public void SetupCorn(Vector4[] fields, Vector3[] gaps)
        {
            corn = fields;
            cornGaps = gaps;
            Clear();
            Build();
        }

        /// <summary>Оттенок всех растений (сезон). Белый — как есть.</summary>
        public void SetTint(Color tint)
        {
            tinted = tint; // поле может быть выключено: тогда оттенок ляжет, когда его соберут
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            foreach (GameObject go in built)
            {
                if (go)
                    go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
        }

        /// <summary>Где траву убрали (под постройками): прямоугольники X, Z.</summary>
        public void SetCleared(List<Rect> places)
        {
            cleared = places;
            Clear();
            Build();
        }

        private List<Rect> cleared;

        private void Clear()
        {
            foreach (GameObject go in built)
            {
                if (!go)
                    continue;
                Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) { Destroy(mesh); Destroy(go); }
                else { DestroyImmediate(mesh); DestroyImmediate(go); }
            }
            built.Clear();
        }

        private void Build()
        {
            if (!material || built.Count > 0)
                return;
            var cells = new Dictionary<Vector3Int, List<Vector4>>();
            void Add(Vector4 p)
            {
                // середина поля — отдельной сеткой: она не отбрасывает теней
                var key = new Vector3Int(Mathf.FloorToInt(p.x / chunk), Mathf.FloorToInt(p.z / chunk), p.w > 3.5f ? 1 : 0);
                if (!cells.TryGetValue(key, out List<Vector4> list))
                    cells[key] = list = new List<Vector4>();
                list.Add(p);
            }
            foreach (Vector4 p in plants)
            {
                if (cleared == null || !cleared.Exists(r => r.Contains(new Vector2(p.x, p.z))))
                    Add(p);
            }
            foreach (Vector4 field in corn)
                PlaceCorn(field, Add);
            foreach (KeyValuePair<Vector3Int, List<Vector4>> cell in cells)
            {
                points.Clear();
                normals.Clear();
                colors.Clear();
                triangles.Clear();
                rng = new System.Random(cell.Key.x * 7919 + cell.Key.y);
                foreach (Vector4 p in cell.Value)
                {
                    if (p.w > 2.5f) Corn(new Vector3(p.x, 0f, p.z), p.y, p.w > 3.5f);
                    else if (p.w > 1.5f) Bush(new Vector3(p.x, 0f, p.z), p.y);
                    else Grass(new Vector3(p.x, 0f, p.z), p.y, p.w > 0.5f);
                }
                var mesh = new Mesh { name = "Plants", hideFlags = HideFlags.DontSave };
                if (points.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.UploadMeshData(true);
                var go = new GameObject("Plants_" + cell.Key.x + "_" + cell.Key.y, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                if (cell.Key.z > 0)
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                built.Add(go);
            }
            if (tinted != Color.white)
            {
                SetTint(tinted);
            }
        }

        private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        private void Vertex(Vector3 p, Vector3 n, Color c)
        {
            points.Add(p);
            normals.Add(n);
            colors.Add(c);
        }

        private void Grass(Vector3 at, float size, bool green)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = R(0f, 6.283f), h = R(0.20f, 0.46f) * size, lean = R(0.10f, 0.26f) * size, g = R(0.8f, 1.25f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), o = new Vector3(-d.z, 0f, d.x) * (0.034f * size);
                Vector3 root = at + d * (R(0f, 0.16f) * size), n = (Vector3.up * 1.4f + d * 0.5f).normalized;
                Color tip = (green ? new Color(0.20f, 0.25f, 0.055f) : new Color(0.36f, 0.28f, 0.10f)) * g, foot = tip * 0.42f;
                foot.a = tip.a = 1f;
                int s = points.Count;
                Vertex(root - o, n, foot);
                Vertex(root + o, n, foot);
                Vertex(root + d * (lean * 0.45f) + o * 0.8f + Vector3.up * (h * 0.7f), n, tip * 0.85f);
                Vertex(root + d * (lean * 0.45f) - o * 0.8f + Vector3.up * (h * 0.7f), n, tip * 0.85f);
                Vertex(root + d * lean + Vector3.up * h, n, tip);
                Quad(s, s + 1, s + 2, s + 3);
                Triangle(s + 3, s + 2, s + 4);
            }
        }

        private void Bush(Vector3 at, float size)
        {
            // веточки листьев по куполу из трёх шаров: нормаль наружу, внутри темнее
            for (int i = 0; i < 96; i++)
            {
                Vector3 ball = i % 3 == 0 ? new Vector3(0.42f, 0.42f, 0f) : i % 3 == 1 ? new Vector3(-0.22f, 0.54f, 0.36f) : new Vector3(-0.2f, 0.4f, -0.36f);
                float a = R(0f, 6.283f), up = R(-0.55f, 1f), flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)), depth = i < 30 ? 0.62f : R(0.85f, 1.1f);
                Vector3 n = new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat), c = at + (ball + n * (0.5f * depth)) * size;
                c.y = Mathf.Max(c.y, 0.04f);
                Vector3 side = Vector3.Cross(n, Vector3.up).normalized, along = (Vector3.Cross(side, n) + n * 0.55f).normalized;
                float turn = R(-0.9f, 0.9f), l = R(0.20f, 0.34f) * size;
                Vector3 dir = (along * Mathf.Cos(turn) + side * Mathf.Sin(turn)).normalized, wide = Vector3.Cross(dir, n).normalized * (l * 0.42f);
                Color tone = Color.Lerp(new Color(0.055f, 0.075f, 0.022f), new Color(0.17f, 0.20f, 0.05f), (up + 0.55f) / 1.55f) * ((i < 30 ? 0.45f : 1f) * R(0.8f, 1.25f));
                tone.a = 1f;
                int s = points.Count;
                Vertex(c - dir * (l * 0.5f), n, tone * 0.7f);
                Vertex(c + wide, n, tone);
                Vertex(c + dir * (l * 0.9f), n, tone * 1.1f);
                Vertex(c - wide, n, tone);
                Quad(s, s + 1, s + 2, s + 3);
            }
        }

        // Ряды вдоль X через 1,5 м (борозды на земле те же), край поля неровный
        private void PlaceCorn(Vector4 field, System.Action<Vector4> add)
        {
            const float row = 1.5f, border = 3.2f;
            rng = new System.Random((int)(field.x * 31f + field.y * 17f));
            for (float z = Mathf.Ceil(field.y / row) * row; z < field.w; z += row)
            {
                for (float x = field.x; x < field.z;)
                {
                    float ragged = (Mathf.PerlinNoise(x * 0.23f + 50f, z * 0.23f + 50f) - 0.35f) * 3f;
                    float depth = Mathf.Min(Mathf.Min(x - field.x, field.z - x), Mathf.Min(z - field.y, field.w - z)) - ragged;
                    foreach (Vector3 gap in cornGaps)
                        depth = Mathf.Min(depth, new Vector2(x - gap.x, z - gap.y).magnitude - gap.z - ragged * 0.4f);
                    bool edge = depth < border;
                    if (depth > 0f && R(0f, 1f) > 0.06f)
                    {
                        float size = R(0.86f, 1.12f) * Mathf.Lerp(0.8f, 1f, depth / 1.5f);
                        add(new Vector4(x + R(-0.1f, 0.1f), size, z + R(-0.14f, 0.14f), edge ? 3f : 4f));
                    }
                    x += edge ? R(0.42f, 0.62f) : R(0.8f, 1.1f);
                }
            }
        }

        // Стебель кукурузы ~2,1 м. Камера игры не поворачивается, поэтому стебель — полоска лицом к ней; листья видны с двух сторон
        private void Corn(Vector3 at, float size, bool far)
        {
            float h = 2.1f * size, azimuth = R(0f, 6.283f), dry = R(0f, 1f);
            Color leaf = Color.Lerp(new Color(0.115f, 0.205f, 0.045f), new Color(0.42f, 0.33f, 0.11f), dry < 0.75f ? dry * 0.22f : dry * 0.75f) * R(0.8f, 1.2f);
            var across = new Vector3(0.707f, 0f, -0.707f);
            Vector3 lean = new Vector3(R(-0.1f, 0.1f), 1f, R(-0.1f, 0.1f)), toCamera = new Vector3(-0.5f, 0.6f, -0.5f).normalized;
            Color Shade(Color c, float y)
            {
                c *= Mathf.Lerp(0.16f, 1.15f, Mathf.Pow(Mathf.Clamp01(y / h), 1.3f)); // у земли темно: поле читается плотной стеной
                c.a = 1f;
                return c;
            }

            float wide = far ? 0.036f : 0.026f;
            int s = points.Count;
            Vertex(at - across * wide, toCamera, Shade(leaf, h * (far ? 0.4f : 0f)));
            Vertex(at + across * wide, toCamera, Shade(leaf, h * (far ? 0.4f : 0f)));
            Vertex(at + lean * h + across * (wide * 0.6f), toCamera, Shade(leaf, h));
            Vertex(at + lean * h - across * (wide * 0.6f), toCamera, Shade(leaf, h));
            Quad(s, s + 1, s + 2, s + 3);

            int count = far ? 7 : 10;
            for (int i = 0; i < count; i++)
            {
                float y = h * (far ? Mathf.Lerp(0.22f, 0.95f, i / 6f) : Mathf.Lerp(0.14f, 0.95f, i / 9f));
                float a = azimuth + i * 3.1416f + R(-0.6f, 0.6f), l = R(0.62f, 0.95f) * size * (i == count - 1 ? 0.6f : 1f) * (far ? 1.2f : 1f), w = (far ? 0.125f : 0.088f) * size;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), o = new Vector3(-d.z, 0f, d.x) * w, root = at + lean * y;
                Vector3 knee = root + d * (l * 0.45f) + Vector3.up * (0.26f * size), tip = root + d * l + Vector3.up * (R(-0.22f, 0.08f) * size);
                Vector3 n = (Vector3.up * 1.2f + d * 0.35f).normalized;
                Color tone = leaf * R(0.85f, 1.2f);
                int q = points.Count;
                Vertex(root - o * 0.5f, n, Shade(tone * 0.75f, y));
                Vertex(root + o * 0.5f, n, Shade(tone * 0.75f, y));
                Vertex(knee + o, n, Shade(tone, y + 0.2f));
                Vertex(knee - o, n, Shade(tone, y + 0.2f));
                Vertex(tip, (n + d * 0.5f).normalized, Shade(tone * 1.12f, y));
                Quad(q, q + 1, q + 2, q + 3);
                Triangle(q + 3, q + 2, q + 4);
            }

            // метёлка
            Color tassel = new Color(0.44f, 0.27f, 0.075f) * R(0.85f, 1.15f);
            for (int i = 0; i < (far ? 3 : 5); i++)
            {
                float a = R(0f, 6.283f);
                Vector3 root = at + lean * (h * 0.97f), tip = root + new Vector3(Mathf.Cos(a) * 0.2f, R(0.28f, 0.44f), Mathf.Sin(a) * 0.2f) * size, o = across * 0.042f;
                int q = points.Count;
                Vertex(root - o, toCamera, Shade(tassel * 0.8f, h));
                Vertex(root + o, toCamera, Shade(tassel * 0.8f, h));
                Vertex(tip, toCamera, Shade(tassel, h));
                Triangle(q, q + 1, q + 2);
            }
            if (!far && R(0f, 1f) < 0.7f)
            {
                Vector3 root = at + lean * (h * R(0.42f, 0.56f)) + new Vector3(-0.12f, 0.05f, -0.12f), o = across * 0.065f;
                int q = points.Count;
                var cob = new Color(0.60f, 0.33f, 0.045f);
                Vertex(root - o, toCamera, Shade(cob, h * 0.6f));
                Vertex(root + o, toCamera, Shade(cob, h * 0.6f));
                Vertex(root + o * 0.6f + Vector3.up * 0.32f, toCamera, Shade(cob, h * 0.8f));
                Vertex(root - o * 0.6f + Vector3.up * 0.32f, toCamera, Shade(cob, h * 0.8f));
                Quad(q, q + 1, q + 2, q + 3);
            }
        }

        private void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        // Рисуется с двух сторон, но шейдер переворачивает нормаль у изнанки: лицом считаем сторону, куда смотрит нормаль
        private void Triangle(int a, int b, int c)
        {
            bool flip = Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a]) < 0f;
            triangles.Add(a);
            triangles.Add(flip ? c : b);
            triangles.Add(flip ? b : c);
        }
    }
}
