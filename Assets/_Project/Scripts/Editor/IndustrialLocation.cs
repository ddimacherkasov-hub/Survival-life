using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 8 — Промышленный район (открывается после финала, Docs/05_Roadmap/After_Finale_Plan.md). Самая большая карта: 300 × 500 м.
    /// С юга на север: проходная, контора и гараж (старт) → механический цех, по бокам двор металлолома и подстанция → котельная и
    /// трубы, градирни, баки → химический цех с ядовитыми лужами, двор бочек и отстойник → железная дорога со складами →
    /// лагерь «Железной роты» → литейный цех, двор сырья и отвалы шлака. Середина литейного — арена босса, Вахтёра (IndustrialBoss.cs).
    /// Здесь модель и её коллайдер ставятся вместе (WorksModels.cs), кубиков-заготовок, как у старых локаций, нет.
    /// Меню: Survival Life → Create Industrial Scene (завод).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string IndustrialScenePath = "Assets/_Project/Scenes/Raid_Industrial.unity";
        private const string IndustrialId = "industrial_zone";
        private const float IndHalfWidth = 150f, IndHalfLength = 250f;
        private static readonly Vector3 FoundryLadle = new Vector3(0f, 0f, 205f);
        private static readonly float[] IndTracks = { 56f, 68f, 80f };
        // Проёмы в заборах между поясами (x, ширина): дороги идут через них же
        private static readonly (float z, (float x, float width)[] gaps)[] IndDividers =
        {
            (-194f, new[] { (-140f, 8f), (-74f, 8f), (0f, 12f), (74f, 8f), (140f, 8f) }),
            (-116f, new[] { (-128f, 8f), (-70f, 8f), (0f, 12f), (78f, 8f), (140f, 8f) }),
            (-48f, new[] { (-140f, 8f), (-74f, 8f), (1f, 10f), (77f, 8f), (140f, 8f) }),
            (44f, new[] { (-126f, 8f), (-56f, 8f), (5f, 10f), (63f, 8f), (126f, 8f) }),
            (94f, new[] { (-126f, 8f), (-56f, 8f), (5f, 12f), (63f, 8f), (126f, 8f) }),
            (166f, new[] { (-126f, 8f), (-70f, 8f), (0f, 12f), (70f, 8f), (126f, 8f) }),
        };

        private static readonly Vector3 IndStart = new Vector3(0f, 0f, -238f), IndExit = new Vector3(-143f, 0f, -243f);
        private static readonly Vector3[] IndExits =
        {
            new Vector3(143f, 0f, -124f),  // восток, за подстанцией
            new Vector3(-143f, 0f, -54f),  // запад, у градирен
            new Vector3(143f, 0f, 50f),    // восток, железная дорога
            new Vector3(-143f, 0f, 100f),  // запад, стоянка мародёров
            new Vector3(143f, 0f, 160f),   // восток, отвалы у лагеря
            new Vector3(-143f, 0f, 243f),  // северо-запад, двор сырья
        };

        // Здания: пол под крышей, дождя внутри нет
        private static readonly Rect IndOffice = Rect.MinMaxRect(-134f, -238f, -86f, -208f), IndGarage = Rect.MinMaxRect(84f, -240f, 136f, -206f),
            IndShop = Rect.MinMaxRect(-76f, -186f, 76f, -126f), IndBoiler = Rect.MinMaxRect(-62f, -106f, -2f, -58f),
            IndChem = Rect.MinMaxRect(-88f, -34f, 54f, 34f), IndFoundry = Rect.MinMaxRect(-66f, 172f, 66f, 242f);

        private static Rect[] IndRooms => new[] { IndOffice, IndGarage, IndShop, IndBoiler, IndChem, IndFoundry };

        [MenuItem("Survival Life/Create Industrial Scene (завод)")]
        public static void CreateIndustrialScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = IndustrialScenePath,
                Title = "Raid_Industrial",
                LocationId = IndustrialId,
                BuildEnvironment = BuildIndustrialEnvironment,
                CrateLoot = items => SaveLootTable("LT_Industrial", 2, 3, items,
                    ("metal", 3, 6, 0.9f), ("parts", 2, 4, 0.8f), ("wood", 2, 5, 0.4f), ("fuel", 1, 2, 0.4f), ("cloth", 1, 3, 0.25f),
                    ("ammo_rifle", 14, 24, 0.8f), ("ammo_rifle_ap", 8, 16, 0.35f), ("ammo_rifle_inc", 6, 12, 0.2f), ("ammo_shotgun", 4, 10, 0.4f),
                    ("ammo_shotgun_inc", 4, 8, 0.2f), ("ammo_pistol_ap", 8, 14, 0.2f), ("food_can", 1, 2, 0.35f), ("water", 1, 2, 0.35f),
                    ("bandage", 1, 2, 0.35f), ("medkit", 1, 1, 0.14f), ("grenade", 1, 1, 0.16f), ("acid_grenade", 1, 1, 0.14f), ("molotov", 1, 1, 0.12f),
                    ("assault_rifle_fragment", 1, 1, 0.14f), ("armor_plate", 1, 1, 0.14f)),
                PlayerStart = IndStart,
                ExtractionPosition = IndExit,
                ExtraExits = IndExits,
                RaiderAmbush = false, // район держит своя группировка: старая банда сюда не суётся
                Zones = new[]
                {
                    IndZone("Gate", IndOffice, 5), IndZone("Garage", IndGarage, 5), JunkZone("Trucks", new Vector3(0f, 0f, -212f), new Vector2(130f, 24f), 5, 1, 2),
                    IndZone("ShopWest", Rect.MinMaxRect(-76f, -186f, -4f, -126f), 9), IndZone("ShopEast", Rect.MinMaxRect(4f, -186f, 76f, -126f), 9),
                    JunkZone("Scrap", new Vector3(-114f, 0f, -156f), new Vector2(66f, 66f), 8, 2, 3), JunkZone("Substation", new Vector3(115f, 0f, -156f), new Vector2(62f, 62f), 6, 2, 3),
                    IndZone("Boilers", IndBoiler, 8), JunkZone("Coolers", new Vector3(-108f, 0f, -82f), new Vector2(78f, 58f), 6, 2, 3),
                    JunkZone("Pipes", new Vector3(38f, 0f, -82f), new Vector2(66f, 56f), 6, 2, 3), JunkZone("Tanks", new Vector3(112f, 0f, -82f), new Vector2(66f, 58f), 6, 2, 3),
                    IndZone("ChemWest", Rect.MinMaxRect(-88f, -34f, -18f, 34f), 9), IndZone("ChemEast", Rect.MinMaxRect(-16f, -34f, 54f, 34f), 9),
                    JunkZone("Drums", new Vector3(102f, 0f, -2f), new Vector2(84f, 80f), 8, 2, 3), JunkZone("Lagoon", new Vector3(-120f, 0f, -2f), new Vector2(54f, 80f), 6, 2, 3),
                    JunkZone("RailWest", new Vector3(-90f, 0f, 69f), new Vector2(110f, 38f), 9, 2, 3), JunkZone("RailEast", new Vector3(50f, 0f, 69f), new Vector2(170f, 38f), 10, 2, 3),
                    IndZone("FoundryWest", Rect.MinMaxRect(-66f, 172f, -20f, 242f), 7), IndZone("FoundryEast", Rect.MinMaxRect(20f, 172f, 66f, 242f), 7),
                    JunkZone("Stock", new Vector3(-110f, 0f, 208f), new Vector2(72f, 74f), 8, 2, 3), JunkZone("SlagYard", new Vector3(110f, 0f, 208f), new Vector2(72f, 74f), 7, 2, 3),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "worker", "armored", "runner", "spitter" },
                ZombieWeights = new[] { 6f, 1.2f, 2f, 1f },
                NavMeshSize = new Vector3(IndHalfWidth * 2f + 4f, 10f, IndHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx =>
                {
                    PlaceCompany(ctx.Raiders);
                    return BuildBossWatchman(ctx);
                },
            });
        }

        private static ZombieZoneSpawner.Zone IndZone(string name, Rect area, int population) =>
            JunkZone(name, new Vector3(area.center.x, 0f, area.center.y), area.size - Vector2.one * 3f, population, 2, 3);

        private static void BuildIndustrialEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "WorksModels", "WorksSolids", "WorksAir" })
                JunkDistrict(environment, group);
            var s = new WorksSite
            {
                Environment = environment, Root = environment.Find("WorksModels"), Solids = environment.Find("WorksSolids"), Ctx = ctx,
                Effects = environment.Find("WorksAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("WorksAir").gameObject.AddComponent<NightLamps>(), Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            GroundPiece(environment, "Ground", -IndHalfWidth, IndHalfWidth, -IndHalfLength, IndHalfLength, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));

            s.Free.AddRange(IndRoads());
            s.Free.AddRange(ConvoyRoads); // дорога грузовика (IndustrialConvoy.cs)
            foreach (Vector3 exit in IndExits.Append(IndExit))
                s.Free.Add(new Rect(exit.x - 6f, exit.z - 6f, 12f, 12f));

            Material hall = IndFloor("M_IndHall.mat", "MeatPlant/Concrete.png", "Treatment/PTile.png", false), shop = IndFloor("M_IndShop.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png", false),
                rooms = IndFloor("M_IndRooms.mat", "MeatPlant/Parquet.png", "Hospital/Lino.png", false);
            IndFences(s);
            IndNightLamps(s);
            IndGateYard(s, rooms, shop);
            IndConvoy(s);
            IndMachineShop(s, shop);
            IndScrapAndPower(s);
            IndBoilerAndPipes(s, shop);
            IndChemistry(s, hall);
            IndRailway(s);
            IndCamp(s);
            IndFoundryAndYards(s, shop);
            IndRoadside(s);
            DressToxicPuddles(s);
            DressIndustrialGround(s); // земля, наклейки, свет, трава, окрестности (IndustrialGround.cs)
            Debug.Log("[Survival Life] Завод: моделей " + s.Root.childCount + ", ящиков " + s.Crates.Value + ", луж " + s.Puddles.Count + ", эффектов " + s.Effects.transform.childCount + ", накладок " + s.Clashes + ".");
        }

        /// <summary>Дороги: по ним рисуется асфальт, на них ничего не стоит.</summary>
        private static List<Rect> IndRoads()
        {
            var roads = new List<Rect> { Rect.MinMaxRect(-6f, -250f, 6f, -186f), Rect.MinMaxRect(-4f, -126f, 6f, -34f), Rect.MinMaxRect(-3f, 34f, 9f, 98f), Rect.MinMaxRect(-6f, 158f, 6f, 172f) };
            foreach (var (z, gaps) in IndDividers)
            {
                roads.Add(Rect.MinMaxRect(-149f, z - 3.6f, 149f, z + 3.6f));
                foreach (var (x, width) in gaps)
                    roads.Add(Rect.MinMaxRect(x - width * 0.5f, z - 11f, x + width * 0.5f, z + 11f));
            }
            return roads;
        }

        /// <summary>
        /// Обочины: вдоль заборов между поясами и под стенами цехов лежит заводское добро, посередине остаётся проезд.
        /// Зовётся последним: сначала встают цеха и дворы, обочинам достаётся, что осталось.
        /// </summary>
        private static void IndRoadside(WorksSite s)
        {
            s.Free.RemoveAll(r => r.width > 290f && r.height > 7f);
            string[] fence = { Wk + "Bin", Wk + "SheetStack", "Quarry/Tyres", Wk + "PipeSpill", Wk + "Drums", "MeatPlant/Pallets_B", Wk + "Ingots", "MeatPlant/GasTank", "Quarry/Sacks", "MeatPlant/Dumpster", Wk + "GearPile", "MeatPlant/Pallets_A" },
                verge = { "Quarry/Reel", "OilDepot/Debris_A", Wk + "Ingots", "MeatPlant/Pallets_A", Tp + "PipePile", Wk + "SheetStack", "Quarry/Blocks_A", Wk + "Drums", "MeatPlant/Dumpster", Wk + "Welder", "Quarry/Cart_A", "OilDepot/Pump" };
            int placed = 0;
            for (int i = 0; i < IndDividers.Length; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float z = IndDividers[i].z, a = z + side * 0.45f, b = z + side * 2.7f, c = z + side * 4.9f, d = z + side * 8.4f;
                    placed += s.Line(Rect.MinMaxRect(-147f, Mathf.Min(a, b), 147f, Mathf.Max(a, b)), 5.6f, 0.5f, 90 + i * 2 + (side > 0f ? 1 : 0), fence);
                    placed += s.Line(Rect.MinMaxRect(-147f, Mathf.Min(c, d), 147f, Mathf.Max(c, d)), 7.4f, 1.4f, 110 + i * 2 + (side > 0f ? 1 : 0), verge);
                }
            Debug.Log("[Survival Life] Завод: на обочинах " + placed + ".");
        }

        /// <summary>
        /// Фонари: у проездов между поясами, над воротами цехов, у выходов. Горят только ночью, каждый третий моргает или разбит,
        /// между ними остаётся темнота.
        /// </summary>
        private static void IndNightLamps(WorksSite s)
        {
            int number = 0;
            foreach (var (z, gaps) in IndDividers)
                foreach (var (x, width) in gaps)
                {
                    number++;
                    float side = number % 2 == 0 ? 1f : -1f;
                    if (number % 5 != 3) // часть проездов совсем тёмная
                        s.Street(x + side * (width * 0.5f + 1.3f), z - 1.3f, side > 0f ? 225f : 135f, number % 7 == 5 ? 2 : number % 3 == 1 ? 1 : 0);
                }
            foreach (var (x, z, state) in new[] { (-7.6f, -240f, 0), (7.6f, -222f, 1), (-7.6f, -206f, 0) })
                s.Street(x, z, x < 0f ? 90f : 270f, state);
            foreach (var (x, z, state) in new[] { (-96f, 62f, 0), (-24f, 74f, 1), (30f, 62f, 0), (100f, 74f, 2), (126f, 62f, 0) }) // вдоль путей
                s.Street(x, z, 180f, state);
            foreach (Vector3 exit in IndExits.Append(IndExit)) // у выходов свет зеленоватый: их видно издалека
            {
                float x = exit.x - Mathf.Sign(exit.x) * 1f, z = exit.z + (exit.z > 200f || exit.z < -200f ? -5.6f * Mathf.Sign(exit.z) : 5.4f);
                s.Put(Wk + "CageLamp", x, z);
                s.Light(new Vector3(x, 3.2f, z - 0.72f), 9f, new Color(0.62f, 1f, 0.66f) * 0.8f);
            }
            // Над воротами цехов — жестяные лампы снаружи
            foreach (var (x, z, state) in new[] { (-48f, -186f, 0), (0f, -186f, 0), (48f, -186f, 1), (-32f, -106f, 0), (-10f, -34f, 1), (-44f, 172f, 1), (0f, 172f, 0), (44f, 172f, 0), (110f, -240f, 0) })
                s.Light(new Vector3(x, 4.2f, z - 0.9f), 6.5f, new Color(1f, 0.80f, 0.48f) * 0.8f, state == 1);
        }

        private static void IndFences(WorksSite s)
        {
            float w = IndHalfWidth, l = IndHalfLength;
            string[] slabs = new[] { "WkFence_A", "WkFence_A", "WkFence_A", "WkFence_C", "WkFence_A", "WkFence_B", "WkFence_A" }.Select(k => Wk + k).ToArray(),
                walls = new[] { "WkDiv_A", "WkDiv_B", "WkDiv_B", "WkDiv_A", "WkDiv_C" }.Select(k => Wk + k).ToArray();
            var none = new (float, float)[0];
            s.Wall("FenceN", true, l, -w - 0.5f, w + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceE", false, w, -l - 0.5f, l + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceW", false, -w, -l - 0.5f, l + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceS", true, -l, -w - 0.5f, w + 0.5f, new[] { (0f, 9.4f) }, slabs, 4f, 3f, 0.5f, null);
            // Главные ворота ставит IndConvoy: они открываются
            for (int i = 0; i < IndDividers.Length; i++)
                s.Wall("Divider" + i, true, IndDividers[i].z, -w + 0.5f, w - 0.5f, IndDividers[i].gaps, walls, 4f, 2.4f, 0.5f, Wk + "WkDivPost");
        }

        // ---------- Проходная, контора, гараж (z −250…−194) ----------

        private static void IndGateYard(WorksSite s, Material rooms, Material shop)
        {
            // Контора: свои стены, комнаты внутри
            string[] street = { Wk + "OfE_A", Wk + "OfE_B", Wk + "OfE_A", Wk + "OfE_C" }, inner = { Wk + "OfI_A", Wk + "OfI_B", Wk + "OfI_A", Wk + "OfI_C" };
            Rect o = IndOffice;
            var none = new (float, float)[0];
            s.Wall("OfficeS", true, o.yMin, o.xMin, o.xMax, none, street, 4f, 3.6f, 0.7f, Wk + "OfPost");
            s.Wall("OfficeW", false, o.xMin, o.yMin, o.yMax, none, street, 4f, 3.6f, 0.7f, Wk + "OfPost");
            s.Wall("OfficeN", true, o.yMax, o.xMin, o.xMax, new[] { (-110f, 3f) }, inner, 4f, 3.6f, 0.7f, Wk + "OfPost");
            s.Wall("OfficeE", false, o.xMax, o.yMin, o.yMax, new[] { (-214f, 3f) }, inner, 4f, 3.6f, 0.7f, Wk + "OfPost");
            s.Wall("OfficeRow", true, -222f, o.xMin, o.xMax, new[] { (-126f, 3f), (-110f, 3f), (-94f, 3f) }, inner, 4f, 3.6f, 0.5f, Wk + "OfPost");
            foreach (float x in new[] { -118f, -102f })
                s.Wall("OfficeSide" + (x < -110f ? 1 : 2), false, x, o.yMin, -222f, none, inner, 4f, 3.6f, 0.5f, null);
            foreach (var (x, z) in new[] { (-110f, -208f), (-126f, -222f), (-110f, -222f), (-94f, -222f) })
                Oil(s.Root, Wk + "OfDoor", new Vector3(x, 0f, z), Vector3.back);
            Oil(s.Root, Wk + "OfDoor", new Vector3(o.xMax, 0f, -214f), Vector3.left);
            s.Rooms.Add(o);
            MeatFloor(s.Root, "Floor_Office", o, 0.01f, rooms);
            s.All(Tp + "Desk", 180f, (-126f, -231f), (-94f, -230f), (-125f, -214.5f), (-117.5f, -214.5f), (-100f, -214.5f));
            s.All("OilDepot/Desk", 180f, (-110f, -231f), (-93f, -216.5f));
            s.All(Tp + "Cabinet", 180f, (-131.6f, -223.2f), (-115.5f, -223.2f), (-99.3f, -223.2f), (-130f, -209f), (-126.6f, -209f), (-98f, -209f), (-94.6f, -209f));
            s.All(Wk + "Locker", 180f, (-120.4f, -223f), (-104.2f, -223f), (-88.4f, -223f), (-120f, -209f), (-117f, -209f));
            s.Crate(-131f, -235f);
            s.Crate(-106f, -235.6f);
            s.Crate(-89f, -210f);
            s.Lamp(-104f, -211.5f);

            // Гараж
            Rect g = IndGarage;
            s.Hall("Garage", g, new[] { (110f, 4f) }, new[] { (97f, 5f), (123f, 5f) }, new[] { (-223f, 5f) }, none, shop);
            s.Put("MeatPlant/Truck_Open", 123f, -225f, 180f);
            s.Put("Quarry/DumpTruck_A", 110f, -221f, 0f); // ворота напротив (x 97) — место грузовика роты
            s.All("MeatPlant/Forklift", 150f, (90f, -231f), (110f, -230f));
            s.All("Workbench/Bench_A", 180f, (104f, -207.8f), (131.5f, -207.8f));
            s.Put("Workbench/Bench_C", 113f, -207.8f);
            s.All("MeatPlant/Rack_A", 270f, (134.6f, -213f), (134.6f, -217f), (134.6f, -230f));
            s.All("Quarry/Tyres", 180f, (87f, -236.5f), (105f, -237f), (131f, -236.6f));
            s.Put(Wk + "Lathe", 116.5f, -236.8f, 0f);
            s.Crate(132f, -233.6f);
            s.Crate(86.6f, -209f);
            s.Lamp(110f, -214f);
            s.Lamp(88f, -218.5f, true);
            s.Air("FX_WorksSparks", 113.5f, 1.4f, -208.6f, true);
            s.Put(Wk + "Cabinets", 90f, -207.2f);
            s.FillRoom(g, 6.4f, 1.6f, 15, Wk + "Welder", Wk + "Bin", Wk + "SheetStack", "Quarry/Tyres", Wk + "GearPile", "MeatPlant/GasTank", "OilDepot/Barrel_A");

            // Двор: машины в ряд, пост на въезде
            s.All("MeatPlant/Truck_A", 180f, (-66f, -217f), (-58f, -218f), (-34f, -217f));
            s.Put("MeatPlant/Truck_B", -26f, -218f, 0f);
            s.Put(Tp + "Truck_A", 28f, -217f, 180f);
            s.Put("OilDepot/Tanker_A", 36f, -217f, 180f);
            s.Put("OilDepot/Tanker_Burnt", 58f, -219f, 164f);
            s.Put("MeatPlant/Truck_B", 67f, -217f, 0f);
            s.Put("OilDepot/Booth", 13.5f, -241f, 270f);
            s.All("OilDepot/LampMast", 180f, (-9f, -230f), (9f, -209f), (-46f, -204f), (48f, -205f), (-80f, -204f), (80f, -244f));
            foreach (var (x, z) in new[] { (-9f, -230f), (9f, -209f), (-46f, -204f), (48f, -205f) })
                s.Air("FX_WorksLamp", x, 5.6f, z - 0.8f, x < 0f);
            s.All(Wk + "Barricade", 180f, (-11f, -200f), (-15f, -200.6f)); // справа от дороги едет грузовик
            s.Put(Wk + "CoFlag", -19f, -200.5f);
            s.Put(Wk + "Totem", 20.5f, -205.8f);
            IndFire(s, 25f, -206f);
            s.Crate(-46f, -216f);
            s.Crate(47f, -213f);
            s.Crate(-140f, -214f);
            s.Crate(141f, -236f);
            s.Fill(Rect.MinMaxRect(-82f, -248f, -10f, -226f), 9f, 1.9f, 11, "MeatPlant/Pallets_A", "Quarry/Tyres", "SalvageCars/Ash", Wk + "Ingots", "MeatPlant/Dumpster", "Quarry/Reel", "SalvageCars/Oxide", Tp + "PipePile");
            s.Fill(Rect.MinMaxRect(18f, -248f, 82f, -226f), 9f, 1.9f, 12, "SalvageCars/Moss", "MeatPlant/Pallets_B", "Quarry/Pipes", "MeatPlant/Dumpster", Wk + "Drums", "SalvageCars/Ochre", "Quarry/Sacks", Tp + "Skip");
            s.Fill(Rect.MinMaxRect(-149f, -236f, -135.5f, -199f), 7f, 1.6f, 13, "MeatPlant/Dumpster", "OilDepot/Debris_A", "MeatPlant/Pallets_A", "Quarry/Tyres");
            s.All(Wk + "Barricade", 180f, (-30f, -205f), (33f, -205.4f));
            s.Fill(Rect.MinMaxRect(-84f, -248f, 82f, -199f), 7f, 1.7f, 14, "MeatPlant/Pallets_C", "OilDepot/Debris_B", "Quarry/Cart_A", Wk + "GearPile", "SalvageCars/Lagoon", "Quarry/Reel", Wk + "SheetStack", "Quarry/Tyres", Wk + "Bin", "OilDepot/Barrel_A", "MeatPlant/Dumpster", Wk + "Duct", "SalvageCars/Moss");
        }

        /// <summary>Бочка с огнём: пламя, дым и дрожащий отсвет.</summary>
        private static void IndFire(WorksSite s, float x, float z)
        {
            s.Put("Quarry/FireDrum", x, z);
            var fire = new GameObject("DrumFire").transform;
            fire.position = new Vector3(x, 0f, z);
            OilFlame(fire, new Vector3(x, 0.85f, z), 0.55f, 0.18f, 0.7f);
            s.Effects.AddInEditor(fire.gameObject, false);
            s.Air("FX_WorksFireLight", x, 1.7f, z - 0.3f);
            s.Light(new Vector3(x, 1.5f, z), 6f, new Color(1f, 0.52f, 0.20f) * 0.7f, false, true);
            s.Air("FX_WorksFireSmoke", x, 1.7f, z);
        }

        // ---------- Механический цех (z −186…−126) ----------

        // Мелочь, которой заставлены цеха: между крупными станками не должно быть пусто
        private static readonly string[] ShopLitter =
        {
            Wk + "Bin", Wk + "SheetStack", Wk + "Welder", Wk + "ShelfParts", Wk + "GearPile", "MeatPlant/Pallets_A", Wk + "Mill", Wk + "Duct", "Workbench/Bench_D", "OilDepot/Barrel_A",
            Wk + "Blower2", Wk + "Bin", Wk + "Lathe", "Quarry/Reel", Wk + "Ingots",
        };

        private static void IndMachineShop(WorksSite s, Material floor)
        {
            s.Hall("Shop", IndShop, new[] { (-50f, 5f), (0f, 5f), (50f, 5f) }, new[] { (-24f, 5f), (24f, 5f) }, new[] { (-156f, 5f) }, new[] { (-156f, 5f) }, floor);
            foreach (float bay in new[] { -38f, 38f }) // два пролёта с мостовыми кранами
            {
                foreach (float x in new[] { bay - 6f, bay + 6f })
                {
                    foreach (float z in new[] { -178f, -162f, -146f, -130f })
                        s.Put(Wk + "Column", x, z);
                    foreach (float z in new[] { -170f, -154f, -138f })
                        s.Put(Wk + "CraneRail", x, z, 90f);
                }
            }
            s.Put(Wk + "CraneBeam", -38f, -166f);
            s.Put(Wk + "CraneBeam", 38f, -142f);
            s.All(Wk + "Press", 180f, (-69f, -175f), (-60f, -175f), (-69f, -166f), (-58f, -164f), (-69f, -146f), (-58f, -146f), (-69f, -136f), (-58f, -136f),
                (59f, -166f), (68f, -166f), (59f, -146f), (68f, -146f), (59f, -136f), (68f, -136f), (68f, -175f));
            s.All(Wk + "Roller", 90f, (-38f, -176f), (-38f, -171.9f), (-38f, -152f), (-38f, -147.9f), (38f, -170f), (38f, -165.9f), (38f, -154f), (38f, -149.9f));
            s.All(Wk + "GearPile", 180f, (-38f, -140f), (38f, -160f), (-12f, -146f), (27f, -182f));
            s.All(Wk + "Ingots", 180f, (-38f, -162f), (38f, -178f), (38f, -134f), (12f, -146f));
            foreach (float x in new[] { -25f, -18.5f, -12f, 12f, 18.5f, 25f })
                foreach (float z in new[] { -174f, -166.5f, -139f })
                    s.Put(Wk + "Lathe", x, z, z < -170f ? 180f : 0f);
            s.All(Wk + "Mill", 180f, (-25f, -154f), (-20.5f, -154f), (-16f, -154f), (16f, -154f), (20.5f, -154f), (25f, -154f));
            s.All("MeatPlant/Rack_A", 180f, (-73f, -127.3f), (-69.6f, -127.3f), (-66.2f, -127.3f), (57f, -127.3f), (60.4f, -127.3f), (63.8f, -127.3f));
            s.All(Wk + "Locker", 270f, (74.8f, -182f), (74.8f, -179f), (74.8f, -170f), (74.8f, -141f));
            s.All("Workbench/Bench_B", 180f, (-8f, -127.6f), (8f, -127.6f));
            s.Put("OilDepot/FirePoint", 0f, -127.2f);
            s.Put("MeatPlant/Forklift", -30f, -160f, 140f);
            s.Put("MeatPlant/Forklift", 49f, -152f, 210f);
            s.Crate(-73.4f, -183f);
            s.Crate(-44f, -128f);
            s.Crate(-9f, -183f);
            s.Crate(9.5f, -160f);
            s.Crate(45f, -128f);
            s.Crate(72.6f, -160.6f);
            s.All(Wk + "Planer", 180f, (-52.5f, -181f), (-21f, -181.6f), (21f, -160.6f), (52f, -181f), (-19f, -132f), (18f, -132f));
            s.All(Wk + "Cabinets", 180f, (-55f, -127.4f), (-49.5f, -127.4f), (-35f, -127.4f), (33f, -127.4f), (50.5f, -127.4f), (70f, -127.4f));
            s.All(Wk + "ShelfParts", 270f, (74.7f, -174.6f), (74.7f, -165f), (74.7f, -147f), (74.7f, -136f));
            s.Free.Add(Rect.MinMaxRect(-76f, -158.6f, 76f, -153.4f));
            s.Free.Add(Rect.MinMaxRect(-3.4f, -186f, 3.4f, -126f));
            s.FillRoom(IndShop, 5.6f, 1.55f, 24, ShopLitter);
            foreach (var (x, z) in new[] { (-50f, -156f), (-8f, -164f), (8f, -146f), (50f, -164f), (-8f, -134f), (52f, -140f), (-64f, -156f) })
                s.Lamp(x, z, x > 0f);
            s.Air("FX_WorksSparks", -69f, 3.2f, -167.6f);
            s.Air("FX_WorksSparks", 38f, 4.6f, -143f);
            s.Air("FX_WorksSparks", 18.5f, 1.3f, -140f, true);
            foreach (var (x, z) in new[] { (-46f, -170f), (4f, -152f), (28f, -146f), (-20f, -161f), (62f, -156f), (-4f, -178f) })
                s.Air("FX_WorksDrip", x, 4f, z, x > 20f);
            s.Air("FX_WorksVent", -30f, 0.1f, -150f, true);
            s.Air("FX_WorksVent", 30f, 0.1f, -174f, true);
            foreach (var (x, z) in new[] { (-30f, -150f), (30f, -174f) })
                s.Put("Treatment/Hatch", x, z);
        }

        // ---------- По бокам цеха: металлолом и подстанция ----------

        private static void IndScrapAndPower(WorksSite s)
        {
            s.Put("Container40/Container40_Brick", -142f, -176f);
            s.Put("Container40/Container40_Olive", -92f, -180f, 90f);
            s.Put("Container40/Container40_Harbor", -124f, -128f, 90f);
            s.Put("Quarry/Excavator", -112f, -158f, 215f);
            s.Put("JunkMach/Press", -128f, -150f);
            s.Crate(-137f, -178f);
            s.Crate(-101f, -140f);
            s.Crate(-84f, -160f);
            s.Crate(-143f, -140f);
            s.Lamp(-100f, -166f);
            s.Lamp(-132f, -138f, true);
            IndFire(s, -118f, -170f);
            s.Air("FX_WorksSparks", -128f, 2.2f, -151.5f, true);
            s.Fill(Rect.MinMaxRect(-148.5f, -189f, -79f, -121f), 7.6f, 1.8f, 21, "SalvageCars/Stack", "CrushedCar/Bale_A", "JunkMach/Scrap_A", "SalvageCars/Ash", Wk + "GearPile", "CrushedCar/Bale_B", "JunkMach/Scrap_B", "SalvageCars/StackSea",
                "Quarry/Tyres", "CrushedCar/Bale_C", "JunkMach/Scrap_C", "SalvageCars/Oxide");

            // Подстанция за сеткой: гудят трансформаторы, искрят оборванные провода
            string[] mesh = { "Hospital/HFence_A", "Hospital/HFence_B", "Hospital/HFence_A", "Hospital/HFence_C" };
            Rect p = Rect.MinMaxRect(90f, -182f, 138f, -132f);
            s.Wall("PowerS", true, p.yMin, p.xMin, p.xMax, new[] { (114f, 6f) }, mesh, 6f, 2.8f, 0.35f, "Hospital/HPost");
            s.Wall("PowerN", true, p.yMax, p.xMin, p.xMax, new[] { (102f, 5f) }, mesh, 6f, 2.8f, 0.35f, "Hospital/HPost");
            s.Wall("PowerW", false, p.xMin, p.yMin, p.yMax, new[] { (-157f, 6f) }, mesh, 6f, 2.8f, 0.35f, "Hospital/HPost");
            s.Wall("PowerE", false, p.xMax, p.yMin, p.yMax, new[] { (-144f, 5f) }, mesh, 6f, 2.8f, 0.35f, "Hospital/HPost");
            s.All(Wk + "Trafo", 180f, (98f, -174f), (130f, -174f), (98f, -146f), (114f, -146f), (130f, -152f), (114f, -166f));
            s.All(Wk + "Portal", 180f, (103f, -166.5f), (125f, -160f), (106f, -139f), (125f, -139f));
            s.All("OilDepot/Cabinet", 180f, (120f, -133f), (117f, -133f));
            s.Put("Hospital/Generator", 132f, -164f);
            s.All("MeatPlant/Switch", 180f, (108f, -160f), (120f, -170f), (124f, -146f));
            s.Crate(134f, -178f);
            s.Crate(94f, -136f);
            s.Crate(144f, -186f);
            s.Lamp(108f, -174.5f);
            s.Lamp(122f, -154f, true);
            s.Air("FX_WorksSparks", 100.4f, 5.2f, -166.8f);
            s.Air("FX_WorksSparks", 125f, 5.2f, -139.4f);
            s.Air("FX_WorksSparks", 130f, 2.9f, -152.6f, true);
            s.Fill(Rect.MinMaxRect(91f, -181f, 137f, -133f), 9f, 2f, 22, "Quarry/Reel", "OilDepot/Debris_A", "Quarry/Pipes", "MeatPlant/GasTank");
            s.Fill(Rect.MinMaxRect(79f, -189f, 149f, -121f), 7.6f, 1.6f, 23, "Quarry/Reel", "MeatPlant/Dumpster", "Quarry/Blocks_A", "MeatPlant/Pallets_A", "OilDepot/Debris_B", "Treatment/Rings");
        }

        // ---------- Котельная, трубы, градирни, баки (z −106…−52) ----------

        private static void IndBoilerAndPipes(WorksSite s, Material floor)
        {
            s.Hall("Boilers", IndBoiler, new[] { (-46f, 5f), (-14f, 5f) }, new[] { (-32f, 5f) }, new[] { (-82f, 5f) }, new[] { (-82f, 5f) }, floor);
            foreach (var (x, z) in new[] { (-55f, -65f), (-46f, -65f), (-19f, -65f), (-10f, -65f), (-56f, -96f), (-31f, -92f), (-23f, -92f) })
            {
                s.Put("MeatPlant/Boiler", x, z);
                s.Air("FX_WorksSmoke", x, 5.2f, z, z > -80f);
                s.Air("FX_WorksFireLight", x, 1.3f, z - 3.6f, z < -80f);
            }
            s.All(Wk + "Slag", 180f, (-6.5f, -99f), (-20f, -101f));
            s.All(Tp + "BigPump", 180f, (-40f, -80f), (-24f, -78f));
            s.All(Tp + "BigValve", 180f, (-36f, -80f), (-20f, -78f), (-55f, -76f));
            s.All(Wk + "Locker", 270f, (-3.2f, -73f), (-3.2f, -91f));
            s.Put("OilDepot/FirePoint", -38.5f, -59.4f);
            s.Put("Quarry/Cart_B", -12f, -92f, 160f);
            s.Crate(-59.4f, -89f);
            s.Crate(-36f, -103f);
            s.Crate(-4.6f, -60.6f);
            s.Lamp(-40f, -91f);
            s.Lamp(-14f, -82f);
            s.Lamp(-50f, -76f, true);
            foreach (var (x, y, z, yaw, tilt) in new[] { (-24f, 1.5f, -79.6f, 180f, 60f), (-55f, 1.6f, -76.6f, 180f, 45f), (-3.4f, 3f, -66f, 270f, 70f) })
                s.Air("FX_WorksSteam", x, y, z, false, yaw, tilt);
            s.Put("Treatment/Hatch", -32f, -74f);
            s.Air("FX_WorksVent", -32f, 0.1f, -74f);

            s.All(Wk + "Cabinets", 180f, (-27f, -59.4f), (-24f, -59.4f));
            s.Free.Add(Rect.MinMaxRect(-62f, -84.4f, -52f, -79.6f));
            s.Free.Add(Rect.MinMaxRect(-34.6f, -106f, -29.4f, -95f));
            s.FillRoom(IndBoiler, 5.6f, 1.6f, 34, Wk + "Slag", Wk + "Bin", "Quarry/Pipes", Wk + "Duct", "OilDepot/Barrel_C", Wk + "Blower2", "Quarry/Cart_A", "OilDepot/Pump", Wk + "SheetStack", "Quarry/Firewood", Wk + "ShelfParts");

            // Градирни и трубы у западной ограды
            foreach (var (x, z) in new[] { (-107f, -90f), (-131f, -72f) })
            {
                Oil(s.Root, Wk + "Cooler", new Vector3(x, 0f, z), Vector3.back);
                OilRound(s.Solids, new Vector3(x, 0f, z), 6.6f, 8f);
                s.Take(Wk + "Cooler", new Rect(x - 6.4f, z - 6.4f, 12.8f, 12.8f));
                s.Air("FX_WorksVent", x - 4.5f, 0.6f, z - 7f);
                s.Air("FX_WorksVent", x + 3f, 0.6f, z - 7.4f, true);
            }
            s.All(Wk + "Stack", 180f, (-71f, -64f), (-71f, -99f));
            s.All(Tp + "BigPipe", 180f, (-118f, -98.4f), (-122f, -98.4f), (-90f, -76f), (-94f, -76f));
            s.Put(Wk + "PipeSpill", -88f, -96f);
            s.Puddle(-88f, -99.6f, (0f, 0f, 1.7f), (2.2f, -0.6f, 1.3f), (-2f, -0.9f, 1.1f));
            s.Put(Wk + "ToxSign", -84.4f, -102f);
            s.Crate(-141f, -88f);
            s.Crate(-96f, -60f);
            s.Crate(-116f, -72f);
            s.Lamp(-96f, -84f);
            s.Fill(Rect.MinMaxRect(-149f, -111f, -64f, -53f), 8f, 1.8f, 31, "Quarry/Pipes", Tp + "Rings", "OilDepot/Pump", Tp + "PipePile", "Quarry/Reel", Tp + "Skip", "OilDepot/Debris_A", "Quarry/Blocks_B", Tp + "Blower");

            // Двор труб
            foreach (float z in new[] { -100f, -64f })
                s.All("OilDepot/RackPipe", 180f, (15f, z), (24f, z), (33f, z), (50f, z), (59f, z));
            s.All("OilDepot/HighRack", 180f, (18f, -90f), (30f, -90f), (54f, -90f), (66f, -90f), (18f, -73f), (54f, -73f));
            s.All("OilDepot/BrokenPipe_A", 180f, (41.5f, -100f));
            s.Put(Wk + "PipeSpill", 41.5f, -65f);
            s.Puddle(41f, -68.6f, (0f, 0f, 2.1f), (2.8f, -0.8f, 1.5f), (-2.6f, -1.2f, 1.6f), (0.4f, -2.4f, 1.3f));
            s.Puddle(36f, -82f, (0f, 0f, 2.6f), (3.2f, 1.2f, 1.7f), (-2.9f, 0.6f, 1.5f), (1.2f, -2.4f, 1.4f));
            s.All(Wk + "ToxSign", 180f, (32f, -86.6f), (45.6f, -72.6f), (11f, -79f));
            s.All(Tp + "BigPump", 180f, (48f, -82f), (58f, -82f));
            s.All(Tp + "BigValve", 180f, (24f, -82f), (66f, -82f), (41.6f, -90f));
            s.Put("OilDepot/Manifold", 66f, -70f);
            foreach (var (x, y, z, yaw, tilt) in new[] { (41.5f, 1.1f, -100.7f, 180f, 50f), (24f, 1.7f, -82.7f, 180f, 55f), (66f, 1.6f, -82.7f, 180f, 40f), (54f, 4.2f, -91f, 180f, 60f), (18f, 4.2f, -74f, 180f, 60f), (59f, 1.4f, -64.7f, 180f, 45f) })
                s.Air("FX_WorksSteam", x, y, z, y > 4f, yaw, tilt);
            s.Crate(12f, -95f);
            s.Crate(70f, -99f);
            s.Crate(30f, -59.4f);
            s.Crate(48f, -58f);
            s.Lamp(11f, -86f);
            s.Lamp(46f, -94.6f, true);
            s.Fill(Rect.MinMaxRect(8f, -111f, 74f, -53f), 8f, 1.8f, 32, Tp + "PipePile", "OilDepot/Pump", "OilDepot/Debris_B", "Quarry/Pipes", Wk + "Drums", "MeatPlant/GasTank");

            // Баки
            foreach (var (x, z, kind) in new[] { (95f, -90f, "B"), (118f, -90f, "A"), (95f, -67f, "C"), (118f, -67f, "B") })
            {
                Oil(s.Root, "OilDepot/Tank_" + kind, new Vector3(x, 0f, z), Vector3.back);
                OilRound(s.Solids, new Vector3(x, 0f, z), 7.1f, 10f);
                HospSupport(s.Solids, new Vector3(x + (kind == "A" ? 3.8f : -7.6f), 1f, z + (kind == "A" ? -6.8f : -1.9f)), new Vector3(1.8f, 2f, 1.2f)); // патрубок или низ лестницы
                s.Take("OilDepot/Tank", new Rect(x - 7.6f, z - 7.4f, 15f, 14.8f));
            }
            s.All(Tp + "Caustic", 180f, (138f, -98f), (138f, -90f), (138f, -82f));
            s.Puddle(107f, -78.5f, (0f, 0f, 2.3f), (2.6f, -1f, 1.4f), (-2.4f, 1f, 1.6f));
            s.Put(Wk + "ToxSign", 103f, -80.6f);
            s.Crate(107f, -99f);
            s.Crate(129.6f, -73f);
            s.Crate(143f, -106f);
            s.Lamp(128f, -84f);
            s.Fill(Rect.MinMaxRect(81f, -111f, 149f, -53f), 7.6f, 1.7f, 33, Tp + "ToxDrums", "OilDepot/Pump", "Quarry/Pipes", Tp + "Ibc", "MeatPlant/Dumpster", "SalvageCars/Oxide", Tp + "Rings", "MeatPlant/Pallets_B");
        }

        // ---------- Химия (z −42…38) ----------

        private static void IndChemistry(WorksSite s, Material floor)
        {
            s.Hall("Chem", IndChem, new[] { (-60f, 5f), (-10f, 5f), (36f, 5f) }, new[] { (-40f, 5f), (20f, 5f) }, new[] { (0f, 5f) }, new[] { (0f, 5f) }, floor);
            foreach (float x in new[] { -81f, -74f, -67f })
                foreach (float z in new[] { -22f, -13f, 13f, 22f })
                    s.Put(Wk + "Vat", x, z, z > 0f ? 180f : 0f);
            foreach (var (x, z) in new[] { (-44f, -20f), (-34f, -20f), (-44f, 16f), (-34f, 24f), (-24f, 16f), (42f, 14f), (42f, 24f), (28f, 26f) })
                s.Put(Wk + "Reactor", x, z);
            s.All(Wk + "ReactorX", 180f, (-24f, -20f), (12f, -14f));
            foreach (float x in new[] { -54f, 0f })
                foreach (float z in new[] { -24f, -8f, 8f, 24f })
                    s.Put(Wk + "Column", x, z);
            s.Put(Wk + "PipeSpill", -36f, 0f);
            s.Put(Wk + "PipeSpill", 30f, -2f);
            // Лужи вытянуты поперёк проходов: их видно издалека и всегда есть, где обойти
            s.Puddle(-72f, -4f, (0f, 0f, 2.4f), (3.4f, 0.4f, 1.8f), (-3f, -0.8f, 1.5f));
            s.Puddle(-24f, -24.4f, (0f, 0f, 2.2f), (2.8f, -0.4f, 1.6f), (-2.4f, -1f, 1.4f), (0.6f, -2.2f, 1.3f));
            s.Puddle(-36f, -4f, (0f, 0f, 2f), (-3f, -0.6f, 1.6f), (2.8f, -1f, 1.7f), (5.4f, -0.4f, 1.1f));
            s.Puddle(-12f, 8f, (0f, 0f, 2.7f), (3f, 1.8f, 1.7f), (-2.6f, 1.6f, 1.8f), (0f, 3.6f, 1.5f));
            s.Puddle(12f, -18.6f, (0f, 0f, 2.4f), (3f, -0.6f, 1.6f), (-2.6f, -0.8f, 1.5f));
            s.Puddle(30f, -6f, (0f, 0f, 2.2f), (3.4f, -0.8f, 1.7f), (-3f, -0.4f, 1.6f), (6f, -0.2f, 1.2f));
            s.Puddle(14f, 10f, (0f, 0f, 2.8f), (3.2f, 2f, 1.8f), (-2f, -2.6f, 1.4f));
            s.Puddle(-60f, 20f, (0f, 0f, 1.8f), (0.4f, 2.6f, 1.4f), (-0.4f, -2.4f, 1.2f));
            s.All(Wk + "ToxSign", 180f, (-55.6f, -29f), (-14.6f, -29f), (31.6f, -29f), (-77f, -8.4f), (-46f, 5f), (20f, 4f), (-6f, 3f), (24f, -11f));
            s.All(Tp + "ChemRack_A", 180f, (-8f, 32.6f), (-4.6f, 32.6f), (-86f + 6f, 32.6f), (-76.4f, 32.6f), (36f, 32.6f), (39.4f, 32.6f));
            s.All(Tp + "ChemRack_B", 180f, (-52f, 32.6f), (-29f, 32.6f), (30f, 32.6f), (46f, 32.6f));
            s.All(Tp + "ChemRack_C", 270f, (52.6f, -12f), (52.6f, -16f), (52.6f, 8f));
            s.All(Tp + "Ibc", 180f, (8f, -30f), (11f, -30.6f), (47f, -28f), (50f, -26f), (-50f, -30f), (-47.6f, -29f));
            s.All(Wk + "Drums", 180f, (20f, -28f), (-31f, 8f), (46f, 5f), (-84f, 6f), (-62f, -10f), (6f, 22f));
            s.All(Tp + "Shower", 180f, (-55f, 30f), (3f, -31f));
            s.All(Tp + "WarnBoard", 180f, (-66f, -32.8f), (-16.6f, -32.8f), (29.6f, -32.8f));
            s.Crate(-85.6f, -31f);
            s.Crate(-85.6f, 28f);
            s.Crate(-40f, -30f);
            s.Crate(-16f, -8f);
            s.Crate(22f, 18f);
            s.Crate(51f, 29f);
            s.Crate(49f, -21f);
            s.Crate(4f, 30f);
            foreach (var (x, z) in new[] { (-60f, -2f), (-50f, 26f), (-18f, -30.6f), (-20f, 0f), (4f, -4f), (36f, -14f), (47f, -8f), (12f, 24f), (-70f, 30f) })
                s.Lamp(x, z, x > 0f || z > 24f);
            foreach (var (x, z) in new[] { (-66f, 4f), (-30f, 10f), (-4f, -18f), (20f, -4f), (46f, 20f), (-56f, 14f) })
                s.Air("FX_WorksDrip", x, 4f, z, x > 0f);
            s.Air("FX_WorksSteam", -34f, 1.3f, -0.7f, false, 180f, 40f);
            s.Air("FX_WorksSteam", 32f, 1.3f, -2.7f, false, 180f, 40f);
            s.Air("FX_WorksSteam", -44f, 4.4f, -21.4f, true, 180f, 60f);
            s.Air("FX_WorksSteam", 42f, 4.4f, 22.6f, true, 180f, 60f);
            s.Air("FX_WorksSparks", 0f, 4.2f, -8.7f, true);

            s.All(Wk + "Mixer", 180f, (-50f, -13f), (-46f, -9f), (-20f, 24f), (-15f, 26f), (20f, 27f), (6f, -8f), (18f, -22f), (46f, -4f), (-64f, 8f), (36f, 6f));
            s.All(Wk + "Cabinets", 180f, (-12f, 32.6f), (10.5f, 32.6f), (-61f, 32.6f));
            s.Free.Add(Rect.MinMaxRect(-88f, -2.6f, 54f, 2.6f));
            s.Free.Add(Rect.MinMaxRect(-13f, -34f, -7f, 34f));
            s.FillRoom(IndChem, 5.6f, 1.6f, 44, Wk + "Drums", Tp + "Ibc", Wk + "Mixer", Tp + "ToxDrums", Tp + "ChemRack_D", Wk + "Duct", "OilDepot/Pump", Wk + "Drums", Tp + "ToxBarrel", Tp + "ChemRack_A", Wk + "Bin", "MeatPlant/GasTank", Tp + "Rings");

            // Двор бочек
            s.Put("OilDepot/Tanker_Burnt", 74f, -30f, 200f);
            s.Put(Tp + "Truck_A", 112f, -30f, 90f);
            s.Put("Container40/Container40_Olive", 138f, -24f);
            s.Put("Container40/Container40_Harbor", 76f, 26f, 90f);
            s.All(Tp + "Caustic", 180f, (96f, 28f), (104f, 28f), (112f, 28f));
            s.Puddle(92f, -6f, (0f, 0f, 3.6f), (4.4f, 1.4f, 2.4f), (-4f, 1.6f, 2.2f), (1f, -4f, 1.9f));
            s.Puddle(122f, 6f, (0f, 0f, 3f), (-3.6f, 1.8f, 2f), (3f, -2.2f, 2f));
            s.Puddle(70f, 4f, (0f, 0f, 2f), (2.6f, 1f, 1.5f), (0.2f, -2.4f, 1.2f));
            s.All(Wk + "ToxSign", 180f, (85f, -10f), (98.6f, -10.6f), (115f, 0f), (64f, -2f), (66f, -36f));
            s.Crate(100f, 4f);
            s.Crate(132f, 24f);
            s.Crate(146f, 4f);
            s.Crate(62f, 34f);
            s.Lamp(82f, 10f);
            s.Lamp(108f, -14f);
            s.Lamp(130f, -10f, true);
            IndFire(s, 104f, 12f);
            s.Fill(Rect.MinMaxRect(57f, -42.5f, 149f, 39f), 6.6f, 1.7f, 41, Wk + "Drums", Tp + "ToxDrums", "MeatPlant/Pallets_A", Tp + "Ibc", Wk + "Drums", Tp + "ToxBarrel", Tp + "Skip", "OilDepot/AcidTank", "OilDepot/Debris_A", Wk + "Vat");

            // Отстойник: два больших ядовитых пруда, между ними проход
            s.Puddle(-122f, -20f, (0f, 0f, 7.5f), (9f, 3f, 4.6f), (-9f, -2f, 5f), (2f, 8f, 3.4f), (-3f, -8f, 3.6f));
            s.Puddle(-120f, 19f, (0f, 0f, 7f), (8.6f, -2f, 4.4f), (-9f, 1f, 4.6f), (-2f, 7.4f, 3.2f), (5f, -6.6f, 3f));
            s.All(Wk + "ToxSign", 180f, (-110f, -34f), (-136f, -31f), (-112f, 0f), (-132f, 0.6f), (-104f, 28f));
            s.Put(Wk + "PipeSpill", -104f, -6f);
            s.Put("SalvageCars/Oxide", -96f, 10f, 200f);
            s.All(Tp + "Aerator", 180f, (-121f, -21f), (-119f, 19f));
            s.Air("FX_WorksSteam", -102f, 1.3f, -6.7f, false, 180f, 40f);
            s.Crate(-122f, -1f);
            s.Crate(-145f, 32f);
            s.Crate(-96f, -30f);
            s.Lamp(-100f, 2f);
            s.Lamp(-140f, -2f, true);
            s.Fill(Rect.MinMaxRect(-149f, -42.5f, -90f, 39f), 7f, 1.6f, 42, Tp + "Rings", "OilDepot/Debris_A", Tp + "ToxBarrel", "Quarry/Blocks_A", Tp + "BigPump", Wk + "Drums", "OilDepot/Debris_B");
        }

        // ---------- Железная дорога (z 50…90) ----------

        private static void IndRailway(WorksSite s)
        {
            var rng = new System.Random(810);
            foreach (float z in IndTracks)
            {
                s.Free.Add(Rect.MinMaxRect(-150f, z - 1.7f, 150f, z + 1.7f));
                for (int i = -19; i <= 19; i++) // путь уходит и за ограду
                    Oil(s.Root, "OilDepot/Track", new Vector3(i * 10f, 0f, z), Vector3.back);
            }
            float[] lanes = { -126f, -56f, 5f, 63f, 126f };
            string[] order = { "Tank", "Closed", "Open", "Flat", "Tank", "Open", "Closed", "Hot", "Flat", "Open" };
            int next = 0;
            for (int row = 0; row < IndTracks.Length; row++)
                for (float x = -140f + row * 3f; x < 142f; x += 12.4f)
                {
                    if (lanes.Any(l => Mathf.Abs(l - x) < 10.4f) || rng.NextDouble() < 0.16)
                        continue;
                    float z = IndTracks[row];
                    string kind = order[next++ % order.Length];
                    if (kind != "Open" || true)
                    {
                        Oil(s.Root, "OilDepot/WagFrame", new Vector3(x, 0f, z), Vector3.back);
                        HospSupport(s.Solids, new Vector3(x, 0.62f, z), new Vector3(11.3f, 1.24f, 2.2f));
                    }
                    void Load(string id, float height, Vector3 size)
                    {
                        Oil(s.Root, id, new Vector3(x, 0f, z), Vector3.back);
                        HospSupport(s.Solids, new Vector3(x, height * 0.5f, z), new Vector3(size.x, height, size.z));
                    }
                    switch (kind)
                    {
                        case "Tank": Load(next % 2 == 0 ? "OilDepot/TankCar_A" : "OilDepot/TankCar_B", 4.2f, new Vector3(10f, 0f, 2.6f)); break;
                        case "Closed": Load(next % 2 == 0 ? "OilDepot/Boxcar_A" : "OilDepot/Boxcar_B", 3.5f, new Vector3(10f, 0f, 2.8f)); break;
                        case "Open": Load("OilDepot/Boxcar_A", 3.5f, new Vector3(10f, 0f, 2.8f)); break;
                        default: // платформа с болванками или трубами
                            foreach (float dx in new[] { -3.4f, 0f, 3.4f })
                                Oil(s.Root, kind == "Hot" ? Wk + "Ingots" : "Quarry/Pipes", new Vector3(x + dx, 1.34f, z), Vector3.back);
                            HospSupport(s.Solids, new Vector3(x, 1.2f, z), new Vector3(9.6f, 2.4f, 2f));
                            break;
                    }
                    s.Taken.Add(("Вагон", new Rect(x - 5.7f, z - 1.6f, 11.4f, 3.2f)));
                }
            // Сошедшие с рельсов вагоны с открытым боком: внутри добыча
            foreach (var (x, z) in new[] { (-92f, 74f), (-26f, 62f), (34f, 74f), (96f, 62f) })
            {
                s.Put("OilDepot/Boxcar_OS", x, z);
                s.Taken.RemoveAll(t => t.id == "OilDepot/Boxcar_OS" && t.area.width < 11f && t.area.Contains(new Vector2(x + 2.4f, z)));
                s.Crate(x + 2.4f, z);
                Transform crate = s.Environment.Find("Crates").GetChild(s.Environment.Find("Crates").childCount - 1);
                crate.position = new Vector3(x + 2.4f, 0.72f, z);
                s.Taken.Add(("OilDepot/Boxcar_OS", new Rect(x - 5f, z - 1.5f, 10f, 3f)));
            }
            s.All("OilDepot/LoadArm", 180f, (-108f, 62f), (48f, 62f), (110f, 74f));
            s.All("MeatPlant/Forklift", 200f, (-74f, 62f), (20f, 74f));
            s.Put("OilDepot/Booth", -8f, 74f);
            s.Crate(-142f, 86f);
            s.Crate(-40f, 86f);
            s.Crate(76f, 87f);
            s.Crate(136f, 87f);
            s.Crate(-104f, 51f);
            foreach (var (x, z) in new[] { (-116f, 74f), (-66f, 74f), (-12f, 62f), (56f, 74f), (118f, 62f), (84f, 86f), (-90f, 86f) })
            {
                s.Put("OilDepot/LampMast", x, z);
                s.Air("FX_WorksLamp", x, 5.6f, z - 0.8f, x > 60f || z > 80f);
            }
            IndFire(s, -46f, 51.5f);
            IndFire(s, 72f, 74f);
            foreach (var (z0, z1, seed) in new[] { (48.6f, 54.2f, 51), (58f, 66f, 52), (70f, 78f, 53), (82f, 90f, 54) })
                s.Fill(Rect.MinMaxRect(-149f, z0, 149f, z1), z1 - z0 < 6f ? 7f : 8f, 1.4f, seed, "MeatPlant/Pallets_A", "Quarry/Reel", "OilDepot/Debris_B", "MeatPlant/Pallets_C", Wk + "Ingots", "Quarry/Blocks_A", "Quarry/Sacks", "OilDepot/Barrel_A", "Quarry/Pipes");
        }

        // ---------- Лагерь группировки (z 98…160) ----------

        private static void IndCamp(WorksSite s)
        {
            // Частокол из баррикад и мешков с проходами против ворот
            foreach (var (x0, x1) in new[] { (-84f, -60f), (-52f, -2f), (12f, 59f), (67f, 86f) })
                for (float x = x0 + 1.8f; x < x1 - 1.4f; x += 3.6f)
                    s.Put(Wk + "Barricade", x, 102f + Mathf.Sin(x) * 0.25f);
            Material sand = GetOrCreateMaterial("Quarry_Sandbag", new Color(0.62f, 0.55f, 0.38f));
            Transform bags = JunkDistrict(s.Environment, "Sandbags");
            foreach (var (x, z, length, angle) in new[] { (-14f, 112f, 8f, 0f), (22f, 112f, 8f, 0f), (-40f, 118f, 7f, 90f), (44f, 118f, 7f, 90f), (-10f, 144f, 7f, 0f), (14f, 144f, 7f, 0f) })
            {
                CreateSandbagWall(bags, new Vector3(x, 0f, z), length, 0f, sand);
                Transform wall = bags.GetChild(bags.childCount - 1);
                if (angle > 0f)
                    wall.localScale = new Vector3(wall.localScale.z, wall.localScale.y, wall.localScale.x);
                QuarryBags(s.Root, wall);
                s.Take("Мешки", new Rect(x - wall.localScale.x * 0.5f, z - wall.localScale.z * 0.5f, wall.localScale.x, wall.localScale.z));
            }
            s.All("Quarry/Watchtower", 180f, (-52f, 108f), (60f, 108f), (-78f, 150f), (80f, 150f));
            foreach (var (x, z) in new[] { (-20f, 106f), (28f, 106f), (-60f, 132f), (62f, 132f) })
            {
                s.Put("Quarry/Searchlight", x, z);
                s.Air("FX_WorksLamp", x, 4.4f, z - 2f, x > 40f);
                s.Beam(new Vector3(x, 3.6f, z), x * 1.15f + (z < 110f ? 0f : -14f), z - 14f, 18f, x > 40f);
            }
            int tent = 0; // палатки мародёров рядами, у каждой вещи хозяина
            foreach (var (x, z) in new[] { (-70f, 151f), (-61f, 152f), (-52f, 151f), (-41f, 152f), (-32f, 151f), (-23f, 152f), (31f, 152f), (40f, 151f), (49f, 152f), (60f, 151f), (69f, 152f),
                (-72f, 123f), (-64f, 121f), (64f, 121f), (72f, 123f), (80f, 121f), (-80f, 121f) })
            {
                s.Put("MarauderTent/Tent_" + "ABC"[tent % 3], x, z, 180f + (tent * 37 % 25 - 12));
                s.Put(tent % 2 == 0 || z < 130f || x == 60f ? "Quarry/Sacks" : "OilDepot/Debris_A", x + 3.6f, z - 2.6f, 150f + tent * 40f);
                if (tent % 3 != 1) // у входа висит лампа
                    s.Light(new Vector3(x + 1.2f, 1.7f, z - 2.4f), 4.6f, new Color(1f, 0.66f, 0.32f) * 0.85f, tent % 5 == 2);
                tent++;
            }
            s.All("Hospital/Cot_A", 180f, (-56f, 144f), (36f, 144f), (76f, 114f));
            s.All("Hospital/Cot_B", 180f, (-52f, 144.4f), (45f, 144.4f), (-78f, 114f));
            s.Crate(-56.5f, 153f);
            s.Crate(35.5f, 153.4f);
            s.Crate(-68f, 125.6f);
            s.Crate(68f, 125.6f);
            // Площадь: костёр, столы, кухня, оружие; над всем — знамёна
            s.Put("JunkOffice/Campfire", 4f, 128f);
            var fire = new GameObject("CampFire").transform;
            fire.position = new Vector3(4f, 0f, 128f);
            OilFlame(fire, new Vector3(4f, 0.25f, 128f), 0.9f, 0.4f, 1.2f);
            s.Effects.AddInEditor(fire.gameObject, false);
            s.Air("FX_WorksFireLight", 4f, 1.4f, 128f);
            s.Light(new Vector3(4f, 1.6f, 128f), 10f, new Color(1f, 0.52f, 0.20f) * 0.9f, false, true);
            foreach (var (x, z) in new[] { (-52f, 108f), (60f, 108f), (-78f, 150f), (80f, 150f) }) // прожекторы на вышках
                s.Beam(new Vector3(x, 5f, z), x * 0.72f, z < 130f ? 92f : 132f, 22f);
            s.Air("FX_WorksFireSmoke", 4f, 1.5f, 128.4f);
            s.All("Quarry/MessTable", 180f, (-6f, 131f), (14f, 131f), (-6f, 124f), (14f, 124f));
            s.All(Wk + "CoFlag", 180f, (-4f, 108f), (14f, 108f), (-34f, 134f), (40f, 134f), (4f, 140f));
            s.All(Wk + "Totem", 180f, (-8f, 116f), (18f, 116f), (-62f, 104.8f), (74f, 104.8f));
            s.Put("Quarry/Trailer_A", 4f, 153f);
            s.Put("Quarry/FieldStove", -20f, 136f);
            s.Put("Quarry/WaterTank", -26f, 136f);
            s.Put("Quarry/Firewood", -15f, 137f);
            s.All("Quarry/GunRack", 180f, (24f, 136f), (28f, 136f));
            s.Put("Quarry/WashStand", -46f, 128f);
            s.Put("Quarry/Laundry_A", -48f, 138f);
            s.All("Quarry/Toilet", 180f, (52f, 138f), (55f, 138f));
            s.Put("Quarry/Generator", 34f, 122f);
            s.All("Quarry/Sacks", 180f, (-22f, 130f), (22f, 122f), (-34f, 122f), (50f, 126f));
            s.All("Quarry/BossDesk", 180f, (4f, 146.6f));
            s.Crate(-12f, 153f);
            s.Crate(20f, 153.6f);
            s.Crate(44f, 128f);
            s.Crate(-56f, 116f);
            IndFire(s, -26f, 116f);
            IndFire(s, 36f, 112f);
            IndFire(s, -58f, 140f);
            IndFire(s, 62f, 140f);
            s.Lamp(-32f, 128f, true);
            s.Lamp(46f, 144f, true);
            s.Fill(Rect.MinMaxRect(-86f, 105f, 88f, 160f), 9f, 2.2f, 61, "Quarry/Tyres", "MeatPlant/Pallets_A", "Hospital/FuelDrum", "Quarry/Reel", "Quarry/Sacks", "Quarry/Firewood", "Hospital/Gabion_A", "OilDepot/Barrel_C");

            // Стоянка мародёров и склад горючего
            s.Put("MeatPlant/Truck_Open", -98f, 115f, 180f);
            s.Put("MeatPlant/Truck_A", -106f, 115f, 180f);
            s.Put("OilDepot/Tanker_B", -114f, 116f, 180f);
            s.Put("Quarry/Bulldozer", -128f, 116f, 200f);
            s.Put("Container40/Container40_Olive", -142f, 134f);
            s.Put("Container40/Container40_Brick", -136f, 134f);
            s.All("OilDepot/HoseRack", 180f, (-100f, 146f), (-110f, 146f));
            s.Put("OilDepot/PumpHouse", -118f, 136f);
            s.Put(Wk + "CoFlag", -92f, 106f);
            s.Crate(-106f, 128f);
            s.Crate(-130f, 146f);
            s.Crate(-146f, 154f);
            IndFire(s, -96f, 130f);
            s.Lamp(-122f, 124f);
            s.Fill(Rect.MinMaxRect(-149f, 99f, -89f, 160f), 7.4f, 1.8f, 62, "Hospital/FuelDrum", "Quarry/Tyres", "SalvageCars/Ash", "OilDepot/Barrel_A", "MeatPlant/Pallets_B", "SalvageCars/Moss", "Quarry/Compressor", "OilDepot/Pump");

            // Карьерная техника и отвалы на востоке
            s.Put("Quarry/DumpTruck_A", 104f, 112f, 160f);
            s.Put("Quarry/DumpTruck_B", 124f, 144f, 230f);
            s.Put("Quarry/Conveyor", 122f, 122f);
            s.Put("Quarry/Excavator", 106f, 144f, 150f);
            s.Crate(96f, 128f);
            s.Crate(140f, 112f);
            s.Crate(114f, 134f);
            s.Lamp(112f, 114f);
            s.Fill(Rect.MinMaxRect(91f, 99f, 149f, 160f), 7.8f, 1.8f, 63, Wk + "Slag", "Quarry/Gravel_A", Wk + "Slag", "Quarry/Gravel_B", "Quarry/Boulder_A", "Quarry/Cart_A", Wk + "Slag", "Quarry/Blocks_B");
        }

        // ---------- Литейный цех, двор сырья, шлак (z 172…246) ----------

        private static void IndFoundryAndYards(WorksSite s, Material floor)
        {
            s.Hall("Foundry", IndFoundry, new[] { (-44f, 5f), (0f, 5f), (44f, 5f) }, new[] { (-24f, 5f), (24f, 5f) }, new[] { (206f, 5f) }, new[] { (206f, 5f) }, floor);
            foreach (var (x, z) in new[] { (-59f, 236f), (-50f, 236f), (-41f, 236f), (41f, 236f), (50f, 236f), (59f, 236f), (-8f, 237f), (8f, 237f) })
            {
                s.Put(Wk + "Furnace", x, z);
                s.Air("FX_WorksEmbers", x, 1.2f, z - 2.6f, Mathf.Abs(x) == 50f);
                s.Air("FX_WorksSmoke", x, 5.8f, z, true);
            }
            foreach (float bay in new[] { -40f, 40f })
            {
                foreach (float x in new[] { bay - 6f, bay + 6f })
                {
                    foreach (float z in new[] { 182f, 198f, 214f })
                        s.Put(Wk + "Column", x, z);
                    foreach (float z in new[] { 190f, 206f })
                        s.Put(Wk + "CraneRail", x, z, 90f);
                }
                s.Put(Wk + "CraneBeam", bay, bay < 0f ? 202f : 192f);
                s.All(Wk + "Ladle", 180f, (bay, 224f), (bay + 9f * Mathf.Sign(bay), 226f), (bay, bay < 0f ? 200f : 190f));
                s.All(Wk + "Molds", 180f, (bay, 212f), (bay, 208f), (bay, 194f), (bay, 186f));
            }
            foreach (float side in new[] { -1f, 1f })
            {
                s.All(Wk + "Molds", 90f, (side * 54f, 180f), (side * 54f, 188f), (side * 54f, 196f), (side * 54f, 216f), (side * 60f, 184f), (side * 60f, 192f));
                s.All(Wk + "Ingots", 180f, (side * 61f, 216f), (side * 61f, 221f), (side * 27f, 184f), (side * 27f, 204f), (side * 27f, 226f));
                s.All(Wk + "Slag", 180f, (side * 27f, 194f), (side * 60f, 176.4f));
            }
            // Середина — просторная площадка: посередине литейный ковш с формами, по углам укрытия роты
            s.Put(Wk + "Ladle", FoundryLadle.x, FoundryLadle.z);
            foreach (var (x, z) in WatchmanColumns)
                s.Put(Wk + "Column", x, z);
            s.All(Wk + "Molds", 180f, (-5.4f, 206.6f), (5.4f, 206.6f));
            s.All(Wk + "Molds", 90f, (-6f, 201f), (6f, 201f));
            s.Air("FX_WorksEmbers", 0f, 2.1f, 205f);
            s.All(Wk + "Barricade", 180f, (-13f, 194f), (13f, 194f), (-13f, 216f), (13f, 216f));
            s.All(Wk + "Ingots", 180f, (-10f, 189f), (15f, 200f), (-15.5f, 203f), (9f, 220f));
            s.All("Quarry/Cart_A", 150f, (-6f, 215f), (6.6f, 193f));
            s.All(Wk + "Roller", 180f, (-12f, 227f), (-7.9f, 227f), (7.9f, 227f), (12f, 227f));
            s.All(Wk + "GearPile", 180f, (-18f, 178f), (18f, 178f));
            s.Put("MeatPlant/Forklift", 18f, 222f, 215f);
            s.All("OilDepot/FirePoint", 180f, (-30f, 240.8f), (30f, 240.8f));
            s.All(Wk + "Locker", 270f, (64.8f, 180f), (64.8f, 198f), (64.8f, 214f));
            s.Crate(-63.6f, 200f);
            s.Crate(-63f, 230f);
            s.Crate(63.6f, 230f);
            s.Crate(0f, 230f);
            s.Crate(-33f, 176f);
            s.Crate(33f, 176f);
            foreach (var (x, z) in new[] { (-22f, 176f), (22f, 200f), (-22f, 214f), (52f, 206f), (-52f, 206f) })
                s.Lamp(x, z, x > 0f);
            s.Air("FX_WorksSparks", -40f, 4.6f, 201f);
            s.Air("FX_WorksSparks", 40f, 4.6f, 191f, true);
            foreach (var (x, z) in new[] { (-40f, 224f), (40f, 224f), (-40f, 200f) })
                s.Air("FX_WorksEmbers", x, 2.1f, z, x > 0f);
            foreach (var (x, z) in new[] { (-14f, 190f), (12f, 208f) })
            {
                s.Put("Treatment/Hatch", x, z);
                s.Air("FX_WorksVent", x, 0.1f, z);
            }

            s.All(Wk + "Cabinets", 180f, (-34f, 240.5f), (34f, 240.5f), (-16f, 240.5f), (16f, 240.5f));
            s.All(Wk + "Bin", 180f, (-14f, 176f), (14f, 176f), (-21f, 190f), (21f, 196f), (-21f, 208f), (21f, 212f));
            s.Free.Add(Rect.MinMaxRect(-19f, 184f, 19f, 224f)); // просторная середина
            s.Free.Add(Rect.MinMaxRect(-3f, 172f, 3f, 186f));
            s.Free.Add(Rect.MinMaxRect(-66f, 203.6f, -19f, 208.4f));
            s.Free.Add(Rect.MinMaxRect(19f, 203.6f, 66f, 208.4f));
            s.FillRoom(IndFoundry, 5.6f, 1.6f, 73, Wk + "Molds", Wk + "Bin", Wk + "Ingots", Wk + "Slag", "Quarry/Cart_A", Wk + "SheetStack", Wk + "Ladle", Wk + "Ingots", Wk + "Blower2", "MeatPlant/Pallets_A", Wk + "GearPile", "OilDepot/Barrel_A");

            // Двор сырья
            s.Put("Container40/Container40_Harbor", -142f, 184f);
            s.Put("Container40/Container40_Brick", -100f, 178f, 90f);
            s.Put("Quarry/Hopper", -112f, 206f);
            s.Put("Quarry/Conveyor", -98f, 206f);
            s.Put("Quarry/Crusher", -124f, 220f);
            s.Put("MeatPlant/WaterTower", -84f, 236f);
            s.Put("Quarry/DumpTruck_A", -126f, 196f, 140f);
            s.Crate(-104f, 194f);
            s.Crate(-90f, 222f);
            s.Crate(-138f, 212f);
            s.Crate(-116f, 243f);
            s.Lamp(-108f, 216f);
            s.Lamp(-132f, 232f, true);
            IndFire(s, -84f, 196f);
            s.Fill(Rect.MinMaxRect(-149f, 170.5f, -69f, 248.5f), 7.6f, 1.8f, 71, "Quarry/Gravel_A", Wk + "Ingots", "Quarry/Pipes", "Quarry/Gravel_C", Wk + "Ingots", "Quarry/Blocks_A", "Quarry/Reel", "JunkMach/Scrap_A", Wk + "GearPile", "MeatPlant/Pallets_A");

            // Отвалы шлака и третья градирня
            Oil(s.Root, Wk + "Cooler", new Vector3(112f, 0f, 222f), Vector3.back);
            OilRound(s.Solids, new Vector3(112f, 0f, 222f), 6.6f, 8f);
            s.Take(Wk + "Cooler", new Rect(105.6f, 215.6f, 12.8f, 12.8f));
            s.Air("FX_WorksVent", 108f, 0.6f, 215f);
            s.All(Wk + "Stack", 180f, (74f, 236f), (74f, 212f));
            s.Put("Quarry/DumpTruck_B", 98f, 190f, 215f);
            s.Put("Quarry/Bulldozer", 128f, 184f, 160f);
            s.Puddle(130f, 206f, (0f, 0f, 2.8f), (3.2f, 1.2f, 1.9f), (-3f, -0.6f, 1.8f));
            s.Put(Wk + "ToxSign", 124f, 202f);
            s.Crate(88f, 200f);
            s.Crate(122f, 236f);
            s.Crate(143f, 198f);
            s.Crate(90f, 240f);
            s.Crate(108f, 176f);
            s.Lamp(94f, 210f);
            s.Lamp(134f, 224f, true);
            s.Air("FX_WorksVent", 100f, 0.6f, 200f, true);
            s.Fill(Rect.MinMaxRect(69f, 170.5f, 149f, 248.5f), 7.6f, 1.8f, 72, Wk + "Slag", "Quarry/Gravel_B", Wk + "Slag", "Quarry/Boulder_B", Wk + "Molds", "Quarry/Cart_B", Wk + "Slag", "MeatPlant/Dumpster", "Quarry/Gravel_C", Wk + "Ladle");
        }

        // ---------- Охрана ----------

        /// <summary>«Железная рота» на постах: ворота, дороги между поясами, лагерь и подступы к литейному.</summary>
        private static void PlaceCompany(Dictionary<string, RaiderAI> raiders)
        {
            var root = new GameObject("CompanyGuards").transform;
            const string gun = "company_shooter", heavy = "company_brawler", scope = "company_sniper";
            int index = 0;
            foreach (var (id, x, z, facing) in new (string, float, float, float)[]
                     {
                         (gun, -6f, -188.5f, 180f), (heavy, 7f, -189f, 180f),       // у входа в первый цех
                         (gun, 78f, -118.6f, 200f), (gun, -70f, -112f, 160f),        // дороги за цехом
                         (scope, 30f, -106f, 190f), (heavy, 1f, -52f, 180f),
                         (gun, 63f, 47.6f, 200f), (gun, -56f, 90f, 170f), (heavy, 5f, 90f, 180f), // железная дорога
                         (scope, -52f, 111f, 180f), (scope, 60f, 111f, 180f),        // вышки лагеря
                         (gun, -10f, 115f, 180f), (gun, 20f, 115f, 180f), (heavy, 4f, 121f, 180f),
                         (gun, -10f, 134f, 150f), (gun, 18f, 134f, 210f), (heavy, -36f, 128f, 160f), (heavy, 42f, 124f, 200f),
                         (gun, -102f, 126f, 160f), (gun, 100f, 120f, 210f), (scope, 4f, 158f, 180f),
                         (gun, -8f, 169f, 180f), (heavy, 8f, 169f, 180f),            // перед литейным
                     })
            {
                if (raiders == null || !raiders.TryGetValue(id, out RaiderAI prefab) || prefab == null)
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root);
                go.name = "Guard_" + (++index) + "_" + id;
                go.transform.SetPositionAndRotation(new Vector3(x, prefab.Data != null ? prefab.Data.scale : 1f, z), Quaternion.Euler(0f, facing, 0f));
            }
        }
    }
}
