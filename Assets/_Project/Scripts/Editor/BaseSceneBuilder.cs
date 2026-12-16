using System.Collections.Generic;
using System.IO;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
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
            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>().SetDatabaseInEditor(items);

            Material lotMat = PrototypeSceneBuilder.GetOrCreateMaterial("Lot", new Color(0.78f, 0.72f, 0.55f));
            Material buildingMat = PrototypeSceneBuilder.GetOrCreateMaterial("Building", Color.white);

            BuildFarm(groundMat, wallMat, metalMat);
            BaseCameraController cameraController = SetupCamera();
            CampController camp = BuildLots(lotMat, buildingMat, cameraController);
            BuildUi(camp);

            EditorSceneManager.SaveScene(scene, ScenePath);
            MakeStartScene(ScenePath);

            Debug.Log("[Survival Life] База создана: " + ScenePath + ". Она теперь стартовая сцена. Нажми Play.");
        }

        // Ограда базы: квадрат ±FenceHalf, ворота на юге.
        private const float FenceHalf = 16f;
        private const float GateHalf = 1.5f;

        private static void BuildFarm(Material ground, Material wall, Material metal)
        {
            var farm = new GameObject("Farm").transform;

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.SetParent(farm, false);
            plane.transform.localScale = new Vector3(5f, 1f, 5f);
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

            // Старая радиовышка деда — завязка сюжета (декорация, не участок)
            PrototypeSceneBuilder.CreateBox("OldRadioTower", new Vector3(-13.5f, 5f, -13.5f), new Vector3(0.4f, 10f, 0.4f), metal, farm);
            PrototypeSceneBuilder.CreateBox("OldRadioTower_Top", new Vector3(-13.5f, 10.2f, -13.5f), new Vector3(1.4f, 0.3f, 1.4f), metal, farm);
        }

        private struct LotSpec
        {
            public string Id;
            public LotSize Size;
            public Vector2 Position; // X, Z
            public Vector2 Footprint; // X, Z
            public string StartBuilding;

            public LotSpec(string id, LotSize size, float x, float z, float sizeX, float sizeZ, string start = null)
            {
                Id = id;
                Size = size;
                Position = new Vector2(x, z);
                Footprint = new Vector2(sizeX, sizeZ);
                StartBuilding = start;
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
                new LotSpec("lot_large_4", LotSize.Large, 4f, 1f, 8f, 6f),

                // Малые 4×4: колонка справа и ряд снизу
                new LotSpec("lot_small_1", LotSize.Small, 12f, 9f, 4f, 4f),
                new LotSpec("lot_small_2", LotSize.Small, 12f, 2.5f, 4f, 4f),
                new LotSpec("lot_small_3", LotSize.Small, 12f, -4f, 4f, 4f),
                new LotSpec("lot_small_4", LotSize.Small, 12f, -10f, 4f, 4f),
                new LotSpec("lot_small_5", LotSize.Small, -11f, -9f, 4f, 4f),
                new LotSpec("lot_small_6", LotSize.Small, -5f, -9f, 4f, 4f),
                new LotSpec("lot_small_7", LotSize.Small, 1f, -9f, 4f, 4f),
                new LotSpec("lot_small_8", LotSize.Small, 7f, -9f, 4f, 4f),
            };

            // У ограды 3×1.5 (вдоль забора)
            int n = 1;
            foreach (float x in new[] { -9f, -3f, 3f, 9f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, p, 3f, 1.5f));
            }
            foreach (float x in new[] { -9f, -3f, 3f, 9f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, x, -p, 3f, 1.5f));
            }
            foreach (float z in new[] { -5f, 5f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, -p, z, 1.5f, 3f));
            }
            foreach (float z in new[] { -5f, 5f })
            {
                lots.Add(new LotSpec("lot_perimeter_" + n++, LotSize.Perimeter, p, z, 1.5f, 3f));
            }
            return lots;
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
                lot.SetupInEditor(spec.Id, spec.Size, spec.Footprint, plate.GetComponent<Renderer>(), buildingMat, start);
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
                if (a.xMin < -FenceHalf || a.xMax > FenceHalf || a.yMin < -FenceHalf || a.yMax > FenceHalf)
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
                new Vector2(-FenceHalf, -FenceHalf), new Vector2(FenceHalf, FenceHalf), 12f);
            return controller;
        }

        private static void BuildUi(CampController camp)
        {
            GameObject canvas = PrototypeSceneBuilder.CreateCanvas("BaseUI", 10);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite panelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Text title = CreateText(canvas.transform, "Title", font, 64, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1400f, 90f));
            title.fontStyle = FontStyle.Bold;

            Text result = CreateText(canvas.transform, "RaidResult", font, 36, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(900f, 400f));

            GameObject stashPanel = CreatePanel(canvas.transform, "StashPanel", panelSprite,
                new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(460f, 620f), new Vector2(0f, 0.5f));
            Text stash = CreateText(stashPanel.transform, "StashText", font, 32, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(420f, 580f), new Vector2(0f, 1f));

            GameObject loadoutPanel = CreatePanel(canvas.transform, "LoadoutPanel", panelSprite,
                new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(460f, 360f), new Vector2(1f, 0.5f));
            Text loadout = CreateText(loadoutPanel.transform, "LoadoutText", font, 32, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(420f, 320f), new Vector2(0f, 1f));

            Button raidButton = CreateButton(canvas.transform, "RaidButton", panelSprite, font, 48,
                new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(420f, 120f),
                new Color(0.85f, 0.35f, 0.2f, 0.95f), out Text raidLabel);

            Button resetButton = CreateButton(canvas.transform, "ResetSaveButton", panelSprite, font, 24,
                new Vector2(0f, 0f), new Vector2(170f, 50f), new Vector2(300f, 56f),
                new Color(0.2f, 0.2f, 0.2f, 0.8f), out Text resetLabel);

            BuildLotPanel(canvas, camp, font, panelSprite);

            Button debugResourcesButton = CreateButton(canvas.transform, "DebugResourcesButton", panelSprite, font, 24,
                new Vector2(0f, 0f), new Vector2(170f, 116f), new Vector2(300f, 56f),
                new Color(0.15f, 0.35f, 0.2f, 0.85f), out Text debugResourcesLabel);

            var screen = canvas.AddComponent<BaseScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("resultText").objectReferenceValue = result;
            so.FindProperty("stashText").objectReferenceValue = stash;
            so.FindProperty("loadoutText").objectReferenceValue = loadout;
            so.FindProperty("raidButton").objectReferenceValue = raidButton;
            so.FindProperty("raidButtonLabel").objectReferenceValue = raidLabel;
            so.FindProperty("resetButton").objectReferenceValue = resetButton;
            so.FindProperty("resetButtonLabel").objectReferenceValue = resetLabel;
            so.FindProperty("debugResourcesButton").objectReferenceValue = debugResourcesButton;
            so.FindProperty("debugResourcesLabel").objectReferenceValue = debugResourcesLabel;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
        }

        /// <summary>
        /// Плашка выбранного участка над кнопкой «В рейд»: заголовок, текст, сетка кнопок (2 в ряд).
        /// Растёт вверх по содержимому.
        /// </summary>
        private static void BuildLotPanel(GameObject canvas, CampController camp, Font font, Sprite panelSprite)
        {
            GameObject panel = CreatePanel(canvas.transform, "LotPanel", panelSprite,
                new Vector2(0.5f, 0f), new Vector2(0f, 175f), new Vector2(920f, 130f), new Vector2(0.5f, 0f));
            panel.GetComponent<Image>().raycastTarget = true; // тап по плашке не уходит в мир
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 14, 18);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = panel.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Text title = CreateText(panel.transform, "LotTitle", font, 40, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), Vector2.zero, new Vector2(880f, 52f));
            title.fontStyle = FontStyle.Bold;
            Text details = CreateText(panel.transform, "LotDetails", font, 30, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), Vector2.zero, new Vector2(880f, 40f));

            var options = new GameObject("Options", typeof(RectTransform));
            options.transform.SetParent(panel.transform, false);
            var grid = options.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(430f, 92f);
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

            canvas.AddComponent<LotInfoPanel>().SetupInEditor(camp, panel, title, details, template);
            panel.SetActive(false);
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

        private static void MakeStartScene(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
