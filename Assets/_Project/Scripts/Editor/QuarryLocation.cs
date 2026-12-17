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
    /// Лагерь рейдеров — Старый карьер (этап 9.4, Docs/02_Design/Raiders.md), главарь Сорванец.
    /// Карта 100×140: на юге въезд (старт, выход) и КПП из машин и мешков, по бокам — уступы карьера,
    /// в середине — брошенная техника (экскаватор, самосвалы, конвейер), кучи щебня, вагончики, посты охраны
    /// и вышки снайперов; на севере за баррикадой — штаб главаря, склад с украденным с базы.
    /// Засад нет — это их дом: охрана стоит на постах, главарь зовёт подкрепление.
    /// Меню: Survival Life → Create Raider Camp Scene (Сорванец).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string QuarryScenePath = "Assets/_Project/Scenes/Raid_RaiderCamp.unity";
        private const string BossSorvanetsDataPath = ZombieDataFolder + "/Z_BossSorvanets.asset";
        private const float QuarryHalfWidth = 50f;
        private const float QuarryHalfLength = 70f;
        private const float QuarryBarricadeHeight = 1.6f; // выше полёта пуль (~1.5 м) — настоящее укрытие

        [MenuItem("Survival Life/Create Raider Camp Scene (Сорванец)")]
        public static void CreateRaiderCampScene()
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = QuarryScenePath,
                Title = "Raid_RaiderCamp",
                LocationId = "raider_camp",
                BuildEnvironment = BuildQuarryEnvironment,
                CrateLoot = items => SaveLootTable("LT_Quarry", 2, 3, items,
                    ("ammo_pistol", 8, 16, 0.7f), ("ammo_shotgun", 4, 10, 0.5f), ("ammo_rifle", 6, 12, 0.5f),
                    ("ammo_pistol_ap", 6, 12, 0.25f), ("ammo_rifle_ap", 4, 10, 0.2f), ("grenade", 1, 1, 0.15f),
                    ("food_can", 1, 3, 0.5f), ("water", 1, 2, 0.4f), ("fuel", 1, 3, 0.4f), ("metal", 2, 4, 0.5f),
                    ("parts", 1, 3, 0.5f), ("bandage", 1, 2, 0.35f), ("medkit", 1, 1, 0.1f),
                    ("rifle_fragment", 1, 1, 0.08f), ("assault_rifle_fragment", 1, 1, 0.08f)),
                PlayerStart = new Vector3(0f, 0f, -64f),
                ExtractionPosition = new Vector3(-40f, 0f, -66f),
                SpawnPoints = new[]
                {
                    // Немного мертвецов по окраинам — их тянет на стрельбу рейдеров
                    new Vector3(-30f, 0f, -56f), new Vector3(32f, 0f, -58f),
                    new Vector3(-30f, 0f, 0f), new Vector3(30f, 0f, 24f),
                },
                MaxAlive = 4,
                ZombieIds = new[] { "walker", "runner" },
                RaiderAmbush = false, // это их лагерь — охрана расставлена на постах
                RescueChance = 0.5f,  // пленник банды
                NavMeshSize = new Vector3(QuarryHalfWidth * 2f + 4f, 10f, QuarryHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossSorvanetsAndGuards,
            });
        }

        private static void BuildQuarryEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material ground = GetOrCreateMaterial("Quarry_Ground", new Color(0.55f, 0.50f, 0.42f));
            Material rock = GetOrCreateMaterial("Quarry_Rock", new Color(0.48f, 0.44f, 0.38f));
            Material rockDark = GetOrCreateMaterial("Quarry_RockDark", new Color(0.40f, 0.36f, 0.31f));
            Material gravel = GetOrCreateMaterial("Quarry_Gravel", new Color(0.62f, 0.60f, 0.56f));
            Material machine = GetOrCreateMaterial("Quarry_Machine", new Color(0.88f, 0.68f, 0.12f));
            Material machineDark = GetOrCreateMaterial("Quarry_MachineDark", new Color(0.22f, 0.22f, 0.22f));
            Material trailer = GetOrCreateMaterial("Quarry_Trailer", new Color(0.70f, 0.72f, 0.70f));
            Material sandbag = GetOrCreateMaterial("Quarry_Sandbag", new Color(0.62f, 0.55f, 0.38f));
            Material rust = GetOrCreateMaterial("Junk_CarRust", new Color(0.55f, 0.30f, 0.18f));
            Material wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f));
            Material gold = GetOrCreateMaterial("Quarry_StashCrate", new Color(0.85f, 0.70f, 0.25f));

            GameObject groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Ground";
            groundGo.transform.SetParent(environment, false);
            groundGo.transform.localScale = new Vector3(QuarryHalfWidth * 0.2f, 1f, QuarryHalfLength * 0.2f);
            groundGo.GetComponent<Renderer>().sharedMaterial = ground;
            groundGo.isStatic = true;

            float w = QuarryHalfWidth, l = QuarryHalfLength;
            CreateBox("Rock_North", new Vector3(0f, 4f, l), new Vector3(w * 2f + 1f, 8f, 2f), rockDark, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), rock, environment);

            // Уступы карьера по бокам: три ступени разной высоты (стены — не пройти)
            var terraces = new GameObject("Terraces").transform;
            terraces.SetParent(environment, false);
            float[] heights = { 8f, 5f, 2.5f };
            float[] offsets = { w - 1f, w - 5f, w - 9f };
            for (int i = 0; i < 3; i++)
            {
                Material m = i % 2 == 0 ? rockDark : rock;
                float zMin = i == 0 ? -l : -44f;
                float len = l - zMin;
                CreateBox("Terrace_W_" + i, new Vector3(-offsets[i], heights[i] * 0.5f, zMin + len * 0.5f),
                    new Vector3(4f, heights[i], len), m, terraces);
                CreateBox("Terrace_E_" + i, new Vector3(offsets[i], heights[i] * 0.5f, zMin + len * 0.5f),
                    new Vector3(4f, heights[i], len), m, terraces);
            }

            // Въезд: КПП из машин и мешков с проездом по центру
            var gate = new GameObject("Checkpoint").transform;
            gate.SetParent(environment, false);
            CreateSandbagWall(gate, new Vector3(-18f, 0f, -46f), 20f, 0f, sandbag);
            CreateSandbagWall(gate, new Vector3(18f, 0f, -46f), 20f, 0f, sandbag);
            CreateCar(gate, new Vector3(-5.5f, 0f, -47f), 10f, rust, false, 300);
            CreateCar(gate, new Vector3(5.5f, 0f, -45f), -8f, rust, false, 301);
            CreateWatchtower(gate, new Vector3(14f, 0f, -40f), wood);
            CreateWatchtower(gate, new Vector3(-30f, 0f, -36f), wood);
            CreateLootCrate("Crate_Gate", new Vector3(-12f, 0.5f, -60f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);

            // Техника
            var machines = new GameObject("Machinery").transform;
            machines.SetParent(environment, false);
            CreateExcavator(machines, new Vector3(-16f, 0f, -20f), 30f, machine, machineDark);
            CreateDumpTruck(machines, "DumpTruck_1", new Vector3(14f, 0f, -25f), -20f, machine, machineDark);
            CreateDumpTruck(machines, "DumpTruck_2", new Vector3(-6f, 0f, 6f), 75f, machine, machineDark);
            CreateDumpTruck(machines, "DumpTruck_3", new Vector3(24f, 0f, 10f), 160f, machine, machineDark);
            CreateBox("Conveyor", new Vector3(4f, 0.6f, -8f), new Vector3(16f, 1.2f, 1.6f), machineDark, machines);
            CreateBox("Crusher", new Vector3(14f, 1.8f, -8f), new Vector3(5f, 3.6f, 4f), machine, machines);

            // Кучи щебня — круглые укрытия
            var piles = new[] { new Vector3(-28f, 0f, -26f), new Vector3(28f, 0f, -36f), new Vector3(2f, 0f, -30f), new Vector3(-20f, 0f, 22f) };
            for (int i = 0; i < piles.Length; i++)
            {
                GameObject pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pile.name = "GravelPile_" + (i + 1);
                pile.transform.SetParent(environment, false);
                pile.transform.localPosition = piles[i] + Vector3.up * 1f;
                pile.transform.localScale = new Vector3(5f, 1f, 5f);
                pile.GetComponent<Renderer>().sharedMaterial = gravel;
                pile.isStatic = true;
            }

            // Вагончики (жильё): один открыт — внутри ящик
            CreateTrailer(environment, ctx, "Trailer_1", new Vector3(-26f, 0f, -10f), 90f, trailer, true);
            CreateTrailer(environment, ctx, "Trailer_2", new Vector3(-26f, 0f, 8f), 90f, trailer, false);
            CreateTrailer(environment, ctx, "Trailer_3", new Vector3(28f, 0f, -6f), -90f, trailer, true);

            // Посты охраны в мешках
            CreateSandbagRing(environment, new Vector3(-10f, 0f, -32f), sandbag);
            CreateSandbagRing(environment, new Vector3(10f, 0f, 16f), sandbag);
            CreateWatchtower(environment, new Vector3(26f, 0f, 2f), wood);

            var crates = new[]
            {
                new Vector3(-20f, 0.5f, -40f), new Vector3(20f, 0.5f, -14f), new Vector3(-4f, 0.5f, -16f),
                new Vector3(-30f, 0.5f, 22f), new Vector3(30f, 0.5f, 22f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                CreateLootCrate("Crate_" + (i + 1), crates[i], ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, environment);
            }

            // Север: баррикада с воротами → двор штаба
            var hq = new GameObject("Headquarters").transform;
            hq.SetParent(environment, false);
            CreateSandbagWall(hq, new Vector3(-21f, 0f, 30f), 30f, 0f, sandbag);
            CreateSandbagWall(hq, new Vector3(21f, 0f, 30f), 30f, 0f, sandbag);
            CreateCar(hq, new Vector3(-4.5f, 0f, 31f), 5f, rust, true, 302);
            CreateBox("HQ_Office", new Vector3(0f, 2f, 62f), new Vector3(14f, 4f, 6f), trailer, hq);
            CreateBox("HQ_Roof", new Vector3(0f, 4.2f, 62f), new Vector3(15f, 0.4f, 7f), rust, hq);
            CreateBox("Generator", new Vector3(12f, 0.8f, 56f), new Vector3(3f, 1.6f, 2f), machineDark, hq);
            CreateSandbagRing(hq, new Vector3(-12f, 0f, 44f), sandbag);
            CreateSandbagRing(hq, new Vector3(14f, 0f, 42f), sandbag);
            CreateWatchtower(hq, new Vector3(24f, 0f, 58f), wood);

            // Склад: вагончик с дверью, внутри — ящик с украденным с базы
            var store = new GameObject("Storehouse").transform;
            store.SetParent(hq, false);
            store.localPosition = new Vector3(-24f, 0f, 56f);
            CreateRoomWalls(store, 10f, 7f, 3f, 3, 2.4f, trailer); // дверь на восток, во двор
            GameObject stash = CreateBox("StolenStash", new Vector3(-26f, 0.6f, 56f), new Vector3(1.6f, 1.2f, 1.2f), gold, hq);
            stash.isStatic = false;
            var container = stash.AddComponent<LootContainer>();
            LootTable stashLoot = SaveLootTable("LT_RaiderStash", 2, 4, ctx.Items,
                ("ammo_rifle_ap", 10, 20, 0.6f), ("ammo_pistol_ap", 12, 24, 0.6f), ("grenade", 1, 3, 0.5f),
                ("molotov", 1, 2, 0.4f), ("medkit", 1, 2, 0.5f), ("fuel", 2, 5, 0.5f), ("food_can", 2, 5, 0.5f),
                ("shotgun", 1, 1, 0.15f), ("rifle", 1, 1, 0.1f));
            var containerSo = new SerializedObject(container);
            containerSo.FindProperty("lootTable").objectReferenceValue = stashLoot;
            containerSo.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            containerSo.FindProperty("searchTime").floatValue = 3f;
            containerSo.ApplyModifiedPropertiesWithoutUndo();
            stash.AddComponent<StolenStash>();

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -62f)),
                ("ammo_rifle_ap", 40, new Vector3(-4.5f, 0.35f, -62f)),
                ("assault_rifle", 1, new Vector3(-6f, 0.35f, -62f)),
                ("ammo_rifle", 60, new Vector3(-7.5f, 0.35f, -62f)),
                ("grenade", 4, new Vector3(3f, 0.35f, -62f)),
                ("medkit", 4, new Vector3(4.5f, 0.35f, -62f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -59f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -59f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -59f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -59f)),
            });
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

        private static BossBase BuildBossSorvanetsAndGuards(BossContext ctx)
        {
            PlaceCampGuards(ctx.Raiders);

            ZombieData data = GetOrCreateBossSorvanetsData();
            LootTable loot = SaveLootTable("LT_Boss_Sorvanets", 4, 6, ctx.Items,
                ("ammo_rifle", 20, 40, 1f), ("ammo_rifle_ap", 15, 30, 0.8f), ("ammo_pistol_ap", 20, 40, 0.7f),
                ("grenade", 2, 4, 0.7f), ("medkit", 2, 3, 0.8f), ("assault_rifle", 1, 1, 0.3f), ("uzi_dual", 1, 1, 0.3f),
                ("rifle_fragment", 1, 3, 0.6f), ("assault_rifle_fragment", 1, 3, 0.6f));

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
            boss.transform.position = new Vector3(0f, s, 50f);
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
            so.FindProperty("escapePoint").vector3Value = new Vector3(14f, 0f, 66f); // за штабом
            so.FindProperty("smokeMaterial").objectReferenceValue = smoke;
            so.FindProperty("bulletMaterial").objectReferenceValue = bulletMat;
            so.FindProperty("grenadePrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Grenade>("Assets/_Project/Prefabs/P_Grenade.prefab");
            so.FindProperty("reinforcementPoint").vector3Value = new Vector3(0f, 0f, 57f); // у дверей штаба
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

        /// <summary>Охрана лагеря на постах (как префабы в сцене): стрелки, штурмовики, снайперы у вышек.</summary>
        private static void PlaceCampGuards(Dictionary<string, RaiderAI> raiders)
        {
            if (raiders == null)
            {
                return;
            }
            var root = new GameObject("CampGuards").transform;
            var posts = new (string id, Vector3 position, float facing)[]
            {
                // КПП
                ("raider_shooter", new Vector3(-6f, 0f, -42f), 180f),
                ("raider_brawler", new Vector3(6f, 0f, -41f), 180f),
                ("raider_sniper", new Vector3(14f, 0f, -40f), 180f),
                ("raider_sniper", new Vector3(-30f, 0f, -36f), 160f),
                // Середина
                ("raider_shooter", new Vector3(-10f, 0f, -31f), 180f),
                ("raider_shooter", new Vector3(18f, 0f, -18f), 200f),
                ("raider_brawler", new Vector3(-2f, 0f, -4f), 180f),
                ("raider_sniper", new Vector3(26f, 0f, 2f), 210f),
                ("raider_shooter", new Vector3(-22f, 0f, 14f), 150f),
                ("raider_brawler", new Vector3(10f, 0f, 17f), 180f),
                // Двор штаба
                ("raider_shooter", new Vector3(-12f, 0f, 45f), 180f),
                ("raider_shooter", new Vector3(14f, 0f, 43f), 180f),
                ("raider_brawler", new Vector3(4f, 0f, 38f), 180f),
                ("raider_sniper", new Vector3(24f, 0f, 58f), 200f),
            };
            int index = 0;
            foreach (var post in posts)
            {
                if (!raiders.TryGetValue(post.id, out RaiderAI prefab) || prefab == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root);
                go.name = "Guard_" + (++index) + "_" + post.id;
                float y = prefab.Data != null ? prefab.Data.scale : 1f;
                go.transform.position = new Vector3(post.position.x, y, post.position.z);
                go.transform.rotation = Quaternion.Euler(0f, post.facing, 0f);
            }
        }
    }
}
