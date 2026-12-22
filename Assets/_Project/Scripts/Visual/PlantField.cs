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

        private readonly List<GameObject> built = new List<GameObject>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private System.Random rng;

        private void OnEnable() => Build();
        private void OnDisable() => Clear();

        public void Setup(Material plantMaterial, Vector4[] places)
        {
            material = plantMaterial;
            plants = places;
            Clear();
            Build();
        }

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
            var cells = new Dictionary<Vector2Int, List<Vector4>>();
            foreach (Vector4 p in plants)
            {
                var key = new Vector2Int(Mathf.FloorToInt(p.x / chunk), Mathf.FloorToInt(p.z / chunk));
                if (!cells.TryGetValue(key, out List<Vector4> list))
                    cells[key] = list = new List<Vector4>();
                list.Add(p);
            }
            foreach (KeyValuePair<Vector2Int, List<Vector4>> cell in cells)
            {
                points.Clear();
                normals.Clear();
                colors.Clear();
                triangles.Clear();
                rng = new System.Random(cell.Key.x * 7919 + cell.Key.y);
                foreach (Vector4 p in cell.Value)
                {
                    if (p.w > 1.5f) Bush(new Vector3(p.x, 0f, p.z), p.y);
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
                built.Add(go);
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
