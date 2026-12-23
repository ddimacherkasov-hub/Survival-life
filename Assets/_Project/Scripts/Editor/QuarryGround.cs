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
    /// Земля, полы, наклейки, свет, трава и окрестности Старого карьера. Прежняя плоскость Ground остаётся невидимым коллайдером,
    /// всё остальное — без коллайдеров. Карты смешивания QSplatOut (улица) и QSplatIn (полы) накрывают 270 × 510 м
    /// и рисуются скриптом RaidProps/Quarry/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float QuarryPlateau = 7.7f; // верх скал на севере и востоке

        private static readonly Rect QuarryShedArea = Rect.MinMaxRect(-88f, -58f, -72f, -46f), QuarryBoothArea = Rect.MinMaxRect(89f, -51f, 95f, -45f), QuarryCanteenArea = Rect.MinMaxRect(-9f, 34f, 9f, 46f),
            QuarryOfficeArea = Rect.MinMaxRect(-13f, 191f, 13f, 205f), QuarryStoreArea = Rect.MinMaxRect(-50f, 192f, -38f, 200f), QuarryVaultArea = Rect.MinMaxRect(40f, 178f, 64f, 206f);

        private static readonly Vector2[] QuarryMainRoad = { new Vector2(0f, -262f), new Vector2(0f, -222f), new Vector2(30f, -206f), new Vector2(-24f, -194f), new Vector2(0f, -178f), new Vector2(0f, -150f), new Vector2(0f, -80f),
            new Vector2(0f, 6f), new Vector2(-13f, 26f), new Vector2(-13f, 54f), new Vector2(0f, 66f), new Vector2(0f, 100f), new Vector2(0f, 188f) };

        private static float QuarryRoadDistance(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < QuarryMainRoad.Length; i++)
            {
                Vector2 a = QuarryMainRoad[i - 1], d = QuarryMainRoad[i] - a;
                best = Mathf.Min(best, (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
            }
            return best;
        }

        private static Material QuarryFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color wet, float patches)
        {
            Material material = GroundMaterialAsset(QuarryFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(QuarryFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", wet);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material QuarryPaint(string file, string texture)
        {
            Material paint = GroundMaterialAsset(QuarryFolder + file, "GroundDecal.shader");
            paint.SetTexture("_BaseMap", GroundTexture(QuarryFolder + texture, true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(paint);
            return paint;
        }

        private static void DressQuarryGround(Transform environment, Transform root)
        {
            HideJunkBox(JunkChild(environment, "Ground"));
            const string concrete = MeatFolder + "Concrete.png", parquet = MeatFolder + "Parquet.png", sand = QuarryFolder + "QSand.png", gravel = QuarryFolder + "QGravel.png";
            var dust = new Color(0.87f, 0.82f, 0.74f);
            var oil = new Color(0.120f, 0.105f, 0.090f);
            Material pit = QuarryFloorMaterial("M_QuarryPit.mat", sand, gravel, "QSplatOut.png", new Vector2(10f, 8f), new Color(0.98f, 0.96f, 0.93f), dust, oil, 0.26f);
            Material boards = QuarryFloorMaterial("M_QuarryBoards.mat", parquet, sand, "QSplatIn.png", new Vector2(3.6f, 10f), new Color(0.98f, 0.90f, 0.80f), new Color(0.74f, 0.66f, 0.55f), oil, 0.2f);
            Material slab = QuarryFloorMaterial("M_QuarrySlab.mat", concrete, sand, "QSplatIn.png", new Vector2(6f, 10f), new Color(1f, 0.97f, 0.92f), new Color(0.76f, 0.70f, 0.60f), oil, 0.2f);

            const float up = 0.005f, x0 = -MeatGroundX / 2f, x1 = MeatGroundX / 2f, z0 = -MeatGroundZ / 2f, z1 = MeatGroundZ / 2f;
            MeatFloor(root, "Pit", Rect.MinMaxRect(x0, z0, x1, z1), 0f, pit);
            MeatFloor(root, "Floor_Shed", QuarryShedArea, up, slab);
            MeatFloor(root, "Floor_Booth", QuarryBoothArea, up, slab);
            MeatFloor(root, "Floor_Canteen", QuarryCanteenArea, up, boards);
            MeatFloor(root, "Floor_Office", QuarryOfficeArea, up, boards);
            MeatFloor(root, "Floor_Store", QuarryStoreArea, up, boards);
            MeatFloor(root, "Floor_Vault", QuarryVaultArea, up, slab);
            // Верх скал: степь вокруг карьера
            Material steppe = QuarryFloorMaterial("M_QuarrySteppe.mat", "Earth.png", "Earth.png", "QSplatIn.png", new Vector2(10f, 10f), new Color(0.98f, 0.94f, 0.84f), new Color(0.86f, 0.83f, 0.68f), oil, 0.2f);
            MeatFloor(root, "Steppe_N", Rect.MinMaxRect(x0, QuarryHalfLength + 1.6f, x1, z1 + 20f), QuarryPlateau, steppe);
            MeatFloor(root, "Steppe_E", Rect.MinMaxRect(QuarryHalfWidth + 1.6f, z0, x1 + 20f, QuarryHalfLength + 1.6f), QuarryPlateau, steppe);

            MeatFloor(root, "Floor_Mark", new Rect(-7f, 161f, 14f, 14f), up * 1.6f, QuarryPaint("M_QuarryMark.mat", "QMark.png"));
            JunkChild(root, "Floor_Mark").rotation = Quaternion.Euler(0f, 225f, 0f); // знак рейдеров верхом от камеры
            BuildDecalMeshes(environment, PlaceQuarryDecals(environment, root), QuarryFolder + "QuarryDecals.asset", QuarryPaint("M_QuarryDecals.mat", "QDecals.png"));
        }

        // Ячейки QDecals.png: 0–1 грязная вода, 2 масло, 3 галька, 4 камни, 5 болты и ржавчина, 6 битый бетон, 7 стекло, 8 сухая трава,
        // 9 следы сапог, 10 следы шин, 11 гильзы, 12 копоть взрыва, 13 знак рейдеров, 14 следы гусениц, 15 линия краской
        private static List<GroundDecal> PlaceQuarryDecals(Transform environment, Transform root)
        {
            var rng = new System.Random(5177);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length)
            {
                if (Mathf.Abs(x) < QuarryHalfWidth - 1.6f && Mathf.Abs(z) < QuarryHalfLength - 1.2f)
                    list.Add(new GroundDecal
                    {
                        Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle,
                        Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color,
                    });
            }
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float angle = -1f, float length = -1f)
                => Paint(list, x, z, size, cell, new Color(1f, 1f, 1f, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);
            void Track(int cell, float size, float alpha, params Vector2[] path)
            {
                for (int i = 1; i < path.Length; i++)
                {
                    Vector2 d = path[i] - path[i - 1];
                    int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / (size * 1.6f)));
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p = path[i - 1] + d * ((k + 0.5f) / n);
                        if (rng.NextDouble() < 0.86)
                            Add(under, p.x + R(-0.1f, 0.1f), p.y + R(-0.1f, 0.1f), size, cell, alpha * R(0.6f, 1f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f, d.magnitude / n);
                    }
                }
            }
            Vector2 V(float x, float z) => new Vector2(x, z);
            // Самосвалы ездили по серпантину, гусеничные машины — по площадке
            Vector2[] Shift(float x) => QuarryMainRoad.Skip(1).Select(p => p + new Vector2(x, 0f)).ToArray();
            Track(10, 3.4f, 0.9f, Shift(-1.3f));
            Track(10, 3.4f, 0.8f, Shift(1.6f));
            Track(10, 3.4f, 0.8f, V(0f, -88f), V(-40f, -91f), V(-74f, -90f));
            Track(10, 3.4f, 0.8f, V(0f, -90f), V(45f, -89f), V(88f, -90f));
            Track(10, 3.4f, 0.8f, V(45f, -88f), V(46f, -72f), V(58f, -70f), V(78f, -68f));
            Track(10, 2.7f, 0.8f, V(-40f, -90f), V(-46f, -70f), V(-46f, -52f));
            Track(10, 2.7f, 0.8f, V(-90f, -9f), V(0f, -9f), V(90f, -9f));
            Track(10, 2.7f, 0.7f, V(-51f, -8f), V(-51f, 58f));
            Track(10, 2.7f, 0.7f, V(51f, -8f), V(51f, 58f));
            Track(14, 4f, 0.95f, V(-6f, -96f), V(-14f, -106f), V(-32f, -114f), V(-46f, -112f));
            Track(14, 4f, 0.9f, V(-50f, -118f), V(-46f, -132f), V(-20f, -137f), V(10f, -135f));
            Track(14, 4f, 0.95f, V(58f, -96f), V(50f, -104f), V(30f, -118f), V(24f, -134f));
            Track(14, 4f, 0.8f, V(-84f, 92f), V(-40f, 93f), V(-4f, 92f));

            foreach (Transform t in environment.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Dynamite_") && !t.name.EndsWith(JunkModelSuffix) && t.parent.name == "Explosives")
                    Add(under, t.position.x + R(-0.4f, 0.4f), t.position.z + R(-0.4f, 0.4f), R(3f, 4.2f), 12, 0.35f);
            foreach (var (x, z, s) in new[] { (-48f, -54f, 6f), (-70f, -34f, 7f), (24f, -62f, 6f), (14f, -156f, 5f), (-14f, -80f, 6f), (52f, 66f, 6f), (-30f, 124f, 6f), (30f, 134f, 5f), (-4f, 156f, 6f) }) // здесь уже взрывали
            {
                Add(under, x, z, s, 12, 0.85f);
                Add(over, x + R(-1f, 1f), z + R(-1f, 1f), s * 0.7f, 4);
            }
            foreach (var (x, z, a) in new[] { (0f, -170f, 0f), (0f, -26f, 0f), (0f, 72f, 0f), (-46f, -78f, 0f), (-26f, -48f, 0f) })
                Paint(under, x, z, 4.4f, 13, new Color(1f, 1f, 1f, 0.95f), a - 45f, 4.4f); // верхом от камеры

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
                if (Is("DumpTruck") || Is("Excavator") || Is("Bulldozer") || Is("Compressor") || Is("DrillRig") || Is("Generator"))
                {
                    for (int i = 0; i < 3; i++) Before(under, 2, R(1.8f, 3.6f), -3f, 3.4f, 2.4f, 0.95f);
                    Before(over, 5, R(1.6f, 2.6f), 2f, 4.4f, 2.6f);
                    Before(over, 3, R(2.4f, 3.6f), -4f, 5f, 3.4f);
                }
                else if (Is("Cliff_") || Is("Ledge_") || Is("Ridge_"))
                {
                    if (rng.NextDouble() < 0.7) Before(over, rng.NextDouble() < 0.5 ? 4 : 3, R(2f, 3.6f), 1.3f, 3f, 1.8f);
                    if (rng.NextDouble() < 0.5) Before(over, 3, R(2.4f, 3.8f), -3.4f, -1.4f, 1.8f);
                }
                else if (Is("Rock_") || Is("Boulder_") || Is("Gravel_") || Is("Hopper") || Is("Conveyor") || Is("Crusher"))
                {
                    for (int i = 0; i < 2; i++) Before(over, 3 + i, R(2f, 3.4f), 1.6f, 4f, 2.4f);
                }
                else if (Is("Watchtower") || Is("Bags"))
                {
                    Before(over, 11, R(1.6f, 2.6f), -2.4f, -1f, 1.6f);
                    if (Is("Watchtower")) Before(over, 11, R(1.6f, 2.4f), 0.4f, 2f, 1.4f);
                }
                else if (Is("Trailer") || Is("Cant") || Is("MessTable") || Is("Hq") || Is("Laundry"))
                {
                    if (rng.NextDouble() < 0.7) Before(over, new[] { 7, 11, 8, 5 }[rng.Next(4)], R(1.3f, 2.2f), 2f, 3.4f, 2.6f);
                    if (rng.NextDouble() < 0.5) Add(over, p.x + front.x * 2.6f + R(-2f, 2f), p.z + front.z * 2.6f, 0.8f, 9, 0.9f, R(0f, 360f), 2.4f);
                    if (rng.NextDouble() < 0.35) Before(under, rng.Next(2), R(1.4f, 2.6f), 2f, 3.4f, 2f, 0.9f);
                }
                else if (Is("WashStand") || Is("WaterTank"))
                    Before(under, 0, R(1.8f, 2.8f), 0.2f, 1.4f, 0.8f, 0.95f);
                else if (Is("Campfire") || Is("FireDrum"))
                    Add(under, p.x, p.z, Is("Campfire") ? 4.4f : 2.2f, 12, 0.75f);
                else if (Is("Yard_") || Is("Shed") || Is("Fence_"))
                {
                    if (rng.NextDouble() < 0.4) Before(over, new[] { 5, 6, 3, 8 }[rng.Next(4)], R(1.4f, 2.4f), 0.9f, 1.8f, 1.4f);
                }
                else if (Is("Vault"))
                {
                    if (rng.NextDouble() < 0.5) Before(over, new[] { 6, 11, 3 }[rng.Next(3)], R(1.4f, 2.2f), 1f, 1.9f, 1.4f);
                }
            }

            // Редкая россыпь
            for (float x = -QuarryHalfWidth + 4f; x < QuarryHalfWidth; x += 8f)
                for (float z = -QuarryHalfLength + 4f; z < QuarryHalfLength; z += 8f)
                {
                    float px = x + R(-3.6f, 3.6f), pz = z + R(-3.6f, 3.6f);
                    double kind = rng.NextDouble();
                    var at = new Vector2(px, pz);
                    if (QuarryRooms.Any(r => r.Contains(at)))
                    {
                        if (kind < 0.3) Add(over, px, pz, R(1.2f, 1.9f), kind < 0.12 ? 11 : kind < 0.2 ? 7 : 3);
                    }
                    else if (kind < 0.05) Add(under, px, pz, R(1.4f, 3f), rng.Next(2), 0.94f);
                    else if (kind < 0.09) Add(under, px, pz, R(1.6f, 3f), 2, 0.8f);
                    else if (kind < 0.36) Add(over, px, pz, R(2.2f, 4f), 3);
                    else if (kind < 0.52) Add(over, px, pz, R(2f, 3.4f), 4);
                    else if (kind < 0.60) Add(over, px, pz, R(2f, 3.2f), 8, 0.9f);
                    else if (kind < 0.65) Add(over, px, pz, R(1.4f, 2.2f), 11);
                    else if (kind < 0.69) Add(over, px, pz, R(1.2f, 2f), 5);
                    else if (kind < 0.73) Add(over, px, pz, 0.8f, 9, 0.8f, R(0f, 360f), 2.4f);
                }
            under.AddRange(over);
            return under;
        }

        private static Rect[] QuarryRooms => new[] { QuarryShedArea, QuarryBoothArea, QuarryCanteenArea, QuarryOfficeArea, QuarryStoreArea, QuarryVaultArea };

        // ---------- Свет, трава, окрестности ----------

        private static void DressQuarryLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = QuarryLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.92f, 0.79f); // сухой жаркий день, пыль в воздухе
            BuildJunkContact(environment, look, QuarryFolder + "QuarryContact.asset");
            BuildQuarrySurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceQuarryPlants(environment));
        }

        private static VolumeProfile QuarryLookProfile()
        {
            string path = QuarryFolder + "QuarryLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.42f);
                color.saturation.Override(6f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.95f, 0.97f, 1.08f, 0f)); // прохладные тени у жёлтых скал
                tones.highlights.Override(new Vector4(1.03f, 1.0f, 0.95f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За скалами игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildQuarrySurroundings(Transform root)
        {
            var rng = new System.Random(5120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var busy = new List<Vector3>(); // x, z, радиус: здесь не ставим деревья
            void Up(GameObject model) => model.transform.position += Vector3.up * QuarryPlateau;
            void Far(string id, float x, float z, float radius, float yaw)
            {
                Up(QuarryModel(root, id, x, z, yaw));
                busy.Add(new Vector3(x, z, radius));
            }
            // На краю обрыва: брошенная техника и вышки дозорных
            Far("DumpTruck_B", 116f, -118f, 6f, 250f);
            Far("Excavator", 118f, -40f, 7f, 230f);
            Far("DrillRig", 113f, 40f, 4f, 200f);
            Far("Compressor", 114f, 128f, 4f, 160f);
            Far("DumpTruck_A", -52f, 236f, 6f, 200f);
            Far("Excavator", 48f, 238f, 7f, 150f);
            foreach (var (x, z) in new[] { (111f, -170f), (111f, 84f), (-90f, 231f), (2f, 231.5f), (88f, 231f) })
                Far("Watchtower", x, z, 4f, 180f);
            foreach (var (x, z) in new[] { (110.5f, -4f), (-24f, 230.6f), (28f, 230.6f), (110.5f, 170f) })
                Far("RaidFlag", x, z, 3f, 180f);

            string[] trees = { "Tree_A", "Tree_B", "Tree_C", "Tree_B" };
            void Tree(float x, float z)
            {
                if (busy.All(b => (b.x - x) * (b.x - x) + (b.y - z) * (b.y - z) > b.z * b.z))
                    Up(FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.8f, 1.15f)));
            }
            void Bush(float x, float z, bool above)
            {
                GameObject bush = FarmModel(root, "Bush", x, z, R(0f, 360f), R(0.5f, 1f));
                if (above) Up(bush);
            }
            for (float z = -QuarryHalfLength; z < QuarryHalfLength + 6f; z += R(9f, 20f))
                Tree(QuarryHalfWidth + R(7f, 18f), z);
            for (float x = -QuarryHalfWidth; x < QuarryHalfWidth + 6f; x += R(9f, 20f))
                Tree(x, QuarryHalfLength + R(7f, 18f));
            for (float s = -QuarryHalfLength; s < QuarryHalfLength; s += R(6f, 13f))
            {
                Bush(QuarryHalfWidth + R(3.4f, 9f), s, true);
                Bush(-QuarryHalfWidth - R(3.4f, 10f), s, false);
            }
            for (float s = -QuarryHalfWidth; s < QuarryHalfWidth; s += R(6f, 13f))
            {
                Bush(s, QuarryHalfLength + R(3.4f, 9f), true);
                if (Mathf.Abs(s) > 9f)
                    Bush(s, -QuarryHalfLength - R(2.4f, 9f), false);
            }
            // Низкие глыбы за западным бортом и южным забором
            for (float s = -QuarryHalfLength + 8f; s < QuarryHalfLength; s += R(14f, 26f))
                QuarryModel(root, rng.Next(2) == 0 ? "Boulder_A" : "Boulder_B", -QuarryHalfWidth - R(4f, 11f), s, R(0f, 360f), Vector3.one * R(0.8f, 1.3f));
            for (float s = -QuarryHalfWidth + 8f; s < QuarryHalfWidth; s += R(12f, 24f))
                if (Mathf.Abs(s) > 10f)
                    QuarryModel(root, rng.Next(2) == 0 ? "Boulder_A" : "Stones_A", s, -QuarryHalfLength - R(3f, 10f), R(0f, 360f), Vector3.one * R(0.8f, 1.3f));
            // Осыпи у подножия скал и уступов: только вид, ниже колена
            Physics.SyncTransforms();
            for (float s = -QuarryHalfLength + 6f; s < QuarryHalfLength; s += R(5f, 11f))
                QuarryModel(root, rng.Next(3) == 0 ? "Stones_A" : "Talus", QuarryHalfWidth - R(1.6f, 2.2f), s, 270f + R(-8f, 8f), Vector3.one * R(0.8f, 1.2f));
            for (float s = -QuarryHalfWidth + 6f; s < QuarryHalfWidth; s += R(5f, 11f))
                QuarryModel(root, rng.Next(3) == 0 ? "Stones_B" : "Talus", s, QuarryHalfLength - R(1.6f, 2.2f), 180f + R(-8f, 8f), Vector3.one * R(0.8f, 1.2f));
            for (int i = 0; i < 90; i++)
            {
                float x = R(-100f, 100f), z = R(-218f, 218f);
                if (QuarryRooms.All(r => !r.Contains(new Vector2(x, z))) && QuarryRoadDistance(new Vector2(x, z)) > 5f && !Physics.CheckBox(new Vector3(x, 0.8f, z), new Vector3(1.4f, 0.6f, 1.4f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                    QuarryModel(root, rng.Next(2) == 0 ? "Stones_A" : "Stones_B", x, z, R(0f, 360f), Vector3.one * R(0.7f, 1.2f));
            }
        }

        // Сухая трава пучками у камней и стен, гуще на краю обрыва и за бортами. На дороге, площадках и в помещениях её нет
        private static Vector4[] PlaceQuarryPlants(Transform environment)
        {
            var rng = new System.Random(5264);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            void Plant(float x, float z, float size, int kind)
            {
                var at = new Vector2(x, z);
                bool outside = Mathf.Abs(x) > QuarryHalfWidth || Mathf.Abs(z) > QuarryHalfLength;
                if (Mathf.Abs(x) < 6f && z < -QuarryHalfLength) return;
                if (x > QuarryHalfWidth - 1.5f || z > QuarryHalfLength - 1.5f) return; // там скалы: трава стоит на уровне земли
                if (!outside && QuarryRooms.Any(r => at.x > r.xMin - 0.3f && at.x < r.xMax + 0.3f && at.y > r.yMin - 0.3f && at.y < r.yMax + 0.3f)) return;
                if (!outside && QuarryRoadDistance(at) < 4.6f && rng.NextDouble() < 0.9) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread, double dry = 0.86)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.5f, 1.15f), rng.NextDouble() < dry ? 0 : 1);
            }
            foreach (Collider c in environment.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.bounds.min.y > -0.5f && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float s = R(0f, 7f); s < edge; s += R(5f, 15f))
                {
                    bool alongX = rng.NextDouble() < half.x / (half.x + half.z);
                    float side = rng.Next(2) * 2 - 1, off = R(0.15f, 0.6f);
                    if (alongX) Tuft(centre.x + R(-half.x, half.x), centre.z + side * (half.z + off), rng.Next(1, 5), 0.35f);
                    else Tuft(centre.x + side * (half.x + off), centre.z + R(-half.z, half.z), rng.Next(1, 5), 0.35f);
                }
            }
            for (float x = -MeatGroundX / 2f + 6f; x < MeatGroundX / 2f; x += 6f)
                for (float z = -MeatGroundZ / 2f + 6f; z < MeatGroundZ / 2f; z += 6f)
                {
                    bool outside = Mathf.Abs(x) > QuarryHalfWidth || Mathf.Abs(z) > QuarryHalfLength;
                    double kind = rng.NextDouble();
                    if (kind > (outside ? 0.9 : 0.26)) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    Tuft(px, pz, rng.Next(3, outside ? 10 : 8), 1.3f);
                }
            return plants.ToArray();
        }
    }
}
