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
    /// Локация 2 — Мясокомбинат, босс Мясник (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12).
    /// С юга на север: КПП и стоянка фур (старт) → скотный двор (загоны с низкими оградами — стреляй поверх) →
    /// склад упаковки со стеллажами / котельная с газовыми баллонами → холодильные камеры, компрессорная с аммиаком /
    /// цеха разделки (работающие ленты с рубильниками и дробилками) → административный корпус / стоки с кровавой жижей →
    /// главный цех с колоннами — арена Мясника; рядом тайник (морозильник директора).
    /// Зомби по зонам, 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Meat Plant Scene (Мясник).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MeatPlantScenePath = "Assets/_Project/Scenes/Raid_MeatPlant.unity";
        private const string BossButcherDataPath = ZombieDataFolder + "/Z_BossButcher.asset";
        private const float MeatHalfWidth = 105f;   // карта 210 × 450 м
        private const float MeatHalfLength = 225f;
        private const float MeatHallZ = 128f;       // южная стена главного цеха (арены)
        private const float MeatHallHalfWidth = 60f;
        private const float MeatBossZ = 175f;
        private const string SmokeMaterialPath = "Assets/_Project/Art/Effects/M_FX_Smoke.mat";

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
                    ("ammo_pistol", 12, 20, 0.25f), ("ammo_shotgun", 4, 10, 0.3f), ("ammo_rifle", 4, 10, 0.25f),
                    ("ammo_pistol_ap", 6, 12, 0.05f), ("ammo_rifle_ap", 4, 10, 0.15f),
                    ("bandage", 1, 1, 0.3f), ("medkit", 1, 1, 0.06f), ("grenade", 1, 1, 0.08f), ("molotov", 1, 1, 0.08f),
                    ("rifle_fragment", 1, 1, 0.06f), ("wood", 2, 4, 0.12f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-88f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(100f, 0f, -130f), // восток, по поперечному проходу скотного двора
                    new Vector3(-101f, 0f, -50f), // запад, за складом
                    new Vector3(100f, 0f, 95f),   // восток, за стоками
                    new Vector3(-96f, 0f, 216f),  // северо-запад, за главным цехом
                },
                // Только для засады рейдеров: зомби живут по зонам
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -150f), new Vector3(60f, 0f, -120f), new Vector3(0f, 0f, -100f),
                    new Vector3(-55f, 0f, -55f), new Vector3(55f, 0f, -40f), new Vector3(0f, 0f, -50f),
                    new Vector3(-50f, 0f, 20f), new Vector3(55f, 0f, 30f), new Vector3(-60f, 0f, 95f),
                    new Vector3(60f, 0f, 100f), new Vector3(-82f, 0f, 170f), new Vector3(82f, 0f, 140f),
                },
                Zones = new[]
                {
                    JunkZone("Checkpoint", new Vector3(0f, 0f, -198f), new Vector2(200f, 45f), 6, 2, 3),
                    JunkZone("PensSouth", new Vector3(0f, 0f, -145f), new Vector2(200f, 40f), 12, 3, 4),
                    JunkZone("PensNorth", new Vector3(0f, 0f, -108f), new Vector2(200f, 30f), 10, 3, 4),
                    JunkZone("Warehouse", new Vector3(-56f, 0f, -53f), new Vector2(80f, 58f), 10, 2, 4),
                    JunkZone("MidYard", new Vector3(0f, 0f, -53f), new Vector2(28f, 60f), 4, 2, 3),
                    JunkZone("Boiler", new Vector3(57f, 0f, -53f), new Vector2(84f, 58f), 8, 2, 4),
                    JunkZone("ColdRooms", new Vector3(-56f, 0f, 25f), new Vector2(88f, 70f), 12, 2, 4),
                    JunkZone("Compressor", new Vector3(0f, 0f, 25f), new Vector2(20f, 50f), 3, 2, 3),
                    JunkZone("Workshops", new Vector3(57f, 0f, 25f), new Vector2(86f, 70f), 12, 3, 5),
                    JunkZone("Admin", new Vector3(-60f, 0f, 95f), new Vector2(80f, 50f), 10, 2, 4),
                    JunkZone("Drains", new Vector3(57f, 0f, 95f), new Vector2(86f, 50f), 10, 3, 5),
                    JunkZone("HallWest", new Vector3(-82f, 0f, 178f), new Vector2(40f, 90f), 5, 2, 3),
                    JunkZone("StashYard", new Vector3(83f, 0f, 140f), new Vector2(40f, 20f), 3, 2, 3),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "brute", "runner" },
                NavMeshSize = new Vector3(MeatHalfWidth * 2f + 4f, 10f, MeatHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = BuildBossButcher,
            });
        }

        /// <summary>Материалы Мясокомбината.</summary>
        private class MeatMaterials
        {
            public Material Floor, Wall, Cold, Steel, Belt, Carcass, Truck, Cab, Pallet, Column, Fence, Rack, Boiler,
                GasTank, Ammonia, Office, Wood, Locker, Blood, Machine, LampOn, LampOff, Slat, Barrel, Explosion, Hazard,
                Gold, Concrete;
            public Material Gas;
        }

        private static void BuildMeatPlantEnvironment(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            var m = new MeatMaterials
            {
                Floor = GetOrCreateMaterial("Meat_Floor", new Color(0.42f, 0.44f, 0.45f)),
                Wall = GetOrCreateMaterial("Meat_Wall", new Color(0.62f, 0.60f, 0.56f)),
                Cold = GetOrCreateMaterial("Meat_ColdRoom", new Color(0.78f, 0.84f, 0.88f)),
                Steel = GetOrCreateMaterial("Meat_Steel", new Color(0.45f, 0.48f, 0.52f)),
                Belt = GetOrCreateMaterial("Meat_Belt", new Color(0.15f, 0.15f, 0.16f)),
                Carcass = GetOrCreateMaterial("Meat_Carcass", new Color(0.62f, 0.28f, 0.26f)),
                Truck = GetOrCreateMaterial("Meat_Truck", new Color(0.80f, 0.80f, 0.78f)),
                Cab = GetOrCreateMaterial("Meat_TruckCab", new Color(0.55f, 0.15f, 0.12f)),
                Pallet = GetOrCreateMaterial("Meat_Pallet", new Color(0.55f, 0.42f, 0.26f)),
                Column = GetOrCreateMaterial("Meat_Column", new Color(0.50f, 0.50f, 0.52f)),
                Fence = GetOrCreateMaterial("Meat_PenFence", new Color(0.52f, 0.40f, 0.26f)),
                Rack = GetOrCreateMaterial("Meat_Rack", new Color(0.30f, 0.38f, 0.55f)),
                Boiler = GetOrCreateMaterial("Meat_Boiler", new Color(0.36f, 0.30f, 0.26f)),
                GasTank = GetOrCreateMaterial("Meat_GasTank", new Color(0.22f, 0.38f, 0.62f)),
                Ammonia = GetOrCreateMaterial("Meat_Ammonia", new Color(0.86f, 0.82f, 0.35f)),
                Office = GetOrCreateMaterial("Meat_Office", new Color(0.66f, 0.62f, 0.54f)),
                Wood = GetOrCreateMaterial("Meat_Wood", new Color(0.45f, 0.32f, 0.20f)),
                Locker = GetOrCreateMaterial("Meat_Locker", new Color(0.40f, 0.48f, 0.44f)),
                Blood = GetOrCreateMaterial("Hazard", Color.white),
                Machine = GetOrCreateMaterial("Meat_Grinder", new Color(0.42f, 0.16f, 0.14f)),
                LampOn = GetOrCreateUnlitMaterial("Meat_LampOn", new Color(0.3f, 1f, 0.35f)),
                LampOff = GetOrCreateUnlitMaterial("Meat_LampOff", new Color(1f, 0.2f, 0.15f)),
                Slat = GetOrCreateMaterial("Meat_BeltSlat", new Color(0.55f, 0.55f, 0.52f)),
                Barrel = GetOrCreateMaterial("Junk_Barrel", new Color(0.70f, 0.18f, 0.12f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Concrete = GetOrCreateMaterial("Junk_Concrete", new Color(0.52f, 0.52f, 0.50f)),
                Gas = AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath),
            };

            var rng = new System.Random(2024); // одинаковая карта у обоих

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(MeatHalfWidth * 0.2f, 1f, MeatHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = m.Floor;
            ground.isStatic = true;

            float w = MeatHalfWidth, l = MeatHalfLength;
            CreateBox("Wall_North", new Vector3(0f, 2f, l), new Vector3(w * 2f + 1f, 4f, 1f), m.Wall, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Wall, environment);
            CreateBox("Wall_East", new Vector3(w, 2f, 0f), new Vector3(1f, 4f, l * 2f + 1f), m.Wall, environment);
            CreateBox("Wall_West", new Vector3(-w, 2f, 0f), new Vector3(1f, 4f, l * 2f + 1f), m.Wall, environment);

            var keySpots = new List<Vector3>();
            var crates = new Counter();
            BuildMeatCheckpoint(environment, ctx, m, rng, crates, keySpots);
            BuildMeatCattleYard(environment, ctx, m, rng, crates);
            BuildMeatWarehouse(environment, ctx, m, rng, crates);
            BuildMeatBoilerHouse(environment, ctx, m, crates);
            BuildMeatColdRooms(environment, ctx, m, rng, crates);
            BuildMeatCompressor(environment, m);
            BuildMeatWorkshops(environment, ctx, m, rng, crates);
            BuildMeatAdmin(environment, ctx, m, rng, crates, keySpots);
            BuildMeatDrains(environment, ctx, m, crates);
            BuildButcherHall(environment, ctx, m, crates);
            Transform stash = JunkDistrict(environment, "Stash");
            BuildStashCompound(stash, ctx, keySpots, new StashSpec
            {
                X0 = 64f, X1 = MeatHalfWidth - 3f, Z0 = 150f, Z1 = MeatHalfLength - 3f, GateZ = 186f,
                Wall = m.Cold, Door = m.Steel, Gold = m.Gold, Barrel = m.Barrel, Explosion = m.Explosion, Hazard = m.Hazard,
                LootName = "LT_MeatPlant_Stash",
                Crates = new[] { new Vector3(90f, 0f, 210f), new Vector3(96f, 0f, 170f), new Vector3(76f, 0f, 160f) },
                Barrels = new[] { new Vector3(70f, 0f, 205f), new Vector3(61.8f, 0f, 189f) },
            });
            DressMeatPlant(environment); // модели, полы, свет и окрестности поверх кубиков, вызывать последним (MeatPlantModels.cs)

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -212f)),
                ("ammo_rifle_ap", 40, new Vector3(-4.5f, 0.35f, -212f)),
                ("ammo_pistol_ap", 36, new Vector3(-6f, 0.35f, -212f)),
                ("grenade", 4, new Vector3(3f, 0.35f, -212f)),
                ("shotgun", 1, new Vector3(4.5f, 0.35f, -212f)),
                ("ammo_shotgun", 24, new Vector3(6f, 0.35f, -212f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            Debug.Log("[Survival Life] Мясокомбинат: ящиков " + crates.Value + ", мест для ключа " + keySpots.Count + ".");
        }

        /// <summary>Стена вдоль X на заданном z с проёмами (центры проёмов по X), на всю ширину карты.</summary>
        private static void CreateWallWithGaps(string name, float z, float[] gapCenters, float gapWidth, float height,
            Material material, Transform parent)
        {
            var pieces = new (float center, float width)[gapCenters.Length];
            for (int i = 0; i < gapCenters.Length; i++)
            {
                pieces[i] = (gapCenters[i], gapWidth);
            }
            CreateWallAlongX(parent, name, z, -MeatHalfWidth, MeatHalfWidth, pieces, material, height);
        }

        // ---------- КПП и стоянка фур (z −225…−172) ----------

        private static void BuildMeatCheckpoint(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates, List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "Checkpoint");
            var booth = new GameObject("GuardBooth").transform;
            booth.SetParent(d, false);
            booth.localPosition = new Vector3(-12f, 0f, -196f);
            CreateRoomWalls(booth, 5f, 5f, 2.6f, 3, 1.6f, m.Office);
            CreateBox("Desk", new Vector3(-1f, 0.45f, 1f), new Vector3(2f, 0.9f, 1f), m.Wood, booth);
            keySpots.Add(booth.TransformPoint(new Vector3(-1f, 0.95f, 1f)));
            GameObject barrier = CreateBox("Barrier", new Vector3(-3f, 1f, -188f), new Vector3(10f, 0.15f, 0.15f), m.Cab, d);
            Object.DestroyImmediate(barrier.GetComponent<Collider>()); // шлагбаум поднят — проезд свободен

            for (int i = 0; i < 6; i++)
            {
                float x = 36f + (i % 3) * 20f;
                float z = -214f + (i / 3) * 22f;
                if (i == 1 || i == 4)
                {
                    CreateOpenTrailer(d, ctx, crates, "OpenTruck_" + i, new Vector3(x, 0f, z), m.Truck, m.Cab);
                }
                else
                {
                    CreateTruck(d, "Truck_" + i, new Vector3(x, 0f, z), ((float)rng.NextDouble() - 0.5f) * 10f, m.Truck, m.Cab);
                }
                if (i == 3)
                {
                    keySpots.Add(new Vector3(x + 2f, 0.35f, z - 6f)); // у кабины
                }
            }
            CreateBox("Weighbridge", new Vector3(-40f, 0.1f, -205f), new Vector3(4f, 0.2f, 14f), m.Steel, d);
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(-70f + i * 10f + (float)rng.NextDouble() * 3f, 0.6f, -182f - (float)rng.NextDouble() * 6f);
                CreateBox("Pallets_" + i, p, new Vector3(2f, 1.2f, 1.6f), m.Pallet, d);
            }
            JunkCrate(d, ctx, crates, new Vector3(-60f, 0f, -200f));
            JunkCrate(d, ctx, crates, new Vector3(20f, 0f, -186f));
            CreateWallWithGaps("Divider_Checkpoint", -172f, new[] { -60f, 0f, 60f }, 8f, 2.4f, m.Wall, d);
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

        /// <summary>Фура с открытым прицепом (вход сзади, внутри ящик).</summary>
        private static void CreateOpenTrailer(Transform parent, EnvContext ctx, Counter crates, string name, Vector3 position,
            Material body, Material cabMaterial)
        {
            var truck = new GameObject(name).transform;
            truck.SetParent(parent, false);
            truck.localPosition = position;
            CreateRoomWalls(truck, 2.6f, 9f, 3f, 1, 2.2f, body); // вход — с севера (зад прицепа)
            CreateBox("Cab", new Vector3(0f, 1.3f, -5.9f), new Vector3(2.4f, 2.4f, 2.6f), cabMaterial, truck);
            JunkCrate(truck, ctx, crates, new Vector3(0f, 0f, -2.5f));
        }

        // ---------- Скотный двор: загоны с низкими оградами (z −165…−95) ----------

        private const float PenCell = 10f, PenFenceHeight = 1f, PenFenceThickness = 0.25f, PenGate = 3f;

        private static void BuildMeatCattleYard(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "CattleYard");
            // Ограда выше «шага» зомби (agentClimb 0.75) — не перелезают; слой Ignore Raycast — пули и взгляд проходят поверх
            const float cell = PenCell;
            int pen = 0;
            for (float x = -90f; x <= 90f; x += cell)
            {
                if (Mathf.Abs(x) < 1f || Mathf.Abs(Mathf.Abs(x) - 50f) < 1f)
                {
                    continue; // продольные проходы
                }
                for (float z = -160f; z <= -100f; z += cell)
                {
                    if (Mathf.Abs(z + 130f) < 1f)
                    {
                        continue; // поперечный проход (к восточному выходу)
                    }
                    var p = new GameObject("Pen_" + (++pen)).transform;
                    p.SetParent(d, false);
                    p.localPosition = new Vector3(x, 0f, z);
                    int gateA = rng.Next(4);
                    int gateB = rng.NextDouble() < 0.4 ? rng.Next(4) : gateA;
                    for (int side = 0; side < 4; side++)
                    {
                        PenFence(p, side, side == gateA || side == gateB, m.Fence);
                    }
                    double roll = rng.NextDouble();
                    if (roll < 0.12)
                    {
                        JunkCrate(p, ctx, crates, new Vector3(2f, 0f, 2f));
                    }
                    else if (roll < 0.45)
                    {
                        CreateBox("Trough", new Vector3(0f, 0.3f, 3.5f), new Vector3(4f, 0.6f, 0.8f), m.Wood, p);
                    }
                }
            }
            OpenMeatPens(d);
            CreateWallWithGaps("Divider_Yard", -90f, new[] { -70f, 0f, 70f }, 8f, 2.4f, m.Wall, d);
        }

        /// <summary>Сторона загона: 0 — юг, 1 — север, 2 — запад, 3 — восток. С проёмом — два куска (_a, _b), без него — сплошная.</summary>
        private static void PenFence(Transform pen, int side, bool gate, Material material)
        {
            bool alongX = side < 2;
            float offset = side % 2 == 0 ? -PenCell * 0.5f : PenCell * 0.5f;
            Vector3 center = alongX ? new Vector3(0f, PenFenceHeight * 0.5f, offset) : new Vector3(offset, PenFenceHeight * 0.5f, 0f);
            float length = gate ? (PenCell - PenGate) * 0.5f : PenCell;
            Vector3 size = alongX ? new Vector3(length, PenFenceHeight, PenFenceThickness) : new Vector3(PenFenceThickness, PenFenceHeight, length);
            if (!gate)
            {
                CreateBox("Fence_" + side, center, size, material, pen).layer = IgnoreRaycastLayer;
                return;
            }
            float shift = (PenGate + length) * 0.5f;
            Vector3 a = alongX ? new Vector3(shift, 0f, 0f) : new Vector3(0f, 0f, shift);
            CreateBox("Fence_" + side + "_a", center + a, size, material, pen).layer = IgnoreRaycastLayer;
            CreateBox("Fence_" + side + "_b", center - a, size, material, pen).layer = IgnoreRaycastLayer;
        }

        /// <summary>
        /// В каждый загон должен быть вход. Ограды соседей стоят на одной линии, поэтому сплошная ограда одного закрывает проём другого.
        /// Обходит загоны от проходов и открывает недостающие проёмы; повторный вызов ничего не меняет.
        /// </summary>
        private static int OpenMeatPens(Transform yard)
        {
            var pens = new Dictionary<Vector2Int, Transform>();
            foreach (Transform pen in yard)
            {
                if (pen.name.StartsWith("Pen_"))
                {
                    pens[new Vector2Int(Mathf.RoundToInt(pen.localPosition.x / PenCell), Mathf.RoundToInt(pen.localPosition.z / PenCell))] = pen;
                }
            }
            Vector2Int[] steps = { new Vector2Int(0, -1), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(1, 0) };
            bool Solid(Transform pen, int side) => pen.Find("Fence_" + side) != null;
            bool Blocked(Transform pen, int side) => side == 1 && pen.Find("Trough") != null; // кормушка стоит вплотную к северной ограде

            var reached = new HashSet<Vector2Int>();
            int opened = 0;
            while (true)
            {
                bool grown = true;
                while (grown)
                {
                    grown = false;
                    foreach (var pair in pens)
                    {
                        for (int side = 0; side < 4 && !reached.Contains(pair.Key); side++)
                        {
                            Vector2Int next = pair.Key + steps[side];
                            bool isPen = pens.TryGetValue(next, out Transform neighbour);
                            if (Solid(pair.Value, side) || Blocked(pair.Value, side)
                                || isPen && (!reached.Contains(next) || Solid(neighbour, side ^ 1) || Blocked(neighbour, side ^ 1)))
                            {
                                continue;
                            }
                            reached.Add(pair.Key);
                            grown = true;
                        }
                    }
                }

                // Закрытый загон: лучше открыть там, где его собственный проём упёрся в ограду соседа
                (Transform pen, int side, Transform neighbour) best = default;
                bool own = false;
                foreach (var pair in pens)
                {
                    for (int side = 0; side < 4 && !reached.Contains(pair.Key) && !own; side++)
                    {
                        Vector2Int next = pair.Key + steps[side];
                        bool isPen = pens.TryGetValue(next, out Transform neighbour);
                        if (Blocked(pair.Value, side) || isPen && (!reached.Contains(next) || Blocked(neighbour, side ^ 1)))
                        {
                            continue;
                        }
                        own = !Solid(pair.Value, side);
                        if (own || best.pen == null)
                        {
                            best = (pair.Value, side, neighbour);
                        }
                    }
                }
                if (best.pen == null)
                {
                    if (reached.Count < pens.Count)
                    {
                        Debug.LogWarning("[Survival Life] Мясокомбинат: загонов без входа " + (pens.Count - reached.Count) + ".");
                    }
                    return opened;
                }
                OpenPenSide(best.pen, best.side);
                if (best.neighbour != null)
                {
                    OpenPenSide(best.neighbour, best.side ^ 1);
                }
                opened++;
            }
        }

        private static void OpenPenSide(Transform pen, int side)
        {
            Transform fence = pen.Find("Fence_" + side);
            if (fence == null)
            {
                return;
            }
            Material material = fence.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(fence.gameObject);
            PenFence(pen, side, true, material);
        }

        // ---------- Склад упаковки со стеллажами (запад, z −85…−20) ----------

        private static void BuildMeatWarehouse(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Warehouse");
            const float xMin = -96f, xMax = -15f, zMin = -82f, zMax = -24f, h = 4f;
            CreateWallAlongX(d, "WH_S", zMin, xMin, xMax, new[] { (-75f, 5f), (-40f, 5f) }, m.Wall, h);
            CreateWallAlongX(d, "WH_N", zMax, xMin, xMax, new[] { (-60f, 5f), (-28f, 5f) }, m.Wall, h);
            CreateWallAlongZ(d, "WH_W", xMin, zMin, zMax, new[] { (-50f, 5f) }, m.Wall, h);
            CreateWallAlongZ(d, "WH_E", xMax, zMin, zMax, new[] { (-50f, 5f) }, m.Wall, h);
            int rack = 0;
            for (float x = -90f; x <= -22f; x += 7f)
            {
                CreateBox("Rack_" + (++rack), new Vector3(x, 1.6f, -66.5f), new Vector3(1.2f, 3.2f, 27f), m.Rack, d);
                CreateBox("Rack_" + (++rack), new Vector3(x, 1.6f, -38.5f), new Vector3(1.2f, 3.2f, 23f), m.Rack, d);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = -86.5f + rng.Next(9) * 7f;
                CreateBox("Forklift_" + i, new Vector3(x, 0.9f, -60f + i * 9f), new Vector3(1.3f, 1.8f, 2.4f), m.Cab, d);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = -86.5f + rng.Next(10) * 7f;
                JunkCrate(d, ctx, crates, new Vector3(x, 0f, -76f + rng.Next(6) * 9f));
            }
        }

        // ---------- Котельная с газовыми баллонами (восток, z −85…−20) ----------

        private static void BuildMeatBoilerHouse(Transform environment, EnvContext ctx, MeatMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "BoilerHouse");
            const float xMin = 15f, xMax = 98f, zMin = -82f, zMax = -24f, h = 5f;
            CreateWallAlongX(d, "BH_S", zMin, xMin, xMax, new[] { (35f, 5f), (75f, 5f) }, m.Wall, h);
            CreateWallAlongX(d, "BH_N", zMax, xMin, xMax, new[] { (55f, 6f) }, m.Wall, h);
            CreateWallAlongZ(d, "BH_W", xMin, zMin, zMax, new[] { (-50f, 5f) }, m.Wall, h);
            CreateWallAlongZ(d, "BH_E", xMax, zMin, zMax, new (float, float)[0], m.Wall, h);
            float[] boilers = { 32f, 55f, 78f };
            foreach (float x in boilers)
            {
                GameObject boiler = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                boiler.name = "Boiler_" + x;
                boiler.transform.SetParent(d, false);
                boiler.transform.localPosition = new Vector3(x, 2.5f, -62f);
                boiler.transform.localScale = new Vector3(5f, 2.5f, 5f);
                boiler.GetComponent<Renderer>().sharedMaterial = m.Boiler;
                boiler.isStatic = true;
                GameObject pipe = CreateBox("Pipe_" + x, new Vector3(x, 4.2f, -48f), new Vector3(0.6f, 0.6f, 24f), m.Steel, d);
                Object.DestroyImmediate(pipe.GetComponent<Collider>());
            }
            // Газовые баллоны — взрываются, как бочки
            Vector3[] gas = { new Vector3(44f, 0f, -40f), new Vector3(45.2f, 0f, -40.6f), new Vector3(44.4f, 0f, -41.6f),
                new Vector3(88f, 0f, -70f), new Vector3(89.2f, 0f, -70.4f), new Vector3(66f, 0f, -36f) };
            for (int i = 0; i < gas.Length; i++)
            {
                CreateFuelBarrel(d, "GasTank_" + i, gas[i], m.GasTank, m.Explosion, m.Hazard);
            }
            JunkCrate(d, ctx, crates, new Vector3(22f, 0f, -75f));
            JunkCrate(d, ctx, crates, new Vector3(92f, 0f, -30f));
            JunkCrate(d, ctx, crates, new Vector3(66f, 0f, -76f));
            // Двор между складом и котельной
            JunkCrate(d, ctx, crates, new Vector3(-4f, 0f, -70f));
            CreateBox("Dumpster", new Vector3(6f, 0.8f, -45f), new Vector3(2f, 1.6f, 4f), m.Locker, d);
            CreateWallWithGaps("Divider_Mid", -15f, new[] { -60f, -20f, 0f, 25f, 70f }, 8f, 2.4f, m.Wall, d);
        }

        // ---------- Холодильные камеры (запад, z −10…60) ----------

        private static void BuildMeatColdRooms(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates)
        {
            Transform block = JunkDistrict(environment, "ColdRooms");
            const float size = 8f, height = 3.5f, door = 2.4f;
            int roomIndex = 0;
            for (float z = -4.5f; z <= 55f; z += 11f)
            {
                for (float x = -95.5f; x <= -18f; x += 11f)
                {
                    var cell = new GameObject("Cold_" + (++roomIndex)).transform;
                    cell.SetParent(block, false);
                    cell.localPosition = new Vector3(x, 0f, z);
                    if (rng.NextDouble() > 0.45)
                    {
                        CreateBox("Block", new Vector3(0f, height * 0.5f, 0f), new Vector3(size, height, size), m.Cold, cell);
                        continue;
                    }
                    CreateRoomWalls(cell, size, size, height, rng.Next(4), door, m.Cold);
                    CreateCarcass(cell, new Vector3(-2f, 0f, 2f), m.Carcass, m.Steel);
                    if (rng.NextDouble() < 0.6)
                    {
                        CreateCarcass(cell, new Vector3(2f, 0f, 2f), m.Carcass, m.Steel);
                    }
                    if (rng.NextDouble() < 0.6)
                    {
                        JunkCrate(cell, ctx, crates, new Vector3(0f, 0f, -1.5f));
                    }
                }
            }
            // Пара баллонов аммиака прямо в коридорах холодильников
            CreateAmmoniaTank(block, "Ammonia_Cold_1", new Vector3(-57.5f, 0f, 12f), m);
            CreateAmmoniaTank(block, "Ammonia_Cold_2", new Vector3(-35.5f, 0f, 34f), m);
        }

        // ---------- Компрессорная с аммиаком (центр, z 0…50) ----------

        private static void BuildMeatCompressor(Transform environment, MeatMaterials m)
        {
            Transform d = JunkDistrict(environment, "Compressor");
            CreateWallAlongZ(d, "Comp_W", -10f, 0f, 50f, new[] { (25f, 4f) }, m.Wall, 3.5f);
            CreateWallAlongZ(d, "Comp_E", 10f, 0f, 50f, new[] { (12f, 4f), (38f, 4f) }, m.Wall, 3.5f);
            for (int i = 0; i < 6; i++)
            {
                CreateAmmoniaTank(d, "Ammonia_" + i, new Vector3(i % 2 == 0 ? -5f : 5f, 0f, 6f + i * 7f), m);
            }
            GameObject pipe = CreateBox("AmmoniaPipe", new Vector3(0f, 3.2f, 25f), new Vector3(0.5f, 0.5f, 48f), m.Ammonia, d);
            Object.DestroyImmediate(pipe.GetComponent<Collider>());
        }

        private static void CreateAmmoniaTank(Transform parent, string name, Vector3 position, MeatMaterials m)
        {
            GameObject tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.name = name;
            tank.transform.SetParent(parent, false);
            tank.transform.localPosition = position + Vector3.up * 1.1f;
            tank.transform.localScale = new Vector3(1.2f, 1.1f, 1.2f);
            tank.GetComponent<Renderer>().sharedMaterial = m.Ammonia;
            var health = tank.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 30f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            tank.AddComponent<AmmoniaTank>().SetupInEditor(m.Hazard, m.Gas);
        }

        // ---------- Цеха разделки: конвейеры, работающие ленты с рубильниками и дробилками (восток, z −10…60) ----------

        private static void BuildMeatWorkshops(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates)
        {
            Transform shop = JunkDistrict(environment, "Workshops");
            // Старые (стоят) — укрытия
            float[] conveyorX = { 20f, 32f, 44f };
            foreach (float x in conveyorX)
            {
                CreateConveyor(shop, "Conveyor_" + x + "_S", new Vector3(x, 0f, 8f), 22f, m.Belt, m.Steel);
                CreateConveyor(shop, "Conveyor_" + x + "_N", new Vector3(x, 0f, 42f), 24f, m.Belt, m.Steel);
            }
            // Работающие ленты в полу: сносят всех, в конце — дробилка, у начала — рубильник
            CreateWorkingBelt(shop, "Belt_A", new Vector3(60f, 0f, 12f), 26f, 0f, m);
            CreateWorkingBelt(shop, "Belt_B", new Vector3(76f, 0f, 30f), 30f, 180f, m);
            CreateWorkingBelt(shop, "Belt_C", new Vector3(92f, 0f, 18f), 26f, 0f, m);

            // Туши на крюках между старыми конвейерами
            float[] railX = { 26f, 38f, 50f };
            int carcassIndex = 0;
            foreach (float x in railX)
            {
                GameObject rail = CreateBox("Rail_" + x, new Vector3(x, 3.1f, 25f), new Vector3(0.15f, 0.15f, 66f), m.Steel, shop);
                Object.DestroyImmediate(rail.GetComponent<Collider>());
                for (float z = -6f; z <= 56f; z += 6f)
                {
                    if (rng.NextDouble() < 0.35)
                    {
                        continue;
                    }
                    CreateCarcass(shop, new Vector3(x, 0f, z), m.Carcass, m.Steel, "Carcass_" + (++carcassIndex));
                }
            }
            Vector3[] spots = { new Vector3(23f, 0f, -4f), new Vector3(35f, 0f, 26f), new Vector3(47f, 0f, 55f),
                new Vector3(68f, 0f, 48f), new Vector3(84f, 0f, -4f), new Vector3(98f, 0f, 50f) };
            foreach (Vector3 p in spots)
            {
                JunkCrate(shop, ctx, crates, p);
            }
            CreateWallWithGaps("Divider_Shops", 65f, new[] { -70f, -30f, 0f, 40f, 80f }, 8f, 2.4f, m.Wall, shop);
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

        /// <summary>Лента в полу: angle 0 — везёт на север (+z), 180 — на юг. Дробилка в конце, рубильник у начала.</summary>
        private static void CreateWorkingBelt(Transform parent, string name, Vector3 center, float length, float angle, MeatMaterials m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = center;
            root.localRotation = Quaternion.Euler(0f, angle, 0f);
            const float width = 2.4f;

            GameObject surface = CreateBox("Surface", new Vector3(0f, 0.03f, 0f), new Vector3(width, 0.06f, length), m.Belt, root);
            Object.DestroyImmediate(surface.GetComponent<Collider>());
            var slats = new List<Transform>();
            for (float z = -length * 0.5f; z < length * 0.5f; z += 2.5f)
            {
                GameObject slat = CreateBox("Slat", new Vector3(0f, 0.07f, z), new Vector3(width - 0.1f, 0.03f, 0.3f), m.Slat, root);
                Object.DestroyImmediate(slat.GetComponent<Collider>());
                slat.isStatic = false;
                slats.Add(slat.transform);
            }
            // Дробилка в конце
            CreateBox("Grinder", new Vector3(0f, 1.1f, length * 0.5f + 0.9f), new Vector3(3.2f, 2.2f, 1.8f), m.Machine, root);
            GameObject teeth = CreateBox("Teeth", new Vector3(0f, 0.5f, length * 0.5f), new Vector3(2.4f, 0.3f, 0.2f), m.Steel, root);
            Object.DestroyImmediate(teeth.GetComponent<Collider>());
            var belt = root.gameObject.AddComponent<ConveyorBelt>();
            belt.SetupInEditor(new Vector2(width, length), 2.6f, 30f, slats.ToArray());

            // Рубильник у начала ленты
            var post = CreateBox("Switch", new Vector3(width * 0.5f + 1.2f, 0.8f, -length * 0.5f + 1f),
                new Vector3(0.4f, 1.6f, 0.4f), m.Steel, root);
            post.isStatic = false;
            GameObject lamp = CreateBox("Lamp", new Vector3(0f, 0.6f, 0f), new Vector3(0.9f, 0.15f, 0.9f), m.LampOn, post.transform);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.isStatic = false;
            var health = post.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 100000f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            post.AddComponent<ConveyorSwitch>().SetupInEditor(belt, lamp.GetComponent<Renderer>(), m.LampOff);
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

        // ---------- Административный корпус (запад, z 70…120) ----------

        private static void BuildMeatAdmin(Transform environment, EnvContext ctx, MeatMaterials m, System.Random rng,
            Counter crates, List<Vector3> keySpots)
        {
            Transform d = JunkDistrict(environment, "AdminBuilding");
            const float h = 3.4f;
            int index = 0;
            for (int row = 0; row < 2; row++)
            {
                float z = row == 0 ? 80f : 110f;
                for (int col = 0; col < 7; col++)
                {
                    float x = -94f + col * 11.5f;
                    var room = new GameObject("Room_" + (++index)).transform;
                    room.SetParent(d, false);
                    room.localPosition = new Vector3(x, 0f, z);
                    CreateRoomWalls(room, 11f, 12f, h, row == 0 ? 1 : 0, 2f, m.Office); // двери в коридор (z = 95)
                    if (row == 0 && col == 0)
                    {
                        // Кабинет директора: стол, сейф — ключ на столе
                        CreateBox("DirectorDesk", new Vector3(0f, 0.45f, -2f), new Vector3(3f, 0.9f, 1.4f), m.Wood, room);
                        CreateBox("Safe", new Vector3(4f, 0.6f, -4.5f), new Vector3(1.2f, 1.2f, 1f), m.Steel, room);
                        keySpots.Add(room.TransformPoint(new Vector3(0f, 0.95f, -2f)));
                        JunkCrate(room, ctx, crates, new Vector3(-3.5f, 0f, -4f));
                    }
                    else if (row == 1 && col == 2)
                    {
                        // Столовая: длинные столы
                        for (int t = 0; t < 3; t++)
                        {
                            CreateBox("Table_" + t, new Vector3(-3f + t * 3f, 0.4f, 1f), new Vector3(1.2f, 0.8f, 6f), m.Wood, room);
                        }
                        JunkCrate(room, ctx, crates, new Vector3(4f, 0f, 4.5f));
                    }
                    else if (row == 1 && col == 4)
                    {
                        // Раздевалка: шкафчики вдоль стен — ключ в одном из них
                        for (int t = 0; t < 4; t++)
                        {
                            CreateBox("Lockers_" + t, new Vector3(-4.6f, 1f, -4f + t * 2.6f), new Vector3(1f, 2f, 2.4f), m.Locker, room);
                        }
                        keySpots.Add(room.TransformPoint(new Vector3(-3.6f, 0.35f, 0f)));
                    }
                    else if (rng.NextDouble() < 0.55)
                    {
                        CreateBox("Desk", new Vector3(1f, 0.45f, 0f), new Vector3(2.4f, 0.9f, 1.2f), m.Wood, room);
                        JunkCrate(room, ctx, crates, new Vector3(-3f, 0f, 3f));
                    }
                }
            }
        }

        // ---------- Стоки: кровавая жижа (не горит, вязнут) и яма с отходами (восток, z 70…120) ----------

        private static void BuildMeatDrains(Transform environment, EnvContext ctx, MeatMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Drains");
            Vector3[] slicks = { new Vector3(28f, 0f, 78f), new Vector3(42f, 0f, 100f), new Vector3(80f, 0f, 76f),
                new Vector3(88f, 0f, 112f), new Vector3(30f, 0f, 115f), new Vector3(52f, 0f, 78f), new Vector3(72f, 0f, 118f) };
            for (int i = 0; i < slicks.Length; i++)
            {
                var slick = new GameObject("BloodSlick_" + (i + 1));
                slick.transform.SetParent(d, false);
                slick.transform.localPosition = slicks[i];
                slick.AddComponent<OilPuddle>().SetupInEditor(3.2f, m.Hazard,
                    new Color(0.10f, 0.02f, 0.02f), new Color(0.45f, 0.09f, 0.08f), 0.5f); // цвет крови — в M_BloodPool
            }
            // Яма с отходами: кольцевой бортик с проходом, внутри ящики
            CreateRing(d, "BonePit", new Vector3(62f, 0f, 96f), 8f, 1f, 0.6f, 28, 200f, 20f, m.Concrete, true);
            JunkCrate(d, ctx, crates, new Vector3(60f, 0f, 98f));
            JunkCrate(d, ctx, crates, new Vector3(65f, 0f, 93f));
            GameObject pipe = CreateBox("DrainPipe", new Vector3(98f, 0.6f, 96f), new Vector3(10f, 1.2f, 1.2f), m.Steel, d);
            pipe.isStatic = true;
            JunkCrate(d, ctx, crates, new Vector3(96f, 0f, 74f));
        }

        // ---------- Главный цех — арена Мясника (x −60…60, z 128…225) ----------

        private static void BuildButcherHall(Transform environment, EnvContext ctx, MeatMaterials m, Counter crates)
        {
            Transform hall = JunkDistrict(environment, "ButcherHall");
            float hw = MeatHallHalfWidth, z0 = MeatHallZ, sideLen = MeatHalfLength - z0;
            CreateWallAlongX(hall, "HallWall", z0, -hw, hw, new[] { (0f, 6f) }, m.Wall, 4.5f);
            CreateBox("HallGate_L", new Vector3(-3.3f, 2.5f, z0), new Vector3(0.6f, 5f, 1f), m.Column, hall);
            CreateBox("HallGate_R", new Vector3(3.3f, 2.5f, z0), new Vector3(0.6f, 5f, 1f), m.Column, hall);
            CreateBox("HallWall_W", new Vector3(-hw, 2.25f, z0 + sideLen * 0.5f), new Vector3(0.8f, 4.5f, sideLen), m.Wall, hall);
            CreateBox("HallWall_E", new Vector3(hw, 2.25f, z0 + sideLen * 0.5f), new Vector3(0.8f, 4.5f, sideLen), m.Wall, hall);

            float[] xs = { -50f, -30f, -10f, 10f, 30f, 50f };
            float[] zs = { 145f, 165f, 185f, 205f };
            int index = 0;
            foreach (float z in zs)
            {
                foreach (float x in xs)
                {
                    GameObject pillar = CreateBox("Column_" + (++index), new Vector3(x, 3f, z), new Vector3(1.8f, 6f, 1.8f), m.Column, hall);
                    pillar.AddComponent<StunPillar>();
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float z = 140f + i * 11f;
                CreateCarcass(hall, new Vector3(-hw + 1.5f, 0f, z), m.Carcass, m.Column, "Carcass_HallW_" + i);
                CreateCarcass(hall, new Vector3(hw - 1.5f, 0f, z + 5f), m.Carcass, m.Column, "Carcass_HallE_" + i);
            }
            // Северо-запад за цехом: выход и немного лута
            JunkCrate(hall, ctx, crates, new Vector3(-82f, 0f, 150f));
            JunkCrate(hall, ctx, crates, new Vector3(-90f, 0f, 195f));
            CreateBox("Pallets_NW", new Vector3(-76f, 0.6f, 180f), new Vector3(2f, 1.2f, 1.6f), m.Pallet, hall);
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
                ("grenade", 1, 2, 0.5f), ("rifle_fragment", 1, 2, 0.5f),
                ("ammo_pistol", 20, 30, 0.6f), ("ammo_shotgun", 10, 16, 0.6f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Butcher", data.bodyColor);
            Material armMat = GetOrCreateMaterial("Boss_Butcher_Arms", data.armColor);
            Material apronMat = GetOrCreateMaterial("Boss_Butcher_Apron", new Color(0.82f, 0.78f, 0.70f));
            Material bloodMat = GetOrCreateMaterial("Boss_Butcher_Blood", new Color(0.45f, 0.06f, 0.05f));
            Material steelMat = GetOrCreateMaterial("Boss_Butcher_Steel", new Color(0.70f, 0.72f, 0.75f));
            Material stunMat = GetOrCreateUnlitMaterial("Boss_Stun", new Color(1f, 0.9f, 0.2f));
            Material telegraphMat = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));

            var boss = new GameObject("Boss_Butcher");
            boss.transform.position = new Vector3(0f, s, MeatBossZ);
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
            so.FindProperty("chainParts").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/boss_chain.fbx");
            so.FindProperty("minionPrefab").objectReferenceValue = ctx.FindZombie("runner");
            so.ApplyModifiedPropertiesWithoutUndo();

            return butcher;
        }
    }
}
