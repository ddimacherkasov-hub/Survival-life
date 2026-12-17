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
    /// Локация 5 — Очистные сооружения, босс Матка (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 90×140: на юге административный корпус (старт, выход), за забором — круглые отстойники
    /// с кислотой (вечные опасные зоны, пройти можно, но жжёт и замедляет), лежащие трубы, «туннель» —
    /// узкий канал с высокими стенами по центру, насосные. На севере — центральный резервуар (круглая арена)
    /// с Маткой и кладками вокруг неё.
    /// Меню: Survival Life → Create Treatment Plant Scene (Матка).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string TreatmentScenePath = "Assets/_Project/Scenes/Raid_TreatmentPlant.unity";
        private const string BossMatriarchDataPath = ZombieDataFolder + "/Z_BossMatriarch.asset";
        private const float PlantHalfWidth = 45f;
        private const float PlantHalfLength = 70f;
        private const float PlantFenceZ = -46f;
        private static Vector3 ReservoirCenter => new Vector3(0f, 0f, 48f);
        private const float ReservoirRadius = 19f;

        [MenuItem("Survival Life/Create Treatment Plant Scene (Матка)")]
        public static void CreateTreatmentPlantScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = TreatmentScenePath,
                Title = "Raid_TreatmentPlant",
                LocationId = "treatment_plant",
                BuildEnvironment = BuildTreatmentPlantEnvironment,
                CrateLoot = items => SaveLootTable("LT_TreatmentPlant", 2, 3, items,
                    ("acid_grenade", 1, 1, 0.15f), ("molotov", 1, 1, 0.15f), ("fuel", 1, 2, 0.3f),
                    ("ammo_rifle_ap", 4, 10, 0.2f), ("ammo_pistol_ap", 6, 12, 0.2f),
                    ("ammo_shotgun_inc", 3, 8, 0.2f), ("ammo_rifle_inc", 4, 10, 0.15f),
                    ("ammo_pistol", 6, 12, 0.4f), ("ammo_rifle", 4, 10, 0.3f),
                    ("water", 1, 2, 0.5f), ("parts", 1, 3, 0.5f), ("metal", 1, 3, 0.4f),
                    ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.08f),
                    ("rifle_fragment", 1, 1, 0.06f), ("assault_rifle_fragment", 1, 1, 0.06f)),
                PlayerStart = new Vector3(0f, 0f, -64f),
                ExtractionPosition = new Vector3(-38f, 0f, -66f),
                SpawnPoints = new[]
                {
                    new Vector3(-38f, 0f, -52f), new Vector3(38f, 0f, -40f), new Vector3(0f, 0f, -30f),
                    new Vector3(-14f, 0f, -10f), new Vector3(14f, 0f, -24f), new Vector3(-40f, 0f, 4f),
                    new Vector3(40f, 0f, 10f), new Vector3(-12f, 0f, 24f), new Vector3(12f, 0f, 24f),
                    new Vector3(-38f, 0f, 42f), new Vector3(38f, 0f, 56f),
                },
                MaxAlive = 10,
                ZombieIds = new[] { "walker", "spitter", "runner", "larva" },
                NavMeshSize = new Vector3(PlantHalfWidth * 2f + 4f, 10f, PlantHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossMatriarch,
            });
        }

        private static void BuildTreatmentPlantEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material ground = GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f));
            Material concrete = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f));
            Material sludge = GetOrCreateMaterial("Plant_Sludge", new Color(0.22f, 0.30f, 0.14f));
            Material pipe = GetOrCreateMaterial("Plant_Pipe", new Color(0.30f, 0.40f, 0.48f));
            Material building = GetOrCreateMaterial("Plant_Building", new Color(0.52f, 0.50f, 0.46f));
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(PlantHalfWidth * 0.2f, 1f, PlantHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = ground;
            groundGo.isStatic = true;

            float w = PlantHalfWidth, l = PlantHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.5f, l), new Vector3(w * 2f + 1f, 3f, 1f), concrete, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.5f, -l), new Vector3(w * 2f + 1f, 3f, 1f), concrete, environment);
            CreateBox("Fence_East", new Vector3(w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), concrete, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.5f, 0f), new Vector3(1f, 3f, l * 2f + 1f), concrete, environment);

            // Юг: административный корпус, забор с воротами
            CreateBox("AdminBuilding", new Vector3(22f, 2f, -58f), new Vector3(14f, 4f, 8f), building, environment);
            CreateLootCrate("Crate_Admin_1", new Vector3(13f, 0.5f, -63f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            CreateLootCrate("Crate_Admin_2", new Vector3(-20f, 0.5f, -56f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            CreateWallAlongX(environment, "PlantFence", PlantFenceZ, -w, w, new[] { (0f, 8f), (-30f, 3f), (30f, 3f) },
                concrete, 3f);

            // Круглые отстойники с кислотой
            var basins = new GameObject("Basins").transform;
            basins.SetParent(environment, false);
            var basinCenters = new[]
            {
                new Vector3(-26f, 0f, -30f), new Vector3(26f, 0f, -30f),
                new Vector3(-26f, 0f, -2f), new Vector3(26f, 0f, -2f),
            };
            for (int i = 0; i < basinCenters.Length; i++)
            {
                CreateAcidBasin(basins, "Basin_" + (i + 1), basinCenters[i], 7f, concrete, sludge, hazardMat);
            }

            // «Туннель» — канал с высокими стенами по центру, с боковыми проходами к отстойникам
            var channel = new GameObject("Channel").transform;
            channel.SetParent(environment, false);
            var sideGaps = new[] { (-30f, 4f), (-2f, 4f) };
            CreateWallAlongZ(channel, "Channel_W", -3.5f, -40f, 18f, sideGaps, concrete, 3f);
            CreateWallAlongZ(channel, "Channel_E", 3.5f, -40f, 18f, sideGaps, concrete, 3f);

            // Лежащие трубы (укрытия)
            CreateGroundPipe(environment, "Pipe_W", new Vector3(-26f, 0f, -16f), 22f, pipe);
            CreateGroundPipe(environment, "Pipe_E", new Vector3(26f, 0f, -16f), 22f, pipe);
            CreateGroundPipe(environment, "Pipe_NW", new Vector3(-24f, 0f, 22f), 16f, pipe);
            CreateGroundPipe(environment, "Pipe_NE", new Vector3(24f, 0f, 22f), 16f, pipe);

            // Насосные с лутом
            CreateBox("PumpHouse_W", new Vector3(-30f, 2f, 12f), new Vector3(10f, 4f, 7f), building, environment);
            CreateBox("PumpHouse_E", new Vector3(30f, 2f, 12f), new Vector3(10f, 4f, 7f), building, environment);

            var crates = new[]
            {
                new Vector3(0f, 0.5f, -36f), new Vector3(0f, 0.5f, 8f), new Vector3(-14f, 0.5f, -40f),
                new Vector3(14f, 0.5f, -12f), new Vector3(-40f, 0.5f, -14f), new Vector3(40f, 0.5f, -20f),
                new Vector3(-22f, 0.5f, 16f), new Vector3(22f, 0.5f, 16f), new Vector3(-38f, 0.5f, 30f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                CreateLootCrate("Crate_" + (i + 1), crates[i], ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            }

            BuildReservoir(environment, concrete, sludge, hazardMat);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("molotov", 6, new Vector3(-3f, 0.35f, -62f)),
                ("ammo_rifle_inc", 30, new Vector3(-4.5f, 0.35f, -62f)),
                ("rifle", 1, new Vector3(-6f, 0.35f, -62f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -62f)),
                ("ammo_shotgun_inc", 24, new Vector3(4.5f, 0.35f, -62f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -60.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -59f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -59f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -59f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -59f)),
            });
        }

        /// <summary>Круглый отстойник: бортик (без коллайдера — зайти можно), тёмная жижа и вечная кислотная зона.</summary>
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

        /// <summary>Центральный резервуар — арена: круглая стена с проёмом на юге, лужа за Маткой, бетонные блоки-укрытия.</summary>
        private static void BuildReservoir(Transform environment, Material concrete, Material sludge, Material hazardMat)
        {
            var reservoir = new GameObject("Reservoir").transform;
            reservoir.SetParent(environment, false);
            CreateRing(reservoir, "ReservoirWall", ReservoirCenter, ReservoirRadius, 3f, 0.8f, 44, 270f, 9f, concrete,
                withColliders: true);

            // Бетонные блоки внутри — укрытия от плевков
            foreach (Vector3 offset in new[]
                     {
                         new Vector3(-13f, 0f, -4f), new Vector3(13f, 0f, -4f), new Vector3(-12f, 0f, 9f),
                         new Vector3(12f, 0f, 9f), new Vector3(0f, 0f, -12f),
                     })
            {
                CreateBox("Block", ReservoirCenter + offset + Vector3.up * 0.7f, new Vector3(2.5f, 1.4f, 1.2f), concrete, reservoir);
            }

            // Кислотная лужа за Маткой
            CreateAcidBasin(reservoir, "ReservoirPool", ReservoirCenter + new Vector3(0f, 0f, 11f), 3.5f, concrete, sludge, hazardMat);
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
            so.ApplyModifiedPropertiesWithoutUndo();

            // Кладки вокруг Матки — сжечь огнём, иначе выводят личинок
            ZombieAI larva = ctx.FindZombie("larva");
            var eggsRoot = new GameObject("EggClutches").transform;
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                Vector3 position = ReservoirCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 11f;
                CreateEggClutch(eggsRoot, "EggClutch_" + (i + 1), position, matriarch, larva, eggMat);
            }

            return matriarch;
        }

        private static void CreateEggClutch(Transform parent, string name, Vector3 position, BossBase mother,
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

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 90f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(root.AddComponent<EggClutch>());
            so.FindProperty("mother").objectReferenceValue = mother;
            so.FindProperty("larvaPrefab").objectReferenceValue = larva;
            so.FindProperty("visual").objectReferenceValue = visual.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
