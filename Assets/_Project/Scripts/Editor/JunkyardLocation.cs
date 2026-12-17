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
    /// Локация 1 — Автосвалка, босс Бугай (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 90×150: старт и выход на юге, ряды разбитых машин (укрытия/лабиринт),
    /// кран, пресс, на севере — огороженная арена Бугая.
    /// Меню: Survival Life → Create Junkyard Scene.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkyardScenePath = "Assets/_Project/Scenes/Raid_Junkyard.unity";
        private const string BossBruteDataPath = ZombieDataFolder + "/Z_BossBrute.asset";
        private const float JunkHalfWidth = 45f;   // карта 90 × 150 м
        private const float JunkHalfLength = 75f;
        private const float ArenaSouthZ = 40f;     // арена Бугая: z от 40 до северного забора
        private const float ArenaHalfWidth = 24f;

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
                PlayerStart = new Vector3(0f, 0f, -68f),
                ExtractionPosition = new Vector3(-36f, 0f, -68f),
                SpawnPoints = new[]
                {
                    // Между рядами машин (ряды на z = -58, -48 ... 62)
                    new Vector3(-38f, 0f, -53f), new Vector3(38f, 0f, -53f), new Vector3(0f, 0f, -43f),
                    new Vector3(-38f, 0f, -33f), new Vector3(38f, 0f, -23f), new Vector3(-15f, 0f, -13f),
                    new Vector3(30f, 0f, -3f), new Vector3(-38f, 0f, 7f), new Vector3(38f, 0f, 7f),
                    new Vector3(0f, 0f, 27f), new Vector3(-36f, 0f, 37f), new Vector3(36f, 0f, 37f),
                    new Vector3(-36f, 0f, 57f), new Vector3(36f, 0f, 67f),
                },
                MaxAlive = 11,
                ZombieIds = new[] { "walker", "brute" },
                NavMeshSize = new Vector3(JunkHalfWidth * 2f + 4f, 10f, JunkHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossBrute,
            });
        }

        private static void BuildJunkyardEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material dirt = GetOrCreateMaterial("Junk_Dirt", new Color(0.40f, 0.36f, 0.30f));
            Material fence = GetOrCreateMaterial("Junk_Fence", new Color(0.35f, 0.33f, 0.32f));
            Material tire = GetOrCreateMaterial("Junk_Tire", new Color(0.12f, 0.12f, 0.12f));
            Material crane = GetOrCreateMaterial("Junk_Crane", new Color(0.85f, 0.62f, 0.12f));
            Material press = GetOrCreateMaterial("Junk_Press", new Color(0.30f, 0.34f, 0.40f));
            Material[] cars =
            {
                GetOrCreateMaterial("Junk_CarRust", new Color(0.55f, 0.30f, 0.18f)),
                GetOrCreateMaterial("Junk_CarBlue", new Color(0.25f, 0.33f, 0.45f)),
                GetOrCreateMaterial("Junk_CarRed", new Color(0.55f, 0.18f, 0.16f)),
                GetOrCreateMaterial("Junk_CarGray", new Color(0.50f, 0.50f, 0.48f)),
            };

            // Земля 90×150 (Plane 1×1 = 10×10 м)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(JunkHalfWidth * 0.2f, 1f, JunkHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = dirt;
            ground.isStatic = true;

            // Забор по периметру
            float w = JunkHalfWidth, l = JunkHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);

            // Детерминированный «рандом»: карта одинаковая у обоих при пересоздании
            var rng = new System.Random(1337);

            // Ряды машин: в каждом ряду 2 прохода в разных местах — лабиринт.
            // Выше z = 32 ряды только по бокам от арены.
            var carsRoot = new GameObject("Cars").transform;
            carsRoot.SetParent(environment, false);
            int carIndex = 0;
            for (float z = -58f; z <= 66f; z += 10f)
            {
                bool besideArena = z > ArenaSouthZ - 6f;
                float gapA = -w + 6f + (float)rng.NextDouble() * (w - 10f);
                float gapB = 4f + (float)rng.NextDouble() * (w - 10f);
                for (float x = -w + 4f; x <= w - 4f; x += 5.5f)
                {
                    if (Mathf.Abs(x - gapA) < 4f || Mathf.Abs(x - gapB) < 4f)
                    {
                        continue; // проход
                    }
                    if (besideArena && Mathf.Abs(x) < ArenaHalfWidth + 4f)
                    {
                        continue; // на месте арены
                    }
                    if (z < -50f && Mathf.Abs(x) < 8f)
                    {
                        continue; // площадка старта
                    }
                    float jitterZ = ((float)rng.NextDouble() - 0.5f) * 1.6f;
                    float angle = ((float)rng.NextDouble() - 0.5f) * 30f;
                    CreateCar(carsRoot, new Vector3(x, 0f, z + jitterZ), angle, cars[carIndex % cars.Length],
                        stacked: rng.NextDouble() < 0.22, carIndex++);
                }
            }

            // Между рядами: груды покрышек (низкие укрытия) и ящики с лутом
            var tiresRoot = new GameObject("Tires").transform;
            tiresRoot.SetParent(environment, false);
            int tireIndex = 0;
            int crateIndex = 0;
            for (float z = -53f; z <= 70f; z += 10f)
            {
                bool besideArena = z > ArenaSouthZ - 2f;
                int count = 2 + rng.Next(2);
                for (int i = 0; i < count; i++)
                {
                    float x = -w + 5f + (float)rng.NextDouble() * (w * 2f - 10f);
                    if (besideArena && Mathf.Abs(x) < ArenaHalfWidth + 3f)
                    {
                        continue;
                    }
                    if (Mathf.Abs(x - 19f) < 5f && Mathf.Abs(z + 2f) < 5f)
                    {
                        continue; // кран
                    }
                    if (Mathf.Abs(x + 30f) < 6f && Mathf.Abs(z - 18f) < 5f)
                    {
                        continue; // пресс
                    }
                    var position = new Vector3(x, 0f, z + ((float)rng.NextDouble() - 0.5f) * 2f);
                    if (i == 0 || rng.NextDouble() < 0.35)
                    {
                        CreateLootCrate("Crate_" + (++crateIndex), position + Vector3.up * 0.5f,
                            ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
                    }
                    else
                    {
                        CreateTirePile(tiresRoot, "TirePile_" + (++tireIndex), position, tire, 2 + rng.Next(2));
                    }
                }
            }

            // Кран: башня + стрела над свалкой
            CreateBox("Crane_Tower", new Vector3(19f, 5f, -2f), new Vector3(2.5f, 10f, 2.5f), crane, environment);
            GameObject arm = CreateBox("Crane_Arm", new Vector3(11f, 10.3f, -2f), new Vector3(18f, 0.7f, 1f), crane, environment);
            Object.DestroyImmediate(arm.GetComponent<Collider>()); // висит в воздухе — не мешает
            CreateBox("Crane_Base", new Vector3(19f, 0.3f, -2f), new Vector3(5f, 0.6f, 5f), crane, environment);

            // Пресс для машин
            CreateBox("CarPress", new Vector3(-30f, 1.75f, 18f), new Vector3(8f, 3.5f, 5f), press, environment);
            CreateBox("CarPress_Cubes", new Vector3(-24.5f, 0.6f, 18.5f), new Vector3(2f, 1.2f, 2f), cars[0], environment);
            CreateBox("CarPress_Cubes_2", new Vector3(-24.5f, 1.8f, 18.3f), new Vector3(2f, 1.2f, 2f), cars[2], environment);

            BuildBruteArena(environment, fence, cars, tire);

            // Тестовое оружие у старта: только если сцену открыли напрямую (с базы со сборами — исчезает)
            var test = new GameObject("TestLoot (только при запуске сцены напрямую)").transform;
            test.gameObject.AddComponent<DevTestLoot>();
            var testItems = new (string id, int amount, Vector3 position)[]
            {
                ("shotgun", 1, new Vector3(3f, 0.35f, -66f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -66f)),
                ("rifle", 1, new Vector3(-3f, 0.35f, -66f)),
                ("ammo_rifle_ap", 30, new Vector3(-4.5f, 0.35f, -66f)),
                ("medkit", 2, new Vector3(0f, 0.35f, -64.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -63f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -63f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -63f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -63f)),
            };
            foreach (var t in testItems)
            {
                ItemData item = ctx.Items.GetById(t.id);
                if (item == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ctx.PickupPrefab.gameObject, test);
                go.transform.position = t.position;
                go.name = "Pickup_" + t.id;
                var pickupSo = new SerializedObject(go.GetComponent<ItemPickup>());
                pickupSo.FindProperty("item").objectReferenceValue = item;
                pickupSo.FindProperty("amount").intValue = t.amount;
                pickupSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildBruteArena(Transform environment, Material fence, Material[] cars, Material tire)
        {
            var arena = new GameObject("BruteArena").transform;
            arena.SetParent(environment, false);

            // Забор арены: южная стена с воротами по центру (x от -4 до 4) + боковые стены до северного забора
            float z0 = ArenaSouthZ, hw = ArenaHalfWidth;
            float sideLen = JunkHalfLength - z0;
            float southPart = hw - 4.5f;
            CreateBox("ArenaFence_SW", new Vector3(-(4.5f + southPart * 0.5f), 1.5f, z0), new Vector3(southPart, 3f, 0.6f), fence, arena);
            CreateBox("ArenaFence_SE", new Vector3(4.5f + southPart * 0.5f, 1.5f, z0), new Vector3(southPart, 3f, 0.6f), fence, arena);
            CreateBox("ArenaFence_W", new Vector3(-hw, 1.5f, z0 + sideLen * 0.5f), new Vector3(0.6f, 3f, sideLen), fence, arena);
            CreateBox("ArenaFence_E", new Vector3(hw, 1.5f, z0 + sideLen * 0.5f), new Vector3(0.6f, 3f, sideLen), fence, arena);
            CreateBox("ArenaGate_L", new Vector3(-4.3f, 1.75f, z0), new Vector3(0.5f, 3.5f, 0.8f), fence, arena);
            CreateBox("ArenaGate_R", new Vector3(4.3f, 1.75f, z0), new Vector3(0.5f, 3.5f, 0.8f), fence, arena);

            // Внутри — укрытия от обломков
            CreateCar(arena, new Vector3(-14f, 0f, 50f), 25f, cars[1], false, 100);
            CreateCar(arena, new Vector3(15f, 0f, 53f), -15f, cars[2], false, 101);
            CreateCar(arena, new Vector3(-8f, 0f, 66f), 70f, cars[3], true, 102);
            CreateCar(arena, new Vector3(12f, 0f, 68f), -60f, cars[0], false, 103);
            CreateTirePile(arena, "ArenaTires_1", new Vector3(-4f, 0f, 60f), tire, 2);
            CreateTirePile(arena, "ArenaTires_2", new Vector3(6f, 0f, 46f), tire, 2);
            CreateTirePile(arena, "ArenaTires_3", new Vector3(-18f, 0f, 62f), tire, 3);
            CreateTirePile(arena, "ArenaTires_4", new Vector3(19f, 0f, 44f), tire, 2);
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

        private static void CreateTirePile(Transform parent, string name, Vector3 position, Material material, int height)
        {
            var pile = new GameObject(name).transform;
            pile.SetParent(parent, false);
            pile.localPosition = position;
            for (int i = 0; i < height; i++)
            {
                GameObject t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                t.name = "Tire_" + (i + 1);
                t.transform.SetParent(pile, false);
                t.transform.localPosition = new Vector3(i % 2 * 0.15f, 0.2f + i * 0.4f, 0f);
                t.transform.localScale = new Vector3(1.4f, 0.2f, 1.4f);
                t.GetComponent<Renderer>().sharedMaterial = material;
                t.isStatic = true;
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
            boss.transform.position = new Vector3(0f, s, 58f);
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
