using System.Collections.Generic;
using System.IO;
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
    /// Простая база: ферма из коробок, экран со складом, итогом рейда и кнопкой «В рейд».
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

            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Base Prototype",
                    "Сцена базы уже существует. Пересоздать её?", "Пересоздать", "Отмена"))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Material groundMat = PrototypeSceneBuilder.GetOrCreateMaterial("Ground", new Color(0.42f, 0.55f, 0.32f));
            Material wallMat = PrototypeSceneBuilder.GetOrCreateMaterial("Wall", new Color(0.55f, 0.47f, 0.38f));
            Material roofMat = PrototypeSceneBuilder.GetOrCreateMaterial("Roof", new Color(0.62f, 0.25f, 0.20f));
            Material crateMat = PrototypeSceneBuilder.GetOrCreateMaterial("Crate", new Color(0.70f, 0.52f, 0.30f));
            Material metalMat = PrototypeSceneBuilder.GetOrCreateMaterial("Metal", new Color(0.50f, 0.52f, 0.55f));

            ItemDatabase items = PrototypeSceneBuilder.GetItemDatabase();
            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>().SetDatabaseInEditor(items);

            BuildFarm(groundMat, wallMat, roofMat, crateMat, metalMat);
            SetupCamera();
            BuildUi();

            EditorSceneManager.SaveScene(scene, ScenePath);
            MakeStartScene(ScenePath);

            Debug.Log("[Survival Life] База создана: " + ScenePath + ". Она теперь стартовая сцена. Нажми Play.");
        }

        private static void BuildFarm(Material ground, Material wall, Material roof, Material crate, Material metal)
        {
            var farm = new GameObject("Farm").transform;

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.SetParent(farm, false);
            plane.transform.localScale = new Vector3(4f, 1f, 4f);
            plane.GetComponent<Renderer>().sharedMaterial = ground;

            // Дом деда
            PrototypeSceneBuilder.CreateBox("House", new Vector3(-4f, 1.5f, 3f), new Vector3(6f, 3f, 5f), wall, farm);
            PrototypeSceneBuilder.CreateBox("Roof", new Vector3(-4f, 3.4f, 3f), new Vector3(6.6f, 0.8f, 5.6f), roof, farm);

            // Склад
            PrototypeSceneBuilder.CreateBox("Storage", new Vector3(5f, 1f, 4f), new Vector3(4f, 2f, 3f), wall, farm);
            PrototypeSceneBuilder.CreateBox("Crate_1", new Vector3(3.5f, 0.5f, 1.8f), Vector3.one, crate, farm);
            PrototypeSceneBuilder.CreateBox("Crate_2", new Vector3(4.7f, 0.5f, 1.8f), Vector3.one, crate, farm);

            // Радиовышка — завязка сюжета
            PrototypeSceneBuilder.CreateBox("RadioTower", new Vector3(8f, 5f, -4f), new Vector3(0.4f, 10f, 0.4f), metal, farm);
            PrototypeSceneBuilder.CreateBox("RadioTower_Top", new Vector3(8f, 10.2f, -4f), new Vector3(1.4f, 0.3f, 1.4f), metal, farm);

            // Забор
            PrototypeSceneBuilder.CreateBox("Fence_N", new Vector3(0f, 0.6f, 12f), new Vector3(24f, 1.2f, 0.3f), wall, farm);
            PrototypeSceneBuilder.CreateBox("Fence_W", new Vector3(-12f, 0.6f, 0f), new Vector3(0.3f, 1.2f, 24f), wall, farm);
        }

        private static void SetupCamera()
        {
            Camera cam = Object.FindAnyObjectByType<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 10f;
            cam.transform.rotation = Quaternion.Euler(35f, 45f, 0f);
            cam.transform.position = Vector3.zero - cam.transform.forward * 30f;
        }

        private static void BuildUi()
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
            so.ApplyModifiedPropertiesWithoutUndo();

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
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
