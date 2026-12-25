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
    /// Земля, полы, наклейки, свет, трава и окрестности Мясокомбината. Прежняя плоскость Ground остаётся невидимым коллайдером,
    /// всё остальное — без коллайдеров. Полы лежат на полсантиметра выше земли. Карты смешивания SplatOut (улица) и SplatIn (помещения)
    /// накрывают 270 × 510 м и рисуются скриптом RaidProps/MeatPlant/build_ground.py по той же расстановке, что и генератор.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float MeatGroundX = 270f, MeatGroundZ = 510f; // карта и полоса за оградой, которую видит камера

        private static readonly Rect[] MeatIndoor = // помещения: здесь не растёт трава
        {
            new Rect(-105f, -15f, 210f, 80f), new Rect(-96f, -82f, 81f, 58f), new Rect(15f, -82f, 83f, 58f), new Rect(-60f, 128f, 120f, 97f),
            new Rect(-99.5f, 74f, 80f, 42f), new Rect(-14.5f, -198.5f, 5f, 5f),
        };

        private static Material MeatFloorMaterial(string file, string first, string second, string splat, Vector2 tile, Color tint, Color mud, Color stain, float patches)
        {
            Material material = GroundMaterialAsset(MeatFolder + file, "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(first, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(second, true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(MeatFolder + splat, false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ));
            material.SetVector("_Tile", new Vector4(tile.x, tile.y, 0f, 0f));
            material.SetColor("_Tint", tint);
            material.SetColor("_Mud", mud);
            material.SetColor("_Oil", stain);
            material.SetVector("_Edge", new Vector4(0.08f, 0.45f, 0f, patches));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void MeatFloor(Transform root, string name, Rect area, float height, Material material)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.name = name;
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3(area.center.x, height, area.center.y);
            floor.transform.localScale = new Vector3(area.width / 10f, 1f, area.height / 10f);
            floor.GetComponent<Renderer>().sharedMaterial = material;
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            floor.isStatic = true;
        }

        private static void DressMeatGround(Transform environment, Transform root)
        {
            HideJunkBox(JunkChild(environment, "Ground"));
            DressPuddles(environment, "BloodSlick_", BloodPoolMaterial());
            foreach (SurvivalLife.Raid.AmmoniaTank tank in environment.GetComponentsInChildren<SurvivalLife.Raid.AmmoniaTank>(true))
                SetHazardMaterial(tank, GasGroundMaterial());
            var blood = new Color(0.20f, 0.045f, 0.04f);
            Material street = MeatFloorMaterial("M_MeatStreet.mat", "Earth.png", MeatFolder + "Asphalt2.png", "SplatOut.png", new Vector2(10f, 11f), Color.white,
                new Color(0.68f, 0.64f, 0.61f), new Color(0.15f, 0.075f, 0.065f), 0.26f);
            Material shop = MeatFloorMaterial("M_MeatTile.mat", MeatFolder + "Tile.png", MeatFolder + "Concrete.png", "SplatIn.png", new Vector2(10f, 11f), new Color(0.88f, 0.89f, 0.90f),
                new Color(0.72f, 0.67f, 0.60f), blood, 0.2f);
            Material office = MeatFloorMaterial("M_MeatParquet.mat", MeatFolder + "Parquet.png", MeatFolder + "Concrete.png", "SplatIn.png", new Vector2(3.6f, 11f), Color.white,
                new Color(0.74f, 0.70f, 0.64f), blood, 0.16f);

            MeatFloor(root, "Street", new Rect(-MeatGroundX / 2f, -MeatGroundZ / 2f, MeatGroundX, MeatGroundZ), 0f, street);
            const float up = 0.005f;
            for (int i = 0; i < 4; i++)
                MeatFloor(root, "Floor_" + i, MeatIndoor[i], up, shop);
            MeatFloor(root, "Floor_Corridor", new Rect(-99.5f, 86f, 80f, 18f), up, shop);
            MeatFloor(root, "Floor_Booth", MeatIndoor[5], up, office);
            foreach (Transform room in JunkChild(environment, "AdminBuilding"))
            {
                bool wet = room.Find("Table_0") || room.Find("Lockers_0"); // столовая и раздевалка — плитка
                MeatFloor(root, "Floor_" + room.name, new Rect(room.position.x - 5.5f, room.position.z - 6f, 11f, 12f), up, wet ? shop : office);
            }

            Material decals = GroundMaterialAsset(MeatFolder + "M_MeatDecals.mat", "GroundDecal.shader");
            decals.SetTexture("_BaseMap", GroundTexture(MeatFolder + "MeatDecals.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(decals);
            BuildDecalMeshes(environment, PlaceMeatDecals(environment, root), MeatFolder + "MeatDecals.asset", decals);
        }

        // Ячейки MeatDecals.png: 0–1 лужи крови, 2 волок, 3 брызги, 4 решётка стока, 5 бумаги, 6–7 солома, 8 копыта, 9 кровавые следы,
        // 10 битая плитка, 11 иней, 12 следы колёс, 13 стрелка, 14 кости, 15 вода
        private static List<GroundDecal> PlaceMeatDecals(Transform environment, Transform root)
        {
            var rng = new System.Random(7303);
            var under = new List<GroundDecal>();
            var over = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 1f, float angle = -1f, float length = -1f, float shade = 1f)
            {
                if (Mathf.Abs(x) < MeatHalfWidth - 0.8f && Mathf.Abs(z) < MeatHalfLength - 0.8f)
                    list.Add(new GroundDecal
                    {
                        Position = new Vector2(x, z), Size = new Vector2(length < 0f ? size : length, size), Angle = angle < 0f ? R(0f, 360f) : angle,
                        Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = new Color(shade, shade, shade, alpha),
                    });
            }

            // Ключи и ямы с жижей — игровые места, рядом с ними ничего лишнего
            Vector3[] keep = environment.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("BloodSlick_") || t.name.StartsWith("StashKey_")).Select(t => t.position).ToArray();
            bool Free(float x, float z, float radius) => keep.All(q => (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) > radius * radius);

            foreach (Transform t in root)
            {
                Vector3 p = t.position;
                if (t.name.StartsWith("Carcass_"))
                {
                    if (rng.NextDouble() < 0.75) Add(under, p.x + R(-0.2f, 0.2f), p.z + R(-0.2f, 0.2f), R(1.1f, 2.1f), rng.Next(2), 0.92f);
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-0.8f, 0.8f), p.z + R(-0.8f, 0.8f), R(1.2f, 2f), 3, 0.9f);
                }
                else if (t.name.StartsWith("Grinder"))
                {
                    for (int i = 0; i < 4; i++)
                        Add(i < 2 ? under : over, p.x + R(-2.2f, 2.2f), p.z + R(-2.4f, 2.4f), R(1.8f, 3f), i < 2 ? i : 3, 0.92f);
                    Add(over, p.x + 2.4f, p.z - 1f, 1.6f, 14);
                }
                else if (t.name.StartsWith("Trough"))
                    for (int i = 0; i < 3; i++)
                        Add(over, p.x + R(-2.2f, 2.2f), p.z + R(-1.6f, 0.4f), R(1.3f, 2.2f), 6 + rng.Next(2));
                else if (t.name.StartsWith("ColdLintel"))
                {
                    Add(over, p.x + R(-0.4f, 0.4f), p.z + R(-0.4f, 0.4f), R(2.6f, 3.6f), 11, 0.85f);
                    Add(over, p.x + R(-0.3f, 0.3f), p.z + R(-0.3f, 0.3f), 1.4f, 9, 0.9f, Mathf.Repeat(t.eulerAngles.y + 90f, 360f), 2.4f);
                }
                else if (t.name.StartsWith("Forklift"))
                {
                    Add(under, p.x, p.z + 0.4f, 1.7f, 15, 0.8f);
                    foreach (float s in new[] { -0.5f, 0.5f })
                        Add(over, p.x + s, p.z + 3f, 0.5f, 12, 0.9f, 90f, 3.6f);
                }
                else if (t.name.StartsWith("Column_"))
                {
                    if (rng.NextDouble() < 0.6) Add(over, p.x + R(-1.6f, 1.6f), p.z - R(1.2f, 1.9f), R(1.2f, 2f), 10);
                    if (rng.NextDouble() < 0.4) Add(under, p.x - R(1.3f, 2f), p.z + R(-1.5f, 1.5f), R(1.4f, 2.4f), rng.Next(2), 0.9f);
                }
                else if (t.name.StartsWith("DirectorDesk") || t.name.StartsWith("Desk"))
                    for (int i = 0; i < 2; i++)
                        Add(over, p.x + R(-1.8f, 1.8f), p.z - R(0.9f, 2f), R(1.2f, 1.8f), 5);
                else if (t.name.StartsWith("Table"))
                    Add(over, p.x + 1.4f, p.z + R(-2f, 2f), 1.3f, rng.Next(2) == 0 ? 5 : 10);
                else if (t.name.StartsWith("ColdBlock_") && rng.NextDouble() < 0.5)
                    Add(under, p.x + R(-3f, 3f), p.z - R(4.4f, 5f), R(1.6f, 2.6f), 15, 0.8f);
            }

            // Загоны: солома, копыта, навоз и вода
            foreach (Transform pen in JunkChild(environment, "CattleYard"))
            {
                if (!pen.name.StartsWith("Pen_"))
                    continue;
                Vector3 p = pen.position;
                for (int i = 0; i < 3; i++)
                    if (rng.NextDouble() < 0.7) Add(over, p.x + R(-3.8f, 3.8f), p.z + R(-3.8f, 3.8f), R(1.5f, 3f), 6 + rng.Next(2), 1f, -1f, -1f, R(0.85f, 1.05f));
                for (int i = 0; i < 3; i++)
                    Add(under, p.x + R(-3f, 3f), p.z + R(-3f, 3f), R(1.5f, 2f), 8, 0.85f, -1f, R(2f, 2.8f));
                if (rng.NextDouble() < 0.35) Add(under, p.x + R(-2.5f, 2.5f), p.z + R(-2.5f, 2.5f), R(2f, 3.4f), 15, 0.75f);
            }

            // Цеха и главный зал: решётки стоков по осям, волок и следы к дробилкам и к арене
            foreach (float x in new[] { 26f, 38f, 50f })
                for (float z = -3f; z < 58f; z += 12f)
                    Add(under, x + 1.5f, z, 1.5f, 4, 1f, 0f);
            for (float x = -40f; x <= 40f; x += 20f)
                for (float z = 135f; z < 220f; z += 20f)
                    Add(under, x, z, 1.7f, 4, 1f, 0f);
            for (int i = 0; i < 16; i++)
            {
                float x = R(-52f, 52f), z = R(133f, 219f), a = R(0f, 360f);
                Add(under, x, z, R(1.1f, 1.7f), 2, 0.9f, a, R(3f, 5.5f));
                Add(over, x + R(-1f, 1f), z + R(-1f, 1f), 0.9f, 9, 0.9f, a, 2.4f);
            }
            for (int i = 0; i < 8; i++)
                Add(under, R(18f, 100f), R(-8f, 58f), R(1f, 1.5f), 2, 0.85f, R(60f, 120f), R(3f, 5f));

            // Склад: следы погрузчиков вдоль рядов; двор и стоянка: стрелки въезда
            for (float x = -86.5f; x < -20f; x += 7f)
                for (float z = -76f; z < -28f; z += 7f)
                    if (rng.NextDouble() < 0.45) Add(over, x + (rng.Next(2) * 2 - 1) * 0.55f, z, 0.55f, 12, 0.7f, 90f, R(4f, 6f));
            foreach (var (x, z, a) in new[] { (3f, -207f, 90f), (3f, -178f, 90f), (-20f, -205f, 180f), (24f, -203f, 0f), (4f, -86f, 90f), (-6f, -60f, 180f), (6f, -56f, 0f), (4f, 123f, 90f), (24f, 95f, 0f) })
                Add(under, x, z, 2.6f, 13, 0.9f, a, 4.2f);

            // Яма с отходами
            for (int i = 0; i < 16; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(0f, 6.6f);
                Add(i < 7 ? under : over, 62f + Mathf.Cos(a) * r, 96f + Mathf.Sin(a) * r, R(1.8f, 3f), i < 4 ? rng.Next(2) : i < 7 ? 3 : 14);
            }

            // Редкая россыпь: внутри битая плитка, брызги и бумага, на улице вода и солома у загонов
            for (float x = -MeatHalfWidth + 5f; x < MeatHalfWidth; x += 9f)
                for (float z = -MeatHalfLength + 5f; z < MeatHalfLength; z += 9f)
                {
                    float px = x + R(-4f, 4f), pz = z + R(-4f, 4f);
                    if (!Free(px, pz, 5f) || pz > -165f && pz < -93f)
                        continue;
                    bool inside = MeatIndoor.Any(r => r.Contains(new Vector2(px, pz))), admin = pz > 72f && pz < 118f && px < -18f;
                    double kind = rng.NextDouble();
                    if (admin) { if (kind < 0.5) Add(over, px, pz, R(1.1f, 1.8f), kind < 0.36 ? 5 : 10); }
                    else if (inside)
                    {
                        if (kind < 0.20) Add(over, px, pz, R(1.1f, 2f), 10);
                        else if (kind < 0.30) Add(over, px, pz, R(1.2f, 2.2f), 3, 0.85f);
                        else if (kind < 0.40) Add(under, px, pz, R(1.8f, 3.2f), 15, 0.7f);
                    }
                    else if (kind < 0.16) Add(under, px, pz, R(2.2f, 4f), 15, 0.8f);
                    else if (kind < 0.24) Add(over, px, pz, R(1.2f, 2f), 6);
                    else if (kind < 0.30) Add(over, px, pz, R(1.1f, 1.8f), 10, 0.9f);
                }
            under.AddRange(over);
            return under;
        }

        // ---------- Свет, трава, окрестности ----------

        private static void DressMeatLook(Transform environment, Transform root)
        {
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = MeatLookProfile();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.93f, 0.82f); // холоднее, чем на Свалке: пасмурное утро
            BuildJunkContact(environment, look, MeatFolder + "MeatContact.asset");
            BuildMeatSurroundings(root);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), PlaceMeatPlants(environment));
        }

        private static VolumeProfile MeatLookProfile()
        {
            string path = MeatFolder + "MeatPlantLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            JunkLookProfile();
            AssetDatabase.CopyAsset(JunkLookFolder + "JunkyardLook.asset", path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.58f);
                color.saturation.Override(8f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.88f, 0.98f, 1.12f, 0f));
                tones.highlights.Override(new Vector4(1.02f, 1.01f, 0.97f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // За оградой игрок не бывает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildMeatSurroundings(Transform root)
        {
            var rng = new System.Random(6120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Meat(root, "Chimney", new Vector3(113f, 0f, -52f), Vector3.back);
            Meat(root, "WaterTower", new Vector3(114f, 0f, 62f), Vector3.back);
            string[] trees = { "Tree_A", "Tree_B", "Tree_A", "Tree_C" };
            void Tree(float x, float z)
            {
                if ((x - 113f) * (x - 113f) + (z + 52f) * (z + 52f) > 50f && (x - 114f) * (x - 114f) + (z - 62f) * (z - 62f) > 50f)
                    FarmModel(root, trees[rng.Next(4)], x, z, R(0f, 360f), R(0.9f, 1.25f));
            }
            for (float z = -MeatHalfLength; z < MeatHalfLength + 6f; z += R(5f, 13f))
                Tree(MeatHalfWidth + R(4f, 13f), z);
            for (float x = -MeatHalfWidth; x < MeatHalfWidth + 6f; x += R(5f, 13f))
                Tree(x, MeatHalfLength + R(4f, 13f));
            for (float s = -MeatHalfLength; s < MeatHalfLength; s += R(4f, 9f))
                foreach (float side in new[] { -1f, 1f })
                    FarmModel(root, "Bush", side * (MeatHalfWidth + R(1.6f, 8f)), s, R(0f, 360f), R(0.65f, 1.1f));
            for (float s = -MeatHalfWidth; s < MeatHalfWidth; s += R(4f, 9f))
                foreach (float side in new[] { -1f, 1f })
                    if (side > 0f || Mathf.Abs(s) > 10f)
                        FarmModel(root, "Bush", s, side * (MeatHalfLength + R(1.6f, 8f)), R(0f, 360f), R(0.65f, 1.1f));
        }

        // Трава: у ограды, стен и загонов снаружи помещений, островками по двору и за оградой
        private static Vector4[] PlaceMeatPlants(Transform environment)
        {
            var rng = new System.Random(20262);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();
            Vector3[] keep = environment.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("StashKey_") || t.name.StartsWith("BloodSlick_")).Select(t => t.position).ToArray();
            void Plant(float x, float z, float size, int kind)
            {
                bool outside = Mathf.Abs(x) > MeatHalfWidth || Mathf.Abs(z) > MeatHalfLength;
                if (Mathf.Abs(x) < 6f && (z < -172f || z > 118f && z < 130f)) return; // въезд и ворота зала
                if (!outside && MeatIndoor.Any(r => new Rect(r.x - 0.3f, r.y - 0.3f, r.width + 0.6f, r.height + 0.6f).Contains(new Vector2(x, z)))) return;
                if (keep.Any(q => (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < 14f) || (x - 62f) * (x - 62f) + (z - 96f) * (z - 96f) < 60f) return; // и яма с отходами
                float radius = kind == 2 ? 0.35f : 0.08f;
                if (!Physics.CheckBox(new Vector3(x, 0.6f, z), new Vector3(radius, 0.45f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                    plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.65f, 1.35f), rng.NextDouble() < 0.6 ? 0 : 1);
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
                    bool outside = Mathf.Abs(x) > MeatHalfWidth || Mathf.Abs(z) > MeatHalfLength;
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
