using System.Collections.Generic;
using System.IO;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Меню Survival Life → Create Raid Prototype Scene.
    /// Собирает серую тестовую сцену рейда: земля, стены, ящики, герой-капсула со стрельбой,
    /// зомби (спавнер + NavMesh при старте), манекены-мишени, изометрическая камера,
    /// HUD (патроны, здоровье) и экранное управление для телефона.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Raid_Prototype.unity";
        private const string MaterialsRoot = "Assets/_Project/Art/Materials";
        private const string MaterialsFolder = MaterialsRoot + "/Prototype";
        private const string WeaponPath = "Assets/_Project/Data/Items/W_Pistol.asset";
        private const string BulletPrefabPath = "Assets/_Project/Prefabs/P_Bullet.prefab";
        private const string BulletViewName = "View";
        private const string LegacyZombiePrefabPath = "Assets/_Project/Prefabs/P_Zombie.prefab";
        private const string ZombieDataFolder = "Assets/_Project/Data/Enemies";
        private const string SpitPrefabPath = "Assets/_Project/Prefabs/P_Spit.prefab";
        private const string PickupPrefabPath = "Assets/_Project/Prefabs/P_ItemPickup.prefab";
        private const string GrenadePrefabPath = "Assets/_Project/Prefabs/P_Grenade.prefab";
        private const string MolotovPrefabPath = "Assets/_Project/Prefabs/P_Molotov.prefab";
        private const string AcidPrefabPath = "Assets/_Project/Prefabs/P_AcidGrenade.prefab";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";
        private const string LootTablesFolder = "Assets/_Project/Data/LootTables";
        private const int IgnoreRaycastLayer = 2;

        /// <summary>Общие материалы/предметы, которые получает генератор окружения локации.</summary>
        internal class EnvContext
        {
            public Material Ground, Wall, Crate;
            public LootTable CrateLoot;
            public ItemPickup PickupPrefab;
            public ItemDatabase Items;
        }

        /// <summary>Что получает генератор босса.</summary>
        internal class BossContext
        {
            public ItemDatabase Items;
            public ItemPickup PickupPrefab;
            public LootTable ZombieLoot;
            /// <summary>Зомби этой локации (для призыва миньонов боссом).</summary>
            public List<(ZombieAI prefab, float weight)> Zombies;
            /// <summary>Префабы рейдеров по id (raider_shooter…).</summary>
            public Dictionary<string, RaiderAI> Raiders;
            /// <summary>Плевок (для боссов-плевунов).</summary>
            public SpitProjectile SpitPrefab;

            public ZombieAI FindZombie(string id)
            {
                string prefabName = "P_Zombie_" + char.ToUpperInvariant(id[0]) + id.Substring(1);
                foreach (var z in Zombies)
                {
                    if (z.prefab != null && z.prefab.name == prefabName)
                    {
                        return z.prefab;
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// Описание локации рейда. Тестовый полигон и все локации с боссами собираются одним кодом
        /// (<see cref="BuildRaidScene"/>), отличаются только этим описанием.
        /// </summary>
        internal class RaidLayout
        {
            public string ScenePath;
            public string Title;
            public System.Action<EnvContext> BuildEnvironment;
            /// <summary>Таблица лута ящиков; null = LT_Crate.</summary>
            public System.Func<ItemDatabase, LootTable> CrateLoot;
            public Vector3 PlayerStart = Vector3.zero;
            public Vector3 ExtractionPosition = new Vector3(0f, 0f, -25f);
            public Vector3[] SpawnPoints;
            public int MaxAlive = 5;
            /// <summary>Размер области NavMesh (должен накрывать всю карту).</summary>
            public Vector3 NavMeshSize = new Vector3(64f, 10f, 64f);
            /// <summary>Середина этой области (ноль — середина карты).</summary>
            public Vector3 NavMeshCenter;
            /// <summary>Что видно на карте рейда, если область больше карты (подземелье в стороне). Пусто — вся область.</summary>
            public Bounds MapArea;
            /// <summary>Какие зомби водятся (id из ZombieSpecs); null = все.</summary>
            public string[] ZombieIds;
            /// <summary>Веса к ZombieIds по порядку; null = обычные из ZombieData.</summary>
            public float[] ZombieWeights;
            /// <summary>Мелкие припасы на земле, только ферма (оружия у старта нет: герой начинает с пистолетом).</summary>
            public bool TestContent;
            /// <summary>Засада рейдеров на этой локации (шанс от угрозы банды). В лагере рейдеров — выключить.</summary>
            public bool RaiderAmbush = true;
            /// <summary>Дополнительные точки выхода (без стрелки на экране).</summary>
            public Vector3[] ExtraExits;
            /// <summary>id локации (Data/Locations) — для счётчиков заданий (kills_at:…).</summary>
            public string LocationId;
            /// <summary>Шанс найти связанного выжившего (0–1). Точки — у ящиков вдали от старта и босса.</summary>
            public float RescueChance = 0.45f;
            /// <summary>Создать босса на сцене; null = без босса.</summary>
            public System.Func<BossContext, BossBase> BuildBoss;
            /// <summary>
            /// Большая карта: население по зонам (группы, «сон» вдали от героя, шум будит) вместо MaxAlive/SpawnPoints.
            /// SpawnPoints при этом нужны только засаде рейдеров.
            /// </summary>
            public ZombieZoneSpawner.Zone[] Zones;
            /// <summary>Ближе этого к герою зомби «живые» (для Zones).</summary>
            public float ZoneActiveRadius = 55f;
            /// <summary>Запечь NavMesh при генерации (быстрая загрузка), а не при старте рейда.</summary>
            public bool PrebakeNavMesh = true;
            /// <summary>Проба, а не локация: в список сцен игры не добавлять.</summary>
            public bool OutOfGame;
        }

        [MenuItem("Survival Life/Create Raid Prototype Scene")]
        public static void CreateScene()
        {
            BuildRaidScene(PrototypeLayout());
        }

        private static RaidLayout PrototypeLayout()
        {
            return new RaidLayout
            {
                ScenePath = PrototypeSceneBuilder.ScenePath,
                LocationId = "farm_outskirts",
                Title = "Raid_Prototype",
                BuildEnvironment = ctx => BuildEnvironment(ctx.Ground, ctx.Wall, ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab),
                PlayerStart = Vector3.zero,
                ExtractionPosition = new Vector3(0f, 0f, -25f),
                SpawnPoints = new[]
                {
                    new Vector3(-24f, 0f, 24f), new Vector3(0f, 0f, 25f), new Vector3(24f, 0f, 24f),
                    new Vector3(25f, 0f, 0f), new Vector3(24f, 0f, -24f),
                    new Vector3(-24f, 0f, -24f), new Vector3(-25f, 0f, 0f),
                },
                MaxAlive = 3,
                // Самая первая вылазка: только ходоки и изредка бегун
                ZombieIds = new[] { "walker", "runner" },
                ZombieWeights = new[] { 5f, 1f },
                TestContent = true,
            };
        }

        internal static void BuildRaidScene(RaidLayout layout)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (File.Exists(layout.ScenePath) &&
                !EditorUtility.DisplayDialog(layout.Title,
                    "Сцена " + layout.Title + " уже существует. Пересоздать её?", "Пересоздать", "Отмена"))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Material groundMat = GetOrCreateMaterial("Ground", new Color(0.42f, 0.55f, 0.32f));
            Material wallMat = GetOrCreateMaterial("Wall", new Color(0.55f, 0.47f, 0.38f));
            Material crateMat = GetOrCreateMaterial("Crate", new Color(0.70f, 0.52f, 0.30f));
            Material playerMat = GetOrCreateMaterial("Player", new Color(0.20f, 0.45f, 0.85f));
            Material accentMat = GetOrCreateMaterial("Accent", new Color(0.95f, 0.80f, 0.20f));
            Material markerMat = GetOrCreateMaterial("AimMarker", AimMarkerColor);

            Material pickupMat = GetOrCreateMaterial("Pickup", Color.white);
            Material grenadeMat = GetOrCreateMaterial("Grenade", new Color(0.20f, 0.32f, 0.18f));
            Material explosionMat = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f));
            Material hazardMat = GetOrCreateMaterial("Hazard", Color.white);
            Material molotovMat = GetOrCreateMaterial("Molotov", new Color(0.95f, 0.45f, 0.10f));
            Material acidMat = GetOrCreateMaterial("AcidGrenade", new Color(0.55f, 0.95f, 0.20f));
            Material extractionMat = GetOrCreateMaterial("Extraction", new Color(0.30f, 0.95f, 0.45f));

            ItemDatabase items = GetItemDatabase();
            ItemData ammo = items.GetById("ammo_pistol");
            ItemData bandage = items.GetById("bandage");
            ItemData grenadeItem = items.GetById("grenade");
            ItemData molotovItem = items.GetById("molotov");
            ItemData acidItem = items.GetById("acid_grenade");

            WeaponData pistol = GetOrCreateWeapon(ammo);
            EnsureExtraWeapons(items);
            LinkAltAmmo(items, "Assets/_Project/Data/Items/W_Pistol.asset", "ammo_pistol_ap");
            LinkAltAmmo(items, "Assets/_Project/Data/Items/W_UziDual.asset", "ammo_pistol_ap");
            LinkAltAmmo(items, "Assets/_Project/Data/Items/W_Rifle.asset", "ammo_rifle_ap", "ammo_rifle_inc");
            LinkAltAmmo(items, "Assets/_Project/Data/Items/W_AssaultRifle.asset", "ammo_rifle_ap", "ammo_rifle_inc");
            LinkAltAmmo(items, "Assets/_Project/Data/Items/W_Shotgun.asset", "ammo_shotgun_inc");
            Bullet bulletPrefab = GetOrCreateBulletPrefab(accentMat);
            Material tracerMat = GetOrCreateUnlitMaterial("Tracer", new Color(1f, 0.9f, 0.5f));
            tracerMat.SetFloat("_QueueOffset", 501f); // очередь 2501, после силуэта героя; само число renderQueue URP сбрасывает
            tracerMat.renderQueue = 2501;
            Material muzzleMat = GetOrCreateUnlitMaterial("MuzzleFlash", new Color(1f, 0.85f, 0.35f));
            EnsureBulletTrail(tracerMat);
            Grenade grenadePrefab = CreateGrenadePrefab(grenadeMat, explosionMat);
            ZoneThrowable molotovPrefab = CreateZoneThrowablePrefab(MolotovPrefabPath, "P_Molotov", molotovMat, hazardMat,
                radius: 3f, duration: 6f, dps: 22f, slow: 1f, noise: 10f,
                outer: new Color(1f, 0.42f, 0.08f), inner: new Color(1f, 0.82f, 0.25f),
                type: DamageType.Fire, afterburnDps: 8f, afterburnDuration: 2f);
            ZoneThrowable acidPrefab = CreateZoneThrowablePrefab(AcidPrefabPath, "P_AcidGrenade", acidMat, hazardMat,
                radius: 3.5f, duration: 7f, dps: 6f, slow: 0.35f, noise: 6f,
                outer: new Color(0.45f, 0.85f, 0.15f), inner: new Color(0.75f, 1f, 0.35f),
                type: DamageType.Acid, afterburnDps: 0f, afterburnDuration: 0f);
            var throwables = new List<(ItemData item, ThrownProjectile prefab)>
            {
                (grenadeItem, grenadePrefab), (molotovItem, molotovPrefab), (acidItem, acidPrefab),
            };
            ItemPickup pickupPrefab = CreatePickupPrefab(pickupMat);
            LootTable crateLoot = SaveLootTable("LT_Crate", 1, 2, items, // только ферма: она для обучения, добыча скромная
                ("ammo_pistol", 8, 16, 0.9f), ("wood", 2, 4, 0.4f), ("metal", 1, 3, 0.6f),
                ("cloth", 1, 3, 0.6f), ("bandage", 1, 2, 0.45f), ("medkit", 1, 1, 0.12f),
                ("food_can", 1, 2, 0.5f), ("water", 1, 2, 0.5f), ("fuel", 1, 1, 0.2f), ("parts", 1, 2, 0.3f),
                ("grenade", 1, 1, 0.12f), ("ammo_shotgun", 3, 8, 0.3f),
                ("molotov", 1, 1, 0.1f));
            LootTable zombieLoot = SaveLootTable("LT_Zombie", 1, 1, items,
                ("ammo_pistol", 5, 10, 1f), ("bandage", 1, 1, 0.3f), ("cloth", 1, 2, 0.4f), ("parts", 1, 1, 0.2f),
                ("ammo_shotgun", 3, 6, 0.4f), ("ammo_rifle", 5, 10, 0.35f));
            SpitProjectile spitPrefab = CreateSpitPrefab(AcidBlobMaterial());
            List<(ZombieAI prefab, float weight)> zombies = CreateZombieVariants(zombieLoot, pickupPrefab, spitPrefab,
                layout.ZombieIds, layout.ZombieWeights);
            if (layout.CrateLoot != null)
            {
                crateLoot = layout.CrateLoot(items);
            }

            layout.BuildEnvironment?.Invoke(new EnvContext
            {
                Ground = groundMat, Wall = wallMat, Crate = crateMat,
                CrateLoot = crateLoot, PickupPrefab = pickupPrefab, Items = items,
            });
            ApplyRaidProps(scene);
            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>().SetDatabaseInEditor(items);
            if (!string.IsNullOrEmpty(layout.LocationId))
            {
                var locationSo = new SerializedObject(new GameObject("RaidLocation").AddComponent<RaidLocation>());
                locationSo.FindProperty("locationId").stringValue = layout.LocationId;
                locationSo.ApplyModifiedPropertiesWithoutUndo();
            }
            GameObject player = BuildPlayer(playerMat, accentMat, pistol, bulletPrefab, ammo, bandage,
                throwables, muzzleMat);
            player.transform.position = layout.PlayerStart + Vector3.up;
            HeroProgressionSettings heroSettings = HeroProgressionMenu.GetOrCreate();
            AddHeroProgression(player, heroSettings);
            ExtractionZone extraction = BuildExtractionZone(extractionMat);
            extraction.transform.position = layout.ExtractionPosition;
            var exits = new List<ExtractionZone> { extraction };
            if (layout.ExtraExits != null)
            {
                for (int i = 0; i < layout.ExtraExits.Length; i++)
                {
                    ExtractionZone extra = BuildExtractionZone(extractionMat);
                    extra.name = "ExtractionZone_" + (i + 2);
                    extra.transform.position = layout.ExtraExits[i];
                    exits.Add(extra);
                }
            }
            if (layout.TestContent)
            {
                BuildPickups(items, pickupPrefab);
            }
            BuildNavMeshAndZombies(zombies, layout.SpawnPoints, layout.MaxAlive, layout.NavMeshSize,
                layout.Zones, layout.ZoneActiveRadius);
            if (layout.MapArea.size.x > 0f)
            {
                Object.FindAnyObjectByType<RuntimeNavMeshBaker>().SetAreaInEditor(new Bounds(layout.NavMeshCenter, layout.NavMeshSize), layout.MapArea);
            }
            Dictionary<string, RaiderAI> raiders = CreateRaiderPrefabs(items, pickupPrefab, grenadePrefab);
            if (layout.RaiderAmbush)
            {
                BuildRaiderAmbush(raiders, layout.SpawnPoints);
            }
            BossBase boss = layout.BuildBoss?.Invoke(new BossContext
            {
                Items = items, PickupPrefab = pickupPrefab, ZombieLoot = zombieLoot, Zombies = zombies, SpitPrefab = spitPrefab, Raiders = raiders,
            });
            if (boss != null)
            {
                AddBloodHit(boss.gameObject, LoadBloodHit()); // кровь при попадании по боссу
            }
            BuildRescue(layout, boss, exits);
            PlayerShooter shooter = player.GetComponent<PlayerShooter>();
            BuildAimMarker(shooter, markerMat);
            SetupCamera(player.transform);
            BuildHud(shooter, extraction);
            BuildBagScreen(player, pickupPrefab, heroSettings);
            if (boss != null)
            {
                BuildBossBar(boss);
            }
            BuildTouchControls();
            AddPauseMenu(true); // «Покинуть рейд» = провал рейда (с предупреждением), назад на базу
            AddRaidTutorial(exits);
            if (layout.TestContent)
            {
                SetupFarmLesson(); // первый рейд — урок (FarmLessonBuilder.cs)
            }
            if (layout.PrebakeNavMesh)
            {
                PrebakeNavMesh(layout.ScenePath);
            }

            EditorSceneManager.SaveScene(scene, layout.ScenePath);
            if (!layout.OutOfGame)
            {
                AddSceneToBuildSettings(layout.ScenePath);
            }

            Selection.activeGameObject = player;
            Debug.Log("[Survival Life] Сцена " + layout.Title + " создана: " + layout.ScenePath + ". Нажми Play.");
        }

        // Подменяем только визуальную часть обычных ящиков и бочек. У тайников,
        // газовых баллонов и динамита отдельные материалы и своя логика.
        private static void ApplyRaidProps(Scene scene)
        {
            const string folder = "Assets/_Project/Art/Models/Props/Common/";
            var replacements = new Dictionary<Material, (Mesh mesh, Material material)>();

            void Register(string prototype, string id)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/M_Proto_" + prototype + ".mat");
                if (!source) return;

                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + id + ".fbx");
                var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "M_" + id + ".mat");
                if (!mesh || !material)
                {
                    Debug.LogWarning("[Survival Life] Оставлена заглушка для " + id);
                    return;
                }
                replacements[source] = (mesh, material);
            }

            Register("Crate", "Crate");
            Register("Junk_Barrel", "Barrel_Explosive");
            Register("Oil_Barrel", "Barrel_Explosive");
            Register("Hosp_FuelDrum", "Barrel");

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var source = renderer.sharedMaterial;
                    if (!source || !replacements.TryGetValue(source, out var prop) ||
                        !renderer.TryGetComponent(out MeshFilter filter))
                        continue;

                    filter.sharedMesh = prop.mesh;
                    renderer.sharedMaterial = prop.material;
                }
            }
        }

        private static void BuildEnvironment(Material groundMat, Material wallMat, Material crateMat,
            LootTable crateLoot, ItemPickup pickupPrefab)
        {
            var environment = new GameObject("Environment").transform;

            // Plane 1x1 = 10x10 м, масштаб 6 => 60x60 м
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.isStatic = true;

            // Стены по периметру
            CreateBox("Wall_North", new Vector3(0f, 1f, 30f), new Vector3(61f, 2f, 1f), wallMat, environment);
            CreateBox("Wall_South", new Vector3(0f, 1f, -30f), new Vector3(61f, 2f, 1f), wallMat, environment);
            CreateBox("Wall_East", new Vector3(30f, 1f, 0f), new Vector3(1f, 2f, 61f), wallMat, environment);
            CreateBox("Wall_West", new Vector3(-30f, 1f, 0f), new Vector3(1f, 2f, 61f), wallMat, environment);

            // «Сарай» — внутренние стены
            CreateBox("Barn_Wall_A", new Vector3(10f, 1.5f, 8f), new Vector3(10f, 3f, 0.5f), wallMat, environment);
            CreateBox("Barn_Wall_B", new Vector3(15f, 1.5f, 3f), new Vector3(0.5f, 3f, 10f), wallMat, environment);
            CreateBox("Fence", new Vector3(-12f, 0.6f, -6f), new Vector3(14f, 1.2f, 0.3f), wallMat, environment);

            // Ящики: укрытие + лут (обыск — постоять рядом 2 секунды)
            var crates = new[]
            {
                new Vector3(4f, 0.5f, 4f), new Vector3(-5f, 0.5f, 6f), new Vector3(-8f, 0.5f, -12f),
                new Vector3(12f, 0.5f, -10f), new Vector3(-18f, 0.5f, 15f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                GameObject crate = CreateBox("Crate_" + (i + 1), crates[i], Vector3.one, crateMat, environment);
                crate.isStatic = false; // цвет меняется после обыска
                var container = crate.AddComponent<LootContainer>();
                var containerSo = new SerializedObject(container);
                containerSo.FindProperty("lootTable").objectReferenceValue = crateLoot;
                containerSo.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
                containerSo.ApplyModifiedPropertiesWithoutUndo();
            }
            DressFarm(environment); // модели, земля и свет поверх кубиков (FarmOutskirts.cs)
        }

        private static GameObject BuildPlayer(Material playerMat, Material accentMat, WeaponData weapon,
            Bullet bulletPrefab, ItemData startAmmo, ItemData startBandage,
            List<(ItemData item, ThrownProjectile prefab)> throwables, Material muzzleMat)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 1f, 0f);
            Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
            player.GetComponent<Renderer>().sharedMaterial = playerMat;

            var controller = player.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = Vector3.zero;

            // «Нос», чтобы было видно, куда смотрит герой
            GameObject facing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facing.name = "FacingIndicator";
            Object.DestroyImmediate(facing.GetComponent<BoxCollider>());
            facing.transform.SetParent(player.transform, false);
            facing.transform.localPosition = new Vector3(0f, 0.5f, 0.5f);
            facing.transform.localScale = new Vector3(0.25f, 0.25f, 0.4f);
            facing.GetComponent<Renderer>().sharedMaterial = accentMat;

            player.AddComponent<PlayerMovement>();

            var health = player.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Player;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var inventory = player.AddComponent<Inventory>();
            var inventorySo = new SerializedObject(inventory);
            SerializedProperty start = inventorySo.FindProperty("startingItems");
            start.arraySize = 2 + throwables.Count;
            start.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = startAmmo;
            start.GetArrayElementAtIndex(0).FindPropertyRelative("count").intValue = 24;
            start.GetArrayElementAtIndex(1).FindPropertyRelative("item").objectReferenceValue = startBandage;
            start.GetArrayElementAtIndex(1).FindPropertyRelative("count").intValue = 2;
            for (int i = 0; i < throwables.Count; i++)
            {
                SerializedProperty entry = start.GetArrayElementAtIndex(2 + i);
                entry.FindPropertyRelative("item").objectReferenceValue = throwables[i].item;
                entry.FindPropertyRelative("count").intValue = 2;
            }
            inventorySo.ApplyModifiedPropertiesWithoutUndo();

            player.AddComponent<LootSearcher>();
            player.AddComponent<QuickHeal>();

            var shooter = player.AddComponent<PlayerShooter>();
            var shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("weapon").objectReferenceValue = weapon;
            shooterSo.FindProperty("bulletPrefab").objectReferenceValue = bulletPrefab;
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            var thrower = player.AddComponent<GrenadeThrower>();
            var throwerSo = new SerializedObject(thrower);
            SerializedProperty throwList = throwerSo.FindProperty("throwables");
            throwList.arraySize = throwables.Count;
            for (int i = 0; i < throwables.Count; i++)
            {
                SerializedProperty entry = throwList.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("item").objectReferenceValue = throwables[i].item;
                entry.FindPropertyRelative("prefab").objectReferenceValue = throwables[i].prefab;
            }
            throwerSo.ApplyModifiedPropertiesWithoutUndo();

            // Вспышка у ствола
            GameObject flashGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flashGo.name = "MuzzleFlash";
            Object.DestroyImmediate(flashGo.GetComponent<Collider>());
            flashGo.transform.SetParent(player.transform, false);
            var flashRenderer = flashGo.GetComponent<Renderer>();
            flashRenderer.sharedMaterial = muzzleMat;
            flashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flashRenderer.enabled = false;
            var muzzle = flashGo.AddComponent<MuzzleFlash>();
            var muzzleSo = new SerializedObject(muzzle);
            muzzleSo.FindProperty("flashRenderer").objectReferenceValue = flashRenderer;
            muzzleSo.ApplyModifiedPropertiesWithoutUndo();
            var shooterLinkSo = new SerializedObject(shooter);
            shooterLinkSo.FindProperty("muzzleFlash").objectReferenceValue = muzzle;
            shooterLinkSo.ApplyModifiedPropertiesWithoutUndo();

            var flash = player.AddComponent<HitFlash>();
            var flashSo = new SerializedObject(flash);
            flashSo.FindProperty("flashColor").colorValue = new Color(1f, 0.25f, 0.2f);
            flashSo.FindProperty("duration").floatValue = 0.12f;
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            player.AddComponent<PlayerDeath>();

            var armor = player.AddComponent<PlayerArmor>();
            var armorSo = new SerializedObject(armor);
            armorSo.FindProperty("inventory").objectReferenceValue = player.GetComponent<Inventory>();
            armorSo.ApplyModifiedPropertiesWithoutUndo();

            // Слой Ignore Raycast: свои пули и проверка видимости цели не упираются в героя
            SetLayerRecursively(player, IgnoreRaycastLayer);
            return player;
        }

        /// <summary>Запечь NavMesh по готовой сцене в ассет рядом со сценой (большие карты грузятся быстро).</summary>
        private static void PrebakeNavMesh(string scenePath)
        {
            var baker = Object.FindAnyObjectByType<RuntimeNavMeshBaker>();
            if (baker == null)
            {
                return;
            }
            string path = Path.ChangeExtension(scenePath, null) + "_NavMesh.asset";
            UnityEngine.AI.NavMeshData data = baker.BuildData();
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);
            baker.SetPrebakedInEditor(data);
            baker.gameObject.name = "NavMesh (prebaked)";
            EditorUtility.SetDirty(baker);
        }

        private static void BuildNavMeshAndZombies(List<(ZombieAI prefab, float weight)> zombies,
            Vector3[] spawnPoints, int maxAlive, Vector3 navMeshSize,
            ZombieZoneSpawner.Zone[] zones = null, float zoneActiveRadius = 55f)
        {
            // Вес 0 — только для призыва боссами (личинки), спавнер их не выпускает
            zombies = zombies.FindAll(z => z.weight > 0f);
            var navMesh = new GameObject("NavMesh (bakes on Play)");
            var baker = navMesh.AddComponent<RuntimeNavMeshBaker>();
            var bakerSo = new SerializedObject(baker);
            bakerSo.FindProperty("size").vector3Value = navMeshSize;
            bakerSo.ApplyModifiedPropertiesWithoutUndo();

            if (zones != null && zones.Length > 0)
            {
                // Большая карта: зоны с группами, дальние спят
                var zoneSpawner = new GameObject("ZombieZones").AddComponent<ZombieZoneSpawner>();
                var zso = new SerializedObject(zoneSpawner);
                zso.FindProperty("activeRadius").floatValue = zoneActiveRadius;
                SerializedProperty zoneVariants = zso.FindProperty("variants");
                zoneVariants.arraySize = zombies.Count;
                for (int i = 0; i < zombies.Count; i++)
                {
                    SerializedProperty v = zoneVariants.GetArrayElementAtIndex(i);
                    v.FindPropertyRelative("prefab").objectReferenceValue = zombies[i].prefab;
                    v.FindPropertyRelative("weight").floatValue = zombies[i].weight;
                }
                SerializedProperty zoneList = zso.FindProperty("zones");
                zoneList.arraySize = zones.Length;
                for (int i = 0; i < zones.Length; i++)
                {
                    SerializedProperty z = zoneList.GetArrayElementAtIndex(i);
                    z.FindPropertyRelative("name").stringValue = zones[i].name;
                    z.FindPropertyRelative("center").vector3Value = zones[i].center;
                    z.FindPropertyRelative("size").vector2Value = zones[i].size;
                    z.FindPropertyRelative("population").intValue = zones[i].population;
                    z.FindPropertyRelative("groupSize").vector2IntValue = zones[i].groupSize;
                    SerializedProperty only = z.FindPropertyRelative("only");
                    only.arraySize = zones[i].only != null ? zones[i].only.Length : 0;
                    for (int k = 0; k < only.arraySize; k++)
                    {
                        only.GetArrayElementAtIndex(k).stringValue = zones[i].only[k];
                    }
                }
                zso.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            var spawnerGo = new GameObject("ZombieSpawner");

            var spawner = spawnerGo.AddComponent<ZombieSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("zombiePrefab").objectReferenceValue = zombies.Count > 0 ? zombies[0].prefab : null;
            so.FindProperty("maxAlive").intValue = maxAlive;
            SerializedProperty variants = so.FindProperty("variants");
            variants.arraySize = zombies.Count;
            for (int i = 0; i < zombies.Count; i++)
            {
                SerializedProperty v = variants.GetArrayElementAtIndex(i);
                v.FindPropertyRelative("prefab").objectReferenceValue = zombies[i].prefab;
                v.FindPropertyRelative("weight").floatValue = zombies[i].weight;
            }
            SerializedProperty points = so.FindProperty("spawnPoints");
            points.arraySize = spawnPoints.Length;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                var point = new GameObject("SpawnPoint_" + (i + 1)).transform;
                point.SetParent(spawnerGo.transform, false);
                point.position = spawnPoints[i];
                points.GetArrayElementAtIndex(i).objectReferenceValue = point;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private struct ZombieSpec
        {
            public string Id, DevName;
            public float Hp, AimPriority, Wander, Investigate, Chase, Sight, SightAngle, Hearing;
            public ZombieAttackKind Attack;
            public float Range, Damage, Cooldown, ProjectileSpeed, DropChance, Weight, Scale;
            public Color Body, Arms;
            public float Armor, BurnOnHitDps, BurnOnHitDuration;
            public float Helmet;
            public float Water, Tank, SuitFront, Turn;
            public float? WetFire;
            public float? FireMult, AcidMult, ExplosiveMult; // null = 1
            public Color? ArmorColor;
        }

        /// <summary>Опыт за убийство по типу (крутить потом в Data/Enemies/Z_*.xpReward).</summary>
        private static int XpReward(string id)
        {
            switch (id)
            {
                case "walker": return 5;
                case "runner": return 4;
                case "spitter": return 8;
                case "police": return 10;
                case "brute": return 20;
                case "armored": return 20;
                case "charred": return 15;
                case "larva": return 2;
                case "animator": return 12;
                case "worker": return 14;
                case "soldier": return 18;
                case "drowned": return 9;
                case "diver": return 40;
                default: return 5;
            }
        }

        // Типы по Docs/02_Design/Zombies_and_Enemies.md. Значения прототипные — крутить в Data/Enemies/Z_*.
        private static ZombieSpec[] ZombieSpecs()
        {
            return new[]
            {
                new ZombieSpec
                {
                    Id = "walker", DevName = "Ходок", Hp = 60f, AimPriority = 1f,
                    Wander = 1.2f, Investigate = 2.2f, Chase = 3.6f, Sight = 12f, SightAngle = 120f, Hearing = 1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.6f, Damage = 15f, Cooldown = 1.2f,
                    DropChance = 0.5f, Weight = 5f, Scale = 1f,
                    Body = new Color(0.45f, 0.58f, 0.38f), Arms = new Color(0.30f, 0.36f, 0.26f),
                },
                new ZombieSpec
                {
                    Id = "runner", DevName = "Бегун", Hp = 30f, AimPriority = 1.3f,
                    Wander = 2f, Investigate = 3.5f, Chase = 6f, Sight = 14f, SightAngle = 140f, Hearing = 1.3f,
                    Attack = ZombieAttackKind.Melee, Range = 1.5f, Damage = 8f, Cooldown = 0.8f,
                    DropChance = 0.35f, Weight = 2.5f, Scale = 0.85f,
                    Body = new Color(0.62f, 0.48f, 0.38f), Arms = new Color(0.42f, 0.30f, 0.24f),
                },
                new ZombieSpec
                {
                    Id = "brute", DevName = "Толстяк", Hp = 280f, AimPriority = 1f,
                    Wander = 0.8f, Investigate = 1.6f, Chase = 2.4f, Sight = 10f, SightAngle = 100f, Hearing = 0.8f,
                    Attack = ZombieAttackKind.Melee, Range = 2.1f, Damage = 30f, Cooldown = 1.8f,
                    DropChance = 1f, Weight = 1f, Scale = 1.45f,
                    Body = new Color(0.36f, 0.44f, 0.32f), Arms = new Color(0.24f, 0.29f, 0.21f),
                },
                new ZombieSpec
                {
                    Id = "spitter", DevName = "Плевун", Hp = 50f, AimPriority = 2f,
                    Wander = 1f, Investigate = 2f, Chase = 2.8f, Sight = 13f, SightAngle = 130f, Hearing = 1f,
                    Attack = ZombieAttackKind.Ranged, Range = 9f, Damage = 12f, Cooldown = 2.2f, ProjectileSpeed = 11f,
                    DropChance = 0.6f, Weight = 1.5f, Scale = 0.95f,
                    Body = new Color(0.70f, 0.75f, 0.28f), Arms = new Color(0.50f, 0.55f, 0.18f),
                },
                new ZombieSpec
                {
                    // Бывший спецназовец: тяжёлая броня, против него — бронебойные, кислота, взрывы
                    Id = "armored", DevName = "Бронированный", Hp = 120f, AimPriority = 1.2f,
                    Wander = 1f, Investigate = 2f, Chase = 3f, Sight = 12f, SightAngle = 110f, Hearing = 0.9f,
                    Attack = ZombieAttackKind.Melee, Range = 1.7f, Damage = 18f, Cooldown = 1.3f,
                    DropChance = 0.8f, Weight = 0.8f, Scale = 1.1f,
                    Body = new Color(0.38f, 0.42f, 0.36f), Arms = new Color(0.26f, 0.29f, 0.24f),
                    Armor = 0.55f, AcidMult = 1.3f, ArmorColor = new Color(0.18f, 0.20f, 0.24f),
                },
                new ZombieSpec
                {
                    // Полицейский: лёгкий жилет срезает ~18% урона пуль
                    Id = "police", DevName = "Полицейский", Hp = 80f, AimPriority = 1f,
                    Wander = 1.2f, Investigate = 2.4f, Chase = 3.7f, Sight = 13f, SightAngle = 120f, Hearing = 1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.6f, Damage = 15f, Cooldown = 1.1f,
                    DropChance = 0.6f, Weight = 1.5f, Scale = 1f,
                    Body = new Color(0.42f, 0.52f, 0.40f), Arms = new Color(0.28f, 0.34f, 0.27f),
                    Armor = 0.18f, ArmorColor = new Color(0.15f, 0.20f, 0.40f),
                },
                new ZombieSpec
                {
                    // Аниматор Луна-парка: ростовой костюм держит ~18% урона пуль
                    Id = "animator", DevName = "Аниматор", Hp = 90f, AimPriority = 1f,
                    Wander = 1.2f, Investigate = 2.3f, Chase = 3.4f, Sight = 12f, SightAngle = 110f, Hearing = 1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.7f, Damage = 14f, Cooldown = 1.2f,
                    DropChance = 0.6f, Weight = 1.2f, Scale = 1.15f,
                    Body = new Color(0.90f, 0.45f, 0.65f), Arms = new Color(0.95f, 0.85f, 0.30f),
                    Armor = 0.18f, ArmorColor = new Color(0.95f, 0.85f, 0.30f),
                },
                new ZombieSpec
                {
                    // Зомби-рабочий с завода: каска и комбинезон держат часть урона, яд ему нипочём. Медленный, но бьёт тяжело
                    Id = "worker", DevName = "Рабочий", Hp = 110f, AimPriority = 1.1f,
                    Wander = 1f, Investigate = 2f, Chase = 3.3f, Sight = 12f, SightAngle = 115f, Hearing = 0.8f,
                    Attack = ZombieAttackKind.Melee, Range = 1.7f, Damage = 20f, Cooldown = 1.3f,
                    DropChance = 0.65f, Weight = 1.5f, Scale = 1.08f,
                    Body = new Color(0.55f, 0.42f, 0.20f), Arms = new Color(0.34f, 0.30f, 0.24f),
                    Armor = 0.22f, AcidMult = 0f, ArmorColor = new Color(0.80f, 0.55f, 0.12f),
                },
                new ZombieSpec
                {
                    // Зомби-солдат с военной базы: бронежилет, а каска держит выстрелы в голову, пока не слетит
                    Id = "soldier", DevName = "Солдат", Hp = 130f, AimPriority = 1.15f,
                    Wander = 1.1f, Investigate = 2.3f, Chase = 3.7f, Sight = 13f, SightAngle = 120f, Hearing = 1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.7f, Damage = 20f, Cooldown = 1.2f,
                    DropChance = 0.7f, Weight = 2f, Scale = 1.05f, Helmet = 60f,
                    Body = new Color(0.32f, 0.34f, 0.20f), Arms = new Color(0.26f, 0.26f, 0.18f),
                    Armor = 0.28f, ArmorColor = new Color(0.30f, 0.32f, 0.18f),
                },
                new ZombieSpec
                {
                    // Утопленник: в воде быстрее героя, на берегу еле ходит. Мокрый почти не горит
                    Id = "drowned", DevName = "Утопленник", Hp = 80f, AimPriority = 1.1f,
                    Wander = 1f, Investigate = 1.8f, Chase = 2.6f, Sight = 12f, SightAngle = 130f, Hearing = 1.1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.6f, Damage = 16f, Cooldown = 1.2f,
                    DropChance = 0.5f, Weight = 2f, Scale = 1f, Water = 1.75f, WetFire = 0.3f,
                    Body = new Color(0.40f, 0.52f, 0.56f), Arms = new Color(0.55f, 0.68f, 0.74f),
                },
                new ZombieSpec
                {
                    // Водолаз: спереди медь держит пули, на спине баллон. Медленно поворачивается — его обходят
                    Id = "diver", DevName = "Водолаз", Hp = 260f, AimPriority = 1.2f,
                    Wander = 0.8f, Investigate = 1.6f, Chase = 2.7f, Sight = 12f, SightAngle = 95f, Hearing = 0.7f,
                    Attack = ZombieAttackKind.Melee, Range = 2f, Damage = 30f, Cooldown = 1.7f,
                    DropChance = 1f, Weight = 0f, Scale = 1.15f, Water = 1f, WetFire = 0.3f, AcidMult = 0.6f,
                    Tank = 34f, SuitFront = 0.12f, Turn = 62f,
                    Body = new Color(0.72f, 0.55f, 0.25f), Arms = new Color(0.55f, 0.56f, 0.55f),
                    Armor = 0.2f, ArmorColor = new Color(0.72f, 0.52f, 0.20f),
                },
                new ZombieSpec
                {
                    // Личинка: выводится из кладок Матки (вес 0 — спавнер не выпускает). Мелкая, быстрая, хилая
                    Id = "larva", DevName = "Личинка", Hp = 15f, AimPriority = 1.4f,
                    Wander = 2f, Investigate = 4f, Chase = 5.5f, Sight = 14f, SightAngle = 160f, Hearing = 1.4f,
                    Attack = ZombieAttackKind.Melee, Range = 1.2f, Damage = 5f, Cooldown = 0.7f,
                    DropChance = 0.1f, Weight = 0f, Scale = 0.55f,
                    Body = new Color(0.82f, 0.85f, 0.55f), Arms = new Color(0.62f, 0.66f, 0.35f),
                    AcidMult = 0f, FireMult = 1.5f,
                },
                new ZombieSpec
                {
                    // Обугленный: огонь не берёт, удар поджигает героя, кислота — слабое место
                    Id = "charred", DevName = "Обугленный", Hp = 80f, AimPriority = 1.1f,
                    Wander = 1.3f, Investigate = 2.5f, Chase = 4f, Sight = 12f, SightAngle = 120f, Hearing = 1f,
                    Attack = ZombieAttackKind.Melee, Range = 1.6f, Damage = 12f, Cooldown = 1.1f,
                    DropChance = 0.5f, Weight = 1f, Scale = 1f,
                    Body = new Color(0.16f, 0.13f, 0.12f), Arms = new Color(0.55f, 0.18f, 0.08f),
                    FireMult = 0f, AcidMult = 1.5f, BurnOnHitDps = 8f, BurnOnHitDuration = 2.5f,
                },
            };
        }

        private static List<(ZombieAI prefab, float weight)> CreateZombieVariants(LootTable loot,
            ItemPickup pickupPrefab, SpitProjectile spitPrefab, string[] onlyIds = null, float[] weights = null)
        {
            // Старый единый префаб больше не нужен
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyZombiePrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(LegacyZombiePrefabPath);
            }

            var result = new List<(ZombieAI, float)>();
            foreach (ZombieSpec spec in ZombieSpecs())
            {
                int only = onlyIds != null ? System.Array.IndexOf(onlyIds, spec.Id) : -1;
                if (onlyIds != null && only < 0)
                {
                    continue;
                }
                ZombieData data = GetOrCreateZombieData(spec, loot);
                ZombieAI prefab = CreateZombiePrefab(data, pickupPrefab, spitPrefab);
                result.Add((prefab, weights != null && only >= 0 ? weights[only] : data.spawnWeight));
            }
            return result;
        }

        private static ZombieData GetOrCreateZombieData(ZombieSpec spec, LootTable loot)
        {
            string path = ZombieDataFolder + "/Z_" + char.ToUpperInvariant(spec.Id[0]) + spec.Id.Substring(1) + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(path);
            if (data != null)
            {
                return data; // существующие не трогаем — их можно настраивать
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = spec.Id;
            data.devName = spec.DevName;
            data.nameKey = "enemy." + spec.Id + ".name";
            data.maxHealth = spec.Hp;
            data.aimPriority = spec.AimPriority;
            data.wanderSpeed = spec.Wander;
            data.investigateSpeed = spec.Investigate;
            data.chaseSpeed = spec.Chase;
            data.sightDistance = spec.Sight;
            data.sightAngle = spec.SightAngle;
            data.hearingMultiplier = spec.Hearing;
            data.attackKind = spec.Attack;
            data.attackRange = spec.Range;
            data.attackDamage = spec.Damage;
            data.attackCooldown = spec.Cooldown;
            data.projectileSpeed = spec.ProjectileSpeed > 0f ? spec.ProjectileSpeed : 12f;
            data.lootTable = loot;
            data.dropChance = spec.DropChance;
            data.xpReward = XpReward(spec.Id);
            data.spawnWeight = spec.Weight;
            data.scale = spec.Scale;
            data.bodyColor = spec.Body;
            data.bloodColor = ZombieData.BloodColorFor(spec.Id);
            data.armColor = spec.Arms;
            data.armor = spec.Armor;
            data.helmet = spec.Helmet;
            data.waterSpeed = spec.Water;
            data.wetFire = spec.WetFire ?? 1f;
            data.tank = spec.Tank;
            data.suitFront = spec.SuitFront;
            data.turnSpeed = spec.Turn;
            data.fireMultiplier = spec.FireMult ?? 1f;
            data.acidMultiplier = spec.AcidMult ?? 1f;
            data.explosiveMultiplier = spec.ExplosiveMult ?? 1f;
            data.burnOnHitDps = spec.BurnOnHitDps;
            data.burnOnHitDuration = spec.BurnOnHitDuration;

            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static ZombieAI CreateZombiePrefab(ZombieData data, ItemPickup pickupPrefab, SpitProjectile spitPrefab)
        {
            float s = data.scale;
            string name = "P_Zombie_" + char.ToUpperInvariant(data.id[0]) + data.id.Substring(1);
            Material bodyMat = GetOrCreateMaterial("Zombie_" + data.id, data.bodyColor);
            Material armMat = GetOrCreateMaterial("Zombie_" + data.id + "_Arms", data.armColor);

            // Корень без масштаба (так проще NavMeshAgent), размер задаём коллайдером и детьми
            var zombie = new GameObject(name);
            var capsule = zombie.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f * s;
            capsule.height = 2f * s;
            capsule.center = Vector3.zero;
            // Пули героя летят на высоте ~1.5 м: у мелких (личинка) хитбокс выше модельки — от земли до 2 м
            const float minHitTop = 2f;
            if (2f * s < minHitTop)
            {
                capsule.radius = Mathf.Max(capsule.radius, 0.6f); // мелкие и быстрые — зона попадания пошире
                capsule.height = minHitTop;
                capsule.center = new Vector3(0f, minHitTop * 0.5f - s, 0f);
            }

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(zombie.transform, false);
            body.transform.localScale = Vector3.one * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Вытянутые вперёд руки — классическая поза зомби. Руки тоже ловят пули (часть хитбокса тела)
            GameObject armL = CreateVisualPart("Arm_L", zombie.transform, new Vector3(-0.32f, 0.45f, 0.45f) * s,
                new Vector3(0.16f, 0.16f, 0.8f) * s, armMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", zombie.transform, new Vector3(0.32f, 0.45f, 0.45f) * s,
                new Vector3(0.16f, 0.16f, 0.8f) * s, armMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);

            // Броня видна: жилет, у тяжёлой — ещё и шлем
            if (data.armor > 0f)
            {
                Color armorColor = new Color(0.18f, 0.20f, 0.24f);
                Material armorMat = GetOrCreateMaterial("Zombie_" + data.id + "_Armor",
                    data.armor >= 0.4f ? armorColor : new Color(0.15f, 0.20f, 0.40f));
                CreateVisualPart("Vest", zombie.transform, new Vector3(0f, 0.2f, 0f) * s,
                    new Vector3(1.05f, 0.75f, 1.05f) * s, armorMat);
                if (data.armor >= 0.4f)
                {
                    CreateVisualPart("Helmet", zombie.transform, new Vector3(0f, 0.85f, 0f) * s,
                        new Vector3(0.75f, 0.3f, 0.75f) * s, armorMat);
                }
            }

            var health = zombie.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            zombie.AddComponent<HitFlash>();

            var agent = zombie.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.45f * s;
            agent.speed = data.wanderSpeed;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
            agent.stoppingDistance = data.attackKind == ZombieAttackKind.Ranged
                ? data.attackRange * 0.8f
                : Mathf.Max(1f, data.attackRange * 0.75f);
            agent.enabled = false; // включает ZombieAI, когда NavMesh уже построен

            var ai = zombie.AddComponent<ZombieAI>();
            var aiSo = new SerializedObject(ai);
            aiSo.FindProperty("data").objectReferenceValue = data;
            aiSo.FindProperty("spitPrefab").objectReferenceValue = spitPrefab;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            var drop = zombie.AddComponent<LootDropOnDeath>();
            var dropSo = new SerializedObject(drop);
            dropSo.FindProperty("lootTable").objectReferenceValue = data.lootTable;
            dropSo.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
            dropSo.FindProperty("dropChance").floatValue = data.dropChance;
            dropSo.ApplyModifiedPropertiesWithoutUndo();

            AddBloodHit(zombie, LoadBloodHit()); // кровь при попадании (если эффект уже создан — Survival Life → Effects)
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(zombie, "Assets/_Project/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(zombie);
            return prefab.GetComponent<ZombieAI>();
        }

        private static SpitProjectile CreateSpitPrefab(Material material)
        {
            GameObject spit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spit.name = "P_Spit";
            Object.DestroyImmediate(spit.GetComponent<Collider>());
            spit.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            var rend = spit.GetComponent<Renderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spit.AddComponent<SpitProjectile>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(spit, SpitPrefabPath);
            Object.DestroyImmediate(spit);
            return prefab.GetComponent<SpitProjectile>();
        }

        private static GameObject CreateVisualPart(string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, bool keepCollider = false)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            if (!keepCollider)
            {
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        private static void BuildAimMarker(PlayerShooter shooter, Material markerMat)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "AimTargetMarker";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.localScale = new Vector3(1.6f, 0.01f, 1.6f);
            marker.GetComponent<Renderer>().sharedMaterial = markerMat;
            marker.GetComponent<Renderer>().enabled = false; // включается в игре, когда есть цель

            var component = marker.AddComponent<AimTargetMarker>();
            var so = new SerializedObject(component);
            so.FindProperty("shooter").objectReferenceValue = shooter;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildHud(PlayerShooter shooter, ExtractionZone extraction)
        {
            GameObject canvasGo = CreateCanvas("HUD", 10);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Первым — чтобы красная вспышка была под остальным интерфейсом
            BuildDamageVignette(canvasGo.transform, shooter.GetComponent<Health>());
            var numbers = canvasGo.AddComponent<DamageNumbers>();
            var numbersSo = new SerializedObject(numbers);
            numbersSo.FindProperty("font").objectReferenceValue = font;
            numbersSo.ApplyModifiedPropertiesWithoutUndo();

            var textGo = new GameObject("AmmoText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(1f, 1f);
            textRect.anchorMax = new Vector2(1f, 1f);
            textRect.pivot = new Vector2(1f, 1f);
            textRect.anchoredPosition = new Vector2(-40f, -30f);
            textRect.sizeDelta = new Vector2(400f, 80f);
            var text = textGo.GetComponent<Text>();
            text.font = font;
            text.fontSize = 56;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.UpperRight;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "0 / 0";
            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);

            var weaponGo = new GameObject("WeaponText", typeof(RectTransform), typeof(Text));
            weaponGo.transform.SetParent(canvasGo.transform, false);
            var weaponRect = weaponGo.GetComponent<RectTransform>();
            weaponRect.anchorMin = new Vector2(1f, 1f);
            weaponRect.anchorMax = new Vector2(1f, 1f);
            weaponRect.pivot = new Vector2(1f, 1f);
            weaponRect.anchoredPosition = new Vector2(-40f, -95f);
            weaponRect.sizeDelta = new Vector2(760f, 80f);
            var weaponText = weaponGo.GetComponent<Text>();
            weaponText.font = font;
            weaponText.fontSize = 30;
            weaponText.alignment = TextAnchor.UpperRight;
            weaponText.color = new Color(1f, 1f, 1f, 0.85f);
            weaponText.raycastTarget = false;
            var weaponOutline = weaponGo.AddComponent<Outline>();
            weaponOutline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            weaponOutline.effectDistance = new Vector2(2f, -2f);

            var barGo = new GameObject("ReloadBar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(canvasGo.transform, false);
            var barRect = barGo.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(1f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 1f);
            barRect.anchoredPosition = new Vector2(-40f, -180f);
            barRect.sizeDelta = new Vector2(220f, 12f);
            var bar = barGo.GetComponent<Image>();
            bar.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = (int)Image.OriginHorizontal.Left;
            bar.fillAmount = 0f;
            bar.color = new Color(0.95f, 0.8f, 0.2f, 0.9f);
            bar.raycastTarget = false;
            bar.enabled = false;

            BuildHealthBar(canvasGo.transform, shooter.GetComponent<Health>());
            BuildSearchBar(canvasGo, shooter.GetComponent<LootSearcher>());
            BuildExtractionText(canvasGo, font);
            BuildThrowableText(canvasGo.transform, shooter.GetComponent<GrenadeThrower>(), font);
            BuildExtractionPointer(canvasGo, font);

            var hud = canvasGo.AddComponent<AmmoHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("shooter").objectReferenceValue = shooter;
            so.FindProperty("ammoText").objectReferenceValue = text;
            so.FindProperty("weaponText").objectReferenceValue = weaponText;
            so.FindProperty("reloadBar").objectReferenceValue = bar;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildHealthBar(Transform canvas, Health health)
        {
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var background = new GameObject("HealthBar", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(canvas, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 1f);
            bgRect.anchorMax = new Vector2(0f, 1f);
            bgRect.pivot = new Vector2(0f, 1f);
            bgRect.anchoredPosition = new Vector2(40f, -40f);
            bgRect.sizeDelta = new Vector2(420f, 34f);
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = sprite;
            bgImage.type = Image.Type.Sliced;
            bgImage.color = new Color(0f, 0f, 0f, 0.55f);
            bgImage.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(background.transform, false);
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
            fill.color = new Color(0.35f, 0.85f, 0.35f);
            fill.raycastTarget = false;

            var hud = background.AddComponent<PlayerHealthHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("health").objectReferenceValue = health;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.ApplyModifiedPropertiesWithoutUndo();

            // «Броня N%» справа от полоски
            var armorGo = new GameObject("ArmorText", typeof(RectTransform), typeof(Text));
            armorGo.transform.SetParent(background.transform, false);
            var armorRect = armorGo.GetComponent<RectTransform>();
            armorRect.anchorMin = new Vector2(1f, 0f);
            armorRect.anchorMax = new Vector2(1f, 1f);
            armorRect.pivot = new Vector2(0f, 0.5f);
            armorRect.anchoredPosition = new Vector2(12f, 0f);
            armorRect.sizeDelta = new Vector2(220f, 0f);
            var armorText = armorGo.GetComponent<Text>();
            armorText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            armorText.fontSize = 26;
            armorText.fontStyle = FontStyle.Bold;
            armorText.alignment = TextAnchor.MiddleLeft;
            armorText.color = new Color(0.65f, 0.8f, 1f);
            armorText.raycastTarget = false;
            armorGo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            var armorHud = armorGo.AddComponent<ArmorHud>();
            var armorHudSo = new SerializedObject(armorHud);
            armorHudSo.FindProperty("inventory").objectReferenceValue = health.GetComponent<Inventory>();
            armorHudSo.FindProperty("text").objectReferenceValue = armorText;
            armorHudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ExtractionZone BuildExtractionZone(Material material)
        {
            var root = new GameObject("ExtractionZone");
            root.transform.position = new Vector3(0f, 0f, -25f);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(6f, 0.02f, 6f);
            ring.GetComponent<Renderer>().sharedMaterial = material;
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "Beacon";
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(2.6f, 2f, -1.5f);
            beacon.transform.localScale = new Vector3(0.25f, 2f, 0.25f);
            beacon.GetComponent<Renderer>().sharedMaterial = material;

            var zone = root.AddComponent<ExtractionZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("ring").objectReferenceValue = ring.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        private static void BuildExtractionText(GameObject canvas, Font font)
        {
            var go = new GameObject("ExtractionText", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(canvas.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -140f);
            rect.sizeDelta = new Vector2(900f, 90f);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = 60;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.5f, 1f, 0.6f);
            text.raycastTarget = false;
            text.enabled = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(3f, -3f);

            var hud = go.AddComponent<ExtractionHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("text").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildThrowableText(Transform canvas, GrenadeThrower thrower, Font font)
        {
            var go = new GameObject("ThrowableText", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-40f, -200f);
            rect.sizeDelta = new Vector2(500f, 40f);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = 28;
            text.alignment = TextAnchor.UpperRight;
            text.color = new Color(0.85f, 1f, 0.75f, 0.9f);
            text.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);

            var hud = go.AddComponent<ThrowableHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("thrower").objectReferenceValue = thrower;
            so.FindProperty("text").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ZoneThrowable CreateZoneThrowablePrefab(string path, string prefabName, Material bottleMat,
            Material zoneMat, float radius, float duration, float dps, float slow, float noise, Color outer, Color inner,
            DamageType type, float afterburnDps, float afterburnDuration)
        {
            GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bottle.name = prefabName;
            Object.DestroyImmediate(bottle.GetComponent<Collider>());
            bottle.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
            bottle.GetComponent<Renderer>().sharedMaterial = bottleMat;
            DressThrown(bottle, prefabName == "P_Molotov" ? "molotov" : "acid_grenade");

            var throwable = bottle.AddComponent<ZoneThrowable>();
            var so = new SerializedObject(throwable);
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("duration").floatValue = duration;
            so.FindProperty("damagePerSecond").floatValue = dps;
            so.FindProperty("slowMultiplier").floatValue = slow;
            so.FindProperty("noiseRadius").floatValue = noise;
            so.FindProperty("zoneMaterial").objectReferenceValue = zoneMat;
            so.FindProperty("outerColor").colorValue = outer;
            so.FindProperty("innerColor").colorValue = inner;
            so.FindProperty("damageType").enumValueIndex = (int)type;
            so.FindProperty("afterburnDps").floatValue = afterburnDps;
            so.FindProperty("afterburnDuration").floatValue = afterburnDuration;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(bottle, path);
            Object.DestroyImmediate(bottle);
            return prefab.GetComponent<ZoneThrowable>();
        }

        private static Grenade CreateGrenadePrefab(Material grenadeMat, Material explosionMat)
        {
            GameObject grenade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            grenade.name = "P_Grenade";
            Object.DestroyImmediate(grenade.GetComponent<Collider>());
            grenade.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            grenade.GetComponent<Renderer>().sharedMaterial = grenadeMat;
            DressThrown(grenade, "grenade");

            var component = grenade.AddComponent<Grenade>();
            var so = new SerializedObject(component);
            so.FindProperty("explosionMaterial").objectReferenceValue = explosionMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(grenade, GrenadePrefabPath);
            Object.DestroyImmediate(grenade);
            return prefab.GetComponent<Grenade>();
        }

        /// <summary>Экран героя в рейде (рюкзак, экипировка) — свой Canvas поверх HUD и кнопок.</summary>
        /// <summary>Прокачка героя: навыки (PlayerSkills) и опыт за рейд (RaidXp).</summary>
        private static void AddHeroProgression(GameObject player, HeroProgressionSettings settings)
        {
            var skills = player.AddComponent<PlayerSkills>();
            var skillsSo = new SerializedObject(skills);
            skillsSo.FindProperty("settings").objectReferenceValue = settings;
            skillsSo.FindProperty("health").objectReferenceValue = player.GetComponent<Health>();
            skillsSo.FindProperty("inventory").objectReferenceValue = player.GetComponent<Inventory>();
            skillsSo.FindProperty("movement").objectReferenceValue = player.GetComponent<PlayerMovement>();
            skillsSo.ApplyModifiedPropertiesWithoutUndo();

            var raidXp = player.AddComponent<RaidXp>();
            var xpSo = new SerializedObject(raidXp);
            xpSo.FindProperty("skills").objectReferenceValue = skills;
            xpSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBagScreen(GameObject player, ItemPickup pickupPrefab, HeroProgressionSettings heroSettings)
        {
            GameObject canvasGo = CreateCanvas("BagHUD", 30);
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Строка уровня/опыта под полоской здоровья
            var xpGo = new GameObject("XpText", typeof(RectTransform), typeof(Text));
            xpGo.transform.SetParent(canvasGo.transform, false);
            var xpRect = xpGo.GetComponent<RectTransform>();
            xpRect.anchorMin = xpRect.anchorMax = new Vector2(0f, 1f);
            xpRect.pivot = new Vector2(0f, 1f);
            xpRect.anchoredPosition = new Vector2(40f, -82f);
            xpRect.sizeDelta = new Vector2(900f, 38f);
            var xpText = xpGo.GetComponent<Text>();
            xpText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            xpText.fontSize = 26;
            xpText.alignment = TextAnchor.MiddleLeft;
            xpText.color = new Color(1f, 0.88f, 0.5f);
            xpText.raycastTarget = false;
            xpGo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            var xpHud = xpGo.AddComponent<XpHud>();
            var xpHudSo = new SerializedObject(xpHud);
            xpHudSo.FindProperty("raidXp").objectReferenceValue = player.GetComponent<RaidXp>();
            xpHudSo.FindProperty("text").objectReferenceValue = xpText;
            xpHudSo.ApplyModifiedPropertiesWithoutUndo();

            var skillsWindow = canvasGo.AddComponent<HeroSkillsWindow>();
            var skillsSo = new SerializedObject(skillsWindow);
            skillsSo.FindProperty("settings").objectReferenceValue = heroSettings;
            skillsSo.FindProperty("panelSprite").objectReferenceValue = uiSprite;
            skillsSo.FindProperty("closeOnEscape").boolValue = false; // в рейде Esc обрабатывает экран рюкзака
            skillsSo.ApplyModifiedPropertiesWithoutUndo();

            var screen = canvasGo.AddComponent<RaidInventoryScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("skillsWindow").objectReferenceValue = skillsWindow;
            so.FindProperty("inventory").objectReferenceValue = player.GetComponent<Inventory>();
            so.FindProperty("health").objectReferenceValue = player.GetComponent<Health>();
            so.FindProperty("quickHeal").objectReferenceValue = player.GetComponent<QuickHeal>();
            so.FindProperty("player").objectReferenceValue = player.transform;
            so.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
            so.FindProperty("panelSprite").objectReferenceValue =
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var disable = new List<Behaviour>
            {
                player.GetComponent<PlayerShooter>(), player.GetComponent<GrenadeThrower>(),
                player.GetComponent<QuickHeal>(), player.GetComponent<PlayerMovement>(),
                player.GetComponent<LootSearcher>(),
            };
            disable.RemoveAll(b => b == null);
            SerializedProperty list = so.FindProperty("disableWhileOpen");
            list.arraySize = disable.Count;
            for (int i = 0; i < disable.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = disable[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSearchBar(GameObject canvas, LootSearcher searcher)
        {
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var background = new GameObject("SearchBar", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(canvas.transform, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0.5f, 0f);
            bgRect.anchorMax = new Vector2(0.5f, 0f);
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.anchoredPosition = new Vector2(0f, 220f);
            bgRect.sizeDelta = new Vector2(380f, 28f);
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = sprite;
            bgImage.type = Image.Type.Sliced;
            bgImage.color = new Color(0f, 0f, 0f, 0.6f);
            bgImage.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(background.transform, false);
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
            fill.fillAmount = 0f;
            fill.color = new Color(0.95f, 0.75f, 0.3f);
            fill.raycastTarget = false;

            background.SetActive(false);

            var hud = canvas.AddComponent<SearchProgressHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("searcher").objectReferenceValue = searcher;
            so.FindProperty("root").objectReferenceValue = background;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPickups(ItemDatabase items, ItemPickup prefab)
        {
            var root = new GameObject("Pickups").transform;
            var spawns = new (string id, int amount, Vector3 position)[]
            {
                ("bandage", 1, new Vector3(17f, 0.35f, -4f)),
                ("water", 1, new Vector3(-10f, 0.35f, -19f)),
                ("ammo_pistol", 12, new Vector3(12f, 0.35f, 22f)),
            };

            foreach (var spawn in spawns)
            {
                ItemData item = items.GetById(spawn.id);
                if (item == null)
                {
                    continue;
                }

                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject);
                go.name = "Pickup_" + spawn.id;
                go.transform.SetParent(root, false);
                go.transform.position = spawn.position;

                var so = new SerializedObject(go.GetComponent<ItemPickup>());
                so.FindProperty("item").objectReferenceValue = item;
                so.FindProperty("amount").intValue = spawn.amount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static ItemDatabase GetItemDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (database == null || database.Items.Count == 0 ||
                database.GetById("ammo_pistol") == null || database.GetById("grenade") == null ||
                database.GetById("shotgun") == null || database.GetById("uzi_dual") == null ||
                database.GetById("acid_grenade") == null || database.GetById("ammo_rifle_ap") == null ||
                database.GetById("radio_power_unit") == null)
            {
                ItemsMenu.CreateDefaultItems();
                database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            }
            return database;
        }

        private static LootTable SaveLootTable(string name, int minRolls, int maxRolls, ItemDatabase items,
            params (string id, int min, int max, float weight)[] entries)
        {
            // Существующую таблицу не перезаписываем (её можно настраивать руками),
            // только добавляем предметы, которых в ней ещё нет.
            string path = LootTablesFolder + "/" + name + ".asset";
            var table = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LootTable>();
                table.minRolls = minRolls;
                table.maxRolls = maxRolls;
                table.entries = new List<LootTable.Entry>();
                AssetDatabase.CreateAsset(table, path);
            }

            foreach (var e in entries)
            {
                ItemData item = items.GetById(e.id);
                if (item == null)
                {
                    Debug.LogWarning("[Survival Life] Нет предмета с id " + e.id + " для " + name);
                    continue;
                }
                if (table.entries.Exists(x => x.item == item))
                {
                    continue;
                }
                table.entries.Add(new LootTable.Entry
                {
                    item = item,
                    minAmount = e.min,
                    maxAmount = e.max,
                    weight = e.weight,
                });
            }

            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            return table;
        }

        private static ItemPickup CreatePickupPrefab(Material material)
        {
            var root = new GameObject("P_ItemPickup");
            var pickup = root.AddComponent<ItemPickup>();

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            visual.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            visual.GetComponent<Renderer>().sharedMaterial = material;
            GroundItemsMenu.AddHalo(root.transform);

            var so = new SerializedObject(pickup);
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PickupPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<ItemPickup>();
        }

        internal static GameObject CreateCanvas(string name, int sortingOrder)
        {
            var canvasGo = new GameObject(name,
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvasGo;
        }

        private static GameObject CreateOnScreenButton(string name, Transform parent, Vector2 anchoredPosition,
            float size, Color color, string controlPath, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            go.GetComponent<OnScreenButton>().controlPath = controlPath;
            return go;
        }

        /// <summary>
        /// Дробовик и винтовка: создаёт WeaponData, если их нет, и связывает с предметами-оружием.
        /// Существующие не перезаписывает — баланс можно крутить в Inspector.
        /// </summary>
        private static void EnsureExtraWeapons(ItemDatabase items)
        {
            LinkWeapon(items, "shotgun", "Assets/_Project/Data/Items/W_Shotgun.asset", w =>
            {
                w.nameKey = "item.shotgun.name";
                w.ammoItem = items.GetById("ammo_shotgun");
                w.damage = 14f;
                w.pelletsPerShot = 8;
                w.fireRate = 1.1f;
                w.automatic = true;
                w.magazineSize = 6;
                w.reloadTime = 2.2f;
                w.spreadAngle = 22f;
                w.range = 11f;
                w.bulletSpeed = 35f;
                w.noiseRadius = 24f;
            });

            LinkWeapon(items, "rifle", "Assets/_Project/Data/Items/W_Rifle.asset", w =>
            {
                w.nameKey = "item.rifle.name";
                w.ammoItem = items.GetById("ammo_rifle");
                w.damage = 70f;
                w.pelletsPerShot = 1;
                w.fireRate = 1.4f;
                w.automatic = true;
                w.magazineSize = 5;
                w.reloadTime = 2.5f;
                w.spreadAngle = 0.8f;
                w.range = 32f;
                w.bulletSpeed = 70f;
                w.noiseRadius = 30f;
            });

            LinkWeapon(items, "assault_rifle", "Assets/_Project/Data/Items/W_AssaultRifle.asset", w =>
            {
                w.nameKey = "item.assault_rifle.name";
                w.ammoItem = items.GetById("ammo_rifle"); // те же 7.62, что у винтовки
                w.damage = 22f;
                w.pelletsPerShot = 1;
                w.fireRate = 9f;
                w.automatic = true;
                w.magazineSize = 30;
                w.reloadTime = 2f;
                w.spreadAngle = 5f;
                w.range = 22f;
                w.bulletSpeed = 55f;
                w.noiseRadius = 26f;
            });

            LinkWeapon(items, "uzi_dual", "Assets/_Project/Data/Items/W_UziDual.asset", w =>
            {
                w.nameKey = "item.uzi_dual.name";
                w.ammoItem = items.GetById("ammo_pistol"); // 9 мм, как у пистолета
                w.damage = 12f;
                w.pelletsPerShot = 1;
                w.fireRate = 16f; // по 8 выстрелов в секунду из каждой руки
                w.automatic = true;
                w.magazineSize = 64; // 2 × 32
                w.reloadTime = 2.6f;
                w.spreadAngle = 9f;
                w.range = 14f;
                w.bulletSpeed = 45f;
                w.noiseRadius = 18f;
                w.dualWield = true;
                w.dualOffset = 0.32f;
            });
        }

        /// <summary>Добавляет оружию особые патроны (если их ещё нет в списке).</summary>
        private static void LinkAltAmmo(ItemDatabase items, string weaponPath, params string[] ammoIds)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(weaponPath);
            if (weapon == null)
            {
                return;
            }
            weapon.altAmmoItems ??= new List<ItemData>();
            bool changed = false;
            foreach (string id in ammoIds)
            {
                ItemData ammo = items.GetById(id);
                if (ammo != null && !weapon.altAmmoItems.Contains(ammo))
                {
                    weapon.altAmmoItems.Add(ammo);
                    changed = true;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(weapon);
                AssetDatabase.SaveAssets();
            }
        }

        private static void LinkWeapon(ItemDatabase items, string itemId, string weaponPath, System.Action<WeaponData> setup)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(weaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponData>();
                setup(weapon);
                AssetDatabase.CreateAsset(weapon, weaponPath);
            }

            ItemData item = items.GetById(itemId);
            if (item != null && item.weapon == null)
            {
                item.weapon = weapon;
                EditorUtility.SetDirty(item);
            }
            AssetDatabase.SaveAssets();
        }

        private static WeaponData GetOrCreateWeapon(ItemData ammo)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponData>();
                weapon.nameKey = "item.pistol.name";
                AssetDatabase.CreateAsset(weapon, WeaponPath);
            }

            if (weapon.ammoItem == null)
            {
                weapon.ammoItem = ammo;
                EditorUtility.SetDirty(weapon);
            }
            AssetDatabase.SaveAssets();
            return weapon;
        }

        private static void BuildDamageVignette(Transform canvas, Health health)
        {
            var go = new GameObject("DamageVignette", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = new Color(0.85f, 0.05f, 0.05f, 0f);
            image.raycastTarget = false;
            image.enabled = false;

            var vignette = go.AddComponent<DamageVignette>();
            var so = new SerializedObject(vignette);
            so.FindProperty("health").objectReferenceValue = health;
            so.FindProperty("image").objectReferenceValue = image;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildExtractionPointer(GameObject canvas, Font font)
        {
            var arrowGo = new GameObject("ExitArrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(canvas.transform, false);
            var arrowRect = arrowGo.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.sizeDelta = new Vector2(64f, 64f);
            var arrowImage = arrowGo.GetComponent<Image>();
            arrowImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
            arrowImage.color = new Color(0.4f, 1f, 0.5f, 0.95f);
            arrowImage.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(arrowGo.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.sizeDelta = new Vector2(260f, 40f);
            var label = labelGo.GetComponent<Text>();
            label.font = font;
            label.fontSize = 26;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.5f, 1f, 0.6f);
            label.raycastTarget = false;
            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            arrowGo.SetActive(false);

            var pointer = canvas.AddComponent<ExtractionPointer>();
            var so = new SerializedObject(pointer);
            so.FindProperty("arrow").objectReferenceValue = arrowRect;
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Неосвещённый материал (вспышки, трассеры) — яркий независимо от света.</summary>
        internal static Material GetOrCreateUnlitMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            {
                AssetDatabase.CreateFolder(MaterialsRoot, "Prototype");
            }

            string path = MaterialsFolder + "/M_Proto_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Color");
                }
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            else
            {
                material.color = color;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Добавляет пуле след (TrailRenderer), если его ещё нет. Префаб пули при этом не пересоздаётся.</summary>
        private static void EnsureBulletTrail(Material tracerMat)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(BulletPrefabPath);
            try
            {
                GameObject view = contents.transform.Find(BulletViewName).gameObject;
                if (!view.TryGetComponent(out TrailRenderer trail))
                {
                    trail = view.AddComponent<TrailRenderer>();
                }
                trail.time = 0.07f;
                trail.minVertexDistance = 0.1f;
                trail.startWidth = 0.07f;
                trail.endWidth = 0f;
                trail.sharedMaterial = tracerMat;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                PrefabUtility.SaveAsPrefabAsset(contents, BulletPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static Bullet GetOrCreateBulletPrefab(Material material)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            if (existing != null && existing.GetComponent<Bullet>() != null)
            {
                return existing.GetComponent<Bullet>();
            }

            // Попадания считает корень, видимые шарик и след — отдельный объект: он вылетает из дула
            var temp = new GameObject("P_Bullet");
            GameObject view = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            view.name = BulletViewName;
            view.transform.SetParent(temp.transform, false);
            Object.DestroyImmediate(view.GetComponent<Collider>());
            view.transform.localScale = new Vector3(0.06f, 0.06f, 0.34f);
            var renderer = view.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.AddComponent<TrailRenderer>();
            var bullet = new SerializedObject(temp.AddComponent<Bullet>());
            bullet.FindProperty("view").objectReferenceValue = view.transform;
            bullet.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, BulletPrefabPath);
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<Bullet>();
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static void SetupCamera(Transform target)
        {
            Camera cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }

            var follow = cam.gameObject.AddComponent<IsometricCameraFollow>();
            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();
            follow.SnapToTarget();
        }

        private static void BuildTouchControls()
        {
            GameObject canvasGo = CreateCanvas("TouchControls", 20);
            canvasGo.AddComponent<TouchControlsVisibility>();

            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            // Фон стика (левый нижний угол)
            var background = new GameObject("MoveStick_Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(canvasGo.transform, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.zero;
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.anchoredPosition = new Vector2(260f, 260f);
            bgRect.sizeDelta = new Vector2(300f, 300f);
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = knobSprite;
            bgImage.color = new Color(1f, 1f, 1f, 0.25f);
            bgImage.raycastTarget = false;

            // Сам стик: эмулирует левый стик геймпада
            var knob = new GameObject("MoveStick", typeof(RectTransform), typeof(Image), typeof(OnScreenStick));
            knob.transform.SetParent(background.transform, false);
            var knobRect = knob.GetComponent<RectTransform>();
            knobRect.anchorMin = new Vector2(0.5f, 0.5f);
            knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.anchoredPosition = Vector2.zero;
            knobRect.sizeDelta = new Vector2(140f, 140f);
            var knobImage = knob.GetComponent<Image>();
            knobImage.sprite = knobSprite;
            knobImage.color = new Color(1f, 1f, 1f, 0.6f);

            var stick = knob.GetComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 100f;

            // Кнопки справа: «Огонь» = правый курок геймпада, «Перезарядка» = кнопка West
            CreateOnScreenButton("FireButton", canvasGo.transform, new Vector2(-230f, 230f), 240f,
                new Color(0.9f, 0.3f, 0.25f, 0.55f), "<Gamepad>/rightTrigger", knobSprite);
            CreateOnScreenButton("SwapButton", canvasGo.transform, new Vector2(-470f, 520f), 130f,
                new Color(0.35f, 0.55f, 0.95f, 0.55f), "<Gamepad>/leftShoulder", knobSprite);
            CreateOnScreenButton("CycleThrowableButton", canvasGo.transform, new Vector2(-110f, 560f), 80f,
                new Color(0.6f, 0.75f, 0.5f, 0.5f), "<Gamepad>/dpad/up", knobSprite);
            CreateOnScreenButton("GrenadeButton", canvasGo.transform, new Vector2(-230f, 470f), 130f,
                new Color(0.25f, 0.45f, 0.2f, 0.6f), "<Gamepad>/rightShoulder", knobSprite);
            CreateOnScreenButton("BagButton", canvasGo.transform, new Vector2(-110f, 760f), 100f,
                new Color(0.75f, 0.6f, 0.35f, 0.55f), "<Gamepad>/select", knobSprite);
            CreateOnScreenButton("HealButton", canvasGo.transform, new Vector2(-470f, 330f), 130f,
                new Color(0.35f, 0.85f, 0.35f, 0.5f), "<Gamepad>/buttonNorth", knobSprite);
            CreateOnScreenButton("ReloadButton", canvasGo.transform, new Vector2(-470f, 140f), 130f,
                new Color(0.95f, 0.8f, 0.2f, 0.5f), "<Gamepad>/buttonWest", knobSprite);

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
        }

        internal static GameObject CreateBox(string name, Vector3 position, Vector3 size, Material material, Transform parent)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.isStatic = true;
            return box;
        }

        internal static Material GetOrCreateMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            {
                AssetDatabase.CreateFolder(MaterialsRoot, "Prototype");
            }

            string path = MaterialsFolder + "/M_Proto_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                // Комикс-стиль (если шейдер есть); иначе обычный URP/Lit
                Shader shader = Shader.Find(ComicStyleMenu.ToonShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            else
            {
                material.color = color;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == path))
            {
                // В конец: первой должна оставаться сцена базы (с неё стартует игра)
                scenes.Add(new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
