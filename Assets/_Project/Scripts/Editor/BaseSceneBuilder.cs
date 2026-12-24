using System.Collections.Generic;
using System.IO;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using SurvivalLife.Player;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Меню Survival Life → Create Base Prototype Scene.
    /// База: ферма с участками под постройки (большие, малые, у ограды), камера базы
    /// (перетаскивание, зум, тап по участку), экран со складом, итогом рейда и кнопкой «В рейд».
    /// Делает базу стартовой сценой игры (первой в Build Settings).
    /// </summary>
    public static class BaseSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/" + SceneNames.Base + ".unity";
        private const string TraderVanPrefab = "Assets/_Project/Art/Models/Props/Base/TraderVan.prefab";
        private const string GravePrefab = "Assets/_Project/Art/Models/Props/Base/GrandpaGrave.prefab";
        internal static readonly Vector3 GravePosition = new Vector3(-3.6f, 0f, 17.4f);

        [MenuItem("Survival Life/Create Base Prototype Scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            // В batchmode (запуск из командной строки) диалогов нет — пересоздаём без вопроса
            if (File.Exists(ScenePath) && !Application.isBatchMode &&
                !EditorUtility.DisplayDialog("Base Prototype",
                    "Сцена базы уже существует. Пересоздать её?", "Пересоздать", "Отмена"))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Material groundMat = PrototypeSceneBuilder.GetOrCreateMaterial("Ground", new Color(0.42f, 0.55f, 0.32f));
            Material wallMat = PrototypeSceneBuilder.GetOrCreateMaterial("Wall", new Color(0.55f, 0.47f, 0.38f));
            Material metalMat = PrototypeSceneBuilder.GetOrCreateMaterial("Metal", new Color(0.50f, 0.52f, 0.55f));

            ItemDatabase items = PrototypeSceneBuilder.GetItemDatabase();
            var bootstrap = new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>();
            bootstrap.SetDatabaseInEditor(items);
            bootstrap.SetLocationsInEditor(LocationsMenu.GetOrCreateDatabase());

            Material lotMat = PrototypeSceneBuilder.GetOrCreateMaterial("Lot", new Color(0.78f, 0.72f, 0.55f));
            Material buildingMat = PrototypeSceneBuilder.GetOrCreateMaterial("Building", Color.white);

            (GameObject outpostRuins, GameObject outpostWalls) = BuildFarm(groundMat, wallMat, metalMat);
            BaseCameraController cameraController = SetupCamera();
            CampController camp = BuildLots(lotMat, buildingMat, cameraController);
            BuildFence(camp);
            camp.gameObject.AddComponent<OutpostZone>().SetupInEditor(camp, outpostRuins, outpostWalls);
            var survivors = camp.gameObject.AddComponent<SurvivorController>();
            survivors.SetupInEditor(camp, SurvivorsMenu.GetOrCreateSettings());
            camp.SetSurvivorSettingsInEditor(SurvivorsMenu.GetOrCreateSettings());
            camp.SetAttackSettingsInEditor(BuildingsMenu.GetOrCreateAttackSettings());
            var expeditionController = camp.gameObject.AddComponent<ExpeditionController>();
            expeditionController.SetupInEditor(camp, SurvivorsMenu.GetOrCreateExpeditions());
            camp.gameObject.AddComponent<OutpostController>().SetupInEditor(camp, expeditionController); // аванпосты (штаб заставы)
            BuildGate(camp, survivors);
            BuildHero(cameraController, camp);
            GameObject canvas = BuildUi(camp, items, survivors);
            BuildCampLife(canvas, camp, survivors, cameraController, buildingMat);
            BuildGateLeaves(camp);
            FoldDebugButtons(canvas);
            BuildTouchControls();
            BuildPause();
            PrototypeSceneBuilder.DressBase(camp, Object.FindAnyObjectByType<DayCycle>(), cameraController); // вид: земля, поля, модели, свет

            EditorSceneManager.SaveScene(scene, ScenePath);
            MakeStartScene(ScenePath);

            Debug.Log("[Survival Life] База создана: " + ScenePath + ". Она теперь стартовая сцена. Нажми Play.");
        }

        // Ограда базы: квадрат ±FenceHalf, ворота на юге. 18.12: 16 → 22 (вдвое больше площадь, участки — по уровню Дома)
        private const float FenceHalf = 22f;
        // Земля шире базы (±GroundHalf), чтобы камера у заставы не видела края. Поля и деревья вокруг — BaseLookBuilder
        private const float GroundHalf = 160f;
        // Застава у дороги (после финала истории деда): за площадкой у ворот, ±OutpostHalfX, глубина OutpostDepth
        private const float OutpostHalfX = 14f;
        private const float OutpostDepth = 16f;
        private static float OutpostMinZ => YardMinZ - OutpostDepth;
        private const float GateHalf = 1.5f;
        // Площадка перед воротами (снаружи): торговец, гонец, гости. Ограничена баррикадой.
        private const float YardHalfX = 9f;
        private const float YardDepth = 8f;
        private static float YardMinZ => -FenceHalf - YardDepth;

        /// <summary>Ферма: земля, ограда, площадка у ворот, застава, окрестности. Возвращает развалины и частокол заставы.</summary>
        private static (GameObject ruins, GameObject walls) BuildFarm(Material ground, Material wall, Material metal)
        {
            var farm = new GameObject("Farm").transform;

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.SetParent(farm, false);
            plane.transform.localScale = new Vector3(GroundHalf * 0.2f, 1f, GroundHalf * 0.2f); // Plane 10×10 при масштабе 1
            plane.GetComponent<Renderer>().sharedMaterial = ground;

            // Забор по периметру, ворота на юге
            const float h = 0.6f;
            const float t = 0.3f;
            float len = FenceHalf * 2f;
            float sideLen = FenceHalf - GateHalf;
            PrototypeSceneBuilder.CreateBox("Fence_N", new Vector3(0f, h, FenceHalf), new Vector3(len, h * 2f, t), wall, farm);
            PrototypeSceneBuilder.CreateBox("Fence_W", new Vector3(-FenceHalf, h, 0f), new Vector3(t, h * 2f, len), wall, farm);
            PrototypeSceneBuilder.CreateBox("Fence_E", new Vector3(FenceHalf, h, 0f), new Vector3(t, h * 2f, len), wall, farm);
            PrototypeSceneBuilder.CreateBox("Fence_S_West", new Vector3(-(GateHalf + sideLen * 0.5f), h, -FenceHalf),
                new Vector3(sideLen, h * 2f, t), wall, farm);
            PrototypeSceneBuilder.CreateBox("Fence_S_East", new Vector3(GateHalf + sideLen * 0.5f, h, -FenceHalf),
                new Vector3(sideLen, h * 2f, t), wall, farm);
            // Стены ограды — невидимые (столкновения); видимый забор — модели пролётов (BuildFence)
            foreach (string fenceName in new[] { "Fence_N", "Fence_W", "Fence_E", "Fence_S_West", "Fence_S_East" })
            {
                GameObject fenceBox = farm.Find(fenceName).gameObject;
                Object.DestroyImmediate(fenceBox.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(fenceBox.GetComponent<MeshFilter>());
            }

            // Площадка перед воротами: утоптанная земля, по бокам — баррикада из брёвен; дорога уходит на юг (по ней приезжает торговец)
            Material dirt = PrototypeSceneBuilder.GetOrCreateMaterial("YardDirt", new Color(0.48f, 0.42f, 0.30f));
            Material logs = PrototypeSceneBuilder.GetOrCreateMaterial("Barricade", new Color(0.36f, 0.27f, 0.18f));
            float yardMidZ = -FenceHalf - YardDepth * 0.5f;
            GameObject yard = PrototypeSceneBuilder.CreateBox("GateYard", new Vector3(0f, 0.005f, yardMidZ),
                new Vector3(YardHalfX * 2f, 0.01f, YardDepth), dirt, farm);
            Object.DestroyImmediate(yard.GetComponent<Collider>());
            // Дорога на юг: через заставу — до края карты
            float roadLen = YardMinZ + GroundHalf; // до края земли — уходит за горизонт
            GameObject road = PrototypeSceneBuilder.CreateBox("Road", new Vector3(0f, 0.004f, YardMinZ - roadLen * 0.5f),
                new Vector3(3.2f, 0.01f, roadLen), dirt, farm);
            Object.DestroyImmediate(road.GetComponent<Collider>());
            const float bh = 0.4f;
            PrototypeSceneBuilder.CreateBox("Barricade_W", new Vector3(-YardHalfX, bh, yardMidZ),
                new Vector3(0.5f, bh * 2f, YardDepth), logs, farm);
            PrototypeSceneBuilder.CreateBox("Barricade_E", new Vector3(YardHalfX, bh, yardMidZ),
                new Vector3(0.5f, bh * 2f, YardDepth), logs, farm);
            // Южная баррикада — с проездом для дороги посередине
            const float pass = 1.8f;
            float side = YardHalfX + 0.25f - pass;
            PrototypeSceneBuilder.CreateBox("Barricade_S_West", new Vector3(-(pass + side * 0.5f), bh, YardMinZ),
                new Vector3(side, bh * 2f, 0.5f), logs, farm);
            PrototypeSceneBuilder.CreateBox("Barricade_S_East", new Vector3(pass + side * 0.5f, bh, YardMinZ),
                new Vector3(side, bh * 2f, 0.5f), logs, farm);

            (GameObject ruins, GameObject walls) = BuildOutpostYard(farm, wall, logs, dirt);

            // Старая радиовышка деда — завязка сюжета (декорация, не участок)
            PrototypeSceneBuilder.CreateBox("OldRadioTower", new Vector3(-18f, 5f, -18f), new Vector3(0.4f, 10f, 0.4f), metal, farm);
            PrototypeSceneBuilder.CreateBox("OldRadioTower_Top", new Vector3(-18f, 10.2f, -18f), new Vector3(1.4f, 0.3f, 1.4f), metal, farm);
            return (ruins, walls);
        }

        /// <summary>
        /// Застава у дороги (18.12): двор за площадкой у ворот, дорога идёт через него на юг — по ней приезжает
        /// торговец (ворота заставы на дорогу открыты). Пока история деда не закончилась — развалины старого поста,
        /// после финала — новый частокол (OutpostZone). Участки — LotSize.Outpost.
        /// Герой дальше заставы не уходит: невидимая граница (в рейд — кнопкой).
        /// </summary>
        private static (GameObject ruins, GameObject walls) BuildOutpostYard(Transform farm, Material wall, Material logs, Material dirt)
        {
            const float h = 0.7f;
            const float t = 0.35f;
            const float gateHalf = 2f; // проезд на дорогу
            float midZ = YardMinZ - OutpostDepth * 0.5f;
            GameObject floor = PrototypeSceneBuilder.CreateBox("OutpostYard", new Vector3(0f, 0.003f, midZ),
                new Vector3(OutpostHalfX * 2f, 0.01f, OutpostDepth), dirt, farm);
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            // Отрезки ограды заставы: (имя, центр, длина, вдоль X)
            float topLen = OutpostHalfX - YardHalfX;
            float southLen = OutpostHalfX - gateHalf;
            var lines = new (string name, Vector3 center, float length, bool alongX)[]
            {
                ("W", new Vector3(-OutpostHalfX, 0f, midZ), OutpostDepth, false),
                ("E", new Vector3(OutpostHalfX, 0f, midZ), OutpostDepth, false),
                ("N_West", new Vector3(-(YardHalfX + topLen * 0.5f), 0f, YardMinZ), topLen, true),
                ("N_East", new Vector3(YardHalfX + topLen * 0.5f, 0f, YardMinZ), topLen, true),
                ("S_West", new Vector3(-(gateHalf + southLen * 0.5f), 0f, OutpostMinZ), southLen, true),
                ("S_East", new Vector3(gateHalf + southLen * 0.5f, 0f, OutpostMinZ), southLen, true),
            };

            // После финала: новый частокол и открытые ворота на дорогу
            var walls = new GameObject("Outpost_Walls").transform;
            walls.SetParent(farm, false);
            foreach (var (name, center, length, alongX) in lines)
            {
                PrototypeSceneBuilder.CreateBox("Outpost_" + name, center + Vector3.up * h,
                    alongX ? new Vector3(length, h * 2f, t) : new Vector3(t, h * 2f, length), wall, walls);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                PrototypeSceneBuilder.CreateBox("Outpost_GatePost", new Vector3(side * (gateHalf + 0.1f), 1.1f, OutpostMinZ),
                    new Vector3(0.35f, 2.2f, 0.35f), logs, walls);
                // Створка распахнута наружу, на дорогу
                var hinge = new GameObject("Outpost_GateLeaf").transform;
                hinge.SetParent(walls, false);
                hinge.localPosition = new Vector3(side * gateHalf, 0f, OutpostMinZ);
                hinge.localRotation = Quaternion.Euler(0f, side * 70f, 0f);
                GameObject leaf = PrototypeSceneBuilder.CreateBox("Boards", new Vector3(-side * 0.95f, 0.75f, 0f),
                    new Vector3(1.9f, 1.4f, 0.12f), logs, hinge);
                Object.DestroyImmediate(leaf.GetComponent<Collider>());
            }

            // До финала: развалины старого поста — обломки ограды с дырами, покосившиеся (только вид)
            var ruins = new GameObject("Outpost_Ruins").transform;
            ruins.SetParent(farm, false);
            var random = new System.Random(4602);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            foreach (var (name, center, length, alongX) in lines)
            {
                for (float from = -length * 0.5f; from < length * 0.5f - 0.6f;)
                {
                    float piece = Mathf.Min(R(1f, 2.6f), length * 0.5f - from);
                    float height = R(0.35f, 1.1f);
                    float along = from + piece * 0.5f;
                    Vector3 pos = center + (alongX ? new Vector3(along, height * 0.5f, 0f) : new Vector3(0f, height * 0.5f, along));
                    GameObject chunk = PrototypeSceneBuilder.CreateBox("Ruin_" + name, pos,
                        alongX ? new Vector3(piece, height, t) : new Vector3(t, height, piece), wall, ruins);
                    Object.DestroyImmediate(chunk.GetComponent<Collider>());
                    chunk.transform.localRotation = Quaternion.Euler(alongX ? R(-14f, 14f) : 0f, R(-6f, 6f), alongX ? 0f : R(-14f, 14f));
                    from += piece + R(0.8f, 2.2f); // дыра
                }
            }

            // Граница, за которую герой не уходит (ограда заставы и край у дороги): без вида
            var bounds = new GameObject("Outpost_Bounds").transform;
            bounds.SetParent(farm, false);
            foreach (var (name, center, length, alongX) in lines)
            {
                GameObject edge = PrototypeSceneBuilder.CreateBox("Bound_" + name, center + Vector3.up,
                    alongX ? new Vector3(length, 2f, t) : new Vector3(t, 2f, length), wall, bounds);
                Object.DestroyImmediate(edge.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(edge.GetComponent<MeshFilter>());
            }
            GameObject road = PrototypeSceneBuilder.CreateBox("Bound_Road", new Vector3(0f, 1f, OutpostMinZ - 1.5f),
                new Vector3(gateHalf * 2f + 1f, 2f, t), wall, bounds);
            Object.DestroyImmediate(road.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(road.GetComponent<MeshFilter>());
            return (ruins.gameObject, walls.gameObject);
        }

        private struct LotSpec
        {
            public string Id;
            public LotSize Size;
            public Vector2 Position; // X, Z
            public Vector2 Footprint; // X, Z
            public string StartBuilding;
            /// <summary>С какого уровня Дома участок открыт (1 — сразу).</summary>
            public int HomeLevel;
            /// <summary>Застава: открывается после финала истории деда.</summary>
            public bool Finale;

            public LotSpec(string id, LotSize size, float x, float z, float sizeX, float sizeZ, string start = null,
                int homeLevel = 1, bool finale = false)
            {
                Finale = finale;
                Id = id;
                Size = size;
                Position = new Vector2(x, z);
                Footprint = new Vector2(sizeX, sizeZ);
                StartBuilding = start;
                HomeLevel = homeLevel;
            }

            public Rect Rect => new Rect(Position - Footprint * 0.5f, Footprint);
        }

        /// <summary>
        /// Раскладка участков. id идут в сохранение — существующие не переименовывать,
        /// новые участки добавлять с новыми id.
        /// Под стартовый набор построек: 4 больших (дом, склад, мастерская + запас),
        /// 8 малых (огород ×2, колодец, лазарет, генератор, радиовышка + запас),
        /// 12 у ограды (частокол ×8, турель ×4).
        /// </summary>
        private static List<LotSpec> LotLayout()
        {
            const float p = FenceHalf - 1.2f; // линия участков у ограды
            var lots = new List<LotSpec>
            {
                // Большие 8×6
                new LotSpec("lot_large_1", LotSize.Large, -8f, 9f, 8f, 6f, "house"),
                new LotSpec("lot_large_2", LotSize.Large, 4f, 9f, 8f, 6f, "storage"),
                new LotSpec("lot_large_3", LotSize.Large, -8f, 1f, 8f, 6f),
                new LotSpec("lot_large_4", LotSize.Large, 4f, 1f, 8f, 6f, homeLevel: 2),

                // Малые 4×4: колонка справа и ряд снизу
                new LotSpec("lot_small_1", LotSize.Small, 12f, 9f, 4f, 4f),
                new LotSpec("lot_small_2", LotSize.Small, 12f, 2.5f, 4f, 4f),
                new LotSpec("lot_small_3", LotSize.Small, 12f, -4f, 4f, 4f),
                new LotSpec("lot_small_4", LotSize.Small, 12f, -10f, 4f, 4f),
                new LotSpec("lot_small_5", LotSize.Small, -11f, -9f, 4f, 4f, homeLevel: 2),
                new LotSpec("lot_small_6", LotSize.Small, -5f, -9f, 4f, 4f, homeLevel: 2),
                new LotSpec("lot_small_7", LotSize.Small, 1f, -9f, 4f, 4f, homeLevel: 3),
                new LotSpec("lot_small_8", LotSize.Small, 7f, -9f, 4f, 4f, homeLevel: 3),

                // Гараж у ворот — грузовик деда (18.12), с Домом 3
                new LotSpec("lot_garage", LotSize.Garage, -8f, -4.5f, 7f, 3.6f, homeLevel: 3),

                // 18.12: ограда шире (±22) — новые участки по краям, ближние к Дому открыты сразу
                new LotSpec("lot_small_9", LotSize.Small, 0f, 16.5f, 4f, 4f),
                new LotSpec("lot_small_10", LotSize.Small, 6f, 16.5f, 4f, 4f),
                new LotSpec("lot_small_11", LotSize.Small, -17f, 9f, 4f, 4f, homeLevel: 2),
                new LotSpec("lot_small_12", LotSize.Small, -17f, 2.5f, 4f, 4f, homeLevel: 2),
                new LotSpec("lot_small_13", LotSize.Small, -17f, -4f, 4f, 4f, homeLevel: 3),
                new LotSpec("lot_small_14", LotSize.Small, 17f, 9f, 4f, 4f, homeLevel: 3),
                new LotSpec("lot_large_5", LotSize.Large, -12f, 16.5f, 8f, 6f, homeLevel: 2),
                new LotSpec("lot_large_6", LotSize.Large, 12f, -16f, 8f, 6f, homeLevel: 3),

                // Застава у дороги (после финала истории деда): по два участка по сторонам дороги
                new LotSpec("lot_outpost_1", LotSize.Outpost, -7.5f, YardMinZ - 4.5f, 8f, 5f, finale: true),
                new LotSpec("lot_outpost_2", LotSize.Outpost, 7.5f, YardMinZ - 4.5f, 8f, 5f, finale: true),
                new LotSpec("lot_outpost_3", LotSize.Outpost, -7.5f, YardMinZ - 11.5f, 8f, 5f, finale: true),
                new LotSpec("lot_outpost_4", LotSize.Outpost, 7.5f, YardMinZ - 11.5f, 8f, 5f, finale: true),
            };

            // У ограды 3×1.5 (вдоль забора). id 1–12 — как раньше (сохранения), 13–20 — новые (18.12)
            int n = 1;
            foreach (float x in new[] { -9f, -3f, 3f, 9f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, p, 3f, 1.5f));
            }
            foreach (float x in new[] { -9f, -3f, 3f, 9f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, -p, 3f, 1.5f));
            }
            // Боковые — с Домом 2 (сначала держим север и юг)
            foreach (float z in new[] { -5f, 5f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, -p, z, 1.5f, 3f, homeLevel: 2));
            }
            foreach (float z in new[] { -5f, 5f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, p, z, 1.5f, 3f, homeLevel: 2));
            }
            // Углы севера и юга — с Домом 2, края боковых — с Домом 3
            foreach (float x in new[] { -15f, 15f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, p, 3f, 1.5f, homeLevel: 2));
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, -p, 3f, 1.5f, homeLevel: 2));
            }
            foreach (float z in new[] { -13f, 13f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, -p, z, 1.5f, 3f, homeLevel: 3));
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, p, z, 1.5f, 3f, homeLevel: 3));
            }
            return lots;
        }

        /// <summary>
        /// Видимый забор по периметру из пролётов fence_&lt;уровень&gt;_&lt;вариант&gt; и столбов fence_post_&lt;уровень&gt;
        /// (ProceduralBuildings): три варианта по уровню Дома, показывает BaseFence. Ворота на юге — проём ±GateHalf.
        /// </summary>
        private static void BuildFence(CampController camp)
        {
            Transform farm = GameObject.Find("Farm").transform;
            var root = new GameObject("FenceView");
            root.transform.SetParent(farm, false);
            // Отрезки вдоль сторон: начало, конец, наружу
            var runs = new (Vector3 a, Vector3 b, Vector3 outward)[]
            {
                (new Vector3(-FenceHalf, 0f, FenceHalf), new Vector3(FenceHalf, 0f, FenceHalf), Vector3.forward),
                (new Vector3(-FenceHalf, 0f, -FenceHalf), new Vector3(-FenceHalf, 0f, FenceHalf), Vector3.left),
                (new Vector3(FenceHalf, 0f, FenceHalf), new Vector3(FenceHalf, 0f, -FenceHalf), Vector3.right),
                (new Vector3(-GateHalf, 0f, -FenceHalf), new Vector3(-FenceHalf, 0f, -FenceHalf), Vector3.back),
                (new Vector3(FenceHalf, 0f, -FenceHalf), new Vector3(GateHalf, 0f, -FenceHalf), Vector3.back),
            };
            var levelRoots = new GameObject[3];
            for (int level = 1; level <= 3; level++)
            {
                var levelRoot = new GameObject("Fence_Level" + level);
                levelRoot.transform.SetParent(root.transform, false);
                levelRoots[level - 1] = levelRoot;
                GameObject post = LoadFenceModel("fence_post_" + level);
                var posts = new HashSet<Vector2Int>();
                int span = 0;
                foreach ((Vector3 a, Vector3 b, Vector3 outward) in runs)
                {
                    float len = Vector3.Distance(a, b);
                    int count = Mathf.Max(1, Mathf.RoundToInt(len / ProceduralBuildings.FenceSpan));
                    float step = len / count;
                    Vector3 dir = (b - a) / len;
                    // Пролёт строится вдоль своей X, его +Z — наружу
                    Quaternion rot = Quaternion.LookRotation(outward);
                    for (int i = 0; i <= count; i++)
                    {
                        Vector3 p = a + dir * (i * step);
                        if (posts.Add(new Vector2Int(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f))))
                        {
                            PlaceFencePart(post, levelRoot.transform, p, rot, 1f);
                        }
                        if (i == count)
                        {
                            break;
                        }
                        int variant = (span * 7 + span / 3) % ProceduralBuildings.FenceVariants + 1;
                        span++;
                        GameObject model = LoadFenceModel($"fence_{level}_{variant}");
                        PlaceFencePart(model, levelRoot.transform, p + dir * (step / 2f), rot,
                            step / ProceduralBuildings.FenceSpan);
                    }
                }
                levelRoot.SetActive(level == 1);
            }
            var levels = new BaseFence.Level[levelRoots.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = new BaseFence.Level { parts = new[] { levelRoots[i] } };
            }
            root.AddComponent<BaseFence>().SetupInEditor(camp, levels);
        }

        private static GameObject LoadFenceModel(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingModelsMenu.Folder + "/" + name + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[Survival Life] Нет модели забора " + name + " — Survival Life → Models → Build Procedural Buildings");
            }
            return prefab;
        }

        private static void PlaceFencePart(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation, float stretch)
        {
            if (prefab == null)
            {
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = new Vector3(stretch, 1f, 1f);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static CampController BuildLots(Material lotMat, Material buildingMat, BaseCameraController cameraController)
        {
            BuildingDatabase buildings = GetBuildingDatabase();
            List<LotSpec> layout = LotLayout();
            ValidateLayout(layout);

            var campGo = new GameObject("Camp");
            var camp = campGo.AddComponent<CampController>();
            camp.SetupInEditor(cameraController, buildings);

            foreach (LotSpec spec in layout)
            {
                var lotGo = new GameObject(spec.Id);
                lotGo.transform.SetParent(campGo.transform, false);
                lotGo.transform.localPosition = new Vector3(spec.Position.x, 0f, spec.Position.y);

                GameObject plate = PrototypeSceneBuilder.CreateBox("Plate", new Vector3(0f, 0.03f, 0f),
                    new Vector3(spec.Footprint.x, 0.06f, spec.Footprint.y), lotMat, lotGo.transform);
                plate.isStatic = false; // цвет меняется при выборе

                BuildingData start = null;
                if (!string.IsNullOrEmpty(spec.StartBuilding))
                {
                    start = buildings != null ? buildings.GetById(spec.StartBuilding) : null;
                    if (start == null)
                    {
                        Debug.LogWarning("[Survival Life] Нет постройки «" + spec.StartBuilding +
                                         "» для участка " + spec.Id + ". Запусти Create Default Buildings.");
                    }
                    else if (start.lotSize != spec.Size)
                    {
                        Debug.LogWarning("[Survival Life] Постройка " + start.id + " не подходит участку " + spec.Id);
                        start = null;
                    }
                }

                var lot = lotGo.AddComponent<BuildingLot>();
                lot.SetupInEditor(spec.Id, spec.Size, spec.Footprint, plate.GetComponent<Renderer>(), buildingMat, start,
                    spec.HomeLevel, spec.Finale);
            }

            return camp;
        }

        private static void ValidateLayout(List<LotSpec> layout)
        {
            var ids = new HashSet<string>();
            for (int i = 0; i < layout.Count; i++)
            {
                if (!ids.Add(layout[i].Id))
                {
                    Debug.LogError("[Survival Life] Повторяющийся id участка: " + layout[i].Id);
                }
                Rect a = layout[i].Rect;
                bool inBase = a.xMin >= -FenceHalf && a.xMax <= FenceHalf && a.yMin >= -FenceHalf && a.yMax <= FenceHalf;
                bool inOutpost = layout[i].Finale && a.xMin >= -OutpostHalfX && a.xMax <= OutpostHalfX &&
                                 a.yMin >= OutpostMinZ && a.yMax <= YardMinZ;
                if (!inBase && !inOutpost)
                {
                    Debug.LogError("[Survival Life] Участок за оградой: " + layout[i].Id);
                }
                for (int j = i + 1; j < layout.Count; j++)
                {
                    if (a.Overlaps(layout[j].Rect))
                    {
                        Debug.LogError("[Survival Life] Участки пересекаются: " + layout[i].Id + " и " + layout[j].Id);
                    }
                }
            }
        }

        private static BuildingDatabase GetBuildingDatabase()
        {
            const string path = "Assets/_Project/Data/Buildings/BuildingDatabase.asset";
            var database = AssetDatabase.LoadAssetAtPath<BuildingDatabase>(path);
            if (database == null || database.Buildings.Count == 0)
            {
                BuildingsMenu.CreateDefaultBuildings();
                database = AssetDatabase.LoadAssetAtPath<BuildingDatabase>(path);
            }
            return database;
        }

        private static BaseCameraController SetupCamera()
        {
            Camera cam = Object.FindAnyObjectByType<Camera>();
            var controller = cam.gameObject.AddComponent<BaseCameraController>();
            controller.SetupInEditor(new Vector3(0f, 0f, 2f),
                new Vector2(-FenceHalf, OutpostMinZ), new Vector2(FenceHalf, FenceHalf), 12f);
            return controller;
        }

        // ---------- Герой ----------

        private const int IgnoreRaycastLayer = 2;

        /// <summary>
        /// Герой на базе: капсула + CharacterController + PlayerMovement (тот же, что в рейде). Оружия нет.
        /// Где появиться (ворота / дом) решает BaseHeroSpawn при старте.
        /// </summary>
        private static void BuildHero(BaseCameraController cameraController, CampController camp)
        {
            Material playerMat = PrototypeSceneBuilder.GetOrCreateMaterial("Player", new Color(0.20f, 0.45f, 0.85f));
            Material accentMat = PrototypeSceneBuilder.GetOrCreateMaterial("Accent", new Color(0.95f, 0.80f, 0.20f));

            var homePoint = new Vector3(-8f, 0f, 5f);   // перед домом (lot_large_1)
            var gatePoint = new Vector3(0f, 0f, -FenceHalf + 1.5f);

            GameObject hero = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            hero.name = "Player";
            hero.tag = "Player";
            hero.transform.position = homePoint + Vector3.up;
            hero.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Object.DestroyImmediate(hero.GetComponent<CapsuleCollider>());
            hero.GetComponent<Renderer>().sharedMaterial = playerMat;

            var controller = hero.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = Vector3.zero;

            // «Нос», чтобы было видно, куда смотрит герой
            GameObject facing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facing.name = "FacingIndicator";
            Object.DestroyImmediate(facing.GetComponent<BoxCollider>());
            facing.transform.SetParent(hero.transform, false);
            facing.transform.localPosition = new Vector3(0f, 0.5f, 0.5f);
            facing.transform.localScale = new Vector3(0.25f, 0.25f, 0.4f);
            facing.GetComponent<Renderer>().sharedMaterial = accentMat;

            hero.AddComponent<PlayerMovement>();

            // Слой Ignore Raycast: тап по участку «сквозь» героя попадает в участок
            hero.layer = IgnoreRaycastLayer;
            facing.layer = IgnoreRaycastLayer;

            var spawn = new GameObject("HeroSpawn").AddComponent<BaseHeroSpawn>();
            spawn.SetupInEditor(hero.transform, cameraController, gatePoint, homePoint);
            camp.SetHeroInEditor(hero.transform);

            var cameraSo = new SerializedObject(cameraController);
            cameraSo.FindProperty("followTarget").objectReferenceValue = hero.transform;
            cameraSo.ApplyModifiedPropertiesWithoutUndo();
            cameraController.SetupInEditor(homePoint, new Vector2(-FenceHalf, OutpostMinZ),
                new Vector2(FenceHalf, FenceHalf), 12f);
        }

        /// <summary>Экранный стик (телефон): эмулирует левый стик геймпада → PlayerMovement.</summary>
        private static void BuildTouchControls()
        {
            GameObject canvasGo = PrototypeSceneBuilder.CreateCanvas("TouchControls", 20);
            canvasGo.AddComponent<TouchControlsVisibility>();
            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var background = new GameObject("MoveStick_Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(canvasGo.transform, false);
            var bgRect = background.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.zero;
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.anchoredPosition = new Vector2(230f, 220f);
            bgRect.sizeDelta = new Vector2(280f, 280f);
            var bgImage = background.GetComponent<Image>();
            bgImage.sprite = knobSprite;
            bgImage.color = new Color(1f, 1f, 1f, 0.25f);
            bgImage.raycastTarget = false;

            var knob = new GameObject("MoveStick", typeof(RectTransform), typeof(Image), typeof(OnScreenStick));
            knob.transform.SetParent(background.transform, false);
            var knobRect = knob.GetComponent<RectTransform>();
            knobRect.anchorMin = new Vector2(0.5f, 0.5f);
            knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.anchoredPosition = Vector2.zero;
            knobRect.sizeDelta = new Vector2(130f, 130f);
            var knobImage = knob.GetComponent<Image>();
            knobImage.sprite = knobSprite;
            knobImage.color = new Color(1f, 1f, 1f, 0.6f);

            var stick = knob.GetComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 100f;
        }

        /// <summary>
        /// Ворота для гостей радиовещания: точка «Gate» у ворот изнутри (герой подходит — принять гостя)
        /// и неактивная фигура гостя снаружи (RadioBroadcast ставит копии по числу гостей).
        /// </summary>
        private static void BuildGate(CampController camp, SurvivorController survivors)
        {
            var gate = new GameObject("Gate");
            gate.transform.position = new Vector3(0f, 0f, -FenceHalf + 0.5f);
            GameObject visitor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visitor.name = "VisitorTemplate";
            Object.DestroyImmediate(visitor.GetComponent<Collider>());
            visitor.transform.SetParent(gate.transform, false);
            visitor.transform.localPosition = new Vector3(-0.6f, 1f, -2.2f);
            visitor.GetComponent<MeshRenderer>().sharedMaterial =
                PrototypeSceneBuilder.GetOrCreateMaterial("Visitor", new Color(0.85f, 0.75f, 0.35f));
            visitor.SetActive(false);
            var broadcast = camp.gameObject.AddComponent<RadioBroadcast>();
            broadcast.SetupInEditor(camp, survivors, gate.transform, visitor);
            broadcast.SetLooksInEditor(SurvivorsMenu.GetOrCreateLooks());
            // События вышки (8.3): бедствие, караван, тайник
            camp.gameObject.AddComponent<RadioEventController>().SetupInEditor(camp, survivors, broadcast,
                RadioEventsMenu.GetOrCreateSettings());

            // Торговец (8.3): фургон снаружи у ворот, виден, пока торговец здесь
            var van = new GameObject("TraderVan");
            van.transform.SetParent(gate.transform, false);
            van.transform.localPosition = new Vector3(4.5f, 0f, -4.5f);
            var vanModel = AssetDatabase.LoadAssetAtPath<GameObject>(TraderVanPrefab);
            if (vanModel != null)
            {
                // Модель — Art/Models/Props/Base/TraderVan.prefab: нос к ограде, прилавок к дороге. Без неё — кубики ниже
                PrefabUtility.InstantiatePrefab(vanModel, van.transform);
            }
            else
            {
                Material vanBody = PrototypeSceneBuilder.GetOrCreateMaterial("TraderVan", new Color(0.55f, 0.42f, 0.25f));
                Material vanCab = PrototypeSceneBuilder.GetOrCreateMaterial("TraderVanCab", new Color(0.25f, 0.3f, 0.32f));
                AddVanPart(van.transform, "Body", new Vector3(0f, 1.15f, -0.6f), new Vector3(2.2f, 1.9f, 3.2f), vanBody);
                AddVanPart(van.transform, "Cab", new Vector3(0f, 0.85f, 1.6f), new Vector3(2.1f, 1.3f, 1.3f), vanCab);
                AddVanPart(van.transform, "Awning", new Vector3(-1.5f, 2.0f, -0.6f), new Vector3(0.9f, 0.08f, 2.8f),
                    PrototypeSceneBuilder.GetOrCreateMaterial("TraderAwning", new Color(0.75f, 0.3f, 0.2f)));
            }
            // Фургон твёрдый: герой подходит к нему с площадки — открывается окно торговца
            var vanCollider = van.AddComponent<BoxCollider>();
            vanCollider.center = vanModel != null ? new Vector3(0f, 1.2f, 0.05f) : new Vector3(0f, 1f, 0.2f);
            vanCollider.size = vanModel != null ? new Vector3(2.05f, 2.4f, 5.5f) : new Vector3(2.2f, 2f, 4.6f);
            if (vanModel != null)
            {
                var goods = van.AddComponent<BoxCollider>(); // товар на земле под прилавком
                goods.center = new Vector3(-1.35f, 0.4f, -0.2f);
                goods.size = new Vector3(0.75f, 0.8f, 1.5f);
            }
            BuildTraderFigure(van.transform);
            van.SetActive(false);
            var trader = camp.gameObject.AddComponent<TraderController>();
            trader.SetupInEditor(TraderMenu.GetOrCreateSettings(), van);
            trader.SetCampInEditor(camp);

            // Рейдеры (9.1): гонец снаружи у ворот (тёмная фигура в красной повязке), виден, пока ждёт ответа
            // Модель — скин Skin_raider_envoy (Art/Models/Characters/raider_envoy.fbx): подходит с дороги и ждёт лицом
            // к воротам, по сторонам не крутится (ArrivingFigure). Нет скина — кубики ниже.
            var envoy = new GameObject("RaiderEnvoy");
            envoy.transform.SetParent(gate.transform, false);
            envoy.transform.localPosition = new Vector3(1.2f, 0f, -3f);
            Transform envoyFigure = BuildArrivingFigure(envoy.transform, "Envoy", "raider_envoy", 2.35f,
                new Vector3(-0.6f, 0f, -7f), Vector3.zero, -envoy.transform.localPosition).transform;
            AddVanPart(envoyFigure, "Body", new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 1.5f, 0.4f),
                PrototypeSceneBuilder.GetOrCreateMaterial("RaiderEnvoy", new Color(0.18f, 0.17f, 0.16f)));
            AddVanPart(envoyFigure, "Bandana", new Vector3(0f, 1.62f, 0f), new Vector3(0.42f, 0.28f, 0.42f),
                PrototypeSceneBuilder.GetOrCreateMaterial("RaiderBandana", new Color(0.7f, 0.12f, 0.1f)));
            AddVanPart(envoyFigure, "Rifle", new Vector3(0.35f, 0.9f, 0.1f), new Vector3(0.08f, 0.08f, 1.0f),
                PrototypeSceneBuilder.GetOrCreateMaterial("RaiderRifle", new Color(0.1f, 0.1f, 0.1f)));
            envoy.SetActive(false);
            camp.gameObject.AddComponent<RaiderController>().SetupInEditor(RaidersMenu.GetOrCreateSettings(), null, envoy);

            // Судьба деда (финал личной линии): могила за домом у дальней ограды — видна, если деда отпустили / не спасли
            GameObject grave = BuildGrave();
            camp.gameObject.AddComponent<GrandpaController>().SetupInEditor(camp, grave);
        }

        /// <summary>
        /// Могила деда: модель Art/Models/Props/Base/GrandpaGrave.prefab (без неё — кубики). Стоит дальше от Дома, чем раньше:
        /// камера смотрит с юго-запада, и вплотную к Дому могилу закрывала крыша. Наушников на кресте нет — их забирает Вилли.
        /// </summary>
        internal static GameObject BuildGrave()
        {
            var grave = new GameObject("GrandpaGrave");
            grave.transform.position = GravePosition;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GravePrefab);
            if (model != null)
            {
                var view = (GameObject)PrefabUtility.InstantiatePrefab(model, grave.transform);
                view.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // лицом к камере
                void Solid(Vector3 center, Vector3 size)
                {
                    var box = grave.AddComponent<BoxCollider>();
                    box.center = center;
                    box.size = size;
                }
                Solid(new Vector3(0f, 0.5f, -0.13f), new Vector3(1.55f, 1f, 2.55f));        // холмик с камнями: выше модели, чтобы на него не взбирались
                Solid(new Vector3(0f, 0.95f, 1.08f), new Vector3(1.1f, 1.9f, 0.24f));        // крест
                Solid(new Vector3(-0.97f, 0.5f, 0.85f), new Vector3(0.5f, 1f, 0.36f));      // сапоги
                var obstacle = grave.AddComponent<UnityEngine.AI.NavMeshObstacle>();         // жители обходят, как только появилась
                obstacle.carving = true;
                obstacle.center = new Vector3(-0.2f, 0.5f, -0.05f);
                obstacle.size = new Vector3(2f, 1f, 2.75f);
                var lampGo = new GameObject("Lamp");
                lampGo.transform.SetParent(grave.transform, false);
                lampGo.transform.localPosition = new Vector3(0.22f, 1f, 0.3f);
                var lamp = lampGo.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.65f, 0.3f);
                lamp.range = 3.5f;
                lamp.intensity = 2f;
                lamp.enabled = false;
                lampGo.AddComponent<SurvivalLife.Visual.NightLamp>();
            }
            else
            {
                Material earth = PrototypeSceneBuilder.GetOrCreateMaterial("GraveEarth", new Color(0.30f, 0.22f, 0.15f));
                Material cross = PrototypeSceneBuilder.GetOrCreateMaterial("GraveCross", new Color(0.45f, 0.35f, 0.22f));
                AddVanPart(grave.transform, "Mound", new Vector3(0f, 0.12f, 0f), new Vector3(1.0f, 0.25f, 1.8f), earth);
                AddVanPart(grave.transform, "Post", new Vector3(0f, 0.6f, 0.85f), new Vector3(0.12f, 1.2f, 0.12f), cross);
                AddVanPart(grave.transform, "Bar", new Vector3(0f, 0.9f, 0.85f), new Vector3(0.6f, 0.1f, 0.1f), cross);
            }
            grave.SetActive(false);
            return grave;
        }

        /// <summary>
        /// Створки ворот (на петлях у столбов) и стенка в проёме. <see cref="BaseGate"/> закрывает их на время боя
        /// (орда или налёт рейдеров), в остальное время ворота открыты наружу — можно выйти к торговцу.
        /// </summary>
        private static void BuildGateLeaves(CampController camp)
        {
            var root = new GameObject("BaseGate");
            root.transform.position = new Vector3(0f, 0f, -FenceHalf);
            // Створки и рама — процедурные модели в стиле забора (gate_leaf_/gate_frame_<уровень>), вид — по уровню Дома
            Transform left = new GameObject("Leaf_Left").transform;
            left.SetParent(root.transform, false);
            left.localPosition = new Vector3(-GateHalf, 0f, 0f);
            Transform right = new GameObject("Leaf_Right").transform;
            right.SetParent(root.transform, false);
            right.localPosition = new Vector3(GateHalf, 0f, 0f);
            var levels = new BaseFence.Level[3];
            for (int level = 1; level <= 3; level++)
            {
                GameObject leafModel = LoadFenceModel("gate_leaf_" + level);
                GameObject frameModel = LoadFenceModel("gate_frame_" + level);
                var parts = new[]
                {
                    PlaceGatePart(leafModel, left, false), PlaceGatePart(leafModel, right, true),
                    PlaceGatePart(frameModel, root.transform, false)
                };
                foreach (GameObject part in parts)
                {
                    if (part != null)
                    {
                        part.SetActive(level == 1);
                    }
                }
                levels[level - 1] = new BaseFence.Level { parts = parts };
            }
            root.AddComponent<BaseFence>().SetupInEditor(camp, levels);

            var blocker = new GameObject("GateBlocker", typeof(BoxCollider));
            blocker.transform.SetParent(root.transform, false);
            blocker.transform.localPosition = new Vector3(0f, 1f, 0f);
            blocker.GetComponent<BoxCollider>().size = new Vector3(GateHalf * 2f, 2f, 0.3f);

            root.AddComponent<BaseGate>().SetupInEditor(camp, camp.GetComponent<NightAttackController>(),
                camp.GetComponent<RaiderController>(), left, right, blocker.GetComponent<BoxCollider>(), -FenceHalf,
                new Vector3(0f, 0f, -FenceHalf + 2f));
        }

        /// <summary>
        /// Отладка базы (сброс, +ресурсы, +3 ч, +сезон) — в свёрнутом столбце слева от правых кнопок;
        /// наверху справа одна маленькая кнопка «Отладка ▾» (в релизе её нет).
        /// </summary>
        private static void FoldDebugButtons(GameObject canvas)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var tray = new GameObject("DebugTray", typeof(RectTransform));
            tray.transform.SetParent(canvas.transform, false);
            var trayRect = tray.GetComponent<RectTransform>();
            trayRect.anchorMin = trayRect.anchorMax = new Vector2(1f, 1f);
            trayRect.pivot = new Vector2(1f, 1f);
            trayRect.anchoredPosition = Vector2.zero;
            trayRect.sizeDelta = Vector2.zero;
            int row = 0;
            foreach (string name in new[] { "ResetSaveButton", "DebugResourcesButton", "DebugTimeButton", "DebugSeasonButton" })
            {
                Transform button = canvas.transform.Find(name);
                if (button == null)
                {
                    Debug.LogWarning("[Survival Life] Нет отладочной кнопки " + name);
                    continue;
                }
                button.SetParent(tray.transform, false);
                var rect = (RectTransform)button;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.anchoredPosition = new Vector2(RightColumnX - RightWidth - 30f, -140f - row * 56f);
                rect.sizeDelta = new Vector2(280f, 50f);
                row++;
            }
            Button toggle = CreateButton(canvas.transform, "DebugFoldButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(RightColumnX, -140f), new Vector2(RightWidth, 48f),
                new Color(0.2f, 0.2f, 0.2f, 0.8f), out Text label);
            label.fontStyle = FontStyle.Normal;
            canvas.AddComponent<DebugFold>().SetupInEditor(toggle, label, tray);
        }

        /// <summary>Часть ворот (модель) в локальном нуле родителя; mirror — отражение по X (правая створка).</summary>
        private static GameObject PlaceGatePart(GameObject prefab, Transform parent, bool mirror)
        {
            if (prefab == null)
            {
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            return go;
        }

        private static void AddVanPart(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // ---------- Интерфейс базы ----------
        // Раскладка (1920×1080): сверху — полоса ресурсов; слева внизу — экранный стик, над ним «Постройки» и «Склад»;
        // справа внизу — сборы и «В рейд»; по центру внизу — окно выбранной постройки;
        // меню построек — слева; итог рейда и подсказка выбора участка — по центру сверху.

        private static Color DarkPanel => new Color(0.08f, 0.08f, 0.08f, 0.82f);

        // Столбец кнопок слева (над стиком): компактные, но крупнее пальца (54 px при 1080)
        private const float LeftColumnX = 165f;
        private const float LeftColumnWidth = 250f;
        private const float LeftColumnBottom = 432f; // центр «Построек» (72 px)
        private const float LeftHeight = 54f;
        private const int LeftFont = 26;
        private static float LeftRow(int row) => LeftColumnBottom + 36f + 6f + (row - 1) * (LeftHeight + 6f) + LeftHeight * 0.5f;

        // Справа сверху, под полосой ресурсов: «Герой», «Рейдеры», «Дед»; отладка свёрнута в одну кнопку
        private const float RightColumnX = -165f;
        private const float RightWidth = 250f;
        private static float RightRow(int row) => -140f - row * (LeftHeight + 6f);

        private static GameObject BuildUi(CampController camp, ItemDatabase items, SurvivorController survivors)
        {
            GameObject canvas = PrototypeSceneBuilder.CreateCanvas("BaseUI", 10);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Text title = BuildTopBar(canvas, items, font, sprite);

            // Слева, над экранным стиком — столбец кнопок (компактный, 17.12): «Постройки» (главная) и выше
            // «Склад», «Выжившие», «Задания», «Торговец» (шаг LeftStep от LeftColumnBottom)
            Button buildButton = CreateButton(canvas.transform, "BuildMenuButton", sprite, font, 34,
                new Vector2(0f, 0f), new Vector2(LeftColumnX, LeftColumnBottom), new Vector2(LeftColumnWidth, 72f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out Text buildLabel);
            Button stashButton = CreateButton(canvas.transform, "StashButton", sprite, font, LeftFont,
                new Vector2(0f, 0f), new Vector2(LeftColumnX, LeftRow(1)), new Vector2(LeftColumnWidth, LeftHeight),
                new Color(0.45f, 0.38f, 0.28f, 0.95f), out Text stashLabel);
            Button survivorsButton = CreateButton(canvas.transform, "SurvivorsButton", sprite, font, LeftFont,
                new Vector2(0f, 0f), new Vector2(LeftColumnX, LeftRow(2)), new Vector2(LeftColumnWidth, LeftHeight),
                new Color(0.25f, 0.4f, 0.55f, 0.95f), out Text survivorsLabel);

            // Справа внизу: «В рейд», сборы — внутри кнопки мелкой строкой (куда, сколько берёшь, рюкзак)
            Button raidButton = CreateButton(canvas.transform, "RaidButton", sprite, font, 40,
                new Vector2(1f, 0f), new Vector2(-250f, 100f), new Vector2(420f, 136f),
                new Color(0.85f, 0.35f, 0.2f, 0.95f), out Text raidLabel);
            var raidLabelRect = raidLabel.rectTransform;
            raidLabelRect.anchorMin = new Vector2(0f, 0.56f);
            raidLabelRect.anchorMax = new Vector2(1f, 1f);
            raidLabelRect.sizeDelta = Vector2.zero;
            raidLabelRect.anchoredPosition = Vector2.zero;
            Text loadout = CreateText(raidButton.transform, "LoadoutText", font, 20, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(400f, 74f), new Vector2(0.5f, 0f));
            loadout.color = new Color(1f, 0.93f, 0.85f);
            loadout.supportRichText = true;
            loadout.lineSpacing = 0.95f;
            loadout.raycastTarget = false;

            // Отладка: справа под полосой ресурсов, маленькие
            Button resetButton = CreateButton(canvas.transform, "ResetSaveButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(-180f, -135f), new Vector2(280f, 50f),
                new Color(0.2f, 0.2f, 0.2f, 0.8f), out Text resetLabel);
            Button debugResourcesButton = CreateButton(canvas.transform, "DebugResourcesButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(-180f, -195f), new Vector2(280f, 50f),
                new Color(0.15f, 0.35f, 0.2f, 0.85f), out Text debugResourcesLabel);

            // Плашка «Рюкзак не разгружен» (слева под полосой ресурсов; меню построек открывается поверх)
            // 18.12: под часами и предупреждением о нападении (раньше налезала на часы)
            GameObject backpack = CreatePanel(canvas.transform, "BackpackBanner", sprite,
                new Vector2(0f, 1f), new Vector2(24f, -296f), new Vector2(520f, 64f), new Vector2(0f, 1f));
            backpack.GetComponent<Image>().color = new Color(0.75f, 0.45f, 0.1f, 0.92f);
            Text backpackText = CreateText(backpack.transform, "BackpackText", font, 28, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(495f, 56f), new Vector2(0f, 0.5f));
            backpackText.fontStyle = FontStyle.Bold;
            backpackText.horizontalOverflow = HorizontalWrapMode.Wrap; // «склад полон — …» длиннее: в две строки
            backpackText.resizeTextForBestFit = true;
            backpackText.resizeTextMinSize = 16;
            backpackText.resizeTextMaxSize = 28;
            backpack.SetActive(false);

            BuildLotPanel(canvas, camp, font, sprite);

            // «Действие» (E): справа, над сборами — под большой палец; видна, только когда герой у участка
            Button interact = CreateButton(canvas.transform, "InteractButton", sprite, font, 28,
                new Vector2(1f, 0f), new Vector2(-250f, 222f), new Vector2(420f, 84f),
                new Color(0.95f, 0.75f, 0.25f, 0.95f), out Text interactLabel);
            interactLabel.color = new Color(0.15f, 0.12f, 0.05f);
            interactLabel.lineSpacing = 0.9f;
            canvas.AddComponent<InteractButton>().SetupInEditor(camp, interact.gameObject, interact, interactLabel);
            interact.gameObject.SetActive(false);
            BuildCraftWindow(canvas, camp, font, sprite);
            BuildBuildMenu(canvas, camp, font, sprite, buildButton, buildLabel);

            // Окно склада (по центру)
            GameObject stashWindow = CreateWindow(canvas.transform, "StashWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), 600f);
            Text stash = CreateLayoutText(stashWindow.transform, "StashText", font, 30, TextAnchor.UpperLeft);
            Button stashClose = CreateButton(stashWindow.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 70f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text stashCloseLabel);
            AddLayoutHeight(stashClose.gameObject, 70f);

            // Итог рейда / приветствие (по центру сверху)
            GameObject resultWindow = CreateWindow(canvas.transform, "RaidResultWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(0.5f, 1f), 760f);
            Text result = CreateLayoutText(resultWindow.transform, "RaidResultText", font, 32, TextAnchor.UpperCenter);
            Button resultOk = CreateButton(resultWindow.transform, "OkButton", sprite, font, 32,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 70f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out Text resultOkLabel);
            AddLayoutHeight(resultOk.gameObject, 70f);

            BuildSurvivorsWindow(canvas, survivors, survivorsButton, survivorsLabel, font, sprite);
            BuildInteriorWindow(canvas, camp, font, sprite);
            BuildSurvivorGearWindow(canvas, camp, font, sprite);
            LoadoutWindow loadoutWindow = BuildLoadoutWindow(canvas, font, sprite);

            var screen = canvas.AddComponent<BaseScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("resultRoot").objectReferenceValue = resultWindow;
            so.FindProperty("resultText").objectReferenceValue = result;
            so.FindProperty("resultOkButton").objectReferenceValue = resultOk;
            so.FindProperty("resultOkLabel").objectReferenceValue = resultOkLabel;
            so.FindProperty("stashButton").objectReferenceValue = stashButton;
            so.FindProperty("stashButtonLabel").objectReferenceValue = stashLabel;
            so.FindProperty("stashRoot").objectReferenceValue = stashWindow;
            so.FindProperty("stashText").objectReferenceValue = stash;
            so.FindProperty("stashCloseButton").objectReferenceValue = stashClose;
            so.FindProperty("stashCloseLabel").objectReferenceValue = stashCloseLabel;
            so.FindProperty("loadoutText").objectReferenceValue = loadout;
            so.FindProperty("raidButton").objectReferenceValue = raidButton;
            so.FindProperty("raidButtonLabel").objectReferenceValue = raidLabel;
            so.FindProperty("resetButton").objectReferenceValue = resetButton;
            so.FindProperty("resetButtonLabel").objectReferenceValue = resetLabel;
            so.FindProperty("debugResourcesButton").objectReferenceValue = debugResourcesButton;
            so.FindProperty("debugResourcesLabel").objectReferenceValue = debugResourcesLabel;
            so.FindProperty("loadoutWindow").objectReferenceValue = loadoutWindow;
            so.FindProperty("backpackRoot").objectReferenceValue = backpack;
            so.FindProperty("backpackText").objectReferenceValue = backpackText;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
            return canvas;
        }

        /// <summary>
        /// Жизнь лагеря: сутки (свет), комнаты жилья (герой заходит), фигуры выживших (работа, сон, разговоры),
        /// облачка реплик (под всеми окнами), часы и кнопка «Выйти на улицу».
        /// </summary>
        private static void BuildCampLife(GameObject canvas, CampController camp, SurvivorController survivors,
            BaseCameraController cameraController, Material material)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Light sun = null;
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                }
            }
            var dayCycle = new GameObject("DayCycle").AddComponent<DayCycle>();
            dayCycle.SetupInEditor(SurvivorsMenu.GetOrCreateDayCycle(), sun, SurvivorsMenu.GetOrCreateSeasons());

            // Облачка реплик — первым ребёнком холста, чтобы окна были поверх
            var bubbleLayer = new GameObject("SpeechBubbles", typeof(RectTransform));
            bubbleLayer.transform.SetParent(canvas.transform, false);
            bubbleLayer.transform.SetAsFirstSibling();
            var layerRect = bubbleLayer.GetComponent<RectTransform>();
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.sizeDelta = Vector2.zero;
            var bubble = new GameObject("BubbleTemplate", typeof(RectTransform), typeof(Image));
            bubble.transform.SetParent(bubbleLayer.transform, false);
            var bubbleRect = bubble.GetComponent<RectTransform>();
            bubbleRect.anchorMin = bubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleRect.pivot = new Vector2(0.5f, 0f);
            bubbleRect.sizeDelta = new Vector2(300f, 60f);
            var bubbleImage = bubble.GetComponent<Image>();
            bubbleImage.sprite = sprite;
            bubbleImage.type = Image.Type.Sliced;
            bubbleImage.color = new Color(0.97f, 0.95f, 0.88f, 0.94f);
            bubbleImage.raycastTarget = false;
            Text bubbleText = CreateText(bubble.transform, "Text", font, 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 60f));
            StretchLabel(bubbleText);
            var textRect = bubbleText.GetComponent<RectTransform>();
            textRect.offsetMin = new Vector2(14f, 9f);
            textRect.offsetMax = new Vector2(-14f, -9f);
            bubbleText.color = new Color(0.12f, 0.1f, 0.08f);
            bubbleText.fontStyle = FontStyle.Normal;
            bubbleText.supportRichText = true;
            bubbleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bubble.SetActive(false);
            var bubbles = bubbleLayer.AddComponent<SpeechBubbles>();
            bubbles.SetupInEditor(bubbleRect);

            // Часы под полосой ресурсов слева; отладка «+3 ч» — справа под другими отладочными кнопками
            GameObject clockPanel = CreatePanel(canvas.transform, "ClockPanel", sprite,
                new Vector2(0f, 1f), new Vector2(24f, -108f), new Vector2(520f, 76f), new Vector2(0f, 1f));
            Text clock = CreateText(clockPanel.transform, "ClockText", font, 27, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(500f, 72f), new Vector2(0f, 0.5f));
            clock.supportRichText = true; // вторая строка — сезон, мельче
            Button debugTime = CreateButton(canvas.transform, "DebugTimeButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(-180f, -255f), new Vector2(280f, 50f),
                new Color(0.15f, 0.25f, 0.4f, 0.85f), out Text debugTimeLabel);
            Button debugSeason = CreateButton(canvas.transform, "DebugSeasonButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(-180f, -315f), new Vector2(280f, 50f),
                new Color(0.15f, 0.25f, 0.4f, 0.85f), out Text debugSeasonLabel);
            clockPanel.AddComponent<DayClockHud>().SetupInEditor(dayCycle, clock, debugTime, debugTimeLabel,
                debugSeason, debugSeasonLabel);
            BuildJournal(canvas, camp, clockPanel, font, sprite);

            // Ночные нападения (этап 6.2): расчёт на Camp, предупреждение под часами, отчёт утром по центру
            var attacks = camp.gameObject.AddComponent<NightAttackController>();
            attacks.SetupInEditor(camp, dayCycle, camp.GetComponent<RadioBroadcast>());
            // Предупреждение — под часами; столбец кнопок слева начинается ниже (не перекрывает)
            GameObject warning = CreateWindow(canvas.transform, "AttackWarning", sprite,
                new Vector2(0f, 1f), new Vector2(24f, -190f), new Vector2(0f, 1f), 520f);
            warning.GetComponent<Image>().color = new Color(0.35f, 0.08f, 0.06f, 0.85f);
            warning.GetComponent<Image>().raycastTarget = false;
            var warningLayout = warning.GetComponent<VerticalLayoutGroup>();
            warningLayout.padding = new RectOffset(16, 16, 8, 8);
            Text warningText = CreateLayoutText(warning.transform, "WarningText", font, 22, TextAnchor.MiddleLeft);
            warning.SetActive(false);
            // Отчёт — выше центра, чтобы не наезжать на окно постройки снизу
            GameObject report = CreateWindow(canvas.transform, "NightReportWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(0.5f, 0.5f), 760f);
            Text reportTitle = CreateLayoutText(report.transform, "ReportTitle", font, 38, TextAnchor.UpperCenter);
            Text reportText = CreateLayoutText(report.transform, "ReportText", font, 28, TextAnchor.UpperLeft);
            Button reportOk = CreateButton(report.transform, "OkButton", sprite, font, 32,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 70f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out Text reportOkLabel);
            AddLayoutHeight(reportOk.gameObject, 70f);
            report.SetActive(false);
            // Скрипт — на часах (всегда активны), окна он сам показывает и прячет
            clockPanel.AddComponent<NightAttackHud>().SetupInEditor(attacks, camp, dayCycle, warning, warningText,
                report, reportTitle, reportText, reportOk, reportOkLabel);

            BuildQuests(canvas, camp, dayCycle, font, sprite, report);
            BuildRadioEventWindow(canvas, camp, font, sprite);
            BuildTrader(canvas, camp, font, sprite);
            BuildHeroSkills(canvas, font, sprite);
            BuildConflictWindow(canvas, camp, font, sprite);
            BuildRaiders(canvas, camp, dayCycle, font, sprite);
            BuildGrandpa(canvas, camp, font, sprite);
            BuildTutorial(canvas, camp, font, sprite);
            BuildBadges(canvas, camp, font);
            BuildGoalLine(canvas, camp, font, sprite, warning.GetComponent<RectTransform>());
            BuildUnlocks(canvas, camp);

            // Выйти на улицу (пока герой в комнате)
            Button exit = CreateButton(canvas.transform, "ExitRoomButton", sprite, font, 36,
                new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(420f, 96f),
                new Color(0.75f, 0.55f, 0.2f, 0.95f), out Text exitLabel);

            var rooms = camp.gameObject.AddComponent<LivingRooms>();
            rooms.SetupInEditor(camp, cameraController, material, exit, exitLabel);

            // Фигура выжившего: капсула поменьше героя, без коллайдера (цвет — по выжившему)
            var lifeGo = new GameObject("CampLife");
            GameObject figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            figure.name = "SurvivorTemplate";
            Object.DestroyImmediate(figure.GetComponent<Collider>());
            figure.transform.SetParent(lifeGo.transform, false);
            figure.transform.localScale = Vector3.one * 0.8f;
            figure.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Face";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(figure.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.55f, 0.42f);
            head.transform.localScale = new Vector3(0.35f, 0.15f, 0.15f);
            head.GetComponent<MeshRenderer>().sharedMaterial = material;
            // Оружие в руках (видно, если выдано)
            GameObject gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gun.name = "Gun";
            Object.DestroyImmediate(gun.GetComponent<Collider>());
            gun.transform.SetParent(figure.transform, false);
            gun.transform.localPosition = new Vector3(0.45f, 0.05f, 0.35f);
            gun.transform.localScale = new Vector3(0.12f, 0.14f, 0.8f);
            gun.GetComponent<MeshRenderer>().sharedMaterial = PrototypeSceneBuilder.GetOrCreateMaterial("Gun", new Color(0.15f, 0.15f, 0.15f));
            gun.SetActive(false);
            figure.SetActive(false);

            // Посты охраны у ограды (в промежутках между участками), смотрят наружу; ночью горит фонарь
            var postsRoot = new GameObject("GuardPosts").transform;
            var postSpecs = new (Vector3 pos, float yaw)[]
            {
                (new Vector3(0f, 0f, FenceHalf - 1.4f), 0f),
                (new Vector3(FenceHalf - 1.4f, 0f, -0.8f), 90f),
                (new Vector3(0f, 0f, -FenceHalf + 1.4f), 180f),
                (new Vector3(-FenceHalf + 1.4f, 0f, 0f), 270f),
            };
            var posts = new Transform[postSpecs.Length];
            Material postMat = PrototypeSceneBuilder.GetOrCreateMaterial("GuardPost", new Color(0.42f, 0.32f, 0.2f));
            for (int i = 0; i < postSpecs.Length; i++)
            {
                var post = new GameObject("GuardPost_" + (i + 1)).transform;
                post.SetParent(postsRoot, false);
                post.SetPositionAndRotation(postSpecs[i].pos, Quaternion.Euler(0f, postSpecs[i].yaw, 0f));
                GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.name = "Deck";
                Object.DestroyImmediate(deck.GetComponent<Collider>());
                deck.transform.SetParent(post, false);
                deck.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                deck.transform.localScale = new Vector3(1.2f, 0.08f, 1.2f);
                deck.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pole.name = "Torch";
                Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.transform.SetParent(post, false);
                pole.transform.localPosition = new Vector3(-0.7f, 0.9f, 0.3f);
                pole.transform.localScale = new Vector3(0.1f, 1.8f, 0.1f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(post, false);
                lightGo.transform.localPosition = new Vector3(-0.7f, 2f, 0.3f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.65f, 0.3f);
                light.range = 6f;
                light.intensity = 3f;
                light.enabled = false;
                posts[i] = post;
            }
            var campLife = lifeGo.AddComponent<CampLife>();
            campLife.SetupInEditor(camp, survivors, dayCycle, rooms, bubbles, SurvivorsMenu.GetOrCreateChatter(), figure, posts);
            // Дед — модель Art/Models/Characters/grandpa.fbx (Survival Life → Models → Setup Skins); нет её — капсула
            campLife.SetGrandpaSkinInEditor(
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Visual.CharacterSkin>("Assets/_Project/Data/Skins/Skin_grandpa.asset"));
            // Выжившие — модели survivor_1…4, у радиовышки — радистка, на сторожевой вышке — снайпер (только вид)
            SurvivorLooks looks = SurvivorsMenu.GetOrCreateLooks();
            campLife.SetLooksInEditor(looks);
            lifeGo.AddComponent<RadioOperator>().SetupInEditor(camp, rooms, looks);
            var sniper = lifeGo.AddComponent<TowerSniper>();
            sniper.SetupInEditor(camp, looks);
            BuildNightBattle(camp, campLife, sniper);
            BuildSeasonView(dayCycle, camp, rooms);
        }

        /// <summary>
        /// Вид сезонов (6.5б): земля перекрашивается по сезону, над героем — снегопад (зима) и листопад (осень).
        /// Частицы — круглые «хлопья» (встроенная текстура частиц, альфа-отсечение), цвет — из частицы.
        /// </summary>
        private static void BuildSeasonView(DayCycle dayCycle, CampController camp, LivingRooms rooms)
        {
            const string particlePath = "Assets/_Project/Art/Materials/Prototype/M_Proto_Particle.mat";
            var particle = AssetDatabase.LoadAssetAtPath<Material>(particlePath);
            if (particle == null)
            {
                particle = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                Texture2D flake = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
                if (flake != null)
                {
                    particle.SetTexture("_BaseMap", flake);
                }
                particle.SetFloat("_AlphaClip", 1f);
                particle.SetFloat("_Cutoff", 0.35f);
                particle.EnableKeyword("_ALPHATEST_ON");
                AssetDatabase.CreateAsset(particle, particlePath);
            }

            var root = new GameObject("SeasonView");
            ParticleSystem snow = CreateWeather(root.transform, "Snow", particle, 220f, 9f, new Vector2(0.2f, 0.34f),
                new Color(1f, 1f, 1f), new Color(0.9f, 0.94f, 1f), new Vector2(-1.9f, -1.3f), 0.35f, false);
            ParticleSystem leaves = CreateWeather(root.transform, "Leaves", particle, 40f, 14f, new Vector2(0.32f, 0.5f),
                new Color(0.95f, 0.55f, 0.15f), new Color(0.75f, 0.32f, 0.1f), new Vector2(-1.1f, -0.7f), 0.8f, true);
            GameObject groundGo = GameObject.Find("Ground");
            root.AddComponent<SeasonView>().SetupInEditor(dayCycle, camp, rooms,
                groundGo != null ? groundGo.GetComponent<Renderer>() : null, snow, leaves);
        }

        private static ParticleSystem CreateWeather(Transform parent, string name, Material material, float rate, float lifetime,
            Vector2 size, Color colorA, Color colorB, Vector2 fallSpeed, float drift, bool spin)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 14f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;
            if (spin)
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            }
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(FenceHalf * 2f + 16f, 0.5f, FenceHalf * 2f + 16f);
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            velocity.y = new ParticleSystem.MinMaxCurve(fallSpeed.x, fallSpeed.y);
            velocity.z = new ParticleSystem.MinMaxCurve(-drift, drift);
            if (spin)
            {
                ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>
        /// Ночь нападения (этап 6.3): заглушка зомби (тёмная капсула с вытянутыми руками) и яркий трассер выстрела.
        /// Позже — 3D-зомби напарника.
        /// </summary>
        private static void BuildNightBattle(CampController camp, CampLife campLife, TowerSniper sniper)
        {
            var root = new GameObject("NightBattle");
            var template = new GameObject("HordeZombieTemplate");
            template.transform.SetParent(root.transform, false);
            Material skin = PrototypeSceneBuilder.GetOrCreateMaterial("Horde", new Color(0.45f, 0.55f, 0.36f));
            Material rags = PrototypeSceneBuilder.GetOrCreateMaterial("HordeRags", new Color(0.36f, 0.3f, 0.26f));
            AddPart(template.transform, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.55f, 0.75f, 0.45f), rags);
            AddPart(template.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.78f, 0.06f), new Vector3(0.36f, 0.38f, 0.36f), skin);
            AddPart(template.transform, PrimitiveType.Cube, "ArmL", new Vector3(-0.22f, 1.3f, 0.35f), new Vector3(0.12f, 0.12f, 0.65f), skin);
            AddPart(template.transform, PrimitiveType.Cube, "ArmR", new Vector3(0.22f, 1.25f, 0.38f), new Vector3(0.12f, 0.12f, 0.65f), skin);
            template.SetActive(false);

            const string tracerPath = "Assets/_Project/Art/Materials/Prototype/M_Proto_Tracer.mat";
            var tracer = AssetDatabase.LoadAssetAtPath<Material>(tracerPath);
            if (tracer == null)
            {
                tracer = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                tracer.SetColor("_BaseColor", new Color(1f, 0.85f, 0.4f));
                AssetDatabase.CreateAsset(tracer, tracerPath);
            }
            var view = root.AddComponent<NightBattleView>();
            view.SetupInEditor(camp.GetComponent<NightAttackController>(), camp, campLife, template, tracer, FenceHalf);
            // Струя огнемёта (турель 3 ур.)
            const string flamePath = "Assets/_Project/Art/Materials/Prototype/M_Proto_Flame.mat";
            var flameMat = AssetDatabase.LoadAssetAtPath<Material>(flamePath);
            if (flameMat == null)
            {
                flameMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                flameMat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.1f));
                AssetDatabase.CreateAsset(flameMat, flamePath);
            }
            view.SetFlameMaterialInEditor(flameMat);
            view.SetSniperInEditor(sniper);
            // Эффекты выстрелов напарника (меню Survival Life → Effects); нет префабов — останутся трассеры
            const string fx = "Assets/_Project/Prefabs/Effects/";
            view.SetEffectsInEditor(AssetDatabase.LoadAssetAtPath<SurvivalLife.Combat.EffectBurst>(fx + "FX_Muzzle_Auto.prefab"),
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Combat.EffectBurst>(fx + "FX_Muzzle_Rifle.prefab"),
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Combat.EffectBurst>(fx + "FX_Shell_Rifle.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(fx + "FX_BloodHit.prefab"));

            // Налёт рейдеров днём (9.2): тёмная фигура в красной повязке с винтовкой
            var raider = new GameObject("RaiderTemplate");
            raider.transform.SetParent(root.transform, false);
            Material coat = PrototypeSceneBuilder.GetOrCreateMaterial("RaiderEnvoy", new Color(0.18f, 0.17f, 0.16f));
            Material bandana = PrototypeSceneBuilder.GetOrCreateMaterial("RaiderBandana", new Color(0.7f, 0.12f, 0.1f));
            Material gun = PrototypeSceneBuilder.GetOrCreateMaterial("RaiderRifle", new Color(0.1f, 0.1f, 0.1f));
            AddPart(raider.transform, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.5f, 0.75f, 0.42f), coat);
            AddPart(raider.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.78f, 0f), new Vector3(0.34f, 0.36f, 0.34f), bandana);
            AddPart(raider.transform, PrimitiveType.Cube, "Rifle", new Vector3(0.2f, 1.3f, 0.45f), new Vector3(0.08f, 0.08f, 0.9f), gun);
            raider.SetActive(false);
            view.SetupRaidInEditor(camp.GetComponent<RaiderController>(), raider);
            SetRaiderModels(view);
            SetHordeModels(view);
        }

        /// <summary>
        /// Орда — модели обычных зомби из рейдов: ходоки, бегуны, полицейские, так же часто, как там. На сцене ссылки на сами
        /// скины, а не на ZombieData: иначе база держала бы в памяти и медсестёр Больницы. Нет моделей — заглушка выше.
        /// </summary>
        internal static void SetHordeModels(NightBattleView view)
        {
            var looks = new List<HordeFigure.Look>();
            foreach (string name in new[] { "Z_Walker", "Z_Runner", "Z_Police" })
            {
                var data = AssetDatabase.LoadAssetAtPath<SurvivalLife.Enemies.ZombieData>("Assets/_Project/Data/Enemies/" + name + ".asset");
                if (data == null)
                {
                    continue;
                }
                var skins = new List<SurvivalLife.Visual.CharacterSkin> { data.skin };
                skins.AddRange(data.skinVariants);
                skins.RemoveAll(s => s == null);
                foreach (SurvivalLife.Visual.CharacterSkin skin in skins)
                {
                    looks.Add(new HordeFigure.Look { skin = skin, scale = data.scale, weight = data.spawnWeight / skins.Count });
                }
            }
            view.SetHordeModelsInEditor(looks.ToArray());
            EditorUtility.SetDirty(view);
        }

        /// <summary>Налёт показывает модели рейдеров из рейдов (R_shooter, R_brawler, R_sniper); нет их — заглушка выше.</summary>
        internal static void SetRaiderModels(NightBattleView view)
        {
            const string enemies = "Assets/_Project/Data/Enemies/";
            view.SetRaiderModelsInEditor(
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Enemies.RaiderData>(enemies + "R_shooter.asset"),
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Enemies.RaiderData>(enemies + "R_brawler.asset"),
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Enemies.RaiderData>(enemies + "R_sniper.asset"));
            EditorUtility.SetDirty(view);
        }

        private static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Полоса сверху: название базы, ресурсы (значок + число), заполненность склада.</summary>
        private static Text BuildTopBar(GameObject canvas, ItemDatabase items, Font font, Sprite sprite)
        {
            var bar = new GameObject("TopBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(canvas.transform, false);
            var barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.sizeDelta = new Vector2(0f, 96f);
            barRect.anchoredPosition = Vector2.zero;
            var barImage = bar.GetComponent<Image>();
            barImage.color = DarkPanel;
            barImage.raycastTarget = true; // тапы по полосе не уходят в мир

            Text title = CreateText(bar.transform, "Title", font, 30, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(380f, 80f), new Vector2(0f, 0.5f));
            title.fontStyle = FontStyle.Bold;

            // Ресурсы
            var row = new GameObject("Resources", typeof(RectTransform));
            row.transform.SetParent(bar.transform, false);
            var rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0.5f);
            rowRect.anchorMax = new Vector2(0f, 0.5f);
            rowRect.pivot = new Vector2(0f, 0.5f);
            rowRect.anchoredPosition = new Vector2(400f, 0f);
            rowRect.sizeDelta = new Vector2(1060f, 80f);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            // Ячейка: значок и число сверху, название мелко снизу
            var cell = new GameObject("CellTemplate", typeof(RectTransform));
            cell.transform.SetParent(row.transform, false);
            cell.GetComponent<RectTransform>().sizeDelta = new Vector2(136f, 84f);
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(cell.transform, false);
            var iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 1f);
            iconRect.anchoredPosition = new Vector2(0f, -6f);
            iconRect.sizeDelta = new Vector2(40f, 40f);
            var iconImage = icon.GetComponent<Image>();
            iconImage.sprite = sprite;
            iconImage.type = Image.Type.Sliced;
            iconImage.raycastTarget = false;
            CreateText(cell.transform, "Count", font, 30, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(48f, -4f), new Vector2(88f, 44f), new Vector2(0f, 1f));
            CreateText(cell.transform, "Name", font, 18, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 4f), new Vector2(136f, 26f), new Vector2(0f, 0f));

            // Склад: «Склад 123/150» + полоса
            Text capacity = CreateText(bar.transform, "Capacity", font, 28, TextAnchor.MiddleRight,
                new Vector2(1f, 0.5f), new Vector2(-24f, 14f), new Vector2(360f, 40f), new Vector2(1f, 0.5f));
            var back = new GameObject("CapacityBar", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(bar.transform, false);
            var backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = backRect.anchorMax = new Vector2(1f, 0.5f);
            backRect.pivot = new Vector2(1f, 0.5f);
            backRect.anchoredPosition = new Vector2(-24f, -22f);
            backRect.sizeDelta = new Vector2(300f, 14f);
            var backImage = back.GetComponent<Image>();
            backImage.color = new Color(1f, 1f, 1f, 0.15f);
            backImage.raycastTarget = false;
            RectTransform fill = CreateFill(back.transform, new Color(0.45f, 0.8f, 0.4f), out Image fillImage);

            bar.AddComponent<ResourceBar>().SetupInEditor(items, cell, capacity, fill, fillImage);
            return title;
        }

        /// <summary>
        /// Окно выбранной постройки (по центру внизу): заголовок, текст, полоса стройки, кнопки (2 в ряд),
        /// «×» в углу. Растёт вверх по содержимому.
        /// </summary>
        private static void BuildLotPanel(GameObject canvas, CampController camp, Font font, Sprite panelSprite)
        {
            GameObject panel = CreateWindow(canvas.transform, "LotPanel", panelSprite,
                new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(0.5f, 0f), 920f);

            Text title = CreateLayoutText(panel.transform, "LotTitle", font, 36, TextAnchor.UpperCenter);
            title.fontStyle = FontStyle.Bold;
            Text details = CreateLayoutText(panel.transform, "LotDetails", font, 26, TextAnchor.UpperCenter);

            // Полоса прогресса стройки
            var progress = new GameObject("Progress", typeof(RectTransform), typeof(Image));
            progress.transform.SetParent(panel.transform, false);
            var progressImage = progress.GetComponent<Image>();
            progressImage.color = new Color(1f, 1f, 1f, 0.15f);
            progressImage.raycastTarget = false;
            AddLayoutHeight(progress, 18f);
            RectTransform progressFill = CreateFill(progress.transform, new Color(0.95f, 0.6f, 0.2f), out _);

            var options = new GameObject("Options", typeof(RectTransform));
            options.transform.SetParent(panel.transform, false);
            var grid = options.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(430f, 96f);
            grid.spacing = new Vector2(12f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            Button template = CreateButton(options.transform, "OptionTemplate", panelSprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, grid.cellSize,
                new Color(0.25f, 0.5f, 0.3f, 0.95f), out Text templateLabel);
            templateLabel.supportRichText = true;
            templateLabel.lineSpacing = 0.9f;
            template.gameObject.SetActive(false);

            Button close = CreateCornerClose(panel.transform, panelSprite, font);

            // Окно крафта строится позже (поверх кнопки «Действие») и само привязывается к панели
            canvas.AddComponent<LotInfoPanel>().SetupInEditor(camp, panel, title, details, template, close,
                progress, progressFill, null);
            panel.SetActive(false);
        }

        /// <summary>Меню построек (слева) и подсказка «куда поставить» (по центру сверху).</summary>
        private static void BuildBuildMenu(GameObject canvas, CampController camp, Font font, Sprite sprite,
            Button openButton, Text openLabel)
        {
            GameObject menu = CreateWindow(canvas.transform, "BuildMenu", sprite,
                new Vector2(0f, 1f), new Vector2(40f, -120f), new Vector2(0f, 1f), 920f);
            Text title = CreateLayoutText(menu.transform, "Title", font, 38, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;

            var cards = new GameObject("Cards", typeof(RectTransform));
            cards.transform.SetParent(menu.transform, false);
            var grid = cards.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(434f, 116f);
            grid.spacing = new Vector2(12f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            Button card = CreateButton(cards.transform, "CardTemplate", sprite, font, 22,
                new Vector2(0.5f, 0.5f), Vector2.zero, grid.cellSize,
                new Color(0.22f, 0.32f, 0.26f, 0.97f), out Text cardLabel);
            cardLabel.supportRichText = true;
            cardLabel.alignment = TextAnchor.MiddleLeft;
            cardLabel.fontStyle = FontStyle.Normal;
            cardLabel.lineSpacing = 0.95f;
            cardLabel.rectTransform.sizeDelta = new Vector2(grid.cellSize.x - 32f, grid.cellSize.y);
            card.gameObject.SetActive(false);

            Button close = CreateButton(menu.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 64f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 64f);

            // Подсказка при выборе участка
            var hint = CreatePanel(canvas.transform, "PlacementHint", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1100f, 90f), new Vector2(0.5f, 1f));
            hint.GetComponent<Image>().color = new Color(0.1f, 0.3f, 0.15f, 0.9f);
            hint.GetComponent<Image>().raycastTarget = true;
            Text hintText = CreateText(hint.transform, "HintText", font, 30, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(820f, 80f), new Vector2(0f, 0.5f));
            Button cancel = CreateButton(hint.transform, "CancelButton", sprite, font, 30,
                new Vector2(1f, 0.5f), new Vector2(-120f, 0f), new Vector2(210f, 66f),
                new Color(0.6f, 0.25f, 0.2f, 0.95f), out Text cancelLabel);

            canvas.AddComponent<BuildMenu>().SetupInEditor(camp, menu, title, openButton, openLabel, close, closeLabel,
                card, hint, hintText, cancel, cancelLabel);
            menu.SetActive(false);
            hint.SetActive(false);
        }

        /// <summary>
        /// Окно крафта Мастерской (по центру, под верхней полосой): заголовок, что делается, вкладки разделов,
        /// рецепты в 2 колонки (название/цена/время + «Сделать»), внизу «Забрать» и «Закрыть».
        /// </summary>
        private static void BuildCraftWindow(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "CraftWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(0.5f, 1f), 1240f);
            window.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Text title = CreateLayoutText(window.transform, "Title", font, 38, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text status = CreateLayoutText(window.transform, "Status", font, 26, TextAnchor.UpperLeft);

            // Вкладки: боеприпасы, оружие, экипировка (порядок = CraftCategory)
            var tabsGo = new GameObject("Tabs", typeof(RectTransform));
            tabsGo.transform.SetParent(window.transform, false);
            var tabsLayout = tabsGo.AddComponent<HorizontalLayoutGroup>();
            tabsLayout.spacing = 12f;
            tabsLayout.childControlWidth = true;
            tabsLayout.childControlHeight = true;
            tabsLayout.childForceExpandWidth = true;
            tabsLayout.childForceExpandHeight = true;
            AddLayoutHeight(tabsGo, 64f);
            var tabs = new Button[4];
            string[] tabNames = { "TabAmmo", "TabWeapons", "TabEquipment", "TabRecycle" };
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i] = CreateButton(tabsGo.transform, tabNames[i], sprite, font, 30,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290f, 64f),
                    new Color(0.25f, 0.27f, 0.25f, 0.95f), out _);
            }

            var rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(window.transform, false);
            var grid = rowsGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(594f, 90f);
            grid.spacing = new Vector2(12f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            // Образец строки: текст слева (название, свойства, цена · время), справа «Сделать»
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(rowsGo.transform, false);
            var rowImage = row.GetComponent<Image>();
            rowImage.sprite = sprite;
            rowImage.type = Image.Type.Sliced;
            rowImage.color = new Color(0.2f, 0.22f, 0.2f, 0.95f);
            Text rowName = CreateText(row.transform, "Name", font, 21, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(428f, 88f), new Vector2(0f, 0.5f));
            rowName.supportRichText = true;
            rowName.lineSpacing = 0.9f;
            rowName.horizontalOverflow = HorizontalWrapMode.Wrap;
            rowName.verticalOverflow = VerticalWrapMode.Overflow;
            CreateButton(row.transform, "Make", sprite, font, 26,
                new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(140f, 64f),
                new Color(0.25f, 0.5f, 0.3f, 0.95f), out _);
            SpreadButtonOverRow(row, "Make"); // рецепт целиком — кнопка «Сделать»
            row.SetActive(false);

            Text empty = CreateLayoutText(window.transform, "Empty", font, 26, TextAnchor.UpperCenter);

            // Низ: «Забрать» (когда готово) и «Закрыть»
            var footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(window.transform, false);
            var footerLayout = footer.AddComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 16f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = false;
            footerLayout.childForceExpandHeight = true;
            AddLayoutHeight(footer, 76f);
            Button collect = CreateButton(footer.transform, "CollectButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 76f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out Text collectLabel);
            collect.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
            collectLabel.supportRichText = true;
            Button close = CreateButton(footer.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 76f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            close.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var craft = canvas.AddComponent<CraftWindow>();
            craft.SetupInEditor(camp, window, title, status, tabs, row, empty, collect, collectLabel, close, closeLabel);
            window.SetActive(false);

            var panel = canvas.GetComponent<LotInfoPanel>();
            if (panel != null)
            {
                var so = new SerializedObject(panel);
                so.FindProperty("craftWindow").objectReferenceValue = craft;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Окно интерьера (по центру): слева схема (клетки и мебель создаёт скрипт), справа — выбор мебели и кнопки.</summary>
        private static void BuildInteriorWindow(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "InteriorWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(0.5f, 1f), 1120f);
            window.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text status = CreateLayoutText(window.transform, "Status", font, 24, TextAnchor.UpperLeft);
            status.supportRichText = true;

            var body = new GameObject("Body", typeof(RectTransform));
            body.transform.SetParent(window.transform, false);
            var bodyLayout = body.AddComponent<HorizontalLayoutGroup>();
            bodyLayout.spacing = 16f;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = false;
            bodyLayout.childForceExpandHeight = false;
            AddLayoutHeight(body, 500f);

            // Схема
            var area = new GameObject("GridArea", typeof(RectTransform), typeof(Image));
            area.transform.SetParent(body.transform, false);
            var areaImage = area.GetComponent<Image>();
            areaImage.color = new Color(0.14f, 0.12f, 0.1f, 1f);
            var areaElement = area.AddComponent<LayoutElement>();
            areaElement.preferredWidth = 680f;
            areaElement.preferredHeight = 500f;
            Button cell = CreateButton(area.transform, "CellTemplate", sprite, font, 20,
                Vector2.zero, Vector2.zero, new Vector2(100f, 100f), Color.white, out Text cellLabel);
            StretchLabel(cellLabel);
            cell.gameObject.SetActive(false);
            Button piece = CreateButton(area.transform, "PieceTemplate", sprite, font, 22,
                Vector2.zero, Vector2.zero, new Vector2(100f, 200f), Color.white, out Text pieceLabel);
            StretchLabel(pieceLabel);
            piece.gameObject.SetActive(false);

            // Справа: мебель, повернуть, убрать, закрыть
            var side = new GameObject("Side", typeof(RectTransform));
            side.transform.SetParent(body.transform, false);
            var sideLayout = side.AddComponent<VerticalLayoutGroup>();
            sideLayout.spacing = 10f;
            sideLayout.childControlWidth = true;
            sideLayout.childControlHeight = true;
            sideLayout.childForceExpandWidth = true;
            sideLayout.childForceExpandHeight = false;
            var sideElement = side.AddComponent<LayoutElement>();
            sideElement.preferredWidth = 384f;
            sideElement.preferredHeight = 500f;
            Button palette = CreateButton(side.transform, "PaletteTemplate", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(384f, 90f), Color.white, out _);
            AddLayoutHeight(palette.gameObject, 90f);
            palette.gameObject.SetActive(false);
            Button rotate = CreateButton(side.transform, "RotateButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(384f, 70f),
                new Color(0.35f, 0.3f, 0.45f, 0.95f), out Text rotateLabel);
            AddLayoutHeight(rotate.gameObject, 70f);
            Button remove = CreateButton(side.transform, "RemoveButton", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(384f, 70f),
                new Color(0.55f, 0.25f, 0.2f, 0.95f), out Text removeLabel);
            AddLayoutHeight(remove.gameObject, 70f);
            Button close = CreateButton(side.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(384f, 70f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 70f);

            canvas.AddComponent<InteriorWindow>().SetupInEditor(camp, window, title, status,
                area.GetComponent<RectTransform>(), cell, piece, palette, rotate, rotateLabel, remove, removeLabel,
                close, closeLabel);
            window.SetActive(false);
        }

        /// <summary>Окно вылазок: сводка (кто где), строки маршрутов: «Отправить» и отладочное «Босс побеждён».</summary>
        private static void BuildExpeditionsWindow(GameObject canvas, ExpeditionController expeditions, Button openButton,
            Text openLabel, Font font, Sprite sprite, GameObject replaced)
        {
            GameObject window = CreateWindow(canvas.transform, "ExpeditionsWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(0.5f, 1f), 1000f);
            window.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.05f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text summary = CreateLayoutText(window.transform, "Summary", font, 24, TextAnchor.UpperLeft);

            var rowsGo = new GameObject("Routes", typeof(RectTransform));
            rowsGo.transform.SetParent(window.transform, false);
            var rowsLayout = rowsGo.AddComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = 6f;
            rowsLayout.childControlWidth = true;
            rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;
            var row = new GameObject("RouteTemplate", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(rowsGo.transform, false);
            AddLayoutHeight(row, 96f);
            var rowImage = row.GetComponent<Image>();
            rowImage.sprite = sprite;
            rowImage.type = Image.Type.Sliced;
            rowImage.color = new Color(0.22f, 0.2f, 0.15f, 0.95f);
            // Текст — до кнопок аванпоста (они справа, рядом с «Отправить»)
            Text info = CreateText(row.transform, "Info", font, 24, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(430f, 92f), new Vector2(0f, 0.5f));
            info.supportRichText = true;
            info.lineSpacing = 0.9f;
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.resizeTextForBestFit = true;
            info.resizeTextMinSize = 14;
            info.resizeTextMaxSize = 24;
            CreateButton(row.transform, "SendButton", sprite, font, 26,
                new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(170f, 60f),
                new Color(0.25f, 0.5f, 0.3f, 0.95f), out _);
            Button debug = CreateButton(row.transform, "DebugBossButton", sprite, font, 18,
                new Vector2(1f, 0.5f), new Vector2(-290f, 0f), new Vector2(200f, 60f),
                new Color(0.15f, 0.25f, 0.4f, 0.9f), out Text debugLabel);
            debugLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Аванпост (штаб заставы): «Аванпост»/«Укрепить» — на месте отладочной (её видно, только пока босс жив), «Снять» — левее
            CreateButton(row.transform, "OutpostButton", sprite, font, 21,
                new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(220f, 72f),
                new Color(0.45f, 0.35f, 0.15f, 0.95f), out Text outpostLabel);
            outpostLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            outpostLabel.supportRichText = true;
            outpostLabel.lineSpacing = 0.85f;
            CreateButton(row.transform, "RecallButton", sprite, font, 20,
                new Vector2(1f, 0.5f), new Vector2(-462f, 0f), new Vector2(96f, 60f),
                new Color(0.4f, 0.2f, 0.18f, 0.95f), out _);
            SpreadButtonOverRow(row, "SendButton");
            row.SetActive(false);

            Button close = CreateButton(window.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 66f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 66f);

            canvas.AddComponent<ExpeditionsWindow>().SetupInEditor(expeditions, openButton, openLabel, window, title, summary,
                row, close, closeLabel, replaced);
            window.SetActive(false);
        }

        /// <summary>Окно вещей выжившего: статы, 5 мест (надеть/сменить/снять), охрана.</summary>
        private static void BuildSurvivorGearWindow(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "SurvivorGearWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(0.5f, 1f), 860f);
            window.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.07f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text stats = CreateLayoutText(window.transform, "Stats", font, 24, TextAnchor.UpperLeft);

            var slotsGo = new GameObject("Slots", typeof(RectTransform));
            slotsGo.transform.SetParent(window.transform, false);
            var slotsLayout = slotsGo.AddComponent<VerticalLayoutGroup>();
            slotsLayout.spacing = 6f;
            slotsLayout.childControlWidth = true;
            slotsLayout.childControlHeight = true;
            slotsLayout.childForceExpandWidth = true;
            slotsLayout.childForceExpandHeight = false;
            var slot = new GameObject("SlotTemplate", typeof(RectTransform), typeof(Image));
            slot.transform.SetParent(slotsGo.transform, false);
            AddLayoutHeight(slot, 66f);
            var slotImage = slot.GetComponent<Image>();
            slotImage.sprite = sprite;
            slotImage.type = Image.Type.Sliced;
            slotImage.color = new Color(0.18f, 0.22f, 0.2f, 0.95f);
            Text slotInfo = CreateText(slot.transform, "Info", font, 24, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(440f, 62f), new Vector2(0f, 0.5f));
            slotInfo.supportRichText = true;
            CreateButton(slot.transform, "ChangeButton", sprite, font, 24,
                new Vector2(1f, 0.5f), new Vector2(-280f, 0f), new Vector2(170f, 54f),
                new Color(0.25f, 0.45f, 0.55f, 0.95f), out _);
            CreateButton(slot.transform, "RemoveButton", sprite, font, 24,
                new Vector2(1f, 0.5f), new Vector2(-98f, 0f), new Vector2(170f, 54f),
                new Color(0.45f, 0.3f, 0.22f, 0.95f), out _);
            SpreadButtonOverRow(slot, "ChangeButton");
            slot.SetActive(false);

            Button guard = CreateButton(window.transform, "GuardButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 70f),
                new Color(0.5f, 0.4f, 0.15f, 0.95f), out Text guardLabel);
            AddLayoutHeight(guard.gameObject, 70f);
            Text message = CreateLayoutText(window.transform, "Message", font, 22, TextAnchor.UpperLeft);
            message.color = new Color(1f, 0.8f, 0.45f);
            Button close = CreateButton(window.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 66f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 66f);

            canvas.AddComponent<SurvivorGearWindow>().SetupInEditor(camp, window, title, stats, slot, guard, guardLabel,
                message, close, closeLabel);
            window.SetActive(false);
        }

        /// <summary>Подпись кнопки растягивается на всю кнопку (кнопки меняют размер в игре).</summary>
        private static void StretchLabel(Text label)
        {
            var rect = label.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            label.raycastTarget = false;
        }

        /// <summary>Окно выживших (по центру): сводка (кровати, ждущие, запас еды/воды, недовольные), список в 2 колонки.</summary>
        private static void BuildSurvivorsWindow(GameObject canvas, SurvivorController survivors, Button openButton,
            Text openLabel, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "SurvivorsWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(0.5f, 1f), 1000f);
            window.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Text title = CreateLayoutText(window.transform, "Title", font, 38, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text summary = CreateLayoutText(window.transform, "Summary", font, 24, TextAnchor.UpperLeft);
            summary.supportRichText = true;

            var rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(window.transform, false);
            var grid = rowsGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(474f, 96f);
            grid.spacing = new Vector2(12f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(rowsGo.transform, false);
            var rowImage = row.GetComponent<Image>();
            rowImage.sprite = sprite;
            rowImage.type = Image.Type.Sliced;
            rowImage.color = new Color(0.18f, 0.22f, 0.26f, 0.95f);
            Text info = CreateText(row.transform, "Info", font, 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(350f, 92f), new Vector2(0f, 0.5f));
            info.supportRichText = true;
            info.lineSpacing = 0.9f;
            info.horizontalOverflow = HorizontalWrapMode.Overflow;
            CreateButton(row.transform, "GearButton", sprite, font, 22,
                new Vector2(1f, 0.5f), new Vector2(-62f, 0f), new Vector2(108f, 64f),
                new Color(0.3f, 0.42f, 0.3f, 0.95f), out _);
            SpreadButtonOverRow(row, "GearButton"); // карточка целиком — кнопка «Вещи»
            // Подпись «Вещи» — мелко в правом верхнем углу, текст карточки — на всю ширину
            var gearLabel = (RectTransform)row.transform.Find("GearButton/Label");
            gearLabel.anchoredPosition = new Vector2(-48f, 30f);
            gearLabel.sizeDelta = new Vector2(84f, 28f);
            gearLabel.GetComponent<Text>().fontSize = 18;
            info.rectTransform.sizeDelta = new Vector2(450f, 92f);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.resizeTextForBestFit = true;
            info.resizeTextMinSize = 15;
            info.resizeTextMaxSize = 22;
            row.SetActive(false);

            Text empty = CreateLayoutText(window.transform, "Empty", font, 26, TextAnchor.UpperCenter);

            // Гости у ворот: строка = текст + «Принять» + «Отказать»
            var visitorsGo = new GameObject("Visitors", typeof(RectTransform));
            visitorsGo.transform.SetParent(window.transform, false);
            var visitorsLayout = visitorsGo.AddComponent<VerticalLayoutGroup>();
            visitorsLayout.spacing = 6f;
            visitorsLayout.childControlWidth = true;
            visitorsLayout.childControlHeight = true;
            visitorsLayout.childForceExpandWidth = true;
            visitorsLayout.childForceExpandHeight = false;
            var visitorRow = new GameObject("VisitorTemplate", typeof(RectTransform), typeof(Image));
            visitorRow.transform.SetParent(visitorsGo.transform, false);
            AddLayoutHeight(visitorRow, 84f);
            var visitorImage = visitorRow.GetComponent<Image>();
            visitorImage.sprite = sprite;
            visitorImage.type = Image.Type.Sliced;
            visitorImage.color = new Color(0.4f, 0.32f, 0.12f, 0.95f);
            Text visitorInfo = CreateText(visitorRow.transform, "Info", font, 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(560f, 80f), new Vector2(0f, 0.5f));
            visitorInfo.supportRichText = true;
            CreateButton(visitorRow.transform, "AcceptButton", sprite, font, 26,
                new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(180f, 64f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out _);
            CreateButton(visitorRow.transform, "DeclineButton", sprite, font, 26,
                new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(180f, 64f),
                new Color(0.55f, 0.25f, 0.2f, 0.95f), out _);
            visitorRow.SetActive(false);
            visitorsGo.transform.SetSiblingIndex(summary.transform.GetSiblingIndex() + 1);

            var footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(window.transform, false);
            var footerLayout = footer.AddComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 12f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = true;
            footerLayout.childForceExpandHeight = true;
            AddLayoutHeight(footer, 70f);
            Button debugAdd = CreateButton(footer.transform, "DebugAddButton", sprite, font, 20,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.15f, 0.35f, 0.2f, 0.9f), out Text debugAddLabel);
            Button debugSkip = CreateButton(footer.transform, "DebugSkipButton", sprite, font, 20,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.15f, 0.35f, 0.2f, 0.9f), out Text debugSkipLabel);
            Button expeditionsButton = CreateButton(footer.transform, "ExpeditionsButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.45f, 0.35f, 0.15f, 0.95f), out Text expeditionsLabel);
            Button close = CreateButton(footer.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            BuildExpeditionsWindow(canvas, survivors.GetComponent<ExpeditionController>(), expeditionsButton, expeditionsLabel,
                font, sprite, window);

            canvas.AddComponent<SurvivorsWindow>().SetupInEditor(survivors, openButton, openLabel, window, title, summary,
                row, empty, visitorRow, debugAdd, debugAddLabel, debugSkip, debugSkipLabel, close, closeLabel);
            window.SetActive(false);
        }

        /// <summary>Экран сборов в рейд (по центру, поверх всего): строки «предмет — −/кол-во/+», ячейки, «В РЕЙД».</summary>
        private static LoadoutWindow BuildLoadoutWindow(GameObject canvas, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "LoadoutWindow", sprite,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f), 1000f);
            window.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Text title = CreateLayoutText(window.transform, "Title", font, 38, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            // Куда: ‹ локация › (под заголовком)
            var locationRow = new GameObject("Location", typeof(RectTransform), typeof(Image));
            locationRow.transform.SetParent(window.transform, false);
            var locationImage = locationRow.GetComponent<Image>();
            locationImage.sprite = sprite;
            locationImage.type = Image.Type.Sliced;
            locationImage.color = new Color(0.16f, 0.2f, 0.24f, 0.95f);
            AddLayoutHeight(locationRow, 108f); // название + описание + строка подсказок (украденное, заказы)
            Button prev = CreateButton(locationRow.transform, "Prev", sprite, font, 48,
                new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(72f, 66f),
                new Color(0.3f, 0.36f, 0.42f, 0.95f), out Text prevLabel);
            prevLabel.text = "‹";
            Button next = CreateButton(locationRow.transform, "Next", sprite, font, 48,
                new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(72f, 66f),
                new Color(0.3f, 0.36f, 0.42f, 0.95f), out Text nextLabel);
            nextLabel.text = "›";
            Text locationText = CreateText(locationRow.transform, "LocationText", font, 30, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 104f), new Vector2(0.5f, 0.5f));
            locationText.supportRichText = true;
            locationText.lineSpacing = 0.9f;

            Text slots = CreateLayoutText(window.transform, "Slots", font, 24, TextAnchor.UpperLeft);

            var rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(window.transform, false);
            var grid = rowsGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(474f, 66f);
            grid.spacing = new Vector2(12f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            // Образец строки: название + «на складе N» слева, справа − кол-во +
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(rowsGo.transform, false);
            var rowImage = row.GetComponent<Image>();
            rowImage.sprite = sprite;
            rowImage.type = Image.Type.Sliced;
            rowImage.color = new Color(0.2f, 0.22f, 0.2f, 0.95f);
            Text rowName = CreateText(row.transform, "Name", font, 21, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(270f, 64f), new Vector2(0f, 0.5f));
            rowName.supportRichText = true;
            rowName.lineSpacing = 0.9f;
            Button minus = CreateButton(row.transform, "Minus", sprite, font, 36,
                new Vector2(1f, 0.5f), new Vector2(-168f, 0f), new Vector2(58f, 58f),
                new Color(0.45f, 0.3f, 0.25f, 0.95f), out Text minusLabel);
            minusLabel.text = "−";
            CreateText(row.transform, "Count", font, 30, TextAnchor.MiddleCenter,
                new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(66f, 60f), new Vector2(0.5f, 0.5f));
            Button plus = CreateButton(row.transform, "Plus", sprite, font, 36,
                new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(58f, 58f),
                new Color(0.25f, 0.5f, 0.3f, 0.95f), out Text plusLabel);
            plusLabel.text = "+";
            row.SetActive(false);

            Text empty = CreateLayoutText(window.transform, "Empty", font, 26, TextAnchor.UpperCenter);

            // Низ: «В РЕЙД» и «Отмена»
            var footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(window.transform, false);
            var footerLayout = footer.AddComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 16f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = false;
            footerLayout.childForceExpandHeight = true;
            AddLayoutHeight(footer, 90f);
            Button start = CreateButton(footer.transform, "StartButton", sprite, font, 44,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 90f),
                new Color(0.85f, 0.35f, 0.2f, 0.95f), out Text startLabel);
            start.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
            Button close = CreateButton(footer.transform, "CancelButton", sprite, font, 32,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 90f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            close.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var loadout = canvas.AddComponent<LoadoutWindow>();
            loadout.SetupInEditor(window, title, slots, row, empty, start, startLabel, close, closeLabel,
                locationText, prev, next);
            window.SetActive(false);
            return loadout;
        }

        // ---------- Помощники раскладки ----------

        /// <summary>Окно, которое растёт по содержимому (вертикальный список). Тапы по нему не уходят в мир.</summary>
        /// <summary>
        /// Журнал лагеря и сводка «Пока тебя не было» (плейтест 17.12): CampJournal на Camp, окно по центру,
        /// часы — кнопка «Журнал» (последние события).
        /// </summary>
        private static void BuildJournal(GameObject canvas, CampController camp, GameObject clockPanel, Font font, Sprite sprite)
        {
            var journal = camp.gameObject.AddComponent<CampJournal>();
            Button journalButton = clockPanel.AddComponent<Button>();
            journalButton.targetGraphic = clockPanel.GetComponent<Image>();
            clockPanel.GetComponent<Image>().raycastTarget = true;
            Text journalLabel = CreateText(clockPanel.transform, "JournalLabel", font, 18, TextAnchor.MiddleRight,
                new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(140f, 30f), new Vector2(1f, 0.5f));
            journalLabel.color = new Color(1f, 0.85f, 0.55f);
            journalLabel.raycastTarget = false;

            GameObject window = CreateWindow(canvas.transform, "AwayWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(0.5f, 0.5f), 960f);
            window.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.06f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 34, TextAnchor.UpperCenter);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.85f, 0.55f);
            Text body = CreateLayoutText(window.transform, "Body", font, 24, TextAnchor.UpperLeft);
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.resizeTextForBestFit = true; // 20 записей журнала — мельче, но в окне
            body.resizeTextMinSize = 14;
            body.resizeTextMaxSize = 24;
            body.lineSpacing = 1.05f;
            AddLayoutHeight(body.gameObject, 120f); // AwayWindow подгоняет по тексту
            Button ok = CreateButton(window.transform, "OkButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 66f),
                new Color(0.25f, 0.5f, 0.3f, 0.95f), out Text okLabel);
            AddLayoutHeight(ok.gameObject, 66f);
            canvas.AddComponent<AwayWindow>().SetupInEditor(journal, window, title, body, ok, okLabel, journalButton, journalLabel);
            window.SetActive(false);
        }

        /// <summary>
        /// Постепенное открытие (разбор 18.12): «Выжившие», «Торговец», «Герой» появляются вместе со своей системой,
        /// столбцы кнопок сдвигаются без дыр. Порядок — как при постройке столбцов (LeftRow / RightRow).
        /// </summary>
        private static void BuildUnlocks(GameObject canvas, CampController camp)
        {
            RectTransform Rect(string name)
            {
                Transform found = canvas.transform.Find(name);
                if (found == null)
                {
                    Debug.LogWarning("[Survival Life] Открытие систем: нет кнопки " + name);
                }
                return found as RectTransform;
            }
            var left = new List<RectTransform> { Rect("StashButton"), Rect("SurvivorsButton"), Rect("QuestsButton"), Rect("TraderButton") };
            var right = new List<RectTransform> { Rect("HeroButton"), Rect("RaiderButton"), Rect("GrandpaButton") };
            canvas.AddComponent<BaseUnlocks>().SetupInEditor(camp, canvas.GetComponentInChildren<QuestToast>(true),
                Rect("SurvivorsButton")?.gameObject, Rect("TraderButton")?.gameObject, Rect("HeroButton")?.gameObject,
                left, LeftRow(1), LeftHeight + 6f, right, RightRow(1), RightRow(2) - RightRow(1));
        }

        /// <summary>
        /// Строка цели под часами (плейтест 18.12): первое идущее задание сюжета и чего не хватает на ближайший шаг.
        /// Тап — журнал заданий. Под предупреждением об орде, если оно видно (GoalLine сам опускается).
        /// </summary>
        private static void BuildGoalLine(GameObject canvas, CampController camp, Font font, Sprite sprite, RectTransform warning)
        {
            GameObject panel = CreatePanel(canvas.transform, "GoalLine", sprite,
                new Vector2(0f, 1f), new Vector2(24f, -190f), new Vector2(520f, 64f), new Vector2(0f, 1f));
            panel.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.06f, 0.8f);
            panel.GetComponent<Image>().raycastTarget = true;
            Button button = panel.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Image>();
            Text label = CreateText(panel.transform, "GoalText", font, 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(496f, 60f), new Vector2(0f, 0.5f));
            label.supportRichText = true;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true; // длинное название + «не хватает» — мельче, но в две строки
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 22;
            label.lineSpacing = 0.95f;
            canvas.AddComponent<GoalLine>().SetupInEditor(camp.GetComponent<QuestController>(),
                camp.GetComponent<ExpeditionController>(), canvas.GetComponent<QuestWindow>(), panel, button, label, warning);
            panel.SetActive(false);
        }

        /// <summary>
        /// Бейджи на кнопках слева (плейтест 17.12, пункт 9): кружок в правом верхнем углу кнопки — LeftBadges.
        /// </summary>
        private static void BuildBadges(GameObject canvas, CampController camp, Font font)
        {
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            LeftBadges.Badge Make(string buttonName)
            {
                Transform button = canvas.transform.Find(buttonName);
                var badge = new LeftBadges.Badge();
                if (button == null)
                {
                    Debug.LogWarning("[Base] Нет кнопки для бейджа: " + buttonName);
                    return badge;
                }
                // Тёмная обводка + цветной кружок + текст; клики проходят в кнопку. На правом краю по центру —
                // не налезает на соседние кнопки (они рисуются позже и закрыли бы угол)
                GameObject root = CreatePanel(button, "Badge", knob, new Vector2(1f, 0.5f), new Vector2(12f, 0f),
                    new Vector2(44f, 44f), new Vector2(0.5f, 0.5f));
                Image outline = root.GetComponent<Image>();
                outline.color = new Color(0.08f, 0.08f, 0.08f, 0.95f);
                outline.raycastTarget = false;
                GameObject circle = CreatePanel(root.transform, "Circle", knob, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
                badge.circle = circle.GetComponent<Image>();
                badge.circle.raycastTarget = false;
                badge.label = CreateText(circle.transform, "Text", font, 24, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(40f, 36f));
                badge.label.fontStyle = FontStyle.Bold;
                badge.label.raycastTarget = false;
                badge.root = root;
                root.SetActive(false);
                return badge;
            }
            var toast = canvas.GetComponentInChildren<QuestToast>(true);
            canvas.AddComponent<LeftBadges>().SetupInEditor(camp, toast, Make("TraderButton"), Make("QuestsButton"),
                Make("SurvivorsButton"), Make("StashButton"), Make("BuildMenuButton"));
        }

        private static GameObject CreateWindow(Transform parent, string name, Sprite sprite, Vector2 anchor,
            Vector2 position, Vector2 pivot, float width)
        {
            GameObject window = CreatePanel(parent, name, sprite, anchor, position, new Vector2(width, 100f), pivot);
            var image = window.GetComponent<Image>();
            image.color = DarkPanel;
            image.raycastTarget = true;
            var layout = window.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 14, 18);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            window.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return window;
        }

        /// <summary>
        /// Задания (этап 8.1): QuestController на Camp, кнопка «Задания» слева над «Выжившими», окно-журнал сверху
        /// по центру и плашка «Новое задание / выполнено» сверху (ждёт, пока открыт итог рейда или отчёт о ночи).
        /// </summary>
        private static void BuildQuests(GameObject canvas, CampController camp, DayCycle dayCycle, Font font, Sprite sprite,
            GameObject nightReport)
        {
            var quests = camp.gameObject.AddComponent<QuestController>();
            quests.SetupInEditor(QuestsMenu.GetOrCreateDatabase(), dayCycle);
            // Истории выживших (8.4): просьбы и ссоры
            camp.gameObject.AddComponent<SurvivorStories>().SetupInEditor(quests, QuestsMenu.GetOrCreateStorySettings());
            // Заказы на рейд (8.5)
            camp.gameObject.AddComponent<RaidContracts>().SetupInEditor(quests, QuestsMenu.GetOrCreateContractSettings());

            Button openButton = CreateButton(canvas.transform, "QuestsButton", sprite, font, LeftFont,
                new Vector2(0f, 0f), new Vector2(LeftColumnX, LeftRow(3)), new Vector2(LeftColumnWidth, LeftHeight),
                new Color(0.45f, 0.3f, 0.5f, 0.95f), out Text openLabel);

            GameObject window = CreateWindow(canvas.transform, "QuestWindow", sprite,
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(0.5f, 1f), 1000f);
            window.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Text title = CreateLayoutText(window.transform, "Title", font, 38, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Text summary = CreateLayoutText(window.transform, "Summary", font, 24, TextAnchor.UpperLeft);

            // Вкладки: все / сюжет / сезон / просьбы / заказы (QuestWindow.Tab)
            var tabs = new GameObject("Tabs", typeof(RectTransform));
            tabs.transform.SetParent(window.transform, false);
            var tabsLayout = tabs.AddComponent<HorizontalLayoutGroup>();
            tabsLayout.spacing = 8f;
            tabsLayout.childControlWidth = true;
            tabsLayout.childControlHeight = true;
            tabsLayout.childForceExpandWidth = true;
            tabsLayout.childForceExpandHeight = true;
            AddLayoutHeight(tabs, 56f);
            string[] tabNames = { "TabAll", "TabStory", "TabSeason", "TabRequests", "TabContracts" };
            var tabButtons = new Button[tabNames.Length];
            var tabLabels = new Text[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                tabButtons[i] = CreateButton(tabs.transform, tabNames[i], sprite, font, 22,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 56f),
                    new Color(0.22f, 0.22f, 0.25f, 0.95f), out tabLabels[i]);
            }

            // Список заданий в окне прокрутки: высота по строкам, но не выше 640 (QuestWindow.FitRows)
            var scrollGo = new GameObject("RowsScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            scrollGo.transform.SetParent(window.transform, false);
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            var scrollElement = scrollGo.AddComponent<LayoutElement>();
            scrollElement.preferredHeight = 400f;
            var rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(scrollGo.transform, false);
            var rowsRect = (RectTransform)rowsGo.transform;
            rowsRect.anchorMin = new Vector2(0f, 1f);
            rowsRect.anchorMax = new Vector2(1f, 1f);
            rowsRect.pivot = new Vector2(0.5f, 1f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            rowsGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.content = rowsRect;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var rowsLayout = rowsGo.AddComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = 8f;
            rowsLayout.childControlWidth = true;
            rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;
            // Строка: текст задания слева (по содержимому), «Забрать награду» справа
            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(rowsGo.transform, false);
            var rowImage = row.GetComponent<Image>();
            rowImage.sprite = sprite;
            rowImage.type = Image.Type.Sliced;
            rowImage.color = new Color(0.18f, 0.2f, 0.26f, 0.95f);
            var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(16, 16, 10, 12);
            rowLayout.spacing = 12f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;
            Text info = CreateLayoutText(row.transform, "Info", font, 24, TextAnchor.UpperLeft);
            info.lineSpacing = 1.05f;
            info.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button claim = CreateButton(row.transform, "ClaimButton", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 70f),
                new Color(0.25f, 0.55f, 0.3f, 0.95f), out _);
            var claimElement = claim.gameObject.AddComponent<LayoutElement>();
            claimElement.minWidth = 220f;
            claimElement.preferredWidth = 220f;
            claimElement.minHeight = 70f;
            claimElement.preferredHeight = 70f;
            row.SetActive(false);

            Text empty = CreateLayoutText(window.transform, "Empty", font, 26, TextAnchor.UpperCenter);

            var footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(window.transform, false);
            var footerLayout = footer.AddComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 12f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = true;
            footerLayout.childForceExpandHeight = true;
            AddLayoutHeight(footer, 70f);
            Button diary = CreateButton(footer.transform, "DiaryButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.5f, 0.38f, 0.2f, 0.95f), out Text diaryLabel);
            Button debugComplete = CreateButton(footer.transform, "DebugCompleteButton", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.15f, 0.35f, 0.2f, 0.9f), out Text debugCompleteLabel);
            Button close = CreateButton(footer.transform, "CloseButton", sprite, font, 30,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);

            // Дневник деда: лист бумаги по центру, тёмный текст без обводки
            GameObject paper = CreateWindow(canvas.transform, "QuestRecordWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(0.5f, 0.5f), 860f);
            paper.GetComponent<Image>().color = new Color(0.92f, 0.87f, 0.74f, 0.98f);
            paper.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(40, 40, 28, 24);
            var ink = new Color(0.2f, 0.15f, 0.1f);
            Text recordTitle = CreateLayoutText(paper.transform, "Title", font, 36, TextAnchor.UpperCenter);
            recordTitle.fontStyle = FontStyle.Bold;
            Text recordBody = CreateLayoutText(paper.transform, "Body", font, 28, TextAnchor.UpperLeft);
            recordBody.lineSpacing = 1.1f;
            Text recordPage = CreateLayoutText(paper.transform, "Page", font, 22, TextAnchor.UpperCenter);
            foreach (Text inkText in new[] { recordTitle, recordBody, recordPage })
            {
                inkText.color = ink;
                Object.DestroyImmediate(inkText.GetComponent<Outline>());
            }
            var paperFooter = new GameObject("Footer", typeof(RectTransform));
            paperFooter.transform.SetParent(paper.transform, false);
            var paperFooterLayout = paperFooter.AddComponent<HorizontalLayoutGroup>();
            paperFooterLayout.spacing = 12f;
            paperFooterLayout.childControlWidth = true;
            paperFooterLayout.childControlHeight = true;
            paperFooterLayout.childForceExpandWidth = true;
            paperFooterLayout.childForceExpandHeight = true;
            AddLayoutHeight(paperFooter, 64f);
            var paperButton = new Color(0.45f, 0.33f, 0.2f, 0.95f);
            Button prev = CreateButton(paperFooter.transform, "PrevButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 64f), paperButton, out Text prevLabel);
            Button next = CreateButton(paperFooter.transform, "NextButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 64f), paperButton, out Text nextLabel);
            Button paperClose = CreateButton(paperFooter.transform, "CloseButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 64f), paperButton, out Text paperCloseLabel);
            var recordWindow = canvas.AddComponent<QuestRecordWindow>();
            recordWindow.SetupInEditor(quests, paper, recordTitle, recordBody, recordPage, prev, prevLabel, next, nextLabel,
                paperClose, paperCloseLabel);
            paper.SetActive(false);

            var questWindow = canvas.AddComponent<QuestWindow>();
            questWindow.SetupInEditor(quests, openButton, openLabel, window, title, summary, row, empty, debugComplete,
                debugCompleteLabel, close, closeLabel, diary, diaryLabel, recordWindow);
            questWindow.SetupScrollInEditor(scrollElement, rowsRect, 580f);
            questWindow.SetupTabsInEditor(tabButtons, tabLabels);
            window.SetActive(false);

            // Плашка сверху по центру (правее часов)
            GameObject toast = CreatePanel(canvas.transform, "QuestToast", sprite,
                new Vector2(0.5f, 1f), new Vector2(40f, -112f), new Vector2(640f, 60f), new Vector2(0.5f, 1f));
            toast.GetComponent<Image>().color = new Color(0.3f, 0.2f, 0.38f, 0.92f);
            toast.GetComponent<Image>().raycastTarget = true;
            Button toastButton = toast.AddComponent<Button>();
            Text toastText = CreateText(toast.transform, "ToastText", font, 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 56f));
            toastText.supportRichText = true;
            toast.SetActive(false);
            Transform raidResult = canvas.transform.Find("RaidResultWindow");
            canvas.AddComponent<QuestToast>().SetupInEditor(quests, questWindow, toast, toastText, toastButton,
                new[] { raidResult != null ? raidResult.gameObject : null, nightReport, paper,
                    canvas.transform.Find("AwayWindow")?.gameObject }); // сводка «Пока тебя не было» — плашки ждут
        }

        /// <summary>
        /// Окно «Эфир» (события вышки, 8.3) по центру: перехват сигнала, награда, ответ (основная кнопка, «не отвечать»),
        /// внизу «Закрыть». Открывается кнопкой на панели вышки и нажатием на плашку сверху.
        /// </summary>
        private static void BuildRadioEventWindow(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "RadioEventWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(0.5f, 0.5f), 900f);
            window.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.08f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.55f, 0.95f, 0.6f);
            Text body = CreateLayoutText(window.transform, "Body", font, 26, TextAnchor.UpperLeft);
            body.lineSpacing = 1.08f;

            var answers = new GameObject("Answers", typeof(RectTransform));
            answers.transform.SetParent(window.transform, false);
            var answersLayout = answers.AddComponent<HorizontalLayoutGroup>();
            answersLayout.spacing = 12f;
            answersLayout.childControlWidth = true;
            answersLayout.childControlHeight = true;
            answersLayout.childForceExpandWidth = true;
            answersLayout.childForceExpandHeight = true;
            AddLayoutHeight(answers, 72f);
            var buttons = new Button[2];
            var labels = new Text[2];
            var colors = new[] { new Color(0.25f, 0.55f, 0.3f, 0.95f), new Color(0.45f, 0.3f, 0.25f, 0.95f) };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = CreateButton(answers.transform, "Answer" + i, sprite, font, 26,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 72f), colors[i], out labels[i]);
            }
            Button close = CreateButton(window.transform, "CloseButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 64f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 64f);
            window.SetActive(false);

            canvas.AddComponent<RadioEventWindow>().SetupInEditor(camp.GetComponent<RadioEventController>(), window,
                title, body, buttons, labels, close, closeLabel, canvas.GetComponent<QuestToast>());
        }

        /// <summary>
        /// Торговец у фургона: выходит из кабины и ждёт у навеса лицом к воротам (<see cref="ArrivingFigure"/>).
        /// Модель — скин Skin_trader (Survival Life → Models → Setup Skins из Art/Models/Characters/trader.fbx);
        /// нет скина — капсула.
        /// </summary>
        private static void BuildTraderFigure(Transform van)
        {
            var door = new Vector3(-2.1f, 0f, 1f);     // у двери кабины
            var stand = new Vector3(-2.5f, 0f, -0.6f); // перед навесом (навес на 2 м — шляпа под ним не влезает)
            // Лицом к воротам: они в начале координат Gate, фургон — его дочерний объект без поворота
            GameObject figure = BuildArrivingFigure(van, "Trader", "trader", 2.3f, door, stand, -van.localPosition);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(figure.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            body.transform.localScale = new Vector3(0.7f, 1.15f, 0.7f);
            body.GetComponent<MeshRenderer>().sharedMaterial =
                PrototypeSceneBuilder.GetOrCreateMaterial("Trader", new Color(0.4f, 0.3f, 0.2f));
        }

        /// <summary>
        /// Гость, который приходит и ждёт (<see cref="ArrivingFigure"/>): дочерний объект parent, точки и куда смотреть —
        /// в координатах parent. Скин — Data/Skins/Skin_&lt;skinId&gt; (рост и скорость шага — из него); нет скина — видны
        /// «кубики», которые добавит вызывающий. Коллайдер — чтобы герой не проходил сквозь.
        /// </summary>
        private static GameObject BuildArrivingFigure(Transform parent, string name, string skinId, float height,
            Vector3 start, Vector3 stand, Vector3 lookAt)
        {
            var figure = new GameObject(name);
            figure.transform.SetParent(parent, false);
            var capsule = figure.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            capsule.height = height;
            capsule.radius = 0.35f;
            Vector3 look = lookAt - stand;
            look.y = 0f;
            float yaw = Quaternion.LookRotation(look).eulerAngles.y;
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_" + skinId + ".asset");
            float walkSpeed = skin != null ? skin.runSpeed * 0.5f : 1.6f; // клип ходьбы — Speed 0.5
            figure.AddComponent<ArrivingFigure>().SetupInEditor(skin, start, stand, yaw, walkSpeed);
            figure.transform.localPosition = stand;
            figure.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return figure;
        }
        /// <summary>
        /// Торговец (8.3): кнопка «Торговец» слева над «Заданиями», окно по центру (статус, обмены, спецпредложения
        /// за рекламу), затемнение-заглушка видеорекламы поверх всего.
        /// </summary>
        private static void BuildTrader(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            Button openButton = CreateButton(canvas.transform, "TraderButton", sprite, font, LeftFont,
                new Vector2(0f, 0f), new Vector2(LeftColumnX, LeftRow(4)), new Vector2(LeftColumnWidth, LeftHeight),
                new Color(0.4f, 0.35f, 0.25f, 0.95f), out Text openLabel);

            GameObject window = CreateWindow(canvas.transform, "TraderWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(0.5f, 0.5f), 820f);
            window.GetComponent<Image>().color = new Color(0.1f, 0.08f, 0.06f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.8f, 0.45f);
            Text status = CreateLayoutText(window.transform, "Status", font, 26, TextAnchor.UpperLeft);
            Text barterHeader = CreateLayoutText(window.transform, "BarterHeader", font, 26, TextAnchor.UpperLeft);
            barterHeader.fontStyle = FontStyle.Bold;
            // Строк — сколько обменов за приезд (TraderSettings.barterSlots, с 17.12 — 5)
            int barterRows = Mathf.Max(4, TraderMenu.GetOrCreateSettings().barterSlots);
            var barterTexts = new Text[barterRows];
            var barterButtons = new Button[barterRows];
            var barterLabels = new Text[barterRows];
            for (int i = 0; i < barterTexts.Length; i++)
            {
                barterTexts[i] = CreateTraderRow(window.transform, "Barter" + i, font, sprite,
                    new Color(0.25f, 0.5f, 0.3f, 0.95f), out barterButtons[i], out barterLabels[i]);
            }
            Text specialHeader = CreateLayoutText(window.transform, "SpecialHeader", font, 26, TextAnchor.UpperLeft);
            specialHeader.fontStyle = FontStyle.Bold;
            var specialTexts = new Text[2];
            var specialButtons = new Button[2];
            var specialLabels = new Text[2];
            for (int i = 0; i < specialTexts.Length; i++)
            {
                specialTexts[i] = CreateTraderRow(window.transform, "Special" + i, font, sprite,
                    new Color(0.7f, 0.5f, 0.15f, 0.95f), out specialButtons[i], out specialLabels[i]);
            }
            Button debug = CreateButton(window.transform, "DebugArriveButton", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 54f),
                new Color(0.2f, 0.28f, 0.45f, 0.95f), out Text debugLabel);
            AddLayoutHeight(debug.gameObject, 54f);
            Button close = CreateButton(window.transform, "CloseButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 64f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 64f);
            window.SetActive(false);

            // Заглушка видеорекламы: затемнение на весь экран, отсчёт, «Пропустить»
            var overlay = new GameObject("AdOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            var overlayRect = overlay.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.92f);
            Text adText = CreateText(overlay.transform, "Text", font, 44, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 300f));
            Button skip = CreateButton(overlay.transform, "SkipButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(460f, 70f),
                new Color(0.35f, 0.35f, 0.35f, 0.95f), out Text skipLabel);
            overlay.SetActive(false);
            var ads = canvas.AddComponent<RewardedAdsStub>();
            ads.SetupInEditor(overlay, adText, skip, skipLabel);

            canvas.AddComponent<TraderWindow>().SetupInEditor(camp.GetComponent<TraderController>(), ads, window, title,
                status, barterHeader, barterTexts, barterButtons, barterLabels, specialHeader, specialTexts, specialButtons,
                specialLabels, debug, debugLabel, close, closeLabel, openButton, openLabel, canvas.GetComponent<QuestToast>());
        }

        /// <summary>
        /// Прокачка героя (сделал напарник): окно навыков HeroSkillsWindow строит себя само, генератор только вешает
        /// компонент и даёт настройки; кнопка «Герой · ур. N» справа под отладочными кнопками.
        /// </summary>
        private static void BuildHeroSkills(GameObject canvas, Font font, Sprite sprite)
        {
            HeroProgressionSettings progression = HeroProgressionMenu.GetOrCreate();
            var window = canvas.AddComponent<HeroSkillsWindow>();
            var so = new SerializedObject(window);
            so.FindProperty("settings").objectReferenceValue = progression;
            so.FindProperty("panelSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            Button open = CreateButton(canvas.transform, "HeroButton", sprite, font, LeftFont,
                new Vector2(1f, 1f), new Vector2(RightColumnX, RightRow(1)), new Vector2(RightWidth, LeftHeight),
                new Color(0.3f, 0.3f, 0.42f, 0.95f), out Text label);
            canvas.AddComponent<HeroButton>().SetupInEditor(progression, window, open, label);
        }

        /// <summary>
        /// Ссора выживших (8.4): окно по центру (повод, три решения, «Закрыть») и кнопка «Ссора — рассудить»
        /// в окне выживших под сводкой (видна, пока ссора идёт).
        /// </summary>
        /// <summary>Рейдеры (9.1): кнопка справа под «Героем» и окно гонца / состояния банды по центру.</summary>
        private static void BuildRaiders(GameObject canvas, CampController camp, DayCycle dayCycle, Font font, Sprite sprite)
        {
            camp.GetComponent<RaiderController>().SetDayCycleInEditor(dayCycle);
            Button openButton = CreateButton(canvas.transform, "RaiderButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(RightColumnX, RightRow(2)), new Vector2(RightWidth, LeftHeight),
                new Color(0.32f, 0.3f, 0.28f, 0.95f), out Text openLabel);
            openButton.gameObject.SetActive(false);

            GameObject window = CreateWindow(canvas.transform, "RaiderWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(0.5f, 0.5f), 900f);
            window.GetComponent<Image>().color = new Color(0.12f, 0.07f, 0.06f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.55f, 0.45f);
            Text body = CreateLayoutText(window.transform, "Body", font, 26, TextAnchor.UpperLeft);
            body.supportRichText = true;
            // Чёрный рынок (9.6): до трёх лотов — видны, только когда гонец пришёл торговать
            var marketButtons = new Button[3];
            var marketLabels = new Text[3];
            for (int i = 0; i < marketButtons.Length; i++)
            {
                marketButtons[i] = WindowButton(window, "MarketLot" + i, font, sprite, new Color(0.35f, 0.25f, 0.4f, 0.95f), 76f,
                    out marketLabels[i]);
                marketLabels[i].fontSize = 24;
                marketLabels[i].supportRichText = true;
            }
            Button pay = WindowButton(window, "PayButton", font, sprite, new Color(0.25f, 0.5f, 0.3f, 0.95f), 64f, out Text payLabel);
            Button haggle = WindowButton(window, "HaggleButton", font, sprite, new Color(0.6f, 0.45f, 0.15f, 0.95f), 78f, out Text haggleLabel);
            Button refuse = WindowButton(window, "RefuseButton", font, sprite, new Color(0.55f, 0.2f, 0.15f, 0.95f), 78f, out Text refuseLabel);
            Button shoot = WindowButton(window, "ShootButton", font, sprite, new Color(0.35f, 0.1f, 0.08f, 0.95f), 64f, out Text shootLabel);
            Button debugThreat = WindowButton(window, "DebugThreatButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugThreatLabel);
            Button debugEnvoy = WindowButton(window, "DebugEnvoyButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugEnvoyLabel);
            Button debugRaid = WindowButton(window, "DebugRaidButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugRaidLabel);
            Button debugCamp = WindowButton(window, "DebugCampButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugCampLabel);
            Button debugMarket = WindowButton(window, "DebugMarketButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugMarketLabel);
            Button close = WindowButton(window, "CloseButton", font, sprite, new Color(0.3f, 0.3f, 0.3f, 0.95f), 64f, out Text closeLabel);
            window.SetActive(false);

            var raiderWindow = canvas.AddComponent<RaiderWindow>();
            raiderWindow.SetupInEditor(camp.GetComponent<RaiderController>(), window, title, body,
                pay, payLabel, haggle, haggleLabel, refuse, refuseLabel, shoot, shootLabel, debugThreat, debugThreatLabel,
                debugEnvoy, debugEnvoyLabel, debugRaid, debugRaidLabel, close, closeLabel, openButton, openLabel,
                canvas.GetComponent<QuestToast>());
            raiderWindow.SetupCampDebugInEditor(debugCamp, debugCampLabel);
            raiderWindow.SetupMarketInEditor(marketButtons, marketLabels, debugMarket, debugMarketLabel);
        }

        /// <summary>Окно «Дед» (финал личной линии): лечить или отпустить, курс лечения. Кнопка — под кнопкой рейдеров.</summary>
        private static void BuildGrandpa(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            Button openButton = CreateButton(canvas.transform, "GrandpaButton", sprite, font, 22,
                new Vector2(1f, 1f), new Vector2(RightColumnX, RightRow(3)), new Vector2(RightWidth, LeftHeight),
                new Color(0.35f, 0.3f, 0.22f, 0.95f), out Text openLabel);
            openButton.gameObject.SetActive(false);

            GameObject window = CreateWindow(canvas.transform, "GrandpaWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(0.5f, 0.5f), 860f);
            window.GetComponent<Image>().color = new Color(0.13f, 0.11f, 0.08f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.95f, 0.85f, 0.6f);
            Text body = CreateLayoutText(window.transform, "Body", font, 26, TextAnchor.UpperLeft);
            body.supportRichText = true;
            Button treat = WindowButton(window, "TreatButton", font, sprite, new Color(0.25f, 0.5f, 0.3f, 0.95f), 78f, out Text treatLabel);
            Button dose = WindowButton(window, "DoseButton", font, sprite, new Color(0.25f, 0.5f, 0.3f, 0.95f), 64f, out Text doseLabel);
            Button letGo = WindowButton(window, "LetGoButton", font, sprite, new Color(0.4f, 0.32f, 0.3f, 0.95f), 78f, out Text letGoLabel);
            Button debugSkip = WindowButton(window, "DebugSkipButton", font, sprite, new Color(0.2f, 0.28f, 0.45f, 0.95f), 50f, out Text debugSkipLabel);
            Button close = WindowButton(window, "CloseButton", font, sprite, new Color(0.3f, 0.3f, 0.3f, 0.95f), 64f, out Text closeLabel);
            window.SetActive(false);

            canvas.AddComponent<GrandpaWindow>().SetupInEditor(camp.GetComponent<GrandpaController>(), window, title, body,
                treat, treatLabel, dose, doseLabel, letGo, letGoLabel, debugSkip, debugSkipLabel,
                close, closeLabel, openButton, openLabel, canvas.GetComponent<QuestToast>());
        }

        /// <summary>
        /// Обучение на базе (10А): карточка подсказки сверху справа от центра (записка деда / мысль Вилли,
        /// «Понятно», «Пропустить обучение»), рамка вокруг нужной кнопки и стрелка над участком. Окна ищет по именам.
        /// </summary>
        private static void BuildTutorial(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            // Слой на весь экран, клики не ловит: карточка, поверх неё рамка и стрелка (скрипт держит слой поверх окон)
            var layer = new GameObject("Tutorial", typeof(RectTransform));
            layer.transform.SetParent(canvas.transform, false);
            var layerRect = layer.GetComponent<RectTransform>();
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.offsetMin = layerRect.offsetMax = Vector2.zero;

            GameObject card = CreateWindow(layer.transform, "TutorialCard", sprite,
                new Vector2(0.5f, 1f), new Vector2(300f, -190f), new Vector2(0.5f, 1f), 620f);
            Text title = CreateLayoutText(card.transform, "Title", font, 26, TextAnchor.UpperLeft);
            Text body = CreateLayoutText(card.transform, "Body", font, 24, TextAnchor.UpperLeft);
            var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(card.transform, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 12f;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;
            AddLayoutHeight(row, 50f);
            Button skip = CreateButton(row.transform, "SkipButton", sprite, font, 20,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 50f), new Color(0f, 0f, 0f, 0.12f), out Text skipLabel);
            skipLabel.fontStyle = FontStyle.Normal;
            StretchLabel(skipLabel);
            Button ok = CreateButton(row.transform, "OkButton", sprite, font, 24,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 50f), new Color(0.3f, 0.45f, 0.3f, 0.95f), out Text okLabel);
            StretchLabel(okLabel);
            // На «бумаге» записки обводка текста грязнит — убрать (у «Понятно» оставить)
            foreach (Text text in new[] { title, body, skipLabel })
            {
                Object.DestroyImmediate(text.GetComponent<Outline>());
            }
            card.SetActive(false);

            // Рамка: четыре полосы, мигает через CanvasGroup; клики не ловит
            var frame = new GameObject("TutorialHighlight", typeof(RectTransform), typeof(CanvasGroup));
            frame.transform.SetParent(layer.transform, false);
            var frameRect = frame.GetComponent<RectTransform>();
            frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = new Vector2(0.5f, 0.5f);
            frameRect.sizeDelta = new Vector2(100f, 100f);
            var group = frame.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            foreach ((string name, Vector2 min, Vector2 max, Vector2 size) in new[]
                     {
                         ("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 6f)),
                         ("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f)),
                         ("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(6f, 0f)),
                         ("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(6f, 0f)),
                     })
            {
                var bar = new GameObject(name, typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(frame.transform, false);
                var rect = bar.GetComponent<RectTransform>();
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = size;
                var image = bar.GetComponent<Image>();
                image.color = new Color(1f, 0.85f, 0.2f, 1f);
                image.raycastTarget = false;
            }
            frame.SetActive(false);

            Text arrow = CreateText(layer.transform, "TutorialArrow", font, 80, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 110f), new Vector2(0.5f, 0f));
            arrow.text = "▼";
            arrow.color = new Color(1f, 0.85f, 0.2f);
            arrow.raycastTarget = false;
            var outline = arrow.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(3f, -3f);
            arrow.gameObject.SetActive(false);

            Transform Find(string name) => canvas.transform.Find(name);
            GameObject FindGo(string name) => Find(name) != null ? Find(name).gameObject : null;
            canvas.AddComponent<TutorialGuide>().SetupInEditor(camp, canvas.GetComponent<LotInfoPanel>(), card, title, body,
                ok, okLabel, skip, skipLabel, canvas.GetComponent<RectTransform>(), frameRect, arrow.rectTransform,
                Find("RaidButton") as RectTransform, Find("InteractButton") as RectTransform,
                FindGo("LoadoutWindow"), FindGo("RadioEventWindow"),
                new[] { FindGo("RaidResultWindow"), FindGo("NightReportWindow"), FindGo("QuestRecordWindow"), FindGo("AwayWindow") });
        }

        /// <summary>
        /// Компактно (17.12): кнопка строки растягивается на всю строку и уходит под текст — нажать можно в любом месте,
        /// подпись действия («Сделать», «Вещи», «Отправить») остаётся на прежнем месте справа. Другие кнопки строки
        /// («Снять», отладка) — поверх, как были. Скрипты окон не меняются: имена и порядок поиска те же.
        /// </summary>
        private static void SpreadButtonOverRow(GameObject row, string buttonName)
        {
            var rect = (RectTransform)row.transform.Find(buttonName);
            Vector2 oldPosition = rect.anchoredPosition;
            Vector2 oldSize = rect.sizeDelta;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.SetAsFirstSibling();
            var rowImage = row.GetComponent<Image>();
            var buttonImage = rect.GetComponent<Image>();
            if (rowImage != null && buttonImage != null)
            {
                Color c = rowImage.color;
                buttonImage.color = new Color(Mathf.Min(1f, c.r * 1.25f + 0.03f), Mathf.Min(1f, c.g * 1.25f + 0.03f),
                    Mathf.Min(1f, c.b * 1.25f + 0.03f), c.a);
                rowImage.color = new Color(0f, 0f, 0f, 0f);
            }
            var label = rect.Find("Label") as RectTransform;
            if (label != null)
            {
                label.anchorMin = label.anchorMax = new Vector2(1f, 0.5f);
                label.anchoredPosition = oldPosition;
                label.sizeDelta = oldSize;
                var text = label.GetComponent<Text>();
                text.color = new Color(0.75f, 1f, 0.7f);
            }
            foreach (Transform child in row.transform)
            {
                var text = child.GetComponent<Text>();
                if (text != null)
                {
                    text.raycastTarget = false; // текст не перехватывает нажатие строки
                }
            }
        }

        private static void StretchLabel(Text label, float padding = 10f)
        {
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(-padding * 2f, -4f);
        }

        private static Button WindowButton(GameObject window, string name, Font font, Sprite sprite, Color color, float height,
            out Text label)
        {
            Button button = CreateButton(window.transform, name, sprite, font, height > 55f ? 28 : 22,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, height), color, out label);
            AddLayoutHeight(button.gameObject, height);
            StretchLabel(label); // окно растягивает кнопку — подпись (с пояснением мелко) тоже на всю ширину
            return button;
        }

        private static void BuildConflictWindow(GameObject canvas, CampController camp, Font font, Sprite sprite)
        {
            GameObject window = CreateWindow(canvas.transform, "ConflictWindow", sprite,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(0.5f, 0.5f), 960f);
            window.GetComponent<Image>().color = new Color(0.12f, 0.07f, 0.07f, 0.97f);
            Text title = CreateLayoutText(window.transform, "Title", font, 36, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.6f, 0.5f);
            Text body = CreateLayoutText(window.transform, "Body", font, 26, TextAnchor.UpperLeft);
            var buttons = new Button[3];
            var labels = new Text[3];
            var colors = new[]
            {
                new Color(0.25f, 0.4f, 0.55f, 0.95f), new Color(0.25f, 0.4f, 0.55f, 0.95f), new Color(0.25f, 0.5f, 0.3f, 0.95f),
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = CreateButton(window.transform, "Answer" + i, sprite, font, 26,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 64f), colors[i], out labels[i]);
                AddLayoutHeight(buttons[i].gameObject, 78f);
                StretchLabel(labels[i]);
            }
            Button close = CreateButton(window.transform, "CloseButton", sprite, font, 28,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 60f),
                new Color(0.3f, 0.3f, 0.3f, 0.95f), out Text closeLabel);
            AddLayoutHeight(close.gameObject, 60f);
            window.SetActive(false);

            Transform survivorsWindow = canvas.transform.Find("SurvivorsWindow");
            Button alert = CreateButton(survivorsWindow, "ConflictButton", sprite, font, 26,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 60f),
                new Color(0.7f, 0.3f, 0.2f, 0.95f), out Text alertLabel);
            AddLayoutHeight(alert.gameObject, 60f);
            alert.transform.SetSiblingIndex(2); // под заголовком и сводкой
            alert.gameObject.SetActive(false);

            canvas.AddComponent<SurvivorConflictWindow>().SetupInEditor(camp.GetComponent<SurvivorStories>(), window, title,
                body, buttons, labels, close, closeLabel, alert, alertLabel, canvas.GetComponent<QuestToast>());
        }

        /// <summary>Строка окна торговца: текст слева (растягивается), кнопка справа.</summary>
        /// <summary>
        /// Строка торговца — одна широкая кнопка (17.12, компактно): слева что на что меняешь и сколько осталось,
        /// справа мелко — действие («Обменять» / «Не хватает» / «Смотреть рекламу»).
        /// </summary>
        private static Text CreateTraderRow(Transform parent, string name, Font font, Sprite sprite, Color buttonColor,
            out Button button, out Text label)
        {
            button = CreateButton(parent, name, sprite, font, 22,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 66f), buttonColor, out label);
            AddLayoutHeight(button.gameObject, 66f);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.72f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.sizeDelta = new Vector2(-16f, 0f);
            labelRect.anchoredPosition = new Vector2(-8f, 0f);
            label.alignment = TextAnchor.MiddleRight;
            label.color = new Color(1f, 0.95f, 0.8f);
            Text text = CreateText(button.transform, "Text", font, 23, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(560f, 62f), new Vector2(0f, 0.5f));
            text.supportRichText = true;
            text.lineSpacing = 0.92f;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Текст внутри окна: высота по содержимому, ширина — по окну.</summary>
        private static Text CreateLayoutText(Transform parent, string name, Font font, int size, TextAnchor alignment)
        {
            Text text = CreateText(parent, name, font, size, alignment,
                new Vector2(0.5f, 1f), Vector2.zero, new Vector2(100f, 40f));
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            return text;
        }

        private static void AddLayoutHeight(GameObject go, float height)
        {
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
        }

        /// <summary>Заполнение полосы: растянуто по высоте, ширина — anchorMax.x (0..1).</summary>
        private static RectTransform CreateFill(Transform parent, Color color, out Image image)
        {
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(parent, false);
            var rect = fill.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image = fill.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        /// <summary>Кнопка «×» в правом верхнем углу окна (вне раскладки).</summary>
        private static Button CreateCornerClose(Transform window, Sprite sprite, Font font)
        {
            Button close = CreateButton(window, "CloseButton", sprite, font, 44,
                new Vector2(1f, 1f), new Vector2(-34f, -34f), new Vector2(56f, 56f),
                new Color(0.35f, 0.35f, 0.35f, 0.95f), out Text label);
            label.text = "×";
            close.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return close;
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor alignment,
            Vector2 anchor, Vector2 position, Vector2 sizeDelta, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = sizeDelta;
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static GameObject CreatePanel(Transform parent, string name, Sprite sprite, Vector2 anchor,
            Vector2 position, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0f, 0f, 0f, 0.55f);
            image.raycastTarget = false;
            return go;
        }

        private static Button CreateButton(Transform parent, string name, Sprite sprite, Font font, int fontSize,
            Vector2 anchor, Vector2 position, Vector2 size, Color color, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;

            label = CreateText(go.transform, "Label", font, fontSize, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, size);
            label.fontStyle = FontStyle.Bold;
            return go.GetComponent<Button>();
        }

        /// <summary>
        /// Пауза напарника (UI/PauseMenu): на базе — «сохранить и выйти в меню», Esc не открывает (закрывает окна построек).
        /// Кнопка «II» — в верхней полосе между ресурсами и складом (стандартное место справа занято кнопками базы).
        /// </summary>
        private static void BuildPause()
        {
            PrototypeSceneBuilder.AddPauseMenu(false, false);
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            var so = new SerializedObject(pause);
            so.FindProperty("buttonOffset").vector2Value = new Vector2(-340f, -3f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>База — первая сцена сборки; если есть главное меню — сразу после него (с меню стартует игра).</summary>
        private static void MakeStartScene(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            int index = scenes.Count > 0 && scenes[0].path == MainMenuScenePath ? 1 : 0;
            scenes.Insert(index, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    }
}
