using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Главное меню: сцена MainMenu (первая в Build Settings) — ферма деда на закате, туман, камера облетает,
    /// у забора покачиваются зомби, на вышке мигает огонёк. Интерфейс строит <see cref="MainMenuScreen"/>.
    /// Ещё создаёт Resources/GraphicsPresets.asset (пресеты графики для настроек) и даёт паузу рейду и базе.
    /// Меню: Survival Life → Create Main Menu Scene.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string GraphicsPresetsPath = "Assets/_Project/Resources/GraphicsPresets.asset";

        [MenuItem("Survival Life/Create Main Menu Scene")]
        public static void CreateMainMenuScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EnsureGraphicsPresets();
            EnsureIntro();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>().SetDatabaseInEditor(GetItemDatabase());

            BuildMenuLighting();
            BuildMenuDiorama();
            BuildMenuCamera();

            new GameObject("MainMenu").AddComponent<MainMenuScreen>();
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AddSceneToBuildSettingsFirst(MainMenuScenePath);
            Debug.Log("[Survival Life] Главное меню создано: " + MainMenuScenePath + " (первая сцена в Build Settings). Нажми Play.");
        }

        /// <summary>Пауза на сцене (рейд — выход = провал рейда; база — сохранить и выйти, Esc там не трогаем).</summary>
        internal static void AddPauseMenu(bool isRaid, bool escapeOpens)
        {
            var pause = new GameObject("PauseMenu").AddComponent<PauseMenu>();
            var so = new SerializedObject(pause);
            so.FindProperty("isRaid").boolValue = isRaid;
            so.FindProperty("escapeOpens").boolValue = escapeOpens;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Обучение в рейде (10А, шаги 1–2): карточка Вилли, рамка у кнопок, стрелка к ящику и выходу.</summary>
        private static void AddRaidTutorial(List<ExtractionZone> exits)
        {
            var tutorial = new GameObject("RaidTutorial").AddComponent<RaidTutorial>();
            var so = new SerializedObject(tutorial);
            SerializedProperty arr = so.FindProperty("exits");
            arr.arraySize = exits.Count;
            for (int i = 0; i < exits.Count; i++)
            {
                arr.GetArrayElementAtIndex(i).objectReferenceValue = exits[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string IntroPath = "Assets/_Project/Resources/Intro.asset";

        /// <summary>Вступление при новой игре (тексты — ключи intro.*; картинки комикса — позже, в Inspector).</summary>
        [MenuItem("Survival Life/Create Intro (story)")]
        public static void EnsureIntro()
        {
            if (AssetDatabase.LoadAssetAtPath<IntroData>(IntroPath) != null)
            {
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }
            var intro = ScriptableObject.CreateInstance<IntroData>();
            var light = new Color(0.92f, 0.9f, 0.85f);
            intro.slides.Add(new IntroSlide { textKey = "intro.1", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.2", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.3", textColor = light });
            intro.slides.Add(new IntroSlide { textKey = "intro.4", textColor = new Color(0.85f, 0.12f, 0.1f), big = true, flash = true });
            intro.slides.Add(new IntroSlide { textKey = "intro.5", textColor = light });
            AssetDatabase.CreateAsset(intro, IntroPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Вступление создано: " + IntroPath);
        }

        private static void EnsureGraphicsPresets()
        {
            if (AssetDatabase.LoadAssetAtPath<GraphicsPresets>(GraphicsPresetsPath) != null)
            {
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GraphicsPresets>(), GraphicsPresetsPath);
            AssetDatabase.SaveAssets();
        }

        private static void AddSceneToBuildSettingsFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true)); // с меню стартует игра
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        // ---------- Свет, туман, камера ----------

        private static void BuildMenuLighting()
        {
            Light sun = Object.FindAnyObjectByType<Light>(); // в новой сцене — единственный направленный свет
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.name = "Sunset";
            sun.transform.rotation = Quaternion.Euler(14f, -38f, 0f);
            sun.color = new Color(1f, 0.58f, 0.32f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.27f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.31f, 0.26f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.08f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 78f;
            RenderSettings.fogColor = new Color(0.42f, 0.3f, 0.32f);
        }

        private static void BuildMenuCamera()
        {
            Camera cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                go.tag = "MainCamera";
                cam = go.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.fieldOfView = 45f;
            cam.farClipPlane = 160f;
            var orbit = cam.gameObject.AddComponent<MenuCameraOrbit>();
            var so = new SerializedObject(orbit);
            so.FindProperty("center").vector3Value = new Vector3(0f, 0f, 3f);
            so.ApplyModifiedPropertiesWithoutUndo();
            cam.transform.position = new Vector3(-20f, 9f, -14f);
            cam.transform.LookAt(new Vector3(0f, 2f, 3f));
        }

        // ---------- Ферма ----------

        private static void BuildMenuDiorama()
        {
            var root = new GameObject("Farm").transform;
            Material grass = GetOrCreateMaterial("Menu_Grass", new Color(0.30f, 0.36f, 0.22f));
            Material dirt = GetOrCreateMaterial("Menu_Dirt", new Color(0.42f, 0.32f, 0.22f));
            Material wall = GetOrCreateMaterial("Menu_HouseWall", new Color(0.70f, 0.62f, 0.50f));
            Material roof = GetOrCreateMaterial("Menu_Roof", new Color(0.30f, 0.20f, 0.18f));
            Material barnRed = GetOrCreateMaterial("Menu_Barn", new Color(0.55f, 0.16f, 0.12f));
            Material wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f));
            Material metal = GetOrCreateMaterial("Menu_Metal", new Color(0.35f, 0.36f, 0.38f));
            Material rust = GetOrCreateMaterial("Junk_CarRust", new Color(0.55f, 0.30f, 0.18f));
            Material leaves = GetOrCreateMaterial("Menu_Leaves", new Color(0.16f, 0.24f, 0.14f));
            Material trunk = GetOrCreateMaterial("Menu_Trunk", new Color(0.28f, 0.20f, 0.14f));
            Material crop = GetOrCreateMaterial("Menu_Crop", new Color(0.36f, 0.46f, 0.20f));
            Material zombieSkin = GetOrCreateMaterial("Menu_ZombieSkin", new Color(0.42f, 0.52f, 0.38f));
            Material zombieCloth = GetOrCreateMaterial("Menu_ZombieCloth", new Color(0.26f, 0.24f, 0.30f));
            Material windowGlow = GetOrCreateUnlitMaterial("Menu_WindowGlow", new Color(1f, 0.72f, 0.35f));
            Material redLight = GetOrCreateUnlitMaterial("Menu_RedLight", new Color(1f, 0.12f, 0.08f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(14f, 1f, 14f);
            ground.GetComponent<Renderer>().sharedMaterial = grass;
            CreateBox("Yard", new Vector3(0f, 0.02f, 2f), new Vector3(26f, 0.04f, 22f), dirt, root);
            CreateBox("Road", new Vector3(2f, 0.02f, -26f), new Vector3(5f, 0.04f, 30f), dirt, root);

            BuildMenuHouse(root, wall, roof, wood, windowGlow);
            BuildMenuBarn(root, barnRed, roof, wood);
            BuildMenuTower(root, metal, redLight);
            BuildMenuFence(root, wood);
            BuildMenuField(root, dirt, crop);
            BuildMenuTruck(root, rust, metal);
            BuildMenuTrees(root, trunk, leaves);
            BuildMenuZombies(root, zombieSkin, zombieCloth);

            // Ящики и бочки у сарая
            CreateBox("Crate_1", new Vector3(-7.5f, 0.5f, 3.5f), Vector3.one, wood, root);
            CreateBox("Crate_2", new Vector3(-7.4f, 1.5f, 3.6f), Vector3.one * 0.9f, wood, root);
            CreateBox("Crate_3", new Vector3(-8.7f, 0.45f, 4.6f), Vector3.one * 0.9f, wood, root);
            for (int i = 0; i < 3; i++)
            {
                GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                barrel.name = "Barrel_" + i;
                barrel.transform.SetParent(root, false);
                barrel.transform.localPosition = new Vector3(-15.5f + i * 1.1f, 0.6f, 2.5f);
                barrel.transform.localScale = new Vector3(0.9f, 0.6f, 0.9f);
                barrel.GetComponent<Renderer>().sharedMaterial = rust;
            }
        }

        private static void BuildMenuHouse(Transform root, Material wall, Material roof, Material wood, Material glow)
        {
            var house = new GameObject("FarmHouse").transform;
            house.SetParent(root, false);
            house.localPosition = new Vector3(0f, 0f, 6f);
            CreateBox("Body", new Vector3(0f, 2.25f, 0f), new Vector3(9f, 4.5f, 6f), wall, house);
            GameObject roofL = CreateBox("Roof_L", new Vector3(-2.3f, 5.6f, 0f), new Vector3(5.6f, 0.3f, 6.8f), roof, house);
            roofL.transform.localRotation = Quaternion.Euler(0f, 0f, 33f);
            GameObject roofR = CreateBox("Roof_R", new Vector3(2.3f, 5.6f, 0f), new Vector3(5.6f, 0.3f, 6.8f), roof, house);
            roofR.transform.localRotation = Quaternion.Euler(0f, 0f, -33f);
            CreateBox("Gable_F", new Vector3(0f, 5.3f, -2.95f), new Vector3(4.6f, 1.6f, 0.1f), wall, house);
            CreateBox("Chimney", new Vector3(2.6f, 6.8f, 1.2f), new Vector3(0.8f, 2.2f, 0.8f), MenuStone(), house);
            CreateBox("Door", new Vector3(0f, 1.2f, -3.02f), new Vector3(1.3f, 2.4f, 0.1f), wood, house);
            CreateBox("Window_L", new Vector3(-2.8f, 2.6f, -3.03f), new Vector3(1.4f, 1.2f, 0.08f), glow, house);
            CreateBox("Window_R", new Vector3(2.8f, 2.6f, -3.03f), new Vector3(1.4f, 1.2f, 0.08f), glow, house);
            CreateBox("Window_Side", new Vector3(4.53f, 2.6f, 0.5f), new Vector3(0.08f, 1.2f, 1.4f), glow, house);
            // Крыльцо с навесом и лампой
            CreateBox("Porch", new Vector3(0f, 0.2f, -4f), new Vector3(5f, 0.4f, 2f), wood, house);
            CreateBox("PorchPost_L", new Vector3(-2.3f, 1.5f, -4.8f), new Vector3(0.2f, 2.6f, 0.2f), wood, house);
            CreateBox("PorchPost_R", new Vector3(2.3f, 1.5f, -4.8f), new Vector3(0.2f, 2.6f, 0.2f), wood, house);
            CreateBox("PorchRoof", new Vector3(0f, 2.85f, -4f), new Vector3(5.4f, 0.15f, 2.2f), roof, house);
            var lampGo = new GameObject("PorchLamp");
            lampGo.transform.SetParent(house, false);
            lampGo.transform.localPosition = new Vector3(0.9f, 2.5f, -3.4f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.7f, 0.4f);
            lamp.range = 9f;
            lamp.intensity = 2.5f;
            lampGo.AddComponent<MenuLightFlicker>();
        }

        private static Material MenuStone() => GetOrCreateMaterial("Menu_Stone", new Color(0.40f, 0.38f, 0.36f));

        private static void BuildMenuBarn(Transform root, Material red, Material roof, Material wood)
        {
            var barn = new GameObject("Barn").transform;
            barn.SetParent(root, false);
            barn.localPosition = new Vector3(-12f, 0f, 8f);
            barn.localRotation = Quaternion.Euler(0f, 90f, 0f);
            CreateBox("Body", new Vector3(0f, 2.6f, 0f), new Vector3(7f, 5.2f, 9f), red, barn);
            GameObject l = CreateBox("Roof_L", new Vector3(-2f, 6f, 0f), new Vector3(4.6f, 0.3f, 9.6f), roof, barn);
            l.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            GameObject r = CreateBox("Roof_R", new Vector3(2f, 6f, 0f), new Vector3(4.6f, 0.3f, 9.6f), roof, barn);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
            CreateBox("Gate", new Vector3(0f, 1.8f, -4.52f), new Vector3(3.2f, 3.6f, 0.1f), wood, barn);
        }

        private static void BuildMenuTower(Transform root, Material metal, Material redLight)
        {
            var tower = new GameObject("RadioTower").transform;
            tower.SetParent(root, false);
            tower.localPosition = new Vector3(11f, 0f, 11f);
            const float h = 14f;
            foreach (Vector2 c in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                GameObject leg = CreateBox("Leg", new Vector3(c.x * 0.6f, h * 0.5f, c.y * 0.6f), new Vector3(0.15f, h, 0.15f), metal, tower);
                leg.transform.localRotation = Quaternion.Euler(-c.y * 2.5f, 0f, c.x * 2.5f);
            }
            for (int i = 1; i < 6; i++)
            {
                float y = i * h / 6f;
                float s = 1.3f - i * 0.12f;
                CreateBox("Ring_" + i, new Vector3(0f, y, 0f), new Vector3(s * 2f, 0.08f, s * 2f), metal, tower);
            }
            CreateBox("Antenna", new Vector3(0f, h + 1.5f, 0f), new Vector3(0.08f, 3f, 0.08f), metal, tower);
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "RedLight";
            bulb.transform.SetParent(tower, false);
            bulb.transform.localPosition = new Vector3(0f, h + 3.1f, 0f);
            bulb.transform.localScale = Vector3.one * 0.45f;
            bulb.GetComponent<Renderer>().sharedMaterial = redLight;
            var glow = new GameObject("RedGlow").AddComponent<Light>();
            glow.transform.SetParent(bulb.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.15f, 0.1f);
            glow.range = 6f;
            glow.intensity = 3f;
            var blink = tower.gameObject.AddComponent<MenuBlink>();
            var so = new SerializedObject(blink);
            so.FindProperty("target").objectReferenceValue = bulb;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildMenuFence(Transform root, Material wood)
        {
            var fence = new GameObject("Fence").transform;
            fence.SetParent(root, false);
            const float x0 = -16f, x1 = 16f, z0 = -9f, z1 = 17f;
            // Перед забора с проломом посередине (въезд), по бокам и сзади — целый
            FenceLine(fence, new Vector3(x0, 0f, z0), new Vector3(-3f, 0f, z0), wood, 0);
            FenceLine(fence, new Vector3(5f, 0f, z0), new Vector3(x1, 0f, z0), wood, 1);
            FenceLine(fence, new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), wood, 2);
            FenceLine(fence, new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), wood, 3);
            FenceLine(fence, new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), wood, 4);
        }

        private static void FenceLine(Transform parent, Vector3 a, Vector3 b, Material wood, int seed)
        {
            float length = Vector3.Distance(a, b);
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.5f) + 1);
            Vector3 dir = (b - a).normalized;
            for (int i = 0; i < posts; i++)
            {
                Vector3 p = a + dir * (length * i / (posts - 1));
                GameObject post = CreateBox("Post", p + Vector3.up * 0.7f, new Vector3(0.2f, 1.4f, 0.2f), wood, parent);
                // Пара покосившихся столбов — забор старый
                if ((i + seed) % 5 == 3)
                {
                    post.transform.localRotation = Quaternion.Euler(12f, 0f, -8f);
                }
            }
            Quaternion rot = Quaternion.LookRotation(dir);
            foreach (float y in new[] { 0.5f, 1.1f })
            {
                GameObject rail = CreateBox("Rail", (a + b) * 0.5f + Vector3.up * y, new Vector3(0.08f, 0.12f, length), wood, parent);
                rail.transform.localRotation = rot;
            }
        }

        private static void BuildMenuField(Transform root, Material dirt, Material crop)
        {
            var field = new GameObject("Field").transform;
            field.SetParent(root, false);
            for (int i = 0; i < 6; i++)
            {
                float x = 5f + i * 1.6f;
                CreateBox("Row_" + i, new Vector3(x, 0.08f, 2f), new Vector3(0.9f, 0.16f, 8f), dirt, field);
                for (int k = 0; k < 6; k++)
                {
                    CreateBox("Crop", new Vector3(x, 0.4f, -1.2f + k * 1.3f), new Vector3(0.5f, 0.5f, 0.5f), crop, field);
                }
            }
        }

        private static void BuildMenuTruck(Transform root, Material rust, Material metal)
        {
            var truck = new GameObject("OldTruck").transform;
            truck.SetParent(root, false);
            truck.localPosition = new Vector3(8f, 0f, -5.5f);
            truck.localRotation = Quaternion.Euler(0f, -25f, 0f);
            CreateBox("Bed", new Vector3(0f, 1.1f, -1.2f), new Vector3(2.2f, 1f, 3f), rust, truck);
            CreateBox("Cab", new Vector3(0f, 1.5f, 1.2f), new Vector3(2.1f, 1.8f, 1.8f), rust, truck);
            CreateBox("Hood", new Vector3(0f, 1.1f, 2.6f), new Vector3(2f, 0.9f, 1.2f), rust, truck);
            foreach (Vector3 w in new[] { new Vector3(-1.1f, 0.45f, 2.2f), new Vector3(1.1f, 0.45f, 2.2f), new Vector3(-1.1f, 0.45f, -1.6f), new Vector3(1.1f, 0.45f, -1.6f) })
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Wheel";
                wheel.transform.SetParent(truck, false);
                wheel.transform.localPosition = w;
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.9f, 0.15f, 0.9f);
                wheel.GetComponent<Renderer>().sharedMaterial = metal;
            }
        }

        private static void BuildMenuTrees(Transform root, Material trunk, Material leaves)
        {
            var trees = new GameObject("Trees").transform;
            trees.SetParent(root, false);
            var rng = new System.Random(17);
            for (int i = 0; i < 26; i++)
            {
                float angle = i / 26f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                float radius = 24f + (float)rng.NextDouble() * 14f;
                var pos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius + 3f);
                if (pos.z < -14f && Mathf.Abs(pos.x - 2f) < 6f)
                {
                    continue; // не ставить на дорогу
                }
                float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                var tree = new GameObject("Tree_" + i).transform;
                tree.SetParent(trees, false);
                tree.localPosition = pos;
                GameObject t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                t.name = "Trunk";
                t.transform.SetParent(tree, false);
                t.transform.localPosition = new Vector3(0f, 1.5f * s, 0f);
                t.transform.localScale = new Vector3(0.45f * s, 1.5f * s, 0.45f * s);
                t.GetComponent<Renderer>().sharedMaterial = trunk;
                for (int k = 0; k < 3; k++)
                {
                    GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    crown.name = "Crown";
                    crown.transform.SetParent(tree, false);
                    crown.transform.localPosition = new Vector3((k - 1) * 0.7f * s, (3.4f + k * 0.5f) * s, (k % 2) * 0.5f * s);
                    crown.transform.localScale = Vector3.one * (2.4f - k * 0.3f) * s;
                    crown.GetComponent<Renderer>().sharedMaterial = leaves;
                }
            }
        }

        private static void BuildMenuZombies(Transform root, Material skin, Material cloth)
        {
            var group = new GameObject("Zombies").transform;
            group.SetParent(root, false);
            var spots = new[]
            {
                new Vector3(-9f, 0f, -12.5f), new Vector3(-5.5f, 0f, -13.5f), new Vector3(9.5f, 0f, -12f),
                new Vector3(13f, 0f, -14f), new Vector3(-19.5f, 0f, 4f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var z = new GameObject("Zombie_" + i).transform;
                z.SetParent(group, false);
                z.localPosition = spots[i];
                Vector3 look = new Vector3(0f, 0f, 6f) - spots[i];
                look.y = 0f;
                z.localRotation = Quaternion.LookRotation(look);
                var body = new GameObject("Body").transform; // качается он, а не корень
                body.SetParent(z, false);
                GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                torso.name = "Torso";
                torso.transform.SetParent(body, false);
                torso.transform.localPosition = new Vector3(0f, 1f, 0f);
                torso.transform.localScale = new Vector3(0.75f, 0.85f, 0.6f);
                torso.GetComponent<Renderer>().sharedMaterial = cloth;
                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.name = "Head";
                head.transform.SetParent(body, false);
                head.transform.localPosition = new Vector3(0.08f, 1.95f, 0.08f);
                head.transform.localScale = Vector3.one * 0.45f;
                head.GetComponent<Renderer>().sharedMaterial = skin;
                foreach (float side in new[] { -0.3f, 0.3f })
                {
                    GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    arm.name = "Arm";
                    arm.transform.SetParent(body, false);
                    arm.transform.localPosition = new Vector3(side, 1.45f, 0.4f);
                    arm.transform.localScale = new Vector3(0.14f, 0.14f, 0.75f);
                    arm.GetComponent<Renderer>().sharedMaterial = skin;
                }
                body.gameObject.AddComponent<MenuSway>();
            }
        }
    }
}
