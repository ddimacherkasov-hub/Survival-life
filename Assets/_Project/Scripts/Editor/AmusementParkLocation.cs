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
    /// Локация 6 — Луна-парк, финальный босс Конферансье (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 100×150: на юге главный вход с кассами (старт, выход), слева колесо обозрения и карусель,
    /// справа автодром и комната страха (тёмный лабиринт), тир с оружием, киоски. В центре-севере
    /// цирк-шапито (круглая арена: сцены, громкоговорители, рельсы горок), за ним радиорубка со вторым выходом.
    /// Меню: Survival Life → Create Amusement Park Scene (Конферансье).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ParkScenePath = "Assets/_Project/Scenes/Raid_AmusementPark.unity";
        private const string BossRingmasterDataPath = ZombieDataFolder + "/Z_BossRingmaster.asset";
        private const float ParkHalfWidth = 50f;
        private const float ParkHalfLength = 75f;
        private const float ParkFenceZ = -55f;
        private const float TentRadius = 22f;
        private static Vector3 TentCenter => new Vector3(0f, 0f, 40f);

        [MenuItem("Survival Life/Create Amusement Park Scene (Конферансье)")]
        public static void CreateAmusementParkScene()
        {
            var speakers = new List<Loudspeaker>();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = ParkScenePath,
                Title = "Raid_AmusementPark",
                LocationId = "amusement_park",
                BuildEnvironment = ctx => BuildAmusementParkEnvironment(ctx, speakers),
                CrateLoot = items => SaveLootTable("LT_AmusementPark", 2, 3, items,
                    ("food_can", 1, 2, 0.5f), ("water", 1, 2, 0.4f), ("cloth", 1, 2, 0.4f),
                    ("bandage", 1, 2, 0.4f), ("medkit", 1, 1, 0.1f), ("grenade", 1, 1, 0.1f), ("molotov", 1, 1, 0.1f),
                    ("ammo_pistol", 6, 12, 0.5f), ("ammo_shotgun", 3, 8, 0.35f), ("ammo_rifle", 4, 10, 0.35f),
                    ("ammo_pistol_ap", 6, 12, 0.15f), ("ammo_rifle_ap", 4, 10, 0.15f), ("ammo_rifle_inc", 4, 10, 0.12f),
                    ("rifle_fragment", 1, 1, 0.07f), ("assault_rifle_fragment", 1, 1, 0.07f)),
                PlayerStart = new Vector3(0f, 0f, -68f),
                ExtractionPosition = new Vector3(-42f, 0f, -70f),
                ExtraExits = new[] { new Vector3(10f, 0f, 70f) }, // за радиорубкой
                SpawnPoints = new[]
                {
                    new Vector3(-42f, 0f, -45f), new Vector3(42f, 0f, -48f), new Vector3(-18f, 0f, -16f),
                    new Vector3(18f, 0f, -12f), new Vector3(-44f, 0f, 14f), new Vector3(44f, 0f, 22f),
                    new Vector3(0f, 0f, -8f), new Vector3(-32f, 0f, 30f), new Vector3(32f, 0f, 32f),
                    new Vector3(-40f, 0f, 62f), new Vector3(40f, 0f, 60f),
                },
                MaxAlive = 12,
                ZombieIds = new[] { "walker", "runner", "police", "brute", "spitter", "armored", "charred", "animator" },
                NavMeshSize = new Vector3(ParkHalfWidth * 2f + 4f, 12f, ParkHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx => BuildBossRingmaster(ctx, speakers),
            });
        }

        private static void BuildAmusementParkEnvironment(EnvContext ctx, List<Loudspeaker> speakers)
        {
            var environment = new GameObject("Environment").transform;
            Material ground = GetOrCreateMaterial("Park_Ground", new Color(0.36f, 0.42f, 0.30f));
            Material path = GetOrCreateMaterial("Park_Path", new Color(0.55f, 0.50f, 0.42f));
            Material fence = GetOrCreateMaterial("Park_Fence", new Color(0.30f, 0.28f, 0.32f));
            Material red = GetOrCreateMaterial("Park_Red", new Color(0.80f, 0.18f, 0.18f));
            Material white = GetOrCreateMaterial("Park_White", new Color(0.92f, 0.90f, 0.86f));
            Material yellow = GetOrCreateMaterial("Park_Yellow", new Color(0.95f, 0.80f, 0.25f));
            Material blue = GetOrCreateMaterial("Park_Blue", new Color(0.25f, 0.45f, 0.80f));
            Material steel = GetOrCreateMaterial("Park_Steel", new Color(0.55f, 0.57f, 0.60f));
            Material dark = GetOrCreateMaterial("Park_Dark", new Color(0.08f, 0.07f, 0.10f));
            Material wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f));

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(ParkHalfWidth * 0.2f, 1f, ParkHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = ground;
            groundGo.isStatic = true;

            // Главная аллея (визуально)
            GameObject alley = CreateBox("MainAlley", new Vector3(0f, 0.005f, -18f), new Vector3(8f, 0.01f, 76f), path, environment);
            Object.DestroyImmediate(alley.GetComponent<Collider>());

            float w = ParkHalfWidth, l = ParkHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);

            // Вход: арка, кассы, ограда парка
            CreateWallAlongX(environment, "ParkFence", ParkFenceZ, -w, w, new[] { (0f, 8f), (-35f, 3f), (35f, 3f) }, fence, 2f);
            CreateBox("Gate_L", new Vector3(-4.5f, 3f, ParkFenceZ), new Vector3(1f, 6f, 1f), red, environment);
            CreateBox("Gate_R", new Vector3(4.5f, 3f, ParkFenceZ), new Vector3(1f, 6f, 1f), red, environment);
            GameObject arch = CreateBox("Gate_Arch", new Vector3(0f, 6.3f, ParkFenceZ), new Vector3(10f, 1.2f, 1f), yellow, environment);
            Object.DestroyImmediate(arch.GetComponent<Collider>());
            CreateKiosk(environment, "TicketBooth_L", new Vector3(-12f, 0f, -60f), red, white);
            CreateKiosk(environment, "TicketBooth_R", new Vector3(12f, 0f, -60f), blue, white);

            BuildFerrisWheel(environment, new Vector3(-32f, 0f, -30f), steel, red, white);
            BuildCarousel(environment, new Vector3(-30f, 0f, 2f), red, yellow, white, wood);
            BuildBumperCars(environment, new Vector3(30f, 0f, -32f), fence, red, blue, yellow);
            BuildFearHouse(environment, ctx, new Vector3(30f, 0f, 2f), dark);
            BuildShootingGallery(environment, ctx, new Vector3(-6f, 0f, -42f), wood, red);

            // Киоски с ящиками
            var kiosks = new[]
            {
                new Vector3(14f, 0f, -20f), new Vector3(-14f, 0f, -8f), new Vector3(42f, 0f, -12f),
                new Vector3(-44f, 0f, -8f), new Vector3(16f, 0f, 14f), new Vector3(-16f, 0f, 16f),
            };
            Material[] kioskColors = { red, blue, yellow };
            for (int i = 0; i < kiosks.Length; i++)
            {
                CreateKiosk(environment, "Kiosk_" + (i + 1), kiosks[i], kioskColors[i % 3], white);
                CreateLootCrate("Crate_Kiosk_" + (i + 1), kiosks[i] + new Vector3(2.5f, 0.5f, -0.5f),
                    ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            }
            CreateLootCrate("Crate_Gate", new Vector3(-20f, 0.5f, -66f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            CreateLootCrate("Crate_North_W", new Vector3(-40f, 0.5f, 48f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            CreateLootCrate("Crate_North_E", new Vector3(40f, 0.5f, 46f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);

            BuildCircusTent(environment, ctx, red, white, yellow, steel, speakers);
            BuildRadioRoom(environment, ctx, steel, dark);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("molotov", 4, new Vector3(-3f, 0.35f, -66f)),
                ("grenade", 4, new Vector3(-4.5f, 0.35f, -66f)),
                ("rifle", 1, new Vector3(-6f, 0.35f, -66f)),
                ("ammo_rifle", 40, new Vector3(-7.5f, 0.35f, -66f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -66f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -66f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -64.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -63f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -63f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -63f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -63f)),
            });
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

        private static void BuildBumperCars(Transform parent, Vector3 center, Material fence, Material red, Material blue,
            Material yellow)
        {
            var b = new GameObject("BumperCars").transform;
            b.SetParent(parent, false);
            b.localPosition = center;
            CreateRoomWalls(b, 22f, 15f, 1f, 2, 4f, fence); // проход с запада (к аллее)
            var rng = new System.Random(808);
            Material[] colors = { red, blue, yellow };
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3((float)rng.NextDouble() * 16f - 8f, 0.5f, (float)rng.NextDouble() * 10f - 5f);
                GameObject car = CreateBox("BumperCar_" + i, p, new Vector3(1.4f, 1f, 2.2f), colors[i % 3], b);
                car.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }
        }

        /// <summary>Комната страха: тёмная коробка-лабиринт с входом на юге и выходом на севере, внутри ящики.</summary>
        private static void BuildFearHouse(Transform parent, EnvContext ctx, Vector3 center, Material dark)
        {
            var h = new GameObject("FearHouse").transform;
            h.SetParent(parent, false);
            h.localPosition = center;

            GameObject floor = CreateBox("DarkFloor", new Vector3(0f, 0.01f, 0f), new Vector3(18f, 0.02f, 14f), dark, h);
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            const float height = 3.5f;
            // Наружные стены: вход на юге слева, выход на севере справа
            CreateBox("Wall_S_a", new Vector3(2f, height * 0.5f, -7f), new Vector3(14f, height, 0.4f), dark, h);
            CreateBox("Wall_N_a", new Vector3(-2f, height * 0.5f, 7f), new Vector3(14f, height, 0.4f), dark, h);
            CreateBox("Wall_W", new Vector3(-9f, height * 0.5f, 0f), new Vector3(0.4f, height, 14f), dark, h);
            CreateBox("Wall_E", new Vector3(9f, height * 0.5f, 0f), new Vector3(0.4f, height, 14f), dark, h);
            // Лабиринт внутри
            CreateBox("Maze_1", new Vector3(-3f, height * 0.5f, -3.5f), new Vector3(0.4f, height, 7f), dark, h);
            CreateBox("Maze_2", new Vector3(1.5f, height * 0.5f, 0f), new Vector3(9f, height, 0.4f), dark, h);
            CreateBox("Maze_3", new Vector3(3.5f, height * 0.5f, -4.5f), new Vector3(0.4f, height, 5f), dark, h);
            CreateBox("Maze_4", new Vector3(-6f, height * 0.5f, 3.5f), new Vector3(6f, height, 0.4f), dark, h);
            CreateBox("Maze_5", new Vector3(5f, height * 0.5f, 4.5f), new Vector3(0.4f, height, 5f), dark, h); // проход внизу

            CreateLootCrate("Crate_Fear_1", center + new Vector3(-6.5f, 0.5f, -5f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parent);
            CreateLootCrate("Crate_Fear_2", center + new Vector3(7f, 0.5f, -1.5f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parent);
            CreateLootCrate("Crate_Fear_3", center + new Vector3(-1f, 0.5f, 5f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parent);
        }

        /// <summary>Тир: прилавок с задней стенкой, за ним ящики с оружием и патронами (свой лут).</summary>
        private static void BuildShootingGallery(Transform parent, EnvContext ctx, Vector3 center, Material wood, Material red)
        {
            var g = new GameObject("ShootingGallery").transform;
            g.SetParent(parent, false);
            g.localPosition = center;
            CreateBox("Counter", new Vector3(0f, 0.55f, 0f), new Vector3(9f, 1.1f, 1f), wood, g);
            CreateBox("BackWall", new Vector3(0f, 1.75f, -4f), new Vector3(9f, 3.5f, 0.4f), red, g);
            CreateBox("Side_L", new Vector3(-4.5f, 1.75f, -2f), new Vector3(0.4f, 3.5f, 4f), red, g);
            CreateBox("Side_R", new Vector3(4.5f, 1.75f, -2f), new Vector3(0.4f, 3.5f, 4f), red, g);

            LootTable galleryLoot = SaveLootTable("LT_ShootingGallery", 2, 3, ctx.Items,
                ("ammo_pistol", 12, 24, 1f), ("ammo_rifle", 10, 20, 1f), ("ammo_shotgun", 8, 16, 0.8f),
                ("ammo_rifle_ap", 6, 12, 0.5f), ("ammo_pistol_ap", 8, 16, 0.5f), ("ammo_shotgun_inc", 6, 12, 0.4f),
                ("rifle", 1, 1, 0.25f), ("shotgun", 1, 1, 0.25f), ("uzi_dual", 1, 1, 0.15f), ("assault_rifle", 1, 1, 0.1f));
            CreateLootCrate("Crate_Gallery_1", center + new Vector3(-2f, 0.5f, -2.2f), ctx.Crate, galleryLoot, ctx.PickupPrefab, parent);
            CreateLootCrate("Crate_Gallery_2", center + new Vector3(2f, 0.5f, -2.2f), ctx.Crate, galleryLoot, ctx.PickupPrefab, parent);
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

        private static void BuildRadioRoom(Transform parent, EnvContext ctx, Material steel, Material dark)
        {
            var room = new GameObject("RadioRoom").transform;
            room.SetParent(parent, false);
            CreateBox("RadioRoom_Body", new Vector3(-6f, 2f, 67f), new Vector3(10f, 4f, 6f), dark, room);
            GameObject mast = CreateBox("RadioMast", new Vector3(-9f, 7f, 68f), new Vector3(0.3f, 10f, 0.3f), steel, room);
            Object.DestroyImmediate(mast.GetComponent<Collider>());
            CreateLootCrate("Crate_Radio", new Vector3(1f, 0.5f, 64f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, room);
        }

        // ---------- Конферансье ----------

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
            Material confettiMat = GetOrCreateUnlitMaterial("Confetti", Color.white);
            Material shadowMat = GetOrCreateUnlitMaterial("Boss_Shadow", new Color(0.05f, 0.05f, 0.06f));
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

            // Босс
            var boss = new GameObject("Boss_Ringmaster");
            boss.transform.position = TentCenter + new Vector3(0f, s, 0f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.45f * s;
            capsule.height = 2.2f * s;
            capsule.center = new Vector3(0f, 0.1f * s, 0f);
            BuildRingmasterVisual(boss.transform, data, castShadows: true);

            // Тёмное пятно-тень (на телефоне тени могут быть выключены) — только у настоящего
            GameObject blob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            blob.name = "Shadow";
            Object.DestroyImmediate(blob.GetComponent<Collider>());
            blob.transform.SetParent(boss.transform, false);
            blob.transform.localPosition = new Vector3(0.6f, -s + 0.03f, -0.4f);
            blob.transform.localScale = new Vector3(2.2f, 0.01f, 1.6f);
            blob.GetComponent<Renderer>().sharedMaterial = shadowMat;
            blob.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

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
