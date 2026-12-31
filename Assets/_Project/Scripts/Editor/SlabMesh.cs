using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Собирает простую модель из плит, скосов и труб прямо кодом: бетон бункера, створки гермодвери, кабели. Картинка ложится
    /// по метрам (<see cref="Tile"/> — сколько метров на одну картинку), к земле цвет темнеет.
    /// </summary>
    internal sealed class SlabMesh
    {
        public float Tile = 6f;
        public Color Tint = Color.white;
        /// <summary>Темнее у земли: бетон в грязи.</summary>
        public bool Grounded = true;

        private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        private Color Shade(Vector3 p)
        {
            Color t = Tint.linear; // шейдер берёт цвет вершин как есть
            float k = Grounded ? Mathf.Lerp(0.70f, 1f, Mathf.Clamp01(p.y / 2.6f)) : 1f;
            return new Color(t.r * k, t.g * k, t.b * k, 1f);
        }

        /// <summary>Четырёхугольник по кругу; лицом туда, куда смотрит <paramref name="outward"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Rect? picture = null)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, d) = (d, b);
                normal = -normal;
            }
            int first = points.Count;
            foreach (Vector3 p in new[] { a, b, c, d })
            {
                points.Add(p);
                normals.Add(normal);
                colors.Add(Shade(p));
                Vector3 n = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                uvs.Add((n.y > n.x && n.y > n.z ? new Vector2(p.x, p.z) : n.x > n.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / Tile);
            }
            if (picture is Rect r) // картинка целиком на плиту: u — вдоль x, v — вдоль y
            {
                float x0 = Mathf.Min(a.x, c.x), x1 = Mathf.Max(a.x, c.x), y0 = Mathf.Min(a.y, c.y), y1 = Mathf.Max(a.y, c.y);
                for (int i = first; i < points.Count; i++)
                    uvs[i] = new Vector2(Mathf.Lerp(r.xMin, r.xMax, Mathf.InverseLerp(x0, x1, points[i].x)), Mathf.Lerp(r.yMin, r.yMax, Mathf.InverseLerp(y0, y1, points[i].y)));
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        /// <summary>Плита от угла до угла. Нижнюю сторону не рисуем: её не видно.</summary>
        public void Box(Vector3 min, Vector3 max, bool under = false)
        {
            Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
            Quad(P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0), Vector3.back);
            Quad(P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1), Vector3.forward);
            Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), Vector3.left);
            Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.right);
            Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up);
            if (under)
                Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
        }

        /// <summary>Скос (контрфорс): профиль z, y по кругу, тянется от x0 до x1.</summary>
        public void Prism(float x0, float x1, params Vector2[] profile)
        {
            Vector2 middle = Vector2.zero;
            foreach (Vector2 p in profile)
                middle += p / profile.Length;
            Vector3 At(float x, Vector2 p) => new Vector3(x, p.y, p.x);
            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 a = profile[i], b = profile[(i + 1) % profile.Length], out2 = (a + b) * 0.5f - middle;
                Quad(At(x0, a), At(x0, b), At(x1, b), At(x1, a), new Vector3(0f, out2.y, out2.x));
            }
            for (int i = 1; i + 2 < profile.Length + 0; i += 2)
            {
                Quad(At(x0, profile[0]), At(x0, profile[i]), At(x0, profile[i + 1]), At(x0, profile[i + 2]), Vector3.left);
                Quad(At(x1, profile[0]), At(x1, profile[i]), At(x1, profile[i + 1]), At(x1, profile[i + 2]), Vector3.right);
            }
        }

        /// <summary>Труба по точкам: кабель на земле. band — длина цветных колец, second — их цвет.</summary>
        public void Tube(IReadOnlyList<Vector3> path, float radius, int sides, float band, Color second)
        {
            Color main = Tint.linear;
            second = second.linear;
            float run = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 way = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up, way).normalized, up = Vector3.Cross(way, side);
                if (i > 0)
                    run += (path[i] - path[i - 1]).magnitude;
                Color tint = band > 0f && Mathf.Repeat(run, band) < band * 0.22f ? second : main;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    Vector3 n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    points.Add(path[i] + n * radius);
                    normals.Add(n);
                    uvs.Add(new Vector2(k / (float)sides, run));
                    colors.Add(tint);
                }
                if (i == 0)
                    continue;
                int row = points.Count - (sides + 1), last = row - (sides + 1);
                for (int k = 0; k < sides; k++)
                    triangles.AddRange(new[] { last + k, last + k + 1, row + k, row + k, last + k + 1, row + k + 1 });
            }
        }

        /// <summary>Торец трубки: круг, лицом по <paramref name="outward"/>.</summary>
        public void Disc(Vector3 centre, Vector3 outward, float radius, int sides)
        {
            outward = outward.normalized;
            Vector3 side = Vector3.Cross(Mathf.Abs(outward.y) > 0.9f ? Vector3.forward : Vector3.up, outward).normalized, up = Vector3.Cross(outward, side);
            int first = points.Count;
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                points.Add(k == 0 ? centre : centre + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
                normals.Add(outward);
                uvs.Add(Vector2.zero);
                colors.Add(Tint.linear);
            }
            for (int k = 1; k <= sides; k++)
                triangles.AddRange(new[] { first, first + k, first + (k == sides ? 1 : k + 1) });
        }

        public Mesh Save(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            if (made)
                mesh = new Mesh();
            mesh.Clear();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            mesh.indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (made)
                AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
