using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Локация 3 — Больница, босс Крикун (Docs/02_Design/Locations_and_Bosses.md). Большая карта 210 × 450 м (18.12).
    /// С юга на север: парковка скорых (старт) → военный карантинный лагерь → главный корпус (приёмный покой,
    /// пять длинных коридоров под винтовку, ~90 палат, операционный блок на севере — здесь живёт Крикун) →
    /// внутренний двор с аллеей / морг с мешками (часть — спящие зомби) и котельная с генератором /
    /// инфекционное отделение за карантинной плёнкой → лаборатория / аптека-тайник с электрозамком →
    /// вертолётная площадка с разбитым вертолётом. Тайник открывает только генератор (громко заводится).
    /// Зомби по зонам, 5 выходов, NavMesh запекается при генерации.
    /// Меню: Survival Life → Create Hospital Scene (Крикун).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string HospitalScenePath = "Assets/_Project/Scenes/Raid_Hospital.unity";
        private const string BossScreamerDataPath = ZombieDataFolder + "/Z_BossScreamer.asset";
        private const float HospHalfWidth = 105f;   // карта 210 × 450 м
        private const float HospHalfLength = 225f;
        private const float HospWallHeight = 4f;
        // Главный корпус
        private const float BldWest = -72f, BldEast = 72f, BldSouth = -116f, BldNorth = 32f;
        private const float BldReceptionZ = -92f;   // стена между приёмным покоем и палатами
        private const float BossStartZ = 12f;       // операционный блок

        /// <summary>Продольные коридоры корпуса (x центра, полуширина) — длинные линии под винтовку.</summary>
        private static (float x, float half)[] HospCorridors => new[] { (-54f, 2f), (-27f, 2f), (0f, 2.5f), (27f, 2f), (54f, 2f) };

        /// <summary>Поперечные коридоры корпуса (z центра).</summary>
        private static float[] HospCrossCorridors => new[] { -51f, -10f };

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
                    ("food_can", 1, 2, 0.25f), ("parts", 1, 2, 0.2f), ("serum", 1, 1, 0.006f), // сыворотка — редко (больше — в лаборатории и аптеке)
                    // Больница — за медициной: патронов в ящиках мало (их хватает с зомби), Tools/balance_model.py
                    ("ammo_pistol", 6, 12, 0.1f), ("ammo_rifle", 4, 10, 0.08f), ("ammo_shotgun", 3, 8, 0.06f),
                    ("ammo_pistol_ap", 6, 12, 0.03f), ("ammo_rifle_ap", 4, 10, 0.03f),
                    ("grenade", 1, 1, 0.06f), ("acid_grenade", 1, 1, 0.05f),
                    ("rifle_fragment", 1, 1, 0.025f), ("assault_rifle_fragment", 1, 1, 0.025f), ("wood", 2, 4, 0.07f)),
                PlayerStart = new Vector3(0f, 0f, -214f),
                ExtractionPosition = new Vector3(-90f, 0f, -214f),
                ExtraExits = new[]
                {
                    new Vector3(99f, 0f, -148f),  // восток, за карантинным лагерем
                    new Vector3(-99f, 0f, -30f),  // запад, задний двор корпуса
                    new Vector3(99f, 0f, 10f),    // восток, задний двор корпуса
                    new Vector3(92f, 0f, 214f),   // северо-восток, у вертолётной площадки (за тайником)
                },
                // Только для засады рейдеров: зомби живут по зонам
                SpawnPoints = new[]
                {
                    new Vector3(-60f, 0f, -190f), new Vector3(60f, 0f, -190f), new Vector3(-50f, 0f, -150f),
                    new Vector3(50f, 0f, -140f), new Vector3(-88f, 0f, -60f), new Vector3(88f, 0f, -20f),
                    new Vector3(-20f, 0f, 70f), new Vector3(25f, 0f, 100f), new Vector3(-40f, 0f, 125f),
                    new Vector3(30f, 0f, 140f), new Vector3(-50f, 0f, 205f), new Vector3(50f, 0f, 200f),
                },
                Zones = new[]
                {
                    JunkZone("Parking", new Vector3(0f, 0f, -198f), new Vector2(200f, 46f), 6, 2, 3),
                    JunkZone("Quarantine", new Vector3(0f, 0f, -148f), new Vector2(200f, 44f), 12, 2, 4),
                    JunkZone("Reception", new Vector3(0f, 0f, -104f), new Vector2(140f, 22f), 6, 2, 3),
                    JunkZone("WardsSouth", new Vector3(0f, 0f, -72f), new Vector2(140f, 38f), 14, 2, 4),
                    JunkZone("WardsMid", new Vector3(0f, 0f, -30f), new Vector2(140f, 36f), 14, 2, 4),
                    JunkZone("Operating", new Vector3(0f, 0f, 12f), new Vector2(140f, 38f), 10, 2, 4),
                    JunkZone("WestYard", new Vector3(-88f, 0f, -45f), new Vector2(30f, 150f), 6, 2, 3),
                    JunkZone("EastYard", new Vector3(88f, 0f, -45f), new Vector2(30f, 150f), 6, 2, 3),
                    JunkZone("Courtyard", new Vector3(0f, 0f, 78f), new Vector2(76f, 80f), 8, 2, 4),
                    JunkZone("Morgue", new Vector3(73f, 0f, 60f), new Vector2(52f, 38f), 3, 1, 2),
                    JunkZone("Boiler", new Vector3(73f, 0f, 102f), new Vector2(52f, 30f), 4, 2, 3),
                    JunkZone("Infectious", new Vector3(-72f, 0f, 78f), new Vector2(54f, 74f), 16, 2, 4),
                    JunkZone("Lab", new Vector3(-38f, 0f, 156f), new Vector2(112f, 54f), 10, 2, 4),
                    JunkZone("StashYard", new Vector3(31f, 0f, 156f), new Vector2(18f, 60f), 3, 1, 3),
                    JunkZone("Helipad", new Vector3(0f, 0f, 208f), new Vector2(200f, 30f), 6, 2, 3),
                },
                ZoneActiveRadius = 55f,
                ZombieIds = new[] { "walker", "runner", "police" },
                NavMeshSize = new Vector3(HospHalfWidth * 2f + 4f, 10f, HospHalfLength * 2f + 4f),
                TestContent = false,
                BuildBoss = ctx =>
                {
                    AssignBodyBags(ctx);
                    return BuildBossScreamer(ctx, fleePoints);
                },
            });
        }

        /// <summary>Материалы Больницы.</summary>
        private class HospMaterials
        {
            public Material Asphalt, Floor, Outer, Inner, Bed, Metal, Shelf, Desk, Fence, Ambulance, Stripe, Tent, Sandbag,
                Army, Grass, Trunk, Crown, Wood, Stone, Water, Tile, Steel, Bag, Boiler, Generator, LampOff, LampOn, Lab,
                Curtain, Oxygen, Barrel, Explosion, Hazard, Gold, Pad, Mark, Heli, Drum, BarBack, BarFill;
            public Material[] Cars;
        }

        private static void BuildHospitalEnvironment(EnvContext ctx, List<Vector3> fleePoints)
        {
            var environment = new GameObject("Environment").transform;
            var m = new HospMaterials
            {
                Asphalt = GetOrCreateMaterial("Hosp_Asphalt", new Color(0.30f, 0.31f, 0.32f)),
                Floor = GetOrCreateMaterial("Hosp_Floor", new Color(0.74f, 0.78f, 0.76f)),
                Outer = GetOrCreateMaterial("Hosp_OuterWall", new Color(0.82f, 0.80f, 0.74f)),
                Inner = GetOrCreateMaterial("Hosp_InnerWall", new Color(0.62f, 0.75f, 0.72f)),
                Bed = GetOrCreateMaterial("Hosp_Bed", new Color(0.90f, 0.90f, 0.92f)),
                Metal = GetOrCreateMaterial("Hosp_Metal", new Color(0.55f, 0.58f, 0.62f)),
                Shelf = GetOrCreateMaterial("Hosp_PharmacyShelf", new Color(0.35f, 0.65f, 0.45f)),
                Desk = GetOrCreateMaterial("Hosp_Desk", new Color(0.50f, 0.38f, 0.26f)),
                Fence = GetOrCreateMaterial("Hosp_Fence", new Color(0.35f, 0.33f, 0.32f)),
                Ambulance = GetOrCreateMaterial("Hosp_Ambulance", new Color(0.95f, 0.95f, 0.93f)),
                Stripe = GetOrCreateMaterial("Hosp_RedStripe", new Color(0.80f, 0.12f, 0.10f)),
                Tent = GetOrCreateMaterial("Hosp_ArmyTent", new Color(0.36f, 0.42f, 0.28f)),
                Sandbag = GetOrCreateMaterial("Junk_Sandbag", new Color(0.55f, 0.48f, 0.34f)),
                Army = GetOrCreateMaterial("Hosp_ArmyTruck", new Color(0.30f, 0.36f, 0.22f)),
                Grass = GetOrCreateMaterial("Hosp_Grass", new Color(0.36f, 0.46f, 0.26f)),
                Trunk = GetOrCreateMaterial("Hosp_Trunk", new Color(0.36f, 0.26f, 0.18f)),
                Crown = GetOrCreateMaterial("Hosp_Crown", new Color(0.30f, 0.44f, 0.22f)),
                Wood = GetOrCreateMaterial("Junk_Wood", new Color(0.45f, 0.32f, 0.20f)),
                Stone = GetOrCreateMaterial("Junk_Concrete", new Color(0.52f, 0.52f, 0.50f)),
                Water = GetOrCreateUnlitMaterial("Hosp_FountainWater", new Color(0.28f, 0.38f, 0.36f)),
                Tile = GetOrCreateMaterial("Hosp_MorgueTile", new Color(0.66f, 0.72f, 0.74f)),
                Steel = GetOrCreateMaterial("Meat_Steel", new Color(0.45f, 0.48f, 0.52f)),
                Bag = GetOrCreateMaterial("Hosp_BodyBag", new Color(0.12f, 0.12f, 0.13f)),
                Boiler = GetOrCreateMaterial("Meat_Boiler", new Color(0.36f, 0.30f, 0.26f)),
                Generator = GetOrCreateMaterial("Hosp_Generator", new Color(0.85f, 0.62f, 0.12f)),
                LampOff = GetOrCreateUnlitMaterial("Hosp_LampOff", new Color(0.22f, 0.22f, 0.20f)),
                LampOn = GetOrCreateUnlitMaterial("Hosp_LampOn", new Color(1f, 0.93f, 0.7f)),
                Lab = GetOrCreateMaterial("Hosp_LabWall", new Color(0.78f, 0.84f, 0.88f)),
                Curtain = GetOrCreateTransparentMaterial("Hosp_Curtain", new Color(0.86f, 0.92f, 0.9f, 0.62f)),
                Oxygen = GetOrCreateMaterial("Hosp_Oxygen", new Color(0.30f, 0.52f, 0.78f)),
                Barrel = GetOrCreateMaterial("Junk_Barrel", new Color(0.70f, 0.18f, 0.12f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
                Gold = GetOrCreateUnlitMaterial("Junk_Key", new Color(1f, 0.85f, 0.25f)),
                Pad = GetOrCreateMaterial("Hosp_Helipad", new Color(0.40f, 0.42f, 0.44f)),
                Mark = GetOrCreateUnlitMaterial("Hosp_HelipadMark", new Color(0.95f, 0.85f, 0.3f)),
                Heli = GetOrCreateMaterial("Hosp_Helicopter", new Color(0.32f, 0.36f, 0.26f)),
                Drum = GetOrCreateMaterial("Hosp_FuelDrum", new Color(0.40f, 0.42f, 0.36f)),
                BarBack = GetOrCreateUnlitMaterial("Hosp_BarBack", new Color(0.08f, 0.07f, 0.06f)),
                BarFill = GetOrCreateUnlitMaterial("Hosp_BarFill", new Color(1f, 0.8f, 0.2f)),
                Cars = new[]
                {
                    GetOrCreateMaterial("Junk_CarBlue", new Color(0.25f, 0.33f, 0.45f)),
                    GetOrCreateMaterial("Junk_CarRed", new Color(0.55f, 0.18f, 0.16f)),
                    GetOrCreateMaterial("Junk_CarGray", new Color(0.50f, 0.50f, 0.48f)),
                },
            };

            var rng = new System.Random(3033); // одинаковая карта у обоих

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(HospHalfWidth * 0.2f, 1f, HospHalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = m.Asphalt;
            ground.isStatic = true;

            float w = HospHalfWidth, l = HospHalfLength;
            CreateBox("Fence_North", new Vector3(0f, 1.25f, l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_South", new Vector3(0f, 1.25f, -l), new Vector3(w * 2f + 1f, 2.5f, 1f), m.Fence, environment);
            CreateBox("Fence_East", new Vector3(w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);
            CreateBox("Fence_West", new Vector3(-w, 1.25f, 0f), new Vector3(1f, 2.5f, l * 2f + 1f), m.Fence, environment);

            var crates = new Counter();
            var lamps = new List<Renderer>();
            BuildHospParking(environment, ctx, m, rng, crates);
            BuildHospQuarantine(environment, ctx, m, rng, crates);
            BuildHospMainBuilding(environment, ctx, m, rng, crates, lamps, fleePoints);
            BuildHospYards(environment, ctx, m, rng, crates);
            BuildHospCourtyard(environment, ctx, m, rng, crates);
            BuildHospMorgue(environment, ctx, m, rng, crates);
            BuildHospInfectious(environment, ctx, m, rng, crates);
            BuildHospLab(environment, ctx, m, rng, crates);
            StashGate stash = BuildHospStash(environment, ctx, m, lamps);
            BuildHospBoiler(environment, ctx, m, crates, stash, lamps);
            BuildHospHelipad(environment, ctx, m, crates);

            // Перегородки между полосами районов
            Transform dividers = new GameObject("Dividers").transform;
            dividers.SetParent(environment, false);
            CreateWallAlongX(dividers, "Divider_Camp", -172f, -w, w, new[] { (-60f, 8f), (0f, 10f), (60f, 8f) }, m.Sandbag, 1.6f);
            CreateWallAlongX(dividers, "Divider_Building", -124f, -w, w,
                new[] { (-88f, 8f), (-40f, 6f), (0f, 10f), (40f, 6f), (88f, 8f) }, m.Fence, 2.2f);
            CreateWallAlongX(dividers, "Divider_North", 122f, -w, w,
                new[] { (-70f, 6f), (-20f, 6f), (31f, 10f), (90f, 6f) }, m.Fence, 2.2f);
            CreateWallAlongX(dividers, "Divider_Helipad", 190f, -w, w, new[] { (-60f, 8f), (0f, 8f), (31f, 10f) }, m.Fence, 2.2f);

            CreateTestLoot(ctx, new (string, int, Vector3)[]
            {
                ("rifle", 1, new Vector3(-3f, 0.35f, -212f)),
                ("ammo_rifle", 40, new Vector3(-4.5f, 0.35f, -212f)),
                ("ammo_rifle_ap", 20, new Vector3(-6f, 0.35f, -212f)),
                ("shotgun", 1, new Vector3(3f, 0.35f, -212f)),
                ("ammo_shotgun", 24, new Vector3(4.5f, 0.35f, -212f)),
                ("grenade", 3, new Vector3(6f, 0.35f, -212f)),
                ("medkit", 3, new Vector3(0f, 0.35f, -210.5f)),
                ("helmet_scavenger", 1, new Vector3(-3f, 0.35f, -209f)),
                ("armor_scavenger", 1, new Vector3(-1f, 0.35f, -209f)),
                ("pants_scavenger", 1, new Vector3(1f, 0.35f, -209f)),
                ("boots_scavenger", 1, new Vector3(3f, 0.35f, -209f)),
            });
            DressHospital(environment); // модели, полы, свет (HospitalModels.cs); кубики остаются коллайдерами
            Debug.Log("[Survival Life] Больница: ящиков " + crates.Value + ", ламп " + lamps.Count + ", точек Крикуна " +
                      fleePoints.Count + ".");
        }

        // ---------- Парковка скорых (старт, z −225…−172) ----------

        private static void BuildHospParking(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Parking");
            int index = 0;
            foreach (float z in new[] { -200f, -190f })
            {
                for (float x = -95f; x <= 95f; x += 7f)
                {
                    if (Mathf.Abs(x) < 14f || rng.NextDouble() < 0.3)
                    {
                        continue; // проезд к входу и пустые места
                    }
                    CreateCar(d, new Vector3(x, 0f, z), ((float)rng.NextDouble() - 0.5f) * 16f, m.Cars[index % m.Cars.Length],
                        false, 300 + index);
                    index++;
                }
            }
            // Скорые у въезда в лагерь (одна с открытыми дверями — внутри ящик)
            CreateAmbulance(d, ctx, crates, "Ambulance_1", new Vector3(-9f, 0f, -182f), 15f, m, false);
            CreateAmbulance(d, ctx, crates, "Ambulance_2", new Vector3(9f, 0f, -184f), -20f, m, true);
            CreateAmbulance(d, ctx, crates, "Ambulance_3", new Vector3(-40f, 0f, -178f), 80f, m, false);
            CreateAmbulance(d, ctx, crates, "Ambulance_4", new Vector3(45f, 0f, -180f), -70f, m, true);
            JunkCrate(d, ctx, crates, new Vector3(-70f, 0f, -208f));
            JunkCrate(d, ctx, crates, new Vector3(64f, 0f, -210f));
            JunkCrate(d, ctx, crates, new Vector3(25f, 0f, -196f));
        }

        private static void CreateAmbulance(Transform parent, EnvContext ctx, Counter crates, string name, Vector3 position,
            float angle, HospMaterials m, bool open)
        {
            var amb = new GameObject(name).transform;
            amb.SetParent(parent, false);
            amb.localPosition = position;
            amb.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (open)
            {
                // Кузов открыт сзади (с севера): внутри носилки и ящик
                CreateRoomWalls(amb, 2.4f, 4.4f, 2.4f, 1, 1.8f, m.Ambulance);
                CreateBox("Cab", new Vector3(0f, 1.1f, -3f), new Vector3(2.3f, 2.2f, 1.6f), m.Ambulance, amb);
                JunkCrate(amb, ctx, crates, new Vector3(0f, 0f, -0.8f));
            }
            else
            {
                CreateBox("Body", new Vector3(0f, 1.3f, 0f), new Vector3(2.4f, 2.4f, 5.5f), m.Ambulance, amb);
            }
            GameObject stripe = CreateBox("Stripe", new Vector3(0f, 1.3f, open ? -0.8f : 0f),
                new Vector3(2.45f, 0.35f, open ? 6f : 5.55f), m.Stripe, amb);
            Object.DestroyImmediate(stripe.GetComponent<Collider>());
        }

        // ---------- Военный карантинный лагерь (z −170…−126) ----------

        private static void BuildHospQuarantine(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Quarantine");
            // КПП посередине: будка и мешки
            var booth = new GameObject("Checkpoint").transform;
            booth.SetParent(d, false);
            booth.localPosition = new Vector3(-9f, 0f, -164f);
            CreateRoomWalls(booth, 4f, 4f, 2.6f, 3, 1.6f, m.Army);
            JunkCrate(booth, ctx, crates, Vector3.zero);
            CreateSandbagWall(d, new Vector3(8f, 0f, -166f), 6f, 0f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(-22f, 0f, -150f), 8f, 90f, m.Sandbag);
            CreateSandbagWall(d, new Vector3(22f, 0f, -146f), 8f, 90f, m.Sandbag);

            // Палатки: часть открыта (внутри койки и ящик)
            var tents = new[]
            {
                new Vector3(-80f, 0f, -150f), new Vector3(-62f, 0f, -140f), new Vector3(-44f, 0f, -156f),
                new Vector3(44f, 0f, -156f), new Vector3(62f, 0f, -140f), new Vector3(80f, 0f, -152f),
                new Vector3(-80f, 0f, -135f), new Vector3(80f, 0f, -135f),
            };
            for (int i = 0; i < tents.Length; i++)
            {
                CreateArmyTent(d, ctx, crates, "Tent_" + (i + 1), tents[i], m, i % 2 == 0);
            }
            // Армейские грузовики
            CreateTruck(d, "ArmyTruck_1", new Vector3(-30f, 0f, -136f), 80f, m.Army, m.Army);
            CreateTruck(d, "ArmyTruck_2", new Vector3(32f, 0f, -162f), -95f, m.Army, m.Army);
            // Кислородные баллоны у медпункта лагеря (взрываются)
            CreateOxygenCluster(d, new Vector3(-50f, 0f, -131f), m);
            CreateOxygenCluster(d, new Vector3(56f, 0f, -168f), m);
            for (int i = 0; i < 5; i++)
            {
                var p = new Vector3(-95f + rng.Next(38) * 5f, 0f, -168f + (float)rng.NextDouble() * 38f);
                if (Mathf.Abs(p.x) < 16f)
                {
                    continue;
                }
                JunkCrate(d, ctx, crates, p);
            }
        }

        private static void CreateArmyTent(Transform parent, EnvContext ctx, Counter crates, string name, Vector3 position,
            HospMaterials m, bool open)
        {
            var tent = new GameObject(name).transform;
            tent.SetParent(parent, false);
            tent.localPosition = position;
            if (open)
            {
                CreateRoomWalls(tent, 6f, 8f, 2f, 0, 2.2f, m.Tent);
                CreateBox("Cot_L", new Vector3(-1.8f, 0.3f, 1f), new Vector3(0.9f, 0.6f, 2f), m.Army, tent);
                CreateBox("Cot_R", new Vector3(1.8f, 0.3f, 1f), new Vector3(0.9f, 0.6f, 2f), m.Army, tent);
                JunkCrate(tent, ctx, crates, new Vector3(0f, 0f, 2.6f));
            }
            else
            {
                CreateBox("Body", new Vector3(0f, 1f, 0f), new Vector3(6f, 2f, 8f), m.Tent, tent);
            }
            // Скаты крыши (только вид)
            foreach (float side in new[] { -1f, 1f })
            {
                GameObject roof = CreateBox("Roof_" + side, new Vector3(side * 1.6f, 2.5f, 0f), new Vector3(3.6f, 0.1f, 8.4f), m.Tent, tent);
                roof.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 28f);
                Object.DestroyImmediate(roof.GetComponent<Collider>());
            }
        }

        // ---------- Главный корпус: приёмный покой, коридоры, палаты, операционный блок (z −116…32) ----------

        private static void BuildHospMainBuilding(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates, List<Renderer> lamps, List<Vector3> fleePoints)
        {
            Transform reception = JunkDistrict(environment, "Reception");
            Transform wards = JunkDistrict(environment, "Wards");

            GameObject floor = CreateBox("BuildingFloor", new Vector3(0f, 0.005f, (BldSouth + BldNorth) * 0.5f),
                new Vector3(BldEast - BldWest, 0.01f, BldNorth - BldSouth), m.Floor, wards);
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            // Наружные стены: главный вход, боковые входы, выходы поперечных коридоров на задние дворы
            CreateWallAlongX(wards, "Wall_South", BldSouth, BldWest, BldEast, new[] { (0f, 8f), (-40f, 4f), (40f, 4f) }, m.Outer);
            CreateWallAlongX(wards, "Wall_North", BldNorth, BldWest, BldEast, new[] { (0f, 6f), (-54f, 4f), (54f, 4f) }, m.Outer);
            var sideGaps = new[] { (-104f, 4f), (-51f, 4f), (-10f, 4f) };
            CreateWallAlongZ(wards, "Wall_West", BldWest, BldSouth, BldNorth, sideGaps, m.Outer);
            CreateWallAlongZ(wards, "Wall_East", BldEast, BldSouth, BldNorth, sideGaps, m.Outer);

            // Приёмный покой
            CreateBox("Desk_L", new Vector3(-12f, 0.55f, -100f), new Vector3(9f, 1.1f, 1.2f), m.Desk, reception);
            CreateBox("Desk_R", new Vector3(12f, 0.55f, -100f), new Vector3(9f, 1.1f, 1.2f), m.Desk, reception);
            foreach (float x in new[] { -60f, -50f, -36f, -26f, 26f, 36f, 50f, 60f })
            {
                CreateBox("Chairs_" + x, new Vector3(x, 0.4f, -108f), new Vector3(5f, 0.8f, 0.7f), m.Metal, reception);
            }
            CreateOxygenCluster(reception, new Vector3(-66f, 0f, -97f), m);
            JunkCrate(reception, ctx, crates, new Vector3(-12f, 0f, -98f));
            JunkCrate(reception, ctx, crates, new Vector3(14f, 0f, -98f));
            JunkCrate(reception, ctx, crates, new Vector3(64f, 0f, -110f));
            var corridorGaps = new List<(float, float)>();
            foreach (var c in HospCorridors)
            {
                corridorGaps.Add((c.x, c.half * 2f));
            }
            CreateWallAlongX(wards, "Wall_Reception", BldReceptionZ, BldWest, BldEast, corridorGaps.ToArray(), m.Inner);

            // Палаты: 10 колонок между коридорами × 3 крыла (между поперечными коридорами) × 3 палаты
            var columns = new (float min, float max, int door)[]
            {
                (BldWest + 0.4f, -56f, 3), (-52f, -40f, 2), (-40f, -29f, 3), (-25f, -13.75f, 2), (-13.75f, -2.5f, 3),
                (2.5f, 13.75f, 2), (13.75f, 25f, 3), (29f, 40f, 2), (40f, 52f, 3), (56f, BldEast - 0.4f, 2),
            };
            var wings = new (float min, float max)[] { (BldReceptionZ + 0.4f, -53f), (-49f, -12f), (-8f, BldNorth - 0.4f) };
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
                        // Стены соседних палат вплотную (без щелей между палатами)
                        float sizeX = columns[c].max - columns[c].min - 0.3f;
                        float sizeZ = depth - 0.3f;
                        bool operating = wing == 2 && c >= 3 && c <= 6;
                        var room = new GameObject((operating ? "Operating_" : "Room_") + (++roomIndex)).transform;
                        room.SetParent(wards, false);
                        room.localPosition = center;
                        int door = columns[c].door;
                        CreateRoomWalls(room, sizeX, sizeZ, HospWallHeight - 0.5f, door, 2.4f, m.Inner);
                        fleePoints.Add(center);
                        if (!operating && rng.NextDouble() < 0.25)
                        {
                            // Кладовая: стеллажи вдоль стен
                            room.name = "Storage_" + roomIndex;
                            float side = door == 2 ? 1f : -1f;
                            CreateBox("Shelf_Back", new Vector3(side * (sizeX * 0.5f - 0.7f), 1f, 0f),
                                new Vector3(0.8f, 2f, sizeZ - 2f), m.Shelf, room);
                            CreateBox("Shelf_Mid", new Vector3(0f, 1f, -sizeZ * 0.25f), new Vector3(sizeX * 0.45f, 2f, 0.8f), m.Shelf, room);
                            if (rng.NextDouble() < 0.4)
                            {
                                JunkCrate(room, ctx, crates, new Vector3(-side * 1.5f, 0f, sizeZ * 0.5f - 1.5f));
                            }
                            continue;
                        }
                        if (operating)
                        {
                            CreateBox("OperatingTable", new Vector3(0f, 0.5f, 0f), new Vector3(1.1f, 1f, 2.4f), m.Metal, room);
                            GameObject lamp = CreateBox("SurgeryLamp", new Vector3(0f, 3f, 0f), new Vector3(1.2f, 0.2f, 1.2f), m.LampOff, room);
                            Object.DestroyImmediate(lamp.GetComponent<Collider>());
                            lamp.isStatic = false;
                            lamps.Add(lamp.GetComponent<Renderer>());
                            if (rng.NextDouble() < 0.5)
                            {
                                JunkCrate(room, ctx, crates, new Vector3(sizeX * 0.5f - 1.5f, 0f, sizeZ * 0.5f - 1.5f));
                            }
                            continue;
                        }
                        // Палата: койки вдоль стены напротив двери
                        int beds = 2 + rng.Next(2);
                        for (int b = 0; b < beds; b++)
                        {
                            float along = (b - (beds - 1) * 0.5f) * 2.6f;
                            float side = door == 2 ? 1f : -1f;
                            CreateBox("Bed_" + (b + 1), new Vector3(side * (sizeX * 0.5f - 1.6f), 0.3f, along),
                                new Vector3(2f, 0.6f, 0.9f), m.Bed, room);
                        }
                        if (rng.NextDouble() < 0.35)
                        {
                            JunkCrate(room, ctx, crates, new Vector3(0f, 0f, sizeZ * 0.5f - 1.5f));
                        }
                    }
                }
            }

            // Перекрёстки коридоров — тоже точки бегства Крикуна; каталки в коридорах — низкие укрытия
            foreach (var c in HospCorridors)
            {
                foreach (float z in HospCrossCorridors)
                {
                    fleePoints.Add(new Vector3(c.x, 0f, z));
                }
            }
            // Стыки палат (между дверями): тут стоят каталки и висят лампы — двери не загораживают
            var joints = new List<float>();
            foreach (var wing in wings)
            {
                float depth = (wing.max - wing.min) / 3f;
                joints.Add(wing.min + depth);
                joints.Add(wing.min + depth * 2f);
            }
            for (int i = 0; i < 12; i++)
            {
                var c = HospCorridors[rng.Next(HospCorridors.Length)];
                float z = joints[rng.Next(joints.Count)];
                CreateBox("Gurney_" + i, new Vector3(c.x + (rng.NextDouble() < 0.5 ? -1.2f : 1.2f), 0.45f, z),
                    new Vector3(0.8f, 0.9f, 2f), m.Metal, wards);
            }

            // Настенные лампы в коридорах (на стыках палат): тёмные, загораются от генератора в котельной
            var lampsRoot = new GameObject("WallLamps").transform;
            lampsRoot.SetParent(wards, false);
            for (int i = 0; i < HospCorridors.Length; i++)
            {
                var c = HospCorridors[i];
                foreach (float z in joints)
                {
                    // Лампа на стене слева или справа от коридора (по очереди), чуть ниже верха стены
                    float side = (i + joints.IndexOf(z)) % 2 == 0 ? -1f : 1f;
                    lamps.Add(CreateLamp(lampsRoot, new Vector3(c.x + side * (c.half - 0.12f), 3f, z),
                        new Vector3(0.2f, 0.35f, 0.9f), m.LampOff));
                }
            }
        }

        private static Renderer CreateLamp(Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject lamp = CreateBox("Lamp", position, size, material, parent);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.isStatic = false; // меняет материал
            return lamp.GetComponent<Renderer>();
        }

        // ---------- Задние дворы по бокам корпуса (x ±72…±105) ----------

        private static void BuildHospYards(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "BackYards");
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 5; i++)
                {
                    float z = -110f + i * 30f + (float)rng.NextDouble() * 8f;
                    CreateBox("Dumpster_" + side + "_" + i, new Vector3(side * 80f, 0.8f, z), new Vector3(2f, 1.6f, 4f), m.Steel, d);
                }
                for (int i = 0; i < 4; i++)
                {
                    float z = -95f + i * 34f;
                    CreateCar(d, new Vector3(side * 94f, 0f, z), 90f + ((float)rng.NextDouble() - 0.5f) * 20f,
                        m.Cars[i % m.Cars.Length], false, 400 + i + (side > 0 ? 10 : 0));
                }
                JunkCrate(d, ctx, crates, new Vector3(side * 86f, 0f, -70f));
                JunkCrate(d, ctx, crates, new Vector3(side * 78f, 0f, -20f));
                JunkCrate(d, ctx, crates, new Vector3(side * 90f, 0f, 22f));
            }
            CreateOxygenCluster(d, new Vector3(76f, 0f, -40f), m);
        }

        // ---------- Внутренний двор: сад, беседки, аллея (x −40…40, z 36…120) ----------

        private static void BuildHospCourtyard(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Courtyard");
            GameObject grass = CreateBox("Grass", new Vector3(0f, 0.01f, 78f), new Vector3(78f, 0.02f, 84f), m.Grass, d);
            Object.DestroyImmediate(grass.GetComponent<Collider>());
            // Фонтан посередине аллеи (низкий бортик — укрытие)
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Fountain";
            rim.transform.SetParent(d, false);
            rim.transform.localPosition = new Vector3(0f, 0.45f, 78f);
            rim.transform.localScale = new Vector3(7f, 0.45f, 7f);
            rim.GetComponent<Renderer>().sharedMaterial = m.Stone;
            rim.isStatic = true;
            // Капсула при таком масштабе станет шаром 7 м — меняем на низкий бокс по бортику
            Object.DestroyImmediate(rim.GetComponent<Collider>());
            rim.AddComponent<BoxCollider>().size = new Vector3(0.9f, 2f, 0.9f);
            GameObject water = CreateBox("Water", new Vector3(0f, 0.92f, 78f), new Vector3(5.6f, 0.02f, 5.6f), m.Water, d);
            Object.DestroyImmediate(water.GetComponent<Collider>());

            // Деревья по краям, аллея x = 0 свободна — длинная линия для винтовки
            for (int i = 0; i < 22; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (8f + (float)rng.NextDouble() * 28f);
                float z = 40f + (float)rng.NextDouble() * 76f;
                if (Mathf.Abs(z - 78f) < 7f && Mathf.Abs(x) < 10f)
                {
                    continue;
                }
                CreateTree(d, new Vector3(x, 0f, z), m);
            }
            // Беседки и скамейки
            foreach (var p in new[] { new Vector3(-24f, 0f, 52f), new Vector3(24f, 0f, 104f), new Vector3(-26f, 0f, 104f) })
            {
                CreateGazebo(d, p, m);
            }
            for (int i = 0; i < 8; i++)
            {
                float z = 46f + i * 9f;
                CreateBox("Bench_" + i, new Vector3(i % 2 == 0 ? -4f : 4f, 0.25f, z), new Vector3(0.6f, 0.5f, 2f), m.Wood, d);
            }
            JunkCrate(d, ctx, crates, new Vector3(-24f, 0f, 54f));
            JunkCrate(d, ctx, crates, new Vector3(25f, 0f, 102f));
            JunkCrate(d, ctx, crates, new Vector3(30f, 0f, 46f));
            CreateOxygenCluster(d, new Vector3(-8f, 0f, 38f), m);
        }

        private static void CreateTree(Transform parent, Vector3 position, HospMaterials m)
        {
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = position;
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree, false);
            trunk.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            trunk.transform.localScale = new Vector3(0.45f, 1.5f, 0.45f);
            trunk.GetComponent<Renderer>().sharedMaterial = m.Trunk;
            trunk.isStatic = true;
            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = "Crown";
            Object.DestroyImmediate(crown.GetComponent<Collider>());
            crown.transform.SetParent(tree, false);
            crown.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            crown.transform.localScale = new Vector3(3.2f, 2.6f, 3.2f);
            crown.GetComponent<Renderer>().sharedMaterial = m.Crown;
            crown.isStatic = true;
        }

        private static void CreateGazebo(Transform parent, Vector3 position, HospMaterials m)
        {
            var g = new GameObject("Gazebo").transform;
            g.SetParent(parent, false);
            g.localPosition = position;
            foreach (var p in new[] { new Vector3(-2f, 0f, -2f), new Vector3(2f, 0f, -2f), new Vector3(-2f, 0f, 2f), new Vector3(2f, 0f, 2f) })
            {
                CreateBox("Post", p + Vector3.up * 1.3f, new Vector3(0.25f, 2.6f, 0.25f), m.Wood, g);
            }
            GameObject roof = CreateBox("Roof", new Vector3(0f, 2.75f, 0f), new Vector3(5.2f, 0.3f, 5.2f), m.Desk, g);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            CreateBox("Table", new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, 1.6f), m.Wood, g);
        }

        // ---------- Морг (восток, x 46…100, z 40…80): мешки с телами ----------

        private static void BuildHospMorgue(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Morgue");
            const float x0 = 46f, x1 = 100f, z0 = 40f, z1 = 80f, h = 3.6f;
            GameObject floor = CreateBox("MorgueFloor", new Vector3((x0 + x1) * 0.5f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.Tile, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongX(d, "Morgue_S", z0, x0, x1, new[] { (73f, 3f) }, m.Outer, h);
            CreateWallAlongX(d, "Morgue_N", z1, x0, x1, new[] { (80f, 3f) }, m.Outer, h);
            CreateWallAlongZ(d, "Morgue_W", x0, z0, z1, new[] { (60f, 3f) }, m.Outer, h);
            CreateWallAlongZ(d, "Morgue_E", x1, z0, z1, new (float, float)[0], m.Outer, h);
            // Холодильные ячейки вдоль восточной стены
            for (float z = 44f; z <= 76f; z += 8f)
            {
                CreateBox("ColdDrawers", new Vector3(98.4f, 1.4f, z), new Vector3(2.4f, 2.8f, 7f), m.Steel, d);
            }
            // Секционные столы: на части — мешки
            int bag = 0;
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = new Vector3(56f + i * 8f, 0f, 52f + row * 16f);
                    CreateBox("AutopsyTable", p + Vector3.up * 0.45f, new Vector3(1f, 0.9f, 2.3f), m.Steel, d);
                    if (rng.NextDouble() < 0.6)
                    {
                        CreateBodyBag(d, "BodyBag_" + (++bag), p + new Vector3(1.4f, 0f, 0f), 0f, m.Bag);
                    }
                }
            }
            // Мешки на полу вдоль стен и в проходе
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3(50f + (float)rng.NextDouble() * 44f, 0f, 43f + (float)rng.NextDouble() * 34f);
                CreateBodyBag(d, "BodyBag_" + (++bag), p, (float)rng.NextDouble() * 180f, m.Bag);
            }
            JunkCrate(d, ctx, crates, new Vector3(50f, 0f, 76f));
            JunkCrate(d, ctx, crates, new Vector3(94f, 0f, 44f));
        }

        /// <summary>Мешок с телом: лежит на земле; живой или нет — решается в рейде (BodyBag).</summary>
        private static void CreateBodyBag(Transform parent, string name, Vector3 position, float angle, Material material)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0f, angle, 0f);
            GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bag.name = "Bag";
            Object.DestroyImmediate(bag.GetComponent<Collider>());
            bag.transform.SetParent(root, false);
            bag.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            bag.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bag.transform.localScale = new Vector3(0.55f, 0.95f, 0.4f);
            bag.GetComponent<Renderer>().sharedMaterial = material;
            root.gameObject.AddComponent<BodyBag>().SetupInEditor(bag.transform);
        }

        /// <summary>Зомби для мешков морга (префабы есть только на шаге босса).</summary>
        private static void AssignBodyBags(BossContext ctx)
        {
            ZombieAI walker = ctx.FindZombie("walker");
            foreach (BodyBag bag in Object.FindObjectsByType<BodyBag>())
            {
                bag.SetPrefabInEditor(walker);
                EditorUtility.SetDirty(bag);
            }
        }

        // ---------- Котельная с генератором (восток, x 46…100, z 86…118) ----------

        private static void BuildHospBoiler(Transform environment, EnvContext ctx, HospMaterials m, Counter crates,
            StashGate stash, List<Renderer> lamps)
        {
            Transform d = JunkDistrict(environment, "Boiler");
            const float x0 = 46f, x1 = 100f, z0 = 86f, z1 = 118f, h = 4.5f;
            CreateWallAlongX(d, "Boiler_S", z0, x0, x1, new[] { (80f, 3f) }, m.Outer, h);
            CreateWallAlongX(d, "Boiler_N", z1, x0, x1, new (float, float)[0], m.Outer, h);
            CreateWallAlongZ(d, "Boiler_W", x0, z0, z1, new[] { (102f, 4f) }, m.Outer, h);
            CreateWallAlongZ(d, "Boiler_E", x1, z0, z1, new (float, float)[0], m.Outer, h);
            foreach (float z in new[] { 93f, 110f })
            {
                GameObject boiler = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                boiler.name = "Boiler_" + z;
                boiler.transform.SetParent(d, false);
                boiler.transform.localPosition = new Vector3(60f, 2.2f, z);
                boiler.transform.localScale = new Vector3(4.5f, 2.2f, 4.5f);
                boiler.GetComponent<Renderer>().sharedMaterial = m.Boiler;
                boiler.isStatic = true;
                GameObject pipe = CreateBox("Pipe_" + z, new Vector3(75f, 4f, z), new Vector3(26f, 0.5f, 0.5f), m.Steel, d);
                Object.DestroyImmediate(pipe.GetComponent<Collider>());
            }

            // Генератор: корпус трясётся, над ним полоска запуска
            var gen = new GameObject("PowerGenerator").transform;
            gen.SetParent(d, false);
            gen.localPosition = new Vector3(86f, 0f, 102f);
            var body = new GameObject("Body").transform;
            body.SetParent(gen, false);
            CreateBox("Frame", new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 1.6f, 1.5f), m.Generator, body).isStatic = false;
            CreateBox("Engine", new Vector3(0.3f, 1.8f, 0f), new Vector3(1.2f, 0.5f, 1.1f), m.Steel, body).isStatic = false;
            GameObject exhaust = CreateBox("Exhaust", new Vector3(-0.8f, 2.2f, 0.4f), new Vector3(0.2f, 1.2f, 0.2f), m.Steel, body);
            Object.DestroyImmediate(exhaust.GetComponent<Collider>());
            exhaust.isStatic = false;
            GameObject genLamp = CreateBox("GenLamp", new Vector3(1.1f, 1.7f, 0.76f), new Vector3(0.2f, 0.2f, 0.05f), m.LampOff, body);
            Object.DestroyImmediate(genLamp.GetComponent<Collider>());
            genLamp.isStatic = false;
            lamps.Add(genLamp.GetComponent<Renderer>());

            var bar = new GameObject("StartBar").transform;
            bar.SetParent(gen, false);
            bar.localPosition = new Vector3(0f, 3.2f, 0f);
            GameObject back = CreateBox("Back", Vector3.zero, new Vector3(2.5f, 0.12f, 0.45f), m.BarBack, bar);
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.isStatic = false;
            GameObject fill = CreateBox("Fill", new Vector3(0f, 0.02f, 0f), new Vector3(2.3f, 0.12f, 0.35f), m.BarFill, bar);
            Object.DestroyImmediate(fill.GetComponent<Collider>());
            fill.isStatic = false;

            gen.gameObject.AddComponent<PowerGenerator>().SetupInEditor(stash, lamps.ToArray(), m.LampOn, body,
                bar.gameObject, fill.transform);

            // Бочки с топливом (не взрываются) и кислород у входа — опасно, если стрелять
            for (int i = 0; i < 3; i++)
            {
                CreateDrum(d, new Vector3(94f, 0f, 92f + i * 1.3f), m.Drum);
            }
            CreateOxygenCluster(d, new Vector3(52f, 0f, 113f), m);
            JunkCrate(d, ctx, crates, new Vector3(94f, 0f, 114f));
            JunkCrate(d, ctx, crates, new Vector3(70f, 0f, 90f));
        }

        private static void CreateDrum(Transform parent, Vector3 position, Material material)
        {
            GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drum.name = "FuelDrum";
            drum.transform.SetParent(parent, false);
            drum.transform.localPosition = position + Vector3.up * 0.55f;
            drum.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f);
            drum.GetComponent<Renderer>().sharedMaterial = material;
            drum.isStatic = true;
        }

        // ---------- Инфекционное отделение за карантинной плёнкой (запад, x −100…−44, z 40…116) ----------

        private static void BuildHospInfectious(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Infectious");
            const float x0 = -100f, x1 = -44f, z0 = 40f, z1 = 116f, h = 3.8f;
            GameObject floor = CreateBox("InfectiousFloor", new Vector3((x0 + x1) * 0.5f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.Floor, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongX(d, "Inf_S", z0, x0, x1, new[] { (-86f, 3.2f) }, m.Outer, h);
            CreateWallAlongX(d, "Inf_N", z1, x0, x1, new[] { (-58f, 3.2f) }, m.Outer, h);
            CreateWallAlongZ(d, "Inf_W", x0, z0, z1, new (float, float)[0], m.Outer, h);
            CreateWallAlongZ(d, "Inf_E", x1, z0, z1, new[] { (75f, 3.2f) }, m.Outer, h);
            // Плёнка во входах
            CreateCurtain(d, new Vector3(-86f, 0f, z0), 3.4f, 0f, m.Curtain);
            CreateCurtain(d, new Vector3(-58f, 0f, z1), 3.4f, 0f, m.Curtain);
            CreateCurtain(d, new Vector3(x1, 0f, 75f), 3.4f, 90f, m.Curtain);

            // Боксы: два прохода (x −86 и −58), боксы по обе стороны, спереди — плёнка вместо стены
            var columns = new (float min, float max, int front)[]
            {
                (-99.6f, -88.5f, 3), (-83.5f, -72.2f, 2), (-71.8f, -60.5f, 3), (-55.5f, -44.4f, 2),
            };
            float[] rows = { 45f, 54f, 63f, 87f, 96f, 105f };
            const float cell = 8.4f;
            foreach (var col in columns)
            {
                float cx = (col.min + col.max) * 0.5f;
                float width = col.max - col.min;
                float frontX = col.front == 3 ? col.max : col.min;
                float backX = col.front == 3 ? col.min : col.max;
                foreach (float z in rows)
                {
                    float zc = z;
                    var box = new GameObject("Box").transform;
                    box.SetParent(d, false);
                    box.localPosition = new Vector3(cx, 0f, zc);
                    CreateBox("Side_S", new Vector3(0f, 1.4f, -cell * 0.5f), new Vector3(width, 2.8f, 0.25f), m.Inner, box);
                    CreateBox("Side_N", new Vector3(0f, 1.4f, cell * 0.5f), new Vector3(width, 2.8f, 0.25f), m.Inner, box);
                    if (Mathf.Abs(backX - x0) > 1f && Mathf.Abs(backX - x1) > 1f)
                    {
                        CreateBox("Back", new Vector3(backX - cx, 1.4f, 0f), new Vector3(0.25f, 2.8f, cell), m.Inner, box);
                    }
                    CreateCurtain(box, new Vector3(frontX - cx, 0f, 0f), cell - 0.3f, 90f, m.Curtain);
                    CreateBox("Bed", new Vector3((backX - cx) * 0.55f, 0.3f, 0f), new Vector3(2f, 0.6f, 0.9f), m.Bed, box);
                    if (rng.NextDouble() < 0.22)
                    {
                        JunkCrate(box, ctx, crates, new Vector3(0f, 0f, cell * 0.5f - 1.2f));
                    }
                }
            }
            // Плёнка поперёк проходов — длинную линию не простреляешь вслепую
            foreach (float z in new[] { 58f, 75f, 100f })
            {
                CreateCurtain(d, new Vector3(-86f, 0f, z), 4.8f, 0f, m.Curtain);
                CreateCurtain(d, new Vector3(-58f, 0f, z), 4.8f, 0f, m.Curtain);
            }
        }

        /// <summary>Карантинная плёнка: мутная, проходимая, автоприцел и взгляд зомби сквозь неё не видят.</summary>
        private static void CreateCurtain(Transform parent, Vector3 position, float width, float angle, Material material)
        {
            var root = new GameObject("Curtain").transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0f, angle, 0f);
            root.gameObject.layer = QuarantineCurtain.Layer;
            var trigger = root.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.5f, 0f);
            trigger.size = new Vector3(width, 3f, 0.4f);
            // Шарнир сверху: плёнка колышется, как висящая
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(0f, 3f, 0f);
            GameObject sheet = CreateBox("Sheet", new Vector3(0f, -1.45f, 0f), new Vector3(width, 2.9f, 0.04f), material, hinge);
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.isStatic = false;
            sheet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            root.gameObject.AddComponent<QuarantineCurtain>().SetupInEditor(hinge);
        }

        // ---------- Лаборатория (x −96…18, z 128…184) ----------

        private static void BuildHospLab(Transform environment, EnvContext ctx, HospMaterials m, System.Random rng,
            Counter crates)
        {
            Transform d = JunkDistrict(environment, "Lab");
            const float x0 = -96f, x1 = 18f, z0 = 128f, z1 = 184f, corridorZ = 156f, h = 3.8f;
            GameObject floor = CreateBox("LabFloor", new Vector3((x0 + x1) * 0.5f, 0.012f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, 0.01f, z1 - z0), m.Floor, d);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            CreateWallAlongX(d, "Lab_S", z0, x0, x1, new[] { (-70f, 3f), (-20f, 3f) }, m.Outer, h);
            CreateWallAlongX(d, "Lab_N", z1, x0, x1, new[] { (-40f, 3f) }, m.Outer, h);
            CreateWallAlongZ(d, "Lab_W", x0, z0, z1, new[] { (corridorZ, 3f) }, m.Outer, h);
            CreateWallAlongZ(d, "Lab_E", x1, z0, z1, new[] { (corridorZ, 3f) }, m.Outer, h);

            LootTable labLoot = SaveLootTable("LT_Hospital_Lab", 2, 3, ctx.Items,
                ("medkit", 1, 2, 0.6f), ("bandage", 2, 3, 0.8f), ("acid_grenade", 1, 1, 0.2f), ("water", 1, 2, 0.3f),
                ("parts", 1, 2, 0.3f), ("ammo_rifle_ap", 4, 10, 0.2f), ("serum", 1, 1, 0.03f),
                ("rifle_fragment", 1, 1, 0.05f), ("assault_rifle_fragment", 1, 1, 0.05f));

            // Центральный коридор вдоль X, лаборатории по обе стороны (двери в коридор)
            int lab = 0;
            for (float x = x0 + 1f; x < x1 - 2f; x += 16.2f)
            {
                float width = Mathf.Min(16f, x1 - 0.5f - x) - 0.8f;
                float cx = x + width * 0.5f + 0.4f;
                foreach (bool south in new[] { true, false })
                {
                    float zMin = south ? z0 + 0.5f : corridorZ + 2.2f;
                    float zMax = south ? corridorZ - 2.2f : z1 - 0.5f;
                    var room = new GameObject("Lab_" + (++lab)).transform;
                    room.SetParent(d, false);
                    room.localPosition = new Vector3(cx, 0f, (zMin + zMax) * 0.5f);
                    float depth = zMax - zMin;
                    CreateRoomWalls(room, width, depth, h - 0.4f, south ? 1 : 0, 2.6f, m.Lab);
                    float back = (south ? -1f : 1f) * (depth * 0.5f - 1.2f);
                    CreateBox("Bench", new Vector3(0f, 0.45f, back), new Vector3(width - 3f, 0.9f, 1.2f), m.Bed, room);
                    CreateBox("Hood", new Vector3(width * 0.5f - 1f, 1.2f, 0f), new Vector3(1.2f, 2.4f, 2.4f), m.Metal, room);
                    CreateBox("Island", new Vector3(-1.5f, 0.45f, 0f), new Vector3(1.2f, 0.9f, 4f), m.Bed, room);
                    if (rng.NextDouble() < 0.55)
                    {
                        CreateLootCrate(crates.Next("Crate_Lab"), new Vector3(1.5f, 0.5f, -back * 0.4f),
                            ctx.Crate, labLoot, ctx.PickupPrefab, room);
                    }
                }
            }
            CreateOxygenCluster(d, new Vector3(10f, 0f, 160f), m);
        }

        // ---------- Аптека-тайник с электрозамком (x 44…102, z 130…186) ----------

        private static StashGate BuildHospStash(Transform environment, EnvContext ctx, HospMaterials m, List<Renderer> lamps)
        {
            Transform stash = JunkDistrict(environment, "Pharmacy");
            for (int i = 0; i < 3; i++)
            {
                float x = 62f + i * 12f;
                CreateBox("PharmacyShelf_" + i + "_S", new Vector3(x, 1f, 142f), new Vector3(1f, 2f, 16f), m.Shelf, stash);
                CreateBox("PharmacyShelf_" + i + "_N", new Vector3(x, 1f, 174f), new Vector3(1f, 2f, 16f), m.Shelf, stash);
            }
            var spec = new StashSpec
            {
                X0 = 44f, X1 = HospHalfWidth - 3f, Z0 = 130f, Z1 = 186f, GateZ = 158f, Height = 3.5f,
                Wall = m.Outer, Door = m.Steel, Gold = m.Gold, LampOff = m.LampOff,
                Electric = true,
                LootName = "LT_Hospital_Stash",
                Loot = new (string, int, int, float)[]
                {
                    ("medkit", 2, 3, 1f), ("bandage", 3, 6, 1f), ("serum", 1, 1, 0.2f), ("acid_grenade", 1, 2, 0.4f),
                    ("water", 2, 3, 0.4f), ("ammo_rifle_ap", 10, 20, 0.5f), ("ammo_rifle_inc", 8, 16, 0.3f),
                    ("rifle_fragment", 1, 2, 0.25f), ("assault_rifle_fragment", 1, 2, 0.25f),
                },
                Crates = new[] { new Vector3(92f, 0f, 176f), new Vector3(92f, 0f, 140f), new Vector3(68f, 0f, 158f) },
            };
            StashGate gate = BuildStashCompound(stash, ctx, new List<Vector3>(), spec);
            if (spec.LockLamp != null)
            {
                lamps.Add(spec.LockLamp);
            }
            return gate;
        }

        // ---------- Вертолётная площадка (z 192…225) ----------

        private static void BuildHospHelipad(Transform environment, EnvContext ctx, HospMaterials m, Counter crates)
        {
            Transform d = JunkDistrict(environment, "Helipad");
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pad";
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(d, false);
            pad.transform.localPosition = new Vector3(10f, 0.03f, 208f);
            pad.transform.localScale = new Vector3(24f, 0.03f, 24f);
            pad.GetComponent<Renderer>().sharedMaterial = m.Pad;
            pad.isStatic = true;
            foreach (var (pos, size) in new[]
                     {
                         (new Vector3(6f, 0.07f, 208f), new Vector3(1.2f, 0.02f, 8f)),
                         (new Vector3(14f, 0.07f, 208f), new Vector3(1.2f, 0.02f, 8f)),
                         (new Vector3(10f, 0.07f, 208f), new Vector3(7f, 0.02f, 1.2f)),
                     })
            {
                GameObject mark = CreateBox("H", pos, size, m.Mark, d);
                Object.DestroyImmediate(mark.GetComponent<Collider>());
            }

            // Разбитый вертолёт — ориентир и укрытие
            var heli = new GameObject("CrashedHelicopter").transform;
            heli.SetParent(d, false);
            heli.localPosition = new Vector3(-34f, 0f, 206f);
            heli.localRotation = Quaternion.Euler(0f, 35f, 0f);
            CreateBox("Cabin", new Vector3(0f, 1.3f, 0f), new Vector3(3.2f, 2.6f, 6.5f), m.Heli, heli);
            CreateBox("Tail", new Vector3(0f, 1.8f, 6.8f), new Vector3(0.7f, 0.7f, 7f), m.Heli, heli);
            CreateBox("Fin", new Vector3(0f, 2.6f, 10f), new Vector3(0.2f, 1.8f, 1.2f), m.Heli, heli);
            foreach (float a in new[] { 20f, 110f })
            {
                GameObject blade = CreateBox("Blade", new Vector3(0f, 2.75f, 0f), new Vector3(0.35f, 0.08f, 11f), m.Steel, heli);
                blade.transform.localRotation = Quaternion.Euler(0f, a, 4f);
                Object.DestroyImmediate(blade.GetComponent<Collider>());
            }
            GameObject fallen = CreateBox("FallenBlade", new Vector3(5f, 0.05f, -4f), new Vector3(0.35f, 0.08f, 9f), m.Steel, heli);
            fallen.transform.localRotation = Quaternion.Euler(0f, 60f, 0f);
            Object.DestroyImmediate(fallen.GetComponent<Collider>());

            CreateFuelBarrel(d, "HeliFuel_1", new Vector3(-26f, 0f, 198f), m.Barrel, m.Explosion, m.Hazard);
            CreateFuelBarrel(d, "HeliFuel_2", new Vector3(-25f, 0f, 199.3f), m.Barrel, m.Explosion, m.Hazard);
            JunkCrate(d, ctx, crates, new Vector3(-38f, 0f, 199f));
            JunkCrate(d, ctx, crates, new Vector3(40f, 0f, 216f));
            JunkCrate(d, ctx, crates, new Vector3(-80f, 0f, 212f));
            for (int i = 0; i < 4; i++)
            {
                CreateBox("Sandbags_" + i, new Vector3(-70f + i * 46f, 0.6f, 196f), new Vector3(6f, 1.2f, 1.2f), m.Sandbag, d);
            }
        }

        // ---------- Кислородные баллоны ----------

        /// <summary>Тележка с 2–3 кислородными баллонами: взрываются от выстрела, как бочки.</summary>
        private static void CreateOxygenCluster(Transform parent, Vector3 position, HospMaterials m)
        {
            CreateOxygenTank(parent, position, m);
            CreateOxygenTank(parent, position + new Vector3(0.9f, 0f, 0.3f), m);
            CreateOxygenTank(parent, position + new Vector3(0.3f, 0f, 1f), m);
        }

        private static void CreateOxygenTank(Transform parent, Vector3 position, HospMaterials m)
        {
            CreateFuelBarrel(parent, "OxygenTank", position, m.Oxygen, m.Explosion, m.Hazard);
            Transform tank = parent.GetChild(parent.childCount - 1);
            // Высокий тонкий баллон 1.6 м (коллайдер, как у бочки, до ~2.2 м — пули на ~1.5 м)
            tank.localScale = new Vector3(0.42f, 0.8f, 0.42f);
            tank.localPosition = position + Vector3.up * 0.8f;
            var col = tank.GetComponent<CapsuleCollider>();
            col.height = 2.75f;
            col.center = new Vector3(0f, 0.375f, 0f);
            col.radius = 1.2f;
        }

        /// <summary>Прозрачный материал (плёнка): URP Unlit, альфа-смешивание.</summary>
        private static Material GetOrCreateTransparentMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            {
                AssetDatabase.CreateFolder(MaterialsRoot, "Prototype");
            }
            string path = MaterialsFolder + "/M_Proto_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            material.color = color;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.SetFloat("_Cull", 0f); // видно с обеих сторон
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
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
            boss.transform.position = new Vector3(0f, s, BossStartZ);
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
            // Большая карта: крик зовёт зомби корпуса, а не всех 450 м (шум × 1.6 у зон = ~70 м)
            so.FindProperty("screamNoiseRadius").floatValue = 45f;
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
