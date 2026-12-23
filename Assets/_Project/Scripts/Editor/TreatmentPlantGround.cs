using System.Collections.Generic;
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
    /// Земля, полы, кислота в бассейнах, наклейки, свет, трава и окрестности Очистных. Прежние плоскости Ground остаются невидимыми коллайдерами,
    /// всё остальное — без коллайдеров. Карты смешивания TSplatOut (улица) и TSplatIn (помещения, карты ила, дно ямы) накрывают 270 × 510 м
    /// и рисуются скриптом RaidProps/Treatment/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Rect[] PlantIndoor = // контора, решётки, туннели, склад, насосная
        {
            Rect.MinMaxRect(-96f, -216f, -44f, -186f), Rect.MinMaxRect(-92f, -166f, 92f, -132f), Rect.MinMaxRect(-18f, 20f, 18f, 108f), Rect.MinMaxRect(26f, 24f, 70f, 72f), Rect.MinMaxRect(-100f, 125f, -60f, 165f),
        };

        private static readonly Rect PlantPitArea = Rect.MinMaxRect(PitX0, PitZ0, PitX1, PitZ1);

        private static Rect PlantBed(int i) => new Rect(-99f + 26f * (i / 3), 20f + 30f * (i % 3), 22f, 24f);

        private static Material PlantFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color wet, float patches)
        {
            Material material = GroundMaterialAsset(PlantFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(PlantFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", wet);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Пол вокруг дыры: четыре куска.</summary>
        private static void PlantFloorAround(Transform root, string name, Rect area, Rect hole, float height, Material material)
        {
            MeatFloor(root, name + "_S", Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, hole.yMin), height, material);
            MeatFloor(root, name + "_N", Rect.MinMaxRect(area.xMin, hole.yMax, area.xMax, area.yMax), height, material);
            MeatFloor(root, name + "_W", Rect.MinMaxRect(area.xMin, hole.yMin, hole.xMin, hole.yMax), height, material);
            MeatFloor(root, name + "_E", Rect.MinMaxRect(hole.xMax, hole.yMin, area.xMax, hole.yMax), height, material);
        }

        private static void DressPlantGround(Transform environment, Transform root)
        {
            foreach (string plane in new[] { "Ground", "Ground_N", "Ground_W", "Ground_E", "PitFloor" })
                HideJunkBox(JunkChild(environment, plane));
            const string concrete = MeatFolder + "Concrete.png", slab = OilFolder + "Slab.png";
            var dirt = new Color(0.64f, 0.62f, 0.53f);
            var slime = new Color(0.125f, 0.150f, 0.065f);
            Material street = PlantFloorMaterial("M_PlantStreet.mat", "Earth.png", MeatFolder + "Asphalt2.png", "TSplatOut.png", new Vector2(10f, 11f), new Color(0.94f, 0.97f, 0.92f), dirt, new Color(0.165f, 0.180f, 0.090f), 0.26f);
            Material slabs = PlantFloorMaterial("M_PlantSlabs.mat", "Earth.png", slab, "TSplatOut.png", new Vector2(10f, 12f), new Color(0.95f, 0.98f, 0.95f), dirt, new Color(0.300f, 0.310f, 0.180f), 0.24f);
            Material rooms = PlantFloorMaterial("M_PlantRooms.mat", MeatFolder + "Parquet.png", HospFolder + "Lino.png", "TSplatIn.png", new Vector2(3.6f, 6f), new Color(0.94f, 0.93f, 0.90f),
                new Color(0.72f, 0.67f, 0.60f), new Color(0.20f, 0.045f, 0.04f), 0.18f);
            Material halls = PlantFloorMaterial("M_PlantHalls.mat", concrete, PlantFolder + "PTile.png", "TSplatIn.png", new Vector2(11f, 8f), new Color(0.86f, 0.88f, 0.86f), new Color(0.66f, 0.64f, 0.54f), slime, 0.2f);
            Material beds = PlantFloorMaterial("M_PlantBeds.mat", PlantFolder + "Mud.png", "Earth.png", "TSplatIn.png", new Vector2(8f, 10f), Color.white, new Color(0.74f, 0.72f, 0.62f), new Color(0.185f, 0.190f, 0.095f), 0.2f);

            const float up = 0.005f;
            PlantFloorAround(root, "Street", new Rect(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ), PlantPitArea, 0f, street);
            MeatFloor(root, "Floor_Trucks", Rect.MinMaxRect(20f, -212f, 98f, -188f), up, slabs);
            MeatFloor(root, "Floor_Basins", Rect.MinMaxRect(-PlantHalfWidth, -125.9f, PlantHalfWidth, 14f), up, slabs);
            MeatFloor(root, "Floor_Arena", Rect.MinMaxRect(-37f, 148f, 17.5f, 202.6f), up, slabs);
            MeatFloor(root, "Floor_Chemicals", Rect.MinMaxRect(24f, 27f, PlantHalfWidth, 110f), up, slabs);
            MeatFloor(root, "Floor_Pumps", Rect.MinMaxRect(-104f, 120f, -44f, 168f), up, slabs);
            PlantFloorAround(root, "Floor_Pit", Rect.MinMaxRect(42f, 156f, 94f, 207.9f), PlantPitArea, up, slabs);
            for (int i = 0; i < PlantIndoor.Length; i++)
                MeatFloor(root, "Floor_" + i, PlantIndoor[i], up * 2f, i == 0 ? rooms : halls);
            for (int i = 0; i < 9; i++)
                MeatFloor(root, "Floor_Bed_" + (i + 1), PlantBed(i), up * 2f, beds);
            MeatFloor(root, "Floor_PitBottom", PlantPitArea, -PitDepth + up, beds);

            Material sign = GroundMaterialAsset(PlantFolder + "M_PlantSign.mat", "GroundDecal.shader");
            sign.SetTexture("_BaseMap", GroundTexture(PlantFolder + "PlantSign.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(sign);
            foreach (var (x, z, size) in new[] { (0f, -196f, 8f), (0f, -93f, 8f), (-10f, 171f, 10f) }) // знак станции: у въезда, между отстойниками и посреди арены
                MeatFloor(root, "Floor_Sign", new Rect(x - size / 2f, z - size / 2f, size, size), up * 1.6f, sign);

            DressPlantAcid(environment, root);

            Material decals = GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader");
            decals.SetTexture("_BaseMap", GroundTexture(PlantFolder + "TDecals.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(decals);
            BuildDecalMeshes(environment, PlacePlantDecals(environment, root), PlantFolder + "PlantDecals.asset", decals);
        }

        /// <summary>Кислота в бассейнах вместо зелёных плит (AcidSurface.shader): урон и границы остаются у прежних коробок AcidPool.</summary>
        private static void DressPlantAcid(Transform environment, Transform root)
        {
            Material basin = AcidSurface(PlantFolder + "M_PlantAcid.mat", 0f, 0.36f);
            basin.SetColor("_Deep", new Color(0.040f, 0.105f, 0.020f)); // толща глубже и темнее, чем у луж
            basin.SetColor("_Body", new Color(0.140f, 0.310f, 0.028f));
            basin.SetColor("_Bright", new Color(0.340f, 0.560f, 0.060f));
            basin.SetFloat("_Glow", 0.30f);
            Material sludge = AcidSurface(PlantFolder + "M_PlantSludge.mat", 1f, 0.16f); // ил: бурый, не светится
            sludge.SetColor("_Deep", new Color(0.060f, 0.062f, 0.026f));
            sludge.SetColor("_Body", new Color(0.150f, 0.145f, 0.062f));
            sludge.SetColor("_Bright", new Color(0.270f, 0.255f, 0.110f));
            sludge.SetColor("_Froth", new Color(0.480f, 0.450f, 0.270f));
            sludge.SetFloat("_Glow", 0.03f);

            string meshPath = PlantFolder + "PlantPools.asset";
            var meshes = AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToDictionary(m => m.name);
            // Гладь: uv — метры от середины, uv2 — половины сторон (у круга x — радиус со знаком минус)
            Transform Sheet(Transform parent, Vector3 centre, Vector2 size, bool round)
            {
                string name = round ? $"Round_{size.x:0.0}" : $"Pool_{size.x:0.00}x{size.y:0.00}";
                if (!meshes.TryGetValue(name, out Mesh mesh))
                {
                    mesh = new Mesh { name = name };
                    if (meshes.Count == 0)
                        AssetDatabase.CreateAsset(mesh, meshPath);
                    else
                        AssetDatabase.AddObjectToAsset(mesh, meshPath);
                    meshes[name] = mesh;
                }
                Vector2 half = size * 0.5f;
                Vector2[] rim = round
                    ? Enumerable.Range(0, 48).Select(i => new Vector2(Mathf.Sin(i * Mathf.PI / 24f), Mathf.Cos(i * Mathf.PI / 24f)) * half.x).ToArray()
                    : new[] { new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y), new Vector2(half.x, half.y), new Vector2(half.x, -half.y) };
                mesh.Clear();
                mesh.SetVertices(rim.Select(c => new Vector3(c.x, 0f, c.y)).ToList());
                mesh.SetUVs(0, rim.ToList());
                mesh.SetUVs(1, rim.Select(_ => round ? new Vector2(-half.x, half.x) : half).ToList());
                mesh.SetTriangles(Enumerable.Range(1, rim.Length - 2).SelectMany(i => new[] { 0, i, i + 1 }).ToArray(), 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                var go = new GameObject("AcidSheet" + JunkModelSuffix, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.position = centre;
                go.transform.SetParent(parent, true);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = basin;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return go.transform;
            }

            // Коробка урона чуть меньше бассейна: гладь дотягиваем до бортика и до настила
            foreach (AcidPool pool in environment.GetComponentsInChildren<AcidPool>(true))
            {
                HideJunkBox(pool.transform);
                Vector3 c = pool.transform.position, s = pool.transform.lossyScale;
                float x0 = c.x - s.x * 0.5f, x1 = c.x + s.x * 0.5f;
                float Reach(float x) // ближайший край: настил мостка или внутренняя грань бортика
                {
                    float edge = PlantPoolEdges.OrderBy(e => Mathf.Abs(e - x)).First();
                    return Mathf.Abs(edge - x) < 0.9f ? edge : x;
                }
                x0 = Reach(x0);
                x1 = Reach(x1);
                float depth = pool.transform.parent.name == "Settling" ? 50f - RimInner * 2f : 14f - RimInner * 2f;
                Sheet(root, new Vector3((x0 + x1) * 0.5f, AcidLevel, c.z), new Vector2(x1 - x0, depth), false).gameObject.isStatic = true;
            }

            Transform pit = JunkChild(environment, "DrainPit/PitAcid"); // уходит вниз вместе с уровнем, когда открыт шлюз
            foreach (Transform old in pit.Cast<Transform>().ToList())
                Object.DestroyImmediate(old.gameObject);
            HideJunkBox(pit);
            Sheet(pit, pit.position + Vector3.up * 0.03f, PlantPitArea.size, false);
            Vector3 nest = JunkChild(environment, "Reservoir/ReservoirPool").position;
            Sheet(root, new Vector3(nest.x, 0.30f, nest.z), Vector2.one * 8.06f, true).gameObject.isStatic = true;

            foreach (OilPuddle puddle in environment.GetComponentsInChildren<OilPuddle>(true))
            {
                var so = new SerializedObject(puddle);
                so.FindProperty("hazardMaterial").objectReferenceValue = sludge;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static readonly float[] PlantPoolEdges = PlantEdges();

        private static float[] PlantEdges()
        {
            var edges = new List<float>();
            foreach (float cx in new[] { -72f, -27f, 27f, 72f })
                edges.AddRange(new[] { cx - 2f, cx + 2f, cx - 17f + RimInner, cx + 17f - RimInner });
            foreach (float bx in new[] { -75f, -40f, 40f, 75f })
                edges.AddRange(new[] { bx - 2f, bx + 2f });
            edges.AddRange(new[] { -98f + RimInner, -14f - RimInner, 14f + RimInner, 98f - RimInner });
            return edges.ToArray();
        }

        // Ячейки TDecals.png: 0–1 грязная вода, 2 размазанный ил, 3 капли кислоты, 4 бумаги, 5 болты и ржавчина, 6 битый бетон, 7 стекло, 8 сухая трава,
        // 9 следы сапог, 10 следы шин, 11 слизь, 12 решётка стока, 13 стрелка, 14 вода, 15 линия краской
        private static List<GroundDecal> PlacePlantDecals(Transform environment, Transform root)
        {
            var rng = new System.Random(5177);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length)
            {
                float reach = Mathf.Max(size, length) * 0.5f + 0.5f;
                if (Mathf.Abs(x) < PlantHalfWidth - 0.6f && Mathf.Abs(z) < PlantHalfLength - 0.6f && !new Rect(PitX0 - reach, PitZ0 - reach, PitX1 - PitX0 + reach * 2f, PitZ1 - PitZ0 + reach * 2f).Contains(new Vector2(x, z)))
                    list.Add(new GroundDecal
                    {
                        Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle,
                        Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color,
                    });
            }
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float angle = -1f, float length = -1f)
                => Paint(list, x, z, size, cell, new Color(1f, 1f, 1f, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);
            void Pool(float x, float z, float size) => Add(under, x, z, size, rng.Next(2), 0.94f);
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

            // Разметка: осевая от ворот, места ассенизаторских машин, жёлтые полосы вокруг бассейнов
            Line(0f, -222f, 0f, -201f, white, 1.5f, 3f);
            Line(0f, -118f, 0f, -98f, white, 1.5f, 3f);
            Line(0f, -88f, 0f, -66f, white, 1.5f, 3f);
            Line(0f, -58f, 0f, 10f, white, 1.5f, 3f);
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -2.4f, 2.4f })
                    Line(21.5f + 16f * i, -204f + i % 2 * 8f + s, 35.5f + 16f * i, -204f + i % 2 * 8f + s, white);
            foreach (float cx in new[] { -72f, -27f, 27f, 72f })
                foreach (float z in new[] { -119.3f, -66.7f })
                    Line(cx - 17.5f, z, cx + 17.5f, z, yellow);
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { -48.3f, -31.7f, -14.3f, 2.3f })
                    Line(side * 13f, z, side * 99f, z, yellow);
            for (int i = 0; i < 24; i++) // круг на арене под стеной
            {
                float a = i * 15f * Mathf.Deg2Rad;
                Paint(under, ReservoirCenter.x + Mathf.Cos(a) * 23.6f, ReservoirCenter.z + Mathf.Sin(a) * 23.6f, 1.4f, 15, yellow, i * 15f + 90f, 5f);
            }
            foreach (var (x, z, a) in new[] { (3f, -214f, 90f), (3f, -181f, 90f), (-3f, -170f, 270f), (3f, -122f, 90f), (3f, -72f, 90f), (3f, 8f, 90f), (-10f, 122f, 90f), (-10f, 145f, 90f), (-21f, 60f, 90f), (22f, 60f, 90f), (30f, 206f, 0f), (-52f, 145f, 180f) })
                Paint(under, x, z, 2.6f, 13, white, a, 4.2f);

            Vector2 V(float x, float z) => new Vector2(x, z);
            Tyres(2.7f, V(-1f, -223f), V(-2f, -196f), V(-1f, -178f));
            Tyres(3.1f, V(4f, -200f), V(20f, -204f), V(28f, -204f));
            Tyres(3.1f, V(6f, -192f), V(30f, -196f), V(98f, -196.4f));
            Tyres(3.1f, V(-4f, -179f), V(-60f, -178f), V(-100f, -178f));
            Tyres(3.1f, V(4f, -178f), V(60f, -178f), V(97f, -177f), V(98f, -150f));
            Tyres(2.7f, V(-100f, 20f), V(-21f, 21f), V(-21f, 112f), V(-40f, 117f), V(-41f, 176f), V(-74f, 194f));
            Tyres(2.7f, V(100f, 21f), V(21.6f, 21f), V(21.6f, 113f), V(29f, 120f), V(29f, 208f), V(96f, 214f));

            foreach (Transform t in root)
            {
                Vector3 p = t.position;
                string n = t.name;
                Vector3 front = t.forward; // лицо модели
                bool Is(string id) => n.StartsWith(id);
                if (Is("Truck_"))
                {
                    for (int i = 0; i < 4; i++) { float s = R(-4f, 4f); Pool(p.x + front.x * s + R(-1.4f, 1.4f), p.z + front.z * s - R(0.8f, 2.2f), R(1.4f, 3f)); }
                    Add(under, p.x - front.x * 6f, p.z - front.z * 6f, R(1.6f, 2.4f), 2, 0.95f, R(0f, 360f), R(3f, 4.6f));
                    Add(over, p.x + R(-2f, 2f), p.z - R(1.5f, 2.6f), 1.8f, 3, 0.9f);
                }
                else if (Is("Screen_"))
                {
                    for (int i = 0; i < 3; i++) Add(over, p.x - R(1.7f, 2.6f), p.z + R(-7f, 7f), R(1.4f, 2.4f), 11, 0.95f);
                    Pool(p.x + R(-1.5f, 1.5f), p.z - R(8.4f, 9.6f), R(1.6f, 3f));
                    if (rng.NextDouble() < 0.6) Add(over, p.x - R(1.8f, 2.8f), p.z + R(-6f, 6f), R(1.3f, 1.9f), 5);
                    if (rng.NextDouble() < 0.5) Add(under, p.x + R(-2f, 2f), p.z - R(8.6f, 10f), R(1.4f, 2f), 2, 0.9f, R(0f, 360f), R(2.6f, 4f));
                }
                else if (Is("RimE_") || Is("RimI_"))
                {
                    // Снаружи бортика: у E лицо наружу, у I лицо в бассейн
                    float s = Is("RimE_") ? 1f : -1f;
                    if (rng.NextDouble() < 0.34) Add(over, p.x + front.x * s * R(0.7f, 1.3f) + R(-1f, 1f) * front.z, p.z + front.z * s * R(0.7f, 1.3f) + R(-1f, 1f) * front.x, R(1.3f, 2.3f), 11, 0.95f);
                    if (rng.NextDouble() < 0.22) Add(over, p.x + front.x * s * R(0.9f, 1.8f), p.z + front.z * s * R(0.9f, 1.8f), R(1.3f, 2f), 3, 0.95f);
                    if (rng.NextDouble() < 0.10) Add(over, p.x + front.x * s * 1.6f, p.z + front.z * s * 1.6f, 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                }
                else if (Is("Bed_"))
                {
                    if (rng.NextDouble() < 0.4) Add(under, p.x + R(-1.2f, 1.2f), p.z + R(-1.2f, 1.2f), R(1.2f, 1.8f), 2, 0.9f, R(0f, 360f), R(2f, 3.4f));
                    if (rng.NextDouble() < 0.18) Add(over, p.x + R(-1f, 1f), p.z - R(0.8f, 1.6f), 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                }
                else if (Is("Vent"))
                {
                    for (int i = 0; i < 4; i++) { float a = R(0f, 6.283f), r = R(1.2f, 2.6f); if (Mathf.Abs(p.x) < 20f || Mathf.Abs(Mathf.Cos(a) * r) < 1f) Add(over, p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r, R(1.4f, 2.4f), i % 2 == 0 ? 3 : 11, 0.95f); }
                }
                else if (Is("ToxBarrel") || Is("ToxDrums") || Is("Ibc") || Is("ChemRack_D"))
                {
                    Vector3 a = Is("ChemRack") ? p + front * 1.6f : p + Vector3.back * 0.9f;
                    Add(over, a.x + R(-0.5f, 0.5f), a.z + R(-0.4f, 0.4f), R(1.6f, 2.6f), 3, 0.95f);
                    if (rng.NextDouble() < 0.5) Add(over, a.x + R(-1f, 1f), a.z - R(0f, 1f), R(1.2f, 1.8f), 11, 0.9f);
                }
                else if (Is("ChemRack_") || Is("Pallets"))
                {
                    if (rng.NextDouble() < 0.35) Add(over, p.x - R(1f, 2f), p.z + R(-1.4f, 1.4f), R(1.2f, 1.9f), rng.Next(2) == 0 ? 4 : 5);
                }
                else if (Is("BigPump") || Is("BigValve") || Is("Sluice") || Is("Blower") || Is("Skip") || Is("Caustic"))
                {
                    float d = Is("Caustic") ? 2.6f : 1.6f;
                    Pool(p.x + R(-1f, 1f), p.z - d - R(0f, 0.7f), R(1.6f, 2.8f));
                    Add(over, p.x + R(-1.4f, 1.4f), p.z - d - R(0f, 0.8f), R(1.2f, 1.8f), rng.Next(2) == 0 ? 5 : 11, 0.95f);
                }
                else if (Is("Desk"))
                {
                    for (int i = 0; i < 3; i++) Add(over, p.x + R(-2.2f, 2.2f), p.z - R(1f, 2.6f), R(1.2f, 1.9f), rng.NextDouble() < 0.8 ? 4 : 7);
                }
                else if (Is("Cabinet"))
                {
                    if (rng.NextDouble() < 0.7) Add(over, p.x - R(0.9f, 1.8f), p.z + R(-1.4f, 1.4f), R(1.2f, 1.8f), rng.NextDouble() < 0.7 ? 4 : 7);
                }
                else if (Is("AdmE_") || Is("HalE_") || Is("AdmI_") || Is("HalI_") || Is("ChemE_") || Is("ChemI_"))
                {
                    if (rng.NextDouble() < 0.36) Add(over, p.x + front.x * R(0.9f, 1.8f) + R(-0.8f, 0.8f), p.z + front.z * R(0.9f, 1.8f) + R(-0.8f, 0.8f), R(1.2f, 2f), Is("HalI") || Is("AdmI") ? 6 : rng.Next(2) == 0 ? 7 : 6);
                }
                else if (Is("TunE_") || Is("TunI_") || Is("ResWall_"))
                {
                    if (rng.NextDouble() < 0.5) Add(over, p.x + front.x * R(0.8f, 1.7f) + R(-1f, 1f), p.z + front.z * R(0.8f, 1.7f) + R(-1f, 1f), R(1.4f, 2.6f), rng.Next(4) == 0 ? 6 : 11, 0.95f);
                    if (Is("ResWall_") && rng.NextDouble() < 0.5) Add(over, p.x - front.x * R(1f, 2.4f), p.z - front.z * R(1f, 2.4f), R(1.6f, 3f), 11, 0.95f);
                    if (rng.NextDouble() < 0.25) Pool(p.x + front.x * R(1f, 2.4f), p.z + front.z * R(1f, 2.4f), R(1.4f, 2.8f));
                }
                else if (Is("Nest_") || Is("ResBlock"))
                {
                    for (int i = 0; i < 2; i++) Add(over, p.x + R(-1.8f, 1.8f), p.z + R(-1.8f, 1.2f), R(1.6f, 2.8f), 11, 0.95f);
                    if (rng.NextDouble() < 0.5) Add(over, p.x + R(-1.6f, 1.6f), p.z - R(0.8f, 1.8f), R(1.2f, 1.9f), Is("Nest") ? 3 : 6, 0.95f);
                }
                else if (Is("Fence_C") || Is("Div_C") || Is("Rings"))
                {
                    if (rng.NextDouble() < 0.6) Add(over, p.x + front.x * R(0.8f, 1.4f) + R(-0.8f, 0.8f), p.z + front.z * R(0.8f, 1.4f) + R(-0.8f, 0.8f), R(1.4f, 2.2f), 6);
                }
            }
            for (int i = 1; i <= 3; i++) // едкая зелень у баков с кислотой
            {
                Vector3 p = JunkChild(environment, "Chemicals/AcidTank_" + i).position;
                Add(over, p.x + R(0.6f, 1.2f), p.z - R(2.1f, 2.7f), R(2.2f, 3f), 3);
                Add(over, p.x - R(0.4f, 1.2f), p.z - R(2.1f, 2.9f), R(1.8f, 2.6f), 11);
            }
            foreach (var (x, z) in new[] { (8f, -190f), (8f, -212f), (-20f, -178f), (40f, -178f), (90f, -178f), (-7f, -112f), (7f, -74f), (49.5f, -84f), (-49.5f, -92f), (7f, -46f), (-7f, -14f), (-54f, -23f), (54f, -30f), (-21f, 36f), (-21f, 96f), (22f, 44f), (0f, 28f), (-9f, 72f), (9f, 60f), (48f, 60f), (-30f, 119f), (24f, 120f), (-84f, 128f), (-68f, 142f), (-26f, 170f), (6f, 172f), (33f, 186f) })
                Add(under, x, z, 1.4f, 12, 1f, 0f);

            // Редкая россыпь: внутри бумага, стекло, бетон, слизь; снаружи грязная вода, сухая трава, железки
            for (float x = -PlantHalfWidth + 4f; x < PlantHalfWidth; x += 8f)
                for (float z = -PlantHalfLength + 4f; z < PlantHalfLength; z += 8f)
                {
                    float px = x + R(-3.6f, 3.6f), pz = z + R(-3.6f, 3.6f);
                    double kind = rng.NextDouble();
                    int room = System.Array.FindIndex(PlantIndoor, r => r.Contains(new Vector2(px, pz)));
                    if (room >= 0)
                    {
                        if (kind < 0.16) Add(over, px, pz, R(1.2f, 1.8f), room == 0 ? 4 : 5);
                        else if (kind < 0.30) Add(over, px, pz, R(1.2f, 2f), 6);
                        else if (kind < 0.36) Add(over, px, pz, R(1.2f, 1.8f), 7);
                        else if (kind < 0.52 && room > 0) Pool(px, pz, R(1.4f, 2.8f));
                        else if (kind < 0.68 && room > 0) Add(over, px, pz, R(1.4f, 2.6f), 11, 0.9f);
                    }
                    else if (kind < 0.16) Pool(px, pz, R(1.4f, 3f));
                    else if (kind < 0.24) Add(under, px, pz, R(2.2f, 4f), 14, 0.8f);
                    else if (kind < 0.36) Add(over, px, pz, R(1.8f, 2.8f), 8, 0.95f);
                    else if (kind < 0.43) Add(over, px, pz, R(1.2f, 1.9f), 5);
                    else if (kind < 0.50) Add(over, px, pz, R(1.3f, 2.2f), 6);
                    else if (kind < 0.58) Add(over, px, pz, R(1.4f, 2.4f), 11, 0.9f);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Свет, трава, окрестности ----------

        private static void DressPlantLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = PlantLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(0.98f, 0.93f, 0.76f); // солнце сквозь едкие испарения
            BuildJunkContact(environment, look, PlantFolder + "PlantContact.asset");
            BuildPlantSurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlacePlantPlants(environment));
        }

        private static VolumeProfile PlantLookProfile()
        {
            string path = PlantFolder + "TreatmentPlantLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.60f);
                color.saturation.Override(9f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.90f, 1.0f, 1.04f, 0f));
                tones.highlights.Override(new Vector4(1.01f, 1.02f, 0.93f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За оградой игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildPlantSurroundings(Transform root)
        {
            var rng = new System.Random(5120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var big = new List<Vector3>(); // x, z, радиус: здесь не ставим деревья
            foreach (var (x, z, scale) in new[] { (114f, -96f, 2f), (115f, -84f, 1.6f), (114f, 40f, 2.2f), (116f, 54f, 1.7f), (114f, 176f, 2f), (-70f, 235f, 2.1f), (-58f, 234f, 1.6f), (46f, 235f, 2.2f) })
            {
                Oil(root, Tp + "Caustic", new Vector3(x, 0f, z), Vector3.back, Vector3.one * scale);
                big.Add(new Vector3(x, z, 2.6f * scale + 1f));
            }
            Meat(root, "Chimney", new Vector3(113f, 0f, 112f), Vector3.back);
            big.Add(new Vector3(113f, 112f, 6f));
            Meat(root, "WaterTower", new Vector3(-14f, 0f, 236f), Vector3.back);
            big.Add(new Vector3(-14f, 236f, 6f));
            foreach (var (x, z) in new[] { (110f, -30f), (111f, -10f), (16f, 231f), (84f, 231f) })
            {
                Oil(root, Tp + "PipePile", new Vector3(x, 0f, z), Vector3.back);
                Oil(root, Tp + "Rings", new Vector3(x + 5f, 0f, z + 1f), Vector3.back);
                big.Add(new Vector3(x + 2f, z, 6f));
            }
            string[] trees = { "Tree_A", "Tree_B", "Tree_C", "Tree_B" };
            void Tree(float x, float z)
            {
                if (big.All(b => (b.x - x) * (b.x - x) + (b.y - z) * (b.y - z) > b.z * b.z))
                    FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.85f, 1.2f));
            }
            for (float z = -PlantHalfLength; z < PlantHalfLength + 6f; z += R(6f, 14f))
                Tree(PlantHalfWidth + R(5f, 13f), z);
            for (float x = -PlantHalfWidth; x < PlantHalfWidth + 6f; x += R(6f, 14f))
                Tree(x, PlantHalfLength + R(5f, 13f));
            for (float s = -PlantHalfLength; s < PlantHalfLength; s += R(5f, 11f))
                foreach (float side in new[] { -1f, 1f })
                    FarmModel(root, "Bush", side * (PlantHalfWidth + R(1.8f, 8f)), s, R(0f, 360f), R(0.6f, 1.05f));
            for (float s = -PlantHalfWidth; s < PlantHalfWidth; s += R(5f, 11f))
                foreach (float side in new[] { -1f, 1f })
                    if (side > 0f || Mathf.Abs(s) > 9f)
                        FarmModel(root, "Bush", s, side * (PlantHalfLength + R(1.8f, 8f)), R(0f, 360f), R(0.6f, 1.05f));
        }

        // Трава гуще и зеленее, чем на Нефтебазе: сыро. В бассейнах, помещениях, яме и на дорогах её нет
        private static Vector4[] PlacePlantPlants(Transform environment)
        {
            var rng = new System.Random(5264);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);
            var closed = PlantIndoor.Select(r => Grow(r, 0.3f)).Append(Grow(PlantPitArea, 0.9f)).ToList();
            foreach (float cx in new[] { -72f, -27f, 27f, 72f })
                closed.Add(Rect.MinMaxRect(cx - 17.4f, -118.4f, cx + 17.4f, -67.6f));
            foreach (float zc in new[] { -40f, -6f })
                foreach (float side in new[] { -56f, 56f })
                    closed.Add(Rect.MinMaxRect(side - 42.4f, zc - 7.4f, side + 42.4f, zc + 7.4f));
            Rect[] beds = Enumerable.Range(0, 9).Select(PlantBed).ToArray();
            Rect[] roads =
            {
                Rect.MinMaxRect(-5f, -260f, 5f, -168f), Rect.MinMaxRect(-104f, -183f, 104f, -175f), Rect.MinMaxRect(20f, -212f, 98f, -188f), Rect.MinMaxRect(-8f, -126f, 8f, 14f), Rect.MinMaxRect(-104f, 15f, 104f, 26f),
                Rect.MinMaxRect(-24f, 14f, -18f, 114f), Rect.MinMaxRect(18f, 14f, 24f, 114f), Rect.MinMaxRect(-104f, 111f, 104f, 119f), Rect.MinMaxRect(-44f, 114f, -37f, 214f), Rect.MinMaxRect(22f, 114f, 38f, 214f),
            };
            void Plant(float x, float z, float size, int kind)
            {
                var at = new Vector2(x, z);
                bool outside = Mathf.Abs(x) > PlantHalfWidth || Mathf.Abs(z) > PlantHalfLength;
                if (Mathf.Abs(x) < 6f && z < -PlantHalfLength) return;
                if (!outside && closed.Any(r => r.Contains(at))) return;
                if (!outside && (at - new Vector2(ReservoirCenter.x, ReservoirCenter.z)).magnitude < ReservoirRadius + 0.6f && rng.NextDouble() < 0.8) return;
                if (!outside && beds.Any(r => r.Contains(at)) && rng.NextDouble() < 0.6) return;
                if (roads.Any(r => r.Contains(at)) && rng.NextDouble() < 0.85) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread, double dry = 0.5)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.6f, 1.3f), rng.NextDouble() < dry ? 0 : 1);
            }
            foreach (Collider c in environment.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.bounds.min.y > -0.5f && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float s = R(0f, 5f); s < edge; s += R(3.5f, 11f))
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
                    bool outside = Mathf.Abs(x) > PlantHalfWidth || Mathf.Abs(z) > PlantHalfLength;
                    double kind = rng.NextDouble();
                    if (kind > (outside ? 0.95 : 0.46)) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.05) Plant(px, pz, R(0.4f, 0.75f), 2);
                    Tuft(px, pz, rng.Next(3, outside ? 11 : 8), 1.1f);
                }
            return plants.ToArray();
        }
    }
}
