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
    /// Лагерь рейдеров — Старый карьер (этап 9.4, Docs/02_Design/Raiders.md), главарь Сорванец. Большая карта 210 × 450 м (18.12).
    /// С юга на север: подъездная дорога (старт) → внешний КПП (баррикада, вышки, прожекторы) → стоянка техники →
    /// склад взрывчатки (запад, ящики динамита рвутся мощно) / дробильная установка (восток, ленты с рубильниками) →
    /// жилой городок (вагончики, костры, столовая) → скальные уступы (проходы между скал, вышки снайперов) →
    /// двор штаба: штаб Сорванца, склад украденного с базы, сейф главаря (код — у трёх помощников с красными повязками).
    /// Сирены по лагерю: рейдер заметил героя — через 5 с тревога всему лагерю, если сирену не прострелить.
    /// Засад нет — это их дом: охрана стоит на постах, главарь зовёт подкрепление.
    /// Меню: Survival Life → Create Raider Camp Scene (Сорванец).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string QuarryScenePath = "Assets/_Project/Scenes/Raid_RaiderCamp.unity";
        private const string BossSorvanetsDataPath = ZombieDataFolder + "/Z_BossSorvanets.asset";
        private const float QuarryHalfWidth = 105f;   // карта 210 × 450 м
        private const float QuarryHalfLength = 225f;
        private const float QuarryBarricadeHeight = 1.6f; // выше полёта пуль — настоящее укрытие
        private static Vector3 SorvanetsStart => new Vector3(0f, 0f, 172f);

        [MenuItem("Survival Life/Create Raider Camp Scene (Сорванец)")]
        public static void CreateRaiderCampScene()
        {
            var vault = new List<StashGate>();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = QuarryScenePath,
                Title = "Raid_RaiderCamp",
                LocationId = "raider_camp",
                BuildEnvironment = ctx => BuildQuarryEnvironment(ctx, vault),
                // Веса — как в ассете (он главный). Патронов и так много: рейдеры роняют свои (Tools/balance_model.py)
                CrateLoot = items => SaveLootTable("LT_Quarry", 2, 3, items,
                    ("ammo_pistol", 8, 16, 0.3f), ("ammo_shotgun", 4, 10, 0.25f), ("ammo_rifle", 15, 22, 0.3f),
                    ("ammo_pistol_ap", 6, 12, 0.1f), ("ammo_rifle_ap", 4, 10, 0.1f), ("grenade", 1, 1, 0.15f),
                    ("food_can", 1, 3, 0.5f), ("water", 1, 2, 0.4f), ("fuel", 1, 3, 0.4f), ("metal", 2, 4, 0.5f),
                    ("parts", 1, 3, 0.5f), ("bandage", 1, 2, 0.35f), ("medkit", 1, 1, 0.1f),
                    ("rifle_fragment", 1, 1, 0.06f), ("assault_rifle_fragment", 1, 1, 0.06f), ("wood", 2, 4, 0.3f), ("armor_plate", 1, 1, 0.09f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-90f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(99f, 0f, -150f),  // восток, в обход КПП
                    new Vector3(-99f, 0f, -100f), // запад, у стоянки техники
                    new Vector3(99f, 0f, 92f),    // восток, среди уступов
                    new Vector3(-92f, 0f, 214f),  // северо-запад, за штабом
                },
                SpawnPoints = new[]
                {
                    // Немного мертвецов по окраинам — их тянет на стрельбу рейдеров
                    new Vector3(-70f, 0f, -200f), new Vector3(70f, 0f, -196f), new Vector3(-90f, 0f, -120f),
                    new Vector3(90f, 0f, -110f), new Vector3(-90f, 0f, 10f), new Vector3(92f, 0f, 30f),
                    new Vector3(-90f, 0f, 100f), new Vector3(90f, 0f, 110f),
                },
                MaxAlive = 6,
                ZombieIds = new[] { "walker", "runner" },
                RaiderAmbush = false, // это их лагерь — охрана расставлена на постах
                RescueChance = 0.5f,  // пленник банды
                NavMeshSize = new Vector3(QuarryHalfWidth * 2f + 4f, 10f, QuarryHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx => BuildBossSorvanetsAndGuards(ctx, vault.Count > 0 ? vault[0] : null),
            });
        }

        /// <summary>Материалы Карьера.</summary>
        private class QuarryMaterials
        {
            public Material Ground, Rock, RockDark, Gravel, Machine, MachineDark, Trailer, Sandbag, Rust, Wood, Gold, Road,
                Dynamite, Warning, Barrel, Explosion, Hazard, Lamp, LampOn, Canvas, Cloth, Fire, Steel;
        }

        private static void BuildQuarryEnvironment(EnvContext ctx, List<StashGate> vault)
        {
            var environment = new GameObject("Environment").transform;
            var m = new QuarryMaterials
            {
                Ground = GetOrCreateMaterial("Quarry_Ground", new Color(0.55f, 0.50f, 0.42f)),
                Rock = GetOrCreateMaterial("Quarry_Rock", new Color(0.48f, 0.44f, 0.38f)),
                RockDark = GetOrCreateMaterial("Quarry_RockDark", new Color(0.40f, 0.36f, 0.31f)),
                Gravel = GetOrCreateMaterial("Quarry_Gravel", new Color(0.62f, 0.60f, 0.56f)),
                Machine = GetOrCreateMaterial("Quarry_Machine", new Color(0.88f, 0.68f, 0.12f)),
                MachineDark = GetOrCreateMaterial("Quarry_MachineDark", new Color(0.22f, 0.22f, 0.22f)),
                Trailer = GetOrCreateMaterial("Quarry_Trailer", new Color(0.70f, 0.72f, 0.70f)),
                Sandbag = GetOrCreateMaterial("Quarry_Sandbag", new Color(0.62f, 0.55f, 0.38f)),
                Rust = GetOrCreateMaterial("Junk_CarRust", new Color(0.55f, 0.30f, 0.18f)),
                Wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f)),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Road = GetOrCreateMaterial("Quarry_Road", new Color(0.46f, 0.42f, 0.36f)),
                Dynamite = GetOrCreateMaterial("Quarry_Dynamite", new Color(0.72f, 0.16f, 0.10f)),
                Warning = GetOrCreateMaterial("Quarry_Warning", new Color(0.95f, 0.78f, 0.15f)),
                Barrel = GetOrCreateMaterial("Junk_Barrel", new Color(0.70f, 0.18f, 0.12f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Lamp = GetOrCreateUnlitMaterial("Quarry_SirenOff", new Color(0.35f, 0.08f, 0.06f)),
                LampOn = GetOrCreateUnlitMaterial("Quarry_SirenOn", new Color(1f, 0.15f, 0.1f)),
                Canvas = GetOrCreateMaterial("Quarry_Canvas", new Color(0.42f, 0.44f, 0.32f)),
                Cloth = GetOrCreateMaterial("Quarry_Laundry", new Color(0.80f, 0.78f, 0.70f)),
                Fire = GetOrCreateUnlitMaterial("Quarry_Campfire", new Color(1f, 0.55f, 0.12f)),
                Steel = GetOrCreateMaterial("Meat_Steel", new Color(0.45f, 0.48f, 0.52f)),
            };
            var rng = new System.Random(9494); // одинаковая карта у обоих

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(QuarryHalfWidth * 0.2f, 1f, QuarryHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = m.Ground;
            groundGo.isStatic = true;

            // Стены карьера: высокие скалы по бокам и на севере, забор на юге
            float w = QuarryHalfWidth, l = QuarryHalfLength;
            CreateBox("Rock_North", new Vector3(0f, 4f, l), new Vector3(w * 2f + 1f, 8f, 2f), m.RockDark, environment);
            CreateBox("Rock_West", new Vector3(-w, 4f, 0f), new Vector3(2f, 8f, l * 2f + 1f), m.RockDark, environment);
            CreateBox("Rock_East", new Vector3(w, 4f, 0f), new Vector3(2f, 8f, l * 2f + 1f), m.RockDark, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Rock, environment);

            var crates = new Counter();
            BuildQuarryRoad(environment, ctx, m, rng, crates);
            BuildQuarryCheckpoint(environment, ctx, m, crates);
            BuildQuarryMachinery(environment, ctx, m, crates);
            BuildQuarryExplosives(environment, ctx, m, crates);
            BuildQuarryCrusher(environment, ctx, m, crates);
            BuildQuarryCamp(environment, ctx, m, rng, crates);
            BuildQuarryLedges(environment, ctx, m, rng, crates);
            vault.Add(BuildQuarryHeadquarters(environment, ctx, m, crates));

            var dividers = new GameObject("Dividers").transform;
            dividers.SetParent(environment, false);
            CreateWallAlongX(dividers, "Ridge_Machinery", -80f, -w, w,
                new[] { (-90f, 8f), (-40f, 8f), (0f, 12f), (45f, 8f), (90f, 8f) }, m.Rock, 3f);
            CreateWallAlongX(dividers, "Ridge_Camp", -16f, -w, w,
                new[] { (-88f, 8f), (-50f, 8f), (0f, 12f), (50f, 8f), (88f, 8f) }, m.Rock, 3f);
            CreateWallAlongX(dividers, "Ridge_Ledges", 64f, -w, w,
                new[] { (-80f, 8f), (-30f, 8f), (10f, 10f), (55f, 8f), (92f, 8f) }, m.Rock, 3f);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -212f)),
                ("ammo_rifle_ap", 40, new Vector3(-4.5f, 0.35f, -212f)),
                ("assault_rifle", 1, new Vector3(-6f, 0.35f, -212f)),
                ("ammo_rifle", 60, new Vector3(-7.5f, 0.35f, -212f)),
                ("grenade", 4, new Vector3(3f, 0.35f, -212f)),
                ("medkit", 4, new Vector3(4.5f, 0.35f, -212f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            DressQuarry(environment); // модели, земля, свет (QuarryModels.cs)
            Debug.Log("[Survival Life] Карьер: ящиков " + crates.Value + ".");
        }

        private static Transform QuarryChild(Transform parent, string name, Vector3 position, float angle = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0f, angle, 0f);
            return t;
        }

        /// <summary>Скала: повёрнутый каменный блок (укрытие, стена уступа).</summary>
        private static void CreateRock(Transform parent, Vector3 position, Vector3 size, float angle, Material material)
        {
            GameObject rock = CreateBox("Rock", position + Vector3.up * size.y * 0.5f, size, material, parent);
            rock.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        // ---------- Подъездная дорога (старт, z −225…−178) ----------

        private static void BuildQuarryRoad(Transform environment, EnvContext ctx, QuarryMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "QuarryRoad");
            // Серпантин (вид): дорога зигзагом вниз в карьер
            var bends = new[] { new Vector3(0f, 0f, -222f), new Vector3(30f, 0f, -206f), new Vector3(-24f, 0f, -194f), new Vector3(0f, 0f, -178f) };
            for (int i = 0; i < bends.Length - 1; i++)
            {
                Vector3 a = bends[i], b = bends[i + 1];
                GameObject road = CreateBox("Road", (a + b) * 0.5f + Vector3.up * 0.01f, new Vector3(7f, 0.02f, (b - a).magnitude + 7f), m.Road, d);
                road.transform.localRotation = Quaternion.LookRotation(b - a);
                Object.DestroyImmediate(road.GetComponent<Collider>());
            }
            for (int i = 0; i < 10; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (45f + (float)rng.NextDouble() * 50f);
                CreateRock(d, new Vector3(x, 0f, -220f + i * 4.5f), new Vector3(6f + (float)rng.NextDouble() * 6f, 3f + (float)rng.NextDouble() * 3f, 5f),
                    (float)rng.NextDouble() * 60f, i % 3 == 0 ? m.RockDark : m.Rock);
            }
            CreateCar(d, new Vector3(-36f, 0f, -206f), 30f, m.Rust, false, 900);
            CreateCar(d, new Vector3(40f, 0f, -190f), -60f, m.Rust, true, 901);
            CreateCar(d, new Vector3(18f, 0f, -184f), 10f, m.Trailer, false, 902);
            JunkCrate(d, ctx, crates, new Vector3(-20f, 0f, -212f));
            JunkCrate(d, ctx, crates, new Vector3(36f, 0f, -200f));
            JunkCrate(d, ctx, crates, new Vector3(-60f, 0f, -186f));
        }

        // ---------- Внешний КПП (z −176…−140) ----------

        private static void BuildQuarryCheckpoint(Transform environment, EnvContext ctx, QuarryMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "OuterCheckpoint");
            const float z = -160f;
            CreateSandbagWall(d, new Vector3(-48f, 0f, z), 76f, 0f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(48f, 0f, z), 76f, 0f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(-96f, 0f, z), 10f, 0f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(96f, 0f, z), 10f, 0f, m.Sandbag);
            CreateCar(d, new Vector3(-4f, 0f, z - 1f), 12f, m.Rust, false, 903);
            CreateCar(d, new Vector3(4.5f, 0f, z + 1f), -10f, m.Rust, false, 904);
            CreateWatchtower(d, new Vector3(-20f, 0f, -152f), m.Wood);
            CreateWatchtower(d, new Vector3(24f, 0f, -150f), m.Wood);
            CreateSandbagRing(d, new Vector3(-40f, 0f, -150f), m.Sandbag);
            CreateSandbagRing(d, new Vector3(44f, 0f, -148f), m.Sandbag);
            foreach (float x in new[] { -60f, -12f, 12f, 60f })
            {
                CreateSearchlight(d, new Vector3(x, 0f, -156f), m);
            }
            CreateSiren(d, new Vector3(-8f, 0f, -150f), m);
            JunkCrate(d, ctx, crates, new Vector3(-30f, 0f, -146f));
            JunkCrate(d, ctx, crates, new Vector3(34f, 0f, -144f));
        }

        private static void CreateSearchlight(Transform parent, Vector3 position, QuarryMaterials m)
        {
            var s = QuarryChild(parent, "Searchlight", position);
            CreateBox("Pole", new Vector3(0f, 2.5f, 0f), new Vector3(0.25f, 5f, 0.25f), m.Steel, s);
            GameObject head = CreateBox("Lamp", new Vector3(0f, 5f, -0.4f), new Vector3(0.9f, 0.6f, 0.9f), m.Warning, s);
            head.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            Object.DestroyImmediate(head.GetComponent<Collider>());
        }

        /// <summary>Сирена на столбе: прострелишь — тревоги по лагерю не будет. Для автоприцела — враг (в последнюю очередь).</summary>
        private static void CreateSiren(Transform parent, Vector3 position, QuarryMaterials m)
        {
            var root = QuarryChild(parent, "CampSiren", position);
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.9f, 4.4f, 0.9f);
            col.center = new Vector3(0f, 2.2f, 0f);
            GameObject pole = CreateBox("Pole", new Vector3(0f, 2f, 0f), new Vector3(0.25f, 4f, 0.25f), m.Steel, root);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            GameObject horn = CreateBox("Horn", new Vector3(0f, 4.1f, 0.2f), new Vector3(0.8f, 0.6f, 0.9f), m.Warning, root);
            Object.DestroyImmediate(horn.GetComponent<Collider>());
            GameObject lamp = CreateBox("Lamp", new Vector3(0f, 4.6f, 0f), new Vector3(0.4f, 0.3f, 0.4f), m.Lamp, root);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.isStatic = false;
            var health = root.gameObject.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 40f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.FindProperty("aimPriority").floatValue = 0.4f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.AddComponent<CampSiren>().SetupInEditor(lamp.GetComponent<Renderer>(), m.LampOn);
        }

        // ---------- Стоянка техники (z −136…−84) ----------

        private static void BuildQuarryMachinery(Transform environment, EnvContext ctx, QuarryMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Machinery");
            CreateExcavator(d, new Vector3(-50f, 0f, -118f), 30f, m.Machine, m.MachineDark);
            CreateExcavator(d, new Vector3(58f, 0f, -96f), -140f, m.Machine, m.MachineDark);
            CreateDumpTruck(d, "DumpTruck_1", new Vector3(-20f, 0f, -126f), -20f, m.Machine, m.MachineDark);
            CreateDumpTruck(d, "DumpTruck_2", new Vector3(18f, 0f, -110f), 75f, m.Machine, m.MachineDark);
            CreateDumpTruck(d, "DumpTruck_3", new Vector3(36f, 0f, -128f), 160f, m.Machine, m.MachineDark);
            CreateDumpTruck(d, "DumpTruck_4", new Vector3(-74f, 0f, -96f), 95f, m.Machine, m.MachineDark);
            CreateDumpTruck(d, "DumpTruck_5", new Vector3(82f, 0f, -126f), 20f, m.Machine, m.MachineDark);
            var dozer = QuarryChild(d, "Bulldozer", new Vector3(-6f, 0f, -96f), 40f);
            CreateBox("Body", new Vector3(0f, 1.3f, 0f), new Vector3(3f, 2.6f, 4.5f), m.Machine, dozer);
            CreateBox("Blade", new Vector3(0f, 0.7f, 2.8f), new Vector3(4f, 1.4f, 0.4f), m.MachineDark, dozer);
            foreach (Vector3 p in new[] { new Vector3(-88f, 0f, -128f), new Vector3(90f, 0f, -96f), new Vector3(30f, 0f, -90f) })
            {
                GameObject pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pile.name = "GravelPile";
                pile.transform.SetParent(d, false);
                pile.transform.localPosition = p + Vector3.up * 1f;
                pile.transform.localScale = new Vector3(6f, 1f, 6f);
                pile.GetComponent<Renderer>().sharedMaterial = m.Gravel;
                pile.isStatic = true;
            }
            for (int i = 0; i < 3; i++)
            {
                CreateFuelBarrel(d, "FuelBarrel", new Vector3(4f + i * 0.9f, 0f, -132f), m.Barrel, m.Explosion, m.Hazard);
            }
            CreateWatchtower(d, new Vector3(-36f, 0f, -100f), m.Wood);
            JunkCrate(d, ctx, crates, new Vector3(-40f, 0f, -130f));
            JunkCrate(d, ctx, crates, new Vector3(10f, 0f, -120f));
            JunkCrate(d, ctx, crates, new Vector3(70f, 0f, -110f));
            JunkCrate(d, ctx, crates, new Vector3(-90f, 0f, -110f));
        }

        // ---------- Склад взрывчатки (запад, z −76…−22) ----------

        private static void BuildQuarryExplosives(Transform environment, EnvContext ctx, QuarryMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Explosives");
            const float x0 = -98f, x1 = -32f, z0 = -74f, z1 = -24f;
            CreateWallAlongX(d, "Yard_S", z0, x0, x1, new[] { (-46f, 5f) }, m.Steel, 2.2f);
            CreateWallAlongX(d, "Yard_N", z1, x0, x1, new[] { (-80f, 5f) }, m.Steel, 2.2f);
            CreateWallAlongZ(d, "Yard_W", x0, z0, z1, new (float, float)[0], m.Steel, 2.2f);
            CreateWallAlongZ(d, "Yard_E", x1, z0, z1, new[] { (-48f, 5f) }, m.Steel, 2.2f);
            var shed = QuarryChild(d, "BlastShed", new Vector3(-80f, 0f, -52f));
            CreateRoomWalls(shed, 16f, 12f, 3.4f, 3, 3f, m.Rust);
            // Ящики динамита: штабелями (по пояс — пули попадают), рвутся мощнее бочек
            var stacks = new[]
            {
                new Vector3(-85f, 0f, -55f), new Vector3(-83f, 0f, -48f), new Vector3(-76f, 0f, -56f),
                new Vector3(-60f, 0f, -64f), new Vector3(-58f, 0f, -38f), new Vector3(-42f, 0f, -60f),
                new Vector3(-50f, 0f, -30f), new Vector3(-66f, 0f, -48f),
            };
            for (int i = 0; i < stacks.Length; i++)
            {
                CreateDynamiteStack(d, "Dynamite_" + (i + 1), stacks[i], m);
            }
            CreateBox("WarningSign_1", new Vector3(-46f, 1.2f, -76f), new Vector3(2f, 1.2f, 0.2f), m.Warning, d);
            CreateBox("WarningSign_2", new Vector3(-30.5f, 1.2f, -44f), new Vector3(0.2f, 1.2f, 2f), m.Warning, d);
            JunkCrate(shed, ctx, crates, new Vector3(-5f, 0f, 3f));
            JunkCrate(d, ctx, crates, new Vector3(-92f, 0f, -30f));
        }

        /// <summary>Штабель ящиков динамита: взрыв радиусом 6 м, 140 урона, громко.</summary>
        private static void CreateDynamiteStack(Transform parent, string name, Vector3 position, QuarryMaterials m)
        {
            var root = QuarryChild(parent, name, position);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.65f, 0f);
            box.size = new Vector3(1.3f, 1.3f, 1f);
            GameObject low = CreateBox("CrateLow", new Vector3(0f, 0.32f, 0f), new Vector3(1.2f, 0.64f, 0.9f), m.Dynamite, root);
            Object.DestroyImmediate(low.GetComponent<Collider>());
            GameObject top = CreateBox("CrateTop", new Vector3(0.1f, 0.96f, 0f), new Vector3(1f, 0.6f, 0.8f), m.Dynamite, root);
            Object.DestroyImmediate(top.GetComponent<Collider>());
            GameObject band = CreateBox("Band", new Vector3(0f, 0.32f, 0f), new Vector3(1.22f, 0.15f, 0.92f), m.Warning, root);
            Object.DestroyImmediate(band.GetComponent<Collider>());
            var health = root.gameObject.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 20f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(root.gameObject.AddComponent<ExplosiveBarrel>());
            so.FindProperty("radius").floatValue = 6f;
            so.FindProperty("damage").floatValue = 140f;
            so.FindProperty("noiseRadius").floatValue = 45f;
            so.FindProperty("fireRadius").floatValue = 2f;
            so.FindProperty("fireDuration").floatValue = 4f;
            so.FindProperty("explosionMaterial").objectReferenceValue = m.Explosion;
            so.FindProperty("hazardMaterial").objectReferenceValue = m.Hazard;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Дробильная установка (восток, z −76…−22): ленты и дробилки с рубильниками ----------

        private static void BuildQuarryCrusher(Transform environment, EnvContext ctx, QuarryMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Crusher");
            var belt = new MeatMaterials
            {
                Belt = GetOrCreateMaterial("Meat_Belt", new Color(0.15f, 0.15f, 0.16f)),
                Slat = GetOrCreateMaterial("Meat_BeltSlat", new Color(0.55f, 0.55f, 0.52f)),
                Machine = m.Machine,
                Steel = m.Steel,
                LampOn = GetOrCreateUnlitMaterial("Meat_LampOn", new Color(0.3f, 1f, 0.35f)),
                LampOff = GetOrCreateUnlitMaterial("Meat_LampOff", new Color(1f, 0.2f, 0.15f)),
            };
            CreateWorkingBelt(d, "CrusherBelt_1", new Vector3(50f, 0f, -48f), 30f, 90f, belt);
            CreateWorkingBelt(d, "CrusherBelt_2", new Vector3(70f, 0f, -34f), 24f, 0f, belt);
            // Бункер-приёмник и кучи щебня у дробилок
            CreateBox("Hopper", new Vector3(38f, 2f, -48f), new Vector3(4f, 4f, 4f), m.MachineDark, d);
            foreach (Vector3 p in new[] { new Vector3(84f, 0f, -60f), new Vector3(40f, 0f, -30f), new Vector3(92f, 0f, -30f) })
            {
                GameObject pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pile.name = "GravelPile";
                pile.transform.SetParent(d, false);
                pile.transform.localPosition = p + Vector3.up * 1f;
                pile.transform.localScale = new Vector3(6f, 1f, 6f);
                pile.GetComponent<Renderer>().sharedMaterial = m.Gravel;
                pile.isStatic = true;
            }
            var booth = QuarryChild(d, "ControlBooth", new Vector3(92f, 0f, -48f));
            CreateRoomWalls(booth, 6f, 6f, 2.8f, 2, 1.8f, m.Trailer);
            JunkCrate(booth, ctx, crates, Vector3.zero);
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, -66f));
        }

        // ---------- Жилой городок (z −14…62) ----------

        private static void BuildQuarryCamp(Transform environment, EnvContext ctx, QuarryMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Camp");
            int index = 0;
            foreach (float x in new[] { -84f, -62f, -40f, 40f, 62f, 84f })
            {
                foreach (float z in new[] { 0f, 22f, 44f })
                {
                    bool open = rng.NextDouble() < 0.45;
                    CreateTrailer(d, ctx, "Trailer_" + (++index), new Vector3(x, 0f, z), x < 0 ? 90f : -90f, m.Trailer, open);
                    if (open)
                    {
                        crates.Next("Crate"); // ящик внутри открытого вагончика
                    }
                }
            }
            // Столовая — большая палатка, костры, бельё на верёвках
            var canteen = QuarryChild(d, "Canteen", new Vector3(0f, 0f, 40f));
            CreateRoomWalls(canteen, 18f, 12f, 2.8f, 0, 4f, m.Canvas);
            for (int i = 0; i < 3; i++)
            {
                CreateBox("Table_" + i, new Vector3(-5f + i * 5f, 0.4f, 1f), new Vector3(3.5f, 0.8f, 1.2f), m.Wood, canteen);
            }
            JunkCrate(canteen, ctx, crates, new Vector3(6f, 0f, 4f));
            foreach (Vector3 p in new[] { new Vector3(-18f, 0f, 10f), new Vector3(20f, 0f, 16f), new Vector3(0f, 0f, 2f) })
            {
                CreateCampfire(d, p, m);
            }
            for (int i = 0; i < 3; i++)
            {
                var line = QuarryChild(d, "Laundry_" + i, new Vector3(-24f + i * 22f, 0f, 56f));
                CreateBox("PoleA", new Vector3(-4f, 1.2f, 0f), new Vector3(0.15f, 2.4f, 0.15f), m.Wood, line);
                CreateBox("PoleB", new Vector3(4f, 1.2f, 0f), new Vector3(0.15f, 2.4f, 0.15f), m.Wood, line);
                GameObject rope = CreateBox("Rope", new Vector3(0f, 2.2f, 0f), new Vector3(8f, 0.04f, 0.04f), m.MachineDark, line);
                Object.DestroyImmediate(rope.GetComponent<Collider>());
                for (int k = 0; k < 3; k++)
                {
                    GameObject cloth = CreateBox("Cloth", new Vector3(-2.5f + k * 2.5f, 1.7f, 0f), new Vector3(1.2f, 0.9f, 0.04f), m.Cloth, line);
                    Object.DestroyImmediate(cloth.GetComponent<Collider>());
                }
            }
            CreateSandbagRing(d, new Vector3(-20f, 0f, 28f), m.Sandbag);
            CreateSandbagRing(d, new Vector3(22f, 0f, 30f), m.Sandbag);
            CreateWatchtower(d, new Vector3(0f, 0f, 20f), m.Wood);
            CreateSiren(d, new Vector3(-6f, 0f, 24f), m);
            JunkCrate(d, ctx, crates, new Vector3(-10f, 0f, 52f));
            JunkCrate(d, ctx, crates, new Vector3(28f, 0f, -6f));
        }

        private static void CreateCampfire(Transform parent, Vector3 position, QuarryMaterials m)
        {
            var f = QuarryChild(parent, "Campfire", position);
            CreateBox("Base", new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.4f, 1.4f), m.RockDark, f);
            foreach (float a in new[] { 0f, 60f, 120f })
            {
                GameObject log = CreateBox("Log", new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 0.18f, 0.18f), m.Wood, f);
                log.transform.localRotation = Quaternion.Euler(0f, a, 0f);
                Object.DestroyImmediate(log.GetComponent<Collider>());
            }
            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Flame";
            Object.DestroyImmediate(flame.GetComponent<Collider>());
            flame.transform.SetParent(f, false);
            flame.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            flame.transform.localScale = new Vector3(0.7f, 1.1f, 0.7f);
            flame.GetComponent<Renderer>().sharedMaterial = m.Fire;
        }

        // ---------- Скальные уступы (z 66…122): проходы между скал, вышки снайперов ----------

        private static void BuildQuarryLedges(Transform environment, EnvContext ctx, QuarryMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Ledges");
            // Гряды скал поперёк с проходами — ряды «уступов»
            CreateWallAlongX(d, "Ledge_1", 82f, -100f, 100f, new[] { (-70f, 6f), (-20f, 6f), (30f, 6f), (80f, 6f) }, m.RockDark, 5f);
            CreateWallAlongX(d, "Ledge_2", 102f, -100f, 100f, new[] { (-88f, 6f), (-45f, 6f), (5f, 6f), (55f, 6f) }, m.Rock, 5f);
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector3(-95f + (float)rng.NextDouble() * 190f, 0f, 70f + (float)rng.NextDouble() * 48f);
                if (Mathf.Abs(p.z - 82f) < 4f || Mathf.Abs(p.z - 102f) < 4f)
                {
                    continue;
                }
                CreateRock(d, p, new Vector3(3f + (float)rng.NextDouble() * 4f, 2f + (float)rng.NextDouble() * 2.5f, 3f + (float)rng.NextDouble() * 3f),
                    (float)rng.NextDouble() * 90f, i % 2 == 0 ? m.Rock : m.RockDark);
            }
            CreateWatchtower(d, new Vector3(-50f, 0f, 74f), m.Wood);
            CreateWatchtower(d, new Vector3(40f, 0f, 92f), m.Wood);
            CreateWatchtower(d, new Vector3(-10f, 0f, 112f), m.Wood);
            JunkCrate(d, ctx, crates, new Vector3(-86f, 0f, 92f));
            JunkCrate(d, ctx, crates, new Vector3(70f, 0f, 112f));
            JunkCrate(d, ctx, crates, new Vector3(10f, 0f, 74f));
        }

        // ---------- Двор штаба (z 128…225): штаб, склад украденного, сейф главаря ----------

        private static StashGate BuildQuarryHeadquarters(Transform environment, EnvContext ctx, QuarryMaterials m, Counter crates)
        {
            Transform hq = JunkDistrict(environment, "Headquarters");
            // Баррикада с воротами
            CreateSandbagWall(hq, new Vector3(-52f, 0f, 130f), 96f, 0f, m.Sandbag);
            CreateSandbagWall(hq, new Vector3(56f, 0f, 130f), 88f, 0f, m.Sandbag);
            CreateCar(hq, new Vector3(-1f, 0f, 131f), 5f, m.Rust, true, 905);
            // Штаб: дом с комнатами
            var office = QuarryChild(hq, "HQ_Office", new Vector3(0f, 0f, 198f));
            CreateRoomWalls(office, 26f, 14f, 3.6f, 0, 3f, m.Trailer);
            CreateBox("Partition_W", new Vector3(-5f, 1.8f, 2f), new Vector3(0.3f, 3.6f, 10f), m.Trailer, office);
            CreateBox("Partition_E", new Vector3(5f, 1.8f, 2f), new Vector3(0.3f, 3.6f, 10f), m.Trailer, office);
            GameObject roof = CreateBox("HQ_Roof", new Vector3(0f, 3.8f, 0f), new Vector3(27f, 0.3f, 15f), m.Rust, office);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            CreateBox("Desk", new Vector3(0f, 0.45f, 4f), new Vector3(3f, 0.9f, 1.4f), m.Wood, office);
            JunkCrate(office, ctx, crates, new Vector3(-9f, 0f, 4f));
            JunkCrate(office, ctx, crates, new Vector3(9f, 0f, 4f));
            CreateBox("Generator", new Vector3(18f, 0.8f, 186f), new Vector3(3f, 1.6f, 2f), m.MachineDark, hq);
            CreateSandbagRing(hq, new Vector3(-20f, 0f, 150f), m.Sandbag);
            CreateSandbagRing(hq, new Vector3(22f, 0f, 148f), m.Sandbag);
            CreateWatchtower(hq, new Vector3(30f, 0f, 210f), m.Wood);
            CreateSiren(hq, new Vector3(-12f, 0f, 160f), m);

            // Склад: вагончик с дверью, внутри — ящик с украденным с базы
            var store = QuarryChild(hq, "Storehouse", new Vector3(-44f, 0f, 196f));
            CreateRoomWalls(store, 12f, 8f, 3f, 3, 2.4f, m.Trailer); // дверь на восток, во двор
            GameObject stash = CreateBox("StolenStash", new Vector3(-47f, 0.6f, 196f), new Vector3(1.6f, 1.2f, 1.2f), m.Gold, hq);
            stash.isStatic = false;
            var container = stash.AddComponent<LootContainer>();
            LootTable stashLoot = SaveLootTable("LT_RaiderStash", 2, 4, ctx.Items,
                ("ammo_rifle_ap", 10, 20, 0.6f), ("ammo_pistol_ap", 12, 24, 0.6f), ("grenade", 1, 3, 0.5f),
                ("molotov", 1, 2, 0.4f), ("medkit", 1, 2, 0.5f), ("fuel", 2, 5, 0.5f), ("food_can", 2, 5, 0.5f),
                ("ammo_shotgun", 8, 16, 0.4f), ("ammo_rifle", 10, 20, 0.4f));
            var containerSo = new SerializedObject(container);
            containerSo.FindProperty("lootTable").objectReferenceValue = stashLoot;
            containerSo.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            containerSo.FindProperty("searchTime").floatValue = 3f;
            containerSo.ApplyModifiedPropertiesWithoutUndo();
            stash.AddComponent<StolenStash>();

            // Сейф главаря: бронекомната с кодовым замком (ворота на запад, во двор)
            Transform vaultRoot = JunkDistrict(environment, "Vault");
            var spec = new StashSpec
            {
                X0 = 40f, X1 = 64f, Z0 = 178f, Z1 = 206f, GateZ = 192f, Height = 3.4f,
                Wall = m.MachineDark, Door = m.Steel, Gold = m.Gold,
                RemoteNotice = "ui.raid.safe_locked",
                LootName = "LT_Quarry_Safe",
                Loot = new (string, int, int, float)[]
                {
                    ("ammo_rifle_ap", 15, 30, 0.8f), ("ammo_pistol_ap", 20, 40, 0.7f), ("ammo_rifle_inc", 10, 20, 0.5f),
                    ("grenade", 2, 4, 0.6f), ("medkit", 2, 3, 0.6f), ("rifle_fragment", 1, 2, 0.3f),
                    ("assault_rifle_fragment", 1, 2, 0.3f), ("fuel", 4, 8, 0.4f), ("ammo_rifle", 20, 30, 0.7f),
                },
                Crates = new[] { new Vector3(58f, 0f, 200f), new Vector3(58f, 0f, 184f), new Vector3(50f, 0f, 192f) },
            };
            return BuildStashCompound(vaultRoot, ctx, new List<Vector3>(), spec);
        }

        private static void CreateSandbagWall(Transform parent, Vector3 center, float length, float angle, Material material)
        {
            GameObject wall = CreateBox("Sandbags", center + Vector3.up * QuarryBarricadeHeight * 0.5f,
                new Vector3(length, QuarryBarricadeHeight, 1.2f), material, parent);
            wall.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        /// <summary>Пост: подкова из мешков, открытая на север (от входа).</summary>
        private static void CreateSandbagRing(Transform parent, Vector3 center, Material material)
        {
            var ring = new GameObject("SandbagPost").transform;
            ring.SetParent(parent, false);
            ring.localPosition = center;
            CreateBox("Front", new Vector3(0f, QuarryBarricadeHeight * 0.5f, -2f), new Vector3(5f, QuarryBarricadeHeight, 1f), material, ring);
            CreateBox("Left", new Vector3(-2.5f, QuarryBarricadeHeight * 0.5f, -0.5f), new Vector3(1f, QuarryBarricadeHeight, 3f), material, ring);
            CreateBox("Right", new Vector3(2.5f, QuarryBarricadeHeight * 0.5f, -0.5f), new Vector3(1f, QuarryBarricadeHeight, 3f), material, ring);
        }

        /// <summary>Вышка снайпера (вид): ноги, площадка и крыша без коллайдеров, снайпер стоит у основания.</summary>
        private static void CreateWatchtower(Transform parent, Vector3 position, Material wood)
        {
            var t = new GameObject("Watchtower").transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            foreach (Vector3 leg in new[] { new Vector3(-1.2f, 0f, -1.2f), new Vector3(1.2f, 0f, -1.2f), new Vector3(-1.2f, 0f, 1.2f), new Vector3(1.2f, 0f, 1.2f) })
            {
                GameObject l = CreateBox("Leg", leg + Vector3.up * 2.5f, new Vector3(0.25f, 5f, 0.25f), wood, t);
                Object.DestroyImmediate(l.GetComponent<Collider>());
            }
            GameObject deck = CreateBox("Deck", new Vector3(0f, 5f, 0f), new Vector3(3.2f, 0.2f, 3.2f), wood, t);
            Object.DestroyImmediate(deck.GetComponent<Collider>());
            GameObject roof = CreateBox("Roof", new Vector3(0f, 7f, 0f), new Vector3(3.6f, 0.2f, 3.6f), wood, t);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
        }

        private static void CreateExcavator(Transform parent, Vector3 position, float angle, Material yellow, Material dark)
        {
            var e = new GameObject("Excavator").transform;
            e.SetParent(parent, false);
            e.localPosition = position;
            e.localRotation = Quaternion.Euler(0f, angle, 0f);
            CreateBox("Tracks", new Vector3(0f, 0.6f, 0f), new Vector3(4f, 1.2f, 5f), dark, e);
            CreateBox("Body", new Vector3(0f, 2f, -0.4f), new Vector3(3.4f, 1.8f, 3.6f), yellow, e);
            CreateBox("Cab", new Vector3(-0.9f, 3.4f, 0.6f), new Vector3(1.4f, 1.2f, 1.6f), dark, e);
            GameObject boom = CreateBox("Boom", new Vector3(0.6f, 3.8f, 3.2f), new Vector3(0.6f, 0.6f, 5f), yellow, e);
            boom.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            Object.DestroyImmediate(boom.GetComponent<Collider>());
            CreateBox("Bucket", new Vector3(0.6f, 0.7f, 5.6f), new Vector3(1.6f, 1.4f, 1.2f), dark, e);
        }

        private static void CreateDumpTruck(Transform parent, string name, Vector3 position, float angle, Material yellow, Material dark)
        {
            var d = new GameObject(name).transform;
            d.SetParent(parent, false);
            d.localPosition = position;
            d.localRotation = Quaternion.Euler(0f, angle, 0f);
            CreateBox("Chassis", new Vector3(0f, 0.9f, 0f), new Vector3(3.4f, 1.4f, 7.5f), dark, d);
            CreateBox("Bed", new Vector3(0f, 2.4f, -1f), new Vector3(3.6f, 1.8f, 5f), yellow, d);
            CreateBox("Cab", new Vector3(0f, 2.3f, 2.8f), new Vector3(3f, 1.8f, 1.8f), yellow, d);
        }

        private static void CreateTrailer(Transform parent, EnvContext ctx, string name, Vector3 position, float angle,
            Material material, bool open)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (!open)
            {
                CreateBox("Body", new Vector3(0f, 1.4f, 0f), new Vector3(3f, 2.8f, 7f), material, t);
                return;
            }
            CreateRoomWalls(t, 3.2f, 7f, 2.8f, 2, 1.6f, material);
            CreateLootCrate("Crate", new Vector3(0.6f, 0.5f, 2f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, t);
        }


        // ---------- Сорванец и охрана ----------

        private static ZombieData GetOrCreateBossSorvanetsData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossSorvanetsDataPath);
            if (data != null)
            {
                return data;
            }
            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_sorvanets";
            data.devName = "Сорванец (главарь рейдеров)";
            data.nameKey = "enemy.boss_sorvanets.name";
            data.maxHealth = 2200f; // баланс 17.12
            data.aimPriority = 1.5f;
            data.armor = 0.3f;             // хороший бронежилет — бронебойные в помощь
            data.wanderSpeed = 2f;
            data.investigateSpeed = 3f;
            data.chaseSpeed = 3.8f;
            data.attackKind = ZombieAttackKind.Ranged;
            data.attackRange = 15f;
            data.attackDamage = 8f;
            data.attackCooldown = 2.8f;
            data.dropChance = 1f;
            data.xpReward = 400;
            data.spawnWeight = 0f;
            data.scale = 1.2f;
            data.bodyColor = new Color(0.20f, 0.20f, 0.24f);
            data.armColor = new Color(0.55f, 0.12f, 0.10f);
            AssetDatabase.CreateAsset(data, BossSorvanetsDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossSorvanetsAndGuards(BossContext ctx, StashGate vault)
        {
            PlaceCampGuards(ctx.Raiders, vault);

            ZombieData data = GetOrCreateBossSorvanetsData();
            LootTable loot = SaveLootTable("LT_Boss_Sorvanets", 5, 7, ctx.Items,
                ("ammo_rifle", 20, 40, 1f), ("ammo_rifle_ap", 15, 30, 0.8f), ("ammo_pistol_ap", 20, 40, 0.7f),
                ("grenade", 2, 4, 0.7f), ("medkit", 2, 3, 0.8f),
                ("rifle_fragment", 1, 3, 0.6f), ("assault_rifle_fragment", 1, 3, 0.6f), ("armor_plate", 2, 3, 1.4f));

            float s = data.scale;
            Material jacket = GetOrCreateMaterial("Boss_Sorvanets_Jacket", data.bodyColor);
            Material accent = GetOrCreateMaterial("Boss_Sorvanets_Accent", data.armColor);
            Material skin = GetOrCreateMaterial("Raider_Skin", new Color(0.80f, 0.62f, 0.50f));
            Material cap = GetOrCreateMaterial("Boss_Sorvanets_Cap", new Color(0.10f, 0.10f, 0.12f));
            Material gun = GetOrCreateMaterial("Raider_Gun", new Color(0.12f, 0.12f, 0.13f));
            Material smoke = GetOrCreateUnlitMaterial("Smoke", new Color(0.55f, 0.55f, 0.58f));
            Material bulletMat = GetOrCreateUnlitMaterial("RaiderBullet", new Color(1f, 0.85f, 0.35f));
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Sorvanets");
            boss.transform.position = SorvanetsStart + new Vector3(0f, s, 0f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(0.95f, 0.9f, 0.85f) * s;
            body.transform.localPosition = new Vector3(0f, -0.1f, 0f) * s;
            body.GetComponent<Renderer>().sharedMaterial = jacket;
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(boss.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.82f, 0f) * s;
            head.transform.localScale = Vector3.one * 0.48f * s;
            head.GetComponent<Renderer>().sharedMaterial = skin;
            CreateVisualPart("Cap", boss.transform, new Vector3(0f, 1.02f, 0.05f) * s, new Vector3(0.5f, 0.14f, 0.55f) * s, cap);
            CreateVisualPart("CapVisor", boss.transform, new Vector3(0f, 0.97f, 0.32f) * s, new Vector3(0.4f, 0.04f, 0.2f) * s, cap);
            CreateVisualPart("Vest", boss.transform, new Vector3(0f, 0.15f, 0f) * s, new Vector3(1f, 0.65f, 0.95f) * s, accent);
            CreateVisualPart("Gun", boss.transform, new Vector3(0.18f, 0.3f, 0.95f) * s, new Vector3(0.14f, 0.16f, 1f) * s, gun);
            GameObject armL = CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.32f, 0.3f, 0.38f) * s,
                new Vector3(0.16f, 0.16f, 0.65f) * s, jacket, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.32f, 0.3f, 0.38f) * s,
                new Vector3(0.16f, 0.16f, 0.65f) * s, jacket, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);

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
            agent.angularSpeed = 540f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.3f;
            agent.enabled = false;

            var boss2 = boss.AddComponent<BossSorvanets>();
            var so = new SerializedObject(boss2);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "raider_camp"; // MarkBossDefeated не вызывается — он не умирает
            so.FindProperty("wakeRadius").floatValue = 22f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = null;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("escapePoint").vector3Value = new Vector3(-30f, 0f, 216f); // за штабом
            so.FindProperty("smokeMaterial").objectReferenceValue = smoke;
            so.FindProperty("bulletMaterial").objectReferenceValue = bulletMat;
            foreach (var (field, effect) in new[] { ("rifleFlash", "FX_Muzzle_Auto"), ("rifleShell", "FX_Shell_Rifle"),
                         ("sawedFlash", "FX_Muzzle_Shotgun"), ("sawedShell", "FX_Shell_Shotgun") })
            {
                so.FindProperty(field).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Effects/" + effect + ".prefab");
            }
            so.FindProperty("grenadePrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Grenade>("Assets/_Project/Prefabs/P_Grenade.prefab");
            so.FindProperty("reinforcementPoint").vector3Value = new Vector3(0f, 0f, 186f); // у дверей штаба
            var reinforcement = new List<RaiderAI>();
            foreach (string id in new[] { "raider_shooter", "raider_brawler" })
            {
                if (ctx.Raiders != null && ctx.Raiders.TryGetValue(id, out RaiderAI r))
                {
                    reinforcement.Add(r);
                }
            }
            SerializedProperty rp = so.FindProperty("reinforcementPrefabs");
            rp.arraySize = reinforcement.Count;
            for (int i = 0; i < reinforcement.Count; i++)
            {
                rp.GetArrayElementAtIndex(i).objectReferenceValue = reinforcement[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return boss2;
        }

        /// <summary>
        /// Охрана лагеря на постах (как префабы в сцене): стрелки, штурмовики, снайперы у вышек. Трое — помощники
        /// Сорванца (красная повязка, крепче): у каждого цифра кода от сейфа (<see cref="SafeLock"/>).
        /// </summary>
        private static void PlaceCampGuards(Dictionary<string, RaiderAI> raiders, StashGate vault)
        {
            if (raiders == null)
            {
                return;
            }
            var root = new GameObject("CampGuards").transform;
            var posts = new (string id, Vector3 position, float facing, bool lieutenant)[]
            {
                // Внешний КПП
                ("raider_shooter", new Vector3(-6f, 0f, -156f), 180f, false),
                ("raider_brawler", new Vector3(8f, 0f, -155f), 180f, false),
                ("raider_sniper", new Vector3(-20f, 0f, -152f), 180f, false),
                ("raider_sniper", new Vector3(24f, 0f, -150f), 170f, false),
                // Стоянка техники
                ("raider_shooter", new Vector3(-24f, 0f, -118f), 180f, false),
                ("raider_brawler", new Vector3(20f, 0f, -102f), 200f, false),
                ("raider_sniper", new Vector3(-36f, 0f, -100f), 160f, false),
                // Склад взрывчатки и дробилка
                ("raider_shooter", new Vector3(-56f, 0f, -44f), 150f, false),
                ("raider_brawler", new Vector3(-70f, 0f, -60f), 120f, false),
                ("raider_shooter", new Vector3(60f, 0f, -40f), 200f, false),
                ("raider_shooter", new Vector3(86f, 0f, -52f), 220f, false),
                // Жилой городок
                ("raider_shooter", new Vector3(-20f, 0f, 30f), 180f, false),
                ("raider_shooter", new Vector3(22f, 0f, 32f), 180f, false),
                ("raider_brawler", new Vector3(-50f, 0f, 12f), 150f, false),
                ("raider_brawler", new Vector3(50f, 0f, 34f), 210f, false),
                ("raider_sniper", new Vector3(0f, 0f, 20f), 180f, false),
                ("raider_shooter", new Vector3(-62f, 0f, 34f), 170f, true),
                // Скальные уступы
                ("raider_sniper", new Vector3(-50f, 0f, 74f), 180f, false),
                ("raider_sniper", new Vector3(40f, 0f, 92f), 200f, false),
                ("raider_sniper", new Vector3(-10f, 0f, 112f), 180f, false),
                ("raider_shooter", new Vector3(60f, 0f, 74f), 190f, false),
                ("raider_brawler", new Vector3(-75f, 0f, 112f), 160f, true),
                // Двор штаба
                ("raider_shooter", new Vector3(-20f, 0f, 151f), 180f, false),
                ("raider_shooter", new Vector3(22f, 0f, 149f), 180f, false),
                ("raider_brawler", new Vector3(6f, 0f, 140f), 180f, false),
                ("raider_sniper", new Vector3(30f, 0f, 210f), 200f, false),
                ("raider_shooter", new Vector3(34f, 0f, 194f), 270f, true),
            };
            var carriers = new List<CodeCarrier>();
            Material bandana = GetOrCreateMaterial("RaiderBandana", new Color(0.7f, 0.12f, 0.1f));
            int index = 0;
            foreach (var post in posts)
            {
                if (!raiders.TryGetValue(post.id, out RaiderAI prefab) || prefab == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root);
                go.name = (post.lieutenant ? "Lieutenant_" : "Guard_") + (++index) + "_" + post.id;
                float y = prefab.Data != null ? prefab.Data.scale : 1f;
                go.transform.position = new Vector3(post.position.x, y, post.position.z);
                go.transform.rotation = Quaternion.Euler(0f, post.facing, 0f);
                if (post.lieutenant)
                {
                    // Помощник: красная повязка на голове и пояс (видно издалека)
                    GameObject band = CreateBox("Bandana", new Vector3(0f, 0.78f, 0f), new Vector3(0.56f, 0.14f, 0.56f), bandana, go.transform);
                    Object.DestroyImmediate(band.GetComponent<Collider>());
                    band.isStatic = false;
                    GameObject sash = CreateBox("Sash", new Vector3(0f, 0.1f, 0f), new Vector3(0.9f, 0.16f, 0.8f), bandana, go.transform);
                    Object.DestroyImmediate(sash.GetComponent<Collider>());
                    sash.isStatic = false;
                    // «Кубики» спрячет модель рейдера; на ней повязку и кушак показывает CodeCarrier
                    var carrier = go.AddComponent<CodeCarrier>();
                    carrier.SetupInEditor(AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/carrier_wear.fbx"),
                        GetOrCreateMaterial("CarrierRed", new Color(0.42f, 0.045f, 0.04f)));
                    carriers.Add(carrier);
                }
            }
            if (vault != null)
            {
                vault.gameObject.AddComponent<SafeLock>().SetupInEditor(vault, carriers.ToArray());
            }
        }
    }
}
