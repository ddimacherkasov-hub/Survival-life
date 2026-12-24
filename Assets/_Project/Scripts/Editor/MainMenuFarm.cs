using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Фон главного меню: лагерь на закате из тех же моделей, что на базе, — отстроенные дом, амбар, мастерская, вышка, огород,
    /// ограда с проволокой, костёр, жители за делом и зомби снаружи. Места построек берутся из сцены базы (она открывается
    /// на время сборки и не меняется), логики базы здесь нет. Левая треть кадра — под кнопки меню.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MenuFolder = "Assets/_Project/Art/Models/Props/Base/";
        private const string BaseScenePath = "Assets/_Project/Scenes/Base_Prototype.unity";

        private static void BuildMenuFarm(Scene menu)
        {
            Scene source = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(menu);
            var camp = source.GetRootGameObjects().Select(g => g.GetComponentInChildren<CampController>(true)).First(c => c != null);

            var farm = new GameObject("Farm").transform;
            var root = new GameObject("MenuModels").transform;
            root.SetParent(farm, false);

            BuildMenuGround(root);
            BuildBaseSurroundings(root);
            PlantBase(root, camp);
            BuildMenuFence(source, root);
            BuildMenuBuildings(camp, root);
            EditorSceneManager.CloseScene(source, true);

            BuildMenuLight(farm);
            BuildMenuYard(root);
            BuildMenuFigures(farm);
            BuildMenuCamera();
        }

        private static void BuildMenuGround(Transform root)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.name = "Ground";
            ground.transform.SetParent(root, false);
            ground.transform.localPosition = new Vector3(BaseGroundArea.center.x, 0f, BaseGroundArea.center.y);
            ground.transform.localScale = new Vector3(BaseGroundArea.width / 10f, 1f, BaseGroundArea.height / 10f);
            var view = ground.GetComponent<Renderer>();
            view.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MenuFolder + "M_BaseGround.mat");
            view.shadowCastingMode = ShadowCastingMode.Off;
            ground.isStatic = true;
        }

        /// <summary>Ограда и ворота последнего уровня — с колючей проволокой.</summary>
        private static void BuildMenuFence(Scene source, Transform root)
        {
            foreach (BaseFence fence in source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BaseFence>(true)))
            {
                SerializedProperty levels = new SerializedObject(fence).FindProperty("levels");
                SerializedProperty parts = levels.GetArrayElementAtIndex(levels.arraySize - 1).FindPropertyRelative("parts");
                for (int i = 0; i < parts.arraySize; i++)
                {
                    if (!(parts.GetArrayElementAtIndex(i).objectReferenceValue is GameObject part))
                    {
                        continue;
                    }
                    GameObject copy = Object.Instantiate(part, part.transform.position, part.transform.rotation);
                    SceneManager.MoveGameObjectToScene(copy, root.gameObject.scene);
                    copy.name = part.name;
                    copy.transform.localScale = part.transform.lossyScale;
                    copy.transform.SetParent(root, true);
                    copy.SetActive(true);
                    StripMenuModel(copy);
                }
            }
        }

        private static void StripMenuModel(GameObject model)
        {
            foreach (MonoBehaviour script in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Object.DestroyImmediate(script);
            }
            foreach (Collider part in model.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(part);
            }
            MarkStatic(model);
        }

        // Участок базы, id постройки, уровень
        private static readonly (string lot, string building, int level)[] MenuBuildings =
        {
            ("lot_large_4", "house", 3), ("lot_large_1", "storage", 4), ("lot_large_2", "workshop", 4), ("lot_small_1", "radio_tower", 2),
            ("lot_small_2", "generator", 1), ("lot_small_3", "infirmary", 2), ("lot_large_3", "garden", 3), ("lot_small_5", "well", 2),
            ("lot_small_7", "woodpile", 2), ("lot_garage", "truck", 2), ("lot_small_4", "tent", 1), ("lot_small_8", "tent", 1),
            ("lot_perimeter_5", "turret", 2), ("lot_perimeter_8", "turret", 2), ("lot_perimeter_9", "turret", 1), ("lot_perimeter_6", "wall", 4),
            ("lot_perimeter_7", "wall", 4), ("lot_perimeter_17", "wall", 3), ("lot_perimeter_14", "wall", 4),
        };

        private static void BuildMenuBuildings(CampController camp, Transform root)
        {
            var data = AssetDatabase.FindAssets("t:BuildingData", new[] { "Assets/_Project/Data/Buildings" })
                .Select(g => AssetDatabase.LoadAssetAtPath<BuildingData>(AssetDatabase.GUIDToAssetPath(g))).ToDictionary(b => b.id);
            var lots = camp.GetComponentsInChildren<BuildingLot>(true).ToDictionary(l => l.name);
            foreach (var (lotName, id, level) in MenuBuildings)
            {
                BuildingLot lot = lots[lotName];
                BuildingData building = data[id];
                GameObject prefab = building.ModelFor(level, null);
                if (prefab == null)
                {
                    Debug.LogWarning("[Survival Life] Главное меню: нет модели " + id + " " + level);
                    continue;
                }
                PlaceMenuBuilding(root, prefab, building, lot.transform.position, lot.Footprint);
            }
        }

        // Размер и разворот — как у BuildingLot.BuildModel, чтобы в меню постройки были такими же, как на базе
        private static void PlaceMenuBuilding(Transform root, GameObject prefab, BuildingData building, Vector3 at, Vector2 footprint)
        {
            at.y = 0f;
            Vector3 dir = building.modelFacing == ModelFacing.Outward ? at : -at;
            dir = building.modelFacing == ModelFacing.Camera ? Vector3.back
                : Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0f, 0f) : new Vector3(0f, 0f, dir.z >= 0f ? 1f : -1f);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            model.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, building.modelYaw, 0f) * prefab.transform.localRotation;
            Bounds bounds = MenuBounds(model);
            float fill = Mathf.Max(0.1f, building.modelFill);
            model.transform.localScale *= Mathf.Min(footprint.x * fill / bounds.size.x, footprint.y * fill / bounds.size.z);
            bounds = MenuBounds(model);
            model.transform.position += new Vector3(at.x - bounds.center.x, -bounds.min.y, at.z - bounds.center.z);
            LightMenuWindows(model, building.id);
            MarkStatic(model);
        }

        /// <summary>Вечером в доме и медпункте горит свет: второй слой по той же развёртке, светится только стекло.</summary>
        private static void LightMenuWindows(GameObject model, string id)
        {
            // Где на развёртке стёкла: слева снизу вправо вверх
            Vector4 region = id == "house" ? new Vector4(0f, 0f, 1f, 0.22f) : id == "infirmary" ? new Vector4(0.7f, 0f, 1f, 0.11f)
                : id == "workshop" ? new Vector4(0f, 0f, 1f, 0.45f) : Vector4.zero;
            if (region == Vector4.zero)
            {
                return;
            }
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                if (part is ParticleSystemRenderer || part.sharedMaterials.Length != 1)
                {
                    continue;
                }
                string path = "Assets/_Project/Art/Materials/M_MenuWindows_" + id + ".mat";
                var glow = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (glow == null)
                {
                    AssetDatabase.CreateAsset(glow = new Material(Shader.Find("SurvivalLife/MenuWindows")), path);
                }
                glow.SetTexture("_BaseMap", part.sharedMaterial.GetTexture("_BaseMap"));
                glow.SetVector("_Region", region);
                glow.SetColor("_Glow", new Color(2.1f, 0.86f, 0.20f));
                EditorUtility.SetDirty(glow);
                part.sharedMaterials = new[] { part.sharedMaterial, glow };
            }
        }

        private static Bounds MenuBounds(GameObject model)
        {
            Renderer[] parts = model.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
            Bounds bounds = parts[0].bounds;
            foreach (Renderer part in parts)
            {
                bounds.Encapsulate(part.bounds);
            }
            return bounds;
        }

        // ---------- Свет ----------

        private static void BuildMenuLight(Transform farm)
        {
            Transform look = SetSceneLook(farm);
            Light sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            sun.name = "Sunset";
            sun.transform.rotation = Quaternion.Euler(15f, 72f, 0f); // низкое солнце слева: светит на левые бока и крыши, тени длинные
            sun.color = new Color(1f, 0.66f, 0.42f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;

            string skyPath = "Assets/_Project/Art/Materials/M_MenuSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                AssetDatabase.CreateAsset(sky = new Material(Shader.Find("SurvivalLife/MenuSky")), skyPath);
            }
            sky.SetTexture("_Noise", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Resources/UI/Skin/UiWear.png"));
            sky.SetVector("_Sun", new Vector4(0.15f, 0.02f, 1f, 0f)); // зарево там же, откуда светит солнце, — слева
            sky.SetColor("_Zenith", new Color(0.13f, 0.17f, 0.32f));
            sky.SetColor("_Middle", new Color(0.56f, 0.34f, 0.44f));
            sky.SetColor("_Horizon", new Color(0.98f, 0.60f, 0.38f));
            sky.SetColor("_Cloud", new Color(0.24f, 0.19f, 0.31f));
            sky.SetColor("_Rim", new Color(1f, 0.66f, 0.42f));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.38f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.33f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.11f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 150f;
            RenderSettings.fogColor = new Color(0.60f, 0.42f, 0.42f);

            var so = new SerializedObject(look.GetComponent<SceneLook>());
            so.FindProperty("fillShift").vector3Value = new Vector3(-0.52f, -0.46f, -0.12f);
            so.FindProperty("shadowDepth").floatValue = 0.9f;
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = "Assets/_Project/Art/Materials/MenuLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                AssetDatabase.CopyAsset(MenuFolder + "BaseLook.asset", path);
                profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            }
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.15f);
                color.contrast.Override(24f);
                color.saturation.Override(10f);
                EditorUtility.SetDirty(color);
            }
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>();
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.threshold.Override(1.05f); // светятся только огонь, окна и лампочки
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.55f);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);
            look.GetComponent<Volume>().sharedProfile = profile;
        }

        // ---------- Двор: костёр, лампы, гирлянда ----------

        private static readonly Vector3 MenuCampfire = new Vector3(-1.4f, 0f, -3.6f);

        private static void BuildMenuYard(Transform root)
        {
            Material bulb = GetOrCreateUnlitMaterial("Menu_Bulb", new Color(1f, 0.80f, 0.42f));
            Material wire = GetOrCreateUnlitMaterial("Menu_Wire", new Color(0.05f, 0.045f, 0.04f));
            Material wood = GetOrCreateMaterial("Park_Wood", new Color(0.52f, 0.38f, 0.24f));

            // Костёр: поленья колодцем и живой огонь из игры
            var fire = new GameObject("Campfire").transform;
            fire.SetParent(root, false);
            fire.localPosition = MenuCampfire;
            for (int i = 0; i < 6; i++)
            {
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(log.GetComponent<Collider>());
                log.name = "Log";
                log.transform.SetParent(fire, false);
                float a = i * 60f;
                log.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.13f, 0.22f);
                log.transform.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(62f, 0f, 0f);
                log.transform.localScale = new Vector3(0.13f, 0.36f, 0.13f);
                log.GetComponent<Renderer>().sharedMaterial = wood;
            }
            OilFlame(fire, fire.position + Vector3.up * 0.12f, 0.62f, 0.2f, 0.9f);
            MenuLamp(fire, "FireGlow", new Vector3(0f, 1.1f, 0f), new Color(1f, 0.52f, 0.18f), 11f, 5.5f);

            // Гирлянда над двором: лампочки на проводе между домом, столбом и мастерской
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            post.name = "LampPost";
            post.transform.SetParent(root, false);
            post.transform.localPosition = new Vector3(-5.2f, 1.8f, -3.2f);
            post.transform.localScale = new Vector3(0.14f, 1.8f, 0.14f);
            post.GetComponent<Renderer>().sharedMaterial = wood;
            Garland(root, new Vector3(-5.2f, 3.5f, -3.2f), new Vector3(1.6f, 3.6f, -1.6f), bulb, wire);
            Garland(root, new Vector3(-5.2f, 3.5f, -3.2f), new Vector3(-8f, 3.4f, 5.6f), bulb, wire);
            MenuLamp(root, "PorchLight", new Vector3(3.4f, 2.3f, -2.6f), new Color(1f, 0.70f, 0.36f), 8f, 3.2f);
            MenuLamp(root, "BarnLight", new Vector3(-7.6f, 2.8f, 4.6f), new Color(1f, 0.66f, 0.34f), 8f, 2.6f);
        }

        private static void MenuLamp(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = position;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = intensity;
            var so = new SerializedObject(lamp.gameObject.AddComponent<MenuLightFlicker>());
            so.FindProperty("baseIntensity").floatValue = intensity;
            so.FindProperty("flicker").floatValue = name == "FireGlow" ? 0.3f : 0.05f;
            so.FindProperty("dropoutChance").floatValue = name == "FireGlow" ? 0f : 0.0015f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Garland(Transform root, Vector3 a, Vector3 b, Material bulb, Material wire)
        {
            var line = new GameObject("Garland").transform;
            line.SetParent(root, false);
            int count = Mathf.RoundToInt(Vector3.Distance(a, b) / 0.6f);
            Vector3 Point(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (0.55f * 4f * t * (1f - t));
            for (int i = 0; i < count; i++)
            {
                Vector3 p = Point((float)i / count), q = Point((i + 1f) / count);
                GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cord.GetComponent<Collider>());
                cord.name = "Cord";
                cord.transform.SetParent(line, false);
                cord.transform.SetPositionAndRotation((p + q) * 0.5f, Quaternion.LookRotation(q - p));
                cord.transform.localScale = new Vector3(0.025f, 0.025f, Vector3.Distance(p, q));
                cord.GetComponent<Renderer>().sharedMaterial = wire;
                if (i == 0)
                {
                    continue;
                }
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "Bulb";
                lamp.transform.SetParent(line, false);
                lamp.transform.position = p + Vector3.down * 0.1f;
                lamp.transform.localScale = new Vector3(0.1f, 0.14f, 0.1f);
                lamp.GetComponent<Renderer>().sharedMaterial = bulb;
                lamp.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ---------- Люди и зомби ----------

        private static void BuildMenuFigures(Transform farm)
        {
            var group = new GameObject("Figures").transform;
            group.SetParent(farm, false);
            void Put(string skin, float x, float z, float yaw, bool zombie = false, bool guard = false, WorkPose work = WorkPose.None, float claw = 0f)
            {
                var go = new GameObject((zombie ? "Zombie_" : "Person_") + skin);
                go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(x, 0f, z);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var look = AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_" + skin + ".asset");
                go.AddComponent<MenuFigure>().SetupInEditor(look, zombie, guard, work, claw);
            }

            Vector3 f = MenuCampfire;
            Put("grandpa", f.x + 1.5f, f.z + 0.7f, 225f);
            Put("survivor_4", f.x - 0.2f, f.z + 1.7f, 178f);
            Put("survivor_3", f.x - 1.6f, f.z + 0.3f, 100f);
            Put("survivor_2", -7.2f, -1.6f, 20f, work: WorkPose.Dig);
            Put("fighter_1", -2.6f, -18.6f, 190f, guard: true);
            Put("fighter_2", 3.4f, -18.4f, 175f, guard: true);

            // У ограды, спиной к камере: в правом нижнем углу кадра
            Put("walker", -8.9f, -23.2f, 8f, true, claw: 4f);
            Put("runner_2", -7.3f, -23.1f, -10f, true, claw: 5f);
            Put("police", -5.6f, -23.3f, 14f, true, claw: 7f);
            Put("walker_2", -10.4f, -23.5f, 22f, true);
            Put("runner", -6.6f, -24.6f, 5f, true);
            Put("walker", -3.8f, -23.2f, 4f, true, claw: 6f);
        }

        private static void BuildMenuCamera()
        {
            Camera cam = Camera.main;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 220f;
            cam.nearClipPlane = 0.5f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            cam.gameObject.AddComponent<MenuCameraOrbit>().SetupInEditor(new Vector3(-6.2f, 1.9f, -8.5f), 28f, 11.2f, 30f, 27f);
        }
    }
}
