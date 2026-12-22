using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Земля, полы, масло, наклейки, свет, трава и окрестности Нефтебазы. Прежняя плоскость Ground остаётся невидимым коллайдером,
    /// всё остальное — без коллайдеров. Карты смешивания OSplatOut (улица) и OSplatIn (помещения) накрывают 270 × 510 м
    /// и рисуются скриптом RaidProps/OilDepot/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Rect[] OilIndoor = // помещения: здесь не растёт трава
        {
            new Rect(-76f, -120f, 54f, 44f), new Rect(67f, -118f, 26f, 16f), new Rect(12f, -188f, 4f, 4f), new Rect(22f, -120f, 42f, 42f), new Rect(44f, 128f, 58f, 86f),
        };

        private static readonly float[] OilTracks = { -164f, -150f, -136f };

        private static Material OilFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color stain, float patches)
        {
            Material material = GroundMaterialAsset(OilFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(OilFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", stain);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressOilGround(Transform environment, Transform root)
        {
            HideJunkBox(JunkChild(environment, "Ground"));
            const string concrete = MeatFolder + "Concrete.png", slab = OilFolder + "Slab.png";
            var mud = new Color(0.68f, 0.63f, 0.57f);
            var oil = new Color(0.085f, 0.072f, 0.062f);
            Material street = OilFloorMaterial("M_OilStreet.mat", "Earth.png", MeatFolder + "Asphalt2.png", "OSplatOut.png", new Vector2(10f, 11f), Color.white, mud, oil, 0.26f);
            Material slabs = OilFloorMaterial("M_OilSlabs.mat", "Earth.png", slab, "OSplatOut.png", new Vector2(10f, 12f), Color.white, mud, oil, 0.24f);
            Material stone = OilFloorMaterial("M_OilBallast.mat", "Earth.png", OilFolder + "Ballast.png", "OSplatOut.png", new Vector2(10f, 6f), Color.white, mud, oil, 0.24f);
            Material rooms = OilFloorMaterial("M_OilRooms.mat", MeatFolder + "Parquet.png", HospFolder + "Lino.png", "OSplatIn.png", new Vector2(3.6f, 6f), new Color(0.94f, 0.93f, 0.90f),
                new Color(0.72f, 0.67f, 0.60f), new Color(0.20f, 0.045f, 0.04f), 0.18f);
            Material halls = OilFloorMaterial("M_OilHalls.mat", concrete, slab, "OSplatIn.png", new Vector2(11f, 12f), new Color(0.86f, 0.86f, 0.87f), new Color(0.70f, 0.65f, 0.58f), oil, 0.2f);

            MeatFloor(root, "Street", new Rect(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ), 0f, street);
            const float up = 0.005f;
            MeatFloor(root, "Floor_Loading", Rect.MinMaxRect(-OilHalfWidth, -OilHalfLength, OilHalfWidth, -176f), up, slabs);
            MeatFloor(root, "Floor_Arena", Rect.MinMaxRect(-64f, 124f, 4f, 220f), up, slabs);
            float side = MeatGroundX / 2f;
            foreach (var (from, to) in new[] { (-side, -66f), (-54f, -6f), (6f, 54f), (66f, side) }) // между ними — переезды
                MeatFloor(root, "Floor_Track", Rect.MinMaxRect(from, -175.7f, to, -126.3f), up, stone);
            for (int i = 0; i < OilIndoor.Length; i++)
                MeatFloor(root, "Floor_" + i, OilIndoor[i], up, i < 3 ? rooms : halls);

            Material sign = GroundMaterialAsset(OilFolder + "M_OilSign.mat", "GroundDecal.shader");
            sign.SetTexture("_BaseMap", GroundTexture(OilFolder + "OilSign.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(sign);
            foreach (var (x, z, size) in new[] { (0f, -190f, 8f), (-30f, 130f, 8f), (24f, 172f, 8f) }) // знак базы: у въезда, перед насосной и перед бункером
                MeatFloor(root, "Floor_Sign", new Rect(x - size / 2f, z - size / 2f, size, size), up * 1.6f, sign);

            DressOilPools(environment);

            Material decals = GroundMaterialAsset(OilFolder + "M_OilDecals.mat", "GroundDecal.shader");
            decals.SetTexture("_BaseMap", GroundTexture(OilFolder + "OilDecals.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(decals);
            BuildDecalMeshes(environment, PlaceOilDecals(environment, root), OilFolder + "OilDecals.asset", decals);
        }

        /// <summary>Живое масло, огонь и кислота: вместо ровных кругов — блестящая лужа и тлеющая земля (OilSurface.shader).</summary>
        private static void DressOilPools(Transform environment)
        {
            Material Surface(string file, float shape, float radius)
            {
                string path = OilFolder + file;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(OilFolder + "OilSurface.shader"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
                material.SetTexture("_Shapes", OilShapeTexture());
                material.SetFloat("_Shape", shape);
                material.SetFloat("_Radius", radius);
                EditorUtility.SetDirty(material);
                return material;
            }
            Material tile = Surface("M_OilTile.mat", 0f, 0f), pondFire = Surface("M_OilPondFire.mat", 2f, 0f), spill = Surface("M_OilSpill.mat", 1f, 2f);
            Material pool = Surface("M_OilPool.mat", 1f, 2.8f), fire = Surface("M_OilFire.mat", 1f, 0f);

            string meshPath = OilFolder + "OilPools.asset";
            var meshes = AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToDictionary(m => m.name);
            // Гладь масла внутри самой лужи: появляется и сгорает вместе с ней. area — в метрах от центра лужи, pond — место клетки в пруду
            void Tile(Transform puddle, string name, Rect area, Vector2 pond, float y)
            {
                if (!meshes.TryGetValue(name, out Mesh mesh))
                {
                    mesh = new Mesh { name = name };
                    if (meshes.Count == 0)
                        AssetDatabase.CreateAsset(mesh, meshPath);
                    else
                        AssetDatabase.AddObjectToAsset(mesh, meshPath);
                    meshes[name] = mesh;
                }
                Vector2[] corners = { new Vector2(area.xMin, area.yMin), new Vector2(area.xMin, area.yMax), new Vector2(area.xMax, area.yMax), new Vector2(area.xMax, area.yMin) };
                mesh.Clear();
                mesh.SetVertices(corners.Select(c => new Vector3(c.x, 0f, c.y)).ToList());
                mesh.SetUVs(0, corners.Select(c => name.StartsWith("Pond") ? c + pond : Vector2.zero).ToList());
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);

                foreach (Transform old in puddle.Cast<Transform>().Where(t => t.name == "OilTile").ToList())
                    Object.DestroyImmediate(old.gameObject);
                var go = new GameObject("OilTile", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(puddle, false);
                go.transform.localPosition = new Vector3(0f, y, 0f);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = tile;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            void Hazard(MonoBehaviour zone, Material material)
            {
                var so = new SerializedObject(zone);
                so.FindProperty("hazardMaterial").objectReferenceValue = material;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (OilPuddle puddle in environment.GetComponentsInChildren<OilPuddle>(true))
            {
                Transform t = puddle.transform;
                var at = new Vector2(t.position.x, t.position.z);
                if (t.name.StartsWith("Sludge_")) // пруд 16 x 12 м из двенадцати клеток, крайние доходят до бортика
                {
                    Vector2 c = at - OilPonds.OrderBy(p => (p - at).sqrMagnitude).First();
                    Tile(t, $"Pond_{c.x:0}_{c.y:0}", Rect.MinMaxRect(c.x < -5f ? -2.6f : -2f, c.y < -3f ? -2.6f : -2f, c.x > 5f ? 2.6f : 2f, c.y > 3f ? 2.6f : 2f), c, 0.02f);
                    Hazard(puddle, pondFire);
                }
                else if (t.name.StartsWith("TroughFuel_")) // масло поднимается в лотке и переливается через край
                {
                    Vector3 size = JunkChild(t.parent, "Channel").lossyScale, middle = JunkChild(t.parent, "Channel").position - t.position;
                    bool alongX = size.x > size.z;
                    float half = Mathf.Max(size.x, size.z) * 0.5f, m = alongX ? middle.x : middle.z, a = Mathf.Max(-2f, m - half), b = Mathf.Min(2f, m + half);
                    Tile(t, $"Trough_{(alongX ? "X" : "Z")}_{a:0}_{b:0}", alongX ? Rect.MinMaxRect(a, -0.43f, b, 0.43f) : Rect.MinMaxRect(-0.43f, a, 0.43f, b), Vector2.zero, 0.055f);
                    Hazard(puddle, spill);
                }
                else
                    Hazard(puddle, pool);
            }
            foreach (MonoBehaviour zone in environment.GetComponentsInChildren<MonoBehaviour>(true).Where(z => z is PermanentFire || z is ExplosiveBarrel || z is AcidTank))
                Hazard(zone, fire);
            foreach (BossPyro boss in Object.FindObjectsByType<BossPyro>(FindObjectsInactive.Include)) // огненный след босса; в генераторе то же делает BuildBossPyro
                Hazard(boss, fire);
        }

        /// <summary>Очертания луж и наклон их краёв. Без сжатия: по сжатой картинке берег и облака в отражении идут лесенкой.</summary>
        private static Texture2D OilShapeTexture()
        {
            const string path = OilFolder + "OilShape.png";
            Texture2D texture = GroundTexture(path, false, TextureWrapMode.Repeat, 256);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return texture;
        }

        private static readonly Vector2[] OilPonds = { new Vector2(44f, 64f), new Vector2(80f, 70f), new Vector2(58f, 100f) };

        // Ячейки OilDecals.png: 0–1 лужи масла, 2 размазанное масло, 3 брызги, 4 бумаги, 5 болты и ржавчина, 6 битый бетон, 7 стекло, 8 сухая трава,
        // 9 следы в масле, 10 следы шин, 11 пепел с угольками, 12 решётка стока, 13 стрелка, 14 вода, 15 линия краской
        private static List<GroundDecal> PlaceOilDecals(Transform environment, Transform root)
        {
            var rng = new System.Random(6177);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length)
            {
                if (Mathf.Abs(x) < OilHalfWidth - 0.6f && Mathf.Abs(z) < OilHalfLength - 0.6f && OilPonds.All(p => Mathf.Abs(p.x - x) > 8.8f || Mathf.Abs(p.y - z) > 6.8f))
                    list.Add(new GroundDecal
                    {
                        Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle,
                        Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color,
                    });
            }
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float angle = -1f, float length = -1f, float shade = 1f)
                => Paint(list, x, z, size, cell, new Color(shade, shade, shade, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);
            void Pool(float x, float z, float size) => Add(under, x, z, size, rng.Next(2), 0.96f);
            var white = new Color(1f, 1f, 1f, 0.85f);
            var yellow = new Color(1f, 0.74f, 0.20f, 0.92f);
            void Line(float x0, float z0, float x1, float z1, Color color, float width = 1.3f, float dash = 0f)
            {
                float dx = x1 - x0, dz = z1 - z0, length = Mathf.Sqrt(dx * dx + dz * dz), step = dash > 0f ? dash : Mathf.Max(1.5f, length / Mathf.Max(1, Mathf.RoundToInt(length / 4f)));
                float angle = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                for (float s = step * 0.5f; s < length; s += dash > 0f ? dash * 2f : step)
                    Paint(under, x0 + dx * s / length, z0 + dz * s / length, width, 15, color, angle, step * 1.04f);
            }
            void Tyres(float size, params Vector2[] path) // следы колёс вдоль ломаной
            {
                for (int i = 1; i < path.Length; i++)
                {
                    Vector2 d = path[i] - path[i - 1];
                    int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / 4.5f));
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p = path[i - 1] + d * ((k + 0.5f) / n);
                        if (rng.NextDouble() < 0.8)
                            Add(under, p.x + R(-0.12f, 0.12f), p.y + R(-0.12f, 0.12f), size, 10, R(0.45f, 0.9f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f, d.magnitude / n);
                    }
                }
            }

            // Разметка: осевая главного проезда, полосы у эстакады, места во дворе, линии в депо и к бункеру
            Line(0f, -222f, 0f, -196f, white, 1.5f, 3f);
            Line(0f, -122f, 0f, 44f, white, 1.5f, 3f);
            foreach (float z in new[] { -207.6f, -200f - 1.1f, -200f + 1.1f, -192.4f })
                Line(16f, z, 88f, z, Mathf.Abs(z + 200f) < 2f ? yellow : white);
            for (float x = 28f; x < 77f; x += 12f)
                for (int i = -2; i <= 2; i++)
                    Paint(under, x + i * 0.7f, -200f, 1.1f, 15, yellow, 60f, 2.1f);
            for (float x = -18f; x <= 18.1f; x += 3.6f)
                if (Mathf.Abs(x) > 5f)
                    Line(x, -117f, x, -111.5f, white);
            Line(-18f, -117.2f, -7f, -117.2f, white);
            Line(7f, -117.2f, 18f, -117.2f, white);
            foreach (float x in new[] { 30f, 43f, 56f })
                foreach (float s in new[] { -2.6f, 2.6f })
                    Line(x + s, -118f, x + s, -90f, yellow);
            Line(26f, -90f, 60f, -90f, yellow);
            foreach (float s in new[] { -1.6f, 1.6f })
                Line(28f, 172f + s, 66f, 172f + s, yellow);
            foreach (var (x, z, a) in new[] { (3f, -214f, 90f), (3f, -181f, 90f), (-3f, -170f, 270f), (3f, -129f, 90f), (12f, -204.4f, 0f), (12f, -195.6f, 0f), (93f, -204.4f, 0f), (93f, -195.6f, 0f), (3f, -73f, 90f), (3f, 38f, 90f), (14f, 120f, 0f), (31f, 172f, 0f), (30f, -123f, 90f), (56f, -123f, 90f), (-30f, 121f, 90f) })
                Paint(under, x, z, 2.6f, 13, white, a, 4.2f);

            Vector2 V(float x, float z) => new Vector2(x, z);
            Tyres(2.7f, V(-1f, -223f), V(-2f, -196f), V(-1f, -178f), V(-1f, -128f), V(-1f, -72f), V(-1f, 44f), V(0f, 112f), V(18f, 121f), V(24f, 140f), V(24f, 168f));
            Tyres(3.1f, V(4f, -205f), V(24f, -204f), V(98f, -203.6f));
            Tyres(3.1f, V(6f, -194f), V(26f, -196f), V(98f, -196.4f));
            Tyres(3.1f, V(-4f, -200f), V(-34f, -201f), V(-52f, -192f), V(-60f, -178f), V(-60f, -128f), V(-52f, -123f), V(-8f, -122f));
            Tyres(3.1f, V(30f, -90f), V(30f, -120f), V(20f, -123.5f), V(4f, -121f));
            Tyres(3.1f, V(56f, -96f), V(56f, -121f), V(60f, -128f), V(60f, -176f));
            Tyres(2.7f, V(4f, -65f), V(53f, -64f), V(53f, 40f), V(4f, 41f));
            Tyres(2.7f, V(-4f, -65f), V(-53f, -64f), V(-53f, 40f), V(-50f, 56f), V(-38f, 64f));
            Tyres(2.7f, V(-24f, 121f), V(-86f, 121f), V(-87f, 212f));

            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Barrel"))
            {
                Vector3 p = t.position;
                if (rng.NextDouble() < 0.45) Pool(p.x + R(-0.7f, 0.7f), p.z - R(0.3f, 0.9f), R(1.3f, 2.2f));
                if (rng.NextDouble() < 0.4) Add(over, p.x + R(-1f, 1f), p.z - R(0.4f, 1.2f), R(1.1f, 1.7f), 3, 0.9f);
            }
            foreach (Transform t in root)
            {
                Vector3 p = t.position;
                string n = t.name;
                Vector3 front = t.forward; // лицо модели
                bool Is(string id) => n.StartsWith(id);
                if (Is("Tanker_Burnt"))
                {
                    for (int i = 0; i < 9; i++) Add(over, p.x + R(-6f, 6f), p.z + R(-4f, 4f), R(1.8f, 3.2f), i % 3 == 0 ? 5 : 11);
                }
                else if (Is("Tanker_"))
                {
                    Vector3 a = t.rotation * Vector3.forward;
                    for (int i = 0; i < 3; i++) { float s = R(-4f, 4f); Pool(p.x + a.x * s + R(-1.4f, 1.4f), p.z + a.z * s - R(0.8f, 1.8f), R(1.4f, 2.8f)); }
                    Add(over, p.x + R(-2f, 2f), p.z - R(1.5f, 2.6f), 1.8f, 3, 0.9f);
                }
                else if (Is("LoadArm"))
                {
                    Pool(p.x + R(-1f, 1f), p.z - R(1.6f, 2.8f), R(2f, 3f));
                    Pool(p.x + R(-1f, 1f), p.z + R(1.8f, 3f), R(1.4f, 2.4f));
                    Add(over, p.x + R(-1.6f, 1.6f), p.z - R(1.4f, 2.6f), R(1.6f, 2.4f), 3, 0.95f);
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-2f, 2f), p.z - R(2.4f, 4f), 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                }
                else if (Is("WagFrame"))
                {
                    for (int i = 0; i < 2; i++) Pool(p.x + R(-4f, 4f), p.z - R(1.7f, 2.3f), R(0.9f, 1.9f));
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-4f, 4f), p.z - R(1.8f, 2.6f), R(1.4f, 2.2f), 3, 0.95f);
                    if (rng.NextDouble() < 0.4) Add(over, p.x + R(-4f, 4f), p.z - R(2f, 3f), R(1.2f, 1.7f), 5);
                }
                else if (Is("Boxcar_"))
                {
                    if (rng.NextDouble() < 0.8) Add(over, p.x + R(-4f, 4f), p.z - R(1.9f, 3f), R(1.5f, 2.4f), rng.Next(3) == 0 ? 5 : 8);
                    if (rng.NextDouble() < 0.4) Add(over, p.x + R(-4f, 4f), p.z - R(2f, 3f), R(1.2f, 1.7f), 4);
                }
                else if (Is("Tank_"))
                {
                    bool burnt = Is("Tank_C");
                    foreach (float angle in new[] { 194f, 262f, 290f, R(200f, 280f) })
                    {
                        float a = angle * Mathf.Deg2Rad, r = R(8.2f, 9.6f);
                        if (rng.NextDouble() < 0.8) Pool(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r, R(1.5f, 3.2f));
                    }
                    for (int i = 0; i < (burnt ? 9 : 3); i++)
                    {
                        float a = R(170f, 320f) * Mathf.Deg2Rad, r = R(8f, 10.6f);
                        Add(over, p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r, R(1.4f, 2.6f), burnt && i % 3 > 0 ? 11 : 5);
                    }
                }
                else if (Is("PipeValve") || Is("MainValve") || Is("TroughValve") || Is("Pump") && !Is("PumpHouse") || Is("Manifold"))
                {
                    float w = Is("Manifold") ? 4f : 0.8f;
                    for (int i = 0; i < (Is("Manifold") ? 3 : 1); i++) Pool(p.x + R(-w, w), p.z - R(0.9f, 1.6f), R(1.3f, 2.4f));
                    Add(over, p.x + R(-w, w), p.z - R(1f, 1.9f), R(1.2f, 1.8f), 3, 0.95f);
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-w, w), p.z - R(1f, 2f), R(1.1f, 1.6f), 5);
                    if (rng.NextDouble() < 0.5) Add(over, p.x + R(-w, w), p.z - R(1.6f, 3f), 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                }
                else if (Is("BrokenPipe"))
                {
                    Add(under, p.x + R(-1f, 1f), p.z - R(0.6f, 1.4f), R(1.6f, 2.4f), 2, 0.95f, R(0f, 360f), R(3.6f, 5f));
                    for (int i = 0; i < 4; i++) Add(over, p.x + R(-3.4f, 3.4f), p.z + R(-3.4f, 3.4f), R(1.4f, 2.6f), i % 2 == 0 ? 11 : 5);
                }
                else if (Is("Debris_") || Is("Flare"))
                {
                    for (int i = 0; i < 6; i++) Add(over, p.x + R(-3.4f, 3.4f), p.z + R(-3f, 2.4f), R(1.3f, 2.4f), i % 2 == 0 ? 11 : 5);
                }
                else if (Is("Desk"))
                {
                    for (int i = 0; i < 3; i++) Add(over, p.x + R(-2.2f, 2.2f), p.z - R(1f, 2.6f), R(1.2f, 1.9f), rng.NextDouble() < 0.8 ? 4 : 7);
                }
                else if (Is("Cabinet"))
                {
                    if (rng.NextDouble() < 0.7) Add(over, p.x - R(0.9f, 1.8f), p.z + R(-1.4f, 1.4f), R(1.2f, 1.8f), rng.NextDouble() < 0.7 ? 4 : 7);
                }
                else if (Is("AdmE_") || Is("BarE_") || Is("FGar_"))
                {
                    if (rng.NextDouble() < 0.4) Add(over, p.x + front.x * R(0.9f, 1.8f) + R(-0.8f, 0.8f), p.z + front.z * R(0.9f, 1.8f) + R(-0.8f, 0.8f), R(1.2f, 2f), rng.Next(2) == 0 ? 7 : 6);
                }
                else if (Is("AdmI_") || Is("FGarI_"))
                {
                    if (rng.NextDouble() < 0.4) Add(over, p.x + front.x * R(0.9f, 1.8f) + R(-0.8f, 0.8f), p.z + front.z * R(0.9f, 1.8f) + R(-0.8f, 0.8f), R(1.2f, 2f), 6);
                }
                else if (Is("Bunk") && n.Length < 14 && !Is("BunkE") && !Is("BunkI") && !Is("BunkP") && !Is("BunkG"))
                {
                    if (Is("BunkBlock"))
                        for (int i = 0; i < 3; i++) Add(over, p.x + R(-3.4f, 3.4f), p.z - R(0.9f, 2f), R(1.3f, 2.1f), i == 0 ? 5 : 6);
                    else if (rng.NextDouble() < 0.7) Add(over, p.x + R(-1f, 1f), p.z + R(-1f, 1.6f), 1.5f, 4);
                }
                else if (Is("BunkE_") || Is("BunkGate") || Is("Arena_A") || Is("Arena_B"))
                {
                    if (rng.NextDouble() < 0.3) Add(over, p.x + front.x * R(0.9f, 1.6f) + R(-1f, 1f), p.z + front.z * R(0.9f, 1.6f) + R(-1f, 1f), R(1.3f, 2.1f), rng.Next(3) == 0 ? 5 : 6);
                }
                else if (Is("HoseRack") || Is("FireTruck"))
                {
                    Vector3 a = t.rotation * Vector3.forward;
                    for (int i = 0; i < 3; i++) { float s = R(-3f, 3f); Add(under, p.x + (Is("Hose") ? s : a.x * s - R(1.2f, 2f)), p.z + (Is("Hose") ? -R(1f, 2.2f) : a.z * s), R(1.8f, 3f), 14, 0.8f); }
                    Pool(p.x + R(-0.8f, 0.8f), p.z + R(-2f, 2f), R(1.4f, 2.2f));
                    Add(over, p.x + R(-2f, 2f), p.z - R(1.2f, 2.4f), 1.4f, 5);
                }
                else if (Is("PumpHouse") || Is("DrillTower") || Is("Booth"))
                {
                    float w = Is("PumpHouse") ? 5f : 2f, z = Is("PumpHouse") ? 5.4f : 3.4f;
                    for (int i = 0; i < 5; i++) Add(over, p.x + R(-w, w), p.z - z - R(0f, 1.4f), R(1.3f, 2f), new[] { 6, 7, 4, 5, 6 }[i]);
                }
                else if (Is("Rim_"))
                {
                    if (rng.NextDouble() < 0.28) Pool(p.x + R(-1.6f, 1.6f), p.z + R(-1.6f, 1.6f), R(1.2f, 2.6f));
                    if (rng.NextDouble() < 0.16) Add(over, p.x + R(-1.5f, 1.5f), p.z + R(-1.5f, 1.5f), 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                }
                else if (Is("Fence_C") || Is("Div_C") || Is("Dike_B"))
                {
                    if (rng.NextDouble() < 0.6) Add(over, p.x + front.x * R(0.8f, 1.4f) + R(-0.8f, 0.8f), p.z + front.z * R(0.8f, 1.4f) + R(-0.8f, 0.8f), R(1.4f, 2.2f), 6);
                }
                else if (Is("Track") && Mathf.Abs(p.x) < 100f && rng.NextDouble() < 0.5)
                    Add(over, p.x + R(-4f, 4f), p.z + (rng.Next(2) * 2 - 1) * R(2.2f, 3.4f), R(1.6f, 2.6f), rng.NextDouble() < 0.65 ? 8 : 5, 0.95f);
            }
            foreach (Transform car in JunkChild(environment, "Yard"))
                if (car.name.StartsWith("Car_"))
                    Pool(car.position.x + R(-0.8f, 0.8f), car.position.z - R(0.6f, 1.4f), R(1.3f, 2.2f));
            for (int i = 1; i <= 3; i++) // едкая зелень у баков с кислотой
            {
                Vector3 p = JunkChild(environment, "PumpStation/AcidTank_" + i).position;
                Paint(under, p.x + R(0.6f, 1.2f), p.z - R(2.1f, 2.7f), R(2f, 2.8f), 14, new Color(0.55f, 1f, 0.20f, 0.95f), R(0f, 360f), R(2f, 2.8f));
            }

            // Стоки вдоль проездов, вокруг огней пепел, на пепелище гарь
            foreach (var (x, z) in new[] { (8f, -186f), (8f, -210f), (-12f, -204f), (22f, -190f), (84f, -190f), (-6f, -112f), (6f, -88f), (43f, -104f), (43f, -112f), (-7f, -40f), (7f, -8f), (-7f, 24f), (-48f, 150f), (-12f, 176f), (-40f, 188f), (60f, 172f), (84f, 178f), (70f, 140f) })
                Add(under, x, z, 1.4f, 12, 1f, 0f);
            foreach (PermanentFire fire in environment.GetComponentsInChildren<PermanentFire>(true))
                for (int i = 0; i < 6; i++)
                {
                    float a = R(0f, 6.283f), r = R(2.4f, 4.6f);
                    Add(over, fire.transform.position.x + Mathf.Cos(a) * r, fire.transform.position.z + Mathf.Sin(a) * r, R(1.8f, 3.4f), 11);
                }
            for (int i = 0; i < 46; i++)
                Add(over, R(-102f, -24f), R(49f, 113f), R(1.6f, 3.6f), rng.NextDouble() < 0.7 ? 11 : 5, 0.95f);

            // Редкая россыпь: внутри бумага, стекло, бетон; снаружи масло, вода, сухая трава, железки
            for (float x = -OilHalfWidth + 4f; x < OilHalfWidth; x += 8f)
                for (float z = -OilHalfLength + 4f; z < OilHalfLength; z += 8f)
                {
                    float px = x + R(-3.6f, 3.6f), pz = z + R(-3.6f, 3.6f);
                    double kind = rng.NextDouble();
                    int room = System.Array.FindIndex(OilIndoor, r => r.Contains(new Vector2(px, pz)));
                    if (room >= 0)
                    {
                        if (kind < 0.20) Add(over, px, pz, R(1.2f, 1.8f), room < 3 ? 4 : 5);
                        else if (kind < 0.36) Add(over, px, pz, R(1.2f, 2f), 6);
                        else if (kind < 0.44) Add(over, px, pz, R(1.2f, 1.8f), 7);
                        else if (kind < 0.54 && room > 2) Pool(px, pz, R(1.2f, 2.4f));
                    }
                    else if (kind < 0.13) Pool(px, pz, R(1.2f, 2.8f));
                    else if (kind < 0.22) Add(under, px, pz, R(2.2f, 4f), 14, 0.8f);
                    else if (kind < 0.36) Add(over, px, pz, R(1.8f, 2.8f), 8, 0.95f);
                    else if (kind < 0.44) Add(over, px, pz, R(1.2f, 1.9f), 5);
                    else if (kind < 0.51) Add(over, px, pz, R(1.3f, 2.2f), 6);
                    else if (kind < 0.56) Add(over, px, pz, R(1.4f, 2.2f), 3, 0.9f);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Свет, трава, окрестности ----------

        private static void DressOilLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = OilLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.86f, 0.66f); // солнце сквозь дым пожара
            BuildJunkContact(environment, look, OilFolder + "OilContact.asset");
            BuildOilSurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceOilPlants(environment));
        }

        private static VolumeProfile OilLookProfile()
        {
            string path = OilFolder + "OilDepotLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.60f);
                color.saturation.Override(8f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.92f, 0.98f, 1.10f, 0f));
                tones.highlights.Override(new Vector4(1.04f, 1.0f, 0.93f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За оградой игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildOilSurroundings(Transform root)
        {
            var rng = new System.Random(6120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var big = new List<Vector3>(); // x, z, радиус: здесь не ставим деревья
            void Far(string id, float x, float z, float radius) { Oil(root, id, new Vector3(x, 0f, z), Vector3.back); big.Add(new Vector3(x, z, radius)); }
            Far("Tank_B", 118f, -84f, 9f);
            Far("Tank_A", 118f, -58f, 9f);
            Far("Tank_B", 118f, 24f, 9f);
            Far("Tank_C", 118f, 52f, 9f);
            Far("Tank_A", 118f, 150f, 9f);
            Far("Tank_B", -76f, 239f, 9f);
            Far("Tank_A", -48f, 239f, 9f);
            Far("Tank_B", 66f, 239f, 9f);
            Meat(root, "Chimney", new Vector3(113f, 0f, 104f), Vector3.back);
            big.Add(new Vector3(113f, 104f, 6f));
            Meat(root, "WaterTower", new Vector3(20f, 0f, 236f), Vector3.back);
            big.Add(new Vector3(20f, 236f, 6f));
            foreach (float z in new[] { -31f, 4f }) // трубы парка уходят за ограду
                foreach (float x in new[] { -127.5f, -118.5f, -109.5f, 109.5f, 118.5f, 127.5f })
                    if (x < 0f || z > 0f || x < 111f)
                        Oil(root, "RackPipe", new Vector3(x, 0f, z), Vector3.back);
            string[] trees = { "Tree_A", "Tree_B", "Tree_C", "Tree_B" };
            void Tree(float x, float z)
            {
                if (big.All(b => (b.x - x) * (b.x - x) + (b.y - z) * (b.y - z) > b.z * b.z) && OilTracks.All(t => Mathf.Abs(t - z) > 3f))
                    FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.85f, 1.2f));
            }
            for (float z = -OilHalfLength; z < OilHalfLength + 6f; z += R(7f, 16f))
                Tree(OilHalfWidth + R(5f, 13f), z);
            for (float x = -OilHalfWidth; x < OilHalfWidth + 6f; x += R(7f, 16f))
                Tree(x, OilHalfLength + R(5f, 13f));
            for (float s = -OilHalfLength; s < OilHalfLength; s += R(5f, 12f))
                foreach (float side in new[] { -1f, 1f })
                    if (OilTracks.All(t => Mathf.Abs(t - s) > 3f))
                        FarmModel(root, "Bush", side * (OilHalfWidth + R(1.8f, 8f)), s, R(0f, 360f), R(0.6f, 1.05f));
            for (float s = -OilHalfWidth; s < OilHalfWidth; s += R(5f, 12f))
                foreach (float side in new[] { -1f, 1f })
                    if (side > 0f || Mathf.Abs(s) > 9f)
                        FarmModel(root, "Bush", s, side * (OilHalfLength + R(1.8f, 8f)), R(0f, 360f), R(0.6f, 1.05f));
        }

        // Трава больше сухая: у стен, оград и валов, между путями, на пустырях; на гари, у прудов и на дорогах её почти нет
        private static Vector4[] PlaceOilPlants(Transform environment)
        {
            var rng = new System.Random(20264);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            Rect[] indoor = OilIndoor.Select(r => new Rect(r.x - 0.3f, r.y - 0.3f, r.width + 0.6f, r.height + 0.6f)).ToArray();
            Rect burnt = Rect.MinMaxRect(-104f, 47f, -22f, 115f);
            Rect[] ponds = new[] { new Vector2(44f, 64f), new Vector2(80f, 70f), new Vector2(58f, 100f) }.Select(p => new Rect(p.x - 9.6f, p.y - 7.6f, 19.2f, 15.2f)).ToArray();
            Rect[] roads =
            {
                Rect.MinMaxRect(-5f, -260f, 5f, 120f), Rect.MinMaxRect(-104f, -68f, 104f, -61f), Rect.MinMaxRect(-104f, 36f, 104f, 45f), Rect.MinMaxRect(-104f, 117f, 104f, 123f), Rect.MinMaxRect(6f, 123f, 42f, 224f),
                Rect.MinMaxRect(-20f, -119f, 20f, -78f), Rect.MinMaxRect(10f, -208f, 96f, -192f), Rect.MinMaxRect(-64f, -176f, -56f, -120f), Rect.MinMaxRect(56f, -176f, 64f, -120f),
            };
            void Plant(float x, float z, float size, int kind)
            {
                var at = new Vector2(x, z);
                bool outside = Mathf.Abs(x) > OilHalfWidth || Mathf.Abs(z) > OilHalfLength;
                if (Mathf.Abs(x) < 6f && z < -OilHalfLength) return;
                if (OilTracks.Any(t => Mathf.Abs(t - z) < 1.5f) && rng.NextDouble() < 0.8) return;
                if (!outside && (indoor.Any(r => r.Contains(at)) || ponds.Any(r => r.Contains(at)))) return;
                if (!outside && burnt.Contains(at) && rng.NextDouble() < 0.85) return;
                if (roads.Any(r => r.Contains(at)) && rng.NextDouble() < 0.85) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread, double dry = 0.78)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.6f, 1.3f), rng.NextDouble() < dry ? 0 : 1);
            }
            foreach (Collider c in environment.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != "Ground" && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float s = R(0f, 5f); s < edge; s += R(3.5f, 12f))
                {
                    bool alongX = rng.NextDouble() < half.x / (half.x + half.z);
                    float side = rng.Next(2) * 2 - 1, off = R(0.12f, 0.45f);
                    if (alongX) Tuft(centre.x + R(-half.x, half.x), centre.z + side * (half.z + off), rng.Next(1, 4), 0.3f);
                    else Tuft(centre.x + side * (half.x + off), centre.z + R(-half.z, half.z), rng.Next(1, 4), 0.3f);
                }
            }
            for (float x = -MeatGroundX / 2f + 6f; x < MeatGroundX / 2f; x += 7f)
                for (float z = -MeatGroundZ / 2f + 6f; z < MeatGroundZ / 2f; z += 7f)
                {
                    bool outside = Mathf.Abs(x) > OilHalfWidth || Mathf.Abs(z) > OilHalfLength;
                    double kind = rng.NextDouble();
                    if (kind > (outside ? 0.95 : 0.42)) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.05) Plant(px, pz, R(0.4f, 0.75f), 2);
                    Tuft(px, pz, rng.Next(3, outside ? 11 : 7), 1.1f);
                }
            return plants.ToArray();
        }
    }
}
