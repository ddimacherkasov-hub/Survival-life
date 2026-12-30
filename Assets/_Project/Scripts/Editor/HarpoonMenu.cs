using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Острога» из Затопленного города: из Harpoon.fbx (Meshy) собирает Art/Models/Arsenal/Harpoon.prefab и Harpoon2.prefab —
    /// с медной катушкой, банкой и светящимися витками под наконечником. Зовёт ArsenalMenu.BuildModels. Числа — в MeleeMenu.
    /// Древко у модели короткое и толстое: здесь его вытягиваем, наконечник и обмотки остаются как были.
    /// </summary>
    public static class HarpoonMenu
    {
        private const string Folder = ArsenalMenu.Folder;
        private const float Length = 2.35f, Behind = 0.36f; // всё копьё и сколько древка за правой рукой, м
        private const float HeadShare = 0.36f;               // верхняя часть модели: наконечник с обмоткой, её не тянем
        private const float HeadLength = 0.56f;
        private const float Shaft = 0.05f, CapToShaft = 0.76f; // толщина древка, м; во сколько раз оно тоньше наконечника снизу

        [MenuItem("Survival Life/Weapons/Build Harpoon Models")]
        public static void Build() => BuildModels(new HashSet<string>());

        internal static void BuildModels(HashSet<string> built)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Harpoon.fbx");
            if (model == null)
            {
                Debug.LogWarning("[Weapons] Нет " + Folder + "Harpoon.fbx");
                return;
            }
            Mesh spear = Save(Stretch(model), "HarpoonMesh");
            Material material = Look();
            foreach (bool wired in new[] { false, true })
            {
                string name = wired ? "Harpoon2" : "Harpoon";
                var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                root.GetComponent<MeshFilter>().sharedMesh = spear;
                root.GetComponent<MeshRenderer>().sharedMaterial = material;
                if (wired)
                {
                    float neck = Length - Behind - HeadLength;
                    Part(root, "Coil", Save(Rings(neck - 0.48f, 7, 0.02f, 0.031f, 0.008f, true), "HarpoonCoil"),
                        Plain("M_HarpoonCoil", "Universal Render Pipeline/Lit", new Color(0.62f, 0.32f, 0.14f)));
                    Part(root, "Glow", Save(Rings(neck - 0.3f, 3, 0.035f, 0.034f, 0.0105f, false), "HarpoonGlow"),
                        AssetDatabase.LoadAssetAtPath<Material>(Folder + "ArcGlow.mat"));
                }
                PrefabUtility.SaveAsPrefabAsset(root, Folder + name + ".prefab");
                Object.DestroyImmediate(root);
                built.Add(name);
            }
            AssetDatabase.SaveAssets();
        }

        private static void Part(GameObject root, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Остриё вдоль +Y, лезвие шириной вдоль Z, ноль — в правом кулаке.</summary>
        private static Mesh Stretch(GameObject model)
        {
            var source = Object.Instantiate(model);
            MeshFilter shape = source.GetComponentInChildren<MeshFilter>();
            Bounds size = shape.GetComponent<Renderer>().bounds;
            Quaternion stand = size.size.z > size.size.y ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            Mesh mesh = Object.Instantiate(shape.sharedMesh);
            Vector3[] points = mesh.vertices;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = stand * (shape.transform.TransformPoint(points[i]) - size.center);
                low = Mathf.Min(low, points[i].y);
                high = Mathf.Max(high, points[i].y);
            }
            Object.DestroyImmediate(source);
            float tall = high - low;

            // Древко гладкое, точек на нём нет: середину и толщину берём по железному наконечнику снизу, он вокруг древка
            Vector2 least = Vector2.one * 9f, most = -least;
            float spreadX = 0f, spreadZ = 0f;
            foreach (Vector3 p in points)
            {
                float share = (p.y - low) / tall;
                if (share < 0.08f)
                {
                    least = Vector2.Min(least, new Vector2(p.x, p.z));
                    most = Vector2.Max(most, new Vector2(p.x, p.z));
                }
                if (share > 0.72f) // куда смотрит плоскость лезвия
                {
                    spreadX = Mathf.Max(spreadX, Mathf.Abs(p.x));
                    spreadZ = Mathf.Max(spreadZ, Mathf.Abs(p.z));
                }
            }
            Vector2 middle = (least + most) * 0.5f;
            float wide = (most.x - least.x) * 0.5f * CapToShaft;
            float headScale = HeadLength / (tall * HeadShare), thin = Shaft * 0.5f / wide;
            float pole = Length - HeadLength;
            for (int i = 0; i < points.Length; i++)
            {
                float share = (points[i].y - low) / tall;
                float head = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - HeadShare - 0.03f, 1f - HeadShare + 0.08f, share));
                float across = Mathf.Lerp(thin, headScale, head);
                float x = (points[i].x - middle.x) * across, z = (points[i].z - middle.y) * across;
                float y = share < 1f - HeadShare
                    ? share / (1f - HeadShare) * pole
                    : pole + (share - (1f - HeadShare)) / HeadShare * HeadLength;
                points[i] = spreadX > spreadZ ? new Vector3(-z, y - Behind, x) : new Vector3(x, y - Behind, z);
            }
            mesh.vertices = points;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Витки вокруг древка: спиралью или кольцами.</summary>
        private static Mesh Rings(float from, int turns, float step, float radius, float wire, bool spiral)
        {
            const int around = 10, across = 4;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int turn = 0; turn < turns; turn++)
            {
                int first = points.Count;
                for (int i = 0; i <= around; i++)
                {
                    float angle = i * Mathf.PI * 2f / around;
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 centre = outward * radius + Vector3.up * (from + step * (turn + (spiral ? i / (float)around : 0f)));
                    for (int j = 0; j < across; j++)
                    {
                        float a = j * Mathf.PI * 2f / across;
                        points.Add(centre + (outward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * wire);
                    }
                }
                for (int i = 0; i < around; i++)
                {
                    for (int j = 0; j < across; j++)
                    {
                        int a = first + i * across + j, b = first + i * across + (j + 1) % across;
                        triangles.AddRange(new[] { a, b, a + across, b, b + across, a + across });
                    }
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0, points.ConvertAll(p => new Vector2(0.5f, 0.5f)));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Save(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = Folder + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        private static Material Look()
        {
            const string path = Folder + "ArsenalHarpoon.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Folder + "ArsenalTools.mat"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Harpoon.png"));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Plain(string name, string shader, Color color)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0.6f);
            material.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
