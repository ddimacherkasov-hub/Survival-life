using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 4 — Нефтебаза, босс Пироман (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12).
    /// С юга на север: въезд и наливная эстакада (старт) → ж/д ветка (составы, вагоны-цистерны рвутся цепочкой) →
    /// административный корпус с узлом задвижек / двор / пожарное депо → резервуарный парк (12 цистерн в обваловке:
    /// стреляешь поверх, зомби не перелезают; лоток с вентилем вдоль главного проезда) → горящий участок с факелом /
    /// трубопроводные эстакады (лоток с вентилем) / шламовые пруды (горят) → насосная станция (арена Пиромана, нефтяные
    /// лужи — он их поджигает) / бункер-тайник за стеной огня (гаснет, если перекрыть задвижку в узле на юго-западе).
    /// Зомби по зонам (у задвижки — бронированная охрана), 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Oil Depot Scene (Пироман).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string OilDepotScenePath = "Assets/_Project/Scenes/Raid_OilDepot.unity";
        private const string BossPyroDataPath = ZombieDataFolder + "/Z_BossPyro.asset";
        private const float OilHalfWidth = 105f;   // карта 210 × 450 м
        private const float OilHalfLength = 225f;
        private static Vector3 OilArenaCenter => new Vector3(-30f, 0f, 172f);

        [MenuItem("Survival Life/Create Oil Depot Scene (Пироман)")]
        public static void CreateOilDepotScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = OilDepotScenePath,
                Title = "Raid_OilDepot",
                LocationId = "oil_depot",
                BuildEnvironment = BuildOilDepotEnvironment,
                // Веса — как в ассете (он главный; Tools/balance_model.py: ~42 ящика, ~100 убийств → покрытие ~72%)
                CrateLoot = items => SaveLootTable("LT_OilDepot", 2, 3, items,
                    ("fuel", 1, 3, 0.9f), ("molotov", 1, 1, 0.3f), ("ammo_rifle_inc", 4, 10, 0.18f),
                    ("ammo_shotgun_inc", 3, 8, 0.12f), ("metal", 1, 3, 0.5f), ("parts", 1, 2, 0.4f),
                    ("ammo_pistol", 6, 12, 0.3f), ("ammo_rifle", 4, 10, 0.25f), ("ammo_shotgun", 3, 8, 0.15f),
                    ("acid_grenade", 1, 1, 0.1f), ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.06f),
                    ("rifle_fragment", 1, 1, 0.03f), ("assault_rifle_fragment", 1, 1, 0.03f), ("ammo_rifle_ap", 4, 10, 0.1f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-90f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(99f, 0f, -150f),  // восток, вдоль ж/д ветки
                    new Vector3(-99f, 0f, -20f),  // запад, край резервуарного парка
                    new Vector3(99f, 0f, 80f),    // восток, за шламовыми прудами
                    new Vector3(-92f, 0f, 214f),  // северо-запад, за насосной (арена)
                },
                // Только для засады рейдеров: зомби живут по зонам
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -195f), new Vector3(60f, 0f, -190f), new Vector3(0f, 0f, -110f),
                    new Vector3(-50f, 0f, -40f), new Vector3(52f, 0f, -36f), new Vector3(0f, 0f, 0f),
                    new Vector3(-52f, 0f, 30f), new Vector3(52f, 0f, 30f), new Vector3(0f, 0f, 100f),
                    new Vector3(60f, 0f, 120f), new Vector3(-80f, 0f, 130f), new Vector3(20f, 0f, 200f),
                },
                Zones = new[]
                {
                    OilZone("Entrance", new Vector3(0f, 0f, -200f), new Vector2(200f, 44f), 6, 2, 3),
                    OilZone("Railway", new Vector3(0f, 0f, -150f), new Vector2(200f, 44f), 14, 2, 4),
                    OilZone("Admin", new Vector3(-48f, 0f, -97f), new Vector2(56f, 46f), 8, 2, 4),
                    OilZone("ValveYard", new Vector3(-89f, 0f, -97f), new Vector2(22f, 46f), 6, 2, 3, "armored"),
                    OilZone("Yard", new Vector3(0f, 0f, -97f), new Vector2(36f, 46f), 4, 2, 3),
                    OilZone("FireStation", new Vector3(60f, 0f, -97f), new Vector2(78f, 46f), 8, 2, 4),
                    OilZone("TankFarmSouth", new Vector3(0f, 0f, -42f), new Vector2(200f, 46f), 14, 2, 4),
                    OilZone("TankFarmNorth", new Vector3(0f, 0f, 14f), new Vector2(200f, 50f), 14, 2, 4),
                    OilZone("Burning", new Vector3(-62f, 0f, 80f), new Vector2(76f, 64f), 8, 2, 3, "charred"),
                    OilZone("PipeRacks", new Vector3(0f, 0f, 80f), new Vector2(40f, 64f), 6, 2, 3),
                    OilZone("Sludge", new Vector3(62f, 0f, 80f), new Vector2(76f, 64f), 10, 2, 4),
                    OilZone("ArenaWest", new Vector3(-88f, 0f, 172f), new Vector2(30f, 90f), 6, 2, 3),
                    OilZone("BunkerYard", new Vector3(28f, 0f, 175f), new Vector2(26f, 90f), 6, 2, 3, "armored", "walker"),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "charred", "armored" },
                NavMeshSize = new Vector3(OilHalfWidth * 2f + 4f, 12f, OilHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossPyro,
            });
        }

        private static ZombieZoneSpawner.Zone OilZone(string name, Vector3 center, Vector2 size, int population,
            int groupMin, int groupMax, params string[] only)
        {
            ZombieZoneSpawner.Zone zone = JunkZone(name, center, size, population, groupMin, groupMax);
            zone.only = only;
            return zone;
        }

        /// <summary>Материалы Нефтебазы.</summary>
        private class OilMaterials
        {
            public Material Ground, Fence, Tank, Band, Dike, Pipe, Barrel, Acid, Building, Cab, Explosion, Hazard, Rail,
                Wagon, TankCar, Boxcar, Roof, Red, Office, Wood, Steel, Concrete, Flame, FlameCore, Gold, Valve, Trough,
                Scorch, Sludge;
        }

        private static void BuildOilDepotEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            var m = new OilMaterials
            {
                Ground = GetOrCreateMaterial("Oil_Ground", new Color(0.33f, 0.31f, 0.28f)),
                Fence = GetOrCreateMaterial("Oil_Fence", new Color(0.40f, 0.40f, 0.42f)),
                Tank = GetOrCreateMaterial("Oil_Tank", new Color(0.78f, 0.78f, 0.74f)),
                Band = GetOrCreateMaterial("Oil_TankBand", new Color(0.75f, 0.35f, 0.12f)),
                Dike = GetOrCreateMaterial("Oil_Dike", new Color(0.50f, 0.47f, 0.42f)),
                Pipe = GetOrCreateMaterial("Oil_Pipe", new Color(0.62f, 0.55f, 0.22f)),
                Barrel = GetOrCreateMaterial("Oil_Barrel", new Color(0.75f, 0.15f, 0.10f)),
                Acid = GetOrCreateMaterial("Oil_AcidTank", new Color(0.35f, 0.75f, 0.25f)),
                Building = GetOrCreateMaterial("Oil_Building", new Color(0.55f, 0.52f, 0.48f)),
                Cab = GetOrCreateMaterial("Oil_TruckCab", new Color(0.20f, 0.35f, 0.55f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Rail = GetOrCreateMaterial("Oil_Rail", new Color(0.30f, 0.28f, 0.26f)),
                Wagon = GetOrCreateMaterial("Oil_WagonFrame", new Color(0.18f, 0.17f, 0.16f)),
                TankCar = GetOrCreateMaterial("Oil_TankCar", new Color(0.12f, 0.12f, 0.12f)),
                Boxcar = GetOrCreateMaterial("Oil_Boxcar", new Color(0.48f, 0.26f, 0.18f)),
                Roof = GetOrCreateMaterial("Oil_Roof", new Color(0.45f, 0.47f, 0.50f)),
                Red = GetOrCreateMaterial("Oil_FireTruck", new Color(0.78f, 0.14f, 0.10f)),
                Office = GetOrCreateMaterial("Oil_Office", new Color(0.66f, 0.62f, 0.54f)),
                Wood = GetOrCreateMaterial("Junk_Wood", new Color(0.45f, 0.32f, 0.20f)),
                Steel = GetOrCreateMaterial("Meat_Steel", new Color(0.45f, 0.48f, 0.52f)),
                Concrete = GetOrCreateMaterial("Junk_Concrete", new Color(0.52f, 0.52f, 0.50f)),
                Flame = GetOrCreateUnlitMaterial("Oil_FlareFlame", new Color(1f, 0.5f, 0.1f)),
                FlameCore = GetOrCreateUnlitMaterial("Oil_FlareCore", new Color(1f, 0.85f, 0.35f)),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Valve = GetOrCreateMaterial("Oil_Valve", new Color(0.75f, 0.12f, 0.10f)),
                Trough = GetOrCreateMaterial("Oil_Trough", new Color(0.22f, 0.21f, 0.20f)),
                Scorch = GetOrCreateMaterial("Oil_Scorched", new Color(0.16f, 0.14f, 0.13f)),
                Sludge = GetOrCreateMaterial("Oil_SludgeRim", new Color(0.36f, 0.34f, 0.30f)),
            };

            var rng = new System.Random(4242); // одинаковая карта у обоих

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(OilHalfWidth * 0.2f, 1f, OilHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = m.Ground;
            groundGo.isStatic = true;

            float w = OilHalfWidth, l = OilHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.5f, l), new Vector3(w * 2f + 1f, 3f, 1f), m.Fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.5f, -l), new Vector3(w * 2f + 1f, 3f, 1f), m.Fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), m.Fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), m.Fence, environment);

            var crates = new Counter();
            BuildOilEntrance(environment, ctx, m, rng, crates);
            BuildOilRailway(environment, ctx, m, rng, crates);
            BuildOilAdmin(environment, ctx, m, rng, crates);
            BuildOilFireStation(environment, ctx, m, crates);
            BuildOilTankFarm(environment, ctx, m, rng, crates);
            BuildOilBurning(environment, ctx, m, rng, crates);
            BuildOilPipeRacks(environment, ctx, m, crates);
            BuildOilSludge(environment, ctx, m, rng, crates);
            BuildPumpStation(environment, ctx, m, crates);
            (StashGate bunker, GameObject[] fires) = BuildOilBunker(environment, ctx, m);
            BuildOilValveYard(environment, ctx, m, crates, bunker, fires);

            // Перегородки между полосами районов
            var dividers = new GameObject("Dividers").transform;
            dividers.SetParent(environment, false);
            CreateWallAlongX(dividers, "Divider_Rail", -176f, -w, w, new[] { (-60f, 8f), (0f, 10f), (60f, 8f) }, m.Fence, 2.5f);
            CreateWallAlongX(dividers, "Divider_Admin", -126f, -w, w,
                new[] { (-89f, 6f), (-30f, 6f), (0f, 10f), (40f, 6f), (90f, 6f) }, m.Fence, 2.5f);
            CreateWallAlongX(dividers, "Divider_Farm", -70f, -w, w,
                new[] { (-89f, 6f), (-52f, 6f), (0f, 10f), (52f, 6f), (95f, 6f) }, m.Fence, 2.5f);
            CreateWallAlongX(dividers, "Divider_North", 46f, -w, w,
                new[] { (-95f, 6f), (-52f, 6f), (0f, 10f), (52f, 6f), (95f, 6f) }, m.Fence, 2.5f);
            CreateWallAlongX(dividers, "Divider_Top", 116f, -w, w,
                new[] { (-88f, 8f), (-30f, 8f), (0f, 8f), (28f, 8f), (80f, 6f) }, m.Fence, 2.5f);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("acid_grenade", 6, new Vector3(-3f, 0.35f, -212f)),
                ("rifle", 1, new Vector3(-4.5f, 0.35f, -212f)),
                ("ammo_rifle_ap", 40, new Vector3(-6f, 0.35f, -212f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -212f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -212f)),
                ("molotov", 3, new Vector3(6f, 0.35f, -212f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            DressOilDepot(environment); // модели, земля, свет (OilDepotModels.cs); кубики остаются коллайдерами
            Debug.Log("[Survival Life] Нефтебаза: ящиков " + crates.Value + ".");
        }

        // ---------- Въезд и наливная эстакада (старт, z −225…−176) ----------

        private static void BuildOilEntrance(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Loading");
            CreateRoomWalls(Child(d, "GuardBooth", new Vector3(14f, 0f, -186f)), 4f, 4f, 2.8f, 2, 1.6f, m.Office);
            JunkCrate(d, ctx, crates, new Vector3(14f, 0f, -186f));
            GameObject barrier = CreateBox("Barrier", new Vector3(5f, 1f, -180f), new Vector3(8f, 0.15f, 0.15f), m.Band, d);
            Object.DestroyImmediate(barrier.GetComponent<Collider>());
            CreateBox("Weighbridge", new Vector3(-30f, 0.1f, -200f), new Vector3(4f, 0.2f, 14f), m.Steel, d);

            // Наливная эстакада: навес на столбах, под ним бензовозы у стояков
            var rack = Child(d, "LoadingRack", new Vector3(52f, 0f, -200f));
            for (int i = 0; i < 5; i++)
            {
                float x = -24f + i * 12f;
                CreateBox("Post_S_" + i, new Vector3(x, 2.5f, -8f), new Vector3(0.6f, 5f, 0.6f), m.Steel, rack);
                CreateBox("Post_N_" + i, new Vector3(x, 2.5f, 8f), new Vector3(0.6f, 5f, 0.6f), m.Steel, rack);
                CreateBox("Riser_" + i, new Vector3(x, 1.6f, 0f), new Vector3(0.5f, 3.2f, 0.5f), m.Pipe, rack);
            }
            GameObject roof = CreateBox("Roof", new Vector3(0f, 5.2f, 0f), new Vector3(52f, 0.3f, 18f), m.Roof, rack);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            CreateFuelTanker(rack, "Tanker_1", new Vector3(-18f, 0f, -3.5f), 0f, m.Tank, m.Cab);
            CreateFuelTanker(rack, "Tanker_2", new Vector3(6f, 0f, 3.5f), 180f, m.Tank, m.Cab);
            CreateFuelTanker(d, "Tanker_3", new Vector3(-55f, 0f, -196f), 75f, m.Tank, m.Cab);
            ClusterBarrels(d, new Vector3(-70f, 0f, -186f), 3, m);
            ClusterBarrels(d, new Vector3(84f, 0f, -184f), 3, m);
            JunkCrate(d, ctx, crates, new Vector3(-20f, 0f, -210f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, -186f));
            JunkCrate(d, ctx, crates, new Vector3(-80f, 0f, -205f));
            JunkCrate(d, ctx, crates, new Vector3(90f, 0f, -214f));
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static void ClusterBarrels(Transform parent, Vector3 center, int count, OilMaterials m)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3((i % 2) * 0.9f, 0f, (i / 2) * 0.9f);
                CreateFuelBarrel(parent, "Barrel", center + offset, m.Barrel, m.Explosion, m.Hazard);
            }
        }

        // ---------- Ж/д ветка (z −174…−128): составы, вагоны-цистерны рвутся цепочкой ----------

        private static void BuildOilRailway(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Railway");
            int wagonIndex = 0;
            foreach (float z in new[] { -164f, -150f, -136f })
            {
                // Рельсы на всю ширину
                foreach (float dz in new[] { -0.75f, 0.75f })
                {
                    GameObject rail = CreateBox("Rail", new Vector3(0f, 0.08f, z + dz), new Vector3(RailLength(), 0.16f, 0.15f), m.Rail, d);
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                }
                // Два состава с проездом посередине и случайным разрывом
                foreach (float side in new[] { -1f, 1f })
                {
                    int gapAt = rng.Next(2, 6);
                    for (int i = 0; i < 7; i++)
                    {
                        if (i == gapAt)
                        {
                            continue; // расцеплено — можно пройти
                        }
                        float x = side * (14f + i * 11.5f + 5f);
                        if (Mathf.Abs(x) > OilHalfWidth - 7f)
                        {
                            continue;
                        }
                        var pos = new Vector3(x, 0f, z);
                        double roll = rng.NextDouble();
                        if (roll < 0.5)
                        {
                            CreateTankWagon(d, "TankWagon_" + (++wagonIndex), pos, m);
                        }
                        else if (roll < 0.75)
                        {
                            CreateBox("Boxcar_" + (++wagonIndex), pos + Vector3.up * 1.8f, new Vector3(10f, 3.2f, 2.8f), m.Boxcar, d);
                        }
                        else
                        {
                            // Открытый вагон: дверь сбоку, внутри ящик
                            var car = Child(d, "OpenBoxcar_" + (++wagonIndex), pos + Vector3.up * 0.2f);
                            CreateRoomWalls(car, 10f, 2.8f, 3f, rng.NextDouble() < 0.5 ? 0 : 1, 2.2f, m.Boxcar);
                            if (rng.NextDouble() < 0.6)
                            {
                                JunkCrate(car, ctx, crates, new Vector3(2.5f, -0.2f, 0f));
                            }
                        }
                    }
                }
            }
            JunkCrate(d, ctx, crates, new Vector3(-6f, 0f, -157f));
            JunkCrate(d, ctx, crates, new Vector3(8f, 0f, -143f));
        }

        private static float RailLength() => OilHalfWidth * 2f;

        /// <summary>
        /// Вагон-цистерна: рама и тележки (вид) + цистерна — взрывается, как бочка, но мощнее (радиус 7.5 м:
        /// достаёт соседнюю цистерну, состав рвётся цепочкой). Коллайдер — от земли, чтобы пули попадали.
        /// </summary>
        private static void CreateTankWagon(Transform parent, string name, Vector3 position, OilMaterials m)
        {
            var wagon = Child(parent, name, position);
            GameObject frame = CreateBox("Frame", new Vector3(0f, 1f, 0f), new Vector3(10.4f, 0.4f, 2.6f), m.Wagon, wagon);
            Object.DestroyImmediate(frame.GetComponent<Collider>());
            foreach (float x in new[] { -3.6f, 3.6f })
            {
                GameObject bogie = CreateBox("Bogie", new Vector3(x, 0.45f, 0f), new Vector3(2.2f, 0.7f, 2.2f), m.Wagon, wagon);
                Object.DestroyImmediate(bogie.GetComponent<Collider>());
            }

            var tank = new GameObject("TankCar");
            tank.transform.SetParent(wagon, false);
            var box = tank.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.85f, 0f);
            box.size = new Vector3(10f, 3.7f, 2.6f);
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "Shell";
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.transform.SetParent(tank.transform, false);
            shell.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            shell.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            shell.transform.localScale = new Vector3(2.5f, 4.8f, 2.5f);
            shell.GetComponent<Renderer>().sharedMaterial = m.TankCar;
            GameObject stripe = CreateBox("HazardStripe", new Vector3(0f, 2.45f, 0f), new Vector3(1.2f, 2.55f, 2.55f), m.Band, tank.transform);
            Object.DestroyImmediate(stripe.GetComponent<Collider>());

            var health = tank.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 30f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(tank.AddComponent<ExplosiveBarrel>());
            so.FindProperty("radius").floatValue = 7.5f;
            so.FindProperty("damage").floatValue = 130f;
            so.FindProperty("noiseRadius").floatValue = 35f;
            so.FindProperty("fireRadius").floatValue = 4.5f;
            so.FindProperty("fireDuration").floatValue = 10f;
            so.FindProperty("explosionMaterial").objectReferenceValue = m.Explosion;
            so.FindProperty("hazardMaterial").objectReferenceValue = m.Hazard;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Административный корпус и лаборатория (запад, z −122…−74) ----------

        private static void BuildOilAdmin(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Admin");
            const float x0 = -76f, x1 = -22f, z0 = -120f, z1 = -76f, corridorZ = -98f, h = 3.6f;
            CreateWallAlongX(d, "Adm_S", z0, x0, x1, new[] { (-50f, 3f) }, m.Office, h);
            CreateWallAlongX(d, "Adm_N", z1, x0, x1, new[] { (-40f, 3f) }, m.Office, h);
            CreateWallAlongZ(d, "Adm_W", x0, z0, z1, new[] { (corridorZ, 3f) }, m.Office, h);
            CreateWallAlongZ(d, "Adm_E", x1, z0, z1, new[] { (corridorZ, 3f) }, m.Office, h);
            int room = 0;
            for (float x = x0 + 0.5f; x < x1 - 2f; x += 13.5f)
            {
                float width = Mathf.Min(13.3f, x1 - 0.5f - x);
                float cx = x + width * 0.5f;
                foreach (bool south in new[] { true, false })
                {
                    float zMin = south ? z0 + 0.4f : corridorZ + 2f;
                    float zMax = south ? corridorZ - 2f : z1 - 0.4f;
                    var r = Child(d, "Office_" + (++room), new Vector3(cx, 0f, (zMin + zMax) * 0.5f));
                    float depth = zMax - zMin;
                    CreateRoomWalls(r, width, depth, h - 0.3f, south ? 1 : 0, 2.4f, m.Office);
                    float back = (south ? -1f : 1f) * (depth * 0.5f - 1.5f);
                    CreateBox("Desk", new Vector3(-2f, 0.4f, back), new Vector3(3f, 0.8f, 1.2f), m.Wood, r);
                    CreateBox("Cabinet", new Vector3(width * 0.5f - 0.8f, 1f, 0f), new Vector3(0.9f, 2f, 3f), m.Steel, r);
                    if (rng.NextDouble() < 0.55)
                    {
                        JunkCrate(r, ctx, crates, new Vector3(1.5f, 0f, back * 0.3f));
                    }
                }
            }
            // Двор посередине: стоянка, бочки
            Transform yard = JunkDistrict(environment, "Yard");
            CreateCar(yard, new Vector3(-8f, 0f, -110f), 10f, m.Cab, false, 600);
            CreateCar(yard, new Vector3(9f, 0f, -88f), -15f, m.Red, false, 601);
            ClusterBarrels(yard, new Vector3(-12f, 0f, -84f), 3, m);
            JunkCrate(yard, ctx, crates, new Vector3(12f, 0f, -114f));
        }

        // ---------- Узел задвижек магистрали (юго-запад, x −100…−78): задвижка гасит огонь у бункера ----------

        private static void BuildOilValveYard(Transform environment, EnvContext ctx, OilMaterials m, Counter crates,
            StashGate bunker, GameObject[] bunkerFires)
        {
            Transform d = JunkDistrict(environment, "ValveYard");
            const float x0 = -100f, x1 = -79f, z0 = -122f, z1 = -76f;
            CreateWallAlongX(d, "VY_S", z0, x0, x1, new (float, float)[0], m.Fence, 2.2f);
            CreateWallAlongX(d, "VY_N", z1, x0, x1, new[] { (-89f, 4f) }, m.Fence, 2.2f);
            CreateWallAlongZ(d, "VY_E", x1, z0, z1, new[] { (-110f, 4f) }, m.Fence, 2.2f);
            // Манифольд: трубы из земли и большая задвижка
            for (int i = 0; i < 3; i++)
            {
                CreateBox("Manifold_" + i, new Vector3(-92f, 0.7f, -112f + i * 9f), new Vector3(10f, 1.4f, 1.2f), m.Pipe, d);
            }
            var valve = Child(d, "MainValve", new Vector3(-88f, 0f, -96f));
            CreateBox("Body", new Vector3(0f, 0.9f, 0f), new Vector3(1.6f, 1.8f, 1.6f), m.Pipe, valve);
            Transform wheel = CreateValveWheel(valve, new Vector3(0f, 2.2f, 0f), 1.4f, m.Valve);
            valve.gameObject.AddComponent<FuelValve>().SetupStashInEditor(wheel, bunker, bunkerFires);
            JunkCrate(d, ctx, crates, new Vector3(-96f, 0f, -82f));
            JunkCrate(d, ctx, crates, new Vector3(-84f, 0f, -118f));

            // Магистральная труба от задвижки к бункеру (на опорах): «иди по трубе»
            var line = Child(environment, "MainPipeline", Vector3.zero);
            const float pipeY = 3.2f, edgeX = -101.5f, northZ = 212f;
            GameObject alongZ = CreateBox("Pipe_Z", new Vector3(edgeX, pipeY, (-96f + northZ) * 0.5f),
                new Vector3(0.9f, 0.9f, northZ + 96f), m.Pipe, line);
            Object.DestroyImmediate(alongZ.GetComponent<Collider>());
            GameObject alongX = CreateBox("Pipe_X", new Vector3((edgeX + 60f) * 0.5f, pipeY, northZ),
                new Vector3(60f - edgeX, 0.9f, 0.9f), m.Pipe, line);
            Object.DestroyImmediate(alongX.GetComponent<Collider>());
            for (float z = -90f; z < northZ; z += 14f)
            {
                CreateBox("Support", new Vector3(edgeX, pipeY * 0.5f, z), new Vector3(0.4f, pipeY, 0.4f), m.Steel, line);
            }
            for (float x = edgeX + 14f; x < 60f; x += 14f)
            {
                CreateBox("Support", new Vector3(x, pipeY * 0.5f, northZ), new Vector3(0.4f, pipeY, 0.4f), m.Steel, line);
            }
        }

        private static Transform CreateValveWheel(Transform parent, Vector3 position, float size, Material material)
        {
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(parent, false);
            wheel.localPosition = position;
            wheel.localRotation = Quaternion.Euler(90f, 0f, 0f); // плашмя: крутится вокруг вертикали
            foreach (float a in new[] { 0f, 45f, 90f, 135f })
            {
                GameObject spoke = CreateBox("Spoke", Vector3.zero, new Vector3(size, 0.12f, 0.12f), material, wheel);
                spoke.transform.localRotation = Quaternion.Euler(0f, 0f, a);
                Object.DestroyImmediate(spoke.GetComponent<Collider>());
                spoke.isStatic = false;
            }
            return wheel;
        }

        // ---------- Пожарное депо (восток, z −122…−74) ----------

        /// <summary>Пожарная машина носом к воротам (на юг): кубы кабины и кузова — по размеру модели FireTruck.</summary>
        private static void CreateFireTruck(Transform parent, string name, Vector3 position, Material material)
        {
            Transform truck = Child(parent, name, position);
            CreateBox("Cab", new Vector3(0f, 1.42f, -3.915f), new Vector3(2.5f, 2.84f, 3.63f), material, truck);
            CreateBox("Body", new Vector3(0f, 1.465f, 0.525f), new Vector3(2.54f, 2.93f, 5.25f), material, truck);
        }

        private static void BuildOilFireStation(Transform environment, EnvContext ctx, OilMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "FireStation");
            const float x0 = 22f, x1 = 100f, z0 = -120f, z1 = -78f, h = 5f;
            // Гараж (запад): три ворота на юг
            CreateWallAlongX(d, "Garage_S", z0, x0, 64f, new[] { (30f, 6f), (43f, 6f), (56f, 6f) }, m.Building, h);
            CreateWallAlongX(d, "Garage_N", z1, x0, 64f, new[] { (43f, 3f) }, m.Building, h);
            CreateWallAlongZ(d, "Garage_W", x0, z0, z1, new (float, float)[0], m.Building, h);
            CreateWallAlongZ(d, "Garage_E", 64f, z0, z1, new[] { (-100f, 3f) }, m.Building, h);
            CreateFireTruck(d, "FireTruck_1", new Vector3(30f, 0f, -104f), m.Red);
            CreateFireTruck(d, "FireTruck_2", new Vector3(56f, 0f, -100f), m.Red);
            CreateBox("HoseRack", new Vector3(43f, 1f, -84f), new Vector3(8f, 2f, 0.8f), m.Red, d);
            JunkCrate(d, ctx, crates, new Vector3(43f, 0f, -108f));
            JunkCrate(d, ctx, crates, new Vector3(26f, 0f, -82f));
            // Казарма и учебная вышка (восток)
            var barracks = Child(d, "Barracks", new Vector3(80f, 0f, -110f));
            CreateRoomWalls(barracks, 26f, 16f, 3.4f, 1, 3f, m.Office);
            for (int i = 0; i < 4; i++)
            {
                CreateBox("Bunk_" + i, new Vector3(-9f + i * 6f, 0.4f, -5f), new Vector3(2f, 0.8f, 1f), m.Wood, barracks);
            }
            JunkCrate(barracks, ctx, crates, new Vector3(8f, 0f, 4f));
            CreateBox("DrillTower", new Vector3(90f, 6f, -86f), new Vector3(5f, 12f, 5f), m.Red, d);
            ClusterBarrels(d, new Vector3(70f, 0f, -86f), 2, m);
        }

        // ---------- Резервуарный парк (z −68…44): 12 цистерн в обваловке, лоток с вентилем ----------

        private static void BuildOilTankFarm(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "TankFarm");
            float[] xs = { -75f, -32f, 32f, 75f };
            float[] zs = { -48f, -14f, 22f };
            int index = 0;
            foreach (float z in zs)
            {
                foreach (float x in xs)
                {
                    var center = new Vector3(x, 0f, z);
                    CreateStorageTank(d, "Tank_" + (++index), center, 14f, m.Tank, m.Band);
                    // Обваловка 1 м: зомби не перелезают (шаг 0.75), а пули и взгляд — поверх (слой Ignore Raycast)
                    int gapSide = x < 0 ? 3 : 2;
                    var dike = Child(d, "Dike_" + index, center);
                    CreateRoomWalls(dike, 24f, 24f, 1f, gapSide, 4f, m.Dike);
                    foreach (Transform piece in dike)
                    {
                        piece.gameObject.layer = IgnoreRaycastLayer;
                    }
                    if (rng.NextDouble() < 0.5)
                    {
                        JunkCrate(d, ctx, crates, center + new Vector3(x < 0 ? 9f : -9f, 0f, 8f));
                    }
                }
            }
            // Низкие эстакады труб между рядами — укрытие (с проходами)
            foreach (float z in new[] { -31f, 4f })
            {
                CreateWallAlongX(d, "PipeRack_" + z, z, -OilHalfWidth, OilHalfWidth,
                    new[] { (0f, 10f), (-53f, 6f), (53f, 6f), (-95f, 6f), (95f, 6f) }, m.Pipe, 1.2f);
            }
            ClusterBarrels(d, new Vector3(-10f, 0f, -55f), 3, m);
            ClusterBarrels(d, new Vector3(12f, 0f, 30f), 3, m);
            ClusterBarrels(d, new Vector3(-53f, 0f, -24f), 2, m);
            ClusterBarrels(d, new Vector3(53f, 0f, 12f), 2, m);
            JunkCrate(d, ctx, crates, new Vector3(0f, 0f, -60f));
            JunkCrate(d, ctx, crates, new Vector3(-95f, 0f, 30f));
            JunkCrate(d, ctx, crates, new Vector3(95f, 0f, -60f));

            // Лоток вдоль главного проезда: вентиль на юге, топливо течёт на север
            CreateTrough(d, ctx, m, "Trough_Farm", new Vector3(3f, 0f, -62f), new Vector3(0f, 0f, 1f), 18, 4f,
                new Vector3(7f, 0f, -64f));
        }

        private static void CreateStorageTank(Transform parent, string name, Vector3 center, float diameter, Material body,
            Material band)
        {
            var t = Child(parent, name, center);
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "Shell";
            shell.transform.SetParent(t, false);
            shell.transform.localPosition = new Vector3(0f, 5f, 0f);
            shell.transform.localScale = new Vector3(diameter, 5f, diameter);
            shell.GetComponent<Renderer>().sharedMaterial = body;
            shell.isStatic = true;
            // Капсула-коллайдер при таком масштабе — шар; цилиндр лучше заменить коробкой по размеру
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.AddComponent<BoxCollider>().size = new Vector3(0.8f, 2f, 0.8f);
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stripe.name = "Band";
            Object.DestroyImmediate(stripe.GetComponent<Collider>());
            stripe.transform.SetParent(t, false);
            stripe.transform.localPosition = new Vector3(0f, 7f, 0f);
            stripe.transform.localScale = new Vector3(diameter + 0.1f, 0.4f, diameter + 0.1f);
            stripe.GetComponent<Renderer>().sharedMaterial = band;
        }

        /// <summary>
        /// Лоток с вентилем: жёлоб (вид) и лужи топлива вдоль него (выключены). Открыл вентиль — топливо течёт,
        /// подожги — огненная стена.
        /// </summary>
        private static void CreateTrough(Transform parent, EnvContext ctx, OilMaterials m, string name, Vector3 start,
            Vector3 direction, int count, float step, Vector3 valvePosition)
        {
            var root = Child(parent, name, Vector3.zero);
            float length = (count - 1) * step;
            Vector3 mid = start + direction * (length * 0.5f);
            GameObject channel = CreateBox("Channel", mid + Vector3.up * 0.03f,
                Mathf.Abs(direction.x) > 0.5f ? new Vector3(length + 2f, 0.06f, 1.2f) : new Vector3(1.2f, 0.06f, length + 2f),
                m.Trough, root);
            Object.DestroyImmediate(channel.GetComponent<Collider>());

            var puddles = new GameObject[count];
            for (int i = 0; i < count; i++)
            {
                var puddle = new GameObject("TroughFuel_" + (i + 1));
                puddle.transform.SetParent(root, false);
                puddle.transform.localPosition = start + direction * (i * step);
                puddle.AddComponent<OilPuddle>().SetupInEditor(2f, m.Hazard);
                puddle.SetActive(false); // появится, когда откроют вентиль
                puddles[i] = puddle;
            }

            var valve = Child(root, "TroughValve", valvePosition);
            CreateBox("Pipe", new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f), m.Pipe, valve);
            Transform wheel = CreateValveWheel(valve, new Vector3(0f, 1.35f, 0f), 0.9f, m.Valve);
            valve.gameObject.AddComponent<FuelValve>().SetupTroughInEditor(wheel, puddles);
        }

        // ---------- Горящий участок с факелом (запад, z 48…114) ----------

        private static void BuildOilBurning(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Burning");
            GameObject scorch = CreateBox("Scorched", new Vector3(-62f, 0.01f, 80f), new Vector3(78f, 0.02f, 64f), m.Scorch, d);
            Object.DestroyImmediate(scorch.GetComponent<Collider>());
            // Разорванный трубопровод: куски трубы и вечный огонь вдоль разрыва
            for (int i = 0; i < 6; i++)
            {
                float z = 54f + i * 10f;
                float x = -70f + (i % 2 == 0 ? -4f : 4f);
                GameObject pipe = CreateBox("BrokenPipe_" + i, new Vector3(x, 0.6f, z), new Vector3(1.2f, 1.2f, 7f), m.Pipe, d);
                pipe.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 12f : -18f), 0f);
            }
            var fires = new[]
            {
                new Vector3(-66f, 0f, 58f), new Vector3(-74f, 0f, 70f), new Vector3(-62f, 0f, 84f),
                new Vector3(-76f, 0f, 96f), new Vector3(-48f, 0f, 74f), new Vector3(-88f, 0f, 82f),
                new Vector3(-40f, 0f, 100f),
            };
            for (int i = 0; i < fires.Length; i++)
            {
                CreatePermanentFire(d, "Fire_" + (i + 1), fires[i], 2.4f + (float)rng.NextDouble(), 14f, m);
            }
            // Сгоревший бензовоз и обломки
            CreateFuelTanker(d, "BurntTanker", new Vector3(-30f, 0f, 62f), 30f, m.Scorch, m.Scorch);
            CreateBox("Debris_1", new Vector3(-50f, 0.5f, 104f), new Vector3(3f, 1f, 2f), m.Scorch, d);
            CreateBox("Debris_2", new Vector3(-86f, 0.6f, 60f), new Vector3(2f, 1.2f, 3f), m.Scorch, d);

            // Факел — огненная колонна, ориентир на всю карту
            var flare = Child(d, "FlareStack", new Vector3(-58f, 0f, 108f));
            GameObject stack = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stack.name = "Stack";
            stack.transform.SetParent(flare, false);
            stack.transform.localPosition = new Vector3(0f, 8f, 0f);
            stack.transform.localScale = new Vector3(1.6f, 8f, 1.6f);
            stack.GetComponent<Renderer>().sharedMaterial = m.Steel;
            stack.isStatic = true;
            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Flame";
            Object.DestroyImmediate(flame.GetComponent<Collider>());
            flame.transform.SetParent(flare, false);
            flame.transform.localPosition = new Vector3(0f, 18f, 0f);
            flame.transform.localScale = new Vector3(2.4f, 4.5f, 2.4f);
            flame.GetComponent<Renderer>().sharedMaterial = m.Flame;
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            Object.DestroyImmediate(core.GetComponent<Collider>());
            core.transform.SetParent(flare, false);
            core.transform.localPosition = new Vector3(0f, 17.2f, 0f);
            core.transform.localScale = new Vector3(1.3f, 2.6f, 1.3f);
            core.GetComponent<Renderer>().sharedMaterial = m.FlameCore;

            JunkCrate(d, ctx, crates, new Vector3(-94f, 0f, 108f));
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, 90f));
            JunkCrate(d, ctx, crates, new Vector3(-90f, 0f, 52f));
        }

        private static GameObject CreatePermanentFire(Transform parent, string name, Vector3 position, float radius, float dps,
            OilMaterials m)
        {
            var fire = new GameObject(name);
            fire.transform.SetParent(parent, false);
            fire.transform.localPosition = position;
            var so = new SerializedObject(fire.AddComponent<PermanentFire>());
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("dps").floatValue = dps;
            so.FindProperty("hazardMaterial").objectReferenceValue = m.Hazard;
            so.ApplyModifiedPropertiesWithoutUndo();
            return fire;
        }

        // ---------- Трубопроводные эстакады (центр, z 48…114): лоток с вентилем ----------

        private static void BuildOilPipeRacks(Transform environment, EnvContext ctx, OilMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "PipeRacks");
            foreach (float x in new[] { -11f, 11f })
            {
                for (float z = 50f; z <= 112f; z += 8f)
                {
                    CreateBox("Support", new Vector3(x, 2f, z), new Vector3(0.5f, 4f, 0.5f), m.Steel, d);
                }
                GameObject top = CreateBox("OverheadPipes", new Vector3(x, 4.2f, 81f), new Vector3(1.6f, 0.6f, 64f), m.Pipe, d);
                Object.DestroyImmediate(top.GetComponent<Collider>());
            }
            // Низкие трубы поперёк — укрытие
            foreach (float z in new[] { 62f, 96f })
            {
                CreateBox("LowPipe_W_" + z, new Vector3(-14f, 0.6f, z), new Vector3(10f, 1.2f, 1f), m.Pipe, d);
                CreateBox("LowPipe_E_" + z, new Vector3(14f, 0.6f, z), new Vector3(10f, 1.2f, 1f), m.Pipe, d);
            }
            JunkCrate(d, ctx, crates, new Vector3(-16f, 0f, 104f));
            JunkCrate(d, ctx, crates, new Vector3(16f, 0f, 56f));
            // Лоток поперёк эстакад: вентиль на западе, топливо течёт на восток
            CreateTrough(d, ctx, m, "Trough_Pipes", new Vector3(-18f, 0f, 80f), new Vector3(1f, 0f, 0f), 10, 4f,
                new Vector3(-20f, 0f, 77f));
        }

        // ---------- Шламовые пруды (восток, z 48…114): нефтяная жижа — вязнешь, горит ----------

        private static void BuildOilSludge(Transform environment, EnvContext ctx, OilMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Sludge");
            var ponds = new[] { new Vector3(44f, 0f, 64f), new Vector3(80f, 0f, 70f), new Vector3(58f, 0f, 100f) };
            int index = 0;
            foreach (Vector3 c in ponds)
            {
                // Бортик пруда (низкий — перешагиваешь)
                CreateRoomWalls(Child(d, "PondRim", c), 18f, 14f, 0.4f, rng.Next(4), 4f, m.Sludge);
                for (float x = -6f; x <= 6f; x += 4f)
                {
                    for (float z = -4f; z <= 4f; z += 4f)
                    {
                        var puddle = new GameObject("Sludge_" + (++index));
                        puddle.transform.SetParent(d, false);
                        puddle.transform.localPosition = c + new Vector3(x, 0f, z);
                        puddle.AddComponent<OilPuddle>().SetupInEditor(2.4f, m.Hazard);
                    }
                }
            }
            ClusterBarrels(d, new Vector3(64f, 0f, 58f), 2, m);
            ClusterBarrels(d, new Vector3(92f, 0f, 96f), 3, m);
            CreateBox("PumpSkid", new Vector3(30f, 0.8f, 92f), new Vector3(3f, 1.6f, 2f), m.Pipe, d);
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, 108f));
            JunkCrate(d, ctx, crates, new Vector3(96f, 0f, 52f));
            JunkCrate(d, ctx, crates, new Vector3(70f, 0f, 84f));
        }

        // ---------- Насосная станция — арена Пиромана (северо-запад) ----------

        /// <summary>Насосная станция: забор с воротами, насосная, цистерны кислоты, бочки, нефтяные лужи.</summary>
        private static void BuildPumpStation(Transform environment, EnvContext ctx, OilMaterials m, Counter crates)
        {
            Transform arena = JunkDistrict(environment, "PumpStation");
            Vector3 c = OilArenaCenter;
            const float hw = 34f, z0 = 124f, z1 = 220f;
            CreateWallAlongX(arena, "ArenaFence_S", z0, c.x - hw, c.x + hw, new[] { (c.x, 8f) }, m.Fence, 3f);
            CreateWallAlongZ(arena, "ArenaFence_W", c.x - hw, z0, z1, new[] { (200f, 5f) }, m.Fence, 3f);
            CreateWallAlongZ(arena, "ArenaFence_E", c.x + hw, z0, z1, new[] { (150f, 5f) }, m.Fence, 3f);
            CreateWallAlongX(arena, "ArenaFence_N", z1, c.x - hw, c.x + hw, new (float, float)[0], m.Fence, 3f);

            CreateBox("PumpHouse", c + new Vector3(-20f, 2f, 34f), new Vector3(12f, 4f, 8f), m.Building, arena);
            CreateBox("Pump_1", c + new Vector3(16f, 0.8f, 36f), new Vector3(3f, 1.6f, 2f), m.Pipe, arena);
            CreateBox("Pump_2", c + new Vector3(22f, 0.8f, 36f), new Vector3(3f, 1.6f, 2f), m.Pipe, arena);
            CreateBox("ArenaPipe", c + new Vector3(0f, 0.6f, -18f), new Vector3(14f, 1.2f, 1.2f), m.Pipe, arena);

            // Цистерны кислоты — прострелить, разлить, заманить Пиромана (кислота ×2)
            CreateAcidTank(arena, "AcidTank_1", c + new Vector3(-16f, 0f, -14f), m.Acid, m.Hazard);
            CreateAcidTank(arena, "AcidTank_2", c + new Vector3(17f, 0f, -10f), m.Acid, m.Hazard);
            CreateAcidTank(arena, "AcidTank_3", c + new Vector3(4f, 0f, 26f), m.Acid, m.Hazard);
            ClusterBarrels(arena, c + new Vector3(-6f, 0f, -22f), 3, m);
            ClusterBarrels(arena, c + new Vector3(24f, 0f, 18f), 3, m);
            ClusterBarrels(arena, c + new Vector3(-24f, 0f, 10f), 3, m);
            // Нефтяные лужи: Пироман проходит — они вспыхивают (ему огонь не вредит, тебе — да)
            var puddles = new[]
            {
                new Vector3(-8f, 0f, 0f), new Vector3(8f, 0f, 6f), new Vector3(-14f, 0f, 18f), new Vector3(12f, 0f, -20f),
                new Vector3(-22f, 0f, -4f), new Vector3(22f, 0f, -2f), new Vector3(0f, 0f, 14f),
            };
            for (int i = 0; i < puddles.Length; i++)
            {
                var puddle = new GameObject("ArenaOil_" + (i + 1));
                puddle.transform.SetParent(arena, false);
                puddle.transform.localPosition = c + puddles[i];
                puddle.AddComponent<OilPuddle>().SetupInEditor(2.8f, m.Hazard);
            }
            JunkCrate(arena, ctx, crates, c + new Vector3(-28f, 0f, 40f));
            JunkCrate(arena, ctx, crates, c + new Vector3(28f, 0f, -36f));
        }

        // ---------- Бункер-тайник за стеной огня (северо-восток) ----------

        private static (StashGate gate, GameObject[] fires) BuildOilBunker(Transform environment, EnvContext ctx, OilMaterials m)
        {
            Transform d = JunkDistrict(environment, "Bunker");
            const float gateZ = 172f;
            var spec = new StashSpec
            {
                X0 = 44f, X1 = OilHalfWidth - 3f, Z0 = 128f, Z1 = 214f, GateZ = gateZ, Height = 3.5f,
                Wall = m.Concrete, Door = m.Steel, Gold = m.Gold,
                FireGate = true,
                LootName = "LT_OilDepot_Stash",
                Loot = new (string, int, int, float)[]
                {
                    ("ammo_rifle_inc", 12, 24, 0.8f), ("ammo_shotgun_inc", 10, 20, 0.8f), ("molotov", 2, 3, 0.7f),
                    ("assault_rifle", 1, 1, 0.25f), ("rifle_fragment", 1, 2, 0.5f), ("assault_rifle_fragment", 1, 2, 0.5f),
                    ("acid_grenade", 1, 2, 0.5f), ("medkit", 1, 2, 0.5f), ("fuel", 4, 8, 0.6f), ("ammo_rifle_ap", 10, 20, 0.5f),
                },
                Crates = new[] { new Vector3(92f, 0f, 200f), new Vector3(90f, 0f, 140f), new Vector3(70f, 0f, 172f) },
            };
            StashGate gate = BuildStashCompound(d, ctx, new List<Vector3>(), spec);
            // Внутри — бетонные блоки-перегородки
            CreateBox("Block_1", new Vector3(62f, 1.2f, 150f), new Vector3(8f, 2.4f, 1.2f), m.Concrete, d);
            CreateBox("Block_2", new Vector3(80f, 1.2f, 192f), new Vector3(8f, 2.4f, 1.2f), m.Concrete, d);
            CreateBox("Block_3", new Vector3(84f, 1.2f, 164f), new Vector3(1.2f, 2.4f, 10f), m.Concrete, d);
            // Стена огня перед воротами (снаружи): гаснет, когда перекрыта задвижка в узле на юго-западе
            var fires = new List<GameObject>();
            foreach (float z in new[] { gateZ - 4f, gateZ, gateZ + 4f })
            {
                fires.Add(CreatePermanentFire(d, "BunkerFire", new Vector3(40.5f, 0f, z), 2.6f, 30f, m));
            }
            GameObject brokenPipe = CreateBox("BrokenMain", new Vector3(37f, 0.6f, gateZ + 8f), new Vector3(6f, 1.2f, 1.2f), m.Pipe, d);
            brokenPipe.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            return (gate, fires.ToArray());
        }

        private static void CreateFuelTanker(Transform parent, string name, Vector3 position, float angle, Material tankMat,
            Material cabMat)
        {
            var truck = new GameObject(name).transform;
            truck.SetParent(parent, false);
            truck.localPosition = position;
            truck.localRotation = Quaternion.Euler(0f, angle, 0f);
            CreateBox("Cab", new Vector3(-4.6f, 1.3f, 0f), new Vector3(2.4f, 2.4f, 2.4f), cabMat, truck);
            CreateBox("Chassis", new Vector3(0.8f, 0.6f, 0f), new Vector3(8f, 0.6f, 2.2f), cabMat, truck);
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Tank";
            cyl.transform.SetParent(truck, false);
            cyl.transform.localPosition = new Vector3(0.8f, 1.9f, 0f);
            cyl.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            cyl.transform.localScale = new Vector3(2.2f, 3.8f, 2.2f);
            cyl.GetComponent<Renderer>().sharedMaterial = tankMat;
            cyl.isStatic = true;
        }

        private static void CreateFuelBarrel(Transform parent, string name, Vector3 position, Material barrelMat,
            Material explosionMat, Material hazardMat)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            b.name = name;
            b.transform.SetParent(parent, false);
            b.transform.localPosition = position + Vector3.up * 0.55f;
            b.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f);
            b.GetComponent<Renderer>().sharedMaterial = barrelMat;
            // Бочка 1.1 м, а пули героя летят на ~1.5 м: коллайдер выше бочки — от земли до 2.2 м
            var barrelCol = b.GetComponent<CapsuleCollider>();
            barrelCol.height = 4f;              // в своих (сжатых по Y) единицах: 4 × 0.55 = 2.2 м
            barrelCol.center = new Vector3(0f, 1f, 0f);
            barrelCol.radius = 0.85f;           // ×0.75 = ~0.65 м — шире бочки, легче попасть

            var health = b.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 25f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(b.AddComponent<ExplosiveBarrel>());
            so.FindProperty("explosionMaterial").objectReferenceValue = explosionMat;
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateAcidTank(Transform parent, string name, Vector3 position, Material acidMat, Material hazardMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;

            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "Shell";
            shell.transform.SetParent(root.transform, false);
            shell.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            shell.transform.localScale = new Vector3(3f, 1.8f, 3f);
            shell.GetComponent<Renderer>().sharedMaterial = acidMat;

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 60f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(root.AddComponent<AcidTank>());
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            SerializedProperty hide = so.FindProperty("hideOnBreak");
            hide.arraySize = 1;
            hide.GetArrayElementAtIndex(0).objectReferenceValue = shell;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Пироман ----------

        private static ZombieData GetOrCreateBossPyroData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossPyroDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_pyro";
            data.devName = "Пироман (босс)";
            data.nameKey = "enemy.boss_pyro.name";
            data.maxHealth = 2700f; // баланс 17.12
            data.aimPriority = 1.5f;
            data.armor = 0.2f;
            data.fireMultiplier = 0f;   // огонь не берёт
            data.acidMultiplier = 2f;   // кислота ×2
            data.wanderSpeed = 1.2f;
            data.investigateSpeed = 2f;
            data.chaseSpeed = 2.6f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 3f;
            data.attackDamage = 25f;
            data.attackCooldown = 1.6f;
            data.dropChance = 1f;
            data.xpReward = 300;
            data.spawnWeight = 0f;
            data.scale = 2.4f;
            data.bodyColor = new Color(0.16f, 0.12f, 0.10f);
            data.bloodColor = ZombieData.BloodColorFor(data.id);
            data.armColor = new Color(0.22f, 0.14f, 0.10f);

            AssetDatabase.CreateAsset(data, BossPyroDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossPyro(BossContext ctx)
        {
            ZombieData data = GetOrCreateBossPyroData();
            LootTable loot = SaveLootTable("LT_Boss_Pyro", 3, 5, ctx.Items,
                ("fuel", 4, 8, 1f), ("molotov", 2, 3, 0.8f), ("ammo_rifle_inc", 15, 25, 0.7f),
                ("ammo_shotgun_inc", 10, 20, 0.7f), ("acid_grenade", 1, 2, 0.5f), ("medkit", 1, 2, 0.6f),
                ("rifle_fragment", 1, 2, 0.4f), ("assault_rifle_fragment", 1, 2, 0.4f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Pyro", data.bodyColor);
            Material armMat = GetOrCreateMaterial("Boss_Pyro_Arms", data.armColor);
            Material emberMat = GetOrCreateUnlitMaterial("Boss_Pyro_Embers", new Color(1f, 0.45f, 0.08f));
            Material flameMat = GetOrCreateUnlitMaterial("Boss_Pyro_Flame", new Color(1f, 0.55f, 0.12f));
            Material debrisMat = GetOrCreateMaterial("Boss_Pyro_Debris", new Color(0.30f, 0.15f, 0.08f));
            var hazardMat = AssetDatabase.LoadAssetAtPath<Material>(OilFolder + "M_OilFire.mat"); // тлеющая земля, как у огней базы
            if (!hazardMat)
                hazardMat = GetOrCreateMaterial("Hazard", Color.white);
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Pyro");
            boss.transform.position = OilArenaCenter + new Vector3(0f, s, 10f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.6f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(1.3f, 1f, 1.15f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Тлеющие трещины
            CreateVisualPart("Embers_Chest", boss.transform, new Vector3(0f, 0.2f, 0.55f) * s,
                new Vector3(0.7f, 0.12f, 0.06f) * s, emberMat);
            CreateVisualPart("Embers_Belly", boss.transform, new Vector3(0.1f, -0.2f, 0.56f) * s,
                new Vector3(0.45f, 0.1f, 0.06f) * s, emberMat);
            CreateVisualPart("Eyes", boss.transform, new Vector3(0f, 0.65f, 0.48f) * s,
                new Vector3(0.4f, 0.06f, 0.06f) * s, emberMat);

            GameObject armL = CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.9f, -0.05f, 0.2f) * s,
                new Vector3(0.34f, 1.15f, 0.34f) * s, armMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.9f, -0.05f, 0.2f) * s,
                new Vector3(0.34f, 1.15f, 0.34f) * s, armMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            CreateVisualPart("Fist_L", boss.transform, new Vector3(-0.9f, -0.65f, 0.25f) * s,
                new Vector3(0.4f, 0.3f, 0.4f) * s, emberMat);
            CreateVisualPart("Fist_R", boss.transform, new Vector3(0.9f, -0.65f, 0.25f) * s,
                new Vector3(0.4f, 0.3f, 0.4f) * s, emberMat);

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

            var pyro = boss.AddComponent<BossPyro>();
            var so = new SerializedObject(pyro);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "oil_depot"; // = Data/Locations/L_OilDepot.asset
            so.FindProperty("wakeRadius").floatValue = 18f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = ctx.Items.GetById("radio_antenna_cable");
            so.FindProperty("radioPartChance").floatValue = 0.5f;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            so.FindProperty("flameMaterial").objectReferenceValue = flameMat;
            so.FindProperty("debrisMaterial").objectReferenceValue = debrisMat;
            so.FindProperty("debrisModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PyroCoalPath);
            so.ApplyModifiedPropertiesWithoutUndo();

            return pyro;
        }
    }
}
