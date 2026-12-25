using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Наполнение лабиринта Свалки (карта стен — JunkyardMaze.cs): машины с сигнализацией и с зомби внутри, завалы под взрыв с бочками,
    /// ящики в тупиках, ящики с наградой под спящей охраной, груды покрышек.
    /// Меню: Survival Life → Models → Setup Junkyard Maze — пересобирает только лабиринт в готовой сцене.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const int MazeTirePiles = 19;
        private const int MazeLegacyRandoms = 1250; // столько случайных чисел брал старый лабиринт

        [MenuItem("Survival Life/Models/Setup Junkyard Maze")]
        public static void SetupJunkyardMaze()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            Transform environment = GameObject.Find("Environment").transform;
            Transform d = JunkChild(environment, "CarMaze");
            var ctx = new EnvContext
            {
                Crate = GetOrCreateMaterial("Crate", new Color(0.70f, 0.52f, 0.30f)),
                CrateLoot = AssetDatabase.LoadAssetAtPath<LootTable>(LootTablesFolder + "/LT_Junkyard.asset"),
                PickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_ItemPickup.prefab").GetComponent<ItemPickup>(),
                Items = GetItemDatabase(),
            };
            var m = new JunkMaterials
            {
                Barrel = GetOrCreateMaterial("Junk_Barrel", new Color(0.70f, 0.18f, 0.12f)),
                Explosion = GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)),
                Hazard = GetOrCreateMaterial("Hazard", Color.white),
            };

            // Ящик у пресса остаётся: он ставится вместе с прессом
            Vector3 press = JunkChild(d, "CarPress").position;
            Transform pressCrate = d.Cast<Transform>().Where(t => t.name.StartsWith("Crate_")).OrderBy(t => (t.position - press).sqrMagnitude).First();
            int pressNumber = int.Parse(pressCrate.name.Substring(6));
            var old = d.Cast<Transform>().Where(t => t != pressCrate && (t.name == "Cars" || t.name == "Guards" ||
                t.name.StartsWith("Crate_") || t.name.StartsWith("TirePile_") || t.name.StartsWith("Maze"))).ToList();
            int first = old.Where(t => t.name.StartsWith("Crate_")).Min(t => int.Parse(t.name.Substring(6)));
            foreach (Transform t in old)
                Object.DestroyImmediate(t.gameObject);

            int kept = d.childCount;
            var crates = new Counter { Value = first - 1 };
            FillJunkMaze(d, ctx, m, crates);
            for (int i = kept, order = 0; i < d.childCount; i++, order++) // порядок как у генератора: сначала лабиринт
                d.GetChild(i).SetSiblingIndex(order);

            // Номера ящиков дальше по карте — тоже как у генератора
            int shift = crates.Value + 1 - pressNumber;
            foreach (LootContainer crate in environment.GetComponentsInChildren<LootContainer>(true))
                if (shift != 0 && crate.name.StartsWith("Crate_") && int.TryParse(crate.name.Substring(6), out int number) &&
                    (crate.transform == pressCrate || !crate.transform.IsChildOf(d)) && number >= pressNumber)
                    crate.name = "Crate_" + (number + shift);

            ApplyRaidProps(scene);
            DressJunkGround(environment);
            DressJunkLook(environment);
            Physics.SyncTransforms();
            PrebakeNavMesh(JunkyardScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Весь лабиринт, кроме крана, пресса и барьера из покрышек.</summary>
        private static void FillJunkMaze(Transform d, EnvContext ctx, JunkMaterials m, Counter crates)
        {
            var carsRoot = new GameObject("Cars").transform;
            carsRoot.SetParent(d, false);
            carsRoot.gameObject.AddComponent<NavMeshNoWalk>(); // по крышам не ходят
            var alarms = new List<Transform>();
            var blocks = new List<(Vector3 middle, float barrelSide)>();
            int cars = BuildJunkMazeCars(carsRoot, alarms, blocks);

            Material red = AlarmMaterial("M_FX_AlarmRed", "T_FX_Mist", new Color(2.2f, 0.12f, 0.08f)), amber = AlarmMaterial("M_FX_AlarmAmber", "T_FX_Flash", new Color(2.2f, 0.75f, 0.08f)),
                wave = AlarmMaterial("M_FX_AlarmWave", null, Color.white);
            foreach (Transform car in alarms)
                AddCarAlarm(car, red, amber, wave);

            var busy = new List<Vector3>();
            for (int i = 0; i < blocks.Count; i++)
            {
                Vector3 barrel = blocks[i].middle + Vector3.right * blocks[i].barrelSide;
                MakeBlastPile(CreateMazeBlock(d, "MazeBlock_" + (i + 1), blocks[i].middle));
                CreateFuelBarrel(d, "MazeBarrel_" + (i + 1), barrel, m.Barrel, m.Explosion, m.Hazard);
                // Бочка взрывается вместе с завалом: на карте проходов она съёмная, иначе после взрыва в проходе осталась бы дыра
                AddCarvingObstacle(d.Find("MazeBarrel_" + (i + 1)).gameObject, new Vector3(0f, 0f, 0f), new Vector3(1.2f, 2f, 1.2f));
                busy.Add(blocks[i].middle + Vector3.right * blocks[i].barrelSide * 0.6f);
            }

            LootTable reward = SaveLootTable("LT_Junkyard_Reward", 3, 4, ctx.Items,
                ("metal", 3, 7, 1f), ("parts", 2, 4, 0.9f), ("ammo_pistol", 10, 18, 0.7f), ("ammo_shotgun", 5, 10, 0.5f),
                ("ammo_rifle", 6, 14, 0.45f), ("medkit", 1, 1, 0.3f), ("bandage", 1, 2, 0.2f), ("grenade", 1, 2, 0.3f),
                ("molotov", 1, 1, 0.15f), ("ammo_pistol_ap", 8, 14, 0.2f), ("ammo_rifle_ap", 6, 12, 0.2f),
                ("rifle_fragment", 1, 1, 0.2f));
            var guards = new GameObject("Guards").transform;
            guards.SetParent(d, false);
            foreach (var (spot, isReward) in JunkMazeCrateSpots())
            {
                busy.Add(spot);
                CreateLootCrate(crates.Next("Crate"), spot + Vector3.up * 0.5f, ctx.Crate, isReward ? reward : ctx.CrateLoot, ctx.PickupPrefab, d);
                if (isReward)
                    AddSleepingGuards(guards, spot);
            }

            // Груды покрышек: не у ящиков, завалов, крана, пресса, калитки и мест засады рейдеров
            busy.AddRange(new[] { new Vector3(100f, 0f, -110f), new Vector3(55f, 0f, -120f), new Vector3(-65f, 0f, -95f), new Vector3(-62f, 0f, -99f),
                new Vector3(-60f, 0f, -150f), new Vector3(60f, 0f, -140f), new Vector3(0f, 0f, -100f), new Vector3(-80f, 0f, -70f), new Vector3(80f, 0f, -75f) });
            List<Vector3> tires = JunkMazeTireSpots(MazeTirePiles, busy);
            for (int i = 0; i < tires.Count; i++)
                CreateTirePile(d, "TirePile_" + (i + 1), tires[i], i * 67 % 360);
            busy.AddRange(tires);
            int carZombies = AddCarZombies(carsRoot, alarms, busy); // JunkyardCarZombies.cs
            Debug.Log("[Survival Life] Лабиринт: машин " + cars + ", с сигнализацией " + alarms.Count + ", завалов " + blocks.Count +
                      ", зомби в машинах " + carZombies + ", охраняемых тупиков " + guards.childCount + ", покрышек " + tires.Count + ".");
        }

        // ---------- Сигнализация ----------

        private static Material AlarmMaterial(string name, string texture, Color color)
        {
            Material material = EffectMaterial(name, texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(EffectsArtFolder + "/" + texture + ".png") : null);
            material.SetColor("_BaseColor", color);
            return material;
        }

        /// <summary>Красный огонёк за стеклом, поворотники по углам и сам скрипт. Места ищет лучом по модели машины.</summary>
        private static void AddCarAlarm(Transform car, Material red, Material amber, Material wave)
        {
            Transform model = car.GetChild(0);
            var lod = model.GetComponentInChildren<LODGroup>();
            Renderer view = lod ? lod.GetLODs()[0].renderers[0] : model.GetComponentInChildren<MeshRenderer>();
            var shape = new GameObject("shape").AddComponent<MeshCollider>();
            shape.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            shape.transform.localScale = view.transform.lossyScale;
            shape.sharedMesh = view.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();

            Vector3 Surface(Vector3 from, Vector3 direction)
            {
                Vector3 origin = car.TransformPoint(from), way = car.TransformDirection(direction);
                return shape.Raycast(new Ray(origin, way), out RaycastHit hit, 4f) ? hit.point : origin + way * 1.5f;
            }

            // Стекло, которое видит игровая камера (она смотрит со стороны −X и −Z)
            Vector3 toCamera = Quaternion.Euler(35f, 45f, 0f) * Vector3.back;
            float side = Vector3.Dot(car.forward, toCamera) > 0f ? 1f : -1f;
            Renderer warning = AlarmGlow(car, "AlarmLight", Surface(new Vector3(0f, 3f, side * 0.98f), Vector3.down), 0.5f, red, toCamera);

            var blinkers = new List<Renderer>();
            foreach (float x in new[] { -0.68f, 0.68f })
                foreach (float z in new[] { -1f, 1f })
                    blinkers.Add(AlarmGlow(car, "Blinker_" + (blinkers.Count + 1), Surface(new Vector3(x, 0.68f, z * 3.6f), new Vector3(0f, 0f, -z)), 1.5f, amber, toCamera));
            foreach (Renderer blinker in blinkers)
                blinker.enabled = false;
            Object.DestroyImmediate(shape.gameObject);
            car.gameObject.AddComponent<AlarmCar>().SetupInEditor(car.GetComponent<BoxCollider>(), warning, blinkers.ToArray(), wave);
        }

        private static Renderer AlarmGlow(Transform car, string name, Vector3 point, float size, Material material, Vector3 toCamera)
        {
            GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = name;
            glow.transform.SetParent(car, false);
            glow.transform.SetPositionAndRotation(point + toCamera * (size * 0.5f), Quaternion.LookRotation(-toCamera)); // не тонет в кузове
            glow.transform.localScale = Vector3.one * size;
            var view = glow.GetComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            return view;
        }

        // ---------- Завал ----------

        private static void MakeBlastPile(Transform block)
        {
            var so = new SerializedObject(block.gameObject.AddComponent<Health>());
            so.FindProperty("maxHealth").floatValue = 20f;
            so.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            so.FindProperty("aimPriority").floatValue = 0.1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            block.gameObject.AddComponent<ExplosiveOnlyTarget>();
            AddCarvingObstacle(block.gameObject, new Vector3(0f, 1.2f, 0f), new Vector3(2f, 2.4f, 4.1f));
            block.gameObject.AddComponent<BlastPile>().SetupInEditor(block.Cast<Transform>().ToArray());
        }

        private static void AddCarvingObstacle(GameObject target, Vector3 center, Vector3 size)
        {
            var obstacle = target.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carving = true;
        }

        // ---------- Охрана ----------

        /// <summary>Два ходока и толстяк вокруг ящика с наградой: толстяк на пути к ящику, ходоки по бокам.</summary>
        private static void AddSleepingGuards(Transform parent, Vector3 crate)
        {
            int column = Mathf.FloorToInt((crate.x + JunkHalfWidth) / MazeCellX), row = Mathf.FloorToInt((crate.z - MazeSouthZ) / MazeCellZ);
            Vector3 centre = MazeCentre(column, row);
            Vector3 inward = (centre - crate).normalized, across = new Vector3(-inward.z, 0f, inward.x);
            var pack = new GameObject("Guards_" + (parent.childCount + 1)).AddComponent<SleepingPack>();
            pack.transform.SetParent(parent, false);
            pack.transform.position = crate;

            SleepingPack.Sleeper Sleeper(string prefab, Vector3 offset, float turn)
            {
                Vector3 p = crate + offset;
                p.x = Mathf.Clamp(p.x, centre.x - 2.4f, centre.x + 2.4f); // машины поперёк стены выступают на два метра
                p.z = Mathf.Clamp(p.z, centre.z - 2.4f, centre.z + 2.4f);
                Vector3 look = crate - p;
                return new SleepingPack.Sleeper
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_Zombie_" + prefab + ".prefab").GetComponent<ZombieAI>(),
                    position = p - crate + Vector3.up * 0.5f,
                    yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + turn,
                };
            }

            pack.SetupInEditor(new[]
            {
                Sleeper("Brute", inward * 3f, 25f),
                Sleeper("Walker", inward * 0.9f + across * 2.4f, -20f),
                Sleeper("Walker", inward * 0.9f - across * 2.4f, 35f),
            });
        }

        // ---------- Колея ----------

        /// <summary>Следы шин через лабиринт: кратчайший путь по клеткам от центральных ворот к среднему выходу.</summary>
        private static Vector2[] JunkMazeRoute()
        {
            int goal = -1, start = Mathf.FloorToInt((3f + JunkHalfWidth) / MazeCellX);
            for (int c = 0; c < MazeColumns; c++)
                if (!MazeWallZ(c, MazeRows) && (goal < 0 || Mathf.Abs(MazeX(c) + 5f) < Mathf.Abs(MazeX(goal) + 5f)))
                    goal = c;
            var from = new Dictionary<(int c, int r), (int c, int r)> { [(start, 0)] = (start, -1) };
            var queue = new Queue<(int c, int r)>(new[] { (start, 0) });
            while (queue.Count > 0)
            {
                var (c, r) = queue.Dequeue();
                void Step(int nc, int nr, bool wall)
                {
                    if (wall || nc < 0 || nc >= MazeColumns || nr < 0 || nr >= MazeRows || from.ContainsKey((nc, nr))) return;
                    from[(nc, nr)] = (c, r);
                    queue.Enqueue((nc, nr));
                }
                Step(c + 1, r, MazeWallX(c + 1, r));
                Step(c - 1, r, MazeWallX(c, r));
                Step(c, r + 1, MazeWallZ(c, r + 1));
                Step(c, r - 1, r == 0 || MazeWallZ(c, r));
            }
            // Точки — середины проходов между клетками: повороты выходят плавными
            var points = new List<Vector2> { new Vector2(-4f, -38f), new Vector2(5f, -54f) };
            for (var cell = (c: goal, r: MazeRows - 1); cell.r >= 0; cell = from[cell])
            {
                Vector3 a = MazeCentre(cell.c, cell.r), b = MazeCentre(from[cell].c, from[cell].r);
                if (from[cell].r >= 0) points.Add(new Vector2((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f));
            }
            points.Add(new Vector2(1f, -170f));
            points.Add(new Vector2(-1f, -174f));
            points.Reverse();
            return points.ToArray();
        }
    }
}
