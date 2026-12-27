using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Дом деда и Палатка внутри. Модели — Art/Models/Props/Rooms: стены Дома под каждую сетку интерьера, жилая часть с кухней, мебель игрока,
    /// палатка с раскладушками; коллайдеры — colliders.txt (имя, x0 x1, z0 z1, высота). «Build Room Prefabs» собирает из них префабы и RoomKit,
    /// «Dress Base Rooms» ставит в сцену базы дворы (земля, кукуруза, деревья) и кнопку «Расставить мебель»; генератор базы делает второе сам.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string RoomsFolder = "Assets/_Project/Art/Models/Props/Rooms/";
        private const string RoomKitPath = "Assets/_Project/Data/Buildings/RoomKit.asset";
        private const float HouseGround = -0.42f; // дом стоит на фундаменте
        private const float TentGround = -0.05f;
        private const float YardSize = 100f;

        [MenuItem("Survival Life/Models/Build Room Prefabs")]
        public static void BuildRoomPrefabs()
        {
            Dictionary<string, List<(string name, Bounds box)>> solids = ReadRoomColliders();
            foreach (string name in solids.Keys)
            {
                GameObject root = RoomModel(name, solids[name]);
                if (name == "home_live")
                {
                    RoomFire(root.transform, new Vector3(-2.66f, 0.17f, 5.06f), 0.3f, 0.75f);
                    RoomLamp(root.transform, "FireLight", new Vector3(-2.66f, 0.75f, 4.35f), new Color(1f, 0.55f, 0.24f), 5.5f, 1.2f, 4.5f, 0.22f);
                    RoomLamp(root.transform, "Lamp", new Vector3(-5f, 2.3f, 2.7f), new Color(1f, 0.80f, 0.55f), 7.5f, 0.4f, 9f, 0f);
                }
                else if (name.StartsWith("home_shell"))
                {
                    float width = solids[name].Find(s => s.name == "Wall_E").box.min.x;
                    float depth = solids[name].Find(s => s.name == "Wall_E").box.max.z;
                    RoomSolid(root.transform, "Floor", new Bounds(new Vector3((width - 7.8f) * 0.5f, -0.1f, 1.8f), new Vector3(width + 8.2f, 0.2f, 8f)));
                    int lamps = width > 7.5f ? 2 : 1;
                    for (int i = 0; i < lamps; i++)
                        RoomLamp(root.transform, "Lamp", new Vector3(width * (i + 0.5f) / lamps, 2.3f, depth * 0.5f), new Color(1f, 0.80f, 0.55f), 7f, 0.4f, 9f, 0f);
                }
                else if (name == "tent_inside")
                {
                    RoomSolid(root.transform, "Floor", new Bounds(new Vector3(0.7f, -0.1f, 1f), new Vector3(7.6f, 0.2f, 6f)));
                    RoomLamp(root.transform, "Lantern", new Vector3(0.7f, 2.1f, 2.5f), new Color(1f, 0.78f, 0.48f), 6f, 0.4f, 6f, 0.05f);
                    RoomLamp(root.transform, "StoveLight", new Vector3(-2.05f, 0.5f, 2.2f), new Color(1f, 0.5f, 0.2f), 2.6f, 0.5f, 2f, 0.25f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, RoomsFolder + name + ".prefab");
                Object.DestroyImmediate(root);
            }
            BuildRoomKit();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Survival Life] Комнаты: собрано префабов {solids.Count}");
        }

        [MenuItem("Survival Life/Models/Dress Base Rooms")]
        public static void DressBaseRoomsInScene()
        {
            var rooms = Object.FindAnyObjectByType<LivingRooms>();
            var look = Object.FindAnyObjectByType<BaseLook>();
            if (rooms == null || look == null)
            {
                Debug.LogWarning("[Survival Life] Открой сцену базы (Base_Prototype).");
                return;
            }
            look.SetRoomPlantsInEditor(DressRooms(rooms));
            EditorUtility.SetDirty(look);
            EditorSceneManager.MarkSceneDirty(rooms.gameObject.scene);
            Debug.Log("[Survival Life] Дворы Дома и Палатки поставлены");
        }

        /// <summary>Дворы вокруг комнат и кнопка «Расставить мебель». Повторный вызов заменяет прежние.</summary>
        private static PlantField[] DressRooms(LivingRooms rooms)
        {
            GameObject old = SceneRoot(rooms.gameObject.scene, "RoomYards");
            if (old != null)
                Object.DestroyImmediate(old);
            var root = new GameObject("RoomYards").transform;
            GameObject house = HouseYard(root, rooms.HouseOrigin), tent = TentYard(root, rooms.TentOrigin);
            house.SetActive(false); // включает LivingRooms, когда герой входит
            tent.SetActive(false);
            rooms.SetModelsInEditor(AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath), house, tent);
            EditorUtility.SetDirty(rooms);
            RoomFurnitureButton(rooms.ExitButton);
            return root.GetComponentsInChildren<PlantField>(true);
        }

        private static GameObject SceneRoot(UnityEngine.SceneManagement.Scene scene, string name) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);

        // Копия «Выйти на улицу» над ней самой: ребёнок, поэтому видна вместе с ней и вместе с ней уходит из-под стика телефона
        private static void RoomFurnitureButton(Button exit)
        {
            Transform old = exit.transform.Find("RoomFurnitureButton");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            GameObject copy = Object.Instantiate(exit.gameObject, exit.transform, false);
            copy.name = "RoomFurnitureButton";
            copy.SetActive(false); // включает InteriorWindow: в Палатке расставлять нечего
            Transform interact = exit.transform.parent.Find("InteractButton");
            if (interact != null && interact.GetSiblingIndex() < exit.transform.GetSiblingIndex())
                exit.transform.SetSiblingIndex(interact.GetSiblingIndex()); // под окнами, а не поверх них
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 14f);
            rect.sizeDelta = new Vector2(((RectTransform)exit.transform).sizeDelta.x, 80f);
            copy.GetComponent<Image>().color = new Color(0.30f, 0.42f, 0.48f, 0.95f);
            var window = exit.GetComponentInParent<Canvas>(true).rootCanvas.GetComponentInChildren<InteriorWindow>(true);
            window.SetRoomButtonInEditor(copy.GetComponent<Button>(), copy.GetComponentInChildren<Text>(true));
            EditorUtility.SetDirty(window);
        }

        // ---------- Префабы ----------

        private static Dictionary<string, List<(string name, Bounds box)>> ReadRoomColliders()
        {
            var result = new Dictionary<string, List<(string, Bounds)>>();
            List<(string, Bounds)> list = null;
            foreach (string line in File.ReadAllLines(RoomsFolder + "colliders.txt"))
            {
                string[] p = line.Trim().Split(' ');
                if (p[0] == "#")
                {
                    result[p[1]] = list = new List<(string, Bounds)>();
                    continue;
                }
                if (p.Length < 6)
                    continue;
                float[] v = p.Skip(1).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                var box = new Bounds();
                box.SetMinMax(new Vector3(v[0], 0f, v[2]), new Vector3(v[1], v[4], v[3]));
                list.Add((p[0], box));
            }
            return result;
        }

        private static void RoomSolid(Transform root, string name, Bounds box)
        {
            var solid = new GameObject(name, typeof(BoxCollider));
            solid.transform.SetParent(root, false);
            solid.transform.localPosition = box.center;
            solid.GetComponent<BoxCollider>().size = box.size;
        }

        private static GameObject RoomModel(string name, List<(string name, Bounds box)> solids)
        {
            string path = RoomsFolder + name;
            var model = (ModelImporter)AssetImporter.GetAtPath(path + ".fbx");
            if (model.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.SaveAndReimport();
            }
            RoomTexture(path + ".png", name.StartsWith("furn") ? 512 : 1024);

            string materialPath = RoomsFolder + "M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("SurvivalLife/Props/ChainFence"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".png"));
            material.SetFloat("_Cull", 2f);
            material.SetFloat("_Wrap", 0.4f);
            material.SetFloat("_Rim", 0.04f);
            material.SetFloat("_Exposure", 1.06f);
            material.SetFloat("_Snow", 0f); // снег на верхних гранях — только на улице
            material.renderQueue = 2501;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var root = new GameObject(name);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx").GetComponentInChildren<MeshFilter>();
            var view = new GameObject("View", typeof(MeshFilter), typeof(MeshRenderer));
            view.transform.SetParent(root.transform, false);
            view.transform.localRotation = source.transform.rotation;
            view.transform.localScale = source.transform.lossyScale;
            view.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
            foreach (var (solid, box) in solids)
                RoomSolid(root.transform, solid, box);
            return root;
        }

        private static void RoomTexture(string path, int phone)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (importer.wrapMode == TextureWrapMode.Clamp && importer.maxTextureSize == 2048 && android.maxTextureSize == phone)
                return;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = 4;
            importer.mipMapBias = -0.4f;
            foreach (string platform in new[] { "Android", "iPhone" })
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                settings.overridden = true;
                settings.maxTextureSize = phone;
                settings.format = TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(settings);
            }
            importer.SaveAndReimport();
        }

        private static void RoomLamp(Transform root, string name, Vector3 position, Color color, float range, float day, float night, float flicker)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            var light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = day;
            light.shadows = LightShadows.None;
            go.AddComponent<RoomLight>().SetupInEditor(day, night, flicker);
        }

        private static void RoomFire(Transform root, Vector3 position, float radius, float height)
        {
            ParticleSystem fire = FireSystem(root, "Fire", FlameMaterial("M_FX_Tongue", 0f), 13f, 24);
            fire.transform.localPosition = position;
            fire.transform.localRotation = Quaternion.identity;
            Tongues(fire, new Vector2(height * 0.45f, height * 0.7f), new Vector2(height * 0.7f, height * 1.15f), new Vector2(0.45f, 0.85f));
            ParticleSystem.ShapeModule shape = fire.shape;
            shape.radius = radius;
            shape.scale = new Vector3(1f, 0.35f, 1f);
            ParticleSystem.MainModule main = fire.main;
            main.prewarm = true;
        }

        private static void BuildRoomKit()
        {
            GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(RoomsFolder + name + ".prefab");
            RoomKit.Shell Shell(string name, int x, int y) => new RoomKit.Shell { grid = new Vector2Int(x, y), prefab = Prefab(name), plan = FurniturePictures.Load(name) };
            RoomKit.Piece Piece(string id, params string[] names) => new RoomKit.Piece { id = id, variants = names.Select(Prefab).ToArray(), pictures = names.Select(FurniturePictures.Load).Where(s => s != null).ToArray() };
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<RoomKit>();
                AssetDatabase.CreateAsset(kit, RoomKitPath);
            }
            kit.SetupInEditor(new List<RoomKit.Shell> { Shell("home_shell_1", 4, 3), Shell("home_shell_2", 5, 4), Shell("home_shell_3", 7, 4) },
                Prefab("home_live"),
                new List<RoomKit.Piece>
                {
                    Piece("bed", "furn_bed_a", "furn_bed_b"), Piece("stove", "furn_stove"), Piece("table", "furn_table"),
                    Piece("shelves", "furn_shelves"), Piece("workbench", "furn_workbench"),
                },
                Shell("tent_inside", 3, 2));
            EditorUtility.SetDirty(kit);
        }

        // ---------- Дворы ----------

        // Карта земли двора: R — сырая колея, G — утоптанный грунт, B — солома, A — пятна. dirt(x, z) — насколько здесь вытоптано
        private static Texture2D YardSplat(string file, System.Func<float, float, float> dirt)
        {
            const int size = 512;
            string path = RoomsFolder + file;
            if (!File.Exists(path))
            {
                var map = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                for (int j = 0; j < size; j++)
                {
                    for (int i = 0; i < size; i++)
                    {
                        float x = (i + 0.5f) / size * YardSize - YardSize / 2f, z = (j + 0.5f) / size * YardSize - YardSize / 2f;
                        float noise = Mathf.PerlinNoise(x * 0.45f + 70f, z * 0.45f + 70f) - 0.5f + (Mathf.PerlinNoise(x * 1.6f + 20f, z * 1.6f + 40f) - 0.5f) * 0.5f;
                        float bare = Mathf.Clamp01(dirt(x, z) + noise * 0.75f);
                        float patches = Mathf.PerlinNoise(x * 0.09f + 11f, z * 0.09f + 31f);
                        map.SetPixel(i, j, new Color(Mathf.Clamp01(bare * 1.6f - 1.05f), bare, 0f, patches));
                    }
                }
                File.WriteAllBytes(path, map.EncodeToPNG());
                Object.DestroyImmediate(map);
                AssetDatabase.ImportAsset(path);
            }
            return GroundTexture(path, false, TextureWrapMode.Clamp, size);
        }

        private static Transform Yard(Transform root, string name, Vector3 origin, float level, Texture2D splat)
        {
            var yard = new GameObject(name).transform;
            yard.SetParent(root, false);
            yard.position = origin;
            var ground = new GameObject("Level").transform; // всё, что стоит на земле
            ground.SetParent(yard, false);
            ground.localPosition = new Vector3(0f, level, 0f);

            Material material = GroundMaterialAsset(RoomsFolder + "M_" + name + ".mat", "Ground.shader");
            material.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(BaseFolder + "M_BaseGround.mat"));
            material.SetTexture("_Splat", splat);
            material.SetVector("_Area", new Vector4(origin.x - YardSize / 2f, origin.z - YardSize / 2f, YardSize, YardSize));
            EditorUtility.SetDirty(material);
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.name = "Ground";
            plane.transform.SetParent(ground, false);
            plane.transform.localScale = new Vector3(YardSize / 10f, 1f, YardSize / 10f);
            plane.GetComponent<Renderer>().sharedMaterial = material;
            plane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return ground;
        }

        private static void YardModel(Transform ground, string prefab, float x, float z, float yaw, float size = 1f)
        {
            GameObject model = FarmModel(ground, prefab, x, z, yaw, size);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = false; // двор Палатки переезжает к той, куда вошли
            foreach (Collider solid in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(solid);
        }

        // Трава островками там, где не вытоптано, и по краю комнаты (area — её прямоугольник); w: 0 сухая, 1 зелёная, 2 куст
        private static void YardPlants(Transform ground, int seed, Rect area, System.Func<float, float, float> dirt, Vector3[] bushes, Vector4[] corn, Vector3[] gaps)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            void Tuft(float x, float z, float size)
            {
                bool room = x > area.xMin - 0.2f && x < area.xMax + 0.2f && z > area.yMin - 0.2f && z < area.yMax + 0.2f;
                if (!room && dirt(x, z) < 0.35f)
                    plants.Add(new Vector4(x, size, z, rng.NextDouble() < 0.7 ? 1f : 0f));
            }
            for (int i = 0; i < 520; i++)
            {
                float x = R(-24f, 28f), z = R(-20f, 26f), size = R(0.75f, 1.3f);
                for (int j = rng.Next(2, 6); j > 0; j--)
                    Tuft(x + R(-0.8f, 0.8f), z + R(-0.8f, 0.8f), size * R(0.7f, 1.1f));
            }
            for (int i = 0; i < 260; i++) // у самых стен
            {
                float t = R(0f, 1f), away = R(0.25f, 0.7f);
                switch (i % 4)
                {
                    case 0: Tuft(Mathf.Lerp(area.xMin, area.xMax, t), area.yMin - away, R(0.6f, 1f)); break;
                    case 1: Tuft(area.xMin - away, Mathf.Lerp(area.yMin, area.yMax, t), R(0.6f, 1f)); break;
                    case 2: Tuft(Mathf.Lerp(area.xMin, area.xMax, t), area.yMax + away, R(0.6f, 1.1f)); break;
                    default: Tuft(area.xMax + away, Mathf.Lerp(area.yMin, area.yMax, t), R(0.6f, 1.1f)); break;
                }
            }
            plants.AddRange(bushes.Select(b => new Vector4(b.x, b.z, b.y, 2f)));
            Material material = JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence");
            PlantField Field(string name)
            {
                var field = new GameObject(name, typeof(PlantField)).GetComponent<PlantField>();
                field.transform.SetParent(ground, false);
                return field;
            }
            Field("Plants").Setup(material, plants.ToArray());
            if (corn.Length > 0)
            {
                PlantField field = Field("Corn");
                field.Setup(material, new Vector4[0]);
                field.SetupCorn(corn, gaps);
            }
        }

        // Камера смотрит с юго-запада: высокое — только за домом (север и восток), с юга и запада — трава, кусты и сено
        private static GameObject HouseYard(Transform root, Vector3 origin)
        {
            float Dirt(float x, float z)
            {
                float path = Mathf.Abs(x + 3.5f - Mathf.Sin(z * 0.22f) * 1.4f) - 0.75f; // тропинка от крыльца
                float bare = z < -1f ? 1f - Mathf.Clamp01(path / 0.9f) : 0f;
                float dx = Mathf.Max(-8f - x, x - 10f), dz = Mathf.Max(-0.4f - z, z - 6f);
                bare = Mathf.Max(bare, 0.62f - Mathf.Clamp01(Mathf.Max(dx, dz) / 1.1f)); // вдоль фундамента
                return Mathf.Max(bare, 0.95f - Mathf.Clamp01((new Vector2(x + 3.5f, z + 3.6f).magnitude - 1.4f) / 1.6f));
            }
            Transform ground = Yard(root, "HouseYard", origin, HouseGround, YardSplat("HouseYardSplat.png", Dirt));
            foreach (var (kind, x, z, size) in new[]
                     {
                         ("Tree_A", -11.5f, 12.5f, 1f), ("Tree_B", 14.5f, 9.5f, 0.95f), ("Tree_C", 3f, 27f, 1.1f), ("Tree_A", 24f, 16f, 1.1f), ("Tree_B", -20f, 18f, 1.05f),
                         ("Tree_A", 27f, 2f, 1f), ("Tree_B", 22f, 29f, 1.1f), ("Tree_A", -7f, 32f, 1.1f), ("Tree_A", 34f, 24f, 1.1f), ("Tree_B", 33f, -8f, 1f), ("Tree_A", 24f, -16f, 1f), ("Tree_B", -27f, 6f, 1f),
                     })
                YardModel(ground, kind, x, z, x * 37f, size);
            YardModel(ground, "HayBale", -12.5f, -4f, 25f);
            YardModel(ground, "HayBale", -14.2f, -2.2f, 100f);
            YardModel(ground, "HayBale", 6.5f, -6.5f, 60f);
            YardModel(ground, "Scarecrow", 4.5f, 13.8f, 30f);
            YardModel(ground, "Mailbox", -1.4f, -11.5f, 90f);
            YardPlants(ground, 4107, new Rect(-7.9f, -0.2f, 17.9f, 6f), Dirt,
                new[]
                {
                    new Vector3(-9.6f, 5.4f, 0.9f), new Vector3(-9.8f, 0.6f, 0.7f), new Vector3(-6.6f, -1.6f, 0.55f), new Vector3(1.6f, -1.7f, 0.6f), new Vector3(6.4f, -1.5f, 0.7f), new Vector3(11.8f, 1.5f, 0.9f),
                    new Vector3(11.4f, 6.4f, 1f), new Vector3(-2.5f, 8f, 0.9f), new Vector3(6f, 7.8f, 0.8f), new Vector3(-16f, 4f, 1f), new Vector3(-9f, -9f, 0.9f), new Vector3(10f, -9f, 1f),
                },
                new[] { new Vector4(-18f, 11f, 34f, 34f), new Vector4(16.5f, -14f, 38f, 10f) },
                new[] { new Vector3(-11.5f, 12.5f, 2f), new Vector3(14.5f, 9.5f, 2.2f), new Vector3(4.5f, 13.8f, 1.8f) });
            return ground.parent.gameObject;
        }

        private static GameObject TentYard(Transform root, Vector3 origin)
        {
            float Dirt(float x, float z)
            {
                float path = 1f - Mathf.Clamp01((Mathf.Abs(x - 0.7f - z * 0.12f) - 0.7f) / 0.9f);
                float dx = Mathf.Max(-3f - x, x - 4.4f), dz = Mathf.Max(-z, z - 3.7f);
                return Mathf.Max(z < 0f ? path : 0f, 0.7f - Mathf.Clamp01(Mathf.Max(dx, dz) / 1.2f), 1f - Mathf.Clamp01((new Vector2(x - 1f, z + 2.6f).magnitude - 1.7f) / 1.5f));
            }
            Transform ground = Yard(root, "TentYard", origin, TentGround, YardSplat("TentYardSplat.png", Dirt));
            foreach (var (kind, x, z, size) in new[]
                     {
                         ("Tree_A", -7.5f, 10f, 1f), ("Tree_B", 10.5f, 8f, 1f), ("Tree_C", 2f, 15f, 1.1f), ("Tree_A", 17f, 14f, 1.1f), ("Tree_B", -14f, 16f, 1f), ("Tree_A", 16f, 0f, 1f),
                         ("Tree_B", 8f, 23f, 1.1f), ("Tree_A", 25f, 6f, 1.1f), ("Tree_A", -4f, 25f, 1.05f), ("Tree_B", 21f, -10f, 1f),
                     })
                YardModel(ground, kind, x, z, x * 37f, size);
            YardModel(ground, "HayBale", -8.5f, -3.5f, 30f);
            YardPlants(ground, 5201, new Rect(-3f, -0.2f, 7.4f, 3.9f), Dirt,
                new[]
                {
                    new Vector3(-5f, 4.6f, 0.9f), new Vector3(6.4f, 4.4f, 1f), new Vector3(-5.6f, -1.2f, 0.7f), new Vector3(1.6f, 6f, 0.8f), new Vector3(7f, -2.8f, 0.8f),
                    new Vector3(-9f, 6f, 1f), new Vector3(11f, 3f, 1f), new Vector3(-3.4f, -7f, 0.9f),
                },
                new Vector4[0], new Vector3[0]);
            return ground.parent.gameObject;
        }
    }
}
