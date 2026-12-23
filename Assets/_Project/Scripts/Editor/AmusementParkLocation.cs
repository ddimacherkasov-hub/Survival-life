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
    /// Локация 6 — Луна-парк, финальный босс Конферансье (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12).
    /// С юга на север: парковка и главный вход с кассами (старт) → аллея аттракционов (киоски, качели) →
    /// колесо обозрения и карусель (запад) / автодром и игровые павильоны (восток) → комната страха (манекены — часть
    /// оживает) / пруд с лодками и островом / тир — «Главный приз» (мини-игра открывает витрину-тайник) →
    /// американские горки (вагонетка ездит по кругу через район, путь подсвечивается) → цирк-шапито (арена) → радиорубка.
    /// Громкоговорители по парку сами играют марш и собирают «зрителей», пока их не прострелишь.
    /// Зомби по зонам, 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Amusement Park Scene (Конферансье).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ParkScenePath = "Assets/_Project/Scenes/Raid_AmusementPark.unity";
        private const string BossRingmasterDataPath = ZombieDataFolder + "/Z_BossRingmaster.asset";
        private const float ParkHalfWidth = 105f;   // карта 210 × 450 м
        private const float ParkHalfLength = 225f;
        private const float ParkFenceZ = -176f;
        private const float TentRadius = 26f;
        private static Vector3 TentCenter => new Vector3(0f, 0f, 176f);

        [MenuItem("Survival Life/Create Amusement Park Scene (Конферансье)")]
        public static void CreateAmusementParkScene()
        {
            var speakers = new List<Loudspeaker>();
            var mapSpeakers = new List<Loudspeaker>();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = ParkScenePath,
                Title = "Raid_AmusementPark",
                LocationId = "amusement_park",
                BuildEnvironment = ctx => BuildAmusementParkEnvironment(ctx, speakers, mapSpeakers),
                CrateLoot = items => SaveLootTable("LT_AmusementPark", 2, 3, items,
                    ("food_can", 1, 2, 0.5f), ("water", 1, 2, 0.4f), ("cloth", 1, 2, 0.4f),
                    ("bandage", 1, 2, 0.4f), ("medkit", 1, 1, 0.1f), ("grenade", 1, 1, 0.1f), ("molotov", 1, 1, 0.1f),
                    ("ammo_pistol", 6, 12, 0.5f), ("ammo_shotgun", 3, 8, 0.35f), ("ammo_rifle", 4, 10, 0.35f),
                    ("ammo_pistol_ap", 6, 12, 0.15f), ("ammo_rifle_ap", 4, 10, 0.15f), ("ammo_rifle_inc", 4, 10, 0.12f),
                    ("rifle_fragment", 1, 1, 0.05f), ("assault_rifle_fragment", 1, 1, 0.05f)), // веса — как в ассете (он главный)
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-90f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(99f, 0f, -140f),  // восток, служебный вход у аллеи
                    new Vector3(-99f, 0f, 64f),   // запад, за комнатой страха
                    new Vector3(99f, 0f, 100f),   // восток, за горками
                    new Vector3(10f, 0f, 218f),   // за радиорубкой (финал)
                },
                // Только для засады рейдеров: зомби живут по зонам
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -195f), new Vector3(60f, 0f, -195f), new Vector3(0f, 0f, -140f),
                    new Vector3(-60f, 0f, -60f), new Vector3(60f, 0f, -60f), new Vector3(0f, 0f, -60f),
                    new Vector3(-60f, 0f, 40f), new Vector3(0f, 0f, 60f), new Vector3(60f, 0f, 50f),
                    new Vector3(-60f, 0f, 110f), new Vector3(60f, 0f, 110f), new Vector3(-60f, 0f, 190f),
                },
                Zones = new[]
                {
                    JunkZone("ParkEntrance", new Vector3(0f, 0f, -200f), new Vector2(200f, 44f), 6, 2, 3),
                    JunkZone("Alley", new Vector3(0f, 0f, -142f), new Vector2(200f, 60f), 12, 2, 4),
                    JunkZone("WheelSide", new Vector3(-60f, 0f, -62f), new Vector2(84f, 80f), 12, 2, 4),
                    JunkZone("RidesSide", new Vector3(60f, 0f, -62f), new Vector2(84f, 80f), 12, 2, 4),
                    JunkZone("MidAlley", new Vector3(0f, 0f, -62f), new Vector2(32f, 80f), 6, 2, 3),
                    JunkZone("FearSide", new Vector3(-66f, 0f, 30f), new Vector2(76f, 70f), 10, 2, 4),
                    JunkZone("PondSide", new Vector3(-4f, 0f, 30f), new Vector2(48f, 70f), 6, 2, 3),
                    JunkZone("GallerySide", new Vector3(62f, 0f, 30f), new Vector2(80f, 70f), 8, 2, 4),
                    JunkZone("CoasterWest", new Vector3(-55f, 0f, 100f), new Vector2(100f, 50f), 10, 2, 4),
                    JunkZone("CoasterEast", new Vector3(55f, 0f, 100f), new Vector2(100f, 50f), 10, 2, 4),
                    JunkZone("TentWest", new Vector3(-72f, 0f, 180f), new Vector2(60f, 80f), 6, 2, 3),
                    JunkZone("TentEast", new Vector3(72f, 0f, 180f), new Vector2(60f, 80f), 6, 2, 3),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "runner", "police", "brute", "spitter", "armored", "charred", "animator" },
                NavMeshSize = new Vector3(ParkHalfWidth * 2f + 4f, 12f, ParkHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx =>
                {
                    BossBase ringmaster = BuildBossRingmaster(ctx, speakers);
                    SetupParkSpeakersAndMannequins(ctx, mapSpeakers);
                    return ringmaster;
                },
            });
        }

        /// <summary>Материалы Луна-парка.</summary>
        private class ParkMaterials
        {
            public Material Ground, Path, Fence, Red, White, Yellow, Blue, Steel, Dark, Wood, Water, Swan, Rail, Cart,
                Telegraph, Gold, Target, Clown, Nose;
        }

        private static void BuildAmusementParkEnvironment(EnvContext ctx, List<Loudspeaker> speakers,
            List<Loudspeaker> mapSpeakers)
        {
            var environment = new GameObject("Environment").transform;
            var m = new ParkMaterials
            {
                Ground = GetOrCreateMaterial("Park_Ground", new Color(0.36f, 0.42f, 0.30f)),
                Path = GetOrCreateMaterial("Park_Path", new Color(0.55f, 0.50f, 0.42f)),
                Fence = GetOrCreateMaterial("Park_Fence", new Color(0.30f, 0.28f, 0.32f)),
                Red = GetOrCreateMaterial("Park_Red", new Color(0.80f, 0.18f, 0.18f)),
                White = GetOrCreateMaterial("Park_White", new Color(0.92f, 0.90f, 0.86f)),
                Yellow = GetOrCreateMaterial("Park_Yellow", new Color(0.95f, 0.80f, 0.25f)),
                Blue = GetOrCreateMaterial("Park_Blue", new Color(0.25f, 0.45f, 0.80f)),
                Steel = GetOrCreateMaterial("Park_Steel", new Color(0.55f, 0.57f, 0.60f)),
                Dark = GetOrCreateMaterial("Park_Dark", new Color(0.08f, 0.07f, 0.10f)),
                Wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f)),
                Water = GetOrCreateUnlitMaterial("Park_PondWater", new Color(0.22f, 0.36f, 0.42f)),
                Swan = GetOrCreateMaterial("Park_Swan", new Color(0.95f, 0.95f, 0.92f)),
                Rail = GetOrCreateMaterial("Park_CoasterRail", new Color(0.42f, 0.20f, 0.55f)),
                Cart = GetOrCreateMaterial("Boss_Ringmaster_Cart", new Color(0.90f, 0.20f, 0.20f)),
                Telegraph = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f)),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Target = GetOrCreateUnlitMaterial("Park_Target", new Color(0.95f, 0.25f, 0.2f)),
                Clown = GetOrCreateMaterial("Park_Mannequin", new Color(0.88f, 0.84f, 0.80f)),
                Nose = GetOrCreateUnlitMaterial("Park_ClownNose", new Color(1f, 0.15f, 0.1f)),
            };
            var rng = new System.Random(6006); // одинаковая карта у обоих

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(ParkHalfWidth * 0.2f, 1f, ParkHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = m.Ground;
            groundGo.isStatic = true;
            GameObject alley = CreateBox("MainAlley", new Vector3(0f, 0.005f, -70f), new Vector3(10f, 0.01f, 210f), m.Path, environment);
            Object.DestroyImmediate(alley.GetComponent<Collider>());

            float w = ParkHalfWidth, l = ParkHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);

            var crates = new Counter();
            BuildParkEntrance(environment, ctx, m, rng, crates);
            BuildParkAlley(environment, ctx, m, rng, crates, mapSpeakers);
            BuildParkWheelSide(environment, ctx, m, crates, mapSpeakers);
            BuildParkRidesSide(environment, ctx, m, rng, crates, mapSpeakers);
            BuildParkFearHouse(environment, ctx, m, rng, crates);
            BuildParkPond(environment, ctx, m, crates);
            BuildParkGallery(environment, ctx, m, crates);
            BuildParkCoaster(environment, ctx, m, crates, mapSpeakers);
            Transform tentDistrict = JunkDistrict(environment, "CircusTent");
            BuildCircusTent(tentDistrict, ctx, m.Red, m.White, m.Yellow, m.Steel, speakers);
            BuildRadioRoom(environment, ctx, m.Steel, m.Dark);

            var dividers = new GameObject("Dividers").transform;
            dividers.SetParent(environment, false);
            CreateWallAlongX(dividers, "Divider_Wheel", -108f, -w, w,
                new[] { (-88f, 8f), (-40f, 8f), (0f, 12f), (40f, 8f), (88f, 8f) }, m.Fence, 2f);
            CreateWallAlongX(dividers, "Divider_Fear", -16f, -w, w,
                new[] { (-90f, 8f), (-45f, 8f), (0f, 12f), (45f, 8f), (90f, 8f) }, m.Fence, 2f);
            CreateWallAlongX(dividers, "Divider_Coaster", 70f, -w, w,
                new[] { (-85f, 8f), (-40f, 8f), (0f, 12f), (40f, 8f), (85f, 8f) }, m.Fence, 2f);
            CreateWallAlongX(dividers, "Divider_Tent", 134f, -w, w,
                new[] { (-80f, 8f), (-30f, 8f), (0f, 12f), (30f, 8f), (80f, 8f) }, m.Fence, 2f);

            DressAmusementPark(environment); // модели, земля, свет (AmusementParkModels.cs)

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("molotov", 4, new Vector3(-3f, 0.35f, -212f)),
                ("grenade", 4, new Vector3(-4.5f, 0.35f, -212f)),
                ("rifle", 1, new Vector3(-6f, 0.35f, -212f)),
                ("ammo_rifle", 40, new Vector3(-7.5f, 0.35f, -212f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -212f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -212f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            Debug.Log("[Survival Life] Луна-парк: ящиков " + crates.Value + ", громкоговорителей в парке " + mapSpeakers.Count + ".");
        }

        private static Transform ParkChild(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static void ClearStatic(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
            }
        }

        // ---------- Парковка и главный вход (старт, z −225…−176) ----------

        private static void BuildParkEntrance(Transform environment, EnvContext ctx, ParkMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "ParkEntrance");
            Material[] cars = { m.Blue, m.Red, m.Yellow, m.Steel };
            int index = 0;
            foreach (float z in new[] { -200f, -190f })
            {
                for (float x = -95f; x <= 95f; x += 7f)
                {
                    if (Mathf.Abs(x) < 14f || rng.NextDouble() < 0.35)
                    {
                        continue;
                    }
                    CreateCar(d, new Vector3(x, 0f, z), ((float)rng.NextDouble() - 0.5f) * 16f, cars[index % cars.Length], false, 700 + index);
                    index++;
                }
            }
            // Ограда парка с главными воротами, арка, кассы, турникеты
            float w = ParkHalfWidth;
            CreateWallAlongX(d, "ParkFence", ParkFenceZ, -w, w, new[] { (0f, 10f), (-70f, 4f), (70f, 4f) }, m.Fence, 2f);
            CreateBox("Gate_L", new Vector3(-5.5f, 3.5f, ParkFenceZ), new Vector3(1.2f, 7f, 1.2f), m.Red, d);
            CreateBox("Gate_R", new Vector3(5.5f, 3.5f, ParkFenceZ), new Vector3(1.2f, 7f, 1.2f), m.Red, d);
            GameObject arch = CreateBox("Gate_Arch", new Vector3(0f, 7.3f, ParkFenceZ), new Vector3(12f, 1.4f, 1.2f), m.Yellow, d);
            Object.DestroyImmediate(arch.GetComponent<Collider>());
            CreateKiosk(d, "TicketBooth_L", new Vector3(-14f, 0f, -182f), m.Red, m.White);
            CreateKiosk(d, "TicketBooth_R", new Vector3(14f, 0f, -182f), m.Blue, m.White);
            for (int i = 0; i < 4; i++)
            {
                CreateBox("Turnstile_" + i, new Vector3(-3f + i * 2f, 0.5f, ParkFenceZ - 2f), new Vector3(0.4f, 1f, 1.2f), m.Steel, d);
            }
            JunkCrate(d, ctx, crates, new Vector3(-22f, 0f, -210f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, -186f));
            JunkCrate(d, ctx, crates, new Vector3(-80f, 0f, -184f));
        }

        // ---------- Аллея аттракционов (z −172…−112) ----------

        private static void BuildParkAlley(Transform environment, EnvContext ctx, ParkMaterials m, System.Random rng,
            Counter crates, List<Loudspeaker> mapSpeakers)
        {
            Transform d = JunkDistrict(environment, "Alley");
            Material[] colors = { m.Red, m.Blue, m.Yellow };
            int k = 0;
            for (float z = -166f; z <= -118f; z += 12f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var pos = new Vector3(side * (10f + (float)rng.NextDouble() * 4f), 0f, z);
                    CreateKiosk(d, "Kiosk_" + (++k), pos, colors[k % 3], m.White);
                    if (k % 2 == 0)
                    {
                        JunkCrate(d, ctx, crates, pos + new Vector3(side * 2.8f, 0f, -0.5f));
                    }
                }
            }
            // Качели-лодочки (запад) и тележки (восток)
            var swings = ParkChild(d, "SwingBoats", new Vector3(-60f, 0f, -142f));
            for (int i = 0; i < 4; i++)
            {
                CreateBox("Frame_" + i, new Vector3(-9f + i * 6f, 2.5f, 0f), new Vector3(0.4f, 5f, 4f), m.Steel, swings);
                CreateBox("Boat_" + i, new Vector3(-6f + i * 6f, 1f, 0f), new Vector3(1.6f, 1f, 3f), colors[i % 3], swings);
            }
            for (int i = 0; i < 5; i++)
            {
                CreateBox("FoodCart_" + i, new Vector3(40f + i * 11f, 0.7f, -150f + (i % 2) * 14f), new Vector3(2f, 1.4f, 1.2f), colors[i % 3], d);
            }
            JunkCrate(d, ctx, crates, new Vector3(-80f, 0f, -128f));
            JunkCrate(d, ctx, crates, new Vector3(84f, 0f, -164f));
            mapSpeakers.Add(CreateLoudspeaker(d, "ParkSpeaker_Alley", new Vector3(6f, 0f, -130f), m.Steel, m.Yellow));
        }

        // ---------- Колесо обозрения и карусель (запад, z −104…−20) ----------

        private static void BuildParkWheelSide(Transform environment, EnvContext ctx, ParkMaterials m, Counter crates,
            List<Loudspeaker> mapSpeakers)
        {
            Transform d = JunkDistrict(environment, "WheelSide");
            BuildFerrisWheel(d, new Vector3(-62f, 0f, -80f), m.Steel, m.Red, m.White);
            d.Find("FerrisWheel").localScale = new Vector3(1.6f, 1.6f, 1.6f); // большое — ориентир на всю карту

            BuildCarousel(d, new Vector3(-50f, 0f, -40f), m.Red, m.Yellow, m.White, m.Wood);
            Transform carousel = d.Find("Carousel");
            ClearStatic(carousel);
            var horses = new List<Transform>();
            foreach (Transform child in carousel)
            {
                if (child.name.StartsWith("Horse_"))
                {
                    horses.Add(child);
                    var rb = child.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    child.gameObject.AddComponent<NavMeshObstacle>().carving = false; // не в запечённую карту
                }
            }
            Transform lever = CreateLever(d, new Vector3(-40f, 0f, -48f), m);
            carousel.gameObject.AddComponent<ParkRide>().SetupCarouselInEditor(lever, carousel, horses.ToArray());

            JunkCrate(d, ctx, crates, new Vector3(-90f, 0f, -96f));
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, -70f));
            JunkCrate(d, ctx, crates, new Vector3(-90f, 0f, -30f));
            mapSpeakers.Add(CreateLoudspeaker(d, "ParkSpeaker_Wheel", new Vector3(-40f, 0f, -90f), m.Steel, m.Yellow));
        }

        /// <summary>Рубильник аттракциона: стойка с рычагом (вид).</summary>
        private static Transform CreateLever(Transform parent, Vector3 position, ParkMaterials m)
        {
            var root = ParkChild(parent, "RideLever", position);
            CreateBox("Box", new Vector3(0f, 0.7f, 0f), new Vector3(0.8f, 1.4f, 0.5f), m.Steel, root);
            GameObject handle = CreateBox("Handle", new Vector3(0f, 1.6f, 0f), new Vector3(0.12f, 0.8f, 0.12f), m.Red, root);
            Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.isStatic = false;
            root.gameObject.isStatic = false;
            return root;
        }

        // ---------- Автодром и игровые павильоны (восток, z −104…−20) ----------

        private static void BuildParkRidesSide(Transform environment, EnvContext ctx, ParkMaterials m, System.Random rng,
            Counter crates, List<Loudspeaker> mapSpeakers)
        {
            Transform d = JunkDistrict(environment, "RidesSide");
            // Автодром: бортик 1 м (стреляешь поверх, зомби заходят через проходы), без крыши
            var arena = ParkChild(d, "BumperCars", new Vector3(60f, 0f, -78f));
            const float hx = 16f, hz = 12f;
            CreateWallAlongX(arena, "Rim_S", -hz, -hx, hx, new[] { (-8f, 4f) }, m.Fence, 1f);
            CreateWallAlongX(arena, "Rim_N", hz, -hx, hx, new[] { (8f, 4f) }, m.Fence, 1f);
            CreateWallAlongZ(arena, "Rim_W", -hx, -hz, hz, new[] { (0f, 4f) }, m.Fence, 1f);
            CreateWallAlongZ(arena, "Rim_E", hx, -hz, hz, new (float, float)[0], m.Fence, 1f);
            SetLayerRecursively(arena.gameObject, IgnoreRaycastLayer);
            Material[] colors = { m.Red, m.Blue, m.Yellow };
            var cars = new List<Transform>();
            for (int i = 0; i < 10; i++)
            {
                var p = new Vector3((float)rng.NextDouble() * 24f - 12f, 0.5f, (float)rng.NextDouble() * 16f - 8f);
                GameObject car = CreateBox("BumperCar_" + i, p, new Vector3(1.4f, 1f, 2.2f), colors[i % 3], arena);
                car.layer = 0;
                car.isStatic = false;
                var rb = car.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                car.AddComponent<NavMeshObstacle>().carving = false; // не в запечённую карту, зомби обходят на ходу
                cars.Add(car.transform);
            }
            Transform lever = CreateLever(d, new Vector3(40f, 0f, -78f), m);
            arena.gameObject.AddComponent<ParkRide>().SetupBumperInEditor(lever, cars.ToArray(), new Vector2(hx - 1.5f, hz - 1.5f));

            // Игровые павильоны: ряды автоматов
            var arcade = ParkChild(d, "Arcade", new Vector3(62f, 0f, -38f));
            CreateRoomWalls(arcade, 30f, 18f, 3.5f, 0, 4f, m.Dark);
            for (int i = 0; i < 6; i++)
            {
                CreateBox("Machine_" + i, new Vector3(-11f + i * 4.4f, 1f, 6f), new Vector3(1.4f, 2f, 1.2f), colors[i % 3], arcade);
                CreateBox("MachineB_" + i, new Vector3(-11f + i * 4.4f, 1f, -1f), new Vector3(1.4f, 2f, 1.2f), colors[(i + 1) % 3], arcade);
            }
            JunkCrate(arcade, ctx, crates, new Vector3(10f, 0f, 3f));
            JunkCrate(arcade, ctx, crates, new Vector3(-12f, 0f, 2.5f));
            JunkCrate(d, ctx, crates, new Vector3(92f, 0f, -100f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, -30f));
            mapSpeakers.Add(CreateLoudspeaker(d, "ParkSpeaker_Rides", new Vector3(36f, 0f, -56f), m.Steel, m.Yellow));
        }

        // ---------- Комната страха (запад, z −12…66): тёмный лабиринт, манекены ----------

        private static void BuildParkFearHouse(Transform environment, EnvContext ctx, ParkMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "FearHouse");
            const float x0 = -100f, x1 = -32f, z0 = -6f, z1 = 60f, h = 3.8f;
            GameObject floor = CreateBox("DarkFloor", new Vector3((x0 + x1) * 0.5f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.Dark, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongX(d, "Fear_S", z0, x0, x1, new[] { (-40f, 3f) }, m.Dark, h);
            CreateWallAlongX(d, "Fear_N", z1, x0, x1, new[] { (-92f, 3f) }, m.Dark, h);
            CreateWallAlongZ(d, "Fear_W", x0, z0, z1, new (float, float)[0], m.Dark, h);
            CreateWallAlongZ(d, "Fear_E", x1, z0, z1, new[] { (30f, 3f) }, m.Dark, h);
            // Лабиринт: коридоры змейкой, проходы попеременно
            float[] rows = { 6f, 18f, 30f, 42f };
            for (int i = 0; i < rows.Length; i++)
            {
                float gap = i % 2 == 0 ? x1 - 6f : x0 + 6f;
                CreateWallAlongX(d, "Maze_" + i, rows[i], x0, x1, new[] { (gap, 3.5f), ((x0 + x1) * 0.5f, 3f) }, m.Dark, h);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = x0 + 10f + i * 10f;
                float z = rows[i % rows.Length] + 6f;
                CreateWallAlongZ(d, "MazeCol_" + i, x, z - 4f, z + 4f, new (float, float)[0], m.Dark, h);
            }
            // Манекены-клоуны: часть — спящие зомби в костюмах
            for (int i = 0; i < 18; i++)
            {
                var p = new Vector3(x0 + 4f + (float)rng.NextDouble() * (x1 - x0 - 8f), 0f, z0 + 3f + (float)rng.NextDouble() * (z1 - z0 - 6f));
                CreateMannequin(d, "Mannequin_" + i, p, (float)rng.NextDouble() * 360f, m);
            }
            for (int i = 0; i < 5; i++)
            {
                var p = new Vector3(x0 + 5f + (float)rng.NextDouble() * (x1 - x0 - 10f), 0f, z0 + 5f + i * 12f);
                JunkCrate(d, ctx, crates, p);
            }
        }

        /// <summary>Манекен-клоун (BodyBag в режиме манекена): живой или нет — решается в рейде.</summary>
        private static void CreateMannequin(Transform parent, string name, Vector3 position, float angle, ParkMaterials m)
        {
            var root = ParkChild(parent, name, position);
            root.localRotation = Quaternion.Euler(0f, angle, 0f);
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.35f;
            col.height = 1.9f;
            col.center = new Vector3(0f, 0.95f, 0f);
            var visual = new GameObject("Clown").transform;
            visual.SetParent(root, false);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.75f, 0.45f);
            body.GetComponent<Renderer>().sharedMaterial = m.Red;
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(visual, false);
            head.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            head.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            head.GetComponent<Renderer>().sharedMaterial = m.Clown;
            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nose.name = "Nose";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(visual, false);
            nose.transform.localPosition = new Vector3(0f, 1.7f, 0.23f);
            nose.transform.localScale = new Vector3(0.12f, 0.12f, 0.12f);
            nose.GetComponent<Renderer>().sharedMaterial = m.Nose;
            root.gameObject.AddComponent<BodyBag>().SetupMannequinInEditor(visual, 0.35f);
        }

        // ---------- Пруд с лодками и островом (центр, z −12…66) ----------

        /// <summary>Вода с преградами и бортик. Отдельно от пруда: меню Dress Amusement Park обновляет их и в сцене, собранной раньше.</summary>
        private static void BuildPondWater(Transform d, Material waterMat, Material rimMat)
        {
            var c = new Vector3(-4f, 0f, 26f);
            const float hx = 20f, hz = 22f, islandHx = 6f, islandHz = 5f, bridgeHalf = 1.5f;
            // Вода — по ней не ходят: только мостки к острову. Невидимые преграды на воде (пули летят поверх — слой
            // Ignore Raycast; NavMesh там нет)
            GameObject water = CreateBox("Water", c + Vector3.up * 0.03f, new Vector3(hx * 2f, 0.06f, hz * 2f), waterMat, d);
            Object.DestroyImmediate(water.GetComponent<Collider>());
            var blocks = new (float x0, float x1, float z0, float z1)[]
            {
                (-hx, -islandHx, -hz, hz), (islandHx, hx, -hz, hz),                          // по бокам от острова
                (-islandHx, -bridgeHalf, -hz, -islandHz), (bridgeHalf, islandHx, -hz, -islandHz), // у южных мостков
                (-islandHx, -bridgeHalf, islandHz, hz), (bridgeHalf, islandHx, islandHz, hz),     // у северных мостков
            };
            var waterBlocks = ParkChild(d, "WaterBlocks", c);
            foreach (var b in blocks)
            {
                GameObject block = new GameObject("WaterBlock");
                block.transform.SetParent(waterBlocks, false);
                block.transform.localPosition = new Vector3((b.x0 + b.x1) * 0.5f, 1f, (b.z0 + b.z1) * 0.5f);
                var col = block.AddComponent<BoxCollider>();
                col.size = new Vector3(b.x1 - b.x0, 2f, b.z1 - b.z0);
                block.layer = IgnoreRaycastLayer;
                block.isStatic = true;
                block.AddComponent<NavMeshNoWalk>();
            }
            // Низкий бортик с проходами к мосткам (юг и север)
            var rim = ParkChild(d, "PondRim", Vector3.zero);
            CreateWallAlongX(rim, "Rim_S", c.z - hz - 0.3f, c.x - hx - 0.3f, c.x + hx + 0.3f, new[] { (c.x, 3f) }, rimMat, 0.35f);
            CreateWallAlongX(rim, "Rim_N", c.z + hz + 0.3f, c.x - hx - 0.3f, c.x + hx + 0.3f, new[] { (c.x, 3f) }, rimMat, 0.35f);
            CreateWallAlongZ(rim, "Rim_W", c.x - hx - 0.3f, c.z - hz, c.z + hz, new (float, float)[0], rimMat, 0.35f);
            CreateWallAlongZ(rim, "Rim_E", c.x + hx + 0.3f, c.z - hz, c.z + hz, new (float, float)[0], rimMat, 0.35f);
        }

        private static void BuildParkPond(Transform environment, EnvContext ctx, ParkMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Pond");
            var c = new Vector3(-4f, 0f, 26f);
            const float hx = 20f, hz = 22f;
            BuildPondWater(d, m.Water, m.Steel);
            const float islandHx = 6f, islandHz = 5f;
            // Остров посередине с беседкой и лутом, мостки с юга и севера
            GameObject island = CreateBox("Island", c + Vector3.up * 0.08f, new Vector3(islandHx * 2f, 0.16f, islandHz * 2f), m.Ground, d);
            Object.DestroyImmediate(island.GetComponent<Collider>());
            foreach (float dz in new[] { -1f, 1f })
            {
                GameObject bridge = CreateBox("Bridge", c + new Vector3(0f, 0.1f, dz * (5f + (hz - 5f) * 0.5f)),
                    new Vector3(3f, 0.2f, hz - 5f), m.Wood, d);
                Object.DestroyImmediate(bridge.GetComponent<Collider>());
            }
            foreach (Vector3 p in new[] { new Vector3(-3f, 0f, -2f), new Vector3(3f, 0f, -2f), new Vector3(-3f, 0f, 2f), new Vector3(3f, 0f, 2f) })
            {
                CreateBox("GazeboPost", c + p + Vector3.up * 1.3f, new Vector3(0.25f, 2.6f, 0.25f), m.Wood, d);
            }
            GameObject gRoof = CreateBox("GazeboRoof", c + Vector3.up * 2.75f, new Vector3(7.5f, 0.3f, 5.5f), m.Red, d);
            Object.DestroyImmediate(gRoof.GetComponent<Collider>());
            JunkCrate(d, ctx, crates, c + new Vector3(-1.5f, 0f, 0f));
            JunkCrate(d, ctx, crates, c + new Vector3(1.5f, 0f, 0f));
            // Лодки-лебеди — укрытия на воде
            foreach (Vector3 p in new[] { new Vector3(-12f, 0f, -12f), new Vector3(12f, 0f, -8f), new Vector3(-10f, 0f, 14f), new Vector3(13f, 0f, 13f) })
            {
                var swan = ParkChild(d, "SwanBoat", c + p);
                CreateBox("Hull", new Vector3(0f, 0.5f, 0f), new Vector3(1.8f, 1f, 2.6f), m.Swan, swan);
                GameObject neck = CreateBox("Neck", new Vector3(0f, 1.4f, 1f), new Vector3(0.3f, 1.2f, 0.3f), m.Swan, swan);
                Object.DestroyImmediate(neck.GetComponent<Collider>());
            }
        }

        // ---------- Тир — «Главный приз» (восток, z −12…66) ----------

        private static void BuildParkGallery(Transform environment, EnvContext ctx, ParkMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Gallery");
            var g = ParkChild(d, "ShootingGallery", new Vector3(40f, 0f, 20f));
            // Стойка низкая (0.7 м — пули летят над ней на 0.9 м), задняя стенка и бока
            CreateBox("Counter", new Vector3(0f, 0.35f, -1f), new Vector3(12f, 0.7f, 1f), m.Wood, g);
            CreateBox("BackWall", new Vector3(0f, 1.75f, 6f), new Vector3(12f, 3.5f, 0.4f), m.Red, g);
            CreateBox("Side_L", new Vector3(-6f, 1.75f, 2.5f), new Vector3(0.4f, 3.5f, 7f), m.Red, g);
            CreateBox("Side_R", new Vector3(6f, 1.75f, 2.5f), new Vector3(0.4f, 3.5f, 7f), m.Red, g);
            GameObject awning = CreateBox("Awning", new Vector3(0f, 3.7f, 2.5f), new Vector3(12.6f, 0.3f, 7.4f), m.Yellow, g);
            Object.DestroyImmediate(awning.GetComponent<Collider>());
            var slots = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                slots.Add(new Vector3(-4.9f + i * 1.4f, 1.05f, 4.5f + (i % 2) * 0.6f));
            }

            // Витрина главных призов (тайник) — восточнее, ворота на западной стене
            var spec = new StashSpec
            {
                X0 = 54f, X1 = 78f, Z0 = 8f, Z1 = 34f, GateZ = 20f, Height = 3f,
                Wall = m.Yellow, Door = m.Red, Gold = m.Gold,
                RemoteNotice = "ui.raid.gallery_locked",
                LootName = "LT_ShootingGallery_Prize",
                Loot = new (string, int, int, float)[]
                {
                    ("assault_rifle", 1, 1, 0.35f), ("uzi_dual", 1, 1, 0.35f), ("rifle", 1, 1, 0.3f), ("shotgun", 1, 1, 0.3f),
                    ("ammo_rifle_ap", 15, 30, 0.7f), ("ammo_pistol_ap", 20, 40, 0.7f), ("ammo_rifle_inc", 10, 20, 0.5f),
                    ("ammo_shotgun_inc", 10, 20, 0.5f), ("rifle_fragment", 1, 2, 0.5f), ("assault_rifle_fragment", 1, 2, 0.5f),
                    ("grenade", 2, 3, 0.5f), ("medkit", 1, 2, 0.4f),
                },
                Crates = new[] { new Vector3(70f, 0f, 28f), new Vector3(72f, 0f, 14f), new Vector3(62f, 0f, 22f) },
            };
            StashGate prize = BuildStashCompound(d, ctx, new List<Vector3>(), spec);
            g.gameObject.AddComponent<ShootingGalleryGame>().SetupInEditor(prize, slots.ToArray(), m.Target);
            // Стенд с правилами — у стойки (вид)
            CreateBox("Sign", new Vector3(47.5f, 1.4f, 18f), new Vector3(0.2f, 1.8f, 1.6f), m.Yellow, d);

            JunkCrate(d, ctx, crates, new Vector3(92f, 0f, 0f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, 50f));
            JunkCrate(d, ctx, crates, new Vector3(90f, 0f, 56f));
        }

        // ---------- Американские горки (z 74…130) ----------

        private static void BuildParkCoaster(Transform environment, EnvContext ctx, ParkMaterials m, Counter crates,
            List<Loudspeaker> mapSpeakers)
        {
            Transform d = JunkDistrict(environment, "Coaster");
            var loop = new[]
            {
                new Vector3(-90f, 0f, 84f), new Vector3(-90f, 0f, 120f), new Vector3(-45f, 0f, 128f), new Vector3(0f, 0f, 104f),
                new Vector3(45f, 0f, 128f), new Vector3(90f, 0f, 120f), new Vector3(90f, 0f, 82f), new Vector3(45f, 0f, 92f),
                new Vector3(0f, 0f, 78f), new Vector3(-45f, 0f, 92f),
            };
            // Рельсы (вид, без коллайдеров — путь по земле, переходить можно)
            for (int i = 0; i < loop.Length; i++)
            {
                Vector3 a = loop[i], b = loop[(i + 1) % loop.Length];
                Vector3 dir = b - a;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * 0.75f;
                foreach (float s in new[] { -1f, 1f })
                {
                    GameObject rail = CreateBox("Rail", (a + b) * 0.5f + side * s + Vector3.up * 0.08f,
                        new Vector3(0.18f, 0.16f, dir.magnitude), m.Rail, d);
                    rail.transform.localRotation = Quaternion.LookRotation(dir);
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                }
            }
            // Станция (навес) у первой точки
            var station = ParkChild(d, "Station", loop[0] + new Vector3(-4f, 0f, 0f));
            CreateBox("Platform", new Vector3(0f, 0.3f, 0f), new Vector3(3f, 0.6f, 12f), m.Wood, station);
            GameObject roof = CreateBox("Roof", new Vector3(1.5f, 3.6f, 0f), new Vector3(6f, 0.3f, 13f), m.Red, station);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            // Вагонетка
            var cartRoot = new GameObject("CoasterCart").transform;
            cartRoot.SetParent(d, false);
            GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
            car.name = "Car";
            Object.DestroyImmediate(car.GetComponent<Collider>());
            car.transform.SetParent(cartRoot, false);
            car.transform.localScale = new Vector3(1.9f, 1.3f, 3.2f);
            car.GetComponent<Renderer>().sharedMaterial = m.Cart;
            d.gameObject.AddComponent<ParkCoaster>().SetupInEditor(loop, cartRoot, m.Telegraph);

            JunkCrate(d, ctx, crates, new Vector3(-70f, 0f, 104f));
            JunkCrate(d, ctx, crates, new Vector3(0f, 0f, 92f));
            JunkCrate(d, ctx, crates, new Vector3(70f, 0f, 106f));
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, 120f));
            mapSpeakers.Add(CreateLoudspeaker(d, "ParkSpeaker_Coaster", new Vector3(20f, 0f, 112f), m.Steel, m.Yellow));
            mapSpeakers.Add(CreateLoudspeaker(d, "ParkSpeaker_Fear", new Vector3(-28f, 0f, 74f), m.Steel, m.Yellow));
        }

        /// <summary>Громкоговорители в парке (играют сами) и манекены комнаты страха — префабы есть только на шаге босса.</summary>
        private static void SetupParkSpeakersAndMannequins(BossContext ctx, List<Loudspeaker> mapSpeakers)
        {
            var spectators = new List<ZombieAI>();
            foreach (string id in new[] { "walker", "runner", "animator" })
            {
                ZombieAI z = ctx.FindZombie(id);
                if (z != null)
                {
                    spectators.Add(z);
                }
            }
            Material confettiMat = GetOrCreateConfettiMaterial();
            foreach (Loudspeaker speaker in mapSpeakers)
            {
                var so = new SerializedObject(speaker);
                SerializedProperty list = so.FindProperty("spectatorPrefabs");
                list.arraySize = spectators.Count;
                for (int i = 0; i < spectators.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = spectators[i];
                }
                so.FindProperty("spectatorsPerMarch").intValue = 1;
                so.FindProperty("autoInterval").floatValue = 28f;
                so.FindProperty("autoRange").floatValue = 45f;
                so.FindProperty("confettiMaterial").objectReferenceValue = confettiMat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            ZombieAI mannequinZombie = ctx.FindZombie("animator") ?? ctx.FindZombie("walker");
            foreach (BodyBag bag in Object.FindObjectsByType<BodyBag>())
            {
                bag.SetPrefabInEditor(mannequinZombie);
                EditorUtility.SetDirty(bag);
            }
        }

        /// <summary>Радиорубка за шапито — финал истории: отсюда Конферансье крутил запись «здесь безопасно».</summary>
        private static void BuildRadioRoom(Transform parent, EnvContext ctx, Material steel, Material dark)
        {
            Transform room = JunkDistrict(parent, "RadioRoom");
            Vector3 c = TentCenter + new Vector3(0f, 0f, TentRadius + 12f);
            CreateBox("RadioRoom_Body", c + new Vector3(-6f, 2f, 0f), new Vector3(10f, 4f, 6f), dark, room);
            GameObject mast = CreateBox("RadioMast", c + new Vector3(-9f, 7f, 1f), new Vector3(0.3f, 10f, 0.3f), steel, room);
            Object.DestroyImmediate(mast.GetComponent<Collider>());
            CreateLootCrate("Crate_Radio", c + new Vector3(1f, 0.5f, -3f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, room);
        }

        private static void CreateKiosk(Transform parent, string name, Vector3 position, Material roof, Material body)
        {
            var k = new GameObject(name).transform;
            k.SetParent(parent, false);
            k.localPosition = position;
            CreateBox("Body", new Vector3(0f, 1.2f, 0f), new Vector3(2.6f, 2.4f, 2.6f), body, k);
            GameObject r = CreateBox("Roof", new Vector3(0f, 2.6f, 0f), new Vector3(3.2f, 0.4f, 3.2f), roof, k);
            Object.DestroyImmediate(r.GetComponent<Collider>());
        }

        /// <summary>Колесо обозрения — ориентир: стоящее кольцо, спицы и кабинки (без коллайдеров), опоры с коллайдерами.</summary>
        private static void BuildFerrisWheel(Transform parent, Vector3 center, Material steel, Material red, Material white)
        {
            var wheel = new GameObject("FerrisWheel").transform;
            wheel.SetParent(parent, false);
            wheel.localPosition = center;
            const float radius = 12f;
            const float hubHeight = 14f;

            var rim = new GameObject("Rim").transform;
            rim.SetParent(wheel, false);
            rim.localPosition = new Vector3(0f, hubHeight, 0f);
            rim.localRotation = Quaternion.Euler(90f, 0f, 0f); // кольцо встаёт вертикально (в плоскости XY)
            CreateRing(rim, "RimRing", Vector3.zero, radius, 0.5f, 0.5f, 36, -1f, 0f, steel, withColliders: false);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                GameObject spoke = CreateBox("Spoke_" + i, dir * radius * 0.5f, new Vector3(0.25f, 0.25f, radius), steel, rim);
                spoke.transform.localRotation = Quaternion.LookRotation(dir);
                Object.DestroyImmediate(spoke.GetComponent<Collider>());
                GameObject cabin = CreateBox("Cabin_" + i, dir * radius + Vector3.down * 0f, new Vector3(1.6f, 1.6f, 1.6f),
                    i % 2 == 0 ? red : white, rim);
                Object.DestroyImmediate(cabin.GetComponent<Collider>());
            }

            // Опоры-«А» и платформа
            CreateBox("Leg_L", new Vector3(-3f, hubHeight * 0.5f, 0f), new Vector3(0.8f, hubHeight, 0.8f), steel, wheel)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            CreateBox("Leg_R", new Vector3(3f, hubHeight * 0.5f, 0f), new Vector3(0.8f, hubHeight, 0.8f), steel, wheel)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            CreateBox("Platform", new Vector3(0f, 0.3f, 0f), new Vector3(12f, 0.6f, 4f), steel, wheel);
        }

        private static void BuildCarousel(Transform parent, Vector3 center, Material red, Material yellow, Material white,
            Material wood)
        {
            var c = new GameObject("Carousel").transform;
            c.SetParent(parent, false);
            c.localPosition = center;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(c, false);
            floor.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            floor.transform.localScale = new Vector3(13f, 0.05f, 13f);
            floor.GetComponent<Renderer>().sharedMaterial = wood;

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "CenterPole";
            pole.transform.SetParent(c, false);
            pole.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            pole.transform.localScale = new Vector3(1.6f, 2.5f, 1.6f);
            pole.GetComponent<Renderer>().sharedMaterial = yellow;
            pole.isStatic = true;

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            roof.name = "Roof";
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            roof.transform.SetParent(c, false);
            roof.transform.localPosition = new Vector3(0f, 4.6f, 0f);
            roof.transform.localScale = new Vector3(14f, 0.3f, 14f);
            roof.GetComponent<Renderer>().sharedMaterial = red;

            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                GameObject horse = CreateBox("Horse_" + i, dir * 4.5f + Vector3.up * 0.9f, new Vector3(0.5f, 1.1f, 1.6f),
                    i % 2 == 0 ? white : yellow, c);
                horse.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                GameObject rod = CreateBox("Rod_" + i, dir * 4.5f + Vector3.up * 2.8f, new Vector3(0.08f, 3.6f, 0.08f), yellow, c);
                Object.DestroyImmediate(rod.GetComponent<Collider>());
            }
        }


        /// <summary>Цирк-шапито — арена: полосатая круглая стена с проходами на юге и севере, манеж, громкоговорители.</summary>
        private static void BuildCircusTent(Transform parent, EnvContext ctx, Material red, Material white, Material yellow,
            Material steel, List<Loudspeaker> speakers)
        {
            var tent = new GameObject("CircusTent").transform;
            tent.SetParent(parent, false);
            CreateRing(tent, "TentWall_Red", TentCenter, TentRadius, 4f, 0.6f, 48, 270f, 7f, red, withColliders: true);
            // Белые полосы поверх (без коллайдеров) — шапито «в полоску»
            var stripes = new GameObject("Stripes").transform;
            stripes.SetParent(tent, false);
            for (int i = 0; i < 48; i += 2)
            {
                float angle = 360f * i / 48;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, 270f)) < 7f || Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) < 7f)
                {
                    continue;
                }
                float rad = angle * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                GameObject s = CreateBox("Stripe_" + i, TentCenter + dir * (TentRadius + 0.32f) + Vector3.up * 2.05f,
                    new Vector3(0.05f, 4.1f, 1.4f), white, stripes);
                s.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                s.transform.localScale = new Vector3(0.05f, 4.1f, 1.4f);
                Object.DestroyImmediate(s.GetComponent<Collider>());
            }
            // Северный проход к радиорубке: убираем сегменты у 90° (кольцо сделано с проёмом только на юге)
            var northGap = new List<GameObject>();
            foreach (Transform seg in tent.Find("TentWall_Red"))
            {
                Vector3 local = seg.localPosition;
                float a = Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 8f)
                {
                    northGap.Add(seg.gameObject);
                }
            }
            foreach (GameObject seg in northGap)
            {
                Object.DestroyImmediate(seg);
            }

            // Манеж (визуально)
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Manege";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(tent, false);
            ring.transform.position = TentCenter + Vector3.up * 0.02f;
            ring.transform.localScale = new Vector3(16f, 0.02f, 16f);
            ring.GetComponent<Renderer>().sharedMaterial = yellow;

            // Громкоговорители на столбах (прострелить столб — замолчит)
            var speakerSpots = new[]
            {
                TentCenter + new Vector3(-17f, 0f, 10f), TentCenter + new Vector3(17f, 0f, 10f),
                TentCenter + new Vector3(-16f, 0f, -11f), TentCenter + new Vector3(16f, 0f, -11f),
            };
            for (int i = 0; i < speakerSpots.Length; i++)
            {
                speakers.Add(CreateLoudspeaker(tent, "Loudspeaker_" + (i + 1), speakerSpots[i], steel, yellow));
            }

            CreateLootCrate("Crate_Tent_1", TentCenter + new Vector3(-18f, 0.5f, -3f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, tent);
            CreateLootCrate("Crate_Tent_2", TentCenter + new Vector3(18f, 0.5f, 2f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, tent);
        }

        private static Loudspeaker CreateLoudspeaker(Transform parent, string name, Vector3 position, Material pole,
            Material horn)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 4.2f, 0.8f);
            col.center = new Vector3(0f, 2.1f, 0f);

            GameObject p = CreateBox("Pole", new Vector3(0f, 2f, 0f), new Vector3(0.25f, 4f, 0.25f), pole, root.transform);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cone.name = "Horn";
            Object.DestroyImmediate(cone.GetComponent<Collider>());
            cone.transform.SetParent(root.transform, false);
            cone.transform.localPosition = new Vector3(0f, 4f, 0.3f);
            cone.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            cone.transform.localScale = new Vector3(0.9f, 0.4f, 0.9f);
            cone.GetComponent<Renderer>().sharedMaterial = horn;

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 40f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var speaker = root.AddComponent<Loudspeaker>();
            var so = new SerializedObject(speaker);
            so.FindProperty("cone").objectReferenceValue = cone;
            so.ApplyModifiedPropertiesWithoutUndo();
            return speaker;
        }

        // ---------- Конферансье ----------

        private const string ParkSurpriseBoxPath = "Assets/_Project/Art/Models/Props/Park/SurpriseBox.prefab";
        private const string ParkCoasterCartPath = "Assets/_Project/Art/Models/Props/Park/CoastCart.prefab";

        /// <summary>Прозрачный материал без света с картинкой Park/&lt;id&gt;.png: пятно-тень и след палочки.</summary>
        internal static Material GetOrCreateParkGlaze(string id, UnityEngine.Rendering.BlendMode under)
        {
            const string folder = "Assets/_Project/Art/Models/Props/Park/";
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "M_" + id + ".mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + id + ".png"));
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)under);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;
                AssetDatabase.CreateAsset(material, folder + "M_" + id + ".mat");
            }
            return material;
        }

        /// <summary>Бумага конфетти: цвет — из вершин, видна с обеих сторон, без чёрной обводки (рисуется после неё).</summary>
        internal static Material GetOrCreateConfettiMaterial()
        {
            const string path = "Assets/_Project/Art/Models/Props/Park/M_Confetti.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                material.SetFloat("_Cull", 0f);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f); // иначе вокруг каждой бумажки чёрная обводка
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        /// <summary>
        /// Мягкое тёмное пятно под ногами (в настройках тени могут быть выключены) — только у настоящего: по нему и по тени
        /// его отличают от двойников.
        /// </summary>
        internal static void BuildRingmasterShadow(Transform boss, float s)
        {
            Transform old = boss.Find("Shadow");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
            Material material = GetOrCreateParkGlaze("ShadowBlob", UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            GameObject blob = GameObject.CreatePrimitive(PrimitiveType.Quad);
            blob.name = "Shadow";
            Object.DestroyImmediate(blob.GetComponent<Collider>());
            blob.transform.SetParent(boss, false);
            blob.transform.localPosition = new Vector3(0f, -s + 0.09f, 0.1f);
            blob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            blob.transform.localScale = new Vector3(3.2f, 2.5f, 1f);
            var renderer = blob.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Подарочная коробка Конферансье — префаб из SurpriseBox.fbx. Готовый не трогает.</summary>
        internal static GameObject GetOrCreateSurpriseBox()
        {
            var box = AssetDatabase.LoadAssetAtPath<GameObject>(ParkSurpriseBoxPath);
            string source = ParkSurpriseBoxPath.Replace(".prefab", "");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(source + ".fbx");
            if (box != null || model == null)
            {
                return box; // нет модели — босс кидает кубик
            }
            var material = new Material(Shader.Find("SurvivalLife/Lab/Studio"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(source + ".png"));
            material.renderQueue = 2501; // после силуэтов, как остальные предметы
            AssetDatabase.CreateAsset(material, source.Replace("SurpriseBox", "M_SurpriseBox") + ".mat");

            var root = new GameObject("SurpriseBox");
            GameObject body = Object.Instantiate(model, root.transform);
            body.name = "Model";
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
            }
            box = PrefabUtility.SaveAsPrefabAsset(root, ParkSurpriseBoxPath);
            Object.DestroyImmediate(root);
            return box;
        }

        private static ZombieData GetOrCreateBossRingmasterData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossRingmasterDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_ringmaster";
            data.devName = "Конферансье (босс)";
            data.nameKey = "enemy.boss_ringmaster.name";
            data.maxHealth = 3600f; // баланс 17.12 (Docs/02_Design/Balance.md)
            data.aimPriority = 1f;           // как у двойников — автоприцел их не различает
            data.armor = 0f;
            data.explosiveMultiplier = 1.5f; // взрывы ×1.5
            data.wanderSpeed = 1f;
            data.investigateSpeed = 1f;
            data.chaseSpeed = 1f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 2.6f;
            data.attackDamage = 18f;
            data.attackCooldown = 1.5f;
            data.dropChance = 1f;
            data.xpReward = 500;
            data.spawnWeight = 0f;
            data.scale = 1.5f;
            data.bodyColor = new Color(0.40f, 0.15f, 0.45f);
            data.armColor = new Color(0.32f, 0.10f, 0.36f);

            AssetDatabase.CreateAsset(data, BossRingmasterDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        /// <summary>Внешность Конферансье: фрак, белое лицо, цилиндр, красный нос, трость. Общая для босса и двойников.</summary>
        private static void BuildRingmasterVisual(Transform root, ZombieData data, bool castShadows)
        {
            float s = data.scale;
            Material coat = GetOrCreateMaterial("Boss_Ringmaster_Coat", data.bodyColor);
            Material face = GetOrCreateMaterial("Boss_Ringmaster_Face", new Color(0.95f, 0.93f, 0.90f));
            Material hat = GetOrCreateMaterial("Boss_Ringmaster_Hat", new Color(0.08f, 0.08f, 0.10f));
            Material nose = GetOrCreateMaterial("Boss_Ringmaster_Nose", new Color(0.90f, 0.10f, 0.10f));
            Material gold = GetOrCreateMaterial("Boss_Ringmaster_Gold", new Color(0.90f, 0.75f, 0.25f));

            var parts = new List<GameObject>();
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localScale = new Vector3(0.75f, 0.9f, 0.65f) * s;
            body.transform.localPosition = new Vector3(0f, -0.1f, 0f) * s;
            body.GetComponent<Renderer>().sharedMaterial = coat;
            parts.Add(body);

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0f, 0.85f, 0f) * s;
            head.transform.localScale = Vector3.one * 0.55f * s;
            head.GetComponent<Renderer>().sharedMaterial = face;
            parts.Add(head);

            parts.Add(CreateVisualPart("Nose", root, new Vector3(0f, 0.85f, 0.28f) * s, Vector3.one * 0.12f * s, nose));
            parts.Add(CreateVisualPart("HatBrim", root, new Vector3(0f, 1.1f, 0f) * s, new Vector3(0.75f, 0.04f, 0.75f) * s, hat));
            parts.Add(CreateVisualPart("HatTop", root, new Vector3(0f, 1.35f, 0f) * s, new Vector3(0.45f, 0.5f, 0.45f) * s, hat));
            parts.Add(CreateVisualPart("HatBand", root, new Vector3(0f, 1.17f, 0f) * s, new Vector3(0.47f, 0.08f, 0.47f) * s, nose));
            parts.Add(CreateVisualPart("Bowtie", root, new Vector3(0f, 0.52f, 0.3f) * s, new Vector3(0.3f, 0.1f, 0.06f) * s, gold));
            parts.Add(CreateVisualPart("Cane", root, new Vector3(0.55f, -0.35f, 0.25f) * s, new Vector3(0.06f, 1.1f, 0.06f) * s, gold));

            if (!castShadows)
            {
                foreach (GameObject p in parts)
                {
                    p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private static BossBase BuildBossRingmaster(BossContext ctx, List<Loudspeaker> speakers)
        {
            ZombieData data = GetOrCreateBossRingmasterData();
            LootTable loot = SaveLootTable("LT_Boss_Ringmaster", 4, 6, ctx.Items,
                ("medkit", 2, 3, 1f), ("grenade", 2, 4, 0.8f), ("molotov", 2, 3, 0.6f),
                ("ammo_rifle_ap", 20, 30, 0.8f), ("ammo_pistol_ap", 20, 40, 0.8f), ("ammo_rifle_inc", 15, 25, 0.6f),
                ("rifle_fragment", 1, 3, 0.6f), ("assault_rifle_fragment", 1, 3, 0.6f),
                ("uzi_dual", 1, 1, 0.3f), ("assault_rifle", 1, 1, 0.25f));

            float s = data.scale;
            Material confettiMat = GetOrCreateConfettiMaterial();
            Material giftMat = GetOrCreateMaterial("Boss_Ringmaster_Gift", new Color(0.30f, 0.55f, 0.95f));
            Material cartMat = GetOrCreateMaterial("Boss_Ringmaster_Cart", new Color(0.90f, 0.20f, 0.20f));
            Material explosionMat = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f));
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            // Сцены в шапито (центр + кольцо)
            var stages = new List<Vector3> { TentCenter };
            for (int i = 0; i < 6; i++)
            {
                float a = (90f + 60f * i) * Mathf.Deg2Rad;
                stages.Add(TentCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 13f);
            }
            Material stageMat = GetOrCreateMaterial("Park_Stage", new Color(0.70f, 0.20f, 0.25f));
            var stagesRoot = new GameObject("Stages").transform;
            foreach (Vector3 p in stages)
            {
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Stage";
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(stagesRoot, false);
                disc.transform.position = p + Vector3.up * 0.03f;
                disc.transform.localScale = new Vector3(3f, 0.03f, 3f);
                disc.GetComponent<Renderer>().sharedMaterial = stageMat;
            }
            DressParkStages(stagesRoot);

            // Босс
            var boss = new GameObject("Boss_Ringmaster");
            boss.transform.position = TentCenter + new Vector3(0f, s, 0f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.45f * s;
            capsule.height = 2.2f * s;
            capsule.center = new Vector3(0f, 0.1f * s, 0f);
            BuildRingmasterVisual(boss.transform, data, castShadows: true);

            BuildRingmasterShadow(boss.transform, s);

            var health = boss.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.45f * s;
            agent.speed = data.chaseSpeed;
            agent.enabled = false; // включает босс, когда NavMesh построен

            // Двойники-манекены (без тени, 1 HP)
            var decoysRoot = new GameObject("Mannequins").transform;
            var decoys = new List<MannequinDecoy>();
            for (int i = 0; i < 4; i++)
            {
                var d = new GameObject("Mannequin_" + (i + 1));
                d.transform.SetParent(decoysRoot, false);
                d.transform.position = TentCenter + new Vector3(0f, s, 0f);
                var dCol = d.AddComponent<CapsuleCollider>();
                dCol.radius = 0.45f * s;
                dCol.height = 2.2f * s;
                dCol.center = new Vector3(0f, 0.1f * s, 0f);
                BuildRingmasterVisual(d.transform, data, castShadows: false);
                var dHealth = d.AddComponent<Health>();
                var dHealthSo = new SerializedObject(dHealth);
                dHealthSo.FindProperty("maxHealth").floatValue = 1f;
                dHealthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
                dHealthSo.FindProperty("aimPriority").floatValue = data.aimPriority;
                dHealthSo.ApplyModifiedPropertiesWithoutUndo();
                var decoy = d.AddComponent<MannequinDecoy>();
                var dSo = new SerializedObject(decoy);
                dSo.FindProperty("confettiMaterial").objectReferenceValue = confettiMat;
                dSo.ApplyModifiedPropertiesWithoutUndo();
                d.SetActive(false);
                decoys.Add(decoy);
            }

            // Зрители для громкоговорителей
            var spectatorPrefabs = new List<ZombieAI>();
            foreach (string id in new[] { "walker", "runner", "animator" })
            {
                ZombieAI z = ctx.FindZombie(id);
                if (z != null)
                {
                    spectatorPrefabs.Add(z);
                }
            }
            foreach (Loudspeaker speaker in speakers)
            {
                var spSo = new SerializedObject(speaker);
                SerializedProperty list = spSo.FindProperty("spectatorPrefabs");
                list.arraySize = spectatorPrefabs.Count;
                for (int i = 0; i < spectatorPrefabs.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = spectatorPrefabs[i];
                }
                spSo.FindProperty("confettiMaterial").objectReferenceValue = confettiMat;
                spSo.ApplyModifiedPropertiesWithoutUndo();
            }

            var ringmaster = boss.AddComponent<BossRingmaster>();
            var so = new SerializedObject(ringmaster);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "amusement_park"; // = Data/Locations/L_AmusementPark.asset
            so.FindProperty("wakeRadius").floatValue = 20f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = null; // финал — деталей больше нет
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("confettiMaterial").objectReferenceValue = confettiMat;
            so.FindProperty("giftMaterial").objectReferenceValue = giftMat;
            so.FindProperty("explosionMaterial").objectReferenceValue = explosionMat;
            so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
            so.FindProperty("cartMaterial").objectReferenceValue = cartMat;
            so.FindProperty("wandTrailMaterial").objectReferenceValue =
                GetOrCreateParkGlaze("WandTrail", UnityEngine.Rendering.BlendMode.One);
            so.FindProperty("giftModel").objectReferenceValue = GetOrCreateSurpriseBox();
            so.FindProperty("cartModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ParkCoasterCartPath);

            SerializedProperty stageProp = so.FindProperty("stagePoints");
            stageProp.arraySize = stages.Count;
            for (int i = 0; i < stages.Count; i++)
            {
                stageProp.GetArrayElementAtIndex(i).vector3Value = stages[i];
            }
            SerializedProperty decoyProp = so.FindProperty("decoys");
            decoyProp.arraySize = decoys.Count;
            for (int i = 0; i < decoys.Count; i++)
            {
                decoyProp.GetArrayElementAtIndex(i).objectReferenceValue = decoys[i];
            }
            SerializedProperty speakerProp = so.FindProperty("speakers");
            speakerProp.arraySize = speakers.Count;
            for (int i = 0; i < speakers.Count; i++)
            {
                speakerProp.GetArrayElementAtIndex(i).objectReferenceValue = speakers[i];
            }

            // Рельсы горок: три пути через арену
            Vector3 c = TentCenter;
            var tracks = new[]
            {
                new[] { c + new Vector3(-21f, 0f, -6f), c + new Vector3(21f, 0f, 6f) },
                new[] { c + new Vector3(-18f, 0f, 11f), c + new Vector3(0f, 0f, -9f), c + new Vector3(18f, 0f, 11f) },
                new[] { c + new Vector3(8f, 0f, 20f), c + new Vector3(-6f, 0f, 2f), c + new Vector3(8f, 0f, -20f) },
            };
            SerializedProperty trackProp = so.FindProperty("coasterTracks");
            trackProp.arraySize = tracks.Length;
            for (int t = 0; t < tracks.Length; t++)
            {
                SerializedProperty pts = trackProp.GetArrayElementAtIndex(t).FindPropertyRelative("points");
                pts.arraySize = tracks[t].Length;
                for (int i = 0; i < tracks[t].Length; i++)
                {
                    pts.GetArrayElementAtIndex(i).vector3Value = tracks[t][i];
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return ringmaster;
        }
    }
}
