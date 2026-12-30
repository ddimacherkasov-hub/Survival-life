using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Проба воды Затопленного города (Docs/05_Roadmap/Flooded_City_Plan.md, шаг 1): маленькая сцена с мелкой улицей, глубоким каналом,
    /// одним шлюзом и десятью зомби. В список сцен игры не попадает. Второй пункт меню собирает её отдельным приложением для телефона.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FloodProbePath = "Assets/_Project/Scenes/Raid_FloodProbe.unity";
        private static readonly Rect FloodProbeArea = Rect.MinMaxRect(-45f, -40f, 45f, 40f), FloodHouseA = Rect.MinMaxRect(-34f, -19f, -16f, -7f),
            FloodHouseB = Rect.MinMaxRect(12f, 25f, 32f, 37f);

        [MenuItem("Survival Life/Flood/Create Water Probe Scene (проба воды)")]
        public static void CreateFloodProbeScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = FloodProbePath, Title = "Raid_FloodProbe", OutOfGame = true, RaiderAmbush = false, RescueChance = 0f,
                BuildEnvironment = BuildFloodProbe,
                PlayerStart = new Vector3(0f, 0f, -33f), ExtractionPosition = new Vector3(-41f, 0f, -36f),
                ZombieIds = new[] { "walker", "runner" }, ZombieWeights = new[] { 4f, 1f },
                Zones = new[] { IndZone("South", Rect.MinMaxRect(-12f, -19f, 22f, -6f), 5), IndZone("North", Rect.MinMaxRect(-34f, 17f, 10f, 36f), 5) },
                NavMeshSize = new Vector3(FloodProbeArea.width + 4f, 10f, FloodProbeArea.height + 4f),
            });
        }

        /// <summary>Глубина пробной сцены: берег, улица по колено, канал с головой, мелководье, берег.</summary>
        private static float FloodProbeDepth(float x, float z)
        {
            float Step(float from, float to, float at) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at));
            float wave = (Mathf.PerlinNoise(x * 0.09f + 31f, 7f) - 0.5f) * 5f;
            float street = Mathf.Lerp(-0.6f, 0.52f, Step(-26f, -21f, z + wave * 0.5f)) + (Mathf.PerlinNoise(x * 0.13f + 5f, z * 0.13f + 11f) - 0.5f) * 0.18f;
            float canal = 1.35f * Step(-4.5f, -1f, z + wave) * Step(13f, 9.5f, z + wave * 0.6f);
            float north = -1.15f * Step(18f, 24f, z + wave * 0.5f);
            float island = -1.3f * Step(5.6f, 3f, Vector2.Distance(new Vector2(x, z), new Vector2(27f, -12f)));
            return street + canal + north + island;
        }

        private static void BuildFloodProbe(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "FloodModels", "FloodSolids", "FloodAir" })
                JunkDistrict(environment, group);
            Rect a = FloodProbeArea;
            var none = new (float, float)[0];
            var rooms = new[] { FloodHouseA, FloodHouseB };
            var s = new WorksSite
            {
                Title = "Проба воды", HalfWidth = a.width * 0.5f, Closed = rooms, Environment = environment,
                Root = environment.Find("FloodModels"), Solids = environment.Find("FloodSolids"), Ctx = ctx,
                Effects = environment.Find("FloodAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("FloodAir").gameObject.AddComponent<NightLamps>(),
                Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            GroundPiece(environment, "Ground", a.xMin, a.xMax, a.yMin, a.yMax, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            var roads = new List<Rect> { Rect.MinMaxRect(-6f, -40f, 6f, 40f), Rect.MinMaxRect(-45f, -24f, 45f, -20f), Rect.MinMaxRect(-45f, 15f, 45f, 21f) };

            string[] fence = { "MeatPlant/Perim_A", "MeatPlant/Perim_B", "MeatPlant/Perim_A", "MeatPlant/Perim_C" };
            s.Wall("FenceN", true, a.yMax, a.xMin, a.xMax, none, fence, 4f, 3f, 0.5f, null);
            s.Wall("FenceS", true, a.yMin, a.xMin, a.xMax, none, fence, 4f, 3f, 0.5f, null);
            s.Wall("FenceE", false, a.xMax, a.yMin, a.yMax, none, fence, 4f, 3f, 0.5f, null);
            s.Wall("FenceW", false, a.xMin, a.yMin, a.yMax, none, fence, 4f, 3f, 0.5f, null);

            string splat = FloodFolder + "ProbeSplat.png";
            FloodMaterial();
            Material street = SplatFloor(splat, a, "M_ProbeStreet.mat", "Earth.png", "MeatPlant/Asphalt2.png", true), floor = SplatFloor(splat, a, "M_ProbeRooms.mat", "MeatPlant/Parquet.png", "Hospital/Lino.png", false);
            MilHouse(s, "HouseA", FloodHouseA, new[] { (-25f, 3f) }, none, none, new[] { (-13f, 3f) }, floor);
            MilHouse(s, "HouseB", FloodHouseB, new[] { (22f, 3f) }, none, new[] { (31f, 3f) }, none, floor);
            s.All("SalvageCars/Lagoon", 65f, (-6f, -12f));
            s.All("SalvageCars/Ochre", 160f, (14f, -17f));
            s.Put("SalvageCars/Oxide", 6f, 4f, 40f, 1f, -0.55f); // утонули в канале: видна одна крыша
            s.Put("SalvageCars/Ash", -20f, 5f, 110f, 1f, -0.5f);
            s.All("SalvageCars/Moss", 200f, (-14f, 27f));
            s.All("MeatPlant/Pallets_A", 180f, (-10f, -29f), (4f, 24f));
            s.All("MeatPlant/Dumpster", 180f, (-38f, -28f), (36f, 18f));
            s.All("Hospital/Gabion_A", 180f, (12f, -28f), (-28f, 29f));
            s.All("OilDepot/Debris_A", 180f, (36f, -30f), (-38f, 18f));
            foreach (var (x, z) in new[] { (-30f, -10f), (-19f, -17f), (34f, -33f), (28f, 34f), (15f, 34f), (-24f, 33f), (-36f, 25f) })
                s.Crate(x, z);
            s.Street(-8f, -22f, 90f);
            s.Street(9f, 17f, 270f);
            FloodWater water = BuildFloodWater(environment, "Water", a, FloodProbeDepth, 1.3f, FloodFolder + "ProbeWater.asset");
            BuildSluice(s, 27f, -11.4f, water);

            HideJunkBox(JunkChild(environment, "Ground"));
            PaintSplat(s, splat, a, 512, 512, rooms, roads, new Rect[0], null);
            MeatFloor(s.Root, "Street", a, 0f, street);
            DressJunkStashCrates(environment);
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = RegionLookProfile(FloodFolder + "FloodLook.asset");
            new GameObject("FloodProbe").AddComponent<FloodProbe>().SetupInEditor(water.gameObject);
        }

        /// <summary>Отдельное приложение «Проба воды»: ставится рядом с игрой и её сохранений не трогает.</summary>
        [MenuItem("Survival Life/Flood/Build Water Probe APK")]
        public static void BuildFloodProbeApk()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            string id = PlayerSettings.GetApplicationIdentifier(android), title = PlayerSettings.productName;
            string file = "Builds/FloodProbe.apk";
            System.IO.Directory.CreateDirectory("Builds");
            try
            {
                PlayerSettings.SetApplicationIdentifier(android, "com.survivallife.floodprobe");
                PlayerSettings.productName = "Flood Probe";
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { FloodProbePath }, locationPathName = file, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
                });
                Debug.Log($"[FloodProbe] Сборка: {report.summary.result}, ошибок {report.summary.totalErrors}, {report.summary.totalSize / 1048576} МБ, {report.summary.totalTime}");
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(android, id);
                PlayerSettings.productName = title;
            }
        }
    }
}
