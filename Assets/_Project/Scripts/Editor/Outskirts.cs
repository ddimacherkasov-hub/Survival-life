using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Местность за оградой карты: земля, дороги, трава, деревья, постройки и дымка вдали. Только вид: коллайдеров нет,
    /// поэтому туда не пройти, зомби и добыча там не появляются, карта рейда и навигация не меняются.
    /// Камера смотрит на северо-восток: с юга и запада близко к ограде стоит только низкое, иначе оно закроет героя.
    /// Что стоит за оградой локации, описывает <see cref="OutskirtsPlan"/> (Свалка — JunkyardOutskirts.cs).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float OutskirtsDepth = 45f; // камера видит не дальше ~20 м за оградой

        private enum MapSide { North, East, South, West }

        private sealed class OutskirtsPlan
        {
            public string Folder;                 // куда сложить сетки и карту смешивания
            public float HalfWidth, HalfLength;
            public Material Ground;               // земля самой карты (шейдер SurvivalLife/Ground)
            public Material Plants;
            public int Seed;
            public Color Haze;                    // альфа — густота
            public Vector2 HazeRange = new Vector2(3f, 24f);
            public List<(Vector2 From, Vector2 To, float Width, bool Asphalt)> Roads = new List<(Vector2, Vector2, float, bool)>();
            /// <summary>Постройки: сторона, место вдоль ограды, расстояние от неё, модель, поворот.</summary>
            public List<(MapSide Side, float Along, float Away, string Model, float Yaw)> Landmarks = new List<(MapSide, float, float, string, float)>();
            public string[] Trees, Tall, Low;     // деревья; хлам выше метра (север и восток); низкий хлам (везде)
            public float TreeStep = 6f, TallStep = 24f, LowStep = 17f;
        }

        private static int BuildOutskirts(Transform environment, SceneLook look, OutskirtsPlan plan)
        {
            Transform old = environment.Find("Outskirts");
            if (old)
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Outskirts").transform;
            root.SetParent(environment, false);
            look.SetHaze(new Vector4(0f, 0f, plan.HalfWidth, plan.HalfLength), plan.Haze, plan.HazeRange);

            var rng = new System.Random(plan.Seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            T Pick<T>(T[] options) => options[rng.Next(options.Length)];

            BuildOutskirtsGround(root, plan);

            var taken = new List<Vector3>(); // x, z — место, y — радиус
            bool Free(Vector2 p, float radius) =>
                taken.All(q => (new Vector2(q.x, q.z) - p).sqrMagnitude > (q.y + radius) * (q.y + radius)) &&
                plan.Roads.All(r => DistanceToSegment(p, r.From, r.To) > r.Width * 0.5f + radius);
            int models = 0;
            void Put(string model, Vector2 p, float yaw, float size, bool trunk)
            {
                GameObject prefab = OutskirtsPrefab(model);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = Vector3.one * size;
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                MarkStatic(go);
                Vector3 local = OutskirtsSize(prefab);
                taken.Add(new Vector3(p.x, trunk ? 1.6f : Mathf.Max(local.x, local.z) * 0.5f * size, p.y));
                // Временная коробка: по ней ляжет мягкая тень у основания
                var box = go.AddComponent<BoxCollider>();
                box.size = trunk ? new Vector3(0.5f, 1f, 0.5f) : new Vector3(local.x * 0.9f, Mathf.Max(local.y, 0.5f), local.z * 0.9f);
                box.center = Vector3.up * box.size.y * 0.5f;
                models++;
            }

            foreach (var mark in plan.Landmarks)
                Put(mark.Model, OutskirtsPoint(plan, mark.Side, mark.Along, mark.Away), mark.Yaw, 1f, false);

            foreach (MapSide side in new[] { MapSide.North, MapSide.East, MapSide.South, MapSide.West })
            {
                float half = (side == MapSide.North || side == MapSide.South ? plan.HalfWidth : plan.HalfLength) + 14f;
                bool behind = side == MapSide.North || side == MapSide.East; // за спиной у этих предметов героя нет
                if (behind)
                    for (float s = -half; s < half; s += plan.TallStep)
                    {
                        string model = Pick(plan.Tall);
                        Vector2 p = OutskirtsPoint(plan, side, s + R(0f, plan.TallStep * 0.7f), R(5f, 14f));
                        if (Free(p, OutskirtsRadius(model)))
                            Put(model, p, R(0f, 360f), 1f, false);
                    }
                for (float s = -half; s < half; s += plan.LowStep)
                {
                    string model = Pick(plan.Low);
                    Vector2 p = OutskirtsPoint(plan, side, s + R(0f, plan.LowStep * 0.8f), R(2.6f, behind ? 9f : 7f));
                    if (Free(p, OutskirtsRadius(model)))
                        Put(model, p, R(0f, 360f), 1f, false);
                }
                // Деревья рощицами: густо, редко, снова густо
                for (float s = -half; s < half; s += plan.TreeStep)
                    for (int row = 0; row < 3; row++)
                    {
                        float at = s + R(-3f, 3f), away = behind ? R(3.5f, 8f) + row * 6.5f : R(8.5f, 12f) + row * 6f;
                        if (Mathf.PerlinNoise(at * 0.045f + (int)side * 17f, row * 0.4f + 3f) < 0.36f)
                            continue;
                        Vector2 p = OutskirtsPoint(plan, side, at, away);
                        if (Free(p, 1.6f))
                            Put(Pick(plan.Trees), p, R(0f, 360f), R(0.8f, 1.12f), true);
                    }
            }

            Vector4[] plants = PlaceOutskirtsPlants(plan, taken, rng);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(root, false);
            field.GetComponent<PlantField>().Setup(plan.Plants, plants);

            BuildDecalMeshes(root, PlaceOutskirtsDecals(plan, taken, rng), plan.Folder + "OutskirtsDecals.asset");
            BuildJunkContact(root, root, plan.Folder + "OutskirtsContact.asset");
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            Debug.Log("[Survival Life] За оградой: моделей " + models + ", растений " + plants.Length + ".");
            return models;
        }

        private static Vector2 OutskirtsPoint(OutskirtsPlan plan, MapSide side, float along, float away) => side switch
        {
            MapSide.North => new Vector2(along, plan.HalfLength + away),
            MapSide.South => new Vector2(along, -plan.HalfLength - away),
            MapSide.East => new Vector2(plan.HalfWidth + away, along),
            _ => new Vector2(-plan.HalfWidth - away, along),
        };

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 line = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, line) / Mathf.Max(0.001f, line.sqrMagnitude));
            return (p - a - line * t).magnitude;
        }

        private static Vector3 OutskirtsSize(GameObject prefab)
        {
            var bounds = new Bounds();
            foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                    bounds.Encapsulate(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))));
            }
            return bounds.size;
        }

        private static GameObject OutskirtsPrefab(string model)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + model + ".prefab");
            return prefab ? prefab : throw new System.InvalidOperationException("Missing " + PropsFolder + model + ".prefab");
        }

        private static float OutskirtsRadius(string model)
        {
            Vector3 size = OutskirtsSize(OutskirtsPrefab(model));
            return Mathf.Max(size.x, size.z) * 0.5f;
        }

        // Кольцо земли вокруг карты. Карта смешивания у самой ограды — зеркало карты смешивания локации, поэтому стыка не видно
        private static void BuildOutskirtsGround(Transform root, OutskirtsPlan plan)
        {
            const int texWidth = 1024, texHeight = 2048;
            float w = plan.HalfWidth, l = plan.HalfLength, W = w + OutskirtsDepth, L = l + OutskirtsDepth;
            var inner = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            inner.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(plan.Ground.GetTexture("_Splat"))));
            Vector4 area = plan.Ground.GetVector("_Area");
            var pixels = new Color[texWidth * texHeight];
            for (int j = 0; j < texHeight; j++)
                for (int i = 0; i < texWidth; i++)
                {
                    float x = -W + (i + 0.5f) / texWidth * W * 2f, z = -L + (j + 0.5f) / texHeight * L * 2f;
                    float mx = Mathf.Abs(x) > w ? Mathf.Sign(x) * (2f * w - Mathf.Abs(x)) : x, mz = Mathf.Abs(z) > l ? Mathf.Sign(z) * (2f * l - Mathf.Abs(z)) : z;
                    float away = Mathf.Max(Mathf.Abs(x) - w, Mathf.Abs(z) - l);
                    Color c = inner.GetPixelBilinear((mx - area.x) / area.z, (mz - area.y) / area.w);
                    float near = Mathf.Clamp01(1f - away / 3f);
                    c.r = Mathf.Lerp(c.r * 0.6f, c.r, near);
                    c.g *= near;
                    c.b *= near;
                    var p = new Vector2(x, z);
                    foreach (var road in plan.Roads)
                    {
                        float d = DistanceToSegment(p, road.From, road.To) - road.Width * 0.5f + (Mathf.PerlinNoise(x * 0.5f + 90f, z * 0.5f + 90f) - 0.5f) * 1.1f;
                        float on = Mathf.InverseLerp(0.8f, -0.8f, d);
                        if (road.Asphalt)
                        {
                            c.g = Mathf.Max(c.g, on);
                            c.r = Mathf.Max(c.r * (1f - on), Mathf.InverseLerp(2.2f, 0.4f, Mathf.Abs(d)) * 0.7f); // обочина
                        }
                        else
                            c.r = Mathf.Max(c.r, on * 0.95f);
                    }
                    pixels[j * texWidth + i] = c;
                }
            Object.DestroyImmediate(inner);
            var splat = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false, true);
            splat.SetPixels(pixels);
            string splatPath = plan.Folder + "OutskirtsSplat.png";
            File.WriteAllBytes(splatPath, splat.EncodeToPNG());
            Object.DestroyImmediate(splat);
            AssetDatabase.ImportAsset(splatPath);

            string materialPath = plan.Folder + "M_Outskirts.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
                AssetDatabase.CreateAsset(material = new Material(plan.Ground), materialPath);
            material.CopyPropertiesFromMaterial(plan.Ground);
            material.SetTexture("_Splat", GroundTexture(splatPath, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-W, -L, W * 2f, L * 2f));
            EditorUtility.SetDirty(material);

            string meshPath = plan.Folder + "OutskirtsGround.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (!mesh)
                AssetDatabase.CreateAsset(mesh = new Mesh { name = "OutskirtsGround" }, meshPath);
            mesh.Clear();
            mesh.vertices = new[]
            {
                new Vector3(-w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0f, l), new Vector3(w, 0f, -l),
                new Vector3(-W, 0f, -L), new Vector3(-W, 0f, L), new Vector3(W, 0f, L), new Vector3(W, 0f, -L),
            };
            mesh.triangles = new[] { 4, 5, 1, 4, 1, 0, 5, 6, 2, 5, 2, 1, 6, 7, 3, 6, 3, 2, 7, 4, 0, 7, 0, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("OutskirtsGround", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkStatic(go);
        }

        private static Vector4[] PlaceOutskirtsPlants(OutskirtsPlan plan, List<Vector3> taken, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            const float step = 4.2f;
            for (float x = -plan.HalfWidth - 27f; x < plan.HalfWidth + 27f; x += step)
                for (float z = -plan.HalfLength - 27f; z < plan.HalfLength + 27f; z += step)
                {
                    var p = new Vector2(x + R(-2f, 2f), z + R(-2f, 2f));
                    float away = Mathf.Max(Mathf.Abs(p.x) - plan.HalfWidth, Mathf.Abs(p.y) - plan.HalfLength);
                    if (away < 0.8f)
                        continue;
                    float thick = Mathf.PerlinNoise(p.x * 0.06f + 40f, p.y * 0.06f + 40f); // заросли и проплешины
                    if (rng.NextDouble() > thick * 2.1f || (away > 14f && rng.NextDouble() < 0.4))
                        continue;
                    bool Open(Vector2 q, float r) => plan.Roads.All(road => DistanceToSegment(q, road.From, road.To) > road.Width * 0.5f + r)
                        && taken.All(t => t.y < 1.7f || (new Vector2(t.x, t.z) - q).sqrMagnitude > t.y * t.y * 0.55f);
                    if (away > 2f && thick > 0.4f && rng.NextDouble() < 0.3 && Open(p, 0.8f))
                        plants.Add(new Vector4(p.x, R(0.6f, 1.35f), p.y, 2f));
                    int count = rng.Next(4, 9);
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 q = p + new Vector2(R(-1.3f, 1.3f), R(-1.3f, 1.3f));
                        if (Open(q, 0.2f) && Mathf.Max(Mathf.Abs(q.x) - plan.HalfWidth, Mathf.Abs(q.y) - plan.HalfLength) > 0.6f)
                            plants.Add(new Vector4(q.x, R(0.9f, 1.9f), q.y, rng.NextDouble() < 0.7 ? 0f : 1f));
                    }
                }
            return plants.ToArray();
        }

        private static List<GroundDecal> PlaceOutskirtsDecals(OutskirtsPlan plan, List<Vector3> taken, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Rect Cell(int i) => new Rect((i % 4) * 0.25f + 0.002f, (i / 4) * 0.25f + 0.002f, 0.246f, 0.246f);
            var decals = new List<GroundDecal>();
            for (float x = -plan.HalfWidth - 24f; x < plan.HalfWidth + 24f; x += 7f)
                for (float z = -plan.HalfLength - 24f; z < plan.HalfLength + 24f; z += 7f)
                {
                    var p = new Vector2(x + R(-3f, 3f), z + R(-3f, 3f));
                    if (Mathf.Max(Mathf.Abs(p.x) - plan.HalfWidth, Mathf.Abs(p.y) - plan.HalfLength) < 1.4f)
                        continue;
                    bool road = plan.Roads.Any(r => r.Asphalt && DistanceToSegment(p, r.From, r.To) < r.Width * 0.5f);
                    double kind = rng.NextDouble();
                    int cell = road ? (kind < 0.4 ? DecalCrack[rng.Next(2)] : -1) : kind < 0.55 ? DecalWeed[rng.Next(2)] : kind < 0.65 ? DecalScrap[rng.Next(2)] : -1;
                    if (cell >= 0)
                        decals.Add(new GroundDecal { Position = p, Size = Vector2.one * R(1.2f, 2.4f), Angle = R(0f, 360f), Uv = Cell(cell), Color = new Color(1f, 1f, 1f, road ? 0.6f : 0.95f) });
                }
            // Колеи по дорогам, на асфальте ещё и осевая
            var tyre = new Rect(0f, 0.578f * 0.25f, 0.5f, 0.344f * 0.25f);
            var line = new Rect(0f, 0.18f * 0.25f, 0.5f, 0.14f * 0.25f);
            foreach (var road in plan.Roads)
            {
                Vector2 along = (road.To - road.From).normalized, side = Vector2.Perpendicular(along);
                float length = Vector2.Distance(road.From, road.To), angle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
                void Strip(float offset, float width, Rect uv, float piece, float gap, float alpha)
                {
                    for (float s = piece * 0.5f; s < length; s += piece + gap)
                        decals.Add(new GroundDecal { Position = road.From + along * s + side * offset, Size = new Vector2(piece, width), Angle = angle, Uv = uv, Color = new Color(1f, 1f, 1f, alpha) });
                }
                foreach (float s in new[] { -0.85f, 0.85f })
                    Strip(s + (road.Asphalt ? road.Width * 0.24f : 0f), 0.42f, tyre, 2f, 0f, road.Asphalt ? 0.35f : 0.55f);
                if (road.Asphalt)
                    Strip(0f, 0.2f, line, 3f, 3.5f, 0.7f);
            }
            return decals;
        }
    }
}
