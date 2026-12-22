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
    /// Земля, полы, наклейки, свет, трава и окрестности Больницы. Прежняя плоскость Ground остаётся невидимым коллайдером,
    /// всё остальное — без коллайдеров. Карты смешивания HSplatOut (улица) и HSplatIn (помещения) накрывают 270 × 510 м
    /// и рисуются скриптом RaidProps/Hospital/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Rect HospYard = new(-40.5f, 35f, 81f, 86f); // внутренний двор: трава и дорожки из плитки

        private static readonly Rect[] HospIndoor = // помещения: здесь не растёт трава
        {
            new Rect(-72f, -116f, 144f, 148f), new Rect(46f, 40f, 54f, 40f), new Rect(46f, 86f, 54f, 32f), new Rect(-100f, 40f, 56f, 76f),
            new Rect(-96f, 128f, 114f, 56f), new Rect(44f, 130f, 58f, 56f), new Rect(-11.5f, -166.5f, 5f, 5f),
        };

        private static Material HospFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color stain, float patches)
        {
            Material material = GroundMaterialAsset(HospFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(HospFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", stain);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressHospGround(Transform environment, Transform root)
        {
            HideJunkBox(JunkChild(environment, "Ground"));
            const string concrete = MeatFolder + "Concrete.png";
            var blood = new Color(0.20f, 0.045f, 0.04f);
            Material street = HospFloorMaterial("M_HospStreet.mat", "Earth.png", MeatFolder + "Asphalt2.png", "HSplatOut.png", new Vector2(10f, 11f), Color.white,
                new Color(0.70f, 0.66f, 0.60f), new Color(0.14f, 0.10f, 0.085f), 0.26f);
            Material yard = HospFloorMaterial("M_HospYard.mat", FarmFolder + "Grass.png", HospFolder + "Paving.png", "HSplatOut.png", new Vector2(9f, 4.8f), Color.white,
                new Color(0.66f, 0.60f, 0.48f), blood, 0.24f);
            Material lino = HospFloorMaterial("M_HospLino.mat", HospFolder + "Lino.png", concrete, "HSplatIn.png", new Vector2(6f, 11f), new Color(0.90f, 0.91f, 0.90f),
                new Color(0.70f, 0.65f, 0.57f), blood, 0.18f);
            Material tile = HospFloorMaterial("M_HospTile.mat", HospFolder + "HTile.png", concrete, "HSplatIn.png", new Vector2(7.2f, 11f), new Color(0.90f, 0.92f, 0.93f),
                new Color(0.72f, 0.67f, 0.60f), blood, 0.18f);

            MeatFloor(root, "Street", new Rect(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ), 0f, street);
            const float up = 0.005f;
            MeatFloor(root, "Floor_Yard", HospYard, up, yard);
            Material[] floors = { lino, tile, tile, tile, tile, lino, lino };
            for (int i = 0; i < floors.Length; i++)
                MeatFloor(root, "Floor_" + i, HospIndoor[i], up, floors[i]);
            foreach (Transform room in JunkChild(environment, "Wards"))
                if (room.name.StartsWith("Operating_")) // операционные — плитка
                {
                    Vector3 w = JunkChild(room, "Wall_1").position, e = JunkChild(room, "Wall_0").position;
                    float x = Mathf.Abs((room.Find("Wall_2") ? room.Find("Wall_2") : room.Find("Wall_3")).position.x - room.position.x);
                    MeatFloor(root, "Floor_" + room.name, Rect.MinMaxRect(room.position.x - x, e.z, room.position.x + x, w.z), up * 1.6f, tile);
                }

            Material pad = GroundMaterialAsset(HospFolder + "M_HospPad.mat", "GroundDecal.shader");
            pad.SetTexture("_BaseMap", GroundTexture(HospFolder + "Helipad.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(pad);
            Vector3 centre = JunkChild(environment, "Helipad/Pad").position;
            MeatFloor(root, "Floor_Helipad", new Rect(centre.x - 12.5f, centre.z - 12.5f, 25f, 25f), up, pad);

            Material decals = GroundMaterialAsset(HospFolder + "M_HospDecals.mat", "GroundDecal.shader");
            decals.SetTexture("_BaseMap", GroundTexture(HospFolder + "HospDecals.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(decals);
            BuildDecalMeshes(environment, PlaceHospDecals(environment, root), HospFolder + "HospDecals.asset", decals);
        }

        // Ячейки HospDecals.png: 0–1 лужи крови, 2 волок, 3 брызги, 4 бумаги, 5 таблетки и шприцы, 6 битая плитка, 7 стекло, 8 листья,
        // 9 кровавые следы, 10 следы колёс каталки, 11 бинты и маски, 12 решётка стока, 13 стрелка, 14 вода, 15 линия краской
        private static List<GroundDecal> PlaceHospDecals(Transform environment, Transform root)
        {
            var rng = new System.Random(4517);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length)
            {
                if (Mathf.Abs(x) < HospHalfWidth - 0.8f && Mathf.Abs(z) < HospHalfLength - 0.8f)
                    list.Add(new GroundDecal
                    {
                        Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle,
                        Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color,
                    });
            }
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float angle = -1f, float length = -1f, float shade = 1f)
                => Paint(list, x, z, size, cell, new Color(shade, shade, shade, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);

            // Стоянка: разметка мест и стрелки въезда
            foreach (float z in new[] { -200f, -190f })
                for (float x = -98.5f; x <= 99f; x += 7f)
                    if (Mathf.Abs(x) > 12f)
                        for (int i = 0; i < 2; i++)
                            Add(under, x, z - 1.3f + i * 2.6f, 1.3f, 15, 0.8f, 90f, 2.7f);
            foreach (var (x, z, a) in new[] { (3f, -206f, 90f), (3f, -176f, 90f), (-3f, -196f, 270f), (3f, -127f, 90f), (-84f, -100f, 90f), (84f, -100f, 90f), (31f, 126f, 90f), (31f, 187f, 90f) })
                Paint(under, x, z, 2.6f, 13, new Color(1f, 1f, 1f, 0.9f), a, 4.2f);

            // Цветные линии на полу корпуса: к операционным, палатам и лаборатории
            var red = new Color(0.86f, 0.30f, 0.26f, 0.85f);
            var blue = new Color(0.28f, 0.50f, 0.78f, 0.85f);
            var yellow = new Color(0.98f, 0.78f, 0.26f, 0.85f);
            for (float z = -112f; z < 28f; z += 4f)
            {
                Paint(under, -0.5f, z, 1.3f, 15, red, 90f, 4.05f);
                Paint(under, 0f, z, 1.3f, 15, blue, 90f, 4.05f);
                Paint(under, 0.5f, z, 1.3f, 15, yellow, 90f, 4.05f);
            }
            for (float x = -68f; x < 70f; x += 4f)
                if (Mathf.Abs(x) > 2.5f)
                {
                    Paint(under, x, HospCrossCorridors[0], 1.3f, 15, blue, 0f, 4.05f);
                    Paint(under, x, HospCrossCorridors[1], 1.3f, 15, red, 0f, 4.05f);
                }
            for (float x = -92f; x < 16f; x += 4f)
                Paint(under, x, 156f, 1.3f, 15, yellow, 0f, 4.05f);

            foreach (Transform t in root)
            {
                Vector3 p = t.position;
                string n = t.name;
                if (n.StartsWith("Bed_B") || n.StartsWith("Cot_B"))
                {
                    if (rng.NextDouble() < 0.7) Add(under, p.x + R(-0.5f, 0.5f), p.z - R(0.7f, 1.2f), R(1f, 1.9f), rng.Next(2), 0.92f);
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-1.2f, 1.2f), p.z - R(0.8f, 1.6f), R(1.1f, 1.7f), 11);
                }
                else if (n.StartsWith("Bed_A"))
                {
                    if (rng.NextDouble() < 0.5) Add(over, p.x + R(-1f, 1f), p.z - R(0.8f, 1.5f), R(1f, 1.5f), rng.Next(2) == 0 ? 11 : 4);
                }
                else if (n.StartsWith("MedShelf") || n.StartsWith("PharmShelf"))
                {
                    bool alongX = Mathf.Abs(t.forward.z) > 0.7f;
                    if (rng.NextDouble() < 0.45) Add(over, p.x + (alongX ? R(-1f, 1f) : -R(0.9f, 1.6f)), p.z + (alongX ? -R(0.9f, 1.6f) : R(-1f, 1f)), R(1.2f, 1.8f), rng.NextDouble() < 0.7 ? 5 : 7);
                }
                else if (n.StartsWith("OpTable") || n.StartsWith("Autopsy"))
                {
                    Add(under, p.x + R(-0.6f, 0.6f), p.z + R(-0.8f, 0.8f), R(2.4f, 3.2f), 0, 0.92f);
                    Add(over, p.x + R(-1.4f, 1.4f), p.z + R(-1.4f, 1.4f), R(1.8f, 2.4f), 3, 0.9f);
                    Add(over, p.x - R(1f, 1.8f), p.z + R(-1.5f, 1.5f), 1.5f, rng.Next(2) == 0 ? 5 : 11);
                }
                else if (n.StartsWith("Gurney"))
                {
                    if (rng.NextDouble() < 0.6) Add(under, p.x, p.z + R(-0.6f, 0.6f), R(1.2f, 1.9f), 1, 0.92f);
                    if (rng.NextDouble() < 0.6) Add(over, p.x, p.z + (rng.Next(2) * 2 - 1) * 2.6f, 1.2f, 10, 0.8f, 90f, 3.6f);
                }
                else if (n.StartsWith("RecDesk"))
                    for (int i = 0; i < 5; i++)
                        Add(over, p.x + R(-4.5f, 4.5f), p.z - R(1f, 2.4f), R(1.3f, 1.9f), rng.NextDouble() < 0.7 ? 4 : 7);
                else if (n.StartsWith("Chairs"))
                    Add(over, p.x + R(-2f, 2f), p.z - R(0.9f, 1.6f), 1.5f, rng.Next(2) == 0 ? 4 : 11);
                else if (n.StartsWith("Entrance"))
                    for (int i = 0; i < 7; i++)
                        Add(over, p.x + R(-3.4f, 3.4f), p.z + R(-2f, 2f), R(1.4f, 2.3f), 7);
                else if (n.StartsWith("LabBench") || n.StartsWith("Island") || n.StartsWith("Hood"))
                {
                    if (rng.NextDouble() < 0.5) Add(over, p.x + R(-1.6f, 1.6f) - (n.StartsWith("Hood") ? 1.4f : 0f), p.z + R(-1.4f, 1.4f), R(1.2f, 1.8f), rng.NextDouble() < 0.5 ? 7 : rng.Next(2) == 0 ? 4 : 5);
                }
                else if (n.StartsWith("Tree_"))
                    for (int i = 0; i < 4; i++)
                        Add(over, p.x + R(-2.6f, 2.6f), p.z + R(-2.6f, 2.6f), R(1.7f, 2.6f), 8, 1f, -1f, -1f, R(0.85f, 1.05f));
                else if (n.StartsWith("Ambulance"))
                {
                    Add(under, p.x + R(-0.6f, 0.6f), p.z + R(2.6f, 3.6f), R(1.5f, 2.4f), rng.Next(2), 0.9f);
                    Add(over, p.x + R(-2.2f, 2.2f), p.z + R(-1f, 4f), 1.6f, 11);
                }
                else if (n.StartsWith("InfP_") && rng.NextDouble() < 0.4)
                    Add(over, p.x + R(-1.5f, 1.5f), p.z - R(0.7f, 1.5f), R(1.2f, 1.9f), 7);
            }

            // Морг и инфекционное: стоки, волок к холодильникам
            for (float x = 53f; x < 96f; x += 10f)
                foreach (float z in new[] { 46f, 60f, 74f })
                    Add(under, x, z, 1.5f, 12, 1f, 0f);
            for (int i = 0; i < 6; i++)
                Add(under, R(76f, 92f), R(46f, 74f), R(1f, 1.5f), 2, 0.9f, R(-20f, 20f) + 360f, R(3f, 5f));
            foreach (float x in new[] { -86f, -58f })
                for (float z = 44f; z < 114f; z += 14f)
                    Add(under, x, z, 1.4f, 12, 1f, 0f);

            // Коридоры корпуса: следы каталок, волок, кровавые следы; у операционных гуще
            foreach (var c in HospCorridors)
                for (float z = -112f; z < 28f; z += 6f)
                {
                    double kind = rng.NextDouble();
                    float x = c.x + R(-c.half + 0.7f, c.half - 0.7f), dz = z + R(-2f, 2f);
                    double more = z > -6f ? 0.15 : 0;
                    if (kind < 0.18) Add(over, x, dz, 1.2f, 10, 0.75f, 90f, R(4f, 6f));
                    else if (kind < 0.27 + more) Add(under, x, dz, R(1f, 1.4f), 2, 0.9f, R(75f, 105f), R(3f, 5f));
                    else if (kind < 0.36 + more) Add(over, x, dz, 0.8f, 9, 0.9f, R(80f, 100f), 2.4f);
                    else if (kind < 0.50 + more) Add(over, x, dz, R(1.3f, 1.9f), 4);
                    else if (kind < 0.60 + more) Add(over, x, dz, R(1.3f, 2f), 6);
                }

            // Редкая россыпь: внутри бумага, плитка, стекло, вода; на улице вода и листья; во дворе листья
            for (float x = -HospHalfWidth + 5f; x < HospHalfWidth; x += 8f)
                for (float z = -HospHalfLength + 5f; z < HospHalfLength; z += 8f)
                {
                    float px = x + R(-3.6f, 3.6f), pz = z + R(-3.6f, 3.6f);
                    var at = new Vector2(px, pz);
                    double kind = rng.NextDouble();
                    if (HospYard.Contains(at)) { if (kind < 0.7) Add(over, px, pz, R(1.8f, 2.8f), 8, 1f, -1f, -1f, R(0.85f, 1.05f)); }
                    else if (HospIndoor.Any(r => r.Contains(at)))
                    {
                        if (kind < 0.14) Add(over, px, pz, R(1.2f, 2f), 6);
                        else if (kind < 0.26) Add(over, px, pz, R(1.2f, 1.8f), 4);
                        else if (kind < 0.33) Add(over, px, pz, R(1.2f, 1.8f), 11);
                        else if (kind < 0.40) Add(over, px, pz, R(1.2f, 2f), 3, 0.85f);
                        else if (kind < 0.48) Add(under, px, pz, R(1.8f, 3.2f), 14, 0.65f);
                    }
                    else if (kind < 0.18) Add(under, px, pz, R(2.2f, 4f), 14, 0.8f);
                    else if (kind < 0.34) Add(over, px, pz, R(1.6f, 2.6f), 8, 0.9f);
                    else if (kind < 0.42 && pz < -124f) Add(over, px, pz, R(1.2f, 1.8f), 11);
                    else if (kind < 0.46) Add(over, px, pz, R(1.2f, 1.8f), 6, 0.9f);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Свет, трава, окрестности ----------

        private static void DressHospLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = HospLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(0.97f, 0.95f, 0.88f); // холоднее Мясокомбината: больничный дневной свет
            BuildJunkContact(environment, look, HospFolder + "HospContact.asset");
            BuildHospSurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceHospPlants(environment));
        }

        private static VolumeProfile HospLookProfile()
        {
            string path = HospFolder + "HospitalLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.55f);
                color.saturation.Override(6f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.88f, 1.02f, 1.08f, 0f));
                tones.highlights.Override(new Vector4(1.0f, 1.02f, 0.98f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За оградой игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildHospSurroundings(Transform root)
        {
            var rng = new System.Random(5120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Meat(root, "Chimney", new Vector3(113f, 0f, 102f), Vector3.back); // труба котельной
            Meat(root, "WaterTower", new Vector3(114f, 0f, -60f), Vector3.back);
            string[] trees = { "Tree_A", "Tree_B", "Tree_C", "Tree_B" };
            void Tree(float x, float z)
            {
                if ((x - 113f) * (x - 113f) + (z - 102f) * (z - 102f) > 50f && (x - 114f) * (x - 114f) + (z + 60f) * (z + 60f) > 50f)
                    FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.9f, 1.25f));
            }
            for (float z = -HospHalfLength; z < HospHalfLength + 6f; z += R(5f, 12f))
                Tree(HospHalfWidth + R(4f, 13f), z);
            for (float x = -HospHalfWidth; x < HospHalfWidth + 6f; x += R(5f, 12f))
                Tree(x, HospHalfLength + R(4f, 13f));
            for (float s = -HospHalfLength; s < HospHalfLength; s += R(4f, 9f))
                foreach (float side in new[] { -1f, 1f })
                    FarmModel(root, "Bush", side * (HospHalfWidth + R(1.6f, 8f)), s, R(0f, 360f), R(0.65f, 1.1f));
            for (float s = -HospHalfWidth; s < HospHalfWidth; s += R(4f, 9f))
                foreach (float side in new[] { -1f, 1f })
                    if (side > 0f || Mathf.Abs(s) > 10f)
                        FarmModel(root, "Bush", s, side * (HospHalfLength + R(1.6f, 8f)), R(0f, 360f), R(0.65f, 1.1f));
        }

        // Трава: у ограды и стен снаружи помещений, островками по двору, густо в саду и за оградой
        private static Vector4[] PlaceHospPlants(Transform environment)
        {
            var rng = new System.Random(20263);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            Rect[] indoor = HospIndoor.Select(r => new Rect(r.x - 0.3f, r.y - 0.3f, r.width + 0.6f, r.height + 0.6f)).ToArray();
            bool Path(float x, float z) // дорожки двора
            {
                float r = Mathf.Sqrt(x * x + (z - 78f) * (z - 78f));
                return Mathf.Abs(x) < 3f || Mathf.Abs(z - 78f) < 1.8f || r < 7.4f || z < 38f || z > 118f;
            }
            Vector3[] floors = environment.GetComponentsInChildren<Transform>(true) // у палаток и беседок свой дощатый пол
                .Where(t => t.name.StartsWith("Tent_Open") || t.name == "Gazebo").Select(t => t.position).ToArray();
            void Plant(float x, float z, float size, int kind)
            {
                if (floors.Any(q => Mathf.Abs(q.x - x) < 3.8f && Mathf.Abs(q.z - z) < 4.8f)) return;
                bool outside = Mathf.Abs(x) > HospHalfWidth || Mathf.Abs(z) > HospHalfLength;
                if (Mathf.Abs(x) < 6f && (z < -172f || z > -174f && z < -112f)) return; // въезд и вход в корпус
                if (!outside && (indoor.Any(r => r.Contains(new Vector2(x, z))) || (x - 10f) * (x - 10f) + (z - 208f) * (z - 208f) < 150f)) return; // и вертолётная площадка
                if (HospYard.Contains(new Vector2(x, z)) && Path(x, z) && rng.NextDouble() < 0.75) return;
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread, double green = 0.6)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.65f, 1.35f), rng.NextDouble() < green ? 0 : 1);
            }
            foreach (Collider c in environment.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != "Ground" && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float s = R(0f, 4f); s < edge; s += R(3.5f, 12f))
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
                    bool outside = Mathf.Abs(x) > HospHalfWidth || Mathf.Abs(z) > HospHalfLength;
                    double kind = rng.NextDouble();
                    if (kind > (outside ? 0.95 : 0.36)) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.05) Plant(px, pz, R(0.4f, 0.75f), 2);
                    Tuft(px, pz, rng.Next(3, outside ? 11 : 7), 1.1f);
                }
            for (float x = HospYard.xMin + 1f; x < HospYard.xMax; x += 2.6f)
                for (float z = HospYard.yMin + 1f; z < HospYard.yMax; z += 2.6f)
                {
                    float px = x + R(-1.2f, 1.2f), pz = z + R(-1.2f, 1.2f);
                    if (rng.NextDouble() < 0.05 && !Path(px, pz)) Plant(px, pz, R(0.4f, 0.7f), 2);
                    if (rng.NextDouble() < 0.6) Tuft(px, pz, rng.Next(2, 6), 0.9f, 0.85);
                }
            return plants.ToArray();
        }
    }
}
