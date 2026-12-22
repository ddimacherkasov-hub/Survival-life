using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 1 — Автосвалка, босс Бугай (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12):
    /// с юга на север — въезд и офис (старт), лабиринт машин с краном и прессом, автосервис / центральный проезд /
    /// кладбище автобусов, контейнерный двор / шинная гора (горит), лагерь мародёров / масляное болото,
    /// арена Бугая и тайник за запертыми воротами (ключ — в 75% рейдов, или взорвать замок).
    /// Зомби по зонам (группы, дальние спят), 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Junkyard Scene.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkyardScenePath = "Assets/_Project/Scenes/Raid_Junkyard.unity";
        private const string BossBruteDataPath = ZombieDataFolder + "/Z_BossBrute.asset";
        private const float JunkHalfWidth = 105f;  // карта 210 × 450 м
        private const float JunkHalfLength = 225f;
        private const float ArenaSouthZ = 182f;    // арена Бугая: z от 182 до северного забора
        private const float ArenaHalfWidth = 40f;
        private const float BruteSpawnZ = 206f;
        private const float StashGateX = 60f;      // тайник: двор x 60..102, z 186..222, ворота на западе
        private const float StashGateZ = 204f;

        [MenuItem("Survival Life/Create Junkyard Scene (Бугай)")]
        public static void CreateJunkyardScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = JunkyardScenePath,
                Title = "Raid_Junkyard",
                LocationId = "junkyard",
                BuildEnvironment = BuildJunkyardEnvironment,
                CrateLoot = items => SaveLootTable("LT_Junkyard", 2, 3, items,
                    ("metal", 2, 5, 0.9f), ("parts", 1, 3, 0.7f), ("fuel", 1, 1, 0.3f),
                    ("ammo_pistol", 6, 12, 0.6f), ("ammo_shotgun", 3, 8, 0.4f), ("ammo_rifle", 4, 10, 0.3f),
                    ("bandage", 1, 1, 0.35f), ("cloth", 1, 2, 0.3f), ("medkit", 1, 1, 0.06f),
                    ("grenade", 1, 1, 0.08f), ("molotov", 1, 1, 0.08f),
                    ("ammo_pistol_ap", 6, 12, 0.12f), ("ammo_rifle_ap", 4, 10, 0.1f),
                    ("rifle_fragment", 1, 1, 0.05f), ("assault_rifle_fragment", 1, 1, 0.04f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-88f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(100f, 0f, -110f), // восточная калитка у лабиринта
                    new Vector3(100f, 0f, -8f),   // за кладбищем автобусов
                    new Vector3(-100f, 0f, 82f),  // за контейнерным двором
                    new Vector3(-96f, 0f, 216f),  // северо-запад, за ареной
                },
                // Только для засады рейдеров: зомби живут по зонам (Zones)
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -150f), new Vector3(60f, 0f, -140f), new Vector3(0f, 0f, -100f),
                    new Vector3(-80f, 0f, -70f), new Vector3(80f, 0f, -75f), new Vector3(-5f, 0f, -20f),
                    new Vector3(60f, 0f, 10f), new Vector3(-55f, 0f, 50f), new Vector3(55f, 0f, 60f),
                    new Vector3(-60f, 0f, 140f), new Vector3(55f, 0f, 150f), new Vector3(0f, 0f, 125f),
                },
                Zones = new[]
                {
                    JunkZone("Entrance", new Vector3(0f, 0f, -195f), new Vector2(200f, 40f), 6, 2, 3),
                    JunkZone("MazeSouth", new Vector3(0f, 0f, -140f), new Vector2(200f, 50f), 12, 3, 4),
                    JunkZone("MazeNorth", new Vector3(0f, 0f, -85f), new Vector2(200f, 50f), 12, 3, 5),
                    JunkZone("Service", new Vector3(-65f, 0f, -12f), new Vector2(70f, 70f), 10, 3, 4),
                    JunkZone("Road", new Vector3(-5f, 0f, -10f), new Vector2(40f, 80f), 6, 2, 3),
                    JunkZone("Buses", new Vector3(60f, 0f, -10f), new Vector2(80f, 70f), 12, 3, 5),
                    JunkZone("Containers", new Vector3(-55f, 0f, 78f), new Vector2(90f, 75f), 12, 3, 5),
                    JunkZone("TireHill", new Vector3(55f, 0f, 78f), new Vector2(90f, 75f), 10, 3, 4),
                    JunkZone("MarauderCamp", new Vector3(-62f, 0f, 148f), new Vector2(75f, 45f), 10, 3, 4),
                    JunkZone("OilSwamp", new Vector3(58f, 0f, 148f), new Vector2(80f, 45f), 10, 3, 5),
                    JunkZone("ArenaOutskirts", new Vector3(0f, 0f, 172f), new Vector2(200f, 18f), 8, 2, 4),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "brute" },
                NavMeshSize = new Vector3(JunkHalfWidth * 2f + 4f, 10f, JunkHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossBrute,
            });
        }

        private static ZombieZoneSpawner.Zone JunkZone(string name, Vector3 center, Vector2 size, int population,
            int groupMin, int groupMax) =>
            new ZombieZoneSpawner.Zone
            {
                name = name, center = center, size = size, population = population,
                groupSize = new Vector2Int(groupMin, groupMax),
            };

        /// <summary>Материалы Свалки (одни на все районы).</summary>
        private class JunkMaterials
        {
            public Material Dirt, Fence, Tire, Crane, Press, Office, Tent, Sandbag,
                Wood, Concrete, Barrel, Explosion, Hazard, Key, Steel;
            public Material[] Cars;
        }

        private static void BuildJunkyardEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            var m = new JunkMaterials
            {
                Dirt = GetOrCreateMaterial("Junk_Dirt", new Color(0.40f, 0.36f, 0.30f)),
                Fence = GetOrCreateMaterial("Junk_Fence", new Color(0.35f, 0.33f, 0.32f)),
                Tire = GetOrCreateMaterial("Junk_Tire", new Color(0.12f, 0.12f, 0.12f)),
                Crane = GetOrCreateMaterial("Junk_Crane", new Color(0.85f, 0.62f, 0.12f)),
                Press = GetOrCreateMaterial("Junk_Press", new Color(0.30f, 0.34f, 0.40f)),
                Office = GetOrCreateMaterial("Junk_Office", new Color(0.62f, 0.58f, 0.50f)),
                Tent = GetOrCreateMaterial("Junk_Tent", new Color(0.38f, 0.42f, 0.28f)),
                Sandbag = GetOrCreateMaterial("Junk_Sandbag", new Color(0.55f, 0.48f, 0.34f)),
                Wood = GetOrCreateMaterial("Junk_Wood", new Color(0.45f, 0.32f, 0.20f)),
                Concrete = GetOrCreateMaterial("Junk_Concrete", new Color(0.52f, 0.52f, 0.50f)),
                Barrel = GetOrCreateMaterial("Junk_Barrel", new Color(0.70f, 0.18f, 0.12f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Key = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Steel = GetOrCreateMaterial("Junk_Steel", new Color(0.42f, 0.44f, 0.46f)),
                Cars = new[]
                {
                    GetOrCreateMaterial("Junk_CarRust", new Color(0.55f, 0.30f, 0.18f)),
                    GetOrCreateMaterial("Junk_CarBlue", new Color(0.25f, 0.33f, 0.45f)),
                    GetOrCreateMaterial("Junk_CarRed", new Color(0.55f, 0.18f, 0.16f)),
                    GetOrCreateMaterial("Junk_CarGray", new Color(0.50f, 0.50f, 0.48f)),
                },
            };

            // Земля (Plane 1×1 = 10×10 м)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(JunkHalfWidth * 0.2f, 1f, JunkHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = m.Dirt;
            ground.isStatic = true;

            // Забор по периметру
            float w = JunkHalfWidth, l = JunkHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);

            // Детерминированный «рандом»: карта одинаковая у обоих при пересоздании
            var rng = new System.Random(1337);
            var keySpots = new List<Vector3>();
            var crates = new Counter();

            BuildJunkEntrance(environment, ctx, m, rng, crates, keySpots);
            BuildJunkMaze(environment, ctx, m, rng, crates);
            BuildJunkService(environment, ctx, m, crates, keySpots);
            BuildJunkRoad(environment, ctx, m, rng, crates);
            BuildJunkBuses(environment, ctx, rng, crates);
            BuildJunkContainers(environment, ctx, m, rng, crates, keySpots);
            BuildJunkTireHill(environment, ctx, m, rng, crates);
            BuildJunkMarauderCamp(environment, ctx, m, crates, keySpots);
            BuildJunkOilSwamp(environment, ctx, m, rng, crates);
            BuildBruteArena(environment, m.Fence);
            BuildJunkStash(environment, ctx, m, keySpots);
            DressJunkFences(environment); // сетчатый забор поверх кубиков ограды (JunkyardFence.cs)
            DressJunkTireMounds(environment); // горы из шин поверх ступенчатых цилиндров (JunkyardTireMound.cs)
            DressJunkStashWalls(environment); // стены тайника из бетонных плит поверх кубиков StashWall_* (JunkyardStashWall.cs)
            DressJunkTents(environment); // палатки мародёров поверх наклонных стенок (JunkyardTent.cs)
            DressJunkCrushedCars(environment); // спрессованные кузова поверх кубиков у пресса (JunkyardCrushedCar.cs)
            DressJunkWorkbenches(environment, ctx.Items, ctx.PickupPrefab); // верстаки автосервиса поверх кубиков Workbench_* + обыск (JunkyardWorkbench.cs)
            DressJunkStashGate(environment); // ворота тайника и замок с цепями поверх кубиков Door и Lock (JunkyardStashGate.cs)
            DressJunkStashKeys(environment); // золотой ключ вместо брусков StashKey_*/Key (JunkyardStashLoot.cs)
            DressJunkStashCrates(environment); // золотые ящики тайника: закрытый, после обыска открытый (JunkyardStashLoot.cs)
            DressJunkSandbags(environment); // укрытия из мешков в лагере мародёров поверх кубиков Sandbags (JunkyardSandbags.cs)
            DressJunkPartitions(environment); // перегородки боксов поверх кубиков Partition_* (JunkyardPartition.cs)
            DressJunkGarage(environment); // стены гаража и рольставни поверх кубиков Wall_* (JunkyardGarage.cs)
            DressJunkArenaGate(environment); // стойки и ферма въезда на арену поверх кубиков ArenaGate_* (JunkyardArenaGate.cs)
            DressJunkMachines(environment); // кран, пресс, насос, труба и металлолом поверх кубиков (JunkyardMachines.cs)
            DressJunkOffice(environment); // стены, пол, окна и дверь офиса (JunkyardOffice.cs)
            DressJunkDesk(environment); // стол директора (JunkyardDesk.cs)
            DressJunkShelves(environment); // стеллаж в офисе (JunkyardShelves.cs)
            DressJunkBooth(environment); // будка охраны (JunkyardBooth.cs)
            DressJunkCampfire(environment); // кострище (JunkyardCampfire.cs)
            DressJunkGround(environment); // пол: земля, колеи, асфальт, масло и наклейки, после всех моделей (JunkyardGround.cs)
            DressJunkLook(environment); // свет, тени у основания, трава и кусты, вызывать последним (JunkyardLook.cs)

            // Тестовое оружие у старта: только если сцену открыли напрямую (с базы со сборами — исчезает)
            CreateTestLoot(ctx, new (string id, int amount, Vector3 position)[]
            {
                ("shotgun", 1, new Vector3(3f, 0.35f, -212f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -212f)),
                ("rifle", 1, new Vector3(-3f, 0.35f, -212f)),
                ("ammo_rifle_ap", 30, new Vector3(-4.5f, 0.35f, -212f)),
                ("medkit", 2, new Vector3(0f, 0.35f, -210.5f)),
                ("grenade", 3, new Vector3(1.5f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            Debug.Log("[Survival Life] Свалка: ящиков " + crates.Value + ", мест для ключа " + keySpots.Count + ".");
        }

        /// <summary>Счётчик для имён ящиков.</summary>
        private class Counter
        {
            public int Value;
            public string Next(string prefix) => prefix + "_" + (++Value);
        }

        private static void JunkCrate(Transform parent, EnvContext ctx, Counter crates, Vector3 position) =>
            CreateLootCrate(crates.Next("Crate"), position + Vector3.up * 0.5f, ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parent);

        private static Transform JunkDistrict(Transform environment, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(environment, false);
            return t;
        }

        /// <summary>Перегородка между районами: забор вдоль X с проходами.</summary>
        private static void JunkDivider(Transform parent, string name, float z, float[] gaps, float gapWidth, Material material,
            float height = 2.2f)
        {
            var pieces = new (float center, float width)[gaps.Length];
            for (int i = 0; i < gaps.Length; i++)
            {
                pieces[i] = (gaps[i], gapWidth);
            }
            CreateWallAlongX(parent, name, z, -JunkHalfWidth, JunkHalfWidth, pieces, material, height);
        }

        // ---------- Район 1: въезд и офис (z −225…−172) ----------

        private static void BuildJunkEntrance(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng,
            Counter crates, List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "Entrance");

            // Офис свалки: дверь на запад, внутри стол, шкафы, ящики (место для ключа)
            var office = new GameObject("Office").transform;
            office.SetParent(d, false);
            office.localPosition = new Vector3(42f, 0f, -204f);
            CreateRoomWalls(office, 16f, 10f, 3.2f, 2, 2f, m.Office);
            CreateBox("Desk", new Vector3(3f, 0.45f, 2f), new Vector3(3f, 0.9f, 1.2f), m.Wood, office);
            CreateBox("Shelves", new Vector3(7.2f, 1f, -2f), new Vector3(0.8f, 2f, 4f), m.Wood, office);
            JunkCrate(office, ctx, crates, new Vector3(-5f, 0f, 3f));
            JunkCrate(office, ctx, crates, new Vector3(6f, 0f, 3.5f));
            keySpots.Add(office.TransformPoint(new Vector3(3f, 0.95f, 2f))); // ключ на столе

            // Будка охраны у ворот
            var booth = new GameObject("GuardBooth").transform;
            booth.SetParent(d, false);
            booth.localPosition = new Vector3(-16f, 0f, -196f);
            CreateRoomWalls(booth, 4f, 4f, 2.6f, 3, 1.4f, m.Office);
            JunkCrate(booth, ctx, crates, Vector3.zero);

            // Стоянка разбитых машин на востоке
            for (int i = 0; i < 10; i++)
            {
                float x = 62f + (i % 5) * 8f + (float)rng.NextDouble() * 2f;
                float z = -220f + (i / 5) * 12f + (float)rng.NextDouble() * 3f;
                CreateJunkyardCar(d, new Vector3(x, 0f, z), ((float)rng.NextDouble() - 0.5f) * 40f,
                    rng.NextDouble() < 0.2, 400 + i);
            }
            JunkCrate(d, ctx, crates, new Vector3(-50f, 0f, -200f));
            JunkCrate(d, ctx, crates, new Vector3(80f, 0f, -186f));

            // Внутренний забор с тремя проходами — дальше лабиринт
            JunkDivider(d, "Divider_Entrance", -172f, new[] { -60f, 0f, 62f }, 8f, m.Fence);
        }

        // ---------- Район 2: лабиринт машин (z −165…−60), кран, пресс ----------

        private static void BuildJunkMaze(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng, Counter crates)
        {
            Transform d = JunkDistrict(environment, "CarMaze");
            float w = JunkHalfWidth;
            var cranePos = new Vector3(55f, 0f, -120f);
            var pressPos = new Vector3(-65f, 0f, -95f);

            var carsRoot = new GameObject("Cars").transform;
            carsRoot.SetParent(d, false);
            int carIndex = 0;
            for (float z = -165f; z <= -62f; z += 10f)
            {
                // В каждом ряду 2–3 прохода в разных местах — лабиринт
                float gapA = -w + 8f + (float)rng.NextDouble() * (w - 12f);
                float gapB = 6f + (float)rng.NextDouble() * (w - 12f);
                float gapC = -20f + (float)rng.NextDouble() * 40f;
                bool third = rng.NextDouble() < 0.5;
                for (float x = -w + 4f; x <= w - 4f; x += 5.5f)
                {
                    if (Mathf.Abs(x - gapA) < 4f || Mathf.Abs(x - gapB) < 4f || (third && Mathf.Abs(x - gapC) < 4f))
                    {
                        continue; // проход
                    }
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(cranePos.x, cranePos.z)) < 9f ||
                        Vector2.Distance(new Vector2(x, z), new Vector2(pressPos.x, pressPos.z)) < 10f)
                    {
                        continue; // кран и пресс
                    }
                    if (x > w - 12f && Mathf.Abs(z + 110f) < 8f)
                    {
                        continue; // выход у восточной калитки
                    }
                    float jitterZ = ((float)rng.NextDouble() - 0.5f) * 1.6f;
                    float angle = ((float)rng.NextDouble() - 0.5f) * 30f;
                    CreateJunkyardCar(carsRoot, new Vector3(x, 0f, z + jitterZ), angle,
                        stacked: rng.NextDouble() < 0.22, carIndex++);
                }
            }

            // Между рядами: груды покрышек (низкие укрытия) и ящики
            int tireIndex = 0;
            for (float z = -160f; z <= -60f; z += 10f)
            {
                int count = 3 + rng.Next(2);
                for (int i = 0; i < count; i++)
                {
                    float x = -w + 6f + (float)rng.NextDouble() * (w * 2f - 12f);
                    var position = new Vector3(x, 0f, z + ((float)rng.NextDouble() - 0.5f) * 2f);
                    if (Vector3.Distance(position, cranePos) < 7f || Vector3.Distance(position, pressPos) < 8f)
                    {
                        continue;
                    }
                    if (i == 0 || rng.NextDouble() < 0.3)
                    {
                        JunkCrate(d, ctx, crates, position);
                    }
                    else
                    {
                        CreateTirePile(d, "TirePile_" + (++tireIndex), position, rng.Next(360));
                    }
                }
            }

            // Кран: башня + стрела над свалкой
            CreateBox("Crane_Tower", cranePos + new Vector3(0f, 5f, 0f), new Vector3(2.5f, 10f, 2.5f), m.Crane, d);
            GameObject arm = CreateBox("Crane_Arm", cranePos + new Vector3(-8f, 10.3f, 0f), new Vector3(18f, 0.7f, 1f), m.Crane, d);
            Object.DestroyImmediate(arm.GetComponent<Collider>()); // висит в воздухе — не мешает
            CreateBox("Crane_Base", cranePos + new Vector3(0f, 0.3f, 0f), new Vector3(5f, 0.6f, 5f), m.Crane, d);

            // Пресс для машин и кубики
            CreateBox("CarPress", pressPos + new Vector3(0f, 1.75f, 0f), new Vector3(8f, 3.5f, 5f), m.Press, d);
            // стопка из двух кубиков на стороне пресса, видной с игровой камеры (модели — JunkyardCrushedCar.cs)
            CreateBox("CarPress_Cubes", pressPos + PressStackOffset, new Vector3(2f, 1.2f, 2f), m.Cars[0], d);
            CreateBox("CarPress_Cubes_2", pressPos + PressStackOffset + PressStackTopShift, new Vector3(2f, 1.2f, 2f), m.Cars[2], d);
            CreateBox("CarPress_Cubes_3", pressPos + new Vector3(-6f, 0.6f, 1f), new Vector3(2f, 1.2f, 2f), m.Cars[1], d);
            JunkCrate(d, ctx, crates, pressPos + new Vector3(0f, 0f, -4.5f));

            // Барьер из покрышек на выходе из лабиринта — проходы
            for (float x = -w + 6f; x <= w - 6f; x += 7f)
            {
                if (Mathf.Abs(x + 50f) < 6f || Mathf.Abs(x - 5f) < 6f || Mathf.Abs(x - 60f) < 6f)
                {
                    continue;
                }
                CreateTirePile(d, "TireBarrier_" + (++tireIndex), new Vector3(x, 0f, -54f), 37);
            }
        }

        // ---------- Район 3а: автосервис с гаражами (запад, z −45…20) ----------

        private static void BuildJunkService(Transform environment, EnvContext ctx, JunkMaterials m, Counter crates,
            List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "AutoService");
            var garage = new GameObject("Garage").transform;
            garage.SetParent(d, false);
            garage.localPosition = new Vector3(-65f, 0f, -8f);
            const float sizeX = 52f, sizeZ = 22f, height = 4f;

            // Северная и боковые стены сплошные, южная — 4 ворота боксов
            CreateBox("Wall_N", new Vector3(0f, height * 0.5f, sizeZ * 0.5f), new Vector3(sizeX, height, 0.4f), m.Concrete, garage);
            CreateBox("Wall_W", new Vector3(-sizeX * 0.5f, height * 0.5f, 0f), new Vector3(0.4f, height, sizeZ), m.Concrete, garage);
            CreateBox("Wall_E", new Vector3(sizeX * 0.5f, height * 0.5f, 0f), new Vector3(0.4f, height, sizeZ), m.Concrete, garage);
            float bay = sizeX / 4f;
            for (int i = 0; i < 4; i++)
            {
                float cx = -sizeX * 0.5f + bay * (i + 0.5f);
                float piece = (bay - 6f) * 0.5f;
                CreateBox("Wall_S_" + i + "_a", new Vector3(cx - 3f - piece * 0.5f, height * 0.5f, -sizeZ * 0.5f),
                    new Vector3(piece, height, 0.4f), m.Concrete, garage);
                CreateBox("Wall_S_" + i + "_b", new Vector3(cx + 3f + piece * 0.5f, height * 0.5f, -sizeZ * 0.5f),
                    new Vector3(piece, height, 0.4f), m.Concrete, garage);
                if (i > 0)
                {
                    // Перегородка между боксами (с проходом у задней стены)
                    float px = -sizeX * 0.5f + bay * i;
                    CreateBox("Partition_" + i, new Vector3(px, height * 0.5f, -3f), new Vector3(0.3f, height, sizeZ - 6f), m.Concrete, garage);
                }
                // Верстак и машина на подъёмнике
                CreateBox("Workbench_" + i, new Vector3(cx, 0.45f, sizeZ * 0.5f - 1.2f), new Vector3(4f, 0.9f, 1.2f), m.Wood, garage);
                if (i % 2 == 0)
                {
                    CreateJunkyardCar(garage, new Vector3(cx, 0f, -1f), 0f, false, 500 + i);
                }
                JunkCrate(garage, ctx, crates, new Vector3(cx + (i % 2 == 0 ? 3.5f : -2f), 0f, 5f));
            }
            keySpots.Add(garage.TransformPoint(new Vector3(-sizeX * 0.5f + bay * 2.5f, 0.95f, sizeZ * 0.5f - 1.2f))); // на верстаке

            // Двор сервиса: шины, бочки, ящики
            CreateTirePile(d, "ServiceTires_1", new Vector3(-90f, 0f, -35f), 37);
            CreateTirePile(d, "ServiceTires_2", new Vector3(-40f, 0f, -38f));
            JunkCrate(d, ctx, crates, new Vector3(-85f, 0f, 22f));
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, -42f));
            CreateFuelBarrel(d, "ServiceBarrel_1", new Vector3(-45f, 0f, -26f), m.Barrel, m.Explosion, m.Hazard);
            CreateFuelBarrel(d, "ServiceBarrel_2", new Vector3(-43.8f, 0f, -26.6f), m.Barrel, m.Explosion, m.Hazard);
        }

        // ---------- Район 3б: центральный проезд (z −50…30) ----------

        private static void BuildJunkRoad(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Road");
            for (int i = 0; i < 8; i++)
            {
                float x = -18f + (float)rng.NextDouble() * 30f;
                float z = -46f + i * 10f + (float)rng.NextDouble() * 4f;
                CreateJunkyardCar(d, new Vector3(x, 0f, z), 60f + ((float)rng.NextDouble() - 0.5f) * 60f,
                    false, 600 + i);
            }
            // Кучка взрывных бочек посреди проезда — прострелить против толпы
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                CreateFuelBarrel(d, "RoadBarrel_" + i, new Vector3(-2f + Mathf.Cos(a) * 1.4f, 0f, -5f + Mathf.Sin(a) * 1.4f),
                    m.Barrel, m.Explosion, m.Hazard);
            }
            JunkCrate(d, ctx, crates, new Vector3(10f, 0f, 18f));
            JunkCrate(d, ctx, crates, new Vector3(-15f, 0f, -30f));
        }

        // ---------- Район 3в: кладбище автобусов (восток, z −45…25) ----------

        private static void FitJunkyardBus(Transform bus, int index)
        {
            // Цвета по рядам от запада к востоку. Не расходуем случайные числа, от которых зависит добыча.
            const string finishes = "OIO" + "OIOIO" + "IOIOI" + "IIO" + "III" + "OOOIO" + "IOIIO" + "OOIOI";
            string finish = finishes[(index - 1) % finishes.Length] == 'O' ? "Ochre" : "Ivory";
            string path = "Assets/_Project/Art/Models/Props/SchoolBus/Finishes/Bus_" + finish + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new System.InvalidOperationException(path);
            PrefabUtility.InstantiatePrefab(prefab, bus);

            // Сохраняем объёмы кузова и выступающего пояса для движения, пуль и запечённой NavMesh.
            var body = bus.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1.5f, 0f);
            body.size = new Vector3(2.6f, 3f, 11f);
            var belt = bus.gameObject.AddComponent<BoxCollider>();
            belt.center = new Vector3(0f, 1.2f, 0f);
            belt.size = new Vector3(2.65f, 0.35f, 11.05f);
        }

        private static void BuildJunkBuses(Transform environment, EnvContext ctx, System.Random rng, Counter crates)
        {
            Transform d = JunkDistrict(environment, "BusGraveyard");
            int index = 0;
            for (float x = 26f; x <= 92f; x += 8.5f)
            {
                for (float z = -40f; z <= 20f; z += 15f)
                {
                    if (rng.NextDouble() < 0.18)
                    {
                        continue; // пустое место — проход
                    }
                    if (x > 90f && Mathf.Abs(z + 8f) < 9f)
                    {
                        continue; // выход за кладбищем
                    }
                    var bus = new GameObject("Bus_" + (++index)).transform;
                    bus.SetParent(d, false);
                    bus.localPosition = new Vector3(x, 0f, z + ((float)rng.NextDouble() - 0.5f) * 3f);
                    bus.localRotation = Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 14f, rng.NextDouble() < 0.12 ? 8f : 0f);
                    FitJunkyardBus(bus, index);
                    if (rng.NextDouble() < 0.25)
                    {
                        JunkCrate(bus, ctx, crates, new Vector3(2.3f, 0f, -3.5f)); // у двери
                    }
                }
            }
        }

        // ---------- Район 4а: контейнерный двор (запад, z 40…115) ----------

        private static void BuildJunkContainers(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng,
            Counter crates, List<Vector3> keySpots)
        {
            Transform yard = JunkDistrict(environment, "Containers");
            JunkDivider(yard, "Divider_Middle", 34f, new[] { -80f, -35f, 0f, 40f, 85f }, 9f, m.Fence);
            keySpots.Add(PlaceJunkContainers(yard, (parent, point) => JunkCrate(parent, ctx, crates, point)));

            // Прежний двор расходовал 79 бросков для мест, 63 для углов и 57 для второго яруса.
            // Сохраняем последовательность для шинной горы и болота при повторной сборке карты.
            for (int i = 0; i < 79 + 63 + 57; i++)
                rng.NextDouble();
        }

        private static Vector3 PlaceJunkContainers(Transform yard, System.Action<Transform, Vector3> addLoot)
        {
            const string folder = "Assets/_Project/Art/Models/Props/Container40/";
            var models = new GameObject[3];
            string[] finishes = { "Brick", "Harbor", "Olive" };
            for (int i = 0; i < models.Length; i++)
            {
                string file = folder + "Container40_" + finishes[i] + ".prefab";
                models[i] = AssetDatabase.LoadAssetAtPath<GameObject>(file);
                if (!models[i]) throw new System.InvalidOperationException(file);
            }

            var random = new System.Random(4040);
            int index = 0;
            Vector3? key = null;

            // В каждой группе «.» — один корпус, «+» — штабель, «L» — ящик у закрытых дверей.
            // Двери у ящиков обращены на юг или запад, чтобы добычу было видно с игровой камеры.
            void Row(float x, float z, int yaw, string slots = "...", float spacing = 5.35f)
            {
                bool across = yaw == -90;
                int first = random.Next(3);
                int step = random.Next(2) == 0 ? 1 : 2;
                for (int j = 0; j < slots.Length; j++)
                {
                    bool hasLoot = slots[j] == 'L';
                    bool stacked = slots[j] == '+';
                    float offset = (j - (slots.Length - 1) * 0.5f) * spacing;
                    float shift = (float)(random.NextDouble() - 0.5) * 1.4f;
                    var root = new GameObject("Container_" + (++index)).transform;
                    root.SetParent(yard, false);
                    root.localPosition = new Vector3(x, 0f, z) + (across
                        ? new Vector3(shift, 0f, offset) : new Vector3(offset, 0f, shift));
                    root.localRotation = Quaternion.Euler(0, yaw + (!hasLoot && random.Next(2) == 1 ? 180 : 0), 0);
                    int color = (first + step * j) % 3;
                    PrefabUtility.InstantiatePrefab(models[color], root);
                    var box = root.gameObject.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, 1.3f, 0f);
                    box.size = new Vector3(2.44f, 2.6f, 12.2f);
                    if (hasLoot)
                    {
                        var point = new Vector3(across ? -0.4f : 0.4f, 0f, 7.05f);
                        addLoot(root, point);
                        if (!key.HasValue)
                            key = root.TransformPoint(point + Vector3.up * 1.05f);
                    }
                    if (stacked)
                    {
                        var top = (GameObject)PrefabUtility.InstantiatePrefab(models[(color + step) % 3], root);
                        top.transform.localPosition = Vector3.up * 2.6f;
                        top.transform.localRotation = Quaternion.Euler(0, 180, 0);
                    }
                }
            }

            // Между рядами на z=75 и z=91 остаётся сквозной проезд к выходу (-100, 82).
            Row(-92, 91, 180, "..L");
            Row(-92, 45, -90);
            Row(-92, 63, 180, "++.");
            Row(-92, 109, -90);
            Row(-74, 45, 180);
            Row(-74, 63, -90, "L+.");
            Row(-74, 91, 180, ".L.");
            Row(-74, 109, 180);
            Row(-56, 44, -90, ".++", 4.25f); // обход точки засады (-55, 50)
            Row(-56, 63, 180, "++.");
            Row(-56, 91, -90, ".L.");
            Row(-56, 109, 180, "L.+");
            Row(-38, 45, -90);
            Row(-38, 63, -90);
            Row(-38, 91, 180, "..+");
            Row(-38, 109, -90, "+.+");
            Row(-20, 45, 180);
            Row(-20, 63, 180);
            Row(-20, 91, -90, "L+.");
            Row(-20, 109, 180, ".+.");
            Row(-92, 75, -90, ".");
            Row(-56, 75, -90, "+");
            Row(-20, 75, -90, ".");
            return key.Value;
        }

        // ---------- Район 4б: шинная гора (восток, z 40…115), часть горит ----------

        private static void BuildJunkTireHill(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng, Counter crates)
        {
            Transform d = JunkDistrict(environment, "TireHill");
            var mounds = new[]
            {
                new Vector3(30f, 0f, 55f), new Vector3(52f, 0f, 70f), new Vector3(78f, 0f, 52f), new Vector3(40f, 0f, 95f),
                new Vector3(70f, 0f, 100f), new Vector3(90f, 0f, 80f), new Vector3(20f, 0f, 80f),
            };
            for (int i = 0; i < mounds.Length; i++)
            {
                // Гора: широкие «блины» покрышек друг на друге
                var mound = new GameObject("TireMound_" + (i + 1)).transform;
                mound.SetParent(d, false);
                mound.localPosition = mounds[i];
                int layers = 3 + rng.Next(2);
                for (int k = 0; k < layers; k++)
                {
                    GameObject t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    t.name = "Layer_" + k;
                    t.transform.SetParent(mound, false);
                    float size = 9f - k * 2f;
                    t.transform.localPosition = new Vector3(0f, 0.5f + k * 1f, 0f);
                    t.transform.localScale = new Vector3(size, 0.5f, size);
                    t.GetComponent<Renderer>().sharedMaterial = m.Tire;
                    t.isStatic = true;
                }
            }
            // Горящие покрышки (вечный огонь) — дым и свет издалека
            var fires = new[] { new Vector3(45f, 0f, 62f), new Vector3(85f, 0f, 92f), new Vector3(28f, 0f, 104f), new Vector3(66f, 0f, 84f) };
            for (int i = 0; i < fires.Length; i++)
            {
                var fire = new GameObject("TireFire_" + (i + 1));
                fire.transform.SetParent(d, false);
                fire.transform.localPosition = fires[i];
                var so = new SerializedObject(fire.AddComponent<PermanentFire>());
                so.FindProperty("radius").floatValue = 2.4f;
                so.FindProperty("dps").floatValue = 12f;
                so.FindProperty("hazardMaterial").objectReferenceValue = m.Hazard;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector3(14f + (float)rng.NextDouble() * 84f, 0f, 44f + (float)rng.NextDouble() * 70f);
                bool nearMound = false;
                foreach (Vector3 mound in mounds)
                {
                    nearMound |= Vector3.Distance(p, mound) < 6.5f;
                }
                foreach (Vector3 f in fires)
                {
                    nearMound |= Vector3.Distance(p, f) < 4f;
                }
                if (nearMound)
                {
                    continue;
                }
                if (i % 3 == 0)
                {
                    JunkCrate(d, ctx, crates, p);
                }
                else
                {
                    CreateTirePile(d, "HillTires_" + i, p, rng.Next(360));
                }
            }
        }

        // ---------- Район 5а: брошенный лагерь мародёров (запад, z 125…172) ----------

        private static void BuildJunkMarauderCamp(Transform environment, EnvContext ctx, JunkMaterials m, Counter crates,
            List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "MarauderCamp");
            JunkDivider(d, "Divider_North", 120f, new[] { -70f, -20f, 25f, 75f }, 9f, m.Fence);
            var tents = new[] { new Vector3(-85f, 0f, 135f), new Vector3(-70f, 0f, 160f), new Vector3(-48f, 0f, 140f), new Vector3(-40f, 0f, 163f) };
            for (int i = 0; i < tents.Length; i++)
            {
                var tent = new GameObject("Tent_" + (i + 1)).transform;
                tent.SetParent(d, false);
                tent.localPosition = tents[i];
                tent.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
                // Двускатная палатка: два наклонных полотна
                GameObject left = CreateBox("Side_L", new Vector3(-1f, 1f, 0f), new Vector3(0.15f, 2.6f, 4f), m.Tent, tent);
                left.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                GameObject right = CreateBox("Side_R", new Vector3(1f, 1f, 0f), new Vector3(0.15f, 2.6f, 4f), m.Tent, tent);
                right.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                JunkCrate(tent, ctx, crates, new Vector3(0f, 0f, 3f));
            }
            // Костёр (ещё тлеет)
            var campfire = new GameObject("Campfire");
            campfire.transform.SetParent(d, false);
            campfire.transform.localPosition = new Vector3(-62f, 0f, 148f);
            var so = new SerializedObject(campfire.AddComponent<PermanentFire>());
            so.FindProperty("radius").floatValue = 1.2f;
            so.FindProperty("dps").floatValue = 8f;
            so.FindProperty("hazardMaterial").objectReferenceValue = m.Hazard;
            so.ApplyModifiedPropertiesWithoutUndo();
            // Баррикада из мешков вокруг лагеря
            CreateSandbagWall(d, new Vector3(-62f, 0f, 128f), 18f, 0f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(-28f, 0f, 150f), 16f, 90f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(-62f, 0f, 170f), 14f, 0f, m.Sandbag);
            keySpots.Add(new Vector3(-58f, 0.35f, 151f)); // у костра
            JunkCrate(d, ctx, crates, new Vector3(-95f, 0f, 165f));
        }

        // ---------- Район 5б: масляное болото (восток, z 125…172) ----------

        private static void BuildJunkOilSwamp(Transform environment, EnvContext ctx, JunkMaterials m, System.Random rng, Counter crates)
        {
            Transform d = JunkDistrict(environment, "OilSwamp");
            var puddles = new[]
            {
                new Vector3(30f, 0f, 135f), new Vector3(42f, 0f, 150f), new Vector3(58f, 0f, 138f), new Vector3(70f, 0f, 160f),
                new Vector3(84f, 0f, 142f), new Vector3(52f, 0f, 165f), new Vector3(24f, 0f, 160f), new Vector3(92f, 0f, 165f),
            };
            for (int i = 0; i < puddles.Length; i++)
            {
                var puddle = new GameObject("OilPuddle_" + (i + 1));
                puddle.transform.SetParent(d, false);
                puddle.transform.localPosition = puddles[i];
                puddle.AddComponent<OilPuddle>().SetupInEditor(2.8f + (float)rng.NextDouble() * 1.4f, m.Hazard);
            }
            // Ржавые бочки по краям болота: взрыв — и болото горит
            CreateFuelBarrel(d, "SwampBarrel_1", new Vector3(36f, 0f, 143f), m.Barrel, m.Explosion, m.Hazard);
            CreateFuelBarrel(d, "SwampBarrel_2", new Vector3(64f, 0f, 150f), m.Barrel, m.Explosion, m.Hazard);
            CreateFuelBarrel(d, "SwampBarrel_3", new Vector3(78f, 0f, 152f), m.Barrel, m.Explosion, m.Hazard);
            // Насос и трубы
            CreateBox("Pump", new Vector3(96f, 1f, 130f), new Vector3(3f, 2f, 3f), m.Steel, d);
            CreateGroundPipe(d, "Pipe_1", new Vector3(80f, 0f, 130f), 26f, m.Steel);
            JunkCrate(d, ctx, crates, new Vector3(97f, 0f, 135f));
            JunkCrate(d, ctx, crates, new Vector3(18f, 0f, 128f));
            JunkCrate(d, ctx, crates, new Vector3(60f, 0f, 172f));
        }

        // ---------- Тайник за воротами (северо-восток, x 60…102, z 186…222) ----------

        private static void BuildJunkStash(Transform environment, EnvContext ctx, JunkMaterials m, List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "Stash");
            BuildStashCompound(d, ctx, keySpots, new StashSpec
            {
                X0 = StashGateX, X1 = JunkHalfWidth - 3f, Z0 = 186f, Z1 = JunkHalfLength - 3f, GateZ = StashGateZ,
                Wall = m.Concrete, Door = m.Steel, Gold = m.Key, Barrel = m.Barrel, Explosion = m.Explosion, Hazard = m.Hazard,
                LootName = "LT_Junkyard_Stash",
                Crates = new[] { new Vector3(85f, 0f, 212f), new Vector3(92f, 0f, 196f), new Vector3(72f, 0f, 216f) },
                Barrels = new[] { new Vector3(66f, 0f, 190f), new Vector3(57.5f, 0f, 201f) }, // вторая — у ворот снаружи
            });
        }

        private static void BuildBruteArena(Transform environment, Material fence)
        {
            var arena = new GameObject("BruteArena").transform;
            arena.SetParent(environment, false);

            // Забор арены: южная стена с воротами по центру (x от -5 до 5) + боковые стены до северного забора
            float z0 = ArenaSouthZ, hw = ArenaHalfWidth;
            float sideLen = JunkHalfLength - z0;
            float southPart = hw - 5.5f;
            CreateBox("ArenaFence_SW", new Vector3(-(5.5f + southPart * 0.5f), 1.5f, z0), new Vector3(southPart, 3f, 0.6f), fence, arena);
            CreateBox("ArenaFence_SE", new Vector3(5.5f + southPart * 0.5f, 1.5f, z0), new Vector3(southPart, 3f, 0.6f), fence, arena);
            CreateBox("ArenaFence_W", new Vector3(-hw, 1.5f, z0 + sideLen * 0.5f), new Vector3(0.6f, 3f, sideLen), fence, arena);
            CreateBox("ArenaFence_E", new Vector3(hw, 1.5f, z0 + sideLen * 0.5f), new Vector3(0.6f, 3f, sideLen), fence, arena);
            CreateBox("ArenaGate_L", new Vector3(-5.3f, 1.75f, z0), new Vector3(0.5f, 3.5f, 0.8f), fence, arena);
            CreateBox("ArenaGate_R", new Vector3(5.3f, 1.75f, z0), new Vector3(0.5f, 3.5f, 0.8f), fence, arena);

            // Внутри — укрытия от обломков
            CreateJunkyardCar(arena, new Vector3(-22f, 0f, 195f), 25f, false, 100);
            CreateJunkyardCar(arena, new Vector3(24f, 0f, 198f), -15f, false, 101);
            CreateJunkyardCar(arena, new Vector3(-12f, 0f, 216f), 70f, true, 102);
            CreateJunkyardCar(arena, new Vector3(18f, 0f, 218f), -60f, false, 103);
            CreateJunkyardCar(arena, new Vector3(-30f, 0f, 210f), 10f, false, 104);
            CreateJunkyardCar(arena, new Vector3(31f, 0f, 211f), -30f, true, 105);
            CreateTirePile(arena, "ArenaTires_1", new Vector3(-6f, 0f, 208f));
            CreateTirePile(arena, "ArenaTires_2", new Vector3(8f, 0f, 192f));
            CreateTirePile(arena, "ArenaTires_3", new Vector3(-26f, 0f, 188f), 37);
            CreateTirePile(arena, "ArenaTires_4", new Vector3(27f, 0f, 190f));
            CreateTirePile(arena, "ArenaTires_5", new Vector3(0f, 0f, 220f), 37);
        }

        private static readonly string[] SedanFinishes = { "Ash", "Lagoon", "Oxide", "Ochre", "Moss" };
        private static readonly string[] StackFinishes = { "Stack", "StackSea", "StackGold" };

        private static void CreateJunkyardCar(Transform parent, Vector3 position, float angle, bool stacked, int index)
        {
            var car = new GameObject("Car_" + index).transform;
            car.SetParent(parent, false);
            car.localPosition = position;
            car.localRotation = Quaternion.Euler(0f, 90f + angle, 0f);
            FitJunkyardCar(car, stacked, index);
        }

        private static void FitJunkyardCar(Transform car, bool stacked, int index)
        {
            // Отдельное зерно сохраняет расстановку и добычу в остальных районах.
            int seed = index * 7919 + Mathf.RoundToInt(car.localPosition.x * 100f)
                + 31 * Mathf.RoundToInt(car.localPosition.z * 100f);
            var rng = new System.Random(seed);
            string[] finishes = stacked ? StackFinishes : SedanFinishes;
            string path = "Assets/_Project/Art/Models/Props/SalvageCars/" + finishes[rng.Next(finishes.Length)] + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new System.InvalidOperationException("Missing car prefab: " + path);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, car);
            if (rng.Next(2) == 1)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var body = car.gameObject.AddComponent<BoxCollider>();
            body.size = stacked ? new Vector3(2.02f, 2.55f, 4.86f) : new Vector3(1.91f, 1.42f, 4.24f);
            body.center = Vector3.up * (body.size.y * 0.5f);
        }

        private static void CreateCar(Transform parent, Vector3 position, float angle, Material material, bool stacked, int index)
        {
            var car = new GameObject("Car_" + index).transform;
            car.SetParent(parent, false);
            car.localPosition = position;
            car.localRotation = Quaternion.Euler(0f, 90f + angle, 0f);

            GameObject body = CreateBox("Body", new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.2f, 4.2f), material, car);
            body.isStatic = true;
            GameObject cabin = CreateBox("Cabin", new Vector3(0f, 1.45f, -0.3f), new Vector3(1.8f, 0.7f, 2f), material, car);
            Object.DestroyImmediate(cabin.GetComponent<Collider>());

            if (stacked)
            {
                // Вторая машина сверху, слегка повёрнута
                GameObject top = CreateBox("Stacked", new Vector3(0.2f, 1.8f, 0.1f), new Vector3(2f, 1.2f, 4.2f), material, car);
                top.transform.localRotation = Quaternion.Euler(0f, 12f, 4f);
                Object.DestroyImmediate(top.GetComponent<Collider>());
            }
        }

        private static void CreateTirePile(Transform parent, string name, Vector3 position, int yaw = 0)
        {
            var pile = new GameObject(name).transform;
            pile.SetParent(parent, false);
            pile.localPosition = position;
            BuildTireStack(pile, yaw);
        }

        private static void BuildTireStack(Transform pile, int yaw)
        {
            const string folder = "Assets/_Project/Art/Models/Props/Common/";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "Tire.fbx");
            var rubber = AssetDatabase.LoadAssetAtPath<Material>(folder + "M_Tire.mat");
            if (!mesh || !rubber)
                throw new System.InvalidOperationException("Missing Tire.fbx or M_Tire.mat in " + folder);

            // Три покрышки Ø84 × 24 см, один общий коллайдер для движения и NavMesh.
            var obstacle = pile.gameObject.AddComponent<BoxCollider>();
            obstacle.center = new Vector3(0.036f, 0.36f, 0.012f);
            obstacle.size = new Vector3(0.948f, 0.72f, 0.864f);
            for (int i = 0; i < 3; i++)
            {
                var tire = new GameObject("Tire_" + (i + 1), typeof(MeshFilter), typeof(MeshRenderer));
                tire.transform.SetParent(pile, false);
                tire.transform.localPosition = new Vector3(i == 1 ? 0.09f : i == 2 ? -0.018f : 0f,
                    0.12f + i * 0.24f, i == 2 ? 0.024f : 0f);
                tire.transform.localRotation = Quaternion.Euler(0f, yaw + 71f * i, 0f);
                tire.transform.localScale = Vector3.one * 0.6f;
                tire.GetComponent<MeshFilter>().sharedMesh = mesh;
                tire.GetComponent<MeshRenderer>().sharedMaterial = rubber;
                tire.isStatic = true;
            }
        }

        private static void CreateLootCrate(string name, Vector3 position, Material material, LootTable loot,
            ItemPickup pickupPrefab, Transform parent)
        {
            GameObject crate = CreateBox(name, position, Vector3.one, material, parent);
            crate.isStatic = false; // цвет меняется после обыска
            var container = crate.AddComponent<LootContainer>();
            var so = new SerializedObject(container);
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Бугай ----------

        private static ZombieData GetOrCreateBossBruteData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossBruteDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_brute";
            data.devName = "Бугай (босс)";
            data.nameKey = "enemy.boss_brute.name";
            data.maxHealth = 1500f; // баланс 17.12
            data.aimPriority = 1.5f;
            data.armor = 0.15f;              // толстая шкура: бронебойные чуть лучше
            data.explosiveMultiplier = 0.5f; // взрывы держит
            data.legshotBonus = 1.8f;        // слабые колени
            data.wanderSpeed = 1.2f;
            data.investigateSpeed = 1.8f;
            data.chaseSpeed = 2.1f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 2.8f;
            data.attackDamage = 25f;
            data.attackCooldown = 1.6f;
            data.dropChance = 1f;
            data.xpReward = 300;
            data.spawnWeight = 0f;
            data.scale = 2.2f;
            data.bodyColor = new Color(0.40f, 0.46f, 0.34f);
            data.armColor = new Color(0.28f, 0.32f, 0.24f);

            AssetDatabase.CreateAsset(data, BossBruteDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossBrute(BossContext ctx)
        {
            ZombieData data = GetOrCreateBossBruteData();
            LootTable loot = SaveLootTable("LT_Boss_Brute", 3, 4, ctx.Items,
                ("metal", 4, 8, 1f), ("parts", 2, 5, 1f), ("ammo_rifle", 10, 20, 0.7f),
                ("ammo_shotgun", 8, 16, 0.7f), ("ammo_rifle_ap", 8, 15, 0.6f), ("ammo_pistol_ap", 12, 24, 0.6f),
                ("medkit", 1, 1, 0.5f), ("grenade", 1, 2, 0.4f),
                ("rifle_fragment", 1, 2, 0.4f), ("assault_rifle_fragment", 1, 2, 0.4f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Brute", data.bodyColor);
            Material armMat = GetOrCreateMaterial("Boss_Brute_Arms", data.armColor);
            Material strapMat = GetOrCreateMaterial("Boss_Brute_Straps", new Color(0.25f, 0.20f, 0.15f));
            Material debrisMat = GetOrCreateMaterial("Boss_Debris", new Color(0.45f, 0.28f, 0.18f));
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Brute");
            boss.transform.position = new Vector3(0f, s, BruteSpawnZ);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // смотрит на вход
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.55f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(1.25f, 1f, 1.1f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Огромные руки до земли + ремни/цепи
            GameObject armL = CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.85f, -0.1f, 0.15f) * s,
                new Vector3(0.38f, 1.3f, 0.38f) * s, armMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.85f, -0.1f, 0.15f) * s,
                new Vector3(0.38f, 1.3f, 0.38f) * s, armMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            CreateVisualPart("Strap", boss.transform, new Vector3(0f, 0.35f, 0f) * s,
                new Vector3(1.3f, 0.18f, 1.15f) * s, strapMat);

            var health = boss.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.5f * s;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 200f;
            agent.acceleration = 8f;
            agent.stoppingDistance = data.attackRange * 0.8f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var brute = boss.AddComponent<BossBrute>();
            var so = new SerializedObject(brute);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "junkyard"; // = Data/Locations/L_Junkyard.asset
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = ctx.Items.GetById("radio_power_unit");
            so.FindProperty("radioPartChance").floatValue = 0.5f;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("debrisMaterial").objectReferenceValue = debrisMat;
            so.FindProperty("debrisModel").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(JunkMachFolder + "BruteScrap.prefab");
            so.ApplyModifiedPropertiesWithoutUndo();

            return brute;
        }

        /// <summary>Полоска здоровья босса сверху по центру (на отдельном Canvas поверх HUD).</summary>
        private static void BuildBossBar(BossBase boss)
        {
            GameObject canvasGo = CreateCanvas("BossHUD", 11);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("BossBar", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 1f);
            rootRect.anchorMax = new Vector2(0.5f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.anchoredPosition = new Vector2(0f, -30f);
            rootRect.sizeDelta = new Vector2(900f, 90f);

            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(root.transform, false);
            var nameRect = nameGo.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0.5f, 1f);
            nameRect.anchoredPosition = Vector2.zero;
            nameRect.sizeDelta = new Vector2(0f, 44f);
            var nameText = nameGo.GetComponent<Text>();
            nameText.font = font;
            nameText.fontSize = 34;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.MiddleCenter;
            nameText.color = Color.white;
            nameText.raycastTarget = false;
            var outline = nameGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(root.transform, false);
            var bgRect = bg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0f);
            bgRect.anchorMax = new Vector2(1f, 0f);
            bgRect.pivot = new Vector2(0.5f, 0f);
            bgRect.anchoredPosition = Vector2.zero;
            bgRect.sizeDelta = new Vector2(0f, 36f);
            var bgImage = bg.GetComponent<Image>();
            bgImage.sprite = sprite;
            bgImage.type = Image.Type.Sliced;
            bgImage.color = new Color(0f, 0f, 0f, 0.65f);
            bgImage.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bg.transform, false);
            var fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(4f, 4f);
            fillRect.offsetMax = new Vector2(-4f, -4f);
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = sprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;

            // Компонент — на Canvas (всегда активен), прячет/показывает BossBar
            var bar = canvasGo.AddComponent<BossHealthBar>();
            var so = new SerializedObject(bar);
            so.FindProperty("boss").objectReferenceValue = boss;
            so.FindProperty("root").objectReferenceValue = root;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.FindProperty("nameText").objectReferenceValue = nameText;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
