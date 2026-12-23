using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Земля, полы, вода в пруду, наклейки, свет, трава и окрестности Луна-парка. Прежняя плоскость Ground остаётся невидимым коллайдером,
    /// всё остальное — без коллайдеров. Карты смешивания PSplatOut (улица) и PSplatIn (дом страха, автоматы, автодром) накрывают 270 × 510 м
    /// и рисуются скриптом RaidProps/Park/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Rect ParkFearArea = Rect.MinMaxRect(-100f, -6f, -32f, 60f), ParkArcadeArea = Rect.MinMaxRect(47f, -47f, 77f, -29f), ParkBumperArea = Rect.MinMaxRect(44f, -90f, 76f, -66f),
            ParkPrizeArea = Rect.MinMaxRect(54f, 8f, 78f, 34f), ParkGalleryArea = Rect.MinMaxRect(34f, 19f, 46f, 26f), ParkPondArea = Rect.MinMaxRect(-24.1f, 3.9f, 16.1f, 48.1f), ParkIslandArea = Rect.MinMaxRect(-10f, 21f, 2f, 31f);

        private static readonly Rect[] ParkRoads = // дорожки: здесь трава только в щелях
        {
            Rect.MinMaxRect(-6f, -260f, 6f, 4f), Rect.MinMaxRect(-17f, -176f, 17f, -112f), Rect.MinMaxRect(-104f, -114f, 104f, -101f), Rect.MinMaxRect(-86f, -92f, -38f, -68f), Rect.MinMaxRect(40f, -94f, 80f, -62f), Rect.MinMaxRect(38f, -58f, 86f, -47f),
            Rect.MinMaxRect(-104f, -21f, 104f, -7f), Rect.MinMaxRect(-30f, -2f, 22f, 54f), Rect.MinMaxRect(28f, 6f, 54f, 28f), Rect.MinMaxRect(-7f, 48f, 7f, 150f), Rect.MinMaxRect(-104f, 62f, 104f, 72f), Rect.MinMaxRect(-104f, 131f, 104f, 142f),
        };

        private static Material ParkFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color wet, float patches)
        {
            Material material = GroundMaterialAsset(ParkFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(ParkFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", wet);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ParkSign(string file, string texture)
        {
            Material sign = GroundMaterialAsset(ParkFolder + file, "GroundDecal.shader");
            sign.SetTexture("_BaseMap", GroundTexture(ParkFolder + texture, true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(sign);
            return sign;
        }

        private static void DressParkGround(Transform environment, Transform root)
        {
            HideJunkBox(JunkChild(environment, "Ground"));
            const string concrete = MeatFolder + "Concrete.png", parquet = MeatFolder + "Parquet.png";
            var dirt = new Color(0.72f, 0.69f, 0.62f);
            var puddle = new Color(0.150f, 0.145f, 0.130f);
            Material lot = ParkFloorMaterial("M_ParkLot.mat", "Earth.png", MeatFolder + "Asphalt2.png", "PSplatOut.png", new Vector2(10f, 11f), new Color(0.93f, 0.95f, 0.95f), dirt, puddle, 0.26f);
            Material street = ParkFloorMaterial("M_ParkStreet.mat", "Earth.png", ParkFolder + "PPave.png", "PSplatOut.png", new Vector2(10f, 8f), new Color(0.90f, 0.95f, 0.93f), dirt, puddle, 0.22f);
            Material island = ParkFloorMaterial("M_ParkIsland.mat", "Earth.png", ParkFolder + "PPave.png", "PSplatOut.png", new Vector2(10f, 8f), new Color(0.90f, 0.95f, 0.93f), dirt, puddle, 0.22f);
            island.renderQueue = 2002; // после воды
            Material arena = ParkFloorMaterial("M_ParkArena.mat", ParkFolder + "Saw.png", ParkFolder + "PPave.png", "PSplatOut.png", new Vector2(7f, 8f), new Color(0.82f, 0.84f, 0.88f), new Color(0.76f, 0.70f, 0.62f), new Color(0.24f, 0.17f, 0.11f), 0.2f);
            Material fear = ParkFloorMaterial("M_ParkFear.mat", parquet, ParkFolder + "Check.png", "PSplatIn.png", new Vector2(3.6f, 8f), new Color(0.86f, 0.82f, 0.86f), new Color(0.62f, 0.56f, 0.56f), new Color(0.17f, 0.045f, 0.045f), 0.2f);
            Material steel = ParkFloorMaterial("M_ParkSteel.mat", ParkFolder + "Steel.png", concrete, "PSplatIn.png", new Vector2(8f, 11f), Color.white, new Color(0.70f, 0.66f, 0.62f), new Color(0.13f, 0.12f, 0.11f), 0.18f);
            Material boards = ParkFloorMaterial("M_ParkBoards.mat", parquet, concrete, "PSplatIn.png", new Vector2(3.6f, 11f), new Color(1f, 0.95f, 0.88f), new Color(0.72f, 0.66f, 0.58f), new Color(0.17f, 0.14f, 0.12f), 0.18f);

            const float up = 0.005f, x0 = -MeatGroundX / 2f, x1 = MeatGroundX / 2f;
            MeatFloor(root, "Street_Lot", Rect.MinMaxRect(x0, -MeatGroundZ / 2f, x1, ParkFenceZ), 0f, lot);
            MeatFloor(root, "Street", Rect.MinMaxRect(x0, ParkFenceZ, x1, MeatGroundZ / 2f), 0f, street);
            MeatFloor(root, "Floor_Arena", Rect.MinMaxRect(-26.2f, 149.8f, 26.2f, 202.2f), up, arena);
            root.Find("Floor_Arena").GetComponent<MeshFilter>().sharedMesh = ParkMesh("ParkRound", Enumerable.Range(0, 48).Select(i => new Vector2(Mathf.Sin(i * Mathf.PI / 24f), Mathf.Cos(i * Mathf.PI / 24f)) * 5f).ToArray(), Vector2.one * 5f);
            MeatFloor(root, "Floor_Fear", ParkFearArea, up, fear);
            MeatFloor(root, "Floor_Arcade", ParkArcadeArea, up, fear);
            MeatFloor(root, "Floor_Bumper", ParkBumperArea, up, steel);
            MeatFloor(root, "Floor_Prize", ParkPrizeArea, up, boards);
            MeatFloor(root, "Floor_Gallery", ParkGalleryArea, up, boards);
            MeatFloor(root, "Floor_Island", ParkIslandArea, 0.018f, island);
            DressParkWater(root);

            MeatFloor(root, "Floor_Sign", new Rect(TentCenter.x - 7.8f, TentCenter.z - 7.8f, 15.6f, 15.6f), up * 1.6f, ParkSign("M_ParkStar.mat", "ParkStar.png"));
            // Пол карусели крутится вместе с ней
            Transform carousel = JunkChild(environment, "WheelSide/Carousel");
            if (carousel.Find("FloorDisc"))
                Object.DestroyImmediate(carousel.Find("FloorDisc").gameObject);
            Vector3 c = carousel.position;
            MeatFloor(root, "FloorDisc", new Rect(c.x - 6.45f, c.z - 6.45f, 12.9f, 12.9f), up * 2f, ParkSign("M_ParkDisc.mat", "ParkDisc.png"));
            Transform disc = root.Find("FloorDisc");
            disc.gameObject.isStatic = false;
            disc.SetParent(carousel, true);

            BuildDecalMeshes(environment, PlaceParkDecals(root), ParkFolder + "ParkDecals.asset", ParkSign("M_ParkDecals.mat", "ParkDecals.png"));
        }

        /// <summary>Вода в пруду: тёмная, цветущая, со слабой рябью. Тот же шейдер, что у кислоты, но без свечения; зайти в неё нельзя, как и раньше.</summary>
        private static void DressParkWater(Transform root)
        {
            Material water = AcidSurface(ParkFolder + "M_ParkWater.mat", 0f, 0.05f);
            water.SetColor("_Deep", new Color(0.022f, 0.070f, 0.072f));
            water.SetColor("_Body", new Color(0.050f, 0.150f, 0.145f));
            water.SetColor("_Bright", new Color(0.130f, 0.270f, 0.225f));
            water.SetColor("_Froth", new Color(0.330f, 0.420f, 0.220f));
            water.SetFloat("_Glow", 0.02f);
            water.renderQueue = 2001; // раньше островка и мостков: они рисуются поверх воды

            Vector2 half = ParkPondArea.size * 0.5f;
            Mesh mesh = ParkMesh("ParkPond", new[] { new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y), new Vector2(half.x, half.y), new Vector2(half.x, -half.y) }, half);
            var go = new GameObject("PondWater", typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(ParkPondArea.center.x, 0.010f, ParkPondArea.center.y);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Плоский многоугольник: uv — метры от середины, uv2 — половины сторон (так края воды находит шейдер).</summary>
        private static Mesh ParkMesh(string name, Vector2[] rim, Vector2 half)
        {
            string path = ParkFolder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
                AssetDatabase.CreateAsset(mesh = new Mesh { name = name }, path);
            mesh.Clear();
            mesh.SetVertices(rim.Select(p => new Vector3(p.x, 0f, p.y)).ToList());
            mesh.SetUVs(0, rim.ToList());
            mesh.SetUVs(1, rim.Select(_ => half).ToList());
            mesh.SetTriangles(Enumerable.Range(1, rim.Length - 2).SelectMany(i => new[] { 0, i, i + 1 }).ToArray(), 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // Ячейки ParkDecals.png: 0–1 грязная вода, 2 розовое пятно (сироп), 3 конфетти, 4 билеты и афиши, 5 болты и ржавчина, 6 битый бетон, 7 стекло, 8 сухая трава,
        // 9 следы сапог, 10 следы шин, 11 попкорн, 12 решётка стока, 13 стрелка, 14 вода, 15 линия краской
        private static List<GroundDecal> PlaceParkDecals(Transform root)
        {
            var rng = new System.Random(6177);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Rect pond = Rect.MinMaxRect(-26f, 2f, 18f, 50f);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length)
            {
                if (Mathf.Abs(x) < ParkHalfWidth - 0.6f && Mathf.Abs(z) < ParkHalfLength - 0.6f && !pond.Contains(new Vector2(x, z)))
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
            void Line(float ax, float az, float bx, float bz, Color color, float width = 1.3f, float dash = 0f)
            {
                float dx = bx - ax, dz = bz - az, length = Mathf.Sqrt(dx * dx + dz * dz), step = dash > 0f ? dash : Mathf.Max(1.5f, length / Mathf.Max(1, Mathf.RoundToInt(length / 4f)));
                float angle = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                for (float s = step * 0.5f; s < length; s += dash > 0f ? dash * 2f : step)
                    Paint(under, ax + dx * s / length, az + dz * s / length, width, 15, color, angle, step * 1.04f);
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
                        if (rng.NextDouble() < 0.8)
                            Add(under, p.x + R(-0.12f, 0.12f), p.y + R(-0.12f, 0.12f), size, 10, R(0.45f, 0.9f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f, d.magnitude / n);
                    }
                }
            }
            Vector2 V(float x, float z) => new Vector2(x, z);
            // Стоянка: осевая и места для машин; дальше стрелки по аллеям и жёлтые полосы у аттракционов
            Line(0f, -222f, 0f, -186f, white, 1.5f, 3f);
            for (float x = 14f; x <= 98f; x += 7f)
                foreach (float s in new[] { -1f, 1f })
                    foreach (float z in new[] { -200f, -190f })
                        Line(s * x - 3.5f * s, z - 2.8f, s * x - 3.5f * s, z + 2.8f, white, 1.1f);
            Tyres(2.7f, V(-1f, -223f), V(-2f, -206f), V(-30f, -205f), V(-96f, -206f));
            Tyres(2.7f, V(2f, -222f), V(4f, -207f), V(40f, -206f), V(97f, -205f));
            Tyres(2.7f, V(-3f, -206f), V(-2f, -182f));
            foreach (var (x, z, a) in new[] { (3.4f, -170f, 90f), (3.4f, -116f, 90f), (-10f, -107f, 180f), (12f, -107f, 0f), (3f, -60f, 90f), (-12f, -14f, 180f), (26f, -14f, 0f), (-30f, 67f, 180f), (3f, 74f, 90f), (30f, 67f, 0f), (2.4f, 124f, 90f), (2.4f, 146f, 90f) })
                Paint(under, x, z, 2.6f, 13, white, a, 4.2f);
            Line(43f, -93.4f, 77f, -93.4f, yellow);
            Line(41.4f, -90f, 41.4f, -66f, yellow);
            Line(34f, 16.6f, 46f, 16.6f, yellow);
            Line(-91.4f, 90f, -91.4f, 78f, yellow, 0.9f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f * Mathf.Deg2Rad;
                Paint(under, -50f + Mathf.Cos(a) * 8.2f, -40f + Mathf.Sin(a) * 8.2f, 1.1f, 15, yellow, i * 15f + 90f, 2.2f);
            }

            foreach (Transform t in root)
            {
                Vector3 p = t.position, front = t.forward;
                string n = t.name;
                bool Is(string id) => n.StartsWith(id);
                void Before(List<GroundDecal> list, int cell, float size, float near, float far, float spread, float alpha = 1f)
                {
                    float d = R(near, far), s = R(-spread, spread);
                    Add(list, p.x + front.x * d + front.z * s, p.z + front.z * d - front.x * s, size, cell, alpha);
                }
                if (Is("Kiosk") || Is("Cart"))
                {
                    Before(under, 2, R(1.6f, 2.8f), 2.2f, 3.6f, 1.4f, 0.95f);
                    Before(over, 11, R(1.4f, 2.2f), 2f, 3.4f, 1.8f);
                    Before(over, 4, R(1.4f, 2.2f), 2.2f, 4f, 2.2f);
                    if (rng.NextDouble() < 0.4) Before(over, 7, R(1.2f, 1.8f), 2f, 3f, 1.6f);
                }
                else if (Is("Booth") || Is("Turnstile"))
                {
                    Before(over, 4, R(1.6f, 2.4f), 1f, 2.8f, 1.4f);
                    if (rng.NextDouble() < 0.6) Before(over, 3, R(1.6f, 2.6f), 1f, 3f, 1.6f);
                }
                else if (Is("Swing") || Is("WheelLegs") || Is("BumpPost") || Is("CoastJoint") || Is("CoastGate"))
                {
                    if (rng.NextDouble() < 0.6) Before(over, 5, R(1.3f, 2f), 0.6f, 1.8f, 1.6f);
                    if (rng.NextDouble() < 0.35) Pool(p.x + R(-1.6f, 1.6f), p.z - R(1f, 2.4f), R(1.4f, 2.8f));
                }
                else if (Is("CoastRail"))
                {
                    if (rng.NextDouble() < 0.14) Before(over, 5, R(1.2f, 1.9f), 1.8f, 2.6f, 1.4f);
                    if (rng.NextDouble() < 0.08) Pool(p.x + front.x * 2.6f, p.z + front.z * 2.6f, R(1.6f, 3f));
                }
                else if (Is("Arc"))
                {
                    if (rng.NextDouble() < 0.34) Before(over, new[] { 7, 4, 6, 11 }[rng.Next(4)], R(1.2f, 1.9f), 0.9f, 1.9f, 1.4f);
                }
                else if (Is("FearE_") || Is("FearI_") || Is("FearM_"))
                {
                    if (rng.NextDouble() < 0.26) Before(over, new[] { 6, 4, 6, 7 }[rng.Next(4)], R(1.3f, 2.2f), 0.9f, 1.9f, 1.4f, 0.9f);
                }
                else if (Is("FearGate") || Is("TentArch"))
                {
                    for (int i = 0; i < 4; i++) Before(over, i % 2 == 0 ? 3 : 4, R(1.8f, 2.8f), 1f, 5f, 3.4f);
                }
                else if (Is("Tent_"))
                {
                    if (rng.NextDouble() < 0.4) Before(over, new[] { 3, 4, 8, 11 }[rng.Next(4)], R(1.5f, 2.6f), 1f, 2.4f, 1.4f);
                    if (rng.NextDouble() < 0.3) Before(over, 3, R(1.6f, 2.8f), -3.6f, -1.4f, 1.4f);
                }
                else if (Is("Prize") || Is("Gifts") || Is("BigBear"))
                {
                    if (rng.NextDouble() < 0.25) Before(over, 3, R(1.4f, 2.2f), 1f, 2f, 1.2f);
                }
                else if (Is("Fence_C") || Is("Fence_D") || Is("Div_C") || Is("CoastHill"))
                {
                    if (rng.NextDouble() < 0.6) Before(over, 6, R(1.4f, 2.4f), 0.8f, 1.6f, 1.2f);
                }
                else if (Is("Vending") || Is("Parasol") || Is("ParkBench") || Is("ParkBin"))
                {
                    if (rng.NextDouble() < 0.6) Before(over, new[] { 4, 11, 7, 11 }[rng.Next(4)], R(1.2f, 2f), 0.8f, 1.7f, 0.8f);
                }
            }
            for (int i = 0; i < 9; i++) // следы и конфетти на манеже
            {
                float a = R(0f, 6.283f), r = R(3f, 21f);
                Add(over, TentCenter.x + Mathf.Cos(a) * r, TentCenter.z + Mathf.Sin(a) * r, 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                Add(over, TentCenter.x + Mathf.Sin(a) * r, TentCenter.z + Mathf.Cos(a) * r, R(1.8f, 3f), i % 3 == 0 ? 4 : 3);
            }
            foreach (var (x, z) in new[] { (-7f, -182f), (7f, -206f), (-40f, -182f), (40f, -182f), (-6f, -146f), (6f, -110f), (-60f, -106f), (60f, -108f), (-6.4f, -82f), (6.4f, -56f), (-20f, -14f), (40f, -12f), (90f, -14f), (-28f, 20f), (-28.6f, 40f), (20.4f, 24f), (-50f, 68f), (12f, 66f), (70f, 68f), (-4f, 104f), (-60f, 137f), (60f, 136f), (-30f, 172f), (31f, 180f), (2f, 208f) })
                Add(under, x, z, 1.4f, 12, 1f, 0f);

            // Редкая россыпь
            for (float x = -ParkHalfWidth + 4f; x < ParkHalfWidth; x += 8f)
                for (float z = -ParkHalfLength + 4f; z < ParkHalfLength; z += 8f)
                {
                    float px = x + R(-3.6f, 3.6f), pz = z + R(-3.6f, 3.6f);
                    double kind = rng.NextDouble();
                    var at = new Vector2(px, pz);
                    if (ParkFearArea.Contains(at) || ParkArcadeArea.Contains(at) || ParkPrizeArea.Contains(at))
                    {
                        if (kind < 0.16) Add(over, px, pz, R(1.2f, 1.9f), 4);
                        else if (kind < 0.28) Add(over, px, pz, R(1.2f, 2f), 6);
                        else if (kind < 0.36) Add(over, px, pz, R(1.2f, 1.8f), 7);
                        else if (kind < 0.46) Add(over, px, pz, R(1.4f, 2.2f), 3);
                    }
                    else if (ParkBumperArea.Contains(at))
                    {
                        if (kind < 0.3) Add(over, px, pz, R(1.2f, 1.9f), 5);
                        else if (kind < 0.5) Pool(px, pz, R(1.4f, 2.4f));
                    }
                    else if ((at - new Vector2(TentCenter.x, TentCenter.z)).magnitude < TentRadius)
                        continue;
                    else if (kind < 0.12) Pool(px, pz, R(1.4f, 3f));
                    else if (kind < 0.18) Add(under, px, pz, R(2.2f, 4f), 14, 0.8f);
                    else if (kind < 0.46) Add(over, px, pz, R(2f, 3.4f), 8, 0.95f);
                    else if (kind < 0.54) Add(over, px, pz, R(1.4f, 2.4f), 4);
                    else if (kind < 0.62) Add(over, px, pz, R(1.6f, 2.8f), 3);
                    else if (kind < 0.66) Add(over, px, pz, R(1.2f, 1.9f), 5);
                    else if (kind < 0.71) Add(over, px, pz, R(1.3f, 2.2f), 6);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Свет, трава, окрестности ----------

        private static void DressParkLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = ParkLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.91f, 0.77f); // вечер в брошенном парке
            GameObject blocks = JunkChild(environment, "Pond/WaterBlocks").gameObject; // преграды на воде невидимы и тени не дают
            blocks.SetActive(false);
            BuildJunkContact(environment, look, ParkFolder + "ParkContact.asset");
            blocks.SetActive(true);
            BuildParkSurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceParkPlants(environment));
        }

        private static VolumeProfile ParkLookProfile()
        {
            string path = ParkFolder + "AmusementParkLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.56f);
                color.saturation.Override(6f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.96f, 0.94f, 1.10f, 0f)); // тени чуть лиловые
                tones.highlights.Override(new Vector4(1.02f, 1.0f, 0.96f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За оградой игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildParkSurroundings(Transform root)
        {
            var rng = new System.Random(6120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var big = new List<Vector3>(); // x, z, радиус: здесь не ставим деревья
            void Far(string id, float x, float z, float radius, float yaw = 180f, float scale = 1f)
            {
                Oil(root, Pk + id, new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
                big.Add(new Vector3(x, z, radius));
            }
            foreach (var (x, z) in new[] { (118f, 92f), (-40f, 235f), (62f, 236f) })
                Far("CoastHill", x, z, 11f);
            foreach (var (x, z, yaw) in new[] { (112f, -70f, 200f), (113f, 20f, 160f), (112f, 158f, 190f), (-86f, 232f, 170f), (26f, 232f, 200f) })
                Far("CageWagon", x, z, 5f, yaw);
            foreach (var (x, z) in new[] { (113f, -140f), (112f, -22f), (113f, 196f), (-10f, 233f), (94f, 232f) })
                Far("CartCandy", x, z, 4f, 200f);
            Meat(root, "WaterTower", new Vector3(116f, 0f, 58f), Vector3.back);
            big.Add(new Vector3(116f, 58f, 6f));
            string[] trees = { "Tree_A", "Tree_B", "Tree_C", "Tree_B" };
            void Tree(float x, float z)
            {
                if (big.All(b => (b.x - x) * (b.x - x) + (b.y - z) * (b.y - z) > b.z * b.z))
                    FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.85f, 1.2f));
            }
            // Разросшиеся кусты на газонах парка: низкие, без коллайдеров
            Physics.SyncTransforms();
            for (int i = 0; i < 260; i++)
            {
                float x = R(-100f, 100f), z = R(-172f, 220f);
                var at = new Vector2(x, z);
                bool busy = ParkFearArea.Contains(at) || ParkArcadeArea.Contains(at) || ParkPrizeArea.Contains(at) || ParkBumperArea.Contains(at) || Rect.MinMaxRect(-32f, -4f, 24f, 56f).Contains(at)
                    || ParkRoads.Any(r => r.Contains(at)) || (at - new Vector2(TentCenter.x, TentCenter.z)).magnitude < 35f || (at - new Vector2(-50f, -40f)).magnitude < 12f
                    || Physics.CheckBox(new Vector3(x, 0.8f, z), new Vector3(1.6f, 0.6f, 1.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
                if (!busy)
                    FarmModel(root, "Bush", x, z, R(0f, 360f), R(0.5f, 0.95f));
            }
            for (float z = -ParkHalfLength; z < ParkHalfLength + 6f; z += R(6f, 14f))
                Tree(ParkHalfWidth + R(5f, 13f), z);
            for (float x = -ParkHalfWidth; x < ParkHalfWidth + 6f; x += R(6f, 14f))
                Tree(x, ParkHalfLength + R(5f, 13f));
            for (float s = -ParkHalfLength; s < ParkHalfLength; s += R(5f, 11f))
                foreach (float side in new[] { -1f, 1f })
                    FarmModel(root, "Bush", side * (ParkHalfWidth + R(1.8f, 8f)), s, R(0f, 360f), R(0.6f, 1.05f));
            for (float s = -ParkHalfWidth; s < ParkHalfWidth; s += R(5f, 11f))
                foreach (float side in new[] { -1f, 1f })
                    if (side > 0f || Mathf.Abs(s) > 9f)
                        FarmModel(root, "Bush", s, side * (ParkHalfLength + R(1.8f, 8f)), R(0f, 360f), R(0.6f, 1.05f));
        }

        // Трава пробилась между плитами и густо растёт на газонах. В помещениях, пруду и на манеже её нет
        private static Vector4[] PlaceParkPlants(Transform environment)
        {
            var rng = new System.Random(6264);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);
            var closed = new[] { ParkFearArea, ParkArcadeArea, ParkPrizeArea, ParkGalleryArea, ParkBumperArea }.Select(r => Grow(r, 0.3f)).ToList();
            void Plant(float x, float z, float size, int kind)
            {
                var at = new Vector2(x, z);
                bool outside = Mathf.Abs(x) > ParkHalfWidth || Mathf.Abs(z) > ParkHalfLength;
                if (Mathf.Abs(x) < 6f && z < -ParkHalfLength) return;
                if (!outside && (closed.Any(r => r.Contains(at)) || ParkPondArea.Contains(at) && !ParkIslandArea.Contains(at))) return;
                if (!outside && (at - new Vector2(-50f, -40f)).magnitude < 7f) return;
                if (!outside && (at - new Vector2(TentCenter.x, TentCenter.z)).magnitude < TentRadius + 0.4f) return;
                if (ParkRoads.Any(r => r.Contains(at)) && rng.NextDouble() < 0.82) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread, double dry = 0.55)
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
            for (float x = -MeatGroundX / 2f + 6f; x < MeatGroundX / 2f; x += 6f)
                for (float z = -MeatGroundZ / 2f + 6f; z < MeatGroundZ / 2f; z += 6f)
                {
                    bool outside = Mathf.Abs(x) > ParkHalfWidth || Mathf.Abs(z) > ParkHalfLength;
                    double kind = rng.NextDouble();
                    if (kind > (outside ? 0.95 : 0.66)) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.05) Plant(px, pz, R(0.4f, 0.75f), 2);
                    Tuft(px, pz, rng.Next(3, outside ? 10 : 11), 1.4f);
                }
            return plants.ToArray();
        }
    }
}
