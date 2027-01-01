using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Земля Промышленного района: асфальт дорог, бетон дворов, полы цехов, вид и коробки ядовитых луж, наклейки, свет, трава, окрестности.
    /// Карту смешивания IndSplat.png генератор рисует сам по расстановке (дороги, пятна у машин и печей), поэтому она всегда с ней совпадает.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string IndFolder = PropsFolder + "Industrial/", IndSplatPath = IndFolder + "IndSplat.png";
        private static readonly Rect IndSplatArea = Rect.MinMaxRect(-180f, -280f, 180f, 280f);

        // Бетонные дворы: пол другой, но дождь тут идёт (поэтому не «Floor_…»)
        private static readonly Rect[] IndSlabs =
        {
            Rect.MinMaxRect(-82f, -232f, 82f, -197.6f), Rect.MinMaxRect(92f, -180f, 136f, -134f), Rect.MinMaxRect(8f, -106f, 74f, -56f), Rect.MinMaxRect(82f, -106f, 148f, -54f),
            Rect.MinMaxRect(58f, -40f, 148f, 36f), Rect.MinMaxRect(-134f, -106f, -66f, -56f), Rect.MinMaxRect(-124f, 104f, -90f, 146f),
        };

        /// <summary>Материал пола; street — земля с асфальтом под открытым небом, иначе цех.</summary>
        private static Material IndFloor(string file, string first, string second, bool street) =>
            SplatFloor(IndSplatPath, IndSplatArea, file, first, second, street);

        /// <summary>Материал земли с картой смешивания splat (лежит в папке локации, рисует её <see cref="PaintSplat"/>).</summary>
        private static Material SplatFloor(string splat, Rect area, string file, string first, string second, bool street)
        {
            string folder = splat.Substring(0, splat.LastIndexOf('/') + 1);
            if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/')))
                AssetDatabase.CreateFolder(PropsFolder.TrimEnd('/'), folder.Substring(PropsFolder.Length).TrimEnd('/'));
            if (!File.Exists(splat))
            {
                var empty = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                File.WriteAllBytes(splat, empty.EncodeToPNG());
                Object.DestroyImmediate(empty);
                AssetDatabase.ImportAsset(splat);
            }
            string At(string texture) => texture.Contains("/") ? PropsFolder + texture : texture;
            Material material = GroundMaterialAsset(folder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(At(first), true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(At(second), true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(area.xMin, area.yMin, area.width, area.height));
            material.SetVector("_Tile", street ? new Vector4(10f, 11f, 0f, 0f) : new Vector4(11f, 9f, 0f, 0f));
            material.SetColor("_Tint", street ? new Color(0.92f, 0.89f, 0.86f) : new Color(0.84f, 0.82f, 0.79f));
            material.SetColor("_Mud", street ? new Color(0.62f, 0.57f, 0.51f) : new Color(0.62f, 0.58f, 0.52f));
            material.SetColor("_Oil", new Color(0.115f, 0.100f, 0.090f));
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, 0.24f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressIndustrialGround(WorksSite s)
        {
            Transform environment = s.Environment, root = s.Root;
            HideJunkBox(JunkChild(environment, "Ground"));
            Material street = IndFloor("M_IndStreet.mat", "Earth.png", "MeatPlant/Asphalt2.png", true), slab = IndFloor("M_IndSlab.mat", "Earth.png", "OilDepot/Slab.png", true);
            slab.SetVector("_Tile", new Vector4(10f, 12f, 0f, 0f));
            PaintIndustrialSplat(s);
            MeatFloor(root, "Street", Rect.MinMaxRect(-IndHalfWidth, -IndHalfLength, IndHalfWidth, IndHalfLength), 0f, street);
            for (int i = 0; i < IndSlabs.Length; i++)
                MeatFloor(root, "Slab_" + (i + 1), IndSlabs[i], 0.005f, slab);

            Material decals = GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader");
            BuildDecalMeshes(environment, InsideMap(PlaceIndustrialDecals(s), IndHalfWidth, IndHalfLength), IndFolder + "IndDecals.asset", decals);
            DressJunkStashCrates(environment);

            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = IndLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.87f, 0.70f); // солнце сквозь заводскую гарь
            BuildJunkContact(environment, look, IndFolder + "IndContact.asset");
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceIndustrialPlants(s));
            DressJunkWind(environment);
            var wind = new SerializedObject(environment.Find("Wind").GetComponent<WindDrift>());
            wind.FindProperty("halfArea").vector2Value = new Vector2(IndHalfWidth - 1f, IndHalfLength - 1f);
            wind.ApplyModifiedPropertiesWithoutUndo();
            DressIndustrialOutskirts(environment);
        }

        private static VolumeProfile IndLookProfile() => RegionLookProfile(IndFolder + "IndustrialLook.asset");

        private static VolumeProfile RegionLookProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.60f);
                color.saturation.Override(5f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.94f, 0.98f, 1.06f, 0f));
                tones.highlights.Override(new Vector4(1.04f, 1.0f, 0.93f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ---------- Карта смешивания ----------

        private static void PaintIndustrialSplat(WorksSite s)
        {
            List<Rect> roads = IndRoads();
            foreach (float x in new[] { -140f, 140f }) // объезды вдоль боковых оград
                roads.Add(Rect.MinMaxRect(x - 3.4f, -205f, x + 3.4f, -40f));
            foreach (float x in new[] { -126f, 126f })
                roads.Add(Rect.MinMaxRect(x - 3.4f, 36f, x + 3.4f, 172f));
            Color Rails(float x, float z, float rough, Color c)
            {
                float rail = IndTracks.Min(t => Mathf.Abs(z - t)); // под шпалами щебень в мазуте
                if (rail < 2.4f)
                {
                    c.g *= Mathf.InverseLerp(1.5f, 2.4f, rail);
                    c.b = Mathf.Max(c.b, 0.42f + rough * 0.5f);
                }
                return c;
            }
            PaintSplat(s, IndSplatPath, IndSplatArea, 1024, 2048, IndRooms, roads, IndSlabs, Rails);
        }

        /// <summary>
        /// Рисует карту смешивания по расстановке: r — грязь, g — второе покрытие, b — мазут, a — яркость. outdoors — правка точки под
        /// открытым небом (x, z, шум, цвет), пусто — не нужна.
        /// </summary>
        private static void PaintSplat(WorksSite s, string path, Rect area, int width, int height, Rect[] rooms, List<Rect> roads, Rect[] slabs,
            System.Func<float, float, float, Color, Color> outdoors)
        {
            var pixels = new Color[width * height];
            float Noise(float x, float z, float scale, float shift) => Mathf.PerlinNoise(x * scale + shift, z * scale + shift * 1.7f);
            float Inside(Rect r, float x, float z) => Mathf.Min(Mathf.Min(x - r.xMin, r.xMax - x), Mathf.Min(z - r.yMin, r.yMax - z));
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    float x = area.xMin + (i + 0.5f) / width * area.width, z = area.yMin + (j + 0.5f) / height * area.height;
                    float rough = Noise(x, z, 0.45f, 300f) - 0.5f, wide = Noise(x, z, 0.07f, 510f), fine = Noise(x, z, 1.1f, 700f) - 0.5f;
                    var c = new Color(Mathf.Clamp01(Noise(x, z, 0.11f, 820f) * 1.5f - 0.55f), 0f, 0f, Mathf.Clamp01(0.47f + (Noise(x, z, 0.045f, 130f) - 0.5f) * 1.1f + (wide - 0.5f) * 0.5f));
                    int room = System.Array.FindIndex(rooms, r => Inside(r, x, z) > -0.3f);
                    if (room >= 0) // цех: плитка или плиты лежат кусками, вдоль стен грязь
                    {
                        float edge = Inside(rooms[room], x, z);
                        c.g = Mathf.Clamp01(0.5f + (wide - 0.42f) * 3f + rough * 0.8f);
                        c.r = Mathf.Clamp01(Mathf.Clamp01(1f - edge / 3f) * 0.7f + Mathf.Max(0f, Noise(x, z, 0.16f, 60f) - 0.62f) * 2.6f + fine * 0.3f);
                        c.b = Mathf.Clamp01((Noise(x, z, 0.21f, 40f) - 0.70f) * 3f);
                    }
                    else
                    {
                        float road = roads.Max(r => Inside(r, x, z)) + rough * 2.2f, slab = (slabs.Length > 0 ? slabs.Max(r => Inside(r, x, z)) : -99f) + rough * 1.8f;
                        float worn = Mathf.Clamp01((Noise(x, z, 0.13f, 910f) - 0.70f) * 4.5f); // дыры в старом асфальте
                        c.g = Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(-0.6f, 0.6f, road), Mathf.InverseLerp(-0.8f, 0.8f, slab)) - worn);
                        c.r = Mathf.Max(c.r * (1f - c.g * 0.75f), Mathf.InverseLerp(2.4f, 0.3f, Mathf.Abs(road)) * 0.65f);
                        c.b = Mathf.Clamp01((Noise(x, z, 0.19f, 440f) - 0.76f) * 3f);
                        if (outdoors != null)
                            c = outdoors(x, z, rough, c);
                    }
                    pixels[j * width + i] = c;
                }

            void Stain(float x, float z, float radius, int channel, float strength)
            {
                int i0 = Mathf.Max(0, (int)((x - radius - area.xMin) / area.width * width)), i1 = Mathf.Min(width - 1, (int)((x + radius - area.xMin) / area.width * width));
                int j0 = Mathf.Max(0, (int)((z - radius - area.yMin) / area.height * height)), j1 = Mathf.Min(height - 1, (int)((z + radius - area.yMin) / area.height * height));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float px = area.xMin + (i + 0.5f) / width * area.width, pz = area.yMin + (j + 0.5f) / height * area.height;
                        float far = Mathf.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z)) / radius + (Noise(px, pz, 0.7f, 220f) - 0.5f) * 0.7f;
                        float value = strength * Mathf.Clamp01((1f - far) * 1.8f);
                        Color c = pixels[j * width + i];
                        c[channel] = Mathf.Max(c[channel], value);
                        pixels[j * width + i] = c;
                    }
            }
            foreach (var (id, r) in s.Taken)
            {
                float reach = Mathf.Max(r.width, r.height) * 0.5f, x = r.center.x, z = r.yMin;
                if (id == Wk + "Furnace" || id == "MeatPlant/Boiler") Stain(x, z - 1f, reach + 2.4f, 2, 0.95f);
                else if (id == "Quarry/FireDrum" || id == "JunkOffice/Campfire") Stain(x, r.center.y, 2.6f, 2, 0.95f);
                else if (id == Wk + "Press" || id == Wk + "Lathe" || id == Wk + "Mill" || id == Wk + "Trafo") Stain(x, z - 0.4f, reach + 0.9f, 2, 0.72f);
                else if (id.Contains("Truck") || id.Contains("Tanker") || id.Contains("Excavator") || id.Contains("Bulldozer") || id.Contains("SalvageCars")) Stain(x - 0.6f, r.center.y - r.height * 0.2f, reach * 0.8f, 2, 0.75f);
                else if (id == Wk + "Slag" || id.StartsWith("Quarry/Gravel")) Stain(x, r.center.y, reach + 1.6f, 0, 0.85f);
                else if (id == Wk + "Molds" || id == Wk + "Ladle") Stain(x, r.center.y, reach + 1.3f, 2, 0.70f);
            }
            var splat = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            splat.SetPixels(pixels);
            File.WriteAllBytes(path, splat.EncodeToPNG());
            Object.DestroyImmediate(splat);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        // ---------- Ядовитые лужи ----------

        private static void DressToxicPuddles(WorksSite s, string meshes = IndFolder + "IndPuddles.asset")
        {
            Material toxic = AcidSurface(IndFolder + "M_ToxicPuddle.mat", 2f, 0.34f); // жёлто-зелёная, гуще и темнее кислоты
            toxic.SetColor("_Deep", new Color(0.075f, 0.105f, 0.016f));
            toxic.SetColor("_Body", new Color(0.235f, 0.300f, 0.030f));
            toxic.SetColor("_Bright", new Color(0.520f, 0.590f, 0.075f));
            toxic.SetColor("_Froth", new Color(0.800f, 0.780f, 0.360f));
            toxic.SetFloat("_Glow", 0.30f);
            EditorUtility.SetDirty(toxic);

            string path = meshes;
            var saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
            foreach (ToxicPuddle puddle in s.Puddles)
            {
                if (!saved.TryGetValue(puddle.name, out Mesh mesh))
                {
                    mesh = new Mesh { name = puddle.name };
                    if (saved.Count == 0)
                        AssetDatabase.CreateAsset(mesh, path);
                    else
                        AssetDatabase.AddObjectToAsset(mesh, path);
                    saved[puddle.name] = mesh;
                }
                const float cell = 0.4f, skirt = 0.9f; // мокрая кайма за краем
                Rect area = puddle.Area;
                area = Rect.MinMaxRect(area.xMin - skirt, area.yMin - skirt, area.xMax + skirt, area.yMax + skirt);
                int nx = Mathf.CeilToInt(area.width / cell), nz = Mathf.CeilToInt(area.height / cell);
                var index = new int[(nx + 1) * (nz + 1)];
                var points = new List<Vector3>();
                var slope = new List<Vector2>();
                var depth = new List<Vector2>();
                var triangles = new List<int>();
                float At(int i, int j) => puddle.Depth(area.xMin + i * cell, area.yMin + j * cell);
                int Vertex(int i, int j)
                {
                    int key = j * (nx + 1) + i;
                    if (index[key] > 0)
                        return index[key] - 1;
                    float x = area.xMin + i * cell, z = area.yMin + j * cell;
                    points.Add(new Vector3(x, 0f, z));
                    slope.Add(new Vector2(puddle.Depth(x + 0.1f, z) - puddle.Depth(x - 0.1f, z), puddle.Depth(x, z + 0.1f) - puddle.Depth(x, z - 0.1f)) * 5f);
                    depth.Add(new Vector2(puddle.Depth(x, z), 0f));
                    index[key] = points.Count;
                    return points.Count - 1;
                }
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                        if (Mathf.Max(At(i, j), At(i + 1, j), At(i, j + 1), At(i + 1, j + 1)) > -skirt)
                            triangles.AddRange(new[] { Vertex(i, j), Vertex(i, j + 1), Vertex(i + 1, j + 1), Vertex(i, j), Vertex(i + 1, j + 1), Vertex(i + 1, j) });
                mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetUVs(0, slope);
                mesh.SetUVs(1, depth);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                var sheet = new GameObject("Sheet" + JunkModelSuffix, typeof(MeshFilter), typeof(MeshRenderer));
                sheet.transform.SetParent(puddle.transform, false);
                sheet.transform.localPosition = Vector3.up * 0.03f;
                sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
                sheet.GetComponent<MeshRenderer>().sharedMaterial = toxic;
                sheet.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                sheet.isStatic = true;

                // Обход для врагов: плоские полосы по форме пятна. Сквозь них герой ходит, ноги не цепляются
                puddle.gameObject.AddComponent<NavMeshNoWalk>();
                for (float z = puddle.Area.yMin; z < puddle.Area.yMax; z += 1f)
                {
                    float from = float.MaxValue, to = float.MinValue;
                    for (float x = puddle.Area.xMin; x <= puddle.Area.xMax; x += 0.2f)
                        if (puddle.Depth(x, z + 0.5f) > -0.1f)
                        {
                            from = Mathf.Min(from, x);
                            to = Mathf.Max(to, x);
                        }
                    if (to - from < 0.4f)
                        continue;
                    var strip = new GameObject("Strip", typeof(BoxCollider));
                    strip.transform.SetParent(puddle.transform, false);
                    strip.transform.localPosition = new Vector3((from + to) * 0.5f, 0.02f, z + 0.5f);
                    strip.GetComponent<BoxCollider>().size = new Vector3(to - from, 0.05f, 1f);
                    strip.isStatic = true;
                }

                Vector3 at = puddle.transform.position;
                foreach (Vector3 blob in puddle.Blobs.Where((b, i) => i == 0 || b.y > 3f)) // дымка и пузыри: на большой пруд — несколько
                {
                    GameObject haze = s.Air("FX_WorksHaze", at.x + blob.x, 0.1f, at.z + blob.z, blob != puddle.Blobs[0]);
                    foreach (ParticleSystem ps in haze.GetComponentsInChildren<ParticleSystem>())
                    {
                        var shape = ps.shape;
                        shape.radius = blob.y * 0.75f;
                        if (blob.y > 3f)
                        {
                            var emission = ps.emission;
                            emission.rateOverTimeMultiplier *= Mathf.Min(blob.y / 2.4f, 2.6f);
                        }
                    }
                }
            }
        }

        // ---------- Наклейки ----------

        // Ячейки TDecals.png: 0–1 грязная вода, 2 размазанный ил, 3 капли кислоты, 4 бумаги, 5 болты и ржавчина, 6 битый бетон, 7 стекло, 8 сухая трава,
        // 9 следы сапог, 10 следы шин, 11 слизь, 12 решётка стока, 13 стрелка, 14 вода, 15 линия краской
        private static List<GroundDecal> PlaceIndustrialDecals(WorksSite s)
        {
            var rng = new System.Random(8177);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length) =>
                list.Add(new GroundDecal { Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle, Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color });
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 0.95f, float angle = -1f, float length = -1f) =>
                Paint(list, x, z, size, cell, new Color(1f, 1f, 1f, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);
            var white = new Color(1f, 1f, 1f, 0.80f);
            var yellow = new Color(1f, 0.74f, 0.20f, 0.88f);
            void Line(float x0, float z0, float x1, float z1, Color color, float width = 1.3f, float dash = 0f)
            {
                float dx = x1 - x0, dz = z1 - z0, length = Mathf.Sqrt(dx * dx + dz * dz), step = dash > 0f ? dash : Mathf.Max(1.5f, length / Mathf.Max(1, Mathf.RoundToInt(length / 4f)));
                float angle = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                for (float at = step * 0.5f; at < length; at += dash > 0f ? dash * 2f : step)
                    if (rng.NextDouble() < 0.88) // краска местами стёрлась
                        Paint(under, x0 + dx * at / length, z0 + dz * at / length, width, 15, color, angle, step * 1.04f);
            }
            void Tyres(float size, params Vector2[] path)
            {
                for (int i = 1; i < path.Length; i++)
                {
                    Vector2 d = path[i] - path[i - 1];
                    int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / 4.5f));
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p = path[i - 1] + d * ((k + 0.5f) / n);
                        if (rng.NextDouble() < 0.75)
                            Add(under, p.x + R(-0.12f, 0.12f), p.y + R(-0.12f, 0.12f), size, 10, R(0.45f, 0.9f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f, d.magnitude / n);
                    }
                }
            }
            Vector2 V(float x, float z) => new Vector2(x, z);

            // Осевая по главному проезду, жёлтые проходы в цехах, места машин
            foreach (var (x, z0, z1) in new[] { (0f, -246f, -190f), (1f, -122f, -38f), (3f, 38f, 50f), (3f, 88f, 100f), (0f, 160f, 170f) })
                Line(x, z0, x, z1, white, 1.5f, 3f);
            foreach (Rect hall in new[] { IndShop, IndChem, IndFoundry })
            {
                foreach (float x in new[] { -4.5f, 4.5f })
                    Line(x, hall.yMin + 2f, x, hall.yMax - 2f, yellow);
                foreach (float dz in new[] { -4f, 4f })
                    Line(hall.xMin + 2f, hall.center.y + dz, hall.xMax - 2f, hall.center.y + dz, yellow);
            }
            foreach (float x in new[] { -70f, -62f, -54f, -38f, -30f, -22f, 24f, 32f, 40f, 54f, 62.5f, 71f })
                Line(x, -224f, x, -211f, white);
            foreach (var (z, gaps) in IndDividers)
                foreach (var (x, _) in gaps)
                    Paint(under, x, z - 6f, 2.6f, 13, white, 90f, 4.2f);
            Tyres(2.7f, V(-1f, -246f), V(-2f, -200f), V(-1f, -188f));
            Tyres(3.1f, V(3f, -200f), V(40f, -198f), V(74f, -198f), V(140f, -197f), V(140f, -120f), V(140f, -50f));
            Tyres(3.1f, V(-3f, -200f), V(-74f, -198f), V(-140f, -197f), V(-140f, -120f), V(-140f, -50f));
            Tyres(2.7f, V(1f, -124f), V(1f, -52f), V(1f, -36f));
            foreach (float z in new[] { -114.6f, -46.4f, 45.6f, 95.6f, 164.4f })
                Tyres(3.1f, V(-146f, z), V(146f, z));
            foreach (float x in new[] { -126f, 126f })
                Tyres(3.1f, V(x, 40f), V(x, 170f));
            Tyres(2.7f, V(3f, 36f), V(3f, 98f), V(4f, 122f));
            Tyres(2.7f, V(0f, 156f), V(0f, 172f), V(0f, 224f));

            foreach (var (id, r) in s.Taken)
            {
                float x = r.center.x, z = r.yMin, w = r.width * 0.5f;
                bool Is(params string[] names) => names.Any(n => id == Wk + n);
                if (Is("Press", "Lathe", "Mill", "Roller", "GearPile"))
                {
                    if (rng.NextDouble() < 0.75) Add(over, x + R(-w, w), z - R(0.6f, 1.4f), R(1.2f, 1.9f), 5);
                    if (rng.NextDouble() < 0.4) Add(under, x + R(-w, w), z - R(0.8f, 1.8f), R(1.4f, 2.4f), rng.Next(2));
                }
                else if (Is("Vat", "Reactor", "ReactorX", "Drums", "PipeSpill") || id.Contains("Ibc") || id.Contains("ToxDrums") || id.Contains("Caustic") || id.Contains("ChemRack"))
                {
                    Add(over, x + R(-w, w), z - R(0.5f, 1.3f), R(1.4f, 2.3f), 3);
                    if (rng.NextDouble() < 0.5) Add(over, x + R(-w, w), z - R(0.7f, 1.8f), R(1.4f, 2.4f), 11);
                }
                else if (Is("Furnace", "Ladle", "Molds", "Slag", "Ingots"))
                {
                    if (rng.NextDouble() < 0.6) Add(over, x + R(-w, w), z - R(0.6f, 1.4f), R(1.2f, 2f), rng.Next(2) == 0 ? 6 : 5);
                }
                else if (id.Contains("Desk") || id.Contains("Cabinet") || Is("Locker"))
                {
                    for (int i = 0; i < 2; i++) Add(over, x + R(-1.6f, 1.6f), z - R(0.7f, 2f), R(1.2f, 1.8f), rng.NextDouble() < 0.8 ? 4 : 7);
                }
                else if (id.Contains("Truck") || id.Contains("Tanker"))
                {
                    for (int i = 0; i < 3; i++) Add(under, x + R(-w, w), z + R(-1.4f, r.height * 0.6f), R(1.6f, 3f), rng.Next(2));
                }
                else if (id == "Стена")
                {
                    bool alongX = r.width > r.height;
                    float length = Mathf.Max(r.width, r.height);
                    for (float at = R(0f, 7f); at < length; at += R(6f, 15f))
                        Add(over, alongX ? r.xMin + at : r.xMin - R(0.8f, 1.6f), alongX ? r.yMin - R(0.8f, 1.6f) : r.yMin + at, R(1.3f, 2.2f), rng.NextDouble() < 0.65 ? 6 : 7);
                }
                else if (id == Wk + "Barricade" || id == "Мешки")
                {
                    if (rng.NextDouble() < 0.5) Add(over, x + R(-w, w), z - R(0.8f, 1.4f), 0.8f, 9, 0.85f, R(0f, 360f), 2.4f);
                }
            }
            foreach (Rect hall in new[] { IndShop, IndBoiler, IndChem, IndFoundry })
                for (float x = hall.xMin + 9f; x < hall.xMax - 6f; x += 19f)
                    Add(under, x, hall.center.y - 6f, 1.4f, 12, 1f, 0f);

            // Россыпь: в цехах железки, битый бетон, вода с крыши; снаружи грязная вода, трава, мусор
            for (float x = -IndHalfWidth + 4f; x < IndHalfWidth; x += 7f)
                for (float z = -IndHalfLength + 4f; z < IndHalfLength; z += 7f)
                {
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    double kind = rng.NextDouble();
                    int room = System.Array.FindIndex(IndRooms, r => r.Contains(new Vector2(px, pz)));
                    if (room == 0)
                    {
                        if (kind < 0.55) Add(over, px, pz, R(1.2f, 1.8f), kind < 0.4 ? 4 : 7);
                    }
                    else if (room > 0)
                    {
                        if (kind < 0.18) Add(over, px, pz, R(1.2f, 1.8f), 5);
                        else if (kind < 0.33) Add(over, px, pz, R(1.3f, 2.1f), 6);
                        else if (kind < 0.48) Add(under, px, pz, R(1.6f, 3f), rng.Next(2));
                        else if (kind < 0.56) Add(under, px, pz, R(2f, 3.4f), 14, 0.75f);
                        else if (kind < 0.62) Add(over, px, pz, R(1.2f, 1.7f), 7);
                        else if (room == 4 && kind < 0.80) Add(over, px, pz, R(1.4f, 2.6f), rng.Next(2) == 0 ? 11 : 3);
                    }
                    else if (kind < 0.14) Add(under, px, pz, R(1.6f, 3.2f), rng.Next(2));
                    else if (kind < 0.23) Add(under, px, pz, R(2.2f, 4f), 14, 0.75f);
                    else if (kind < 0.36) Add(over, px, pz, R(1.8f, 2.8f), 8);
                    else if (kind < 0.47) Add(over, px, pz, R(1.2f, 1.9f), 5);
                    else if (kind < 0.58) Add(over, px, pz, R(1.3f, 2.3f), 6);
                    else if (kind < 0.62) Add(over, px, pz, R(1.2f, 1.7f), 4);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Трава, окрестности ----------

        private static Vector4[] PlaceIndustrialPlants(WorksSite s) => PlaceRegionPlants(s, 8264, IndHalfWidth, IndHalfLength, IndRooms, IndRoads(), IndSlabs,
            (x, z, dice) => IndTracks.Any(t => Mathf.Abs(z - t) < 1.4f) && dice() < 0.6);

        /// <summary>Сухая трава у стен и вещей и кочками на пустырях. bare(x, z, кубик) — где не растёт ещё.</summary>
        private static Vector4[] PlaceRegionPlants(WorksSite s, int seed, float halfWidth, float halfLength, Rect[] closed, List<Rect> roads, Rect[] slabs,
            System.Func<float, float, System.Func<double>, bool> bare)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            void Plant(float x, float z, float size, int kind)
            {
                var at = new Vector2(x, z);
                if (Mathf.Abs(x) > halfWidth - 0.4f || Mathf.Abs(z) > halfLength - 0.4f || closed.Any(r => r.Contains(at))) return;
                if (roads.Any(r => r.Contains(at)) && rng.NextDouble() < 0.85 || slabs.Any(r => r.Contains(at)) && rng.NextDouble() < 0.5) return;
                if (bare(x, z, rng.NextDouble) || s.Puddles.Any(p => p.Depth(new Vector3(x, 0f, z)) > -0.5f)) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.55f, 1.2f), rng.NextDouble() < 0.72 ? 0 : 1); // трава сухая, зелени мало
            }
            foreach (Collider c in s.Environment.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != "Ground" && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float at = R(0f, 6f); at < edge; at += R(4f, 12f))
                {
                    bool alongX = rng.NextDouble() < half.x / (half.x + half.z);
                    float side = rng.Next(2) * 2 - 1, off = R(0.12f, 0.45f);
                    if (alongX) Tuft(centre.x + R(-half.x, half.x), centre.z + side * (half.z + off), rng.Next(1, 4), 0.3f);
                    else Tuft(centre.x + side * (half.x + off), centre.z + R(-half.z, half.z), rng.Next(1, 4), 0.3f);
                }
            }
            for (float x = -halfWidth + 3f; x < halfWidth; x += 7f)
                for (float z = -halfLength + 3f; z < halfLength; z += 7f)
                {
                    double kind = rng.NextDouble();
                    if (kind > 0.42) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.05) Plant(px, pz, R(0.4f, 0.75f), 2);
                    Tuft(px, pz, rng.Next(3, 8), 1.1f);
                }
            return plants.ToArray();
        }

        private static int DressIndustrialOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("IndOutside", 8122, IndFolder + "M_IndStreet.mat", new Color(0.43f, 0.38f, 0.32f, 0.64f),
                new[] { "OilDepot/LampMast", "MeatPlant/WaterTower", Tp + "Caustic", "OilDepot/LampMast", Wk + "Trafo", "Quarry/Hopper" },
                new[] { Wk + "Slag", "OilDepot/Debris_A", Wk + "Drums", "Quarry/Pipes", "Quarry/Reel", "SalvageCars/Oxide", "JunkMach/Scrap_B", Tp + "Rings", "Quarry/Tyres", "Base/Ruin_B", Wk + "Ingots" });
            plan.HalfWidth = IndHalfWidth;
            plan.HalfLength = IndHalfLength;
            plan.TreeStep = 8f;
            Highway(plan, "OilDepot/LampMast");
            Mark(plan, MapSide.South, -122f, 9.4f, "OilDepot/LampMast", 0f);
            Mark(plan, MapSide.South, 124f, 9.4f, "OilDepot/LampMast", 0f);
            Mark(plan, MapSide.South, -64f, 13.4f, "MeatPlant/Truck_B", 90f);
            Mark(plan, MapSide.South, 52f, 16.8f, "OilDepot/Tanker_A", 270f);
            foreach (Vector3 exit in IndExits.Append(IndExit))
                Track(plan, exit.x > 0f ? MapSide.East : MapSide.West, exit.z, exit.z > 0f ? 5f : -5f);
            plan.Keep.Add((new Vector2(0f, -IndHalfLength), new Vector2(0f, -IndHalfLength - 32f), 5f)); // за воротами уезжает грузовик
            foreach (float z in IndTracks)
                foreach (float side in new[] { -1f, 1f })
                    plan.Keep.Add((new Vector2(side * IndHalfWidth, z), new Vector2(side * (IndHalfWidth + 45f), z), 4f));
            Mark(plan, MapSide.East, IndTracks[1], 13f, "OilDepot/Boxcar_A", 180f);
            Mark(plan, MapSide.East, IndTracks[2], 9f, "OilDepot/TankCar_B", 180f);
            Mark(plan, MapSide.West, IndTracks[0], 12f, "OilDepot/TankCar_A", 180f);
            string[] hall = { Wk + "WkE_A", Wk + "WkE_B", Wk + "WkE_A", Wk + "WkE_C", Wk + "WkE_D" };
            Block(plan, MapSide.East, -222f, 8f, 4, 8, 2, 4f, 4.6f, hall);
            Mark(plan, MapSide.East, -190f, 9f, Wk + "Cooler", 180f);
            Block(plan, MapSide.East, -160f, 8f, 4, 7, 1, 4f, 4.6f, hall);
            Mark(plan, MapSide.East, -138f, 6f, Wk + "Stack", 180f);
            Mark(plan, MapSide.East, -100f, 9f, "OilDepot/Tank_B", 180f);
            Mark(plan, MapSide.East, -80f, 9f, "OilDepot/Tank_C", 180f);
            Block(plan, MapSide.East, -40f, 8f, 4, 8, 2, 4f, 4.6f, hall);
            Mark(plan, MapSide.East, -10f, 6f, Wk + "Stack", 180f);
            Mark(plan, MapSide.East, 12f, 9f, Wk + "Cooler", 180f);
            Block(plan, MapSide.East, 118f, 8f, 4, 8, 1, 4f, 4.6f, hall);
            Mark(plan, MapSide.East, 144f, 6f, Wk + "Stack", 180f);
            Mark(plan, MapSide.East, 182f, 9f, Wk + "Cooler", 180f);
            Block(plan, MapSide.East, 220f, 8f, 4, 8, 2, 4f, 4.6f, hall);
            Block(plan, MapSide.North, -112f, 8f, 9, 4, 2, 4f, 4.6f, hall);
            Mark(plan, MapSide.North, -82f, 6f, Wk + "Stack", 180f);
            Mark(plan, MapSide.North, -62f, 9f, Wk + "Cooler", 180f);
            Block(plan, MapSide.North, -26f, 8f, 8, 4, 1, 4f, 4.6f, hall);
            Mark(plan, MapSide.North, 2f, 6f, Wk + "Stack", 180f);
            Mark(plan, MapSide.North, 22f, 9f, "OilDepot/Tank_A", 180f);
            Block(plan, MapSide.North, 60f, 8f, 8, 4, 2, 4f, 4.6f, hall);
            Mark(plan, MapSide.North, 92f, 9f, Wk + "Cooler", 180f);
            Block(plan, MapSide.North, 126f, 8f, 7, 4, 1, 4f, 4.6f, hall);
            return FinishOutskirts(environment, plan);
        }
    }
}
