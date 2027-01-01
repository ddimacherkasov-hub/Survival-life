using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Trophies → Build: из модели Art/Models/Props/Trophies собирает стену трофеев для дома деда
    /// (деталь trophy_board и по одной на каждого босса) и список Resources/Trophies с картинками и ключами текстов.
    /// </summary>
    public static class TrophiesMenu
    {
        private const string Folder = "Assets/_Project/Art/Models/Props/Trophies/";
        private const string Model = Folder + "home_trophies", Mask = Folder + "trophy_industrial_zone", Shackle = Folder + "trophy_military_sector", Lantern = Folder + "trophy_flooded_city", Flask = Folder + "trophy_science_complex", Log = Folder + "elias_log", Tags = Folder + "seven_tags"; // противогаз Вахтёра висит отдельно, на камине; один предмет в файле называется по файлу
        private static readonly Vector3 LanternAt = new Vector3(-1.9f, 1.36f, 5.0f); // полка камина
        private static readonly Vector3 FlaskAt = new Vector3(-2.76f, 1.36f, 5.0f); // там же, между часами и цилиндром
        private static readonly Vector3 LogAt = new Vector3(-3.30f, 1.36f, 4.96f); // левый край полки, перед свечой
        private static readonly Vector3 TagsAt = new Vector3(-2.65f, 1.27f, 4.72f); // под каминной полкой, на её переднем крае
        private const string PartPrefix = "trophy_";
        private const string SetPath = "Assets/_Project/Resources/" + TrophySet.ResourcePath + ".asset";

        // Порядок в окне и на стене: слева направо, сверху вниз, цилиндр Конферансье — над камином
        private static readonly string[] Locations =
        {
            "junkyard", "meat_plant", "hospital", "oil_depot", "treatment_plant", "raider_camp", "amusement_park", "industrial_zone", "military_sector", "flooded_city", "science_complex",
        };

        [MenuItem("Survival Life/Trophies/Build")]
        public static void Build()
        {
            GameObject wall = BuildWall();
            var set = AssetDatabase.LoadAssetAtPath<TrophySet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<TrophySet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.wall = wall;
            set.trophies = Locations.Select(id => new Trophy
            {
                locationId = id,
                picture = Picture(Folder + "icon_" + id + ".png"),
                nameKey = "trophy." + id + ".name",
                storyKey = "trophy." + id + ".story",
                laterStat = id == "military_sector" ? Raid.SevenNames.StatRead : string.Empty, // имя Седьмого узнали
            }).ToList();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Трофеи собраны: " + set.trophies.Count);
        }

        private static GameObject BuildWall()
        {
            var root = new GameObject("home_trophies");
            AddParts(root.transform, Model, "M_home_trophies", 1024);
            AddParts(root.transform, Mask, "M_home_mask", 512);
            AddParts(root.transform, Shackle, "M_home_seven", 512); // кандал Седьмого, тоже на трубе
            AddProp(root.transform, "flooded_city", Lantern, "M_home_ferryman", LanternAt, 0.42f, 335f); // фонарь Паромщика (Meshy)
            SerumTrophy.Build(Flask, Prepare(Flask, "M_home_eight", 256), FlaskAt, 0.40f, 0f).transform.SetParent(root.transform, false); // колба R-7 Восьмого
            LogTrophy.Build(Log, TrophyRoom.LogModel, Prepare(Log, "M_home_log", 512), LogAt, 20f).transform.SetParent(root.transform, false); // журнал Элиаса: не трофей, за «Список»
            TagsTrophy.Build(Tags, TrophyRoom.TagsModel, Prepare(Tags, "M_home_tags", 512), TagsAt).transform.SetParent(root.transform, false); // семь бирок: не трофей, за «Перекличку»
            // Стена висит высоко: её коллайдер только ловит касания, пройти к столу он не мешает
            Solid(root.transform, "Wall", new Vector3(-0.88f, 1.83f, 5.5f), new Vector3(1.72f, 1.45f, 0.16f));
            Solid(root.transform, "Chalkboard", new Vector3(-1.45f, 0.6f, 4.24f), new Vector3(0.66f, 1.2f, 0.44f));
            Score(root.transform);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Model + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddParts(Transform root, string model, string materialName, int phone)
        {
            Material material = Prepare(model, materialName, phone);
            foreach (MeshFilter part in AssetDatabase.LoadAssetAtPath<GameObject>(model + ".fbx").GetComponentsInChildren<MeshFilter>())
            {
                View(root, part.name.Substring(PartPrefix.Length), part, material);
            }
        }

        /// <summary>Отдельная вещь, чьё место не записано в модели: ставим дном в точку at, высотой height метров.</summary>
        private static void AddProp(Transform root, string id, string model, string materialName, Vector3 at, float height, float turn)
        {
            Material material = Prepare(model, materialName, 512);
            MeshFilter part = AssetDatabase.LoadAssetAtPath<GameObject>(model + ".fbx").GetComponentInChildren<MeshFilter>();
            Transform view = View(root, id, part, material);
            view.localRotation = Quaternion.Euler(0f, turn, 0f) * part.transform.rotation;
            Bounds size = view.GetComponent<Renderer>().bounds;
            view.localScale *= height / size.size.y;
            size = view.GetComponent<Renderer>().bounds;
            view.localPosition += at - new Vector3(size.center.x, size.min.y, size.center.z);
        }

        private static Transform View(Transform root, string id, MeshFilter part, Material material)
        {
            var view = new GameObject(id, typeof(MeshFilter), typeof(MeshRenderer));
            view.transform.SetParent(root, false);
            view.transform.localPosition = part.transform.position;
            view.transform.localRotation = part.transform.rotation;
            view.transform.localScale = part.transform.lossyScale;
            view.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
            return view.transform;
        }

        private static Material Prepare(string model, string materialName, int phone)
        {
            var importer = AssetImporter.GetAtPath(model + ".fbx") as ModelImporter; // у колбы R-7 модели-файла нет, её строит код
            if (importer != null && importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            Texture(model + ".png", phone, false);

            string materialPath = Folder + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("SurvivalLife/Props/ChainFence"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(model + ".png"));
            material.SetFloat("_Cull", 2f); // как у комнаты Дома (BaseRooms)
            material.SetFloat("_Wrap", 0.4f);
            material.SetFloat("_Rim", 0.04f);
            material.SetFloat("_Exposure", 1.06f);
            material.SetFloat("_Snow", 0f);
            material.renderQueue = 2501;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Solid(Transform root, string name, Vector3 center, Vector3 size)
        {
            var solid = new GameObject(name, typeof(BoxCollider));
            solid.transform.SetParent(root, false);
            solid.transform.localPosition = center;
            solid.GetComponent<BoxCollider>().size = size;
        }

        /// <summary>Мел на доске: числа рядом с нарисованными черепом и кубком. Плоскость доски — из build_trophies.py.</summary>
        private static void Score(Transform root)
        {
            Vector3 right = new Vector3(0.848f, 0f, -0.5299f), up = new Vector3(0.0829f, 0.9877f, 0.1327f);
            var go = new GameObject("Score", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(740f, 800f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.localScale = Vector3.one * 0.001f;
            rect.localPosition = new Vector3(-1.4625f, 0.3667f, 4.164f);
            rect.localRotation = Quaternion.LookRotation(Vector3.Cross(right, up), up);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            Chalk(rect, TrophyRoom.KillsText, 585f, new Color(0.93f, 0.92f, 0.85f));
            Chalk(rect, TrophyRoom.WonText, 235f, new Color(0.96f, 0.80f, 0.45f));
        }

        private static void Chalk(RectTransform board, string path, float height, Color color)
        {
            var go = new GameObject(path.Substring(path.IndexOf('/') + 1), typeof(RectTransform), typeof(Text));
            go.transform.SetParent(board, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(115f, height);
            rect.sizeDelta = new Vector2(430f, 250f);
            var text = go.GetComponent<Text>();
            text.font = UiSkin.Heavy;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 40;
            text.resizeTextMaxSize = 210;
            text.raycastTarget = false;
            text.text = "0";
        }

        private static Texture2D Picture(string path)
        {
            Texture(path, 512, true);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void Texture(string path, int phone, bool picture)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (android.overridden && android.maxTextureSize == phone && importer.wrapMode == TextureWrapMode.Clamp)
            {
                return;
            }
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.alphaIsTransparency = picture;
            importer.anisoLevel = picture ? 1 : 4;
            importer.mipMapBias = picture ? 0f : -0.4f;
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
    }
}
