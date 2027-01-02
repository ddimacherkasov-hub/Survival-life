using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Сетка с цветом вершин: свет ламп и тень в углах посчитаны заранее, телефону остаётся только картинка. Комнаты строит редактор,
    /// породу и бетон вокруг них — игра (<see cref="BunkerGround"/>), когда меняются клетки.
    /// </summary>
    public sealed class BunkerMesh
    {
        private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();
        public Func<Vector3, Vector3, Color> Light = (p, n) => Color.white;
        public float Tile = 4f, Cell = 0.4f;

        /// <summary>Прямоугольник от a вдоль u и v, лицом по normal.</summary>
        public void Panel(Vector3 a, Vector3 u, Vector3 v, Vector3 normal, Color tint)
        {
            if (u.sqrMagnitude < 1e-5f || v.sqrMagnitude < 1e-5f)
            {
                return;
            }
            int nu = Mathf.Max(1, Mathf.CeilToInt(u.magnitude / Cell)), nv = Mathf.Max(1, Mathf.CeilToInt(v.magnitude / Cell)), first = points.Count;
            for (int j = 0; j <= nv; j++)
            {
                for (int i = 0; i <= nu; i++)
                {
                    Point(a + u * (i / (float)nu) + v * (j / (float)nv), normal, tint);
                }
            }
            bool turn = Vector3.Dot(Vector3.Cross(v, u), normal) < 0f;
            for (int j = 0; j < nv; j++)
            {
                for (int i = 0; i < nu; i++)
                {
                    int k = first + j * (nu + 1) + i, up = k + nu + 1;
                    Corner(k, turn ? k + 1 : up, turn ? up : k + 1);
                    Corner(k + 1, turn ? up + 1 : up, turn ? up : up + 1);
                }
            }
        }

        /// <summary>Брусок: видны перед, верх, низ и бока.</summary>
        public void Box(Vector3 min, Vector3 max, Color tint)
        {
            Vector3 s = max - min, x = Vector3.right * s.x, y = Vector3.up * s.y, z = Vector3.forward * s.z;
            Panel(min, x, y, Vector3.back, tint);
            Panel(min + y, x, z, Vector3.up, tint);
            Panel(min, x, z, Vector3.down, tint);
            Panel(min, z, y, Vector3.left, tint);
            Panel(min + x, z, y, Vector3.right, tint);
        }

        /// <summary>Грань со своей нормалью, лицом в сторону outward: для рваного камня.</summary>
        public void Facet(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color tint)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-8f)
            {
                return;
            }
            normal.Normalize();
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            int first = points.Count;
            Point(a, normal, tint);
            Point(b, normal, tint);
            Point(c, normal, tint);
            Corner(first, first + 1, first + 2);
        }

        public void Facet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color tint)
        {
            Facet(a, b, c, outward, tint);
            Facet(a, c, d, outward, tint);
        }

        private void Point(Vector3 p, Vector3 normal, Color tint)
        {
            points.Add(p);
            normals.Add(normal);
            colors.Add(tint.linear * Light(p, normal));
            float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
            uvs.Add((y > x && y > z ? new Vector2(p.x, p.z) : x > z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / Tile);
        }

        private void Corner(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        public int Triangles => triangles.Count / 3;

        public void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
