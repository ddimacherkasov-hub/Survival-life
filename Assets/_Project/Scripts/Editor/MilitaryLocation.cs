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
    /// Локация 9 — Военный сектор (открывается после Вахтёра, Docs/05_Roadmap/Military_Sector_Plan.md). 300 × 450 м и подземный ярус.
    /// С юга на север: КПП, минное поле и полевой лагерь → плац под прожекторами, казармы по сторонам, штаб → автопарк с боксами и
    /// заправкой → три склада (средний заперт, внутри лифт вниз) → аэродром с вышкой, ангарами и вторым минным полем, в нём
    /// вентиляция — длинная дорога вниз. Подземелье лежит на той же карте севернее (MilitaryUnder.cs), спуск — через затемнение.
    /// Меню: Survival Life → Create Military Scene (военная база).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MilitaryScenePath = "Assets/_Project/Scenes/Raid_Military.unity";
        private const string MilitaryId = "military_sector";
        private const float MilHalfWidth = 150f, MilHalfLength = 225f;
        private const float MilRunwayFrom = 126f, MilRunwayTo = 150f;

        private static readonly (float z, (float x, float width)[] gaps)[] MilDividers =
        {
            (-168f, new[] { (-134f, 8f), (-54f, 8f), (0f, 12f), (54f, 8f), (134f, 8f) }),
            (-56f, new[] { (-134f, 8f), (-54f, 8f), (0f, 10f), (54f, 8f), (134f, 8f) }),
            (6f, new[] { (-134f, 8f), (-51f, 8f), (0f, 10f), (51f, 8f), (134f, 8f) }),
            (98f, new[] { (-134f, 8f), (-51f, 10f), (51f, 10f), (134f, 8f) }),
        };

        private static readonly Vector3 MilStart = new Vector3(0f, 0f, -213f), MilExit = new Vector3(-143f, 0f, -216f);
        private static readonly Vector3[] MilExits =
        {
            new Vector3(143f, 0f, -112f), new Vector3(-143f, 0f, -48f), new Vector3(143f, 0f, -2f),
            new Vector3(-143f, 0f, 90f), new Vector3(143f, 0f, 108f), new Vector3(143f, 0f, 216f),
        };

        private static readonly Rect MilGuard = Rect.MinMaxRect(-66f, -214f, -26f, -190f), MilBarW1 = Rect.MinMaxRect(-126f, -158f, -62f, -132f),
            MilBarW2 = Rect.MinMaxRect(-126f, -96f, -62f, -68f), MilPower = Rect.MinMaxRect(-94f, -122f, -74f, -106f), MilBarE1 = Rect.MinMaxRect(62f, -158f, 126f, -132f),
            MilHq = Rect.MinMaxRect(62f, -98f, 126f, -66f), MilRepair = Rect.MinMaxRect(-124f, -46f, -68f, -8f),
            MilStoreA = Rect.MinMaxRect(-124f, 18f, -64f, 84f), MilStoreB = Rect.MinMaxRect(-38f, 18f, 38f, 88f), MilStoreC = Rect.MinMaxRect(64f, 18f, 124f, 84f);

        private static Rect[] MilRooms => new[] { MilGuard, MilBarW1, MilBarW2, MilPower, MilBarE1, MilHq, MilRepair, MilStoreA, MilStoreB, MilStoreC };

        // Минные поля: таблички стоят по краю, мины ставит MineField
        private static readonly Rect MilMinesSouth = Rect.MinMaxRect(84f, -221f, 146f, -178f), MilMinesNorth = Rect.MinMaxRect(-146f, 160f, -92f, 219f);
        private static readonly Vector3 MilVent = new Vector3(-119f, 0f, 200f), MilLift = new Vector3(0f, 0f, 80f);
        private static readonly (float x, float z)[] MilTowers = { (-47f, -154f), (47f, -154f), (-47f, -84f), (47f, -84f) };

        /// <summary>
        /// Места машин автопарка (x, z, поворот). Модели автора: грузовик MilTruck, бронемашина MilApc.
        /// </summary>
        private static readonly (string kind, float x, float z, float yaw)[] MilParking =
        {
            ("truck", -52f, -32f, 180f), ("truck", -43f, -32f, 180f), ("truck", -34f, -33f, 176f), ("armor", -22f, -32f, 180f), ("truck", -52f, -12f, 180f), ("truck", -34f, -12f, 184f),
            ("armor", 22f, -32f, 180f), ("truck", 34f, -32f, 180f), ("truck", 43f, -33f, 183f), ("truck", 52f, -32f, 180f), ("truck", 22f, -11f, 180f), ("armor", 43f, -12f, 180f),
        };

        [MenuItem("Survival Life/Create Military Scene (военная база)")]
        public static void CreateMilitaryScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = MilitaryScenePath,
                Title = "Raid_Military",
                LocationId = MilitaryId,
                BuildEnvironment = BuildMilitaryEnvironment,
                CrateLoot = items => SaveLootTable("LT_Military", 2, 3, items,
                    ("ammo_rifle", 18, 30, 0.9f), ("ammo_rifle_ap", 10, 20, 0.5f), ("ammo_rifle_inc", 8, 14, 0.25f), ("ammo_shotgun", 6, 12, 0.35f), ("ammo_pistol_ap", 10, 18, 0.25f),
                    ("metal", 3, 6, 0.6f), ("parts", 2, 5, 0.75f), ("cloth", 2, 4, 0.35f), ("fuel", 1, 3, 0.4f), ("wood", 2, 4, 0.2f), ("food_can", 1, 3, 0.4f), ("water", 1, 2, 0.35f),
                    ("bandage", 1, 2, 0.35f), ("medkit", 1, 1, 0.2f), ("grenade", 1, 2, 0.25f), ("molotov", 1, 1, 0.08f), ("serum", 1, 1, 0.05f),
                    ("assault_rifle_fragment", 1, 1, 0.18f), ("armor_plate", 1, 1, 0.2f)),
                PlayerStart = MilStart,
                ExtractionPosition = MilExit,
                ExtraExits = MilExits,
                RaiderAmbush = false, // базу держит рота
                Zones = MilitaryZones(),
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "soldier", "walker", "armored", "runner", "spitter" },
                ZombieWeights = new[] { 6f, 1.5f, 1f, 1.6f, 0.7f },
                NavMeshSize = new Vector3(MilHalfWidth * 2f + 4f, 10f, MilUnderArea.yMax + MilHalfLength + 4f),
                NavMeshCenter = new Vector3(0f, 0f, (MilUnderArea.yMax - MilHalfLength) * 0.5f),
                MapArea = new Bounds(Vector3.zero, new Vector3(MilHalfWidth * 2f + 4f, 10f, MilHalfLength * 2f + 4f)),
                BuildBoss = context => { PlaceMilitaryCompany(context.Raiders); return BuildBossSeven(context); },
                TestContent = false,
            });
        }

        private static ZombieZoneSpawner.Zone[] MilitaryZones()
        {
            ZombieZoneSpawner.Zone Open(string name, float x0, float z0, float x1, float z1, int population) => IndZone(name, Rect.MinMaxRect(x0, z0, x1, z1), population);
            return new[]
            {
                IndZone("Guard", MilGuard, 4), Open("Camp", -146f, -220f, -76f, -172f, 7), Open("Checkpoint", 10f, -218f, 76f, -174f, 6), IndZone("MinesSouth", MilMinesSouth, 7),
                IndZone("BarracksW1", MilBarW1, 9), IndZone("BarracksW2", MilBarW2, 9), Open("YardWest", -146f, -128f, -56f, -100f, 5), IndZone("BarracksE1", MilBarE1, 9),
                Open("YardEast", 58f, -128f, 146f, -102f, 6), Open("Parade", -40f, -150f, 40f, -96f, 5), IndZone("Repair", MilRepair, 7),
                Open("ParkWest", -58f, -48f, -8f, 0f, 5), Open("Fuel", 66f, -48f, 146f, 0f, 7),
                IndZone("StoreA", MilStoreA, 9), IndZone("StoreB", MilStoreB, 7), IndZone("StoreC", MilStoreC, 9), Open("RailWest", -146f, 12f, -128f, 92f, 4), Open("RailEast", 128f, 12f, 146f, 92f, 4),
                Open("RunwayWest", -146f, 104f, -10f, 156f, 9), Open("RunwayEast", 10f, 104f, 146f, 156f, 9), IndZone("MinesNorth", MilMinesNorth, 9), Open("Hangars", 34f, 164f, 140f, 220f, 9), Open("Tower", -86f, 162f, 20f, 220f, 6),
            }.Concat(MilUnderZones()).ToArray();
        }

        private static void BuildMilitaryEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "MilModels", "MilSolids", "MilAir" })
                JunkDistrict(environment, group);
            var s = new WorksSite
            {
                Title = "База", HalfWidth = MilHalfWidth, Closed = MilRooms.Concat(MilUnderRooms).ToArray(),
                Environment = environment, Root = environment.Find("MilModels"), Solids = environment.Find("MilSolids"), Ctx = ctx,
                Effects = environment.Find("MilAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("MilAir").gameObject.AddComponent<NightLamps>(),
                Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            GroundPiece(environment, "Ground", -MilHalfWidth, MilHalfWidth, -MilHalfLength, MilHalfLength, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            s.Free.AddRange(MilRoads());
            foreach (Vector3 exit in MilExits.Append(MilExit))
                s.Free.Add(new Rect(exit.x - 6f, exit.z - 6f, 12f, 12f));

            Material store = MilFloor("M_MilStore.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png", false), rooms = MilFloor("M_MilRooms.mat", "MeatPlant/Parquet.png", "Hospital/Lino.png", false);
            MilFences(s);
            MilLamps(s);
            MilCheckpoint(s, rooms);
            MilBarracks(s, rooms);
            MilParade(s);
            MilMotorPool(s, store);
            MilStores(s, store);
            MilAirfield(s);
            MilSearchlights(s);
            MilUnderground(s);
            MilPlaceNames(s);
            MilRoadside(s);
            DressMilitaryGround(s); // земля, наклейки, свет, трава, окрестности (MilitaryGround.cs)
            Debug.Log("[Survival Life] База: моделей " + s.Root.childCount + ", ящиков " + s.Crates.Value + ", эффектов " + s.Effects.transform.childCount + ", накладок " + s.Clashes + ".");
        }

        private static List<Rect> MilRoads()
        {
            var roads = new List<Rect>
            {
                Rect.MinMaxRect(-6f, -225f, 6f, -156f), Rect.MinMaxRect(-5f, -72f, 5f, 18f), Rect.MinMaxRect(-55.5f, -56f, -48.5f, -50f), Rect.MinMaxRect(-56f, 6f, -46f, 126f), Rect.MinMaxRect(46f, 6f, 56f, 126f),
                Rect.MinMaxRect(-149f, MilRunwayFrom, 149f, MilRunwayTo),
            };
            foreach (var (z, gaps) in MilDividers)
            {
                roads.Add(Rect.MinMaxRect(-149f, z - 3.6f, 149f, z + 3.6f));
                foreach (var (x, width) in gaps)
                    roads.Add(Rect.MinMaxRect(x - width * 0.5f, z - 11f, x + width * 0.5f, z + 11f));
            }
            return roads;
        }

        private static void MilFences(WorksSite s)
        {
            float w = MilHalfWidth, l = MilHalfLength;
            string[] slabs = new[] { "MlFence_A", "MlFence_A", "MlFence_B", "MlFence_A", "MlFence_A", "MlFence_C", "MlFence_A" }.Select(k => Ml + k).ToArray(),
                walls = new[] { "MlDiv_A", "MlDiv_B", "MlDiv_A", "MlDiv_B", "MlDiv_C" }.Select(k => Ml + k).ToArray();
            var none = new (float, float)[0];
            s.Wall("FenceN", true, l, -w - 0.5f, w + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceE", false, w, -l - 0.5f, l + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceW", false, -w, -l - 0.5f, l + 0.5f, none, slabs, 4f, 3f, 0.5f, null);
            s.Wall("FenceS", true, -l, -w - 0.5f, w + 0.5f, new[] { (0f, 10.4f) }, slabs, 4f, 3f, 0.5f, null);
            Oil(s.Root, Ml + "MlMainGate", new Vector3(0f, 0f, -l), Vector3.back);
            HospSupport(s.Solids, new Vector3(0f, 1.5f, -l), new Vector3(10.6f, 3f, 0.7f)); // ворота закрыты: герой пролез под ними
            for (int i = 0; i < MilDividers.Length; i++)
                s.Wall("Divider" + i, true, MilDividers[i].z, -w + 0.5f, w - 0.5f, MilDividers[i].gaps, walls, 4f, 2f, 0.5f, Ml + "MlDivPost");
        }

        /// <summary>Фонари у проездов и выходов, лампы над воротами. Прожекторы плаца — отдельно (MilitarySetup.cs).</summary>
        private static void MilLamps(WorksSite s)
        {
            int number = 0;
            foreach (var (z, gaps) in MilDividers)
                foreach (var (x, width) in gaps)
                {
                    number++;
                    float side = number % 2 == 0 ? 1f : -1f;
                    if (number % 5 != 4)
                        s.Street(x + side * (width * 0.5f + 1.3f), z - 1.3f, side > 0f ? 225f : 135f, number % 7 == 3 ? 2 : number % 3 == 0 ? 1 : 0);
                }
            foreach (var (x, z, state) in new[] { (-7.8f, -206f, 0), (7.8f, -180f, 1), (-7.4f, -40f, 0), (7.4f, -14f, 1), (-57.4f, 40f, 0), (57.4f, 66f, 0), (-57.4f, 110f, 1), (57.4f, 112f, 0) })
                s.Street(x, z, x < 0f ? 90f : 270f, state);
            foreach (Vector3 exit in MilExits.Append(MilExit))
            {
                float x = exit.x - Mathf.Sign(exit.x) * 1f, z = exit.z + (exit.z > 200f || exit.z < -200f ? -5.6f * Mathf.Sign(exit.z) : 5.4f);
                s.Put(Wk + "CageLamp", x, z);
                s.Light(new Vector3(x, 3.2f, z - 0.72f), 9f, new Color(0.62f, 1f, 0.66f) * 0.8f);
            }
            foreach (Rect r in new[] { MilStoreA, MilStoreC, MilRepair })
                foreach (float dx in new[] { -14f, 14f })
                    s.Light(new Vector3(r.center.x + dx, 4.4f, r.yMin - 0.9f), 6.5f, new Color(1f, 0.80f, 0.48f) * 0.8f, dx > 0f && r == MilStoreC);
            s.Light(new Vector3(0f, 4.4f, MilStoreB.yMin - 0.9f), 8f, new Color(1f, 0.45f, 0.35f) * 0.8f); // над запертым складом — красная
        }

        /// <summary>Обочины вдоль перегородок и заборов: военное добро, посередине остаётся проезд.</summary>
        private static void MilRoadside(WorksSite s)
        {
            s.Free.RemoveAll(r => r.width > 290f && r.height > 7f && r.height < 8f);
            string[] fence = { Ml + "AmmoCrates_A", "Quarry/Tyres", Ml + "LongCrate", "Hospital/FuelDrum", "MeatPlant/Pallets_B", Ml + "FootLocker", "Quarry/Sacks", "Quarry/Reel", Ml + "AmmoCrates_B", "MeatPlant/GasTank", "Hospital/Gabion_A" },
                verge = { "Hospital/Gabion_A", "OilDepot/Debris_A", Ml + "LongCrate", "MeatPlant/Pallets_A", "Quarry/Hedgehog", Ml + "AmmoCrates_A", "Quarry/Blocks_A", "Hospital/FuelDrum", "MeatPlant/Dumpster", "Hospital/Gabion_B", "Quarry/Reel" };
            int placed = 0;
            for (int i = 0; i < MilDividers.Length; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float z = MilDividers[i].z, a = z + side * 0.45f, b = z + side * 2.7f, c = z + side * 4.9f, d = z + side * 8.4f;
                    placed += s.Line(Rect.MinMaxRect(-147f, Mathf.Min(a, b), 147f, Mathf.Max(a, b)), 5.8f, 0.5f, 290 + i * 2 + (side > 0f ? 1 : 0), fence);
                    placed += s.Line(Rect.MinMaxRect(-147f, Mathf.Min(c, d), 147f, Mathf.Max(c, d)), 7.8f, 1.4f, 310 + i * 2 + (side > 0f ? 1 : 0), verge);
                }
            Debug.Log("[Survival Life] База: на обочинах " + placed + ".");
        }

        private static readonly string[] MilOutside = { Ml + "MlE_A", Ml + "MlE_B", Ml + "MlE_A", Ml + "MlE_C", Ml + "MlE_A", Ml + "MlE_D", Ml + "MlE_E", Ml + "MlE_A" },
            MilInside = { Ml + "MlI_A", Ml + "MlI_C", Ml + "MlI_A", Ml + "MlI_B" }, MilStoreOut = { Ml + "HgE_A", Ml + "HgE_D", Ml + "HgE_A", Ml + "HgE_B", Ml + "HgE_C" },
            MilStoreIn = { Ml + "HgI_A", Ml + "HgI_B", Ml + "HgI_A", Ml + "HgI_C" };

        private static void MilHouse(WorksSite s, string name, Rect r, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east, Material floor) =>
            s.Building(name, r, south, north, west, east, floor, MilOutside, MilInside, 3.6f, 0.6f, Ml + "MlPost", width => Ml + "MlDoor");

        private static void MilStore(WorksSite s, string name, Rect r, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east, Material floor) =>
            s.Building(name, r, south, north, west, east, floor, MilStoreOut, MilStoreIn, 4.6f, 0.7f, Ml + "HgPost", width => Ml + "HgGate");

        /// <summary>Перегородка внутри дома с дверями по 3 м.</summary>
        private static void MilPartition(WorksSite s, string name, bool alongX, float line, float from, float to, params float[] doors)
        {
            s.Wall(name, alongX, line, from, to, doors.Select(d => (d, 3f)).ToArray(), MilInside, 4f, 3.6f, 0.5f, Ml + "MlPost");
            foreach (float d in doors)
                s.Door(Ml + "MlDoor", alongX ? new Vector3(d, 0f, line) : new Vector3(line, 0f, d), 3f, alongX ? Vector3.back : Vector3.left);
        }

        private static void MilBags(WorksSite s, float x, float z, float length, bool alongZ = false)
        {
            Transform bags = s.Environment.Find("Sandbags") ? s.Environment.Find("Sandbags") : JunkDistrict(s.Environment, "Sandbags");
            CreateSandbagWall(bags, new Vector3(x, 0f, z), length, 0f, GetOrCreateMaterial("Quarry_Sandbag", new Color(0.62f, 0.55f, 0.38f)));
            Transform wall = bags.GetChild(bags.childCount - 1);
            if (alongZ)
                wall.localScale = new Vector3(wall.localScale.z, wall.localScale.y, wall.localScale.x);
            QuarryBags(s.Root, wall);
            s.Take("Мешки", new Rect(x - wall.localScale.x * 0.5f, z - wall.localScale.z * 0.5f, wall.localScale.x, wall.localScale.z));
        }

        // ---------- КПП, полевой лагерь, южное минное поле (z −225…−168) ----------

        private static void MilCheckpoint(WorksSite s, Material rooms)
        {
            var none = new (float, float)[0];
            MilHouse(s, "Guard", MilGuard, new[] { (-46f, 3f) }, new[] { (-34f, 3f) }, none, new[] { (-202f, 3f) }, rooms);
            MilPartition(s, "GuardRow", true, -202f, MilGuard.xMin, -38f, -58f, -46f);
            MilPartition(s, "GuardSide", false, -52f, MilGuard.yMin, -202f);
            s.All("OilDepot/Desk", 180f, (-60f, -207f), (-32f, -209f));
            s.All(Tp + "Cabinet", 180f, (-63f, -203.2f), (-54.6f, -203.2f), (-62f, -191.2f));
            s.Put(Ml + "WeaponRack", -44f, -191.4f);
            s.All(Ml + "Bunk", 180f, (-56f, -193f), (-52f, -193f));
            s.All(Wk + "Locker", 180f, (-39.8f, -191.2f));
            s.Crate(-64f, -212f);
            s.Crate(-28.5f, -192.4f);
            s.Lamp(-42f, -209f);
            s.FillRoom(MilGuard, 5.4f, 1.6f, 201, Ml + "FootLocker", "Quarry/Sacks", Ml + "AmmoCrates_A", "MeatPlant/Pallets_C");

            // Дорога: шлагбаум, будки, ежи, мешки
            s.Put(Ml + "Boom", 11f, -197f, 180f);
            s.Put(Ml + "Booth", 9.6f, -201.5f, 180f);
            s.Put(Ml + "Booth", -9.6f, -188f, 90f);
            foreach (var (x, z) in new[] { (-14f, -178f), (-17.5f, -181f), (-21f, -177.6f), (14f, -178f), (17.5f, -181f), (21f, -178f), (-13f, -196f), (18f, -190f), (-19f, -199f) })
                s.Put("Quarry/Hedgehog", x, z, 180f + x * 7f);
            MilBags(s, -12f, -174f, 7f);
            MilBags(s, 12f, -174f, 7f);
            MilBags(s, 26f, -184f, 6f, true);
            s.Put("SchoolBus/Finishes/Bus_Ivory", 36f, -196f, 118f);
            s.Put("SalvageCars/Ash", 48f, -206f, 30f);
            s.Put("OilDepot/Tanker_Burnt", 62f, -190f, 160f);
            s.All(Wk + "CoFlag", 180f, (-9f, -171.6f), (9f, -171.6f));
            IndFire(s, 20f, -205f);
            IndFire(s, -20f, -184f);
            s.Crate(30f, -210f);
            s.Crate(70f, -214f);
            s.Crate(66f, -176f);
            s.Fill(Rect.MinMaxRect(10f, -223f, 80f, -174f), 8.6f, 1.9f, 202, "SalvageCars/Oxide", "Hospital/Gabion_A", "Quarry/Hedgehog", "MeatPlant/Dumpster", Ml + "LongCrate", "SalvageCars/Moss", "Hospital/FuelDrum", "Quarry/Tyres", "Quarry/Blocks_A");
            s.Fill(Rect.MinMaxRect(-25f, -223f, -9f, -174f), 7f, 1.9f, 203, "Quarry/Hedgehog", "Hospital/Gabion_B", Ml + "AmmoCrates_A", "Quarry/Tyres");

            // Полевой лагерь: палатки беженцев, до которых никто не доехал
            foreach (var (x, z, open) in new[] { (-134f, -186f, true), (-120f, -186f, false), (-106f, -186f, true), (-92f, -186f, false), (-116f, -208f, true), (-96f, -208f, false) })
                s.Put("Hospital/Tent_" + (open ? "Open" : "Closed"), x, z);
            s.All("Hospital/Cot_A", 180f, (-136f, -187f), (-132.4f, -187f), (-107.8f, -187f), (-104.4f, -187f), (-117.8f, -209f));
            s.All("Hospital/Cot_B", 180f, (-114.4f, -209f));
            s.Put(MilTruck, -80f, -204f, 200f);
            s.Put("Hospital/Ambulance", -132f, -202f, 150f);
            s.Put("Quarry/WaterTank", -86f, -218f);
            s.Put("Quarry/FieldStove", -104f, -220f);
            s.All("Quarry/MessTable", 180f, (-108f, -198f), (-118f, -198f));
            s.Crate(-134f, -183.6f);
            s.Crate(-116f, -205f);
            s.Crate(-90f, -198f);
            s.Crate(-128f, -220f);
            s.Lamp(-112f, -193f);
            s.Lamp(-94f, -200f, true);
            IndFire(s, -112f, -218f);
            s.Fill(Rect.MinMaxRect(-149f, -223f, -69f, -173f), 7.4f, 1.8f, 204, "Quarry/Sacks", "Hospital/BodyBag", "Hospital/Gabion_A", "Quarry/Toilet", Ml + "FootLocker", "Hospital/FuelDrum", "MeatPlant/Pallets_A", "Quarry/Firewood");
            MilMines(s, MilMinesSouth, 41, new[] { (115f, -199f), (135f, -212f) });
        }

        /// <summary>Минное поле: таблички по краю, воронки, приманка-добыча. Сами мины — MilitarySetup.cs.</summary>
        private static void MilMines(WorksSite s, Rect field, int seed, (float x, float z)[] crates)
        {
            var rng = new System.Random(seed);
            for (float x = field.xMin + 3f; x < field.xMax; x += 9f)
                foreach (float z in new[] { field.yMin, field.yMax })
                    if (Mathf.Abs(z) < MilHalfLength - 6f)
                        s.Put(Ml + "MineSign", x, z, z > field.center.y == (z > 0f) ? 180f : 180f + rng.Next(-14, 14));
            for (float z = field.yMin + 6f; z < field.yMax; z += 9f)
                foreach (float x in new[] { field.xMin, field.xMax })
                    if (Mathf.Abs(x) < MilHalfWidth - 6f)
                        s.Put(Ml + "MineSign", x, z, 200f);
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(field.xMin + 6f, field.xMax - 6f, (float)rng.NextDouble()), z = Mathf.Lerp(field.yMin + 6f, field.yMax - 6f, (float)rng.NextDouble());
                if (s.Clear(new Rect(x - 2f, z - 2f, 4f, 4f), 1f))
                    s.Put(Ml + "Crater", x, z, rng.Next(360), y: 0.05f);
            }
            foreach (var (x, z) in crates)
                s.Crate(x, z);
            s.Fill(field, 13f, 3f, seed, "SalvageCars/Ash", "OilDepot/Debris_A", "Quarry/Hedgehog", "Hospital/BodyBag", "Quarry/Blocks_A");
            MilPlantMines(s, field, seed + 7);
            s.Free.Add(field); // дальше сюда ничего не ставить: здесь мины
        }

        // ---------- Казармы, щитовая, штаб (z −168…−56) ----------

        private static void MilBarracks(WorksSite s, Material rooms)
        {
            var none = new (float, float)[0];
            // Три казармы: коридор посередине, спальни по сторонам
            foreach (var (name, r, seed) in new[] { ("BarW1", MilBarW1, 211), ("BarW2", MilBarW2, 212), ("BarE1", MilBarE1, 213) })
            {
                float east = r.center.x > 0f ? -1f : 1f, mid = r.center.y;
                MilHouse(s, name, r, new[] { (r.xMin + 12f, 3f), (r.xMax - 12f, 3f) }, new[] { (r.center.x, 3f) }, new[] { (mid, 3f) }, new[] { (mid, 3f) }, rooms);
                MilPartition(s, name + "Low", true, mid - 3f, r.xMin, r.xMax, r.xMin + 12f, r.center.x, r.xMax - 12f);
                MilPartition(s, name + "High", true, mid + 3f, r.xMin, r.xMax, r.xMin + 16f, r.center.x, r.xMax - 16f);
                foreach (float x in new[] { r.xMin + 22f, r.xMax - 22f })
                {
                    MilPartition(s, name + "LowSide", false, x, r.yMin, mid - 3f);
                    MilPartition(s, name + "HighSide", false, x, mid + 3f, r.yMax);
                }
                foreach (float z in new[] { r.yMax - 2f, mid + 5.6f })
                    for (float x = r.xMin + 3f; x < r.xMax - 2f; x += 3.1f)
                    {
                        var spot = new Rect(x - 1.1f, z - 0.55f, 2.2f, 1.1f);
                        s.Indoors = true;
                        if (s.Clear(spot, 0.15f))
                            s.Put(Ml + ((int)(x + z) % 6 == 0 ? "BunkX" : "Bunk"), x, z);
                        s.Indoors = false;
                    }
                s.Crate(r.xMin + 2f, r.yMin + 2f);
                s.Crate(r.xMax - 2f, r.yMin + 2.2f);
                s.Crate(r.center.x + east * 6f, r.yMin + 1.8f);
                s.Lamp(r.center.x - 6f, mid - 2f);
                s.Lamp(r.xMin + 6f, mid - 2f, true);
                s.Lamp(r.xMax - 8f, r.yMin + 4f, true);
                s.FillRoom(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, mid - 3f), 4.8f, 1.5f, seed, Wk + "Locker", Ml + "FootLocker", "Quarry/MessTable", Ml + "WeaponRack", Ml + "FootLocker", "Quarry/Sacks", Ml + "BunkX", Tp + "Cabinet");
                s.FillRoom(Rect.MinMaxRect(r.xMin, mid + 3f, r.xMax, r.yMax), 4f, 1.4f, seed + 10, Ml + "FootLocker", "Quarry/Sacks", Ml + "FootLocker");
            }

            // Щитовая: отсюда гасят прожекторы плаца
            MilHouse(s, "Power", MilPower, new[] { (-84f, 3f) }, none, none, new[] { (-114f, 3f) }, rooms);
            s.All(Wk + "Trafo", 180f, (-91f, -109.4f));
            s.All(Wk + "Cabinets", 180f, (-87.4f, -107.2f)); // рядом щит прожекторов (MilitarySetup.cs)
            s.Put("OilDepot/FirePoint", -91.6f, -119.6f, 90f);
            s.Crate(-76f, -120f);
            s.Lamp(-80f, -119f);
            s.Air("FX_WorksSparks", -91f, 2.6f, -111f);

            // Штаб: коридор, кабинеты, узел связи
            Rect h = MilHq;
            MilHouse(s, "Hq", h, new[] { (94f, 3f) }, new[] { (74f, 3f), (114f, 3f) }, new[] { (-82f, 3f) }, new[] { (-82f, 3f) }, rooms);
            MilPartition(s, "HqLow", true, -85f, h.xMin, h.xMax, 72f, 94f, 116f);
            MilPartition(s, "HqHigh", true, -79f, h.xMin, h.xMax, 74f, 94f, 114f);
            foreach (float x in new[] { 83f, 105f })
            {
                MilPartition(s, "HqLowSide", false, x, h.yMin, -85f);
                MilPartition(s, "HqHighSide", false, x, -79f, h.yMax);
            }
            s.Put("MeatPlant/DirectorDesk", 94f, -72f);
            s.All("OilDepot/Desk", 180f, (68f, -92f), (78f, -92f), (110f, -92f), (120f, -92f), (67f, -74f));
            s.All(Ml + "Console", 180f, (112f, -68.4f), (118f, -68.4f), (108.4f, -68.4f));
            s.All(Ml + "Server", 180f, (122.4f, -76f));
            s.All(Tp + "Cabinet", 180f, (86f, -67.4f), (101f, -67.4f), (64.4f, -86.2f), (79f, -86.2f), (108f, -86.2f), (121f, -86.2f));
            s.Put("MeatPlant/Safe", 103f, -68f);
            s.Put(Ml + "WeaponRack", 88f, -96.6f);
            s.All(Wk + "CoFlag", 180f, (90f, -100.4f), (98f, -100.4f));
            MilBags(s, 86f, -103f, 6f);
            MilBags(s, 102f, -103f, 6f);
            s.Crate(98.6f, -70f);
            s.Crate(64f, -68.4f);
            s.Crate(123.6f, -96f);
            s.Crate(66f, -96f);
            s.Lamp(90f, -80.6f);
            s.Lamp(112f, -83f, true);
            s.Lamp(70f, -83f);
            s.FillRoom(h, 5.2f, 1.6f, 214, Tp + "Cabinet", Ml + "FootLocker", "OilDepot/Cabinet", "Quarry/Sacks", Ml + "AmmoCrates_A", Wk + "Locker");

            // Дворы: стрельбище и полоса препятствий на западе, столовая под навесом на востоке
            s.All("Quarry/Tyres", 180f, (-132f, -126f), (-128f, -126f), (-124f, -126f), (-120f, -126f));
            foreach (float x in new[] { -139f, -130f, -121f, -112f, -103f })
                s.Put(Wk + "Barricade", x, -103f);
            MilBags(s, -130f, -114f, 9f);
            MilBags(s, -112f, -114f, 7f);
            s.Crate(-140f, -108f);
            s.Crate(-101f, -126f);
            s.Crate(-68f, -101f);
            foreach (var (x, z) in new[] { (98f, -118f), (114f, -118f) })
                s.Put(MilNet, x, z);
            s.All("Quarry/MessTable", 180f, (96f, -119f), (100f, -117f), (112f, -117f), (116f, -119f));
            s.Put("Quarry/FieldStove", 106f, -112f);
            s.Put("Quarry/WaterTank", 124f, -112f);
            s.Put("Quarry/Firewood", 90f, -110f);
            s.Crate(106f, -124f);
            s.Crate(130f, -122f);
            s.Crate(72f, -108f);
            IndFire(s, 106f, -106f);
            IndFire(s, -98f, -100f);
            s.Fill(Rect.MinMaxRect(-149f, -163f, -52f, -61f), 8f, 1.9f, 215, "MeatPlant/Pallets_A", Ml + "AmmoCrates_A", "Hospital/Gabion_A", "MeatPlant/Dumpster", "Quarry/Reel", "Quarry/Sacks", Ml + "LongCrate", "SalvageCars/Moss", "Quarry/Toilet");
            s.Fill(Rect.MinMaxRect(53f, -163f, 149f, -61f), 8f, 1.9f, 216, "Hospital/Gabion_A", "MeatPlant/Pallets_B", "SalvageCars/Ash", Ml + "AmmoCrates_B", "Quarry/Sacks", "Hospital/FuelDrum", "MeatPlant/Dumpster", Ml + "LongCrate", "Quarry/Toilet");
        }

        // ---------- Плац ----------

        private static void MilParade(WorksSite s)
        {
            s.Put(Ml + "Podium", 0f, -78f);
            s.Put(Ml + "JetStand", 0f, -120f);
            s.All(Wk + "CoFlag", 180f, (-9f, -78f), (9f, -78f), (-14f, -78f), (14f, -78f));
            foreach (var (x, z) in MilTowers)
                s.Put(Ml + "LightTower", x, z);
            // Укрытия на открытом месте: немного, иначе от луча некуда деться
            MilBags(s, -22f, -138f, 6f);
            MilBags(s, 22f, -138f, 6f);
            MilBags(s, -24f, -106f, 5f, true);
            MilBags(s, 24f, -106f, 5f, true);
            s.All(Ml + "AmmoCrates_A", 180f, (-12f, -128f), (14f, -112f), (-34f, -122f));
            s.All("Hospital/Gabion_A", 180f, (34f, -124f), (-10f, -98f), (12f, -94f), (-36f, -96f), (36f, -146f), (-34f, -146f));
            s.Put(MilTruck, -28f, -92f, 60f);
            s.Put("SalvageCars/Moss", 30f, -90f, 110f);
            s.All("Quarry/Hedgehog", 200f, (-8f, -146f), (8f, -147f), (-38f, -134f), (38f, -108f));
            s.Crate(5f, -80.8f);
            s.Crate(-40f, -112f);
            s.Crate(40f, -132f);
            s.Fill(Rect.MinMaxRect(-44f, -72f, 44f, -61f), 7f, 1.9f, 217, "Hospital/Gabion_B", Ml + "LongCrate", "Quarry/Sacks", "MeatPlant/Pallets_A");
            s.Free.Add(Rect.MinMaxRect(-45f, -164f, 45f, -74f));
        }

        // ---------- Автопарк (z −56…6) ----------

        private static void MilMotorPool(WorksSite s, Material store)
        {
            var none = new (float, float)[0];
            Rect r = MilRepair;
            MilStore(s, "Repair", r, new[] { (-112f, 5f), (-96f, 5f), (-80f, 5f) }, new[] { (-96f, 5f) }, none, new[] { (-20f, 5f) }, store);
            s.Put(MilTruck, -112f, -28f, 180f);
            s.Put("MeatPlant/Truck_Open", -80f, -30f, 4f);
            s.All("Workbench/Bench_A", 180f, (-118f, -9.6f), (-110f, -9.6f), (-84f, -9.6f));
            s.Put("Workbench/Bench_C", -104f, -9.7f);
            s.All(Wk + "Welder", 200f, (-104f, -30f), (-88f, -24f));
            s.All("Quarry/Tyres", 180f, (-121f, -42f), (-71f, -42f), (-104f, -42f));
            s.All(Wk + "ShelfParts", 270f, (-122.4f, -20f), (-122.4f, -26f));
            s.Put("Quarry/Compressor", -90f, -40f);
            s.Crate(-122f, -36f);
            s.Crate(-70f, -36f);
            s.Crate(-88f, -10f);
            s.Lamp(-104f, -22f);
            s.Lamp(-88f, -34f, true);
            s.Air("FX_WorksSparks", -104.4f, 1.3f, -31f);
            s.FillRoom(r, 6f, 1.7f, 221, Wk + "Bin", Wk + "SheetStack", "OilDepot/Barrel_A", Wk + "GearPile", "Quarry/Tyres", "MeatPlant/GasTank", Wk + "Lathe");

            foreach (var (kind, x, z, yaw) in MilParking)
                if (kind == "truck")
                    s.Put(MilTruck, x, z, yaw);
                else
                    s.Put(MilApc, x, z, yaw);
            // Высокая сеть: крыша тента и башня до неё не достают
            foreach (var (x, z) in new[] { (-43f, -32f), (43f, -12f), (22f, -11f) })
                s.Put(MilNet + "Big", x, z);
            s.All(Ml + "AmmoCrates_A", 180f, (-44f, -10f), (-41f, -13.6f));
            s.Crate(-45.6f, -13.4f);
            s.Crate(-14f, -46f);
            s.Crate(14f, -8f);
            s.Crate(30f, -46f);
            MilBags(s, -12f, -20f, 6f, true);
            MilBags(s, 12f, -24f, 6f, true);
            s.Put(Ml + "Booth", -11f, -44f, 90f);
            s.All("OilDepot/LampMast", 180f, (-28f, -21f), (28f, -21f));
            foreach (float x in new[] { -28f, 28f })
                s.Air("FX_WorksLamp", x, 5.6f, -21.8f, x < 0f);
            s.Fill(Rect.MinMaxRect(-62f, -51f, 62f, 1f), 7.2f, 1.9f, 222, "Quarry/Tyres", "Hospital/FuelDrum", "MeatPlant/Pallets_A", Ml + "AmmoCrates_B", "OilDepot/Debris_B", "Quarry/Hedgehog", "MeatPlant/GasTank");

            // Заправка: всё взрывается
            s.Put(Ml + "FuelPump", 84f, -30f);
            s.Put(Ml + "FuelPump", 84f, -22f);
            s.Put("OilDepot/Tanker_A", 98f, -30f, 180f);
            s.Put("OilDepot/Tanker_B", 106f, -29f, 180f);
            s.Put("OilDepot/Tank_B", 128f, -22f);
            s.Put("OilDepot/PumpHouse", 114f, -10f);
            s.All("OilDepot/Barrel_A", 180f, (80f, -26f), (88f, -25f), (102f, -20f), (92f, -40f), (118f, -36f), (74f, -14f), (122f, -46f));
            s.All("OilDepot/FirePoint", 180f, (94f, -14f));
            s.Put("SalvageCars/Ash", 74f, -36f, 160f);
            s.Crate(92f, -8f);
            s.Crate(120f, -32f);
            s.Crate(140f, -40f);
            s.Crate(70f, -46f);
            s.Lamp(90f, -18f);
            s.Lamp(112f, -40f, true);
            s.Fill(Rect.MinMaxRect(64f, -51f, 149f, 1f), 7.4f, 1.9f, 223, "Hospital/FuelDrum", "Quarry/Tyres", "OilDepot/Pump", "MeatPlant/Dumpster", "SalvageCars/Oxide", "OilDepot/HoseRack", "Hospital/Gabion_A");
            s.Fill(Rect.MinMaxRect(-149f, -51f, -126f, 1f), 7f, 1.9f, 224, "SalvageCars/Moss", "Quarry/Tyres", "Hospital/Gabion_A", "MeatPlant/Dumpster", "SalvageCars/Ash");
        }

        // ---------- Склады вооружения (z 6…98) ----------

        private static void MilStores(WorksSite s, Material store)
        {
            var none = new (float, float)[0];
            foreach (var (name, r, seed) in new[] { ("StoreA", MilStoreA, 231), ("StoreC", MilStoreC, 232) })
            {
                MilStore(s, name, r, new[] { (r.center.x - 14f, 5f), (r.center.x + 14f, 5f) }, new[] { (r.center.x, 5f) }, new[] { (51f, 5f) }, new[] { (51f, 5f) }, store);
                foreach (float x in new[] { r.center.x - 6f, r.center.x + 6f })
                    foreach (float z in new[] { 28f, 40f, 62f, 74f })
                        s.Put(Wk + "Column", x, z);
                // Стеллажные ряды и штабеля, между ними проходы
                foreach (float x in new[] { r.xMin + 6f, r.xMin + 15f, r.xMax - 15f, r.xMax - 6f })
                    foreach (float z in new[] { 24f, 31f, 38f, 63f, 70f, 77f })
                    {
                        int kind = (int)(x * 3f + z) % 5;
                        s.Put(kind == 0 ? Ml + "ShellRack" : kind == 1 ? Ml + "LongCrate" : kind == 2 ? "MeatPlant/Rack_A" : kind == 3 ? Ml + "AmmoCrates_A" : Ml + "AmmoCrates_B", x, z);
                    }
                s.Put("MeatPlant/Forklift", r.center.x + 2f, 44f, 210f);
                s.Put(Wk + "CraneBeam", r.center.x, 57f);
                s.Crate(r.xMin + 2f, 44f);
                s.Crate(r.xMax - 2f, 58f);
                s.Crate(r.xMin + 2f, 82f);
                s.Crate(r.center.x + 9f, 82f);
                s.Crate(r.center.x, 24f);
                s.Lamp(r.center.x - 9f, 46f);
                s.Lamp(r.center.x + 9f, 56f, true);
                s.Lamp(r.center.x, 72f);
                s.Free.Add(Rect.MinMaxRect(r.xMin, 48.6f, r.xMax, 53.4f));
                s.FillRoom(r, 5.6f, 1.6f, seed, Ml + "AmmoCrates_A", "MeatPlant/Pallets_A", Ml + "FootLocker", Ml + "AmmoCrates_B", Ml + "LongCrate", "Quarry/Reel");
            }

            // Средний склад заперт на красную карту: лучшая добыча и лифт вниз
            Rect b = MilStoreB;
            MilStore(s, "StoreB", b, new[] { (0f, 5f) }, none, none, none, store);
            s.Wall("StoreBCross", true, 58f, b.xMin, b.xMax, new[] { (-20f, 5f), (20f, 5f) }, MilStoreIn, 4f, 4.6f, 0.7f, Ml + "HgPost");
            foreach (float x in new[] { -20f, 20f })
                s.Door(Ml + "HgGate", new Vector3(x, 0f, 58f), 5f, Vector3.back);
            s.Put(Ml + "LiftTop", MilLift.x, MilLift.z);
            s.Free.Add(new Rect(MilLift.x - 3f, MilLift.z - 12f, 6f, 12f));
            foreach (float x in new[] { -34f, -26f, 26f, 34f })
                foreach (float z in new[] { 24f, 31f, 38f, 45f })
                    s.Put((int)(x + z) % 3 == 0 ? Ml + "ShellRack" : (int)(x + z) % 3 == 1 ? Ml + "LongCrate" : Ml + "WeaponRack", x, z);
            foreach (float x in new[] { -12f, 12f })
                foreach (float z in new[] { 28f, 44f, 66f })
                    s.Put(Wk + "Column", x, z);
            s.All(Ml + "Console", 180f, (-9f, 85f), (9f, 85f));
            s.All(Ml + "Server", 180f, (-14f, 85.6f), (14f, 85.6f));
            s.All("Treatment/ToxDrums", 180f, (-26f, 84f), (26f, 84f), (-32f, 66f), (32f, 68f));
            MilBags(s, -9f, 34f, 5f);
            MilBags(s, 9f, 38f, 5f);
            MilBags(s, 0f, 52f, 6f);
            foreach (var (x, z) in new[] { (-36f, 50f), (36f, 50f), (-5f, 46f), (6f, 30f), (-36f, 86f), (36f, 86f), (-18f, 70f), (18f, 78f), (-30f, 75f) })
                s.Crate(x, z);
            foreach (var (x, z) in new[] { (-16f, 36f), (16f, 50f), (-8f, 74f), (22f, 70f) })
                s.Lamp(x, z, x > 0f);
            s.Free.Add(Rect.MinMaxRect(-3f, 18f, 3f, 50f));
            s.FillRoom(b, 6f, 1.8f, 233, Ml + "AmmoCrates_B", Ml + "FootLocker", Ml + "AmmoCrates_A", Ml + "LongCrate", "MeatPlant/Pallets_A");

            // Проезды у складов: погрузка, контейнеры, посты
            foreach (var (id, x, z, yaw) in new[] { ("Container40/Container40_Olive", -142f, 30f, 180f), ("Container40/Container40_Olive", -142f, 62f, 180f), ("Container40/Container40_Harbor", 142f, 34f, 180f), ("Container40/Container40_Olive", 142f, 70f, 180f) })
                s.Put(id, x, z, yaw);
            s.All(Ml + "Booth", 180f, (-44f, 24f), (43.6f, 24f));
            MilBags(s, -60.4f, 60f, 6f, true);
            MilBags(s, 43f, 62f, 6f, true);
            MilBags(s, -8f, 12.4f, 5f);
            MilBags(s, 8f, 12.4f, 5f);
            s.Crate(-43f, 70f);
            s.Crate(43f, 82f);
            s.Crate(-130f, 46f);
            s.Crate(131f, 52f);
            IndFire(s, -43f, 46f);
            IndFire(s, 59.6f, 30f);
            foreach (var (x0, x1, seed) in new[] { (-148f, -126f, 234), (126f, 148f, 235), (-46f, -40f, 236), (40f, 46f, 237), (-62f, -57f, 238), (57f, 62f, 239) })
                s.Fill(Rect.MinMaxRect(x0, 13f, x1, 92f), x1 - x0 < 10f ? 6f : 7.4f, x1 - x0 < 10f ? 0.9f : 1.9f, seed, Ml + "LongCrate", "MeatPlant/Pallets_A", Ml + "AmmoCrates_A", "Hospital/Gabion_B", "Quarry/Reel", "Hospital/FuelDrum", Ml + "FootLocker");
        }

        // ---------- Аэродром (z 98…225) ----------

        private static void MilAirfield(WorksSite s)
        {
            for (float x = -144f; x < 146f; x += 12f)
                foreach (float z in new[] { MilRunwayFrom - 0.8f, MilRunwayTo + 0.8f })
                {
                    s.Put(Ml + "RunLight", x, z);
                    if (((int)x / 12 + (z > 140f ? 1 : 0)) % 3 == 0)
                        s.Light(new Vector3(x, 0.8f, z), 4.4f, new Color(0.45f, 0.70f, 1f) * 0.8f, (int)x % 5 == 0);
                }
            s.Free.RemoveAll(r => r.width > 290f && r.height > 20f); // на полосе лежат обломки
            s.Put(Ml + "JetWreck", -66f, 138f, 226f);
            s.Air("FX_WorksSmoke", -64f, 1.6f, 139f);
            s.Put("Hospital/Heli", 34f, 139f, 152f);
            s.Air("FX_WorksFireSmoke", 36f, 1.8f, 138f);
            foreach (var (x, z) in new[] { (-60f, 131f), (28f, 146f), (100f, 134f), (-112f, 142f) })
                s.Put(Ml + "Crater", x, z, y: 0.05f);
            s.Put(MilTruck, 74f, 144f, 250f);
            s.Put("OilDepot/Tanker_Burnt", -102f, 132f, 70f);
            MilBags(s, -22f, 130f, 7f);
            MilBags(s, -10f, 144f, 7f);
            MilBags(s, 88f, 130f, 7f);
            MilBags(s, 118f, 143f, 6f, true);
            s.Crate(-73f, 141f);
            s.Crate(40f, 134f);
            s.Crate(-134f, 146f);
            s.Crate(128f, 131f);
            s.Fill(Rect.MinMaxRect(-146f, 128f, 146f, 148f), 14f, 3f, 241, "OilDepot/Debris_A", "Quarry/Hedgehog", "Hospital/Gabion_A", Ml + "AmmoCrates_A", "SalvageCars/Ash", "OilDepot/Debris_B");

            // Южнее полосы: стоянка и склад бомб
            foreach (var (x, z) in new[] { (-20f, 112f), (0f, 112f), (20f, 112f) })
                s.Put(Ml + "ShellRack", x, z);
            s.All(Ml + "LongCrate", 180f, (-10f, 108f), (10f, 108f), (-28f, 108f));
            MilBags(s, 0f, 118f, 9f);
            s.Crate(-14f, 114f);
            s.Crate(26f, 108f);
            s.Crate(-120f, 112f);
            s.Crate(92f, 116f);
            s.Put("Quarry/Generator", 34f, 113f);
            s.Put("OilDepot/Tanker_B", -86f, 113f, 90f);
            IndFire(s, 12f, 116f);
            IndFire(s, -104f, 110f);
            s.Fill(Rect.MinMaxRect(-149f, 105f, 149f, 123f), 8.4f, 2f, 242, "Hospital/Gabion_A", Ml + "AmmoCrates_A", "Quarry/Tyres", "Hospital/FuelDrum", "SalvageCars/Moss", "MeatPlant/Pallets_B", Ml + "LongCrate", "OilDepot/Barrel_A", "MeatPlant/Dumpster");

            // Вышка управления, антенна
            s.Put(Ml + "ControlTower", -34f, 174f);
            s.Put(Ml + "Radar", -58f, 184f);
            s.Put("Hospital/WindSock", -20f, 160f);
            MilBags(s, -34f, 164f, 8f);
            MilBags(s, -24f, 172f, 6f, true);
            s.All(Ml + "Console", 180f, (-30f, 190f));
            s.Put("Quarry/Generator", -46f, 176f);
            s.Put(MilNet, -30f, 192f);
            s.All(Ml + "AmmoCrates_A", 180f, (-33f, 194f), (-26.6f, 191f));
            s.Beam(new Vector3(-34f, 6.4f, 171f), -28f, 138f, 26f);
            s.Crate(-38f, 166.6f);
            s.Crate(-27f, 195f);
            s.Crate(-62f, 208f);
            s.Crate(4f, 206f);
            s.Lamp(-28f, 181f);
            IndFire(s, -14f, 180f);
            s.Fill(Rect.MinMaxRect(-88f, 158f, 30f, 222f), 9f, 2.1f, 243, "Hospital/Gabion_A", "SalvageCars/Moss", Ml + "LongCrate", "Quarry/Tyres", "MeatPlant/Pallets_A", "Quarry/Blocks_A", "Hospital/FuelDrum", "SalvageCars/Oxide", Ml + "AmmoCrates_B", "Quarry/Hedgehog");

            // Ангары: рёбра с сорванной обшивкой, под ними можно ходить
            foreach (var (x, seed) in new[] { (56f, 0), (88f, 1), (120f, 2) })
            {
                for (int k = 0; k < 6; k++)
                {
                    s.Put(Ml + "HangarRib", x, 170f + k * 5f);
                    if (k < 5 && (k + seed) % 3 != 1)
                        s.Put(Ml + "HangarSkin", x, 172.5f + k * 5f);
                }
                s.Free.Add(new Rect(x - 2.5f, 164f, 5f, 8f));
                s.Lamp(x + 4.6f, 192f, seed == 1);
            }
            s.Put(Ml + "JetWreck", 88f, 183f, 186f);
            s.Put("MeatPlant/Truck_Open", 57f, 184f, 180f);
            s.All("Workbench/Bench_A", 180f, (121f, 194f));
            s.All(Wk + "ShelfParts", 90f, (114.6f, 182f), (114.6f, 187f));
            s.Put(Wk + "Welder", 124f, 184f, 200f);
            s.Crate(61.4f, 176f);
            s.Crate(83f, 192f);
            s.Crate(119f, 178f);
            s.Crate(140f, 176f);
            s.Crate(72f, 214f);
            s.Crate(106f, 210f);
            s.Fill(Rect.MinMaxRect(47f, 160f, 146f, 222f), 7.6f, 1.9f, 244, "MeatPlant/Pallets_A", "Hospital/FuelDrum", Wk + "SheetStack", "Quarry/Tyres", Ml + "AmmoCrates_A", "OilDepot/Barrel_A", "Quarry/Reel", "OilDepot/Debris_B", Ml + "LongCrate");

            // Вентиляция посреди северного минного поля: вниз можно и без карты
            s.Put(Ml + "VentHead", MilVent.x, MilVent.z);
            s.Free.Add(new Rect(MilVent.x - 3f, MilVent.z - 5f, 6f, 5f));
            s.Air("FX_WorksVent", MilVent.x, 0.4f, MilVent.z);
            s.Light(MilVent + new Vector3(0f, 2.4f, -1f), 7f, new Color(0.62f, 1f, 0.66f) * 0.7f, true);
            MilMines(s, MilMinesNorth, 42, new[] { (-104f, 210f), (-138f, 176f), (-112f, 203f) });
        }
    }
}
