using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>Земля Затопленного города: асфальт, полы, наклейки, свет, камыш у берегов и вода с крышами за краем карты.</summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string CitySplat = CityFolder + "CitySplat.png", CityPlanks = "Flood/Planks.png";
        private static readonly Rect CitySplatArea = Rect.MinMaxRect(-180f, -230f, 180f, 230f);

        // Бетон под открытым небом: набережная порта и плотина
        private static readonly Rect[] CitySlabs = { Rect.MinMaxRect(96f, -57f, 146f, -10f), Rect.MinMaxRect(-149f, 47f, 149f, 107f) };

        private static Material CityFloor(string file, string first, string second, bool street = false) => SplatFloor(CitySplat, CitySplatArea, file, first, second, street);

        private static void DressCityGround(WorksSite s)
        {
            Transform environment = s.Environment, root = s.Root;
            HideJunkBox(JunkChild(environment, "Ground"));
            Material street = CityFloor("M_CityStreet.mat", "Earth.png", "MeatPlant/Asphalt2.png", true), slab = CityFloor("M_CitySlab.mat", "Earth.png", "OilDepot/Slab.png", true);
            slab.SetVector("_Tile", new Vector4(10f, 12f, 0f, 0f));
            street.SetColor("_Tint", new Color(0.86f, 0.90f, 0.90f));
            slab.SetColor("_Tint", new Color(0.84f, 0.88f, 0.88f));
            // Город стоял на асфальте: земля проглядывает только на берегах и насыпях
            PaintSplat(s, CitySplat, CitySplatArea, 1024, 1024, CityRooms, CityRoads(), CitySlabs, (x, z, rough, c) =>
            {
                float depth = CityDepth(x, z), paved = Mathf.InverseLerp(0.05f, 0.35f, depth);
                if (z > -148f)
                    c.g = Mathf.Max(c.g, paved * 0.9f);
                else
                    c.g = Mathf.Max(c.g, 0.55f + rough * 0.5f);
                c.r = Mathf.Max(c.r * 0.7f, Mathf.InverseLerp(0.5f, 0.05f, Mathf.Abs(depth)) * 0.8f); // у воды ил
                return c;
            });
            MeatFloor(root, "Street", Rect.MinMaxRect(-CityHalfWidth, -CityHalfLength, CityHalfWidth, CityHalfLength), 0f, street);
            for (int i = 0; i < CitySlabs.Length; i++)
                MeatFloor(root, "Slab_" + (i + 1), CitySlabs[i], 0.005f, slab);

            BuildDecalMeshes(environment, PlaceCityDecals(s), CityFolder + "CityDecals.asset", GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader"));
            DressJunkStashCrates(environment);
            CityReeds(s);

            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = RegionLookProfile(CityFolder + "CityLook.asset");
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
                sun.color = new Color(0.96f, 0.96f, 0.92f);
            BuildJunkContact(environment, look, CityFolder + "CityContact.asset");
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
                PlaceRegionPlants(s, 10264, CityHalfWidth, CityHalfLength, CityRooms.Concat(CityRoofs).Concat(new[] { CityPier, CityFerry, CityBarge }).ToArray(), CityRoads(), CitySlabs, (x, z, dice) => CityDepth(x, z) > 0.05f));
            // Пыльных вихрей и перекати-поля здесь нет: кругом вода
            DressCityOutskirts(environment);
        }

        /// <summary>Наклейки только там, где их видно: под глубокой водой не кладём.</summary>
        private static List<GroundDecal> PlaceCityDecals(WorksSite s)
        {
            var b = new DecalBrush(10177);
            Color white = new Color(1f, 1f, 1f, 0.72f), yellow = new Color(1f, 0.74f, 0.20f, 0.80f);
            b.Line(-148f, -172f, 148f, -172f, white, 1.5f, 3.4f);
            foreach (float z in new[] { -177.4f, -166.6f })
                b.Line(-148f, z, 148f, z, white, 1.3f);
            b.Line(-66f, -164f, -66f, -80f, white, 1.4f, 3f);
            b.Line(88f, -164f, 88f, -62f, white, 1.4f, 3f);
            b.Line(-148f, 99f, 148f, 99f, yellow, 1.4f, 3.4f);
            for (float x = 100f; x < 146f; x += 6.6f)
                b.Line(x, -56f, x, -11f, yellow, 1.1f);
            b.Tyres(2.8f, (-146f, -169.4f), (146f, -169.4f));
            b.Tyres(2.8f, (-146f, -174.6f), (146f, -174.6f));
            b.Tyres(2.9f, (-146f, 97f), (146f, 97f));
            b.Tyres(2.7f, (69f, 48f), (69f, 96f));
            foreach (var (id, r) in s.Taken)
                if (id == "Стена" && b.Dice() < 0.5)
                    b.Add(b.Over, r.center.x + b.R(-1f, 1f) * r.width * 0.4f, r.yMin - b.R(0.8f, 1.6f), b.R(1.3f, 2.2f), b.Dice() < 0.65 ? 6 : 7);
                else if ((id.Contains("Truck") || id.Contains("Tanker") || id.Contains("SalvageCars")) && b.Dice() < 0.7)
                    b.Add(b.Under, r.center.x + b.R(-1f, 1f), r.yMin + b.R(-1f, 1f), b.R(1.6f, 2.8f), b.Pick(2));
            for (float x = -CityHalfWidth + 4f; x < CityHalfWidth; x += 7f)
                for (float z = -CityHalfLength + 4f; z < CityHalfLength; z += 7f)
                {
                    float px = x + b.R(-3f, 3f), pz = z + b.R(-3f, 3f);
                    double kind = b.Dice();
                    if (CityRooms.Any(r => r.Contains(new Vector2(px, pz))))
                    {
                        if (kind < 0.30) b.Add(b.Over, px, pz, b.R(1.2f, 1.9f), 4);
                        else if (kind < 0.55) b.Add(b.Over, px, pz, b.R(1.3f, 2.1f), 6);
                        else if (kind < 0.70) b.Add(b.Over, px, pz, b.R(1.2f, 1.7f), 7);
                    }
                    else if (kind < 0.10) b.Add(b.Under, px, pz, b.R(1.6f, 3.2f), b.Pick(2));
                    else if (kind < 0.26) b.Add(b.Under, px, pz, b.R(2.4f, 4.2f), 14, 0.75f);
                    else if (kind < 0.40) b.Add(b.Over, px, pz, b.R(1.8f, 2.8f), 8);
                    else if (kind < 0.54) b.Add(b.Over, px, pz, b.R(1.3f, 2.3f), 6);
                    else if (kind < 0.60) b.Add(b.Over, px, pz, b.R(1.2f, 1.7f), 4);
                }
            return b.Done().Where(d => CityDepth(d.Position.x, d.Position.y) < 1.55f && Mathf.Abs(d.Position.x) < CityHalfWidth - d.Size.x * 0.5f && Mathf.Abs(d.Position.y) < CityHalfLength - d.Size.y * 0.5f).Concat(TunnelDecals()).ToList();
        }

        /// <summary>Камыш у берегов. Только вид, без преград.</summary>
        private static void CityReeds(WorksSite s)
        {
            var rng = new System.Random(10311);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int reeds = 0;
            for (float x = -146f; x < 147f; x += 6f)
                for (float z = -146f; z < 46f; z += 6f)
                {
                    float px = x + R(-2.6f, 2.6f), pz = z + R(-2.6f, 2.6f), depth = CityDepth(px, pz);
                    var spot = new Rect(px - 1f, pz - 0.6f, 2f, 1.2f);
                    if (CityRoofs.Append(CityBarge).Any(r => r.Overlaps(new Rect(spot.x - 2f, spot.y - 2f, 6f, 5f))) || !s.Clear(spot, 0.4f))
                        continue;
                    bool bank = depth > 0.12f && depth < 1.3f && (CityDepth(px + 2f, pz) < 0f || CityDepth(px - 2f, pz) < 0f || CityDepth(px, pz + 2f) < 0f || CityDepth(px, pz - 2f) < 0f);
                    if (bank && rng.NextDouble() < 0.6)
                    {
                        Oil(s.Root, Pk + "Reeds", new Vector3(px, 0f, pz), Quaternion.Euler(0f, 180f + R(-30f, 30f), 0f), Vector3.one * R(0.9f, 1.25f));
                        reeds++;
                    }
                }
            Debug.Log("[Survival Life] Город: камыша " + reeds + ".");
        }

        private static int DressCityOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("CityOutside", 10122, CityFolder + "M_CityStreet.mat", new Color(0.36f, 0.43f, 0.46f, 0.66f),
                new[] { "OilDepot/LampMast", "MeatPlant/WaterTower", "OilDepot/LampMast", "Farm/Tree_A" },
                new[] { "SalvageCars/Moss", "OilDepot/Debris_A", "SalvageCars/Ash", "Quarry/Reel", "Base/Ruin_B", "SalvageCars/Oxide" });
            plan.HalfWidth = CityHalfWidth;
            plan.HalfLength = CityHalfLength;
            plan.TreeStep = 11f; // из воды торчат отдельные деревья
            plan.LowStep = 26f;
            Highway(plan, "OilDepot/LampMast");
            Mark(plan, MapSide.South, -52f, 13.4f, "MeatPlant/Truck_B", 90f);
            string[] brick = { Wk + "OfE_A", Wk + "OfE_B", Wk + "OfE_A", Wk + "OfE_C" }, plaster = { Qr + "HqE_A", Qr + "HqE_B", Qr + "HqE_C" }, grey = { Ml + "MlE_A", Ml + "MlE_B", Ml + "MlE_A", Ml + "MlE_C" };
            Block(plan, MapSide.East, -178f, 8f, 4, 6, 3, 4f, 3.6f, brick);
            Block(plan, MapSide.East, -130f, 7f, 4, 7, 4, 4f, 3.6f, plaster);
            Block(plan, MapSide.East, -92f, 9f, 4, 5, 3, 4f, 3.6f, grey);
            Block(plan, MapSide.East, -46f, 7f, 4, 7, 4, 4f, 3.6f, brick);
            Block(plan, MapSide.East, 0f, 9f, 4, 6, 2, 4f, 3.6f, plaster);
            Mark(plan, MapSide.East, 72f, 9f, "OilDepot/Tank_B", 180f);
            Block(plan, MapSide.East, 128f, 10f, 4, 6, 3, 4f, 3.6f, grey);
            Block(plan, MapSide.East, 172f, 8f, 4, 6, 4, 4f, 3.6f, brick);
            Block(plan, MapSide.North, -104f, 12f, 7, 4, 3, 4f, 3.6f, plaster);
            Block(plan, MapSide.North, -52f, 14f, 6, 4, 2, 4f, 3.6f, brick);
            Block(plan, MapSide.North, 62f, 13f, 7, 4, 4, 4f, 3.6f, grey);
            Block(plan, MapSide.North, 112f, 11f, 6, 4, 3, 4f, 3.6f, brick);
            Track(plan, MapSide.West, CityExit.z, -5f);
            return FinishOutskirts(environment, plan);
        }
    }
}
