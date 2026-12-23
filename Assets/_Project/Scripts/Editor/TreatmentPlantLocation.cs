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
    /// Локация 5 — Очистные сооружения, босс Матка (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12).
    /// С юга на север: административный корпус и стоянка (старт) → цех решёток (тесные проходы между машинами) →
    /// первичные отстойники (мостки над кислотой) → аэротенки (длинные бассейны, переходы, кислотные гейзеры) →
    /// иловые площадки (вязкая жижа) / коллекторные туннели (лабиринт) / склад химикатов → насосная со шлюзом /
    /// центральный резервуар (арена Матки) / бассейн-тайник (настоящая яма 3 м: слить кислоту шлюзом в насосной,
    /// спуститься по пандусу). Кладки по всей карте выводят личинок, пока герой рядом: огонь — лучше всего,
    /// гранаты и пули тоже берут. Зомби по зонам, 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Treatment Plant Scene (Матка).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string TreatmentScenePath = "Assets/_Project/Scenes/Raid_TreatmentPlant.unity";
        private const string BossMatriarchDataPath = ZombieDataFolder + "/Z_BossMatriarch.asset";
        private const float PlantHalfWidth = 105f;   // карта 210 × 450 м
        private const float PlantHalfLength = 225f;
        private static Vector3 ReservoirCenter => new Vector3(-10f, 0f, 175f);
        private const float ReservoirRadius = 26f;
        // Бассейн-тайник (яма): прямоугольник дыры в земле и глубина
        private const float PitX0 = 46f, PitX1 = 86f, PitZ0 = 160f, PitZ1 = 200f, PitDepth = 3f;

        [MenuItem("Survival Life/Create Treatment Plant Scene (Матка)")]
        public static void CreateTreatmentPlantScene()
        {
            var clutchSpots = new List<Vector3>();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = TreatmentScenePath,
                Title = "Raid_TreatmentPlant",
                LocationId = "treatment_plant",
                BuildEnvironment = ctx => BuildTreatmentPlantEnvironment(ctx, clutchSpots),
                // Веса — как в ассете (он главный; Tools/balance_model.py: ~29 ящиков, ~100 убийств → покрытие ~67%)
                CrateLoot = items => SaveLootTable("LT_TreatmentPlant", 2, 3, items,
                    ("acid_grenade", 1, 1, 0.15f), ("molotov", 1, 1, 0.15f), ("fuel", 1, 2, 0.3f),
                    ("ammo_rifle_ap", 4, 10, 0.2f), ("ammo_pistol_ap", 6, 12, 0.2f),
                    ("ammo_shotgun_inc", 3, 8, 0.2f), ("ammo_rifle_inc", 4, 10, 0.15f),
                    ("ammo_pistol", 6, 12, 0.4f), ("ammo_rifle", 4, 10, 0.3f),
                    ("water", 1, 2, 0.5f), ("parts", 1, 3, 0.5f), ("metal", 1, 3, 0.4f),
                    ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.08f),
                    ("rifle_fragment", 1, 1, 0.06f), ("assault_rifle_fragment", 1, 1, 0.06f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-90f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(99f, 0f, -148f),  // восток, за цехом решёток
                    new Vector3(-99f, 0f, -20f),  // запад, у аэротенков
                    new Vector3(99f, 0f, 60f),    // восток, за складом химикатов
                    new Vector3(96f, 0f, 214f),   // северо-восток, у бассейна-тайника
                },
                // Только для засады рейдеров: зомби живут по зонам
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -195f), new Vector3(60f, 0f, -195f), new Vector3(0f, 0f, -120f),
                    new Vector3(0f, 0f, -90f), new Vector3(0f, 0f, -20f), new Vector3(-60f, 0f, 10f),
                    new Vector3(60f, 0f, 10f), new Vector3(-60f, 0f, 112f), new Vector3(40f, 0f, 112f),
                    new Vector3(-80f, 0f, 190f), new Vector3(30f, 0f, 140f), new Vector3(60f, 0f, 214f),
                },
                Zones = new[]
                {
                    JunkZone("PlantAdmin", new Vector3(0f, 0f, -200f), new Vector2(200f, 44f), 6, 2, 3),
                    JunkZone("Screens", new Vector3(0f, 0f, -149f), new Vector2(184f, 34f), 12, 2, 4),
                    JunkZone("Settling", new Vector3(0f, 0f, -93f), new Vector2(200f, 56f), 12, 2, 4),
                    JunkZone("Aeration", new Vector3(0f, 0f, -23f), new Vector2(200f, 70f), 14, 2, 4),
                    JunkZone("SludgeBeds", new Vector3(-61f, 0f, 64f), new Vector2(78f, 90f), 10, 2, 4),
                    JunkZone("Tunnels", new Vector3(0f, 0f, 64f), new Vector2(34f, 88f), 8, 2, 3),
                    JunkZone("Chemicals", new Vector3(61f, 0f, 64f), new Vector2(78f, 90f), 10, 2, 4),
                    JunkZone("PumpHouse", new Vector3(-80f, 0f, 145f), new Vector2(40f, 40f), 6, 2, 3),
                    JunkZone("NorthWest", new Vector3(-72f, 0f, 200f), new Vector2(60f, 40f), 6, 2, 3),
                    JunkZone("ArenaSouth", new Vector3(-10f, 0f, 134f), new Vector2(60f, 24f), 6, 2, 3),
                    JunkZone("PitYard", new Vector3(66f, 0f, 138f), new Vector2(70f, 36f), 6, 2, 3),
                    JunkZone("NorthEast", new Vector3(66f, 0f, 212f), new Vector2(70f, 20f), 4, 2, 3),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "spitter", "runner", "larva" },
                NavMeshSize = new Vector3(PlantHalfWidth * 2f + 4f, 10f, PlantHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx =>
                {
                    BossBase matriarch = BuildBossMatriarch(ctx);
                    CreateMapClutches(ctx, clutchSpots);
                    return matriarch;
                },
            });
        }

        /// <summary>Материалы Очистных.</summary>
        private class PlantMaterials
        {
            public Material Ground, Concrete, Sludge, Pipe, Building, Acid, Walkway, Machine, Belt, Truck, Cab, Hazard,
                Telegraph, Shelf, Wood, Office, Gold, Valve, PitFloor, Caustic, AcidTank, Explosion;
        }

        private static void BuildTreatmentPlantEnvironment(EnvContext ctx, List<Vector3> clutchSpots)
        {
            var environment = new GameObject("Environment").transform;
            var m = new PlantMaterials
            {
                Ground = GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)),
                Concrete = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
                Sludge = GetOrCreateMaterial("Plant_Sludge", new Color(0.22f, 0.30f, 0.14f)),
                Pipe = GetOrCreateMaterial("Plant_Pipe", new Color(0.30f, 0.40f, 0.48f)),
                Building = GetOrCreateMaterial("Plant_Building", new Color(0.52f, 0.50f, 0.46f)),
                Acid = GetOrCreateUnlitMaterial("Plant_AcidSurface", new Color(0.46f, 0.72f, 0.16f)),
                Walkway = GetOrCreateMaterial("Plant_Walkway", new Color(0.50f, 0.46f, 0.38f)),
                Machine = GetOrCreateMaterial("Plant_ScreenMachine", new Color(0.30f, 0.36f, 0.34f)),
                Belt = GetOrCreateMaterial("Meat_Belt", new Color(0.15f, 0.15f, 0.16f)),
                Truck = GetOrCreateMaterial("Plant_SewageTank", new Color(0.62f, 0.60f, 0.50f)),
                Cab = GetOrCreateMaterial("Plant_TruckCab", new Color(0.25f, 0.42f, 0.30f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Telegraph = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f)),
                Shelf = GetOrCreateMaterial("Meat_Rack", new Color(0.30f, 0.38f, 0.55f)),
                Wood = GetOrCreateMaterial("Junk_Wood", new Color(0.45f, 0.32f, 0.20f)),
                Office = GetOrCreateMaterial("Plant_Office", new Color(0.64f, 0.62f, 0.55f)),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Valve = GetOrCreateMaterial("Oil_Valve", new Color(0.75f, 0.12f, 0.10f)),
                PitFloor = GetOrCreateMaterial("Plant_PitFloor", new Color(0.30f, 0.32f, 0.26f)),
                Caustic = GetOrCreateMaterial("Plant_CausticTank", new Color(0.85f, 0.85f, 0.80f)),
                AcidTank = GetOrCreateMaterial("Oil_AcidTank", new Color(0.35f, 0.75f, 0.25f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
            };
            var rng = new System.Random(5150); // одинаковая карта у обоих

            BuildPlantGround(environment, m);
            float w = PlantHalfWidth, l = PlantHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.5f, l), new Vector3(w * 2f + 1f, 3f, 1f), m.Concrete, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.5f, -l), new Vector3(w * 2f + 1f, 3f, 1f), m.Concrete, environment);
            CreateBox("Fence_East", new Vector3(w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), m.Concrete, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), m.Concrete, environment);

            var crates = new Counter();
            BuildPlantAdmin(environment, ctx, m, crates);
            BuildPlantScreens(environment, ctx, m, crates, clutchSpots);
            BuildPlantSettling(environment, ctx, m, crates, clutchSpots);
            BuildPlantAeration(environment, ctx, m, crates, clutchSpots);
            BuildPlantSludgeBeds(environment, ctx, m, rng, crates, clutchSpots);
            BuildPlantTunnels(environment, ctx, m, crates, clutchSpots);
            BuildPlantChemicals(environment, ctx, m, crates, clutchSpots);
            (StashGate pitGate, Transform acidSurface) = BuildPlantPit(environment, ctx, m, clutchSpots);
            BuildPlantPumpHouse(environment, ctx, m, crates, pitGate, acidSurface);
            BuildReservoir(environment, m.Concrete, m.Sludge, m.Hazard);

            var dividers = new GameObject("Dividers").transform;
            dividers.SetParent(environment, false);
            CreateWallAlongX(dividers, "Divider_Admin", -174f, -w, w, new[] { (-60f, 8f), (0f, 10f), (60f, 8f) }, m.Concrete, 2.5f);
            CreateWallAlongX(dividers, "Divider_Screens", -126f, -w, w,
                new[] { (-96f, 6f), (-50f, 6f), (0f, 10f), (50f, 6f), (96f, 6f) }, m.Concrete, 2.5f);
            CreateWallAlongX(dividers, "Divider_Settling", -62f, -w, w,
                new[] { (-97f, 6f), (-50f, 6f), (0f, 10f), (50f, 6f), (97f, 6f) }, m.Concrete, 2.5f);
            CreateWallAlongX(dividers, "Divider_Aeration", 14f, -w, w,
                new[] { (-90f, 6f), (-40f, 6f), (0f, 8f), (40f, 6f), (90f, 6f) }, m.Concrete, 2.5f);
            CreateWallAlongX(dividers, "Divider_North", 114f, -w, w,
                new[] { (-80f, 8f), (-30f, 8f), (10f, 8f), (40f, 8f), (90f, 6f) }, m.Concrete, 2.5f);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("molotov", 6, new Vector3(-3f, 0.35f, -212f)),
                ("ammo_rifle_inc", 30, new Vector3(-4.5f, 0.35f, -212f)),
                ("rifle", 1, new Vector3(-6f, 0.35f, -212f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -212f)),
                ("ammo_shotgun_inc", 24, new Vector3(4.5f, 0.35f, -212f)),
                ("grenade", 4, new Vector3(6f, 0.35f, -212f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            DressTreatmentPlant(environment); // модели, земля, кислота, свет (TreatmentPlantModels.cs); кубики остаются коллайдерами
            Debug.Log("[Survival Life] Очистные: ящиков " + crates.Value + ", кладок по карте " + clutchSpots.Count + ".");
        }

        /// <summary>Земля из кусков с дырой под бассейн-тайник: дно ямы на 3 м ниже, стенки по краю.</summary>
        private static void BuildPlantGround(Transform environment, PlantMaterials m)
        {
            float w = PlantHalfWidth, l = PlantHalfLength;
            GroundPiece(environment, "Ground", -w, w, -l, PitZ0, m.Ground);
            GroundPiece(environment, "Ground_N", -w, w, PitZ1, l, m.Ground);
            GroundPiece(environment, "Ground_W", -w, PitX0, PitZ0, PitZ1, m.Ground);
            GroundPiece(environment, "Ground_E", PitX1, w, PitZ0, PitZ1, m.Ground);
            GameObject floor = GroundPiece(environment, "PitFloor", PitX0, PitX1, PitZ0, PitZ1, m.PitFloor);
            floor.transform.localPosition += Vector3.down * PitDepth;
        }

        private static GameObject GroundPiece(Transform parent, string name, float x0, float x1, float z0, float z1,
            Material material)
        {
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10×10 м при масштабе 1
            plane.name = name;
            plane.transform.SetParent(parent, false);
            plane.transform.localPosition = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            plane.transform.localScale = new Vector3((x1 - x0) * 0.1f, 1f, (z1 - z0) * 0.1f);
            plane.GetComponent<Renderer>().sharedMaterial = material;
            plane.isStatic = true;
            return plane;
        }

        private static Transform PlantChild(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        // ---------- Административный корпус и стоянка (старт, z −225…−176) ----------

        private static void BuildPlantAdmin(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "PlantAdmin");
            const float x0 = -96f, x1 = -44f, z0 = -216f, z1 = -186f, h = 3.6f;
            CreateWallAlongX(d, "Adm_S", z0, x0, x1, new (float, float)[0], m.Office, h);
            CreateWallAlongX(d, "Adm_N", z1, x0, x1, new[] { (-70f, 3f) }, m.Office, h);
            CreateWallAlongZ(d, "Adm_W", x0, z0, z1, new (float, float)[0], m.Office, h);
            CreateWallAlongZ(d, "Adm_E", x1, z0, z1, new[] { (-192f, 3f) }, m.Office, h);
            for (int i = 0; i < 4; i++)
            {
                float cx = x0 + 6.5f + i * 13f;
                var r = PlantChild(d, "Office_" + i, new Vector3(cx, 0f, -207f));
                CreateRoomWalls(r, 12.4f, 17f, h - 0.3f, 1, 2.4f, m.Office);
                CreateBox("Desk", new Vector3(-2f, 0.4f, -5f), new Vector3(3f, 0.8f, 1.2f), m.Wood, r);
                if (i % 2 == 0)
                {
                    JunkCrate(r, ctx, crates, new Vector3(3f, 0f, -4f));
                }
            }
            // Стоянка ассенизаторских машин
            for (int i = 0; i < 4; i++)
            {
                CreateFuelTanker(d, "SewageTruck_" + i, new Vector3(28f + i * 16f, 0f, -204f + (i % 2) * 8f), 90f, m.Truck, m.Cab);
            }
            JunkCrate(d, ctx, crates, new Vector3(24f, 0f, -186f));
            JunkCrate(d, ctx, crates, new Vector3(88f, 0f, -188f));
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, -196f));
        }

        // ---------- Цех решёток (z −166…−132) ----------

        private static void BuildPlantScreens(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "Screens");
            const float x0 = -92f, x1 = 92f, z0 = -166f, z1 = -132f, h = 4.5f;
            GameObject floor = CreateBox("ScreensFloor", new Vector3(0f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.Concrete, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongX(d, "Scr_S", z0, x0, x1, new[] { (-60f, 4f), (0f, 5f), (60f, 4f) }, m.Building, h);
            CreateWallAlongX(d, "Scr_N", z1, x0, x1, new[] { (-40f, 4f), (20f, 4f), (70f, 4f) }, m.Building, h);
            CreateWallAlongZ(d, "Scr_W", x0, z0, z1, new[] { (-149f, 4f) }, m.Building, h);
            CreateWallAlongZ(d, "Scr_E", x1, z0, z1, new[] { (-149f, 4f) }, m.Building, h);
            // Решётки — машины поперёк цеха, между ними ленты мусора (низкие — укрытие)
            int index = 0;
            for (float x = -82f; x <= 82f; x += 12f)
            {
                CreateBox("ScreenMachine_" + (++index), new Vector3(x, 1.5f, -149f), new Vector3(3f, 3f, 16f), m.Machine, d);
                if (index % 3 == 0 && x < 80f)
                {
                    CreateBox("Belt_" + index, new Vector3(x + 6f, 0.6f, -149f), new Vector3(9f, 1.2f, 1.6f), m.Belt, d);
                }
            }
            JunkCrate(d, ctx, crates, new Vector3(-76f, 0f, -162f));
            JunkCrate(d, ctx, crates, new Vector3(-24f, 0f, -136f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, -162f));
            JunkCrate(d, ctx, crates, new Vector3(86f, 0f, -136f));
            clutchSpots.Add(new Vector3(-52f, 0f, -137f));
            clutchSpots.Add(new Vector3(46f, 0f, -161f));
        }

        // ---------- Первичные отстойники (z −120…−66): мостки над кислотой ----------

        private static void BuildPlantSettling(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "Settling");
            const float z0 = -118f, z1 = -68f, half = 17f, walk = 2f;
            foreach (float cx in new[] { -72f, -27f, 27f, 72f })
            {
                var basin = PlantChild(d, "Basin_" + cx, Vector3.zero);
                // Бортик 1 м (слой Ignore Raycast — пули поверх, зомби не перелезают), проходы мостков на юге и севере
                CreateWallAlongX(basin, "Rim_S", z0, cx - half, cx + half, new[] { (cx, walk * 2f) }, m.Concrete, 1f);
                CreateWallAlongX(basin, "Rim_N", z1, cx - half, cx + half, new[] { (cx, walk * 2f) }, m.Concrete, 1f);
                CreateWallAlongZ(basin, "Rim_W", cx - half, z0, z1, new (float, float)[0], m.Concrete, 1f);
                CreateWallAlongZ(basin, "Rim_E", cx + half, z0, z1, new (float, float)[0], m.Concrete, 1f);
                SetLayerRecursively(basin.gameObject, IgnoreRaycastLayer);
                // Мосток посередине и кислота по бокам
                GameObject deck = CreateBox("Walkway", new Vector3(cx, 0.02f, (z0 + z1) * 0.5f),
                    new Vector3(walk * 2f, 0.04f, z1 - z0), m.Walkway, d);
                Object.DestroyImmediate(deck.GetComponent<Collider>());
                float acidWidth = half - walk - 0.4f;
                var acidSize = new Vector2(acidWidth, z1 - z0 - 0.8f);
                CreateAcidRect(d, "Acid_W", new Vector3(cx - walk - acidWidth * 0.5f, 0f, (z0 + z1) * 0.5f), acidSize, m);
                CreateAcidRect(d, "Acid_E", new Vector3(cx + walk + acidWidth * 0.5f, 0f, (z0 + z1) * 0.5f), acidSize, m);
            }
            JunkCrate(d, ctx, crates, new Vector3(-4f, 0f, -110f));
            JunkCrate(d, ctx, crates, new Vector3(5f, 0f, -76f));
            JunkCrate(d, ctx, crates, new Vector3(-97f, 0f, -92f));
            JunkCrate(d, ctx, crates, new Vector3(97f, 0f, -84f));
            clutchSpots.Add(new Vector3(0f, 0f, -94f));
        }

        /// <summary>Кислота в бассейне (прямоугольник): жжёт и замедляет; зомби обходят (NavMeshNoWalk).</summary>
        private static void CreateAcidRect(Transform parent, string name, Vector3 center, Vector2 size, PlantMaterials m)
        {
            GameObject acid = CreateBox(name, center + Vector3.up * 0.03f, new Vector3(size.x, 0.06f, size.y), m.Acid, parent);
            acid.isStatic = false;
            acid.AddComponent<NavMeshNoWalk>();
            acid.AddComponent<AcidPool>();
        }

        // ---------- Аэротенки (z −58…10): длинные бассейны, переходы, гейзеры ----------

        private static void BuildPlantAeration(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "Aeration");
            float[] bridges = { -75f, -40f, 40f, 75f };
            foreach (float zc in new[] { -40f, -6f })
            {
                float z0 = zc - 7f, z1 = zc + 7f;
                foreach (float side in new[] { -1f, 1f })
                {
                    float xa = side < 0 ? -98f : 14f, xb = side < 0 ? -14f : 98f;
                    var rimGaps = new List<(float, float)>();
                    foreach (float bx in bridges)
                    {
                        if (bx > xa && bx < xb)
                        {
                            rimGaps.Add((bx, 4f));
                        }
                    }
                    var basin = PlantChild(d, "Aerotank_" + zc + "_" + side, Vector3.zero);
                    CreateWallAlongX(basin, "Rim_S", z0, xa, xb, rimGaps.ToArray(), m.Concrete, 1f);
                    CreateWallAlongX(basin, "Rim_N", z1, xa, xb, rimGaps.ToArray(), m.Concrete, 1f);
                    CreateWallAlongZ(basin, "Rim_W", xa, z0, z1, new (float, float)[0], m.Concrete, 1f);
                    CreateWallAlongZ(basin, "Rim_E", xb, z0, z1, new (float, float)[0], m.Concrete, 1f);
                    SetLayerRecursively(basin.gameObject, IgnoreRaycastLayer);
                    // Кислота — отрезками между переходами
                    float from = xa + 0.4f;
                    var cuts = new List<float>();
                    foreach (float bx in bridges)
                    {
                        if (bx > xa && bx < xb)
                        {
                            cuts.Add(bx);
                        }
                    }
                    cuts.Add(xb + 2f);
                    foreach (float cut in cuts)
                    {
                        float to = cut - 2f - 0.4f;
                        if (to - from > 1f)
                        {
                            CreateAcidRect(d, "AeroAcid", new Vector3((from + to) * 0.5f, 0f, zc), new Vector2(to - from, 13.2f), m);
                        }
                        from = cut + 2f + 0.4f;
                    }
                    // Переходы и гейзеры на них
                    foreach (float bx in bridges)
                    {
                        if (bx <= xa || bx >= xb)
                        {
                            continue;
                        }
                        GameObject deck = CreateBox("Bridge", new Vector3(bx, 0.02f, zc), new Vector3(4f, 0.04f, 14f), m.Walkway, d);
                        Object.DestroyImmediate(deck.GetComponent<Collider>());
                        CreateGeyser(d, new Vector3(bx, 0f, zc), m);
                    }
                }
            }
            // Гейзеры по краям центрального проезда
            CreateGeyser(d, new Vector3(-10f, 0f, -40f), m);
            CreateGeyser(d, new Vector3(10f, 0f, -6f), m);
            JunkCrate(d, ctx, crates, new Vector3(-58f, 0f, -23f));
            JunkCrate(d, ctx, crates, new Vector3(58f, 0f, -23f));
            JunkCrate(d, ctx, crates, new Vector3(0f, 0f, -54f));
            JunkCrate(d, ctx, crates, new Vector3(-90f, 0f, 8f));
            clutchSpots.Add(new Vector3(-24f, 0f, -23f));
            clutchSpots.Add(new Vector3(86f, 0f, -23f));
        }

        private static void CreateGeyser(Transform parent, Vector3 position, PlantMaterials m)
        {
            var g = PlantChild(parent, "AcidGeyser", position);
            GameObject vent = CreateBox("Vent", new Vector3(0f, 0.08f, 0f), new Vector3(1.2f, 0.16f, 1.2f), m.Pipe, g);
            Object.DestroyImmediate(vent.GetComponent<Collider>());
            g.gameObject.AddComponent<AcidGeyser>().SetupInEditor(m.Telegraph, m.Hazard);
        }

        // ---------- Иловые площадки (запад, z 18…110): вязкая жижа ----------

        private static void BuildPlantSludgeBeds(Transform environment, EnvContext ctx, PlantMaterials m, System.Random rng,
            Counter crates, List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "SludgeBeds");
            int index = 0;
            for (int ix = 0; ix < 3; ix++)
            {
                for (int iz = 0; iz < 3; iz++)
                {
                    var center = new Vector3(-88f + ix * 26f, 0f, 32f + iz * 30f);
                    // Низкий бортик (0.5 м — перешагивают), внутри жижа (вязнут, не горит)
                    CreateRoomWalls(PlantChild(d, "Bed_" + (++index), center), 22f, 24f, 0.5f, rng.Next(4), 4f, m.Concrete);
                    for (int p = 0; p < 2; p++)
                    {
                        var puddle = new GameObject("Sludge_" + index + "_" + p);
                        puddle.transform.SetParent(d, false);
                        puddle.transform.localPosition = center + new Vector3(p == 0 ? -4f : 4f, 0f, p == 0 ? -4f : 4f);
                        puddle.AddComponent<OilPuddle>().SetupInEditor(4.5f, m.Hazard, new Color(0.16f, 0.22f, 0.10f),
                            new Color(0.24f, 0.32f, 0.14f), 0.45f);
                    }
                    if (rng.NextDouble() < 0.35)
                    {
                        JunkCrate(d, ctx, crates, center + new Vector3(8f, 0f, 9f));
                    }
                }
            }
            clutchSpots.Add(new Vector3(-75f, 0f, 47f));
            clutchSpots.Add(new Vector3(-49f, 0f, 92f));
        }

        // ---------- Коллекторные туннели (центр, z 18…110): лабиринт высоких стен ----------

        private static void BuildPlantTunnels(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "Tunnels");
            const float x0 = -18f, x1 = 18f, z0 = 20f, z1 = 108f, h = 3.5f;
            GameObject floor = CreateBox("TunnelFloor", new Vector3(0f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.PitFloor, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongZ(d, "Tun_W", x0, z0, z1, new[] { (45f, 3.5f), (90f, 3.5f) }, m.Concrete, h);
            CreateWallAlongZ(d, "Tun_E", x1, z0, z1, new[] { (60f, 3.5f), (98f, 3.5f) }, m.Concrete, h);
            // Зигзаг: перегородки поперёк с проходами по очереди слева и справа, позвоночник посередине
            float[] cross = { 36f, 54f, 72f, 90f };
            for (int i = 0; i < cross.Length; i++)
            {
                float gap = i % 2 == 0 ? 12f : -12f;
                CreateWallAlongX(d, "Tun_X_" + i, cross[i], x0, x1, new[] { (gap, 3.5f) }, m.Concrete, h);
            }
            CreateWallAlongZ(d, "Tun_Spine", 0f, 40f, 86f, new[] { (45f, 3.5f), (63f, 3.5f), (81f, 3.5f) }, m.Concrete, h);
            CreateWallAlongX(d, "Tun_S", z0, x0, x1, new[] { (0f, 4f) }, m.Concrete, h);
            CreateWallAlongX(d, "Tun_N", z1, x0, x1, new[] { (-6f, 4f) }, m.Concrete, h);
            JunkCrate(d, ctx, crates, new Vector3(-12f, 0f, 30f));
            JunkCrate(d, ctx, crates, new Vector3(12f, 0f, 66f));
            JunkCrate(d, ctx, crates, new Vector3(-12f, 0f, 100f));
            clutchSpots.Add(new Vector3(9f, 0f, 45f));
            clutchSpots.Add(new Vector3(-9f, 0f, 63f));
            clutchSpots.Add(new Vector3(9f, 0f, 81f));
        }

        // ---------- Склад химикатов (восток, z 18…110) ----------

        private static void BuildPlantChemicals(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "Chemicals");
            const float x0 = 26f, x1 = 70f, z0 = 24f, z1 = 72f, h = 4f;
            CreateWallAlongX(d, "Chem_S", z0, x0, x1, new[] { (48f, 4f) }, m.Building, h);
            CreateWallAlongX(d, "Chem_N", z1, x0, x1, new[] { (40f, 4f) }, m.Building, h);
            CreateWallAlongZ(d, "Chem_W", x0, z0, z1, new[] { (48f, 4f) }, m.Building, h);
            CreateWallAlongZ(d, "Chem_E", x1, z0, z1, new[] { (60f, 4f) }, m.Building, h);
            for (int i = 0; i < 4; i++)
            {
                CreateBox("Shelf_" + i, new Vector3(34f + i * 9f, 1.4f, 50f), new Vector3(1.2f, 2.8f, 30f), m.Shelf, d);
            }
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, 30f));
            JunkCrate(d, ctx, crates, new Vector3(56f, 0f, 66f));
            JunkCrate(d, ctx, crates, new Vector3(47f, 0f, 40f));
            // Двор цистерн: кислота (прострелить — лужа) и щёлочь (вид)
            CreateAcidTank(d, "AcidTank_1", new Vector3(82f, 0f, 36f), m.AcidTank, m.Hazard);
            CreateAcidTank(d, "AcidTank_2", new Vector3(92f, 0f, 52f), m.AcidTank, m.Hazard);
            CreateAcidTank(d, "AcidTank_3", new Vector3(80f, 0f, 86f), m.AcidTank, m.Hazard);
            foreach (Vector3 p in new[] { new Vector3(94f, 0f, 76f), new Vector3(92f, 0f, 100f), new Vector3(36f, 0f, 96f) })
            {
                GameObject tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tank.name = "CausticTank";
                tank.transform.SetParent(d, false);
                tank.transform.localPosition = p + Vector3.up * 2f;
                tank.transform.localScale = new Vector3(4f, 2f, 4f);
                tank.GetComponent<Renderer>().sharedMaterial = m.Caustic;
                tank.isStatic = true;
            }
            JunkCrate(d, ctx, crates, new Vector3(60f, 0f, 100f));
            clutchSpots.Add(new Vector3(58f, 0f, 86f));
        }

        // ---------- Бассейн-тайник: настоящая яма 3 м, пандус, кислота до слива ----------

        private static (StashGate gate, Transform acidSurface) BuildPlantPit(Transform environment, EnvContext ctx,
            PlantMaterials m, List<Vector3> clutchSpots)
        {
            Transform d = JunkDistrict(environment, "DrainPit");
            const float t = 0.6f, rampX0 = PitX0, rampX1 = PitX0 + 4f, rampLength = 14f;
            float midX = (PitX0 + PitX1) * 0.5f, midZ = (PitZ0 + PitZ1) * 0.5f;
            float sizeX = PitX1 - PitX0, sizeZ = PitZ1 - PitZ0;
            // Стенки ямы (от дна до земли) и парапет 1 м по краю (Ignore Raycast: пули поверх), проход — у пандуса
            CreateBox("PitWall_S", new Vector3(midX, -PitDepth * 0.5f, PitZ0 - t * 0.5f), new Vector3(sizeX + t * 2f, PitDepth, t), m.Concrete, d);
            CreateBox("PitWall_N", new Vector3(midX, -PitDepth * 0.5f, PitZ1 + t * 0.5f), new Vector3(sizeX + t * 2f, PitDepth, t), m.Concrete, d);
            CreateBox("PitWall_W", new Vector3(PitX0 - t * 0.5f, -PitDepth * 0.5f, midZ), new Vector3(t, PitDepth, sizeZ), m.Concrete, d);
            CreateBox("PitWall_E", new Vector3(PitX1 + t * 0.5f, -PitDepth * 0.5f, midZ), new Vector3(t, PitDepth, sizeZ), m.Concrete, d);
            var parapet = PlantChild(d, "Parapet", Vector3.zero);
            CreateWallAlongX(parapet, "Par_S", PitZ0 - t * 0.5f, PitX0 - t, PitX1 + t, new (float, float)[0], m.Concrete, 1f);
            CreateWallAlongX(parapet, "Par_N", PitZ1 + t * 0.5f, PitX0 - t, PitX1 + t,
                new[] { ((rampX0 + rampX1) * 0.5f, rampX1 - rampX0) }, m.Concrete, 1f);
            CreateWallAlongZ(parapet, "Par_W", PitX0 - t * 0.5f, PitZ0, PitZ1, new (float, float)[0], m.Concrete, 1f);
            CreateWallAlongZ(parapet, "Par_E", PitX1 + t * 0.5f, PitZ0, PitZ1, new (float, float)[0], m.Concrete, 1f);
            SetLayerRecursively(parapet.gameObject, IgnoreRaycastLayer);

            // Пандус вдоль западной стенки: сверху (у северного края) вниз на дно
            float slope = Mathf.Atan2(PitDepth, rampLength) * Mathf.Rad2Deg;
            float along = Mathf.Sqrt(rampLength * rampLength + PitDepth * PitDepth);
            GameObject ramp = CreateBox("Ramp", new Vector3((rampX0 + rampX1) * 0.5f, -PitDepth * 0.5f - 0.2f, PitZ1 - rampLength * 0.5f),
                new Vector3(rampX1 - rampX0, 0.4f, along), m.Walkway, d);
            ramp.transform.localRotation = Quaternion.Euler(-slope, 0f, 0f);

            // Кислота (до слива): поверхность опускается, когда насосы качают
            GameObject acid = CreateBox("PitAcid", new Vector3(midX, -0.4f, midZ), new Vector3(sizeX, 0.05f, sizeZ), m.Acid, d);
            Object.DestroyImmediate(acid.GetComponent<Collider>());
            acid.isStatic = false;

            // Решётка шлюза у входа на пандус
            var gateRoot = PlantChild(d, "PitGate", new Vector3((rampX0 + rampX1) * 0.5f, 0f, PitZ1 + t + 0.3f));
            GameObject door = CreateBox("Door", new Vector3(0f, 1.25f, 0f), new Vector3(rampX1 - rampX0 + 0.4f, 2.5f, 0.3f), m.Pipe, gateRoot);
            door.isStatic = false;
            var obstacle = door.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;
            var gate = gateRoot.gameObject.AddComponent<StashGate>();
            gate.SetRemoteInEditor(door.transform, "ui.raid.pit_flooded");

            // На дне — редкий лут
            LootTable stashLoot = SaveLootTable("LT_TreatmentPlant_Stash", 3, 4, ctx.Items,
                ("ammo_rifle_ap", 12, 24, 0.7f), ("ammo_pistol_ap", 12, 24, 0.6f), ("ammo_rifle_inc", 8, 16, 0.5f),
                ("acid_grenade", 2, 3, 0.6f), ("molotov", 2, 3, 0.6f), ("assault_rifle", 1, 1, 0.25f),
                ("rifle_fragment", 1, 2, 0.5f), ("assault_rifle_fragment", 1, 2, 0.5f), ("medkit", 1, 2, 0.6f),
                ("parts", 4, 8, 0.6f));
            var spots = new[]
            {
                new Vector3(72f, -PitDepth + 0.5f, 172f), new Vector3(80f, -PitDepth + 0.5f, 193f), new Vector3(60f, -PitDepth + 0.5f, 165f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                CreateLootCrate("StashCrate_" + (i + 1), spots[i], m.Gold, stashLoot, ctx.PickupPrefab, d);
            }
            clutchSpots.Add(new Vector3(96f, 0f, 150f));
            return (gate, acid.transform);
        }

        // ---------- Насосная со шлюзом (северо-запад) ----------

        private static void BuildPlantPumpHouse(Transform environment, EnvContext ctx, PlantMaterials m, Counter crates,
            StashGate pitGate, Transform acidSurface)
        {
            Transform d = JunkDistrict(environment, "PumpHouse");
            const float x0 = -100f, x1 = -60f, z0 = 125f, z1 = 165f, h = 4.5f;
            CreateWallAlongX(d, "Pump_S", z0, x0, x1, new[] { (-80f, 4f) }, m.Building, h);
            CreateWallAlongX(d, "Pump_N", z1, x0, x1, new (float, float)[0], m.Building, h);
            CreateWallAlongZ(d, "Pump_W", x0, z0, z1, new (float, float)[0], m.Building, h);
            CreateWallAlongZ(d, "Pump_E", x1, z0, z1, new[] { (145f, 4f) }, m.Building, h);
            for (int i = 0; i < 3; i++)
            {
                CreateBox("Pump_" + i, new Vector3(-92f, 1f, 132f + i * 10f), new Vector3(4f, 2f, 3f), m.Pipe, d);
                CreateBox("Pipe_" + i, new Vector3(-75f, 0.6f, 132f + i * 10f), new Vector3(16f, 1.2f, 0.8f), m.Pipe, d);
            }
            var sluice = PlantChild(d, "Sluice", new Vector3(-70f, 0f, 156f));
            CreateBox("Stand", new Vector3(0f, 0.8f, 0f), new Vector3(1.4f, 1.6f, 1.4f), m.Machine, sluice);
            Transform wheel = CreateValveWheel(sluice, new Vector3(0f, 1.9f, 0f), 1.3f, m.Valve);
            sluice.gameObject.AddComponent<SluiceDrain>().SetupInEditor(pitGate, acidSurface, wheel, null);
            JunkCrate(d, ctx, crates, new Vector3(-94f, 0f, 160f));
            JunkCrate(d, ctx, crates, new Vector3(-66f, 0f, 130f));
        }

        /// <summary>Центральный резервуар — арена: круглая стена с проёмом на юге, лужа за Маткой, бетонные блоки-укрытия.</summary>
        private static void BuildReservoir(Transform environment, Material concrete, Material sludge, Material hazardMat)
        {
            var reservoir = new GameObject("Reservoir").transform;
            reservoir.SetParent(environment, false);
            CreateRing(reservoir, "ReservoirWall", ReservoirCenter, ReservoirRadius, 3f, 0.8f, 56, 270f, 8f, concrete,
                withColliders: true);
            foreach (Vector3 offset in new[]
                     {
                         new Vector3(-17f, 0f, -6f), new Vector3(17f, 0f, -6f), new Vector3(-15f, 0f, 12f),
                         new Vector3(15f, 0f, 12f), new Vector3(0f, 0f, -16f), new Vector3(-8f, 0f, -10f), new Vector3(8f, 0f, -10f),
                     })
            {
                CreateBox("Block", ReservoirCenter + offset + Vector3.up * 0.7f, new Vector3(2.5f, 1.4f, 1.2f), concrete, reservoir);
            }
            CreateAcidBasin(reservoir, "ReservoirPool", ReservoirCenter + new Vector3(0f, 0f, 14f), 4f, concrete, sludge, hazardMat);
        }

        /// <summary>Кладки по карте (без Матки): выводят личинок, пока герой рядом.</summary>
        private static void CreateMapClutches(BossContext ctx, List<Vector3> spots)
        {
            ZombieAI larva = ctx.FindZombie("larva");
            Material eggMat = GetOrCreateMaterial("Matriarch_Eggs", new Color(0.88f, 0.86f, 0.62f));
            var root = new GameObject("MapClutches").transform;
            for (int i = 0; i < spots.Count; i++)
            {
                GameObject clutch = CreateEggClutch(root, "MapClutch_" + (i + 1), spots[i], null, larva, eggMat);
                var so = new SerializedObject(clutch.GetComponent<EggClutch>());
                so.FindProperty("callNoise").floatValue = 15f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void CreateAcidBasin(Transform parent, string name, Vector3 center, float radius,
            Material rim, Material sludge, Material hazardMat)
        {
            var basin = new GameObject(name).transform;
            basin.SetParent(parent, false);
            basin.localPosition = center;

            GameObject pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pool.name = "Sludge";
            Object.DestroyImmediate(pool.GetComponent<Collider>());
            pool.transform.SetParent(basin, false);
            pool.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            pool.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            pool.GetComponent<Renderer>().sharedMaterial = sludge;

            CreateRing(basin, "Rim", Vector3.zero, radius + 0.3f, 0.5f, 0.4f, 32, -1f, 0f, rim, withColliders: false);

            var hazard = new GameObject("AcidZone");
            hazard.transform.SetParent(basin, false);
            var so = new SerializedObject(hazard.AddComponent<PermanentFire>());
            so.FindProperty("radius").floatValue = radius - 0.3f;
            so.FindProperty("dps").floatValue = 8f;
            so.FindProperty("damageType").enumValueIndex = (int)DamageType.Acid;
            so.FindProperty("slow").floatValue = 0.6f;
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Кольцо из отрезков (стена резервуара, бортик). gapAngle — направление проёма в градусах (-1 — без проёма),
        /// gapHalfWidth — полуширина проёма в градусах.
        /// </summary>
        private static void CreateRing(Transform parent, string name, Vector3 center, float radius, float height,
            float thickness, int segments, float gapAngle, float gapHalfWidth, Material material, bool withColliders)
        {
            var ring = new GameObject(name).transform;
            ring.SetParent(parent, false);
            ring.localPosition = center;
            float segmentLength = 2f * Mathf.PI * radius / segments * 1.04f;
            for (int i = 0; i < segments; i++)
            {
                float angle = 360f * i / segments;
                if (gapAngle >= 0f && Mathf.Abs(Mathf.DeltaAngle(angle, gapAngle)) < gapHalfWidth)
                {
                    continue;
                }
                float rad = angle * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                GameObject seg = CreateBox(name + "_" + i, dir * radius + Vector3.up * height * 0.5f,
                    new Vector3(thickness, height, segmentLength), material, ring);
                seg.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir)); // z — по касательной
                if (!withColliders)
                {
                    Object.DestroyImmediate(seg.GetComponent<Collider>());
                }
            }
        }

        private static void CreateGroundPipe(Transform parent, string name, Vector3 center, float length, Material material)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = center + Vector3.up * 0.75f;
            p.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            p.transform.localScale = new Vector3(1.5f, length * 0.5f, 1.5f);
            p.GetComponent<Renderer>().sharedMaterial = material;
            p.isStatic = true;
        }


        // ---------- Матка ----------

        private static ZombieData GetOrCreateBossMatriarchData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossMatriarchDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_matriarch";
            data.devName = "Матка (босс)";
            data.nameKey = "enemy.boss_matriarch.name";
            data.maxHealth = 3300f; // баланс 17.12
            data.aimPriority = 1.5f;
            data.armor = 0.1f;
            data.fireMultiplier = 2f;   // огонь ×2
            data.acidMultiplier = 0f;   // кислота не берёт
            data.wanderSpeed = 1f;
            data.investigateSpeed = 1.2f;
            data.chaseSpeed = 1.4f;
            data.attackKind = ZombieAttackKind.Ranged;
            data.attackRange = 4f;
            data.attackDamage = 20f;
            data.attackCooldown = 2f;
            data.dropChance = 1f;
            data.xpReward = 300;
            data.spawnWeight = 0f;
            data.scale = 2.8f;
            data.bodyColor = new Color(0.62f, 0.68f, 0.40f);
            data.bloodColor = ZombieData.BloodColorFor(data.id);
            data.armColor = new Color(0.45f, 0.52f, 0.25f);

            AssetDatabase.CreateAsset(data, BossMatriarchDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossMatriarch(BossContext ctx)
        {
            ZombieData data = GetOrCreateBossMatriarchData();
            LootTable loot = SaveLootTable("LT_Boss_Matriarch", 3, 5, ctx.Items,
                ("molotov", 2, 3, 0.8f), ("ammo_rifle_inc", 15, 25, 0.7f), ("ammo_shotgun_inc", 10, 20, 0.7f),
                ("ammo_rifle_ap", 15, 25, 0.7f), ("acid_grenade", 2, 3, 0.6f), ("medkit", 1, 2, 0.6f),
                ("rifle_fragment", 1, 2, 0.4f), ("assault_rifle_fragment", 1, 2, 0.4f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Matriarch", data.bodyColor);
            Material sacMat = GetOrCreateMaterial("Boss_Matriarch_Sac", new Color(0.78f, 0.82f, 0.45f));
            Material mouthMat = GetOrCreateMaterial("Boss_Matriarch_Mouth", new Color(0.20f, 0.30f, 0.05f));
            Material blobMat = GetOrCreateUnlitMaterial("Boss_Matriarch_Blob", new Color(0.55f, 1f, 0.2f));
            Material eggMat = GetOrCreateMaterial("Matriarch_Eggs", new Color(0.88f, 0.86f, 0.62f));
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Matriarch");
            boss.transform.position = ReservoirCenter + new Vector3(0f, s * 0.6f, 2f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.direction = 2; // лежит вдоль Z
            capsule.radius = 0.7f * s;
            capsule.height = 2.4f * s;

            // Раздутое тело лежит, мешок на спине, пасть спереди
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(1.4f, 1.2f, 1.1f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;
            GameObject sac = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sac.name = "Sac";
            Object.DestroyImmediate(sac.GetComponent<Collider>());
            sac.transform.SetParent(boss.transform, false);
            sac.transform.localPosition = new Vector3(0f, 0.55f, -0.5f) * s;
            sac.transform.localScale = new Vector3(1.3f, 1f, 1.4f) * s;
            sac.GetComponent<Renderer>().sharedMaterial = sacMat;
            CreateVisualPart("Mouth", boss.transform, new Vector3(0f, 0.05f, 1.15f) * s,
                new Vector3(0.6f, 0.4f, 0.12f) * s, mouthMat);

            var health = boss.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s * 0.6f;
            agent.height = 1.6f * s;
            agent.radius = 0.7f * s;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 120f;
            agent.acceleration = 4f;
            agent.stoppingDistance = 0.5f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var matriarch = boss.AddComponent<BossMatriarch>();
            var so = new SerializedObject(matriarch);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "treatment_plant"; // = Data/Locations/L_TreatmentPlant.asset
            so.FindProperty("wakeRadius").floatValue = 20f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = ctx.Items.GetById("radio_decoder");
            so.FindProperty("radioPartChance").floatValue = 0.5f;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("spitPrefab").objectReferenceValue = ctx.SpitPrefab;
            so.FindProperty("blobMaterial").objectReferenceValue = blobMat;
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            so.FindProperty("larvaPrefab").objectReferenceValue = ctx.FindZombie("larva"); // роды
            so.ApplyModifiedPropertiesWithoutUndo();

            // Кладки вокруг Матки — сжечь огнём, иначе выводят личинок
            ZombieAI larva = ctx.FindZombie("larva");
            var eggsRoot = new GameObject("EggClutches").transform;
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                Vector3 position = ReservoirCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 15f;
                CreateEggClutch(eggsRoot, "EggClutch_" + (i + 1), position, matriarch, larva, eggMat);
            }

            return matriarch;
        }

        /// <summary>Кладка: mother — Матка (выводит, пока она проснулась) или null — кладка по карте (пока герой рядом).</summary>
        private static GameObject CreateEggClutch(Transform parent, string name, Vector3 position, BossBase mother,
            ZombieAI larva, Material eggMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var col = root.AddComponent<SphereCollider>();
            col.radius = 1.2f;
            col.center = new Vector3(0f, 0.6f, 0f);

            var visual = new GameObject("Eggs").transform;
            visual.SetParent(root.transform, false);
            var offsets = new[]
            {
                new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.35f, 0.2f), new Vector3(-0.5f, 0.35f, 0.4f),
                new Vector3(0.1f, 0.35f, -0.6f), new Vector3(-0.3f, 0.85f, -0.1f),
            };
            foreach (Vector3 o in offsets)
            {
                GameObject egg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                egg.name = "Egg";
                Object.DestroyImmediate(egg.GetComponent<Collider>());
                egg.transform.SetParent(visual, false);
                egg.transform.localPosition = o;
                egg.transform.localScale = new Vector3(0.6f, 0.75f, 0.6f);
                egg.GetComponent<Renderer>().sharedMaterial = eggMat;
            }

            DressEggClutch(root.transform); // шары остаются, только если модели ещё нет

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 90f;
            // Враг для автоприцела (но в последнюю очередь — зомби рядом важнее): на телефоне иначе по ней не попасть
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.FindProperty("aimPriority").floatValue = 0.35f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(root.AddComponent<EggClutch>());
            so.FindProperty("mother").objectReferenceValue = mother;
            so.FindProperty("larvaPrefab").objectReferenceValue = larva;
            so.FindProperty("visual").objectReferenceValue = visual.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }
    }
}
