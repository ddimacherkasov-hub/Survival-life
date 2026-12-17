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
    /// Локация 4 — Нефтебаза, босс Пироман (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 90×150: на юге въезд (старт, выход, бензовозы, КПП), за забором резервуарный парк
    /// (12 огромных цистерн, часть в обваловке, эстакады труб, горящие участки, бочки с топливом),
    /// на севере насосная станция — арена Пиромана с цистернами кислоты и бочками.
    /// Меню: Survival Life → Create Oil Depot Scene (Пироман).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string OilDepotScenePath = "Assets/_Project/Scenes/Raid_OilDepot.unity";
        private const string BossPyroDataPath = ZombieDataFolder + "/Z_BossPyro.asset";
        private const float OilHalfWidth = 45f;
        private const float OilHalfLength = 75f;
        private const float OilGateZ = -50f;   // забор между въездом и парком
        private const float OilArenaZ = 34f;   // забор насосной станции (арена)
        private const float OilArenaHalfWidth = 30f;

        [MenuItem("Survival Life/Create Oil Depot Scene (Пироман)")]
        public static void CreateOilDepotScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = OilDepotScenePath,
                Title = "Raid_OilDepot",
                LocationId = "oil_depot",
                BuildEnvironment = BuildOilDepotEnvironment,
                CrateLoot = items => SaveLootTable("LT_OilDepot", 2, 3, items,
                    ("fuel", 1, 3, 0.9f), ("molotov", 1, 1, 0.3f), ("ammo_rifle_inc", 4, 10, 0.25f),
                    ("ammo_shotgun_inc", 3, 8, 0.25f), ("metal", 1, 3, 0.5f), ("parts", 1, 2, 0.4f),
                    ("ammo_pistol", 6, 12, 0.5f), ("ammo_rifle", 4, 10, 0.3f), ("ammo_shotgun", 3, 8, 0.3f),
                    ("acid_grenade", 1, 1, 0.1f), ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.06f),
                    ("rifle_fragment", 1, 1, 0.05f), ("assault_rifle_fragment", 1, 1, 0.05f)),
                PlayerStart = new Vector3(0f, 0f, -68f),
                ExtractionPosition = new Vector3(-38f, 0f, -70f),
                SpawnPoints = new[]
                {
                    // Въезд
                    new Vector3(-36f, 0f, -58f), new Vector3(36f, 0f, -62f),
                    // Проезды между цистернами (x = 0, ±21, ±40)
                    new Vector3(-21f, 0f, -38f), new Vector3(21f, 0f, -30f), new Vector3(0f, 0f, -20f),
                    new Vector3(-40f, 0f, -8f), new Vector3(40f, 0f, 4f), new Vector3(21f, 0f, 14f),
                    new Vector3(-21f, 0f, 20f), new Vector3(0f, 0f, 26f),
                    // Сбоку от насосной
                    new Vector3(-38f, 0f, 50f), new Vector3(38f, 0f, 62f),
                },
                MaxAlive = 10,
                ZombieIds = new[] { "walker", "charred", "armored" },
                NavMeshSize = new Vector3(OilHalfWidth * 2f + 4f, 12f, OilHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossPyro,
            });
        }

        private static void BuildOilDepotEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material ground = GetOrCreateMaterial("Oil_Ground", new Color(0.33f, 0.31f, 0.28f));
            Material fence = GetOrCreateMaterial("Oil_Fence", new Color(0.40f, 0.40f, 0.42f));
            Material tank = GetOrCreateMaterial("Oil_Tank", new Color(0.78f, 0.78f, 0.74f));
            Material tankBand = GetOrCreateMaterial("Oil_TankBand", new Color(0.75f, 0.35f, 0.12f));
            Material dike = GetOrCreateMaterial("Oil_Dike", new Color(0.50f, 0.47f, 0.42f));
            Material pipe = GetOrCreateMaterial("Oil_Pipe", new Color(0.62f, 0.55f, 0.22f));
            Material barrel = GetOrCreateMaterial("Oil_Barrel", new Color(0.75f, 0.15f, 0.10f));
            Material acidTank = GetOrCreateMaterial("Oil_AcidTank", new Color(0.35f, 0.75f, 0.25f));
            Material building = GetOrCreateMaterial("Oil_Building", new Color(0.55f, 0.52f, 0.48f));
            Material cab = GetOrCreateMaterial("Oil_TruckCab", new Color(0.20f, 0.35f, 0.55f));
            Material explosionMat = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f));
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);

            var rng = new System.Random(4242);

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(OilHalfWidth * 0.2f, 1f, OilHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = ground;
            groundGo.isStatic = true;

            // Периметр
            float w = OilHalfWidth, l = OilHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.5f, l), new Vector3(w * 2f + 1f, 3f, 1f), fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.5f, -l), new Vector3(w * 2f + 1f, 3f, 1f), fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), fence, environment);

            // Въезд: забор с воротами по центру и двумя калитками, КПП, бензовозы
            CreateWallAlongX(environment, "GateFence", OilGateZ, -w, w, new[] { (0f, 8f), (-30f, 3f), (30f, 3f) }, fence, 3f);
            CreateBox("GuardBooth", new Vector3(8f, 1.5f, -55f), new Vector3(3f, 3f, 3f), building, environment);
            GameObject barrier = CreateBox("GateBarrier", new Vector3(-2f, 1f, OilGateZ - 1f), new Vector3(6f, 0.15f, 0.15f), tankBand, environment);
            Object.DestroyImmediate(barrier.GetComponent<Collider>());
            CreateFuelTanker(environment, "Tanker_1", new Vector3(-22f, 0f, -60f), 10f, tank, cab);
            CreateFuelTanker(environment, "Tanker_2", new Vector3(22f, 0f, -58f), -15f, tank, cab);
            CreateLootCrate("Crate_Gate_1", new Vector3(-12f, 0.5f, -64f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            CreateLootCrate("Crate_Gate_2", new Vector3(34f, 0.5f, -70f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);

            // Резервуарный парк: 12 цистерн, часть в обваловке (низкие стенки — укрытие)
            var farm = new GameObject("TankFarm").transform;
            farm.SetParent(environment, false);
            float[] tankX = { -30f, -12f, 12f, 30f };
            float[] tankZ = { -36f, -12f, 12f };
            int tankIndex = 0;
            foreach (float z in tankZ)
            {
                foreach (float x in tankX)
                {
                    var center = new Vector3(x, 0f, z);
                    CreateStorageTank(farm, "Tank_" + (++tankIndex), center, tank, tankBand);
                    if (rng.NextDouble() < 0.5)
                    {
                        int gapSide = x < 0 ? 3 : 2; // проход в обваловку — со стороны центрального проезда
                        CreateDike(farm, "Dike_" + tankIndex, center, 13f, gapSide, dike);
                    }
                }
            }

            // Эстакады труб между рядами цистерн (с разрывами на проездах x = 0, ±21, ±40)
            foreach (float z in new[] { -24f, 0f, 24f })
            {
                CreateWallAlongX(farm, "PipeRack_" + z, z, -w, w,
                    new[] { (0f, 6f), (-21f, 5f), (21f, 5f), (-40f, 5f), (40f, 5f) }, pipe, 1.2f); // низкие — укрытие
            }

            // Горящие участки
            var fires = new[]
            {
                new Vector3(-5f, 0f, -30f), new Vector3(30f, 0f, -24f + 4f), new Vector3(-30f, 0f, 4f),
                new Vector3(8f, 0f, 18f), new Vector3(-21f, 0f, -12f),
            };
            for (int i = 0; i < fires.Length; i++)
            {
                var fire = new GameObject("PermanentFire_" + (i + 1));
                fire.transform.SetParent(farm, false);
                fire.transform.localPosition = fires[i];
                var so = new SerializedObject(fire.AddComponent<PermanentFire>());
                so.FindProperty("radius").floatValue = 2.2f + (float)rng.NextDouble();
                so.FindProperty("dps").floatValue = 12f;
                so.FindProperty("hazardMaterial").objectReferenceValue = hazardMat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Бочки с топливом (кучками у проездов) — прострелить против толпы
            var barrels = new GameObject("Barrels").transform;
            barrels.SetParent(environment, false);
            var clusters = new[]
            {
                new Vector3(-4f, 0f, -44f), new Vector3(19f, 0f, -42f), new Vector3(-23f, 0f, -20f),
                new Vector3(4f, 0f, -6f), new Vector3(23f, 0f, 6f), new Vector3(-19f, 0f, 28f),
                new Vector3(38f, 0f, -14f), new Vector3(-40f, 0f, 16f),
            };
            int barrelIndex = 0;
            foreach (Vector3 c in clusters)
            {
                int count = 2 + rng.Next(3);
                for (int i = 0; i < count; i++)
                {
                    Vector3 offset = new Vector3((i % 2) * 0.9f, 0f, (i / 2) * 0.9f);
                    CreateFuelBarrel(barrels, "Barrel_" + (++barrelIndex), c + offset, barrel, explosionMat, hazardMat);
                }
            }

            // Ящики по проездам
            var crates = new[]
            {
                new Vector3(-21f, 0.5f, -45f), new Vector3(0f, 0.5f, -36f), new Vector3(21f, 0.5f, -18f),
                new Vector3(-40f, 0.5f, -30f), new Vector3(40f, 0.5f, 20f), new Vector3(0f, 0.5f, 6f),
                new Vector3(-21f, 0.5f, 8f), new Vector3(21f, 0.5f, 30f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                CreateLootCrate("Crate_" + (i + 1), crates[i], ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, farm);
            }

            BuildPumpStation(environment, ctx, fence, building, pipe, acidTank, barrel, explosionMat, hazardMat);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("acid_grenade", 6, new Vector3(-3f, 0.35f, -66f)),
                ("rifle", 1, new Vector3(-4.5f, 0.35f, -66f)),
                ("ammo_rifle_ap", 40, new Vector3(-6f, 0.35f, -66f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -66f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -66f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -64.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -63f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -63f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -63f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -63f)),
            });
        }

        /// <summary>Насосная станция — арена: забор с воротами, насосная, цистерны кислоты, бочки, трубы.</summary>
        private static void BuildPumpStation(Transform environment, EnvContext ctx, Material fence, Material building,
            Material pipe, Material acidMat, Material barrelMat, Material explosionMat, Material hazardMat)
        {
            var arena = new GameObject("PumpStation").transform;
            arena.SetParent(environment, false);
            float hw = OilArenaHalfWidth;

            CreateWallAlongX(arena, "ArenaFence_S", OilArenaZ, -hw, hw, new[] { (0f, 6f) }, fence, 3f);
            CreateWallAlongZ(arena, "ArenaFence_W", -hw, OilArenaZ, OilHalfLength, new (float, float)[0], fence, 3f);
            CreateWallAlongZ(arena, "ArenaFence_E", hw, OilArenaZ, OilHalfLength, new (float, float)[0], fence, 3f);

            CreateBox("PumpHouse", new Vector3(-17f, 2f, 64f), new Vector3(10f, 4f, 7f), building, arena);
            CreateBox("Pump_1", new Vector3(16f, 0.8f, 66f), new Vector3(3f, 1.6f, 2f), pipe, arena);
            CreateBox("Pump_2", new Vector3(22f, 0.8f, 66f), new Vector3(3f, 1.6f, 2f), pipe, arena);
            CreateBox("ArenaPipe", new Vector3(0f, 0.6f, 47f), new Vector3(12f, 1.2f, 1.2f), pipe, arena);

            // Цистерны кислоты — прострелить, разлить, заманить Пиромана (кислота ×2)
            CreateAcidTank(arena, "AcidTank_1", new Vector3(-14f, 0f, 44f), acidMat, hazardMat);
            CreateAcidTank(arena, "AcidTank_2", new Vector3(15f, 0f, 46f), acidMat, hazardMat);
            CreateAcidTank(arena, "AcidTank_3", new Vector3(4f, 0f, 62f), acidMat, hazardMat);

            int index = 0;
            foreach (Vector3 c in new[] { new Vector3(-6f, 0f, 40f), new Vector3(22f, 0f, 56f), new Vector3(-22f, 0f, 52f) })
            {
                for (int i = 0; i < 3; i++)
                {
                    CreateFuelBarrel(arena, "ArenaBarrel_" + (++index), c + new Vector3(i * 0.9f, 0f, 0f),
                        barrelMat, explosionMat, hazardMat);
                }
            }

            CreateLootCrate("Crate_Arena_1", new Vector3(-24f, 0.5f, 70f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, arena);
            CreateLootCrate("Crate_Arena_2", new Vector3(26f, 0.5f, 40f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, arena);
        }

        private static void CreateStorageTank(Transform parent, string name, Vector3 center, Material body, Material band)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = center;
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "Shell";
            shell.transform.SetParent(t, false);
            shell.transform.localPosition = new Vector3(0f, 4f, 0f);
            shell.transform.localScale = new Vector3(10f, 4f, 10f);
            shell.GetComponent<Renderer>().sharedMaterial = body;
            shell.isStatic = true;
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stripe.name = "Band";
            Object.DestroyImmediate(stripe.GetComponent<Collider>());
            stripe.transform.SetParent(t, false);
            stripe.transform.localPosition = new Vector3(0f, 5.5f, 0f);
            stripe.transform.localScale = new Vector3(10.1f, 0.4f, 10.1f);
            stripe.GetComponent<Renderer>().sharedMaterial = band;
        }

        /// <summary>Обваловка вокруг цистерны: 4 низкие стенки, в стенке gapSide (2 — запад, 3 — восток) проход.</summary>
        private static void CreateDike(Transform parent, string name, Vector3 center, float size, int gapSide, Material material)
        {
            var d = new GameObject(name).transform;
            d.SetParent(parent, false);
            d.localPosition = center;
            CreateRoomWalls(d, size, size, 0.9f, gapSide, 3f, material);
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
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Pyro");
            boss.transform.position = new Vector3(0f, s, 56f);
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
            so.ApplyModifiedPropertiesWithoutUndo();

            return pyro;
        }
    }
}
