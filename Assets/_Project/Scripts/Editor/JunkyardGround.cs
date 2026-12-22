using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Пол Свалки (Art/Models/Props/JunkGround, исходники — RaidProps/JunkGround): грунт с колеями, асфальт у въезда и на проезде,
    /// масло и копоть — одним материалом на прежней плоскости Ground (коллайдер и навигация не меняются), поверх плоские наклейки:
    /// бетонные плиты гаража, следы шин, пятна под машинами, мусор, трава. Наклейки собраны в сетки по квадратам 50 × 50 м.
    /// Свой генератор случайных чисел: расстановка и добыча не сдвигаются.
    /// Генератор Свалки вызывает это последним; для готовой сцены — меню Survival Life → Models → Dress Junkyard Ground.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkGroundFolder = "Assets/_Project/Art/Models/Props/JunkGround/";
        private const string JunkDecalMeshes = JunkGroundFolder + "JunkGroundDecals.asset";
        private const float JunkDecalChunk = 50f;

        // ячейки атласа Decals.png: 4 × 4, нумерация снизу слева
        private static readonly int[] DecalStain = { 2, 3 }, DecalCrack = { 4, 5 }, DecalSlab = { 8, 8, 8, 9, 8, 8, 9, 10 }, DecalScrap = { 12, 13 }, DecalWeed = { 14, 15 };
        private const int DecalPuddle = 6, DecalSoot = 7, DecalSheet = 11;

        private struct GroundDecal
        {
            public Vector2 Position, Size;
            public float Angle;
            public Rect Uv;
            public Color Color;
        }

        [MenuItem("Survival Life/Models/Dress Junkyard Ground")]
        public static void DressJunkyardGroundInScene() => DressJunkyardScene("пол, наклеек", DressJunkGround);

        private static int DressJunkGround(Transform environment)
        {
            JunkChild(environment, "Ground").GetComponent<Renderer>().sharedMaterial = JunkGroundMaterial();
            var old = environment.Find("GroundDecals");
            if (old)
                Object.DestroyImmediate(old.gameObject);
            List<GroundDecal> decals = PlaceJunkDecals(environment);
            BuildDecalMeshes(environment, decals, JunkDecalMeshes);
            return decals.Count;
        }

        private static Texture2D GroundTexture(string file, bool colour, TextureWrapMode wrap, int size)
        {
            string path = file.StartsWith("Assets/") ? file : JunkGroundFolder + file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer)
                throw new System.InvalidOperationException("Missing " + path);
            if (importer.sRGBTexture != colour || importer.wrapMode != wrap || importer.maxTextureSize != size || importer.alphaIsTransparency)
            {
                importer.sRGBTexture = colour;
                importer.alphaIsTransparency = false;
                importer.wrapMode = wrap;
                importer.maxTextureSize = size;
                importer.anisoLevel = 2;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material GroundMaterialAsset(string file, string shader)
        {
            string path = file.StartsWith("Assets/") ? file : JunkGroundFolder + file;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(JunkGroundFolder + shader));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static Material JunkGroundMaterial()
        {
            Material material = GroundMaterialAsset("M_JunkGround.mat", "Ground.shader");
            material.SetTexture("_Earth", GroundTexture("Earth.png", true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture("Asphalt.png", true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture("Splat.png", false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-JunkHalfWidth, -JunkHalfLength, JunkHalfWidth * 2f, JunkHalfLength * 2f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static List<GroundDecal> PlaceJunkDecals(Transform environment)
        {
            var rng = new System.Random(4711);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            T Pick<T>(T[] options) => options[rng.Next(options.Length)];
            Rect Cell(int i) => new Rect((i % 4) * 0.25f + 0.002f, (i / 4) * 0.25f + 0.002f, 0.246f, 0.246f);
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float shade = 1f, float angle = -1f, float length = -1f)
            {
                if (Mathf.Abs(x) > JunkHalfWidth - 1f || Mathf.Abs(z) > JunkHalfLength - 1f)
                    return;
                list.Add(new GroundDecal
                {
                    Position = new Vector2(x, z), Size = new Vector2(length < 0f ? size : length, size), Angle = angle < 0f ? R(0f, 360f) : angle,
                    Uv = Cell(cell), Color = new Color(shade, shade, shade, alpha),
                });
            }
            void Strip(Vector2 from, Vector2 to, float width, Rect uv, float metres, float alpha)
            {
                float length = Vector2.Distance(from, to), angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / metres));
                for (int i = 0; i < pieces; i++)
                    over.Add(new GroundDecal { Position = Vector2.Lerp(from, to, (i + 0.5f) / pieces), Size = new Vector2(length / pieces, width), Angle = angle, Uv = uv, Color = new Color(1f, 1f, 1f, alpha) });
            }
            var tyre = new Rect(0f, 0.578f * 0.25f, 0.5f, 0.344f * 0.25f);
            var line = new Rect(0f, 0.18f * 0.25f, 0.5f, 0.14f * 0.25f);

            // Масло и огонь — игровые зоны: рядом с ними ничего лишнего
            Vector3[] zones = environment.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("OilPuddle_") || t.name.StartsWith("TireFire_")).Select(t => t.position).ToArray();

            // Бетонный пол гаража и отмостка перед воротами
            Vector3 garage = JunkChild(environment, "AutoService/Garage").position;
            for (int ix = 0; ix < 16; ix++)
                for (int iz = 0; iz < 8; iz++)
                {
                    bool apron = iz == 0;
                    if (apron && rng.NextDouble() < 0.2)
                        continue;
                    int turn = rng.Next(4); // четверть оборота: четыре плиты не повторяются рядом
                    Add(under, garage.x - 26f + 3.25f * (ix + 0.5f), garage.z - 14.143f + 3.143f * (iz + 0.5f), turn % 2 == 0 ? 3.143f : 3.25f, Pick(DecalSlab),
                        1f, apron ? R(0.80f, 0.92f) : R(0.86f, 1.02f), turn * 90f, turn % 2 == 0 ? 3.25f : 3.143f);
                }

            // Под машинами, автобусами и бочками
            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true))
            {
                Vector3 p = t.position;
                bool car = t.name.StartsWith("Car_"), bus = t.name.StartsWith("Bus_");
                if (car || bus)
                {
                    Vector3 along = t.forward * (bus ? 4.2f : 1.4f) * (rng.Next(2) * 2 - 1);
                    if (rng.NextDouble() < 0.6)
                        Add(under, p.x + along.x + R(-0.5f, 0.5f), p.z + along.z + R(-0.5f, 0.5f), R(1.7f, 3.0f), Pick(DecalStain), R(0.65f, 0.95f));
                    int weeds = bus ? 3 : rng.Next(3);
                    for (int i = 0; i < weeds; i++)
                    {
                        Vector3 edge = p + t.right * ((bus ? 1.5f : 1.15f) * (rng.Next(2) * 2 - 1)) + t.forward * R(-1f, 1f) * (bus ? 5f : 2.2f);
                        Add(over, edge.x, edge.z, R(0.9f, 1.7f), Pick(DecalWeed), 1f, R(0.85f, 1.1f));
                    }
                    if (rng.NextDouble() < 0.28)
                        Add(over, p.x + R(-2.6f, 2.6f), p.z + R(-2.6f, 2.6f), R(1.2f, 2f), Pick(DecalScrap));
                }
                else if (t.name.Contains("Barrel_") && !t.name.EndsWith(JunkModelSuffix) && t.parent && !t.parent.name.Contains("Barrel_"))
                    Add(under, p.x + R(-0.3f, 0.3f), p.z + R(-0.3f, 0.3f), R(1.8f, 2.6f), Pick(DecalStain), 0.9f);
                else if (t.name.StartsWith("Tent_"))
                    for (int i = 0; i < 5; i++)
                        Add(over, p.x + R(-3.2f, 3.2f), p.z + R(-3.2f, 3.2f), R(1f, 1.7f), Pick(DecalWeed), 1f, R(0.9f, 1.1f));
                else if (t.name.StartsWith("TireFire_"))
                    Add(under, p.x, p.z, 8.5f, DecalSoot);
                else if (t.name == "Campfire")
                    Add(under, p.x, p.z, 4.6f, DecalSoot, 0.9f);
                else if (t.name == "CarPress" || t.name == "Crane_Base" || t.name == "Pump")
                    for (int i = 0; i < 7; i++)
                    {
                        float a = R(0f, Mathf.PI * 2f), r = R(3.2f, 6.5f);
                        Add(i < 3 ? under : over, p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r, R(1.4f, 2.4f), Pick(i < 3 ? DecalStain : DecalScrap), 0.95f);
                    }
            }
            // На полу гаража
            for (int i = 0; i < 16; i++)
                Add(over, garage.x + R(-24f, 24f), garage.z + R(-9f, 8f), R(1.1f, 2.2f), Pick(rng.Next(2) == 0 ? DecalScrap : DecalStain), 0.8f);

            // Трава вдоль ограды
            for (float s = 3f; s < JunkHalfLength * 2f - 3f; s += R(2.2f, 5.5f))
                foreach (float side in new[] { -1f, 1f })
                    if (rng.NextDouble() < 0.8)
                        Add(over, side * (JunkHalfWidth - R(1.1f, 2.6f)), s - JunkHalfLength, R(1.2f, 2.2f), Pick(DecalWeed), 1f, R(0.85f, 1.1f));
            for (float s = 3f; s < JunkHalfWidth * 2f - 3f; s += R(2.2f, 5.5f))
                foreach (float side in new[] { -1f, 1f })
                    if (rng.NextDouble() < 0.8)
                        Add(over, s - JunkHalfWidth, side * (JunkHalfLength - R(1.1f, 2.6f)), R(1.2f, 2.2f), Pick(DecalWeed), 1f, R(0.85f, 1.1f));

            // Редкая россыпь по всей карте
            for (float x = -JunkHalfWidth + 5f; x < JunkHalfWidth; x += 9f)
                for (float z = -JunkHalfLength + 5f; z < JunkHalfLength; z += 9f)
                {
                    float px = x + R(-4f, 4f), pz = z + R(-4f, 4f);
                    if (Mathf.Abs(px - garage.x) < 27f && Mathf.Abs(pz - garage.z) < 15f)
                        continue;
                    if (zones.Any(q => (q - new Vector3(px, q.y, pz)).sqrMagnitude < 36f))
                        continue;
                    double kind = rng.NextDouble();
                    if (kind < 0.30) Add(over, px, pz, R(1f, 1.9f), Pick(DecalWeed), 1f, R(0.85f, 1.1f));
                    else if (kind < 0.44) Add(over, px, pz, R(1.2f, 2.1f), Pick(DecalScrap));
                    else if (kind < 0.50) Add(under, px, pz, R(2f, 3.6f), DecalPuddle, 0.9f);
                    else if (kind < 0.56) Add(under, px, pz, R(1.5f, 2.6f), Pick(DecalStain), 0.7f);
                    else if (kind < 0.60) Add(over, px, pz, R(1.4f, 2f), DecalSheet);
                    else if (kind < 0.68) Add(under, px, pz, R(2f, 3.4f), Pick(DecalCrack), 0.55f);
                }

            // Следы шин на въезде и стоп-линия у будки охраны, разметка стоянки
            foreach (float x in new[] { -2.4f, -0.9f, 1.3f, 2.8f })
                Strip(new Vector2(x, -221f), new Vector2(x + 0.6f, -176f), 0.42f, tyre, 2f, 0.55f);
            var route = new[] { new Vector2(-1f, -172f), new Vector2(-3f, -160f), new Vector2(20f, -150f), new Vector2(24f, -130f), new Vector2(8f, -110f),
                new Vector2(-4f, -90f), new Vector2(3f, -70f), new Vector2(5f, -54f), new Vector2(-4f, -38f) };
            for (int i = 1; i < route.Length; i++)
            {
                Vector2 side = Vector2.Perpendicular(route[i] - route[i - 1]).normalized * 0.85f;
                foreach (float s in new[] { -1f, 1f })
                    Strip(route[i - 1] + side * s, route[i] + side * s, 0.42f, tyre, 2f, 0.4f);
            }
            Strip(new Vector2(-9f, -192f), new Vector2(9f, -192f), 0.45f, line, 3f, 0.9f);
            for (float x = 60f; x < 102f; x += 8f)
                Strip(new Vector2(x, -223f), new Vector2(x, -217f), 0.22f, line, 3f, 0.75f);

            under.AddRange(over);
            return under;
        }

        /// <summary>Собирает наклейки в сетки по квадратам: одна отрисовка на квадрат, дальние отсекаются камерой.</summary>
        private static void BuildDecalMeshes(Transform environment, List<GroundDecal> decals, string assetPath, Material material = null)
        {
            if (!material)
            {
                material = GroundMaterialAsset("M_JunkDecals.mat", "GroundDecal.shader");
                material.SetTexture("_BaseMap", GroundTexture("Decals.png", true, TextureWrapMode.Clamp, 1024));
                EditorUtility.SetDirty(material);
            }

            var root = new GameObject("GroundDecals").transform;
            root.SetParent(environment, false);
            var chunks = decals.GroupBy(d => (x: Mathf.FloorToInt(d.Position.x / JunkDecalChunk), z: Mathf.FloorToInt(d.Position.y / JunkDecalChunk)))
                .OrderBy(g => g.Key.x).ThenBy(g => g.Key.z).ToList();
            // Сетки обновляем на месте, чтобы повторный вызов не менял ссылки в сцене
            var saved = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Mesh>().ToDictionary(m => m.name);
            Mesh main = null;
            foreach (var chunk in chunks)
            {
                string name = "Decals_" + chunk.Key.x + "_" + chunk.Key.z;
                if (!saved.TryGetValue(name, out Mesh mesh))
                {
                    mesh = new Mesh { name = name };
                    if (saved.Count == 0 && !main)
                        AssetDatabase.CreateAsset(mesh, assetPath);
                    else
                        AssetDatabase.AddObjectToAsset(mesh, assetPath);
                }
                main = mesh;
                saved.Remove(name);
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var colors = new List<Color32>();
                var triangles = new List<int>();
                foreach (GroundDecal d in chunk)
                {
                    float a = d.Angle * Mathf.Deg2Rad;
                    var right = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (d.Size.x * 0.5f);
                    var up = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (d.Size.y * 0.5f);
                    var center = new Vector3(d.Position.x, 0.01f, d.Position.y);
                    int first = vertices.Count;
                    vertices.AddRange(new[] { center - right - up, center - right + up, center + right + up, center + right - up });
                    uvs.AddRange(new[] { new Vector2(d.Uv.xMin, d.Uv.yMin), new Vector2(d.Uv.xMin, d.Uv.yMax), new Vector2(d.Uv.xMax, d.Uv.yMax), new Vector2(d.Uv.xMax, d.Uv.yMin) });
                    for (int i = 0; i < 4; i++)
                        colors.Add(d.Color);
                    triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);

                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var view = go.GetComponent<MeshRenderer>();
                view.sharedMaterial = material;
                view.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            }
            foreach (Mesh unused in saved.Values)
                Object.DestroyImmediate(unused, true);
            AssetDatabase.SaveAssets();
        }
    }
}
