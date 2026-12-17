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
    /// Локация 2 — Мясокомбинат, босс Мясник (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 80×140: на юге погрузочная зона (старт, выход, фуры), за стеной цеха —
    /// слева холодильные камеры с узкими коридорами, справа цеха с конвейерами и тушами на крюках,
    /// на севере главный цех с колоннами — арена Мясника (врезается в колонну на рывке → оглушён).
    /// Меню: Survival Life → Create Meat Plant Scene (Мясник).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MeatPlantScenePath = "Assets/_Project/Scenes/Raid_MeatPlant.unity";
        private const string BossButcherDataPath = ZombieDataFolder + "/Z_BossButcher.asset";
        private const float MeatHalfWidth = 40f;
        private const float MeatHalfLength = 70f;
        private const float MeatFrontWallZ = -38f; // стена цехов (за ней — погрузка)
        private const float MeatHallZ = 30f;       // стена главного цеха (арены)

        [MenuItem("Survival Life/Create Meat Plant Scene (Мясник)")]
        public static void CreateMeatPlantScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = MeatPlantScenePath,
                Title = "Raid_MeatPlant",
                LocationId = "meat_plant",
                BuildEnvironment = BuildMeatPlantEnvironment,
                CrateLoot = items => SaveLootTable("LT_MeatPlant", 2, 3, items,
                    ("food_can", 1, 3, 0.9f), ("water", 1, 2, 0.4f), ("metal", 2, 4, 0.6f), ("parts", 1, 2, 0.4f),
                    ("cloth", 1, 2, 0.4f), ("fuel", 1, 1, 0.25f),
                    ("ammo_pistol", 6, 12, 0.5f), ("ammo_shotgun", 3, 8, 0.35f), ("ammo_rifle", 4, 10, 0.3f),
                    ("ammo_pistol_ap", 6, 12, 0.2f), ("ammo_rifle_ap", 4, 10, 0.15f),
                    ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.06f), ("grenade", 1, 1, 0.08f), ("molotov", 1, 1, 0.08f),
                    ("rifle_fragment", 1, 1, 0.05f), ("assault_rifle_fragment", 1, 1, 0.04f)),
                PlayerStart = new Vector3(0f, 0f, -64f),
                ExtractionPosition = new Vector3(-34f, 0f, -65f),
                SpawnPoints = new[]
                {
                    // Погрузка
                    new Vector3(-34f, 0f, -48f), new Vector3(34f, 0f, -60f),
                    // Перекрёстки коридоров холодильников
                    new Vector3(-28f, 0f, -25f), new Vector3(-17f, 0f, -3f), new Vector3(-28f, 0f, 8f),
                    new Vector3(-17f, 0f, 19f),
                    // Цеха (между конвейерами)
                    new Vector3(13f, 0f, -27f), new Vector3(25f, 0f, -9f), new Vector3(37f, 0f, 3f),
                    new Vector3(13f, 0f, 21f), new Vector3(-2f, 0f, 0f),
                },
                MaxAlive = 10,
                ZombieIds = new[] { "walker", "brute", "runner" },
                NavMeshSize = new Vector3(MeatHalfWidth * 2f + 4f, 10f, MeatHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossButcher,
            });
        }

        private static void BuildMeatPlantEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material floor = GetOrCreateMaterial("Meat_Floor", new Color(0.42f, 0.44f, 0.45f));
            Material wall = GetOrCreateMaterial("Meat_Wall", new Color(0.62f, 0.60f, 0.56f));
            Material cold = GetOrCreateMaterial("Meat_ColdRoom", new Color(0.78f, 0.84f, 0.88f));
            Material steel = GetOrCreateMaterial("Meat_Steel", new Color(0.45f, 0.48f, 0.52f));
            Material belt = GetOrCreateMaterial("Meat_Belt", new Color(0.15f, 0.15f, 0.16f));
            Material carcass = GetOrCreateMaterial("Meat_Carcass", new Color(0.62f, 0.28f, 0.26f));
            Material truck = GetOrCreateMaterial("Meat_Truck", new Color(0.80f, 0.80f, 0.78f));
            Material cab = GetOrCreateMaterial("Meat_TruckCab", new Color(0.55f, 0.15f, 0.12f));
            Material pallet = GetOrCreateMaterial("Meat_Pallet", new Color(0.55f, 0.42f, 0.26f));
            Material column = GetOrCreateMaterial("Meat_Column", new Color(0.50f, 0.50f, 0.52f));

            var rng = new System.Random(2024); // одинаковая карта у обоих

            // Пол 80×140
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(MeatHalfWidth * 0.2f, 1f, MeatHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = floor;
            ground.isStatic = true;

            // Периметр
            float w = MeatHalfWidth, l = MeatHalfLength;
            CreateBox("Wall_North", new Vector3(0f, 2f, l), new Vector3(w * 2f + 1f, 4f, 1f), wall, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), wall, environment);
            CreateBox("Wall_East", new Vector3(w, 2f, 0f), new Vector3(1f, 4f, l * 2f + 1f), wall, environment);
            CreateBox("Wall_West", new Vector3(-w, 2f, 0f), new Vector3(1f, 4f, l * 2f + 1f), wall, environment);

            // Стена цехов с тремя воротами (x = -22, 0, 22)
            CreateWallWithGaps("FrontWall", MeatFrontWallZ, new[] { -22f, 0f, 22f }, 5f, 4f, wall, environment);

            BuildLoadingZone(environment, ctx, truck, cab, pallet);
            BuildColdRooms(environment, ctx, cold, carcass, steel, rng);
            BuildWorkshops(environment, ctx, steel, belt, carcass, rng);
            BuildButcherHall(environment, wall, column, belt, carcass);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -62f)),
                ("ammo_rifle_ap", 40, new Vector3(-4.5f, 0.35f, -62f)),
                ("ammo_pistol_ap", 36, new Vector3(-6f, 0.35f, -62f)),
                ("grenade", 4, new Vector3(3f, 0.35f, -62f)),
                ("shotgun", 1, new Vector3(4.5f, 0.35f, -62f)),
                ("ammo_shotgun", 24, new Vector3(6f, 0.35f, -62f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -60.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -59f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -59f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -59f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -59f)),
            });
        }

        /// <summary>Стена вдоль X на заданном z с проёмами (центры проёмов по X).</summary>
        private static void CreateWallWithGaps(string name, float z, float[] gapCenters, float gapWidth, float height,
            Material material, Transform parent)
        {
            float left = -MeatHalfWidth;
            int index = 0;
            var points = new System.Collections.Generic.List<float>(gapCenters);
            points.Sort();
            foreach (float gap in points)
            {
                float right = gap - gapWidth * 0.5f;
                if (right - left > 0.1f)
                {
                    CreateBox(name + "_" + (++index), new Vector3((left + right) * 0.5f, height * 0.5f, z),
                        new Vector3(right - left, height, 0.8f), material, parent);
                }
                left = gap + gapWidth * 0.5f;
            }
            if (MeatHalfWidth - left > 0.1f)
            {
                CreateBox(name + "_" + (++index), new Vector3((left + MeatHalfWidth) * 0.5f, height * 0.5f, z),
                    new Vector3(MeatHalfWidth - left, height, 0.8f), material, parent);
            }
        }

        private static void BuildLoadingZone(Transform environment, EnvContext ctx, Material truck, Material cab,
            Material pallet)
        {
            var zone = new GameObject("LoadingZone").transform;
            zone.SetParent(environment, false);

            CreateTruck(zone, "Truck_1", new Vector3(-22f, 0f, -52f), 0f, truck, cab);
            CreateTruck(zone, "Truck_2", new Vector3(14f, 0f, -55f), 15f, truck, cab);
            CreateTruck(zone, "Truck_3", new Vector3(30f, 0f, -47f), -10f, truck, cab);

            // Поддоны (низкие укрытия)
            Vector3[] pallets =
            {
                new Vector3(-10f, 0f, -48f), new Vector3(-12f, 0f, -45f), new Vector3(6f, 0f, -44f),
                new Vector3(24f, 0f, -62f), new Vector3(-30f, 0f, -58f),
            };
            for (int i = 0; i < pallets.Length; i++)
            {
                CreateBox("Pallets_" + (i + 1), pallets[i] + Vector3.up * 0.6f, new Vector3(2f, 1.2f, 1.6f), pallet, zone);
            }

            CreateLootCrate("Crate_Loading_1", new Vector3(-16f, 0.5f, -60f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, zone);
            CreateLootCrate("Crate_Loading_2", new Vector3(20f, 0.5f, -42f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, zone);
            CreateLootCrate("Crate_Loading_3", new Vector3(36f, 0.5f, -66f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, zone);
        }

        private static void CreateTruck(Transform parent, string name, Vector3 position, float angle, Material body,
            Material cabMaterial)
        {
            var truck = new GameObject(name).transform;
            truck.SetParent(parent, false);
            truck.localPosition = position;
            truck.localRotation = Quaternion.Euler(0f, angle, 0f);
            CreateBox("Trailer", new Vector3(0f, 1.7f, 0f), new Vector3(2.6f, 3f, 9f), body, truck);
            CreateBox("Cab", new Vector3(0f, 1.3f, -5.9f), new Vector3(2.4f, 2.4f, 2.6f), cabMaterial, truck);
        }

        /// <summary>Холодильные камеры: сетка блоков 8×8 с коридорами по 3 м; часть — пустые комнаты с дверью и лутом.</summary>
        private static void BuildColdRooms(Transform environment, EnvContext ctx, Material cold, Material carcass,
            Material steel, System.Random rng)
        {
            var block = new GameObject("ColdRooms").transform;
            block.SetParent(environment, false);

            float[] xs = { -33.5f, -22.5f, -11.5f };
            float[] zs = { -30.5f, -19.5f, -8.5f, 2.5f, 13.5f, 24.5f };
            const float size = 8f;
            const float height = 3.5f;
            const float thickness = 0.4f;
            int roomIndex = 0;

            foreach (float z in zs)
            {
                foreach (float x in xs)
                {
                    var cell = new GameObject("Cold_" + (++roomIndex)).transform;
                    cell.SetParent(block, false);
                    cell.localPosition = new Vector3(x, 0f, z);

                    if (rng.NextDouble() > 0.45)
                    {
                        // Закрытая камера — сплошной блок
                        CreateBox("Block", new Vector3(0f, height * 0.5f, 0f), new Vector3(size, height, size), cold, cell);
                        continue;
                    }

                    // Комната с дверью на случайной стороне
                    int doorSide = rng.Next(4); // 0 юг, 1 север, 2 запад, 3 восток
                    const float door = 2.4f;
                    float half = size * 0.5f;
                    for (int side = 0; side < 4; side++)
                    {
                        bool alongX = side < 2;
                        float offset = side == 0 || side == 2 ? -half : half;
                        Vector3 center = alongX ? new Vector3(0f, height * 0.5f, offset) : new Vector3(offset, height * 0.5f, 0f);
                        if (side != doorSide)
                        {
                            Vector3 wallSize = alongX ? new Vector3(size, height, thickness) : new Vector3(thickness, height, size);
                            CreateBox("Wall_" + side, center, wallSize, cold, cell);
                            continue;
                        }
                        float piece = (size - door) * 0.5f;
                        float shift = door * 0.5f + piece * 0.5f;
                        Vector3 a = alongX ? new Vector3(-shift, 0f, 0f) : new Vector3(0f, 0f, -shift);
                        Vector3 pieceSize = alongX ? new Vector3(piece, height, thickness) : new Vector3(thickness, height, piece);
                        CreateBox("Wall_" + side + "_a", center + a, pieceSize, cold, cell);
                        CreateBox("Wall_" + side + "_b", center - a, pieceSize, cold, cell);
                    }

                    // Туши на крюках и ящик
                    CreateCarcass(cell, new Vector3(-2f, 0f, 2f), carcass, steel);
                    if (rng.NextDouble() < 0.6)
                    {
                        CreateCarcass(cell, new Vector3(2f, 0f, 2f), carcass, steel);
                    }
                    CreateLootCrate("Crate", new Vector3(0f, 0.5f, -1.5f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, cell);
                }
            }
        }

        /// <summary>Цеха: конвейеры вдоль Z (с разрывами для прохода), станки, ряды туш на крюках, ящики.</summary>
        private static void BuildWorkshops(Transform environment, EnvContext ctx, Material steel, Material belt,
            Material carcass, System.Random rng)
        {
            var shop = new GameObject("Workshops").transform;
            shop.SetParent(environment, false);

            float[] conveyorX = { 4f, 16f, 28f };
            foreach (float x in conveyorX)
            {
                CreateConveyor(shop, "Conveyor_" + x + "_S", new Vector3(x, 0f, -21f), 22f, belt, steel);
                CreateConveyor(shop, "Conveyor_" + x + "_N", new Vector3(x, 0f, 12f), 24f, belt, steel);
                CreateBox("Machine_" + x, new Vector3(x, 1.25f, -34f), new Vector3(3f, 2.5f, 3f), steel, shop);
            }

            // Туши на крюках (рельс над головой + туши) между конвейерами
            float[] railX = { 10f, 22f, 34f };
            int carcassIndex = 0;
            foreach (float x in railX)
            {
                GameObject rail = CreateBox("Rail_" + x, new Vector3(x, 3.1f, -6f), new Vector3(0.15f, 0.15f, 56f), steel, shop);
                Object.DestroyImmediate(rail.GetComponent<Collider>());
                for (float z = -30f; z <= 20f; z += 6f)
                {
                    if (rng.NextDouble() < 0.3)
                    {
                        continue;
                    }
                    CreateCarcass(shop, new Vector3(x, 0f, z), carcass, steel, "Carcass_" + (++carcassIndex));
                }
            }

            // Ящики
            Vector3[] crates =
            {
                new Vector3(7f, 0.5f, -28f), new Vector3(19f, 0.5f, -15f), new Vector3(31f, 0.5f, -30f),
                new Vector3(7f, 0.5f, 4f), new Vector3(19f, 0.5f, 22f), new Vector3(37f, 0.5f, 14f),
                new Vector3(-1f, 0.5f, -20f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                CreateLootCrate("Crate_Shop_" + (i + 1), crates[i], ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, shop);
            }
        }

        private static void CreateConveyor(Transform parent, string name, Vector3 center, float length, Material belt,
            Material steel)
        {
            var conveyor = new GameObject(name).transform;
            conveyor.SetParent(parent, false);
            conveyor.localPosition = center;
            CreateBox("Frame", new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, length), steel, conveyor);
            GameObject top = CreateBox("Belt", new Vector3(0f, 0.85f, 0f), new Vector3(1.4f, 0.1f, length), belt, conveyor);
            Object.DestroyImmediate(top.GetComponent<Collider>());
        }

        private static void CreateCarcass(Transform parent, Vector3 position, Material carcass, Material steel,
            string name = "Carcass")
        {
            var c = new GameObject(name).transform;
            c.SetParent(parent, false);
            c.localPosition = position;
            GameObject hook = CreateBox("Hook", new Vector3(0f, 2.75f, 0f), new Vector3(0.08f, 0.7f, 0.08f), steel, c);
            Object.DestroyImmediate(hook.GetComponent<Collider>());
            CreateBox("Body", new Vector3(0f, 1.6f, 0f), new Vector3(0.8f, 1.6f, 0.5f), carcass, c);
        }

        /// <summary>Главный цех — арена: стена с воротами по центру и сетка колонн (в них врезается Мясник).</summary>
        private static void BuildButcherHall(Transform environment, Material wall, Material column, Material belt,
            Material carcass)
        {
            var hall = new GameObject("ButcherHall").transform;
            hall.SetParent(environment, false);

            CreateWallWithGaps("HallWall", MeatHallZ, new[] { 0f }, 6f, 4f, wall, hall);
            CreateBox("HallGate_L", new Vector3(-3.3f, 2.25f, MeatHallZ), new Vector3(0.6f, 4.5f, 1f), column, hall);
            CreateBox("HallGate_R", new Vector3(3.3f, 2.25f, MeatHallZ), new Vector3(0.6f, 4.5f, 1f), column, hall);

            float[] xs = { -28f, -14f, 0f, 14f, 28f };
            float[] zs = { 40f, 52f, 64f };
            int index = 0;
            foreach (float z in zs)
            {
                foreach (float x in xs)
                {
                    if (Mathf.Approximately(x, 0f) && Mathf.Approximately(z, 52f))
                    {
                        continue; // тут стоит Мясник
                    }
                    GameObject pillar = CreateBox("Column_" + (++index), new Vector3(x, 3f, z),
                        new Vector3(1.8f, 6f, 1.8f), column, hall);
                    pillar.AddComponent<StunPillar>();
                }
            }

            // Пара туш у стен — атмосфера (у стен рывок и так останавливается)
            CreateCarcass(hall, new Vector3(-36f, 0f, 46f), carcass, column, "Carcass_Hall_1");
            CreateCarcass(hall, new Vector3(36f, 0f, 58f), carcass, column, "Carcass_Hall_2");
        }

        /// <summary>Тестовое снаряжение у старта: только при запуске сцены напрямую (см. DevTestLoot).</summary>
        private static void CreateTestLoot(EnvContext ctx, (string id, int amount, Vector3 position)[] entries)
        {
            var test = new GameObject("TestLoot (только при запуске сцены напрямую)").transform;
            test.gameObject.AddComponent<DevTestLoot>();
            foreach (var t in entries)
            {
                ItemData item = ctx.Items.GetById(t.id);
                if (item == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ctx.PickupPrefab.gameObject, test);
                go.name = "Pickup_" + t.id;
                go.transform.position = t.position;
                var so = new SerializedObject(go.GetComponent<ItemPickup>());
                so.FindProperty("item").objectReferenceValue = item;
                so.FindProperty("amount").intValue = t.amount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------- Мясник ----------

        private static ZombieData GetOrCreateBossButcherData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossButcherDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_butcher";
            data.devName = "Мясник (босс)";
            data.nameKey = "enemy.boss_butcher.name";
            data.maxHealth = 1500f;
            data.aimPriority = 1.5f;
            data.armor = 0.6f;               // обычные пули −60%, бронебойные — полный урон
            data.explosiveMultiplier = 2f;   // с учётом брони взрыв выходит ×1.4
            data.wanderSpeed = 1.2f;
            data.investigateSpeed = 2f;
            data.chaseSpeed = 2.5f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 3f;
            data.attackDamage = 35f;
            data.attackCooldown = 1.8f;
            data.dropChance = 1f;
            data.xpReward = 300;
            data.spawnWeight = 0f;
            data.scale = 2.3f;
            data.bodyColor = new Color(0.72f, 0.52f, 0.48f);
            data.armColor = new Color(0.62f, 0.42f, 0.38f);

            AssetDatabase.CreateAsset(data, BossButcherDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossButcher(BossContext ctx)
        {
            ZombieData data = GetOrCreateBossButcherData();
            LootTable loot = SaveLootTable("LT_Boss_Butcher", 3, 5, ctx.Items,
                ("food_can", 3, 6, 1f), ("metal", 4, 8, 1f), ("ammo_rifle_ap", 10, 20, 0.8f),
                ("ammo_pistol_ap", 15, 30, 0.8f), ("ammo_shotgun_inc", 8, 16, 0.5f), ("medkit", 1, 2, 0.6f),
                ("grenade", 1, 2, 0.5f), ("rifle_fragment", 1, 2, 0.4f), ("assault_rifle_fragment", 1, 2, 0.4f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Butcher", data.bodyColor);
            Material armMat = GetOrCreateMaterial("Boss_Butcher_Arms", data.armColor);
            Material apronMat = GetOrCreateMaterial("Boss_Butcher_Apron", new Color(0.82f, 0.78f, 0.70f));
            Material bloodMat = GetOrCreateMaterial("Boss_Butcher_Blood", new Color(0.45f, 0.06f, 0.05f));
            Material steelMat = GetOrCreateMaterial("Boss_Butcher_Steel", new Color(0.70f, 0.72f, 0.75f));
            Material stunMat = GetOrCreateUnlitMaterial("Boss_Stun", new Color(1f, 0.9f, 0.2f));
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Butcher");
            boss.transform.position = new Vector3(0f, s, 52f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // смотрит на ворота
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.6f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(1.4f, 1f, 1.2f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Фартук с кровью
            CreateVisualPart("Apron", boss.transform, new Vector3(0f, -0.15f, 0.6f) * s,
                new Vector3(1.05f, 1.1f, 0.08f) * s, apronMat);
            CreateVisualPart("ApronBlood", boss.transform, new Vector3(0.15f, -0.05f, 0.65f) * s,
                new Vector3(0.45f, 0.35f, 0.06f) * s, bloodMat);

            // Руки: правая с тесаком, левая с крюком
            GameObject armL = CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.95f, -0.05f, 0.2f) * s,
                new Vector3(0.36f, 1.15f, 0.36f) * s, armMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.95f, -0.05f, 0.2f) * s,
                new Vector3(0.36f, 1.15f, 0.36f) * s, armMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            CreateVisualPart("Cleaver", boss.transform, new Vector3(1.0f, -0.55f, 0.65f) * s,
                new Vector3(0.06f, 0.45f, 0.8f) * s, steelMat);
            CreateVisualPart("Hook", boss.transform, new Vector3(-1.0f, -0.6f, 0.45f) * s,
                new Vector3(0.08f, 0.35f, 0.35f) * s, steelMat);

            // Оглушение: звёздочки над головой
            var stun = new GameObject("StunIndicator").transform;
            stun.SetParent(boss.transform, false);
            stun.localPosition = new Vector3(0f, 1.15f * s, 0f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                star.name = "Star_" + (i + 1);
                Object.DestroyImmediate(star.GetComponent<Collider>());
                star.transform.SetParent(stun, false);
                star.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.45f * s;
                star.transform.localScale = Vector3.one * 0.18f * s;
                star.GetComponent<Renderer>().sharedMaterial = stunMat;
            }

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
            agent.angularSpeed = 220f;
            agent.acceleration = 10f;
            agent.stoppingDistance = data.attackRange * 0.8f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var butcher = boss.AddComponent<BossButcher>();
            var so = new SerializedObject(butcher);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "meat_plant"; // = Data/Locations/L_MeatPlant.asset
            so.FindProperty("wakeRadius").floatValue = 20f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = ctx.Items.GetById("radio_copper_coil");
            so.FindProperty("radioPartChance").floatValue = 0.5f;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;
            so.FindProperty("stunIndicator").objectReferenceValue = stun.gameObject;
            so.FindProperty("chainMaterial").objectReferenceValue = steelMat;
            so.FindProperty("minionPrefab").objectReferenceValue = ctx.FindZombie("runner");
            so.ApplyModifiedPropertiesWithoutUndo();

            return butcher;
        }
    }
}
