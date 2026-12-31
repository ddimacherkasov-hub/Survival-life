using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 10 — Затопленный город (Docs/05_Roadmap/Flooded_City_Plan.md), 300 × 400 м. С юга на север: эстакада → жилой квартал и
    /// рынок (шлюз 1) → «Причал» на крышах и речной порт (шлюз 2) → плотина (шлюз 3) → паромная пристань. Где вода и где суша — таблица
    /// <see cref="CityBed"/> (FloodCityBed.cs), что где стоит — FloodCityPlaces.cs, земля, свет и берега — FloodCityGround.cs.
    /// Враги — FloodCityEnemies.cs, люди «Причала», приказ и главный затвор — FloodCityHaven.cs.
    /// Меню: Survival Life → Create Flooded City Scene (затопленный город).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string CityScenePath = "Assets/_Project/Scenes/Raid_FloodedCity.unity", CityId = "flooded_city";
        private const string CityFolder = PropsFolder + "FloodedCity/";

        private static readonly Vector3 CityStart = new Vector3(0f, 0f, -191f), CityExit = new Vector3(-143f, 0f, -190f), CityTunnelGate = new Vector3(31f, 0f, 44.6f);
        private static readonly Vector3[] CityExits =
        {
            new Vector3(-143f, 0f, -90f), new Vector3(143f, 0f, -115f), new Vector3(143f, 0f, 13f), new Vector3(-143f, 0f, 76f), new Vector3(143f, 0f, 76f), new Vector3(56f, 0f, 172f),
        };

        // Жилой квартал: ряд у эстакады и ряд за каналом
        private static readonly Rect CityHouseA = Rect.MinMaxRect(-138f, -142f, -108f, -126f), CityHouseB = Rect.MinMaxRect(-96f, -142f, -78f, -126f),
            CityHouseC = Rect.MinMaxRect(-54f, -142f, -30f, -126f), CityHouseD = Rect.MinMaxRect(-18f, -142f, 6f, -126f), CityHouseE = Rect.MinMaxRect(-130f, -101f, -104f, -83f),
            CityHouseF = Rect.MinMaxRect(-94f, -101f, -78f, -83f), CityHouseG = Rect.MinMaxRect(-54f, -101f, -28f, -83f), CityHouseH = Rect.MinMaxRect(-16f, -101f, 12f, -83f);
        private static readonly Rect CityHall = Rect.MinMaxRect(58f, -104f, 80f, -78f), CityStore = Rect.MinMaxRect(106f, -100f, 142f, -76f),
            CityDepot = Rect.MinMaxRect(20f, -57f, 56f, -33f), CitySwitch = Rect.MinMaxRect(-126f, 60f, -92f, 86f), CityTurbines = Rect.MinMaxRect(-44f, 56f, 28f, 90f), CityPost = Rect.MinMaxRect(100f, 58f, 130f, 78f);

        private static Rect[] CityRooms => new[]
        {
            CityHouseA, CityHouseB, CityHouseC, CityHouseD, CityHouseE, CityHouseF, CityHouseG, CityHouseH, CityHall, CityStore, CityDepot, CitySwitch, CityTurbines, CityPost,
        };

        private static readonly Rect[] CityRoofs =
        {
            Rect.MinMaxRect(-128f, -56f, -92f, -28f), Rect.MinMaxRect(-84f, -56f, -54f, -30f), Rect.MinMaxRect(-46f, -54f, -12f, -26f),
            Rect.MinMaxRect(-128f, -18f, -96f, 6f), Rect.MinMaxRect(-86f, -20f, -50f, 6f), Rect.MinMaxRect(-42f, -18f, -12f, 6f),
        };

        private static readonly Rect CityPier = Rect.MinMaxRect(-62f, 122f, 62f, 178f), CityFerry = Rect.MinMaxRect(-28f, 181f, 28f, 196f), CityBarge = Rect.MinMaxRect(34f, -7f, 68f, 6f);

        /// <summary>Мостки: x0, z0, x1, z1 — ширина 4 м, доски ложатся вдоль длинной стороны.</summary>
        private static readonly Rect[] CityDecks =
        {
            Rect.MinMaxRect(-120f, -122f, -116f, -104f), Rect.MinMaxRect(-30f, -122f, -26f, -104f), Rect.MinMaxRect(6f, -122f, 10f, -104f), Rect.MinMaxRect(-71f, -79f, -67f, -55f),
            Rect.MinMaxRect(-93f, -45f, -83f, -41f), Rect.MinMaxRect(-55f, -43f, -45f, -39f), Rect.MinMaxRect(-112f, -29f, -108f, -17f), Rect.MinMaxRect(-70f, -31f, -66f, -19f),
            Rect.MinMaxRect(-97f, -9f, -85f, -5f), Rect.MinMaxRect(-51f, -7f, -41f, -3f), Rect.MinMaxRect(-13f, -12f, 18f, -8f), Rect.MinMaxRect(66f, -3f, 92f, 1f), Rect.MinMaxRect(-4f, 177f, 4f, 182f),
        };

        [MenuItem("Survival Life/Create Flooded City Scene (затопленный город)")]
        public static void CreateFloodedCityScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = CityScenePath,
                Title = "Raid_FloodedCity",
                LocationId = CityId,
                BuildEnvironment = BuildFloodedCity,
                CrateLoot = items => SaveLootTable("LT_FloodedCity", 2, 3, items, // после Военского сектора; тоннель богаче (LT_CityTunnel)
                    ("ammo_rifle", 16, 28, 0.8f), ("ammo_rifle_ap", 10, 18, 0.45f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 10, 18, 0.25f),
                    ("metal", 3, 6, 0.65f), ("parts", 2, 5, 0.75f), ("cloth", 2, 4, 0.4f), ("fuel", 1, 3, 0.4f), ("wood", 3, 6, 0.4f), ("food_can", 1, 3, 0.5f), ("water", 1, 3, 0.4f),
                    ("bandage", 1, 2, 0.4f), ("medkit", 1, 1, 0.25f), ("grenade", 1, 2, 0.2f), ("molotov", 1, 1, 0.1f), ("serum", 1, 1, 0.05f),
                    ("assault_rifle_fragment", 1, 1, 0.18f), ("armor_plate", 1, 1, 0.2f)),
                PlayerStart = CityStart,
                ExtractionPosition = CityExit,
                ExtraExits = CityExits,
                RaiderAmbush = false,
                RescueChance = 0f,
                Zones = CityZones(),
                ZombieIds = new[] { "walker", "runner", "drowned", "spitter", "brute", "diver" },
                ZombieWeights = new[] { 3f, 1.2f, 3f, 0.8f, 0.5f, 0.3f },
                BuildBoss = context => { CityEnemies(context); return BuildBossFerryman(context); },
                NavMeshSize = new Vector3(CityHalfWidth * 2f + 4f, 10f, TunnelArea.yMax + CityHalfLength + 4f),
                NavMeshCenter = new Vector3(0f, 0f, (TunnelArea.yMax - CityHalfLength) * 0.5f),
                MapArea = new Bounds(Vector3.zero, new Vector3(CityHalfWidth * 2f + 4f, 10f, CityHalfLength * 2f + 4f)),
            });
        }

        private static void BuildFloodedCity(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "CityModels", "CitySolids", "CityAir" })
                JunkDistrict(environment, group);
            var s = new WorksSite
            {
                Title = "Город", HalfWidth = CityHalfWidth, Closed = CityRooms.Concat(TunnelRooms).ToArray(),
                Environment = environment, Root = environment.Find("CityModels"), Solids = environment.Find("CitySolids"), Ctx = ctx,
                Effects = environment.Find("CityAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("CityAir").gameObject.AddComponent<NightLamps>(),
                Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            GroundPiece(environment, "Ground", -CityHalfWidth, CityHalfWidth, -CityHalfLength, CityHalfLength, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            FloodMaterial();
            s.Free.AddRange(CityRoads());
            s.Free.AddRange(CityDecks);
            foreach (Vector3 exit in CityExits.Append(CityExit))
                s.Free.Add(new Rect(exit.x - 6f, exit.z - 6f, 12f, 12f));

            CityFences(s);
            CityOverpass(s);
            CityQuarter(s);
            CityMarket(s);
            CityHavenPeople(s); // люди раньше россыпи: их места свободны
            CityHaven(s);
            CityPort(s);
            CityDam(s);
            CityFerryPier(s);
            foreach (Rect deck in CityDecks)
                CityDeck(s, deck);

            var land = Rect.MinMaxRect(-CityHalfWidth - 1f, -CityHalfLength - 1f, CityHalfWidth + 1f, CityHalfLength + 1f);
            var water = new Dictionary<string, FloodWater>();
            foreach (var (name, area) in CityWaters)
                water[name] = BuildFloodWater(environment, name, area, CityDepth, CityDrop, CityFolder + name + ".asset", land);
            BuildSluice(s, 89f, -117.5f, water["WaterMarket"], "", CityStory.StatMarket);
            BuildSluice(s, 80f, -33f, water["WaterPort"], "ui.raid.flood_port");
            BuildSluice(s, 88f, 90f, water["WaterPier"]);
            CityFerryValves(s, water["WaterPier"]);

            Transform wetOnly = JunkDistrict(environment, "WetOnly");
            FloodWater tunnel = CityTunnel(s, wetOnly); // под рекой, отдельно от города (FloodCityTunnel.cs)
            CityFate(s, water.Values.Append(tunnel).ToArray(), wetOnly); // приказ, главный затвор, сухой город (FloodCityHaven.cs)
            CityPlaceNames(s);
            DressCityGround(s); // земля, наклейки, свет, камыш, окрестности (FloodCityGround.cs)
            Debug.Log("[Survival Life] Город: моделей " + s.Root.childCount + ", ящиков " + s.Crates.Value + ", эффектов " + s.Effects.transform.childCount + ", накладок " + s.Clashes + ".");
        }

        /// <summary>Дороги: асфальт и чистый проезд.</summary>
        private static List<Rect> CityRoads() => new List<Rect>
        {
            Rect.MinMaxRect(-149f, -178f, 149f, -166f), Rect.MinMaxRect(-6f, -199f, 6f, -178f), Rect.MinMaxRect(-73f, -166f, -59f, -76f), Rect.MinMaxRect(82f, -166f, 94f, -60f),
            Rect.MinMaxRect(-140f, -124f, 26f, -121.5f), Rect.MinMaxRect(-140f, -104.5f, 20f, -102f), Rect.MinMaxRect(14f, -139f, 48f, -131f),
            Rect.MinMaxRect(82f, -60f, 94f, -4f), Rect.MinMaxRect(60f, 18f, 78f, 58f), Rect.MinMaxRect(22f, -30f, 94f, -21f), Rect.MinMaxRect(24f, 18f, 38f, 44f), Rect.MinMaxRect(12f, -14f, 24f, -6f),
            Rect.MinMaxRect(-149f, 94f, 149f, 104f), Rect.MinMaxRect(63f, 48f, 75f, 96f), Rect.MinMaxRect(-7f, 92f, 7f, 126f),
        };

        // ---------- Стены и ограды ----------

        private static readonly string[] CityBarrier = { "Hospital/TWall_A", "Hospital/TWall_A", "Hospital/TWall_B", "Hospital/TWall_A", "Hospital/TWall_C" };

        private static void CityFences(WorksSite s)
        {
            float w = CityHalfWidth, l = CityHalfLength;
            var none = new (float, float)[0];
            string[] slabs = PlantKinds("Fence_A", "Fence_A", "Fence_B", "Fence_A", "Fence_A", "Fence_C", "Fence_A");
            // По краю карты стена стоит только там, где сухо или высохнет: остальное держит глубокая вода
            s.Wall("FenceS", true, -l, -w - 0.5f, w + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceE", false, w, -l - 0.5f, 109f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceW1", false, -w, -l - 0.5f, -69f, none, slabs, 4f, 3f, 0.5f, null); // и поперёк канала: в сухом городе он по колено
            s.Wall("FenceW3", false, -w, 42f, 109f, none, slabs, 4f, 3f, 0.5f, null);
            // Насыпи с бетонным щитом: держат воду между районами
            s.Wall("DykeQuarter", false, 30f, -151f, -66f, new[] { (-135f, 9f) }, CityBarrier, 2f, 2.2f, 0.6f, null);
            s.Wall("DykeMarket", true, -66f, 12f, w - 0.5f, new[] { (88f, 10f) }, CityBarrier, 2f, 2.2f, 0.6f, null);
            s.Wall("DykeRoofs", false, 12f, -66f, 47f, new[] { (-10f, 4f) }, CityBarrier, 2f, 2.2f, 0.6f, null);
            // Эстакада и плотина: низкий бортик, вода за ним видна
            CityRim(s, "OverpassN", true, -149f, -w + 0.5f, w - 0.5f, (-112f, 7f), (-66f, 14f), (-22f, 6f), (52f, 6f), (88f, 14f), (126f, 7f));
            CityRim(s, "DamS", true, 47f, -w + 0.5f, w - 0.5f, (69f, 11f));
            CityRim(s, "DamN", true, 107f, -w + 0.5f, w - 0.5f, (0f, 12f));
        }

        /// <summary>Бортик в метр высотой: через него видно и стреляют, перелезть нельзя.</summary>
        private static void CityRim(WorksSite s, string name, bool alongX, float line, float from, float to, params (float, float)[] gaps)
        {
            s.Wall(name, alongX, line, from, to, gaps, alongX ? PlantRimIn : PlantRimOut, 4f, 1f, RimInner * 2f, null);
            // Выше «шага» зомби, но ниже дула: ходить не даёт, а пули и взгляд идут поверх (иначе катер и герой у края не достают друг друга)
            foreach (Transform box in MeatBoxes(s.Environment.Find("Walls"), name + "_"))
                box.gameObject.layer = IgnoreRaycastLayer;
        }

        // ---------- Дома ----------

        private static void CityHouse(WorksSite s, string style, string name, Rect r, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east, Material floor)
        {
            var (outside, inside, height, thickness, post, door) = CityStyle(style);
            s.Building(name, r, south, north, west, east, floor, outside, inside, height, thickness, post, width => door);
        }

        private static (string[] outside, string[] inside, float height, float thickness, string post, string door) CityStyle(string style)
        {
            string[] Of(string folder, params string[] ids) => ids.Select(id => folder + id).ToArray();
            return style switch
            {
                "brick" => (Of(Wk, "OfE_A", "OfE_B", "OfE_A", "OfE_C"), Of(Wk, "OfI_A", "OfI_B", "OfI_A", "OfI_C"), 3.6f, 0.7f, Wk + "OfPost", Wk + "OfDoor"),
                "plaster" => (Of(Qr, "HqE_A", "HqE_B", "HqE_A", "HqE_C"), Of(Qr, "HqI_A", "HqI_B", "HqI_C"), 3.6f, 0.7f, Qr + "HqPost", Qr + "HqDoor"),
                _ => (MilOutside, MilInside, 3.6f, 0.6f, Ml + "MlPost", Ml + "MlDoor"),
            };
        }

        /// <summary>Перегородка квартиры с дверями по 3 м.</summary>
        private static void CityPartition(WorksSite s, string style, string name, bool alongX, float line, float from, float to, params float[] doors)
        {
            var (_, inside, height, _, post, door) = CityStyle(style);
            s.Wall(name, alongX, line, from, to, doors.Select(d => (d, 3f)).ToArray(), inside, 4f, height, 0.5f, post);
            foreach (float d in doors)
                s.Door(door, alongX ? new Vector3(d, 0f, line) : new Vector3(line, 0f, d), 3f, alongX ? Vector3.back : Vector3.left);
        }

        // ---------- Мостки и крыши ----------

        private static void CityDeck(WorksSite s, Rect r)
        {
            bool alongX = r.width > r.height;
            float length = Mathf.Max(r.width, r.height);
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 4.25f));
            for (int i = 0; i < n; i++)
            {
                float at = length * (i + 0.5f) / n;
                Vector3 p = alongX ? new Vector3(r.xMin + at, 0f, r.center.y) : new Vector3(r.center.x, 0f, r.yMin + at), side = alongX ? Vector3.forward : Vector3.right;
                Vector3 facing = alongX ? Vector3.left : Vector3.back, scale = new Vector3(1f, 1f, length / (n * 4.25f));
                ParkFlat(Oil(s.Root, Pk + "BridgeDeck", p + Vector3.up * 0.005f, facing, scale), "OD_Pond");
                if (i > 0 && i < n - 1 || n <= 2) // перила не лезут на берег
                    foreach (float k in new[] { -1.62f, 1.62f })
                        Oil(s.Root, Pk + "BridgeRail", p + side * k, facing, scale);
            }
        }

        /// <summary>Крыша вровень с водой: пол и бортик с проходами к мосткам.</summary>
        private static void CityRoof(WorksSite s, int index, Material floor, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east)
        {
            Rect r = CityRoofs[index];
            string name = "Roof" + (index + 1);
            CityRim(s, name + "S", true, r.yMin, r.xMin, r.xMax, south);
            CityRim(s, name + "N", true, r.yMax, r.xMin, r.xMax, north);
            CityRim(s, name + "W", false, r.xMin, r.yMin, r.yMax, west);
            CityRim(s, name + "E", false, r.xMax, r.yMin, r.yMax, east);
            MeatFloor(s.Root, name, r, 0.012f, floor);
        }

        private static void CityPlaceNames(WorksSite s)
        {
            foreach (var (name, x, z) in new[]
                     {
                         ("city_overpass", 0f, -172f), ("city_quarter", -66f, -112f), ("city_market", 88f, -128f), ("city_haven", -68f, -8f), ("city_port", 98f, -20f),
                         ("city_tunnel", 31f, 38f), ("city_dam", 0f, 74f), ("city_pier", 0f, 150f),
                     })
            {
                Transform mark = new GameObject(name).transform;
                mark.SetParent(s.Environment, false);
                mark.position = new Vector3(x, 0f, z);
            }
        }
    }
}
