using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Последняя локация — «Научный комплекс „Карьер-4“» (Docs/05_Roadmap/Science_Complex_Plan.md). Здесь периметр, 170 × 170 м:
    /// дно карьера, бункер с гермодверью по центру, восемь построек вокруг, котлован на юге, четыре кабеля от двери.
    /// Бункер, дверь, кабели, генератор и щитки — ScienceGate.cs, земля и окрестности — ScienceGround.cs.
    /// Пока локация не готова, в списке сцен игры её нет. Меню: Survival Life → Science → Create Perimeter Scene (научный комплекс).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string LabScenePath = "Assets/_Project/Scenes/Raid_ScienceComplex.unity", LabId = "science_complex";
        private const float LabHalf = 85f;

        private static readonly Vector3 LabStart = new Vector3(58f, 0f, -74f), LabExit = new Vector3(66f, 0f, -80.5f);
        private static readonly Vector3[] LabExits = { new Vector3(-79f, 0f, -77f), new Vector3(-79f, 0f, 30f) };

        private static readonly Rect LabGuard = Rect.MinMaxRect(-19f, -79f, 5f, -66f), LabBarracks = Rect.MinMaxRect(-76f, -57f, -44f, -38f), LabGarage = Rect.MinMaxRect(-76f, -13f, -48f, 11f),
            LabSamples = Rect.MinMaxRect(-76f, 50f, -48f, 72f), LabPump = Rect.MinMaxRect(-21f, 56f, 7f, 74f), LabDiesel = Rect.MinMaxRect(50f, 57f, 77f, 76f),
            LabControl = Rect.MinMaxRect(49f, 2f, 77f, 21f), LabTrafo = Rect.MinMaxRect(46f, -42f, 75f, -24f), LabAirlock = Rect.MinMaxRect(-8f, -13.6f, 8f, 4f);

        private static Rect[] LabRooms => new[] { LabGuard, LabBarracks, LabGarage, LabSamples, LabPump, LabDiesel, LabControl, LabTrafo, LabAirlock };

        /// <summary>Котлован: в него не спуститься, туда уходит один из кабелей.</summary>
        private static readonly Rect LabPit = Rect.MinMaxRect(13f, -79f, 41f, -60f);

        [MenuItem("Survival Life/Science/Create Perimeter Scene (научный комплекс)")]
        public static void CreateScienceScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = LabScenePath,
                Title = "Raid_ScienceComplex",
                LocationId = LabId,
                OutOfGame = true, // до шага 7: этажей ещё нет
                BuildEnvironment = BuildScienceEnvironment,
                CrateLoot = items => SaveLootTable("LT_Science", 2, 3, items, // периметр: чуть лучше Затопленного города
                    ("ammo_rifle", 18, 30, 0.8f), ("ammo_rifle_ap", 12, 20, 0.5f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 10, 18, 0.25f),
                    ("metal", 4, 7, 0.65f), ("parts", 3, 6, 0.8f), ("cloth", 2, 4, 0.35f), ("fuel", 2, 4, 0.45f), ("wood", 3, 6, 0.25f), ("food_can", 1, 3, 0.4f), ("water", 1, 3, 0.4f),
                    ("bandage", 1, 2, 0.4f), ("medkit", 1, 1, 0.28f), ("grenade", 1, 2, 0.25f), ("serum", 1, 1, 0.06f), ("armor_plate", 1, 1, 0.22f)),
                PlayerStart = LabStart,
                ExtractionPosition = LabExit,
                ExtraExits = LabExits,
                RaiderAmbush = false,
                RescueChance = 0f,
                SpawnPoints = new Vector3[0],
                ZombieIds = new[] { "walker", "runner", "police" }, // бегуны — в волне, охранники — по тревоге
                Zones = LabZones(),
                BuildBoss = BuildScienceEnemies, // ScienceEnemies.cs: волна и Начальник охраны
                NavMeshSize = new Vector3(LabHalf * 2f + 4f, 10f, LabHalf * 2f + 4f),
            });
        }

        private static List<Rect> LabRoads() => new List<Rect>
        {
            Rect.MinMaxRect(-33f, -85f, -23f, -20f), Rect.MinMaxRect(-34f, -34f, 40f, -20f), Rect.MinMaxRect(31f, -34f, 39f, 52f), Rect.MinMaxRect(-44f, 42f, 76f, 50f),
            Rect.MinMaxRect(-44f, -34f, -36f, 50f), Rect.MinMaxRect(24f, -57f, 70f, -46f), Rect.MinMaxRect(25f, -57f, 34f, -30f),
        };

        private static void BuildScienceEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "LabModels", "LabSolids", "LabAir" })
                JunkDistrict(environment, group);
            var s = new WorksSite
            {
                Title = "Карьер-4", HalfWidth = LabHalf, Closed = LabRooms,
                Environment = environment, Root = environment.Find("LabModels"), Solids = environment.Find("LabSolids"), Ctx = ctx,
                Effects = environment.Find("LabAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("LabAir").gameObject.AddComponent<NightLamps>(),
                Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            GroundPiece(environment, "Ground", -LabHalf, LabHalf, -LabHalf, LabHalf, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            s.Free.AddRange(LabRoads());
            s.Free.Add(LabPit);
            s.Free.Add(Rect.MinMaxRect(47f, -84f, 71f, -57f)); // от дыры в заборе к дороге
            foreach (Vector3 exit in LabExits.Append(LabExit))
                s.Free.Add(new Rect(exit.x - 5f, exit.z - 5f, 10f, 10f));

            LabCliffs(s);
            LabBunker(s);
            var works = new LabWorks();
            LabCables(s, works);
            LabHouses(s, works);
            LabYard(s);
            LabFinish(s, works); // лампы, искры, ведущий
            LabPlaceNames(s);
            DressScienceGround(s);
            Debug.Log("[Survival Life] Карьер-4: моделей " + s.Root.childCount + ", ящиков " + s.Crates.Value + ", эффектов " + s.Effects.transform.childCount + ", накладок " + s.Clashes + ".");
        }

        // ---------- Скалы и забор ----------

        private static void LabCliffs(WorksSite s)
        {
            Transform walls = s.Environment.Find("Walls");
            float l = LabHalf;
            Transform Rock(string name, Vector3 at, Vector3 size) => CreateBox(name, at, size, s.Grey, walls).transform;
            string[] cliffs = QuarryKinds("Cliff_A", "Cliff_B", "Cliff_C");
            OilWall(s.Root, Rock("Rock_North", new Vector3(0f, 4f, l), new Vector3(l * 2f + 2f, 8f, 3f)), cliffs, 10f, 8f, 0f, 1f, 0.35f);
            OilWall(s.Root, Rock("Rock_East", new Vector3(l, 4f, 0f), new Vector3(3f, 8f, l * 2f + 2f)), cliffs, 10f, 8f, 0f, 1f, 0.35f);
            OilWall(s.Root, Rock("Rock_West", new Vector3(-l, 4f, 0f), new Vector3(3f, 8f, l * 2f + 2f)), QuarryKinds("Rim_A", "Rim_B", "Rim_C"), 6f, 8f, 0f, 1f, -0.4f);

            // Юг: сетчатый забор; у x = 66 дыра, через неё герой и пролез. Главные ворота завалены
            string[] fence = { "Hospital/HFence_A", "Hospital/HFence_B", "Hospital/HFence_A", "Hospital/HFence_C" };
            s.Wall("FenceS", true, -l, -l + 1f, l - 1f, new[] { (-28f, 10.4f), (66f, 4f) }, fence, 6.3f, 2.9f, 0.4f, null);
            Oil(s.Root, Ml + "MlMainGate", new Vector3(-28f, 0f, -l), Vector3.back);
            HospSupport(s.Solids, new Vector3(-28f, 1.5f, -l), new Vector3(10.6f, 3f, 0.8f));
            HospSupport(s.Solids, new Vector3(66f, 1.5f, -l - 0.6f), new Vector3(4.6f, 3f, 0.6f)); // назад — только через выход
            Oil(s.Root, "Hospital/HFence_C", new Vector3(69.4f, 0.08f, -l + 0.9f), Quaternion.Euler(-80f, 158f, 0f), new Vector3(0.55f, 0.9f, 1f)); // вырванный кусок сетки
            Oil(s.Root, "Hospital/HFence_C", new Vector3(63.5f, 0f, -l + 0.3f), Quaternion.Euler(-24f, 206f, 8f), new Vector3(0.24f, 0.9f, 1f));
            s.All("Hospital/TWall_A", 180f, (-31.4f, -82.4f), (-28.8f, -82.2f), (-26.2f, -82.5f));
            s.All("Quarry/Hedgehog", 200f, (-32.4f, -79f), (-24.4f, -79.4f));
        }

        // ---------- Восемь построек ----------

        private static void LabHouses(WorksSite s, LabWorks works)
        {
            Material rooms = LabFloor("M_LabRooms.mat", "MeatPlant/Parquet.png", "Hospital/Lino.png"), shop = LabFloor("M_LabShop.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            var none = new (float, float)[0];

            // 1. КПП у главных ворот
            Rect r = LabGuard;
            MilHouse(s, "LabGuard", r, new[] { (-3f, 3f) }, new[] { (-13f, 3f) }, new[] { (-72.5f, 3f) }, none, rooms);
            MilPartition(s, "LabGuardRow", false, -7f, r.yMin, r.yMax, -72.5f);
            LabBoard(s, works, r, 0.6f, new Vector3(-19.5f, 3.3f, -72.5f));
            s.All("OilDepot/Desk", 180f, (-14.6f, -75.6f), (-1f, -70f));
            s.All(Tp + "Cabinet", 180f, (-16.6f, -67.3f), (-9f, -67.3f));
            s.Put(Ml + "WeaponRack", -4.8f, -67.4f);
            s.Crate(3.4f, -77.4f);
            s.Crate(-9f, -77.4f);
            s.FillRoom(r, 5f, 1.5f, 1101, Ml + "FootLocker", "Quarry/Sacks", Ml + "AmmoCrates_A");

            // 2. Казарма охраны
            r = LabBarracks;
            MilHouse(s, "LabBarracks", r, new[] { (-66f, 3f), (-52f, 3f) }, none, none, new[] { (-47.5f, 3f) }, rooms);
            MilPartition(s, "LabBarracksRow", false, -59f, r.yMin, r.yMax, -50f);
            LabBoard(s, works, r, -48f, new Vector3(-52f, 3.3f, r.yMin - 0.5f));
            s.All(Ml + "Bunk", 180f, (-73.6f, -40.6f), (-69.6f, -40.6f), (-65.6f, -40.6f), (-61.6f, -40.6f));
            s.Put(Ml + "BunkX", -73.4f, -50.4f);
            s.All(Wk + "Locker", 180f, (-56.6f, -39.4f), (-54.4f, -39.4f));
            s.Put(Ml + "WeaponRack", -51.6f, -39.4f);
            s.Crate(-74.6f, -55.4f);
            s.Crate(-61f, -55.4f);
            s.Crate(-45.6f, -55.2f);
            s.FillRoom(r, 5.4f, 1.6f, 1102, Ml + "FootLocker", Ml + "AmmoCrates_A", "Quarry/Sacks", Ml + "LongCrate");

            // 3. Гараж карьерной техники
            r = LabGarage;
            MilStore(s, "LabGarage", r, new[] { (-62f, 5f) }, none, none, new[] { (2f, 5f) }, shop);
            LabBoard(s, works, r, -51.4f, new Vector3(-62f, 4.3f, r.yMin - 0.6f));
            s.Put("Quarry/DumpTruck_B", -69.4f, 2.6f, 180f);
            s.Put("Quarry/Bulldozer", -56f, 4.6f, 200f);
            s.All(Wk + "Welder", 180f, (-73.8f, -10.4f));
            s.All(Wk + "ShelfParts", 180f, (-62.4f, 9.4f));
            s.Crate(-74.4f, -5.6f);
            s.Crate(-49.6f, -11.4f);
            s.Crate(-64f, 5.6f);
            s.FillRoom(r, 5.4f, 1.7f, 1103, "Quarry/Tyres", Wk + "GearPile", "Hospital/FuelDrum", "Quarry/Reel", Wk + "Bin");

            // 4. Склад проб: бочки с меткой «Карьер-4»
            r = LabSamples;
            MilStore(s, "LabSamples", r, new[] { (-62f, 5f) }, none, none, new[] { (62f, 5f) }, shop);
            LabBoard(s, works, r, -51.4f, new Vector3(-62f, 4.3f, r.yMin - 0.6f));
            s.All("MeatPlant/Rack_A", 180f, (-73f, 69.6f), (-68f, 69.6f));
            s.All("MeatPlant/Rack_B", 180f, (-60.6f, 69.6f));
            s.All(Wk + "Drums", 180f, (-73.6f, 63.6f), (-70.2f, 63.4f), (-73.4f, 57.8f), (-55.4f, 66.4f));
            s.All("Hospital/LabBench_A", 180f, (-54.8f, 54.4f));
            s.Crate(-74.6f, 52f);
            s.Crate(-56.4f, 70.4f);
            s.Crate(-49.8f, 52f);
            s.FillRoom(r, 5.2f, 1.7f, 1104, Wk + "Drums", "MeatPlant/Pallets_C", "Hospital/FuelDrum", Wk + "Bin", Ml + "LongCrate");

            // 5. Насосная: откачивала воду со дна
            r = LabPump;
            CityHouse(s, "brick", "LabPump", r, new[] { (-7f, 3f) }, none, new[] { (65f, 3f) }, new[] { (62f, 3f) }, shop);
            LabBoard(s, works, r, 4.4f, new Vector3(-7f, 3.3f, r.yMin - 0.6f));
            s.All("OilDepot/Pump", 180f, (-16f, 70.4f), (-10.6f, 70.4f), (-4.6f, 70.4f));
            s.Put(Wk + "PipeSpill", 0f, 66f, 180f);
            s.Crate(-19.4f, 57.8f);
            s.Crate(-0.4f, 72.2f);
            s.FillRoom(r, 5.2f, 1.7f, 1105, "OilDepot/PipeValve", "Hospital/FuelDrum", Wk + "GearPile", "MeatPlant/GasTank");

            // 6. Дизельная: здесь генератор, стоит за скалой в дальнем углу
            r = LabDiesel;
            s.Hall("LabDiesel", r, new[] { (63f, 5f) }, none, new[] { (66f, 5f) }, none, shop);
            LabGenerator(s, works, new Vector3(64f, 0f, 70f));
            s.All("MeatPlant/GasTank", 180f, (74.6f, 73.6f), (74.6f, 70.6f));
            s.All("Hospital/FuelDrum", 180f, (56f, 74f), (57.4f, 73.6f), (52.4f, 59.4f));
            s.Crate(52f, 74.2f);
            s.Crate(75.2f, 59f);
            s.FillRoom(r, 5.4f, 1.8f, 1106, "Quarry/Tyres", Wk + "Bin", "Hospital/FuelDrum", Wk + "GearPile");
            s.Put("Quarry/Rock_A", 43.4f, 61.4f, 100f);
            s.Put("Quarry/Rock_B", 43.6f, 70.6f, 70f);
            s.Put("Quarry/Boulder_A", 46.6f, 55.6f, 30f);

            // 7. Диспетчерская крана
            r = LabControl;
            CityHouse(s, "brick", "LabControl", r, new[] { (57f, 3f) }, none, new[] { (12f, 3f) }, none, rooms);
            CityPartition(s, "brick", "LabControlRow", false, 65f, r.yMin, r.yMax, 9f);
            LabBoard(s, works, r, 74.4f, new Vector3(57f, 3.3f, r.yMin - 0.6f));
            s.All(Ml + "Console", 180f, (53f, 19f), (57f, 19f), (61f, 19f));
            s.Put(Ml + "Chair", 57f, 16.6f, 0f);
            s.All("Hospital/MedShelf_A", 180f, (68f, 19.6f));
            s.All("OilDepot/Desk", 180f, (71f, 6.4f));
            s.Crate(50.6f, 3.8f);
            s.Crate(75.4f, 3.8f);
            s.Crate(67f, 14f);
            s.FillRoom(r, 5.2f, 1.6f, 1107, Tp + "Cabinet", "Quarry/Sacks", Ml + "FootLocker");

            // 8. Подстанция
            r = LabTrafo;
            s.Hall("LabTrafo", r, new[] { (59f, 5f) }, new[] { (54f, 5f) }, new[] { (-33f, 5f) }, none, shop);
            LabBoard(s, works, r, 72.4f, new Vector3(59f, 4.3f, r.yMin - 0.6f));
            s.All(Wk + "Trafo", 180f, (65f, -28.2f), (70.6f, -33.6f), (65f, -37f));
            s.All(Wk + "Cabinets", 180f, (60f, -26f));
            s.Crate(73.4f, -40.4f);
            s.Crate(48f, -26f);
            s.FillRoom(r, 5.4f, 1.8f, 1108, "Quarry/Reel", Wk + "GearPile", Wk + "Bin", Wk + "SheetStack");
        }

        // ---------- Двор карьера ----------

        private static void LabYard(WorksSite s)
        {
            // Крупное: по нему ищут дорогу
            s.Put("Quarry/Crusher", -58f, 27f, 150f);
            s.Put("Quarry/Conveyor", -62f, 35f, 200f);
            s.Put("Quarry/Hopper", -52f, 20f, 180f);
            s.Put("Quarry/DrillRig", 58f, 33f, 210f);
            s.Put("Quarry/DumpTruck_A", 68f, 30f, 250f);
            s.Put("Quarry/Compressor", 52f, -15f, 200f);
            s.All("Quarry/Watchtower", 180f, (-74f, -66f), (44f, -80f), (76f, 46f), (-24f, 78f));
            s.All("Quarry/Searchlight", 150f, (-20f, -28.6f), (20f, -28.6f), (-46f, 38f));
            s.All("OilDepot/LampMast", 180f, (26f, 53f), (-30f, 53f));
            s.All("Quarry/Rock_A", 80f, (27f, 8f));
            s.Put("Quarry/Rock_B", 27f, 17f, 100f);
            s.Put("Quarry/Rock_A", 12f, 31.2f, 190f);
            s.Put("Quarry/Rock_A", -1f, 31.4f, 170f);
            s.Put("Quarry/Rock_B", -13f, 30.6f, 185f);
            s.Put(Wk + "PipeSpill", -28f, 14f, 90f);
            s.All("Hospital/TWall_A", 180f, (-24f, -36.4f), (-21.4f, -36.2f), (14f, -36.4f), (16.6f, -36.2f));
            s.All("Quarry/Hedgehog", 190f, (-10f, -37.4f), (6f, -37.8f), (42f, -30f), (-34f, -62f));
            MilBags(s, -13f, -26.4f, 5f);
            MilBags(s, 13f, -26.4f, 5f);
            foreach (var (x, z) in new[] { (-74.6f, -32f), (-55f, 40f), (20f, 40f), (75f, -12f), (10f, -48f), (-60f, -20f), (-72f, 44.4f), (46f, 28f), (76.6f, 52f) })
                s.Crate(x, z);
            // Прожекторы, лампы у проездов: старые, горят ночью и без генератора (от своих батарей)
            foreach (Vector3 exit in LabExits.Append(LabExit))
            {
                float x = exit.x > 0f ? exit.x + 4.2f : exit.x + 1f, z = exit.z + (exit.x > 0f ? 2.6f : 5.4f);
                s.Put(Wk + "CageLamp", x, z);
                s.Light(new Vector3(x, 3.2f, z - 0.72f), 9f, new Color(0.62f, 1f, 0.66f) * 0.8f);
            }
            IndFire(s, -38f, -40f);

            string[] stones = { "Quarry/Boulder_A", "Quarry/Boulder_B", "Quarry/Gravel_A", "Quarry/Stones_A", "Quarry/Gravel_C", "Quarry/Rock_D" },
                junk = { "Quarry/Tyres", "Quarry/Reel", "MeatPlant/Pallets_A", "Quarry/Pipes", "Hospital/FuelDrum", "Quarry/Blocks_A", "Quarry/Cart_A", Wk + "Drums", "SalvageCars/Oxide", "Quarry/Boulder_B" };
            int placed = s.Fill(Rect.MinMaxRect(-82f, -36f, -46f, -15f), 9f, 2.2f, 1201, junk) + s.Fill(Rect.MinMaxRect(-82f, 13f, -46f, 48f), 9f, 2.2f, 1202, stones.Concat(junk).ToArray()) +
                s.Fill(Rect.MinMaxRect(-82f, -84f, -34f, -59f), 9f, 2.4f, 1203, junk) + s.Fill(Rect.MinMaxRect(-22f, -64f, 22f, -36f), 9f, 2.6f, 1204, junk) +
                s.Fill(Rect.MinMaxRect(41f, -22f, 82f, 0f), 9f, 2.4f, 1205, stones.Concat(junk).ToArray()) + s.Fill(Rect.MinMaxRect(41f, 23f, 82f, 41f), 9f, 2.4f, 1206, stones) +
                s.Fill(Rect.MinMaxRect(9f, 52f, 40f, 82f), 9f, 2.4f, 1207, stones.Concat(junk).ToArray()) + s.Fill(Rect.MinMaxRect(-46f, 52f, -23f, 82f), 9f, 2.4f, 1208, junk) +
                s.Fill(Rect.MinMaxRect(-34f, 27f, 30f, 41f), 8f, 2.2f, 1209, stones) + s.Fill(Rect.MinMaxRect(72f, -84f, 82f, -44f), 7f, 1.8f, 1210, stones);
            // Осыпи у подножия скал: только вид
            var rng = new System.Random(5120);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (float at = -LabHalf + 6f; at < LabHalf; at += R(5f, 10f))
            {
                Oil(s.Root, rng.Next(3) == 0 ? "Quarry/Stones_A" : "Quarry/Talus", new Vector3(LabHalf - R(1.8f, 2.4f), 0f, at), Quaternion.Euler(0f, 270f + R(-8f, 8f), 0f), Vector3.one * R(0.8f, 1.2f));
                Oil(s.Root, rng.Next(3) == 0 ? "Quarry/Stones_B" : "Quarry/Talus", new Vector3(at, 0f, LabHalf - R(1.8f, 2.4f)), Quaternion.Euler(0f, 180f + R(-8f, 8f), 0f), Vector3.one * R(0.8f, 1.2f));
            }
            Debug.Log("[Survival Life] Карьер-4: россыпи " + placed + ".");
        }

        private static void LabPlaceNames(WorksSite s)
        {
            foreach (var (name, x, z) in new[]
                     {
                         ("lab_gate", 0f, -18f), ("lab_guard", -7f, -72f), ("lab_barracks", -60f, -47f), ("lab_garage", -62f, -1f), ("lab_samples", -62f, 61f), ("lab_pump", -7f, 65f),
                         ("lab_control", 63f, 11f), ("lab_trafo", 60f, -33f), ("lab_pit", 27f, -69f), // дизельной здесь нет нарочно: её ищут по кабелям
                     })
            {
                Transform mark = new GameObject(name).transform;
                mark.SetParent(s.Environment, false);
                mark.position = new Vector3(x, 0f, z);
            }
        }
    }
}
