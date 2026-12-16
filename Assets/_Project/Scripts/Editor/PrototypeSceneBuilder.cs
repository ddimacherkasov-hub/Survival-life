using System.Collections.Generic;
using System.IO;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.UI;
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
    /// Меню Survival Life → Create Raid Prototype Scene.
    /// Собирает серую тестовую сцену рейда: земля, стены, ящики, герой-капсула,
    /// изометрическая камера и экранный стик для телефона.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Raid_Prototype.unity";
        private const string MaterialsRoot = "Assets/_Project/Art/Materials";
        private const string MaterialsFolder = MaterialsRoot + "/Prototype";

        [MenuItem("Survival Life/Create Raid Prototype Scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Raid Prototype",
                    "Сцена Raid_Prototype уже существует. Пересоздать её?", "Пересоздать", "Отмена"))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Material groundMat = GetOrCreateMaterial("Ground", new Color(0.42f, 0.55f, 0.32f));
            Material wallMat = GetOrCreateMaterial("Wall", new Color(0.55f, 0.47f, 0.38f));
            Material crateMat = GetOrCreateMaterial("Crate", new Color(0.70f, 0.52f, 0.30f));
            Material playerMat = GetOrCreateMaterial("Player", new Color(0.20f, 0.45f, 0.85f));
            Material accentMat = GetOrCreateMaterial("Accent", new Color(0.95f, 0.80f, 0.20f));

            BuildEnvironment(groundMat, wallMat, crateMat);
            GameObject player = BuildPlayer(playerMat, accentMat);
            SetupCamera(player.transform);
            BuildTouchControls();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = player;
            Debug.Log("[Survival Life] Сцена Raid_Prototype создана: " + ScenePath + ". Нажми Play.");
        }

        private static void BuildEnvironment(Material groundMat, Material wallMat, Material crateMat)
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

            // Ящики-укрытия
            var crates = new[]
            {
                new Vector3(4f, 0.5f, 4f), new Vector3(-5f, 0.5f, 6f), new Vector3(-8f, 0.5f, -12f),
                new Vector3(12f, 0.5f, -10f), new Vector3(20f, 0.5f, 18f), new Vector3(-18f, 0.5f, 15f),
                new Vector3(6f, 0.5f, -18f), new Vector3(-20f, 0.5f, -20f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                CreateBox("Crate_" + (i + 1), crates[i], Vector3.one, crateMat, environment);
            }
        }

        private static GameObject BuildPlayer(Material playerMat, Material accentMat)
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
            return player;
        }

        private static void SetupCamera(Transform target)
        {
            Camera cam = Object.FindFirstObjectByType<Camera>();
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
            var canvasGo = new GameObject("TouchControls",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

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

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
        }

        private static GameObject CreateBox(string name, Vector3 position, Vector3 size, Material material, Transform parent)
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

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            {
                AssetDatabase.CreateFolder(MaterialsRoot, "Prototype");
            }

            string path = MaterialsFolder + "/M_Proto_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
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
                scenes.Insert(0, new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
