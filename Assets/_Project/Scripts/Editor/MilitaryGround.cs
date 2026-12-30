using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Земля Военного сектора: асфальт дорог, плац, взлётная полоса с разметкой, полы, наклейки, свет, трава, окрестности.
    /// Карту смешивания рисует PaintSplat (IndustrialGround.cs) по расстановке.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MilGroundFolder = PropsFolder + "MilitaryGround/", MilSplatPath = MilGroundFolder + "MilSplat.png";
        private static readonly Rect MilSplatArea = Rect.MinMaxRect(-180f, -255f, 180f, 255f);

        // Бетон под открытым небом: плац, стоянки, полоса, площадки складов
        private static readonly Rect[] MilSlabs =
        {
            Rect.MinMaxRect(-46f, -162f, 46f, -70f), Rect.MinMaxRect(-60f, -50f, 60f, 2f), Rect.MinMaxRect(68f, -48f, 136f, -4f), Rect.MinMaxRect(-149f, MilRunwayFrom, 149f, MilRunwayTo),
            Rect.MinMaxRect(-62f, 10f, -40f, 94f), Rect.MinMaxRect(40f, 10f, 62f, 94f), Rect.MinMaxRect(46f, 162f, 130f, 200f), Rect.MinMaxRect(-46f, 162f, -18f, 200f), Rect.MinMaxRect(-30f, -205f, 26f, -174f),
        };

        private static Material MilFloor(string file, string first, string second, bool street) => SplatFloor(MilSplatPath, MilSplatArea, file, first, second, street);

        private static void DressMilitaryGround(WorksSite s)
        {
            Transform environment = s.Environment, root = s.Root;
            HideJunkBox(JunkChild(environment, "Ground"));
            Material street = MilFloor("M_MilStreet.mat", "Earth.png", "MeatPlant/Asphalt2.png", true), slab = MilFloor("M_MilSlab.mat", "Earth.png", "OilDepot/Slab.png", true);
            slab.SetVector("_Tile", new Vector4(10f, 12f, 0f, 0f));
            slab.SetColor("_Tint", new Color(0.86f, 0.88f, 0.84f));
            street.SetColor("_Tint", new Color(0.86f, 0.90f, 0.82f));
            PaintSplat(s, MilSplatPath, MilSplatArea, 1024, 2048, MilRooms, MilRoads(), MilSlabs, null);
            MeatFloor(root, "Street", Rect.MinMaxRect(-MilHalfWidth, -MilHalfLength, MilHalfWidth, MilHalfLength), 0f, street);
            for (int i = 0; i < MilSlabs.Length; i++)
                MeatFloor(root, "Slab_" + (i + 1), MilSlabs[i], 0.005f, slab);

            Material decals = GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader");
            BuildDecalMeshes(environment, PlaceMilitaryDecals(s).Where(d => MilUnderRooms.Any(r => r.Contains(d.Position)) || Mathf.Abs(d.Position.x) < MilHalfWidth - d.Size.x * 0.5f && Mathf.Abs(d.Position.y) < MilHalfLength - d.Size.y * 0.5f).ToList(), MilGroundFolder + "MilDecals.asset", decals);
            DressToxicPuddles(s, MilGroundFolder + "MilPuddles.asset");
            DressJunkStashCrates(environment);

            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = RegionLookProfile(MilGroundFolder + "MilitaryLook.asset");
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(1f, 0.93f, 0.80f);
            BuildJunkContact(environment, look, MilGroundFolder + "MilContact.asset");
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
                PlaceRegionPlants(s, 9264, MilHalfWidth, MilHalfLength, MilRooms, MilRoads(), MilSlabs, (x, z, dice) => false));
            DressJunkWind(environment);
            var wind = new SerializedObject(environment.Find("Wind").GetComponent<WindDrift>());
            wind.FindProperty("halfArea").vector2Value = new Vector2(MilHalfWidth - 1f, MilHalfLength - 1f);
            wind.ApplyModifiedPropertiesWithoutUndo();
            DressMilitaryOutskirts(environment);
        }

        /// <summary>Кисть для наклеек на землю: ячейки TDecals.png перечислены в IndustrialGround.cs.</summary>
        private sealed class DecalBrush
        {
            public readonly List<GroundDecal> Under = new List<GroundDecal>(), Over = new List<GroundDecal>();
            private readonly System.Random rng;

            public DecalBrush(int seed) => rng = new System.Random(seed);

            public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            public double Dice() => rng.NextDouble();
            public int Pick(int count) => rng.Next(count);

            public void Paint(List<GroundDecal> list, float x, float z, float size, int cell, Color color, float angle, float length) =>
                list.Add(new GroundDecal { Position = new Vector2(x, z), Size = new Vector2(length, size), Angle = angle, Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = color });

            public void Add(List<GroundDecal> list, float x, float z, float size, int cell, float alpha = 0.95f, float angle = -1f, float length = -1f) =>
                Paint(list, x, z, size, cell, new Color(1f, 1f, 1f, alpha), angle < 0f ? R(0f, 360f) : angle, length < 0f ? size : length);

            /// <summary>Линия краской, местами стёртая; dash — пунктир.</summary>
            public void Line(float x0, float z0, float x1, float z1, Color color, float width = 1.3f, float dash = 0f)
            {
                float dx = x1 - x0, dz = z1 - z0, length = Mathf.Sqrt(dx * dx + dz * dz), step = dash > 0f ? dash : Mathf.Max(1.5f, length / Mathf.Max(1, Mathf.RoundToInt(length / 4f)));
                float angle = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                for (float at = step * 0.5f; at < length; at += dash > 0f ? dash * 2f : step)
                    if (rng.NextDouble() < 0.88)
                        Paint(Under, x0 + dx * at / length, z0 + dz * at / length, width, 15, color, angle, step * 1.04f);
            }

            public void Tyres(float size, params (float x, float z)[] path)
            {
                for (int i = 1; i < path.Length; i++)
                {
                    var from = new Vector2(path[i - 1].x, path[i - 1].z);
                    Vector2 d = new Vector2(path[i].x, path[i].z) - from;
                    int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / 4.5f));
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p = from + d * ((k + 0.5f) / n);
                        if (rng.NextDouble() < 0.75)
                            Add(Under, p.x + R(-0.12f, 0.12f), p.y + R(-0.12f, 0.12f), size, 10, R(0.45f, 0.9f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f, d.magnitude / n);
                    }
                }
            }

            public List<GroundDecal> Done()
            {
                Under.AddRange(Over);
                return Under;
            }
        }

        private static List<GroundDecal> PlaceMilitaryDecals(WorksSite s)
        {
            var b = new DecalBrush(9177);
            Color white = new Color(1f, 1f, 1f, 0.80f), yellow = new Color(1f, 0.74f, 0.20f, 0.88f), red = new Color(0.85f, 0.18f, 0.10f, 0.85f);

            // Дороги и плац: разметка для строя, круг в середине
            b.Line(0f, -222f, 0f, -164f, white, 1.5f, 3f);
            b.Line(0f, -52f, 0f, 14f, white, 1.5f, 3f);
            foreach (float x in new[] { -51f, 51f })
                b.Line(x, 12f, x, 120f, white, 1.5f, 3f);
            Rect p = MilSlabs[0];
            b.Line(p.xMin + 3f, p.yMin + 3f, p.xMax - 3f, p.yMin + 3f, yellow);
            b.Line(p.xMin + 3f, p.yMax - 3f, p.xMax - 3f, p.yMax - 3f, yellow);
            b.Line(p.xMin + 3f, p.yMin + 3f, p.xMin + 3f, p.yMax - 3f, yellow);
            b.Line(p.xMax - 3f, p.yMin + 3f, p.xMax - 3f, p.yMax - 3f, yellow);
            foreach (float z in new[] { -148f, -140f, -132f, -104f, -96f })
                foreach (float side in new[] { -1f, 1f })
                    b.Line(side * 10f, z, side * 38f, z, white, 1f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f;
                b.Paint(b.Under, Mathf.Cos(a) * 9f, -120f + Mathf.Sin(a) * 9f, 1.3f, 15, yellow, a * Mathf.Rad2Deg + 90f, 2.4f);
            }
            // Места машин
            foreach (var (_, x, z, _) in MilParking)
                foreach (float side in new[] { -4.4f, 4.4f })
                    b.Line(x + side, z - 5f, x + side, z + 5f, white);
            // Полоса: осевая, край, «зебра» на концах
            float mid = (MilRunwayFrom + MilRunwayTo) * 0.5f;
            b.Line(-128f, mid, 128f, mid, white, 2.2f, 6f);
            foreach (float z in new[] { MilRunwayFrom + 1.4f, MilRunwayTo - 1.4f })
                b.Line(-146f, z, 146f, z, white, 1.6f);
            foreach (float x in new[] { -140f, 140f })
                for (float z = MilRunwayFrom + 3.6f; z < MilRunwayTo - 3f; z += 2.4f)
                    b.Line(x - 6f, z, x + 6f, z, white, 1.9f);
            // Склады: жёлтые проходы; перед запертым — красная черта
            foreach (Rect hall in new[] { MilStoreA, MilStoreC })
                foreach (float dz in new[] { -3f, 3f })
                    b.Line(hall.xMin + 2f, 51f + dz, hall.xMax - 2f, 51f + dz, yellow);
            foreach (float x in new[] { -4f, 4f })
                b.Line(x, MilStoreB.yMin + 2f, x, 50f, yellow);
            b.Line(-8f, MilStoreB.yMin - 3f, 8f, MilStoreB.yMin - 3f, red, 2f);
            b.Line(MilLift.x - 3f, MilLift.z - 4f, MilLift.x + 3f, MilLift.z - 4f, red, 2f);
            foreach (var (z, gaps) in MilDividers)
                foreach (var (x, _) in gaps)
                    b.Paint(b.Under, x, z - 6f, 2.6f, 13, white, 90f, 4.2f);

            b.Tyres(2.7f, (-1f, -220f), (-1.4f, -160f));
            foreach (float z in new[] { -166f, -54f, 8f, 100f })
                b.Tyres(3.1f, (-146f, z), (146f, z));
            foreach (float x in new[] { -134f, 134f })
                b.Tyres(3.1f, (x, -166f), (x, 104f));
            b.Tyres(2.7f, (0f, -54f), (1f, 14f));
            foreach (float x in new[] { -51f, 51f })
                b.Tyres(2.9f, (x, 8f), (x * 1.01f, 124f));
            b.Tyres(3.4f, (-120f, 144f), (-90f, 137f), (-70f, 138f)); // след упавшего самолёта
            b.Tyres(3.4f, (-122f, 141f), (-92f, 134f), (-68f, 135f));

            foreach (var (id, r) in s.Taken)
            {
                float x = r.center.x, z = r.yMin, w = r.width * 0.5f;
                if (id.Contains("Truck") || id.Contains("Tanker") || id == Ml + "FuelPump" || id.Contains("Generator"))
                {
                    for (int i = 0; i < 3; i++) b.Add(b.Under, x + b.R(-w, w), z + b.R(-1.4f, r.height * 0.6f), b.R(1.6f, 3f), b.Pick(2));
                }
                else if (id.Contains("AmmoCrates") || id == Ml + "ShellRack" || id == Ml + "LongCrate" || id == Ml + "WeaponRack")
                {
                    if (b.Dice() < 0.5) b.Add(b.Over, x + b.R(-w, w), z - b.R(0.5f, 1.4f), b.R(1.1f, 1.8f), b.Dice() < 0.6 ? 5 : 4);
                }
                else if (id.Contains("Desk") || id.Contains("Cabinet") || id == Ml + "Bunk" || id == Ml + "BunkX" || id == Ml + "Console")
                {
                    if (b.Dice() < 0.7) b.Add(b.Over, x + b.R(-1.6f, 1.6f), z - b.R(0.5f, 1.6f), b.R(1.2f, 1.8f), b.Dice() < 0.7 ? 4 : 7);
                }
                else if (id == Ml + "JetWreck" || id == "Hospital/Heli")
                {
                    for (int i = 0; i < 9; i++) b.Add(b.Over, x + b.R(-6f, 6f), r.center.y + b.R(-5f, 5f), b.R(1.6f, 3f), new[] { 5, 6, 0, 1 }[b.Pick(4)]);
                }
                else if (id == Ml + "Crater")
                {
                    for (int i = 0; i < 4; i++) b.Add(b.Over, x + b.R(-2.6f, 2.6f), r.center.y + b.R(-2.6f, 2.6f), b.R(1.4f, 2.4f), 6);
                }
                else if (id == "Стена")
                {
                    bool alongX = r.width > r.height;
                    float length = Mathf.Max(r.width, r.height);
                    for (float at = b.R(0f, 7f); at < length; at += b.R(6f, 15f))
                        b.Add(b.Over, alongX ? r.xMin + at : r.xMin - b.R(0.8f, 1.6f), alongX ? r.yMin - b.R(0.8f, 1.6f) : r.yMin + at, b.R(1.3f, 2.2f), b.Dice() < 0.65 ? 6 : 7);
                }
                else if (id == "Мешки" && b.Dice() < 0.6)
                    b.Add(b.Over, x + b.R(-w, w), z - b.R(0.8f, 1.4f), 0.8f, 9, 0.85f, b.R(0f, 360f), 2.4f);
            }

            for (float x = -MilHalfWidth + 4f; x < MilHalfWidth; x += 7f)
                for (float z = -MilHalfLength + 4f; z < MilHalfLength; z += 7f)
                {
                    float px = x + b.R(-3f, 3f), pz = z + b.R(-3f, 3f);
                    double kind = b.Dice();
                    var at = new Vector2(px, pz);
                    int room = System.Array.FindIndex(MilRooms, r => r.Contains(at));
                    if (room >= 0)
                    {
                        if (kind < 0.18) b.Add(b.Over, px, pz, b.R(1.2f, 1.8f), 4);
                        else if (kind < 0.30) b.Add(b.Over, px, pz, b.R(1.3f, 2.1f), 6);
                        else if (kind < 0.42) b.Add(b.Under, px, pz, b.R(1.6f, 3f), b.Pick(2));
                        else if (kind < 0.50) b.Add(b.Over, px, pz, b.R(1.2f, 1.7f), 7);
                        else if (kind < 0.56) b.Add(b.Over, px, pz, 0.8f, 9, 0.85f, b.R(0f, 360f), 2.4f);
                    }
                    else if (kind < 0.12) b.Add(b.Under, px, pz, b.R(1.6f, 3.2f), b.Pick(2));
                    else if (kind < 0.22) b.Add(b.Under, px, pz, b.R(2.2f, 4f), 14, 0.75f);
                    else if (kind < 0.36) b.Add(b.Over, px, pz, b.R(1.8f, 2.8f), 8);
                    else if (kind < 0.44) b.Add(b.Over, px, pz, b.R(1.2f, 1.9f), 5);
                    else if (kind < 0.56) b.Add(b.Over, px, pz, b.R(1.3f, 2.3f), 6);
                    else if (kind < 0.60) b.Add(b.Over, px, pz, b.R(1.2f, 1.7f), 4);
                }
            // Нижний ярус: кровь, бумаги, грязь
            foreach (Rect r in MilUnderRooms)
                for (float x = r.xMin + 2f; x < r.xMax - 1f; x += 4.5f)
                    for (float z = r.yMin + 2f; z < r.yMax - 1f; z += 4.5f)
                    {
                        float px = x + b.R(-1.5f, 1.5f), pz = z + b.R(-1.5f, 1.5f);
                        double kind = b.Dice();
                        if (kind < 0.16) b.Add(b.Over, px, pz, b.R(1.2f, 1.9f), 4);
                        else if (kind < 0.34) b.Add(b.Over, px, pz, b.R(1.3f, 2.1f), 6);
                        else if (kind < 0.50) b.Add(b.Under, px, pz, b.R(1.6f, 3f), b.Pick(2));
                        else if (kind < 0.64) b.Add(b.Over, px, pz, b.R(1.3f, 2f), 7);
                    }
            return b.Done();
        }

        private static int DressMilitaryOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("MilOutside", 9122, MilGroundFolder + "M_MilStreet.mat", new Color(0.37f, 0.40f, 0.34f, 0.62f),
                new[] { "OilDepot/LampMast", "MeatPlant/WaterTower", Ml + "LightTower", "OilDepot/LampMast", Ml + "Radar", "Quarry/Watchtower" },
                new[] { "Quarry/Hedgehog", "OilDepot/Debris_A", "Hospital/Gabion_A", Ml + "AmmoCrates_A", "Quarry/Reel", "SalvageCars/Moss", "Quarry/Tyres", "Base/Ruin_B", Ml + "LongCrate", "Quarry/Blocks_A" });
            plan.HalfWidth = MilHalfWidth;
            plan.HalfLength = MilHalfLength;
            plan.TreeStep = 6.5f;
            Highway(plan, "OilDepot/LampMast");
            Mark(plan, MapSide.South, -52f, 13.4f, MilTruck, 90f);
            Mark(plan, MapSide.South, 44f, 16.8f, "SchoolBus/Finishes/Bus_Ivory", 270f);
            foreach (Vector3 exit in MilExits.Append(MilExit))
                Track(plan, exit.x > 0f ? MapSide.East : MapSide.West, exit.z, exit.z > 0f ? 5f : -5f);
            string[] house = { Ml + "MlE_A", Ml + "MlE_B", Ml + "MlE_A", Ml + "MlE_E" }, store = { Ml + "HgE_A", Ml + "HgE_B", Ml + "HgE_A", Ml + "HgE_C" };
            Block(plan, MapSide.East, -190f, 8f, 4, 8, 2, 4f, 3.6f, house);
            Mark(plan, MapSide.East, -150f, 9f, Ml + "Radar", 180f);
            Block(plan, MapSide.East, -80f, 8f, 4, 9, 2, 4f, 3.6f, house);
            Mark(plan, MapSide.East, -34f, 9f, "OilDepot/Tank_B", 180f);
            Block(plan, MapSide.East, 50f, 8f, 4, 9, 1, 4f, 4.6f, store);
            Mark(plan, MapSide.East, 160f, 9f, Ml + "ControlTower", 180f);
            Block(plan, MapSide.North, -100f, 8f, 9, 4, 1, 4f, 4.6f, store);
            Mark(plan, MapSide.North, -60f, 8f, Ml + "LightTower", 180f);
            Block(plan, MapSide.North, -20f, 8f, 8, 4, 2, 4f, 3.6f, house);
            Mark(plan, MapSide.North, 26f, 10f, Ml + "Radar", 180f);
            Block(plan, MapSide.North, 70f, 8f, 9, 4, 1, 4f, 4.6f, store);
            Mark(plan, MapSide.North, 116f, 8f, Ml + "LightTower", 180f);
            return FinishOutskirts(environment, plan);
        }
    }
}
