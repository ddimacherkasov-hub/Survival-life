using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>Земля «Карьера-4»: гравий, асфальт, бетон у бункера, котлован, наклейки, свет, трава и степь над скалами.</summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string LabGroundFolder = PropsFolder + "ScienceGround/", LabSplat = LabGroundFolder + "LabSplat.png";
        private const float LabPitDepth = 7.4f;
        private static readonly Rect LabSplatArea = Rect.MinMaxRect(-115f, -115f, 115f, 115f);

        // Бетон под открытым небом: площадка перед гермодверью
        private static readonly Rect[] LabSlabs = { Rect.MinMaxRect(-24f, -33f, 24f, -14.6f) };

        private static Material LabFloor(string file, string first, string second, bool street = false) => SplatFloor(LabSplat, LabSplatArea, file, first, second, street);

        private static void DressScienceGround(WorksSite s)
        {
            Transform environment = s.Environment, root = s.Root;
            HideJunkBox(JunkChild(environment, "Ground"));
            Material street = LabFloor("M_LabStreet.mat", "Quarry/QGravel.png", "MeatPlant/Asphalt2.png", true), slab = LabFloor("M_LabSlab.mat", "Quarry/QGravel.png", "OilDepot/Slab.png", true);
            slab.SetVector("_Tile", new Vector4(10f, 12f, 0f, 0f));
            street.SetVector("_Tile", new Vector4(9f, 11f, 0f, 0f));
            street.SetColor("_Tint", new Color(0.80f, 0.81f, 0.80f));
            slab.SetColor("_Tint", new Color(0.82f, 0.83f, 0.82f));
            PaintSplat(s, LabSplat, LabSplatArea, 1024, 1024, LabRooms, LabRoads(), LabSlabs, null);

            // Улица из четырёх кусков: посередине дыра котлована
            Rect p = LabPit;
            foreach (var (name, area) in new[]
                     {
                         ("Street_W", Rect.MinMaxRect(-LabHalf, -LabHalf, p.xMin, LabHalf)), ("Street_E", Rect.MinMaxRect(p.xMax, -LabHalf, LabHalf, LabHalf)),
                         ("Street_S", Rect.MinMaxRect(p.xMin, -LabHalf, p.xMax, p.yMin)), ("Street_N", Rect.MinMaxRect(p.xMin, p.yMax, p.xMax, LabHalf)),
                     })
                MeatFloor(root, name, area, 0f, street);
            for (int i = 0; i < LabSlabs.Length; i++)
                MeatFloor(root, "Slab_" + (i + 1), LabSlabs[i], 0.005f, slab);
            LabPitWalls(s);

            BuildDecalMeshes(environment, PlaceScienceDecals(s).Where(d => Mathf.Abs(d.Position.x) < LabHalf - d.Size.x * 0.5f && Mathf.Abs(d.Position.y) < LabHalf - d.Size.y * 0.5f &&
                !Rect.MinMaxRect(p.xMin - 2f, p.yMin - 2f, p.xMax + 2f, p.yMax + 2f).Contains(d.Position)).ToList(), LabGroundFolder + "LabDecals.asset", GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader"));
            DressToxicPuddles(s, LabGroundFolder + "LabPuddles.asset");
            DressJunkStashCrates(environment);

            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = RegionLookProfile(LabGroundFolder + "ScienceLook.asset");
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(0.97f, 0.94f, 0.88f); // пасмурно и холодно, как в комиксе
            BuildJunkContact(environment, look, LabGroundFolder + "LabContact.asset");
            LabPitBorder(s); // после теней: у невидимого ограждения её быть не должно
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
                PlaceRegionPlants(s, 11264, LabHalf, LabHalf, LabRooms, LabRoads(), LabSlabs, (x, z, dice) => p.Contains(new Vector2(x, z)) || dice() < 0.35));
            DressJunkWind(environment);
            var wind = new SerializedObject(environment.Find("Wind").GetComponent<WindDrift>());
            wind.FindProperty("halfArea").vector2Value = new Vector2(LabHalf - 1f, LabHalf - 1f);
            wind.ApplyModifiedPropertiesWithoutUndo();
            DressScienceOutskirts(environment, root);
        }

        // ---------- Котлован ----------

        private static void LabPitWalls(WorksSite s)
        {
            Rect p = LabPit;
            string[] cliffs = { "Quarry/Cliff_A", "Quarry/Cliff_B", "Quarry/Cliff_C" };
            // Камера видит северную и восточную стены; остальные две скрыты краем
            int kind = 0;
            void Cliff(Vector3 at, Vector3 facing, float width) =>
                Oil(s.Root, cliffs[kind++ % 3], at + Vector3.down * LabPitDepth, facing, new Vector3(width / 10f, LabPitDepth / 8f, 0.7f));
            for (float x = p.xMin + 4.7f; x < p.xMax + 1f; x += 9.4f)
                Cliff(new Vector3(x, 0f, p.yMax + 0.9f), Vector3.back, 9.8f);
            for (float z = p.yMin + 4.7f; z < p.yMax + 1f; z += 9.4f)
                Cliff(new Vector3(p.xMax + 0.9f, 0f, z), Vector3.left, 9.8f);
            Material bottom = LabFloor("M_LabPit.mat", "Quarry/QGravel.png", "MeatPlant/Asphalt2.png", true);
            bottom.SetColor("_Tint", new Color(0.44f, 0.46f, 0.40f)); // внизу темно: глубину видно сразу
            // Ближние к камере края: каменная кромка, за ней обрыв
            for (float x = p.xMin + 3f; x < p.xMax; x += 5.8f)
                Oil(s.Root, "Quarry/Rim_" + "ABC"[kind++ % 3], new Vector3(x, 0f, p.yMin - 0.5f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.95f, 0.32f, 0.42f));
            for (float z = p.yMin + 3f; z < p.yMax; z += 5.8f)
                Oil(s.Root, "Quarry/Rim_" + "ABC"[kind++ % 3], new Vector3(p.xMin - 0.5f, 0f, z), Quaternion.Euler(0f, 270f, 0f), new Vector3(0.95f, 0.32f, 0.42f));
            MeatFloor(s.Root, "PitBottom", Rect.MinMaxRect(p.xMin - 2f, p.yMin - 2f, p.xMax + 2f, p.yMax + 2f), -LabPitDepth, bottom);
            ToxicPuddle pool = s.Puddle(32f, -69f, (0f, 0f, 4.6f), (-5f, 1.6f, 3.4f), (3.4f, -4f, 3.2f), (-1f, 5f, 2.6f));
            pool.transform.position += Vector3.down * (LabPitDepth - 0.05f);
            foreach (var (id, x, z, yaw) in new[] { (Wk + "Drums", 24.5f, -65.4f, 200f), (Wk + "Drums", 36.6f, -63.8f, 160f), (Wk + "ToxSign", 28f, -63.4f, 190f), ("Quarry/Boulder_A", 38f, -71f, 40f), (Wk + "Drums", 37.6f, -75f, 250f), ("Quarry/Stones_A", 23f, -70f, 0f), ("SalvageCars/Oxide", 28.5f, -74.6f, 130f) })
                Oil(s.Root, id, new Vector3(x, -LabPitDepth, z), Quaternion.Euler(0f, yaw, 0f));
            // Край: камни, блоки, знаки — сверху видно, что дальше нельзя
            foreach (var (id, x, z, yaw) in new[]
                     {
                         ("Quarry/Blocks_A", 15.5f, -58.7f, 180f), ("Quarry/Blocks_A", 19.6f, -58.6f, 184f), (Wk + "Barricade", 30.6f, -58.7f, 180f), (Wk + "Barricade", 35.4f, -58.8f, 176f), ("Quarry/Blocks_B", 39.8f, -58.8f, 170f),
                         (Wk + "Barricade", 42.6f, -63f, 90f), ("Quarry/Blocks_A", 42.6f, -67.6f, 92f), ("Quarry/WarnSign", 42.4f, -71f, 200f), (Wk + "Barricade", 42.6f, -74.4f, 88f),
                         ("Quarry/Stones_A", 11.6f, -63f, 20f), ("Quarry/WarnSign", 11.7f, -67f, 215f), ("Quarry/Stones_B", 11.6f, -72f, 70f), ("Quarry/Stones_A", 11.8f, -77f, 120f), ("Quarry/Stones_B", 20f, -80.4f, 0f), ("Quarry/Stones_A", 31f, -80.4f, 50f),
                     })
                Oil(s.Root, id, new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Невидимый короб над котлованом: ни герой, ни зомби в него не зайдут, а пули и взгляд идут поверх.</summary>
        private static void LabPitBorder(WorksSite s)
        {
            Rect p = LabPit;
            var border = new GameObject("PitBorder") { isStatic = true, layer = IgnoreRaycastLayer };
            border.transform.SetParent(s.Environment, false);
            border.transform.position = new Vector3(p.center.x, 0.5f, p.center.y);
            border.AddComponent<BoxCollider>().size = new Vector3(p.width + 2f, 1f, p.height + 2f);
        }

        // ---------- Наклейки ----------

        private static List<GroundDecal> PlaceScienceDecals(WorksSite s)
        {
            var b = new DecalBrush(11177);
            Color white = new Color(1f, 1f, 1f, 0.62f), yellow = new Color(1f, 0.74f, 0.20f, 0.82f), red = new Color(0.85f, 0.18f, 0.10f, 0.85f);
            // Площадка перед дверью: жёлтый прямоугольник, красная черта, проезд к двери
            b.Line(-6f, -32f, -6f, -20f, yellow, 1.5f);
            b.Line(6f, -32f, 6f, -20f, yellow, 1.5f);
            for (float x = -5f; x <= 5f; x += 2f)
                b.Line(x - 0.8f, -20.4f, x + 0.8f, -18.8f, yellow, 1.1f);
            b.Line(-5f, -13f, 5f, -13f, red, 1.6f);
            b.Line(-3.6f, -4.4f, 3.6f, -4.4f, yellow, 1.5f);
            b.Line(-28f, -80f, -28f, -36f, white, 1.4f, 3f);
            b.Tyres(2.9f, (-28f, -80f), (-28.4f, -30f), (-8f, -26f), (0f, -20f));
            b.Tyres(3.1f, (-40f, -30f), (-40f, 45f), (30f, 46f), (74f, 46f));
            b.Tyres(3.1f, (35f, -28f), (35f, 44f));
            b.Tyres(2.9f, (66f, -52f), (30f, -51f), (29f, -32f));
            b.Tyres(2.7f, (62f, -80f), (56f, -66f), (52f, -54f));
            foreach (var (id, r) in s.Taken)
            {
                float x = r.center.x, z = r.yMin, w = r.width * 0.5f;
                if (id.Contains("Truck") || id.Contains("Bulldozer") || id.Contains("Generator") || id.Contains("Excavator") || id.Contains("Compressor") || id.Contains("Trafo"))
                    for (int i = 0; i < 3; i++) b.Add(b.Under, x + b.R(-w, w), z + b.R(-1.4f, r.height * 0.6f), b.R(1.6f, 3f), b.Pick(2));
                else if (id.Contains("Desk") || id.Contains("Cabinet") || id.Contains("Bunk") || id == Ml + "Console")
                {
                    if (b.Dice() < 0.7) b.Add(b.Over, x + b.R(-1.6f, 1.6f), z - b.R(0.5f, 1.6f), b.R(1.2f, 1.8f), b.Dice() < 0.7 ? 4 : 7);
                }
                else if (id == "Стена" || id == "Бункер")
                {
                    bool alongX = r.width > r.height;
                    float length = Mathf.Max(r.width, r.height);
                    for (float at = b.R(0f, 7f); at < length; at += b.R(6f, 15f))
                        b.Add(b.Over, alongX ? r.xMin + at : r.xMin - b.R(0.8f, 1.6f), alongX ? r.yMin - b.R(0.8f, 1.6f) : r.yMin + at, b.R(1.3f, 2.2f), b.Dice() < 0.65 ? 6 : 7);
                }
            }
            for (float x = -LabHalf + 4f; x < LabHalf; x += 7f)
                for (float z = -LabHalf + 4f; z < LabHalf; z += 7f)
                {
                    float px = x + b.R(-3f, 3f), pz = z + b.R(-3f, 3f);
                    double kind = b.Dice();
                    if (LabRooms.Any(r => r.Contains(new Vector2(px, pz))))
                    {
                        if (kind < 0.2) b.Add(b.Over, px, pz, b.R(1.2f, 1.8f), 4);
                        else if (kind < 0.34) b.Add(b.Over, px, pz, b.R(1.3f, 2.1f), 6);
                        else if (kind < 0.46) b.Add(b.Under, px, pz, b.R(1.6f, 3f), b.Pick(2));
                    }
                    else if (kind < 0.12) b.Add(b.Under, px, pz, b.R(1.6f, 3.2f), b.Pick(2));
                    else if (kind < 0.24) b.Add(b.Under, px, pz, b.R(2.2f, 4f), 14, 0.7f);
                    else if (kind < 0.32) b.Add(b.Over, px, pz, b.R(1.2f, 1.9f), 5);
                    else if (kind < 0.46) b.Add(b.Over, px, pz, b.R(1.3f, 2.3f), 6);
                }
            return b.Done();
        }

        // ---------- За краем карты ----------

        private static void DressScienceOutskirts(Transform environment, Transform root)
        {
            const float far = 85f + 60f;
            Material steppe = LabFloor("M_LabSteppe.mat", "Earth.png", "Earth.png", true);
            MeatFloor(root, "Steppe_N", Rect.MinMaxRect(-far, LabHalf + 1.6f, far, far), QuarryPlateau, steppe);
            MeatFloor(root, "Steppe_E", Rect.MinMaxRect(LabHalf + 1.6f, -far, far, LabHalf + 1.6f), QuarryPlateau, steppe);
            MeatFloor(root, "Steppe_LipN", Rect.MinMaxRect(-far, LabHalf + 0.8f, far, LabHalf + 7f), QuarryPlateau - 1.2f, steppe);
            MeatFloor(root, "Steppe_LipE", Rect.MinMaxRect(LabHalf + 0.8f, -far, LabHalf + 7f, LabHalf + 1.6f), QuarryPlateau - 1.2f, steppe);

            OutskirtsPlan plan = NewOutskirts("LabOutside", 11122, LabGroundFolder + "M_LabStreet.mat", new Color(0.42f, 0.44f, 0.42f, 0.60f),
                new[] { "Quarry/Rock_C", "Quarry/Rock_D", "Quarry/Gravel_B", "Quarry/Compressor", "Quarry/Hopper", "Quarry/Rock_B", "OilDepot/LampMast" },
                new[] { "Quarry/Boulder_A", "Quarry/Boulder_B", "Quarry/Stones_A", "Quarry/Stones_B", "Quarry/Tyres", "Quarry/Pipes", "Quarry/Hedgehog", "SalvageCars/Oxide", "Hospital/TWall_A" });
            plan.HalfWidth = plan.HalfLength = LabHalf;
            plan.Raised = QuarryPlateau;
            plan.TreeStep = 9f;
            plan.LowStep = 9f;
            plan.TallStep = 18f;
            plan.Roads.Add((new Vector2(-28f, -LabHalf), new Vector2(-28f, -LabHalf - 45f), 7f, true));
            plan.Roads.Add((new Vector2(66f, -LabHalf), new Vector2(74f, -LabHalf - 45f), 2.4f, false)); // тропа, по которой пришёл герой
            foreach (Vector3 exit in LabExits)
                Track(plan, MapSide.West, exit.z, -6f);
            for (int i = 0; i < 5; i++) // скалы тянутся дальше углов карты
            {
                string cliff = "Quarry/Cliff_" + "BCA"[i % 3];
                Mark(plan, MapSide.West, LabHalf + 0.9f, 5.5f + i * 10f, cliff, 180f);
                Mark(plan, MapSide.South, LabHalf + 0.9f, 5.5f + i * 10f, cliff, 270f);
            }
            Mark(plan, MapSide.South, -8f, 14f, "Quarry/DumpTruck_A", 80f);
            Mark(plan, MapSide.South, 26f, 13f, "Quarry/Gravel_A", 0f);
            foreach (var (z, away, model, yaw) in new[] { (-62f, 6f, "Quarry/Watchtower", 180f), (-20f, 12f, "Quarry/DumpTruck_B", 250f), (22f, 13f, "Quarry/Excavator", 230f), (56f, 6f, "Quarry/Watchtower", 180f) })
                Mark(plan, MapSide.East, z, away, model, yaw);
            foreach (var (x, away, model, yaw) in new[] { (-60f, 6f, "Quarry/Watchtower", 180f), (-22f, 11f, "Quarry/Trailer_A", 200f), (14f, 13f, "Quarry/Excavator", 150f), (52f, 6f, "Quarry/Watchtower", 180f) })
                Mark(plan, MapSide.North, x, away, model, yaw);
            FinishOutskirts(environment, plan);
        }
    }
}
