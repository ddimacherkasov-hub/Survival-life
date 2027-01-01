using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Семь бирок с именами под каминной полкой в доме деда: каждая на своём гвозде, на цепочке. Модель строит код, её зовёт
    /// Survival Life → Trophies → Build. Лицом в комнату (−Z). Картинка seven_tags.png: бирки по две в ряд, в последней клетке
    /// слева — сталь цепочки, справа — гвоздь. Седьмая, Мартина Дойла, латунная.
    /// </summary>
    internal static class TagsTrophy
    {
        public const int Count = 7;
        private const float Step = 0.185f, Wide = 0.145f, High = 0.085f, Deep = 0.008f, Chain = 0.085f;
        private static readonly float[] Lean = { 5f, -4f, 7f, -6f, 3f, -5f, 2f };

        private static readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Faces = new List<int>();

        public static GameObject Build(string path, string name, Material material, Vector3 at)
        {
            Points.Clear();
            Normals.Clear();
            Uvs.Clear();
            Faces.Clear();
            for (int i = 0; i < Count; i++)
            {
                Tag(new Vector3((i - (Count - 1) * 0.5f) * Step, 0f, 0f), Lean[i], i);
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            bool created = mesh == null;
            mesh = created ? new Mesh() : mesh;
            mesh.Clear();
            mesh.name = name;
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
            var touch = view.GetComponent<BoxCollider>(); // ловит касание: больше бирок, чтобы попасть пальцем
            touch.center = new Vector3(0f, -0.1f, 0f);
            touch.size = new Vector3(Step * Count + 0.06f, 0.30f, 0.14f);
            return view;
        }

        private static void Tag(Vector3 nail, float lean, int number)
        {
            var steel = new Rect(0.53f, 0.02f, 0.2f, 0.2f);
            var iron = new Rect(0.78f, 0.02f, 0.2f, 0.2f);
            Box(nail, new Vector3(0.014f, 0.014f, 0.03f), Quaternion.identity, iron);
            Quaternion turn = Quaternion.Euler(0f, 0f, lean);
            Vector3 hole = nail + turn * new Vector3(0f, -Chain, -0.006f), pin = nail + new Vector3(0f, 0.004f, -0.006f);
            foreach (float side in new[] { -1f, 1f }) // цепочка: две нитки бусин от гвоздя к бирке
            {
                for (int i = 0; i <= 5; i++)
                {
                    float share = i / 5f;
                    Vector3 bead = Vector3.Lerp(pin, hole, share) + turn * new Vector3(side * 0.011f * Mathf.Sin(share * Mathf.PI), 0f, 0f);
                    Box(bead, Vector3.one * 0.009f, turn * Quaternion.Euler(0f, 0f, 45f), steel);
                }
            }
            // Пластина с круглыми краями
            Vector3 centre = hole + turn * new Vector3(0f, -High * 0.5f + 0.008f, 0f);
            var cell = new Rect(number % 2 * 0.5f, 0.75f - number / 2 * 0.25f, 0.5f, 0.25f);
            var rim = new List<Vector3>();
            const float round = High * 0.5f;
            for (int i = 0; i < 12; i++)
            {
                float a = (i + 0.5f) / 12f * Mathf.PI * 2f + Mathf.PI * 0.5f;
                rim.Add(new Vector3(Mathf.Cos(a) * round + Mathf.Sign(Mathf.Cos(a)) * (Wide * 0.5f - round), Mathf.Sin(a) * round, 0f));
            }
            int start = Points.Count;
            for (int i = 0; i < rim.Count; i++)
            {
                Points.Add(centre + turn * (rim[i] + Vector3.back * Deep * 0.5f));
                Normals.Add(Vector3.back);
                Uvs.Add(new Vector2(cell.x + cell.width * (0.5f + rim[i].x / Wide * 0.94f), cell.y + cell.height * (0.5f + rim[i].y / High * 0.94f)));
            }
            for (int i = 1; i < rim.Count - 1; i++)
            {
                Faces.AddRange(new[] { start, start + i + 1, start + i });
            }
            for (int i = 0; i < rim.Count; i++)
            {
                Vector3 a = rim[i], b = rim[(i + 1) % rim.Count], n = turn * ((a + b) * 0.5f).normalized;
                Quad(centre + turn * (a + Vector3.back * Deep * 0.5f), centre + turn * (b + Vector3.back * Deep * 0.5f), centre + turn * (b + Vector3.forward * Deep * 0.5f),
                    centre + turn * (a + Vector3.forward * Deep * 0.5f), n, number == Count - 1 ? new Rect(cell.x + 0.2f, cell.y + 0.03f, 0.1f, 0.01f) : steel);
            }
        }

        private static void Box(Vector3 center, Vector3 size, Quaternion turn, Rect uv)
        {
            foreach (Vector3 n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u), half = size * 0.5f;
                Vector3 mid = Vector3.Scale(n, half), du = Vector3.Scale(u, half), dv = Vector3.Scale(v, half);
                Quad(center + turn * (mid - du - dv), center + turn * (mid + du - dv), center + turn * (mid + du + dv), center + turn * (mid - du + dv), turn * n, uv);
            }
        }

        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect uv)
        {
            int i = Points.Count;
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            Points.AddRange(new[] { a, b, c, d });
            Normals.AddRange(new[] { normal, normal, normal, normal });
            Uvs.AddRange(new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin) });
            Faces.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
    }
}
