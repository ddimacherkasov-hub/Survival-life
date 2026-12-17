using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 3 — Больница, босс Крикун (Docs/02_Design/Locations_and_Bosses.md).
    /// Карта 70×134: на юге парковка (старт, выход), здание 66×104: приёмный покой, за ним
    /// длинный центральный коридор (92 м — под винтовку), два боковых и два поперечных коридора,
    /// 36 палат (в одной — аптека, на севере — операционные). Арены нет: Крикун бегает по палатам.
    /// Меню: Survival Life → Create Hospital Scene (Крикун).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string HospitalScenePath = "Assets/_Project/Scenes/Raid_Hospital.unity";
        private const string BossScreamerDataPath = ZombieDataFolder + "/Z_BossScreamer.asset";
        private const float HospHalfWidth = 35f;
        private const float HospHalfLength = 67f;

        // Здание
        private const float HospWest = -33f, HospEast = 33f, HospSouth = -42f, HospNorth = 62f;
        private const float HospReceptionZ = -30f; // стена между приёмным покоем и палатами
        private const float HospWallHeight = 4f;

        [MenuItem("Survival Life/Create Hospital Scene (Крикун)")]
        public static void CreateHospitalScene()
        {
            var fleePoints = new List<Vector3>();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = HospitalScenePath,
                Title = "Raid_Hospital",
                LocationId = "hospital",
                RescueChance = 0.45f, // в палатах прячутся живые
                BuildEnvironment = ctx => BuildHospitalEnvironment(ctx, fleePoints),
                CrateLoot = items => SaveLootTable("LT_Hospital", 2, 3, items,
                    ("bandage", 1, 2, 0.9f), ("medkit", 1, 1, 0.35f), ("cloth", 1, 2, 0.4f), ("water", 1, 2, 0.3f),
                    ("food_can", 1, 2, 0.25f), ("parts", 1, 2, 0.2f), ("serum", 1, 1, 0.016f), // сыворотка — редко
                    ("ammo_pistol", 6, 12, 0.5f), ("ammo_rifle", 4, 10, 0.35f), ("ammo_shotgun", 3, 8, 0.3f),
                    ("ammo_pistol_ap", 6, 12, 0.12f), ("ammo_rifle_ap", 4, 10, 0.1f),
                    ("grenade", 1, 1, 0.06f), ("acid_grenade", 1, 1, 0.05f),
                    ("rifle_fragment", 1, 1, 0.06f), ("assault_rifle_fragment", 1, 1, 0.04f)),
                PlayerStart = new Vector3(0f, 0f, -63f),
                ExtractionPosition = new Vector3(-28f, 0f, -63f),
                SpawnPoints = new[]
                {
                    // Парковка и приёмный покой
                    new Vector3(-28f, 0f, -48f), new Vector3(28f, 0f, -52f),
                    new Vector3(-22f, 0f, -36f), new Vector3(22f, 0f, -36f),
                    // Центральный коридор
                    new Vector3(0f, 0f, -18f), new Vector3(0f, 0f, 14f), new Vector3(0f, 0f, 40f),
                    // Боковые коридоры
                    new Vector3(-18f, 0f, -14f), new Vector3(18f, 0f, 8f), new Vector3(-18f, 0f, 22f),
                    new Vector3(18f, 0f, 46f), new Vector3(-18f, 0f, 55f),
                    // Поперечные коридоры
                    new Vector3(-26f, 0f, 0f), new Vector3(26f, 0f, 30f),
                },
                MaxAlive = 12,
                ZombieIds = new[] { "walker", "runner", "police" },
                NavMeshSize = new Vector3(HospHalfWidth * 2f + 4f, 10f, HospHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx => BuildBossScreamer(ctx, fleePoints),
            });
        }

        private static void BuildHospitalEnvironment(EnvContext ctx, List<Vector3> fleePoints)
        {
            var environment = new GameObject("Environment").transform;
            Material asphalt = GetOrCreateMaterial("Hosp_Asphalt", new Color(0.30f, 0.31f, 0.32f));
            Material floor = GetOrCreateMaterial("Hosp_Floor", new Color(0.74f, 0.78f, 0.76f));
            Material outer = GetOrCreateMaterial("Hosp_OuterWall", new Color(0.82f, 0.80f, 0.74f));
            Material inner = GetOrCreateMaterial("Hosp_InnerWall", new Color(0.62f, 0.75f, 0.72f));
            Material bed = GetOrCreateMaterial("Hosp_Bed", new Color(0.90f, 0.90f, 0.92f));
            Material metal = GetOrCreateMaterial("Hosp_Metal", new Color(0.55f, 0.58f, 0.62f));
            Material shelf = GetOrCreateMaterial("Hosp_PharmacyShelf", new Color(0.35f, 0.65f, 0.45f));
            Material desk = GetOrCreateMaterial("Hosp_Desk", new Color(0.50f, 0.38f, 0.26f));
            Material fence = GetOrCreateMaterial("Hosp_Fence", new Color(0.35f, 0.33f, 0.32f));
            Material ambulance = GetOrCreateMaterial("Hosp_Ambulance", new Color(0.95f, 0.95f, 0.93f));
            Material redCross = GetOrCreateMaterial("Hosp_RedStripe", new Color(0.80f, 0.12f, 0.10f));
            Material[] cars =
            {
                GetOrCreateMaterial("Junk_CarBlue", new Color(0.25f, 0.33f, 0.45f)),
                GetOrCreateMaterial("Junk_CarRed", new Color(0.55f, 0.18f, 0.16f)),
                GetOrCreateMaterial("Junk_CarGray", new Color(0.50f, 0.50f, 0.48f)),
            };

            // Асфальт всей карты + светлый пол здания поверх
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(HospHalfWidth * 0.2f, 1f, HospHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = asphalt;
            ground.isStatic = true;

            GameObject floorGo = CreateBox("BuildingFloor",
                new Vector3((HospWest + HospEast) * 0.5f, 0.005f, (HospSouth + HospNorth) * 0.5f),
                new Vector3(HospEast - HospWest, 0.01f, HospNorth - HospSouth), floor, environment);
            Object.DestroyImmediate(floorGo.GetComponent<Collider>());

            // Забор вокруг
            float w = HospHalfWidth, l = HospHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), fence, environment);

            BuildParking(environment, ctx, cars, ambulance, redCross);

            // Наружные стены здания: главный вход по центру, два боковых входа, запасные выходы по бокам
            var building = new GameObject("Hospital").transform;
            building.SetParent(environment, false);
            CreateWallAlongX(building, "Wall_South", HospSouth, HospWest, HospEast,
                new[] { (0f, 6f), (-25f, 3f), (25f, 3f) }, outer);
            CreateWallAlongX(building, "Wall_North", HospNorth, HospWest, HospEast, new (float, float)[0], outer);
            CreateWallAlongZ(building, "Wall_West", HospWest, HospSouth, HospNorth, new[] { (30f, 3f) }, outer); // запасной выход в поперечный коридор
            CreateWallAlongZ(building, "Wall_East", HospEast, HospSouth, HospNorth, new[] { (30f, 3f) }, outer);

            BuildReception(building, ctx, desk, metal);

            // Стена приёмного покоя: проходы в центральный и боковые коридоры
            CreateWallAlongX(building, "Wall_Reception", HospReceptionZ, HospWest, HospEast,
                new[] { (0f, 4f), (-18f, 3f), (18f, 3f) }, inner);

            BuildWards(building, ctx, inner, bed, metal, shelf, fleePoints);

            // Точки бегства и в коридорах (перекрёстки)
            foreach (float x in new[] { -18f, 0f, 18f })
            {
                fleePoints.Add(new Vector3(x, 0f, 0f));
                fleePoints.Add(new Vector3(x, 0f, 30f));
            }

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -61f)),
                ("ammo_rifle", 40, new Vector3(-4.5f, 0.35f, -61f)),
                ("ammo_rifle_ap", 20, new Vector3(-6f, 0.35f, -61f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -61f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -61f)),
                ("grenade", 3, new Vector3(6f, 0.35f, -61f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -59.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -58f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -58f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -58f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -58f)),
            });
        }

        private static void BuildParking(Transform environment, EnvContext ctx, Material[] cars, Material ambulance,
            Material stripe)
        {
            var parking = new GameObject("Parking").transform;
            parking.SetParent(environment, false);
            int index = 0;
            foreach (float x in new[] { -24f, -18f, -12f, 12f, 18f, 24f })
            {
                CreateCar(parking, new Vector3(x, 0f, -50f), (index % 3 - 1) * 6f, cars[index % cars.Length], false, 200 + index);
                index++;
            }
            foreach (float x in new[] { -24f, -18f, 18f, 24f })
            {
                CreateCar(parking, new Vector3(x, 0f, -57f), (index % 3 - 1) * 8f, cars[index % cars.Length], false, 200 + index);
                index++;
            }

            // Скорая у входа
            var amb = new GameObject("Ambulance").transform;
            amb.SetParent(parking, false);
            amb.localPosition = new Vector3(7f, 0f, -46f);
            amb.localRotation = Quaternion.Euler(0f, 20f, 0f);
            CreateBox("Body", new Vector3(0f, 1.3f, 0f), new Vector3(2.4f, 2.4f, 5.5f), ambulance, amb);
            GameObject s1 = CreateBox("Stripe", new Vector3(0f, 1.3f, 0f), new Vector3(2.45f, 0.35f, 5.55f), stripe, amb);
            Object.DestroyImmediate(s1.GetComponent<Collider>());

            CreateLootCrate("Crate_Parking_1", new Vector3(-8f, 0.5f, -53f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parking);
            CreateLootCrate("Crate_Parking_2", new Vector3(30f, 0.5f, -64f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, parking);
        }

        private static void BuildReception(Transform building, EnvContext ctx, Material desk, Material metal)
        {
            var hall = new GameObject("Reception").transform;
            hall.SetParent(building, false);
            CreateBox("Desk_L", new Vector3(-11f, 0.55f, -34f), new Vector3(7f, 1.1f, 1.2f), desk, hall);
            CreateBox("Desk_R", new Vector3(11f, 0.55f, -34f), new Vector3(7f, 1.1f, 1.2f), desk, hall);
            // Ряды стульев (низкие укрытия)
            foreach (float x in new[] { -26f, -20f, 20f, 26f })
            {
                CreateBox("Chairs_" + x, new Vector3(x, 0.4f, -38f), new Vector3(4f, 0.8f, 0.7f), metal, hall);
            }
            CreateLootCrate("Crate_Reception_1", new Vector3(-11f, 0.5f, -32f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, hall);
            CreateLootCrate("Crate_Reception_2", new Vector3(14f, 0.5f, -32f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, hall);
        }

        /// <summary>
        /// Палаты: 4 колонки (по две с каждой стороны центрального коридора, между ними боковой коридор)
        /// × 3 крыла (между поперечными коридорами на z = 0 и 30) × 3 палаты.
        /// </summary>
        private static void BuildWards(Transform building, EnvContext ctx, Material wall, Material bedMat,
            Material metal, Material shelfMat, List<Vector3> fleePoints)
        {
            var wards = new GameObject("Wards").transform;
            wards.SetParent(building, false);
            var rng = new System.Random(77);

            LootTable pharmacyLoot = SaveLootTable("LT_Hospital_Pharmacy", 3, 4, ctx.Items,
                ("medkit", 1, 2, 1f), ("bandage", 2, 4, 1f), ("acid_grenade", 1, 1, 0.15f), ("water", 1, 2, 0.3f),
                ("serum", 1, 1, 0.17f)); // сыворотка для деда (финал): ~1 за рейд вместе с ящиками и Крикуном

            // Колонки по X: (мин, макс, сторона двери: 2 — запад, 3 — восток, к какому коридору)
            var columns = new (float min, float max, int doorMain, int doorAlt)[]
            {
                (HospWest, -19.5f, 3, 3),   // западные — к боковому коридору
                (-16.5f, -2f, 3, 2),        // у центрального (иногда — к боковому)
                (2f, 16.5f, 2, 3),
                (19.5f, HospEast, 2, 2),
            };
            var wings = new (float min, float max)[] { (HospReceptionZ, -2f), (2f, 28f), (32f, HospNorth) };

            int roomIndex = 0;
            for (int wing = 0; wing < wings.Length; wing++)
            {
                float depth = (wings[wing].max - wings[wing].min) / 3f;
                for (int c = 0; c < columns.Length; c++)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        float zMin = wings[wing].min + depth * r;
                        var center = new Vector3((columns[c].min + columns[c].max) * 0.5f, 0f, zMin + depth * 0.5f);
                        float sizeX = columns[c].max - columns[c].min - 1f; // отступ от соседей и наружных стен
                        float sizeZ = depth - 1f;
                        int door = rng.NextDouble() < 0.3 ? columns[c].doorAlt : columns[c].doorMain;

                        var room = new GameObject("Room_" + (++roomIndex)).transform;
                        room.SetParent(wards, false);
                        room.localPosition = center;
                        CreateRoomWalls(room, sizeX, sizeZ, HospWallHeight - 0.5f, door, 2.4f, wall);
                        fleePoints.Add(center);

                        bool pharmacy = wing == 0 && c == 2 && r == 0;
                        bool operating = wing == 2;
                        if (pharmacy)
                        {
                            room.name = "Pharmacy";
                            CreateBox("Shelf_1", new Vector3(-sizeX * 0.5f + 1f, 1f, 0f), new Vector3(0.8f, 2f, sizeZ - 2f), shelfMat, room);
                            CreateBox("Shelf_2", new Vector3(sizeX * 0.5f - 2.5f, 1f, 0f), new Vector3(0.8f, 2f, sizeZ - 3f), shelfMat, room);
                            CreateLootCrate("Crate_Pharmacy_1", new Vector3(0f, 0.5f, -1f), ctx.Crate, pharmacyLoot, ctx.PickupPrefab, room);
                            CreateLootCrate("Crate_Pharmacy_2", new Vector3(1.5f, 0.5f, 1.5f), ctx.Crate, pharmacyLoot, ctx.PickupPrefab, room);
                        }
                        else if (operating)
                        {
                            CreateBox("OperatingTable", new Vector3(0f, 0.5f, 0f), new Vector3(1.1f, 1f, 2.4f), metal, room);
                            GameObject lamp = CreateBox("Lamp", new Vector3(0f, 3f, 0f), new Vector3(1.2f, 0.2f, 1.2f), bedMat, room);
                            Object.DestroyImmediate(lamp.GetComponent<Collider>());
                            if (rng.NextDouble() < 0.5)
                            {
                                CreateLootCrate("Crate", new Vector3(sizeX * 0.5f - 1.5f, 0.5f, sizeZ * 0.5f - 1.5f),
                                    ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, room);
                            }
                        }
                        else
                        {
                            // Палата: койки вдоль стены напротив двери
                            int beds = 2 + rng.Next(2);
                            for (int b = 0; b < beds; b++)
                            {
                                float along = (b - (beds - 1) * 0.5f) * 2.4f;
                                Vector3 bedPos = door == 2 || door == 3
                                    ? new Vector3((door == 2 ? 1f : -1f) * (sizeX * 0.5f - 1.6f), 0.3f, along)
                                    : new Vector3(along, 0.3f, (door == 0 ? 1f : -1f) * (sizeZ * 0.5f - 1.6f));
                                Vector3 bedSize = door == 2 || door == 3 ? new Vector3(2f, 0.6f, 0.9f) : new Vector3(0.9f, 0.6f, 2f);
                                CreateBox("Bed_" + (b + 1), bedPos, bedSize, bedMat, room);
                            }
                            if (rng.NextDouble() < 0.55)
                            {
                                CreateLootCrate("Crate", new Vector3(0f, 0.5f, 0f), ctx.Crate, ctx.CrateLoot, ctx.PickupPrefab, room);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>Комната: 4 стены внутри прямоугольника sizeX×sizeZ, в стене doorSide (0 юг, 1 север, 2 запад, 3 восток) — проём.</summary>
        private static void CreateRoomWalls(Transform room, float sizeX, float sizeZ, float height, int doorSide,
            float doorWidth, Material material)
        {
            const float thickness = 0.3f;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float length = alongX ? sizeX : sizeZ;
                float offset = (side == 0 || side == 2 ? -1f : 1f) * ((alongX ? sizeZ : sizeX) * 0.5f);
                Vector3 center = alongX ? new Vector3(0f, height * 0.5f, offset) : new Vector3(offset, height * 0.5f, 0f);
                if (side != doorSide)
                {
                    Vector3 size = alongX ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length);
                    CreateBox("Wall_" + side, center, size, material, room);
                    continue;
                }
                float piece = (length - doorWidth) * 0.5f;
                float shift = doorWidth * 0.5f + piece * 0.5f;
                Vector3 a = alongX ? new Vector3(shift, 0f, 0f) : new Vector3(0f, 0f, shift);
                Vector3 pieceSize = alongX ? new Vector3(piece, height, thickness) : new Vector3(thickness, height, piece);
                CreateBox("Wall_" + side + "_a", center + a, pieceSize, material, room);
                CreateBox("Wall_" + side + "_b", center - a, pieceSize, material, room);
            }
        }

        /// <summary>Стена вдоль X (на z) от xMin до xMax с проёмами (центр, ширина).</summary>
        private static void CreateWallAlongX(Transform parent, string name, float z, float xMin, float xMax,
            (float center, float width)[] gaps, Material material, float height = HospWallHeight)
        {
            foreach (var (from, to, i) in WallPieces(xMin, xMax, gaps))
            {
                CreateBox(name + "_" + i, new Vector3((from + to) * 0.5f, height * 0.5f, z),
                    new Vector3(to - from, height, 0.8f), material, parent);
            }
        }

        /// <summary>Стена вдоль Z (на x) от zMin до zMax с проёмами (центр, ширина).</summary>
        private static void CreateWallAlongZ(Transform parent, string name, float x, float zMin, float zMax,
            (float center, float width)[] gaps, Material material, float height = HospWallHeight)
        {
            foreach (var (from, to, i) in WallPieces(zMin, zMax, gaps))
            {
                CreateBox(name + "_" + i, new Vector3(x, height * 0.5f, (from + to) * 0.5f),
                    new Vector3(0.8f, height, to - from), material, parent);
            }
        }

        private static List<(float from, float to, int index)> WallPieces(float min, float max,
            (float center, float width)[] gaps)
        {
            var sorted = new List<(float center, float width)>(gaps);
            sorted.Sort((a, b) => a.center.CompareTo(b.center));
            var pieces = new List<(float, float, int)>();
            float left = min;
            int index = 0;
            foreach (var gap in sorted)
            {
                float right = gap.center - gap.width * 0.5f;
                if (right - left > 0.1f)
                {
                    pieces.Add((left, right, ++index));
                }
                left = gap.center + gap.width * 0.5f;
            }
            if (max - left > 0.1f)
            {
                pieces.Add((left, max, ++index));
            }
            return pieces;
        }

        // ---------- Крикун ----------

        private static ZombieData GetOrCreateBossScreamerData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(BossScreamerDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_screamer";
            data.devName = "Крикун (босс)";
            data.nameKey = "enemy.boss_screamer.name";
            data.maxHealth = 1200f; // баланс 17.12
            data.aimPriority = 1.3f;       // автоприцел чаще берёт толпу — Крикуна выцеливать мышью/винтовкой
            data.armor = 0f;
            data.headshotBonus = 1.5f;     // винтовка: ×2 хедшот × 1.5 = ×3
            data.fireMultiplier = 1.2f;
            data.wanderSpeed = 1.5f;
            data.investigateSpeed = 3f;
            data.chaseSpeed = 4.2f;        // быстро убегает
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 1.8f;
            data.attackDamage = 8f;
            data.attackCooldown = 1.2f;
            data.dropChance = 1f;
            data.xpReward = 300;
            data.spawnWeight = 0f;
            data.scale = 1.15f;
            data.bodyColor = new Color(0.78f, 0.80f, 0.74f);
            data.armColor = new Color(0.70f, 0.72f, 0.66f);

            AssetDatabase.CreateAsset(data, BossScreamerDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossScreamer(BossContext ctx, List<Vector3> fleePoints)
        {
            ZombieData data = GetOrCreateBossScreamerData();
            LootTable loot = SaveLootTable("LT_Boss_Screamer", 3, 5, ctx.Items,
                ("medkit", 2, 3, 1f), ("bandage", 3, 5, 1f), ("ammo_rifle", 15, 30, 0.8f),
                ("ammo_rifle_ap", 10, 20, 0.7f), ("ammo_rifle_inc", 10, 20, 0.5f), ("grenade", 1, 2, 0.4f),
                ("rifle_fragment", 1, 2, 0.4f), ("assault_rifle_fragment", 1, 2, 0.4f), ("serum", 1, 1, 0.6f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Screamer", data.bodyColor);
            Material armMat = GetOrCreateMaterial("Boss_Screamer_Arms", data.armColor);
            Material gownMat = GetOrCreateMaterial("Boss_Screamer_Gown", new Color(0.55f, 0.72f, 0.80f));
            Material mouthMat = GetOrCreateMaterial("Boss_Screamer_Mouth", new Color(0.12f, 0.02f, 0.02f));
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Screamer");
            boss.transform.position = new Vector3(0f, s, 47f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.4f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(0.75f, 1f, 0.7f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            CreateVisualPart("Gown", boss.transform, new Vector3(0f, -0.2f, 0f) * s,
                new Vector3(0.82f, 1.1f, 0.76f) * s, gownMat);
            CreateVisualPart("Mouth", boss.transform, new Vector3(0f, 0.6f, 0.36f) * s,
                new Vector3(0.32f, 0.3f, 0.06f) * s, mouthMat);

            // Длинные тощие руки
            GameObject armL = CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.5f, -0.1f, 0.15f) * s,
                new Vector3(0.16f, 1.3f, 0.16f) * s, armMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.5f, -0.1f, 0.15f) * s,
                new Vector3(0.16f, 1.3f, 0.16f) * s, armMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);

            var health = boss.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.FindProperty("aimPriority").floatValue = data.aimPriority;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.4f * s;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 540f;
            agent.acceleration = 16f;
            agent.stoppingDistance = 0.5f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var screamer = boss.AddComponent<BossScreamer>();
            var so = new SerializedObject(screamer);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = "hospital"; // = Data/Locations/L_Hospital.asset
            so.FindProperty("wakeRadius").floatValue = 18f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("radioPart").objectReferenceValue = ctx.Items.GetById("radio_amplifier");
            so.FindProperty("radioPartChance").floatValue = 0.5f;
            so.FindProperty("telegraphMaterial").objectReferenceValue = telegraphMat;

            SerializedProperty points = so.FindProperty("fleePoints");
            points.arraySize = fleePoints.Count;
            for (int i = 0; i < fleePoints.Count; i++)
            {
                points.GetArrayElementAtIndex(i).vector3Value = fleePoints[i];
            }

            var minionList = new List<ZombieAI>();
            foreach (string id in new[] { "walker", "runner" })
            {
                ZombieAI prefab = ctx.FindZombie(id);
                if (prefab != null)
                {
                    minionList.Add(prefab);
                }
            }
            SerializedProperty minions = so.FindProperty("minionPrefabs");
            minions.arraySize = minionList.Count;
            for (int i = 0; i < minionList.Count; i++)
            {
                minions.GetArrayElementAtIndex(i).objectReferenceValue = minionList[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return screamer;
        }
    }
}
