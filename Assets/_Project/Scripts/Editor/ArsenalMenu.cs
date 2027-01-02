using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Visual;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели нового оружия и обвесов: из ArsenalGuns.fbx, ArsenalTools.fbx и ArsenalKatana.fbx собирает префабы
    /// Art/Models/Arsenal/&lt;Имя&gt;.prefab с точками дула, рук и приклада. Запускается вместе с Weapons → Build Weapons.
    /// Точки можно двигать здесь: префабы каждый раз собираются заново (guid сохраняется).
    /// </summary>
    public static partial class ArsenalMenu
    {
        internal const string Folder = "Assets/_Project/Art/Models/Arsenal/";
        internal const string ShellPath = "Assets/_Project/Prefabs/P_LauncherShell.prefab";
        private const string GrenadePath = "Assets/_Project/Prefabs/P_Grenade.prefab";
        private const string DonorMaterial = "Assets/_Project/Art/Models/Weapons/AssaultRifle.mat";

        private struct Point
        {
            public string Name;
            public Vector3 Position;
            public Quaternion Rotation;

            public Point(string name, float x, float y, float z, Quaternion? rotation = null)
            {
                Name = name;
                Position = new Vector3(x, y, z);
                Rotation = rotation ?? Quaternion.identity;
            }
        }

        // Кисти подобраны на автомате: рукоятки у новых стволов той же формы
        [NoAutoStaticsCleanup] private static readonly Quaternion TriggerTurn = new Quaternion(0.6569f, 0.0071f, 0.0602f, 0.7515f);
        [NoAutoStaticsCleanup] private static readonly Quaternion SupportTurn = new Quaternion(0.6306f, 0.7527f, 0.0708f, 0.1754f);

        [NoAutoStaticsCleanup] private static readonly Dictionary<string, (string model, float ground)> Models = new Dictionary<string, (string, float)>
        {
            { "battle_rifle", ("BattleRifle", 1.2f) },
            { "compact_smg", ("CompactSmg", 1.5f) },
            { "combat_shotgun", ("CombatShotgun", 1.15f) },
            { "arc_shotgun", ("ArcShotgun", 1.15f) },
            { "nail_rifle", ("NailRifle", 1.1f) },
            { "grenade_launcher", ("GrenadeLauncher", 1.25f) },
            { "ammo_grenade", ("GrenadeRound", 3.6f) },
            { "ammo_cell", ("EnergyCell", 2.6f) },
            { "bat_nails", ("BatNails", 1.2f) },
            { "fire_axe", ("FireAxe", 1.2f) },
            { "chainsaw", ("Chainsaw", 1.2f) },
            { "katana", ("Katana", 1.2f) },
            { "harpoon", ("Harpoon", 0.75f) }, // HarpoonMenu
            { "harpoon_2", ("Harpoon2", 0.75f) },
            { "katana_sheath", ("KatanaSheath", 1.2f) }, // не предмет: ножны на спине героя
            { "att_laser", ("AttLaser", 3.5f) },
            { "att_silencer", ("AttSilencer", 2.4f) },
            { "att_grip", ("AttGrip", 3f) },
            { "att_magazine", ("AttMagazine", 2.6f) },
            { "att_magazine_quick", ("AttMagazine", 2.6f) }, // на стволе вид меняет AttachmentVisuals
        };

        private static Point[] PointsOf(string model)
        {
            switch (model)
            {
                case "BattleRifle":
                    Point[] scar = Gun(0.1235f, 0.728f, -0.075f, 0.018f, 0.385f, 0.030f, -0.362f);
                    // Рукоятка ниже и ближе к прикладу, чем у остальных: палец ложится на спуск
                    scar[1] = new Point("TriggerHand", 0.054f, -0.051f, -0.164f, TriggerTurn);
                    return scar;
                case "CompactSmg": return Gun(0.072f, 0.299f, -0.075f, -0.045f, 0.125f, 0.020f, -0.385f);
                case "CombatShotgun": return Gun(0.138f, 0.976f, -0.080f, -0.006f, 0.470f, 0.010f);
                case "ArcShotgun":
                    // «Prong» — кончики медных усиков: с них бьёт молния (ArcBolts)
                    return Gun(0.113f, 0.712f, -0.080f, -0.030f, 0.350f, 0.010f, -0.35f).Concat(new[]
                    {
                        new Point("Prong", 0.043f, 0.112f, 0.712f), new Point("Prong", -0.043f, 0.112f, 0.712f),
                        new Point("Prong", 0f, 0.076f, 0.712f), new Point("Prong", 0f, 0.149f, 0.712f),
                    }).ToArray();
                case "NailRifle":
                    // Гвоздь вылетает между рельсами, искры — из жерла каждого
                    return Gun(0.110f, 0.905f, -0.080f, -0.010f, 0.310f, 0.060f, -0.375f).Concat(new[]
                    {
                        new Point("Prong", 0f, 0.1405f, 0.905f), new Point("Prong", 0f, 0.080f, 0.905f),
                    }).ToArray();
                case "GrenadeLauncher": return Gun(0.125f, 0.663f, -0.080f, 0.002f, 0.450f, 0.000f);
                case "Chainsaw":
                    // Середины рукоятей, +Y — к большому пальцу: задняя стоит с наклоном вперёд, передняя дуга лежит поперёк
                    return new[]
                    {
                        new Point("TriggerHand", 0f, 0.05f, -0.045f, Quaternion.Euler(28f, 0f, 0f)),
                        new Point("Support", 0f, 0.286f, 0.188f, Quaternion.Euler(0f, 0f, -90f)),
                    };
                case "AttSilencer": return new[] { new Point("Muzzle", 0f, 0f, 0.212f) };
                case "AttGrip":
                    // Кулак вокруг вертикальной рукоятки, большой палец вверх
                    return new[]
                    {
                        new Point("Support", -0.096f, -0.062f, -0.075f,
                            Quaternion.LookRotation(new Vector3(0.5f, 0f, 0.866f), Vector3.up) * Quaternion.Euler(90f, 0f, 0f)),
                    };
                default: return new Point[0];
            }
        }

        private static Point[] Gun(float muzzleY, float muzzleZ, float supportX, float supportY, float supportZ, float stockY, float stockZ = -0.33f) => new[]
        {
            new Point("Muzzle", 0f, muzzleY, muzzleZ),
            new Point("TriggerHand", 0.064f, -0.026f, -0.114f, TriggerTurn),
            new Point("Support", supportX, supportY, supportZ, SupportTurn),
            new Point("Stock", 0f, stockY, stockZ),
        };

        /// <summary>Имя модели предмета или null — это не из этого набора.</summary>
        internal static string ModelName(string id) => Models.TryGetValue(id, out var m) ? m.model : null;

        internal static float GroundScale(string model)
        {
            foreach (var m in Models.Values)
            {
                if (m.model == model)
                {
                    return m.ground;
                }
            }
            return 1.2f;
        }

        internal static GameObject Prefab(string id) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(Folder + ModelName(id) + ".prefab");

        // Стволы со своим файлом и текстурой: корпуса из Meshy, облегчены в Blender, магазины сделаны под них
        private static string OwnSet(string model) =>
            model == "BattleRifle" ? "ArsenalScar" : model == "CompactSmg" ? "ArsenalOsa" : model == "GrenadeLauncher" ? "ArsenalThunder" : model == "ArcShotgun" ? "ArsenalArc" : model == "NailRifle" ? "ArsenalNail" : model == "EnergyCell" ? "ArsenalCell" : null;

        [MenuItem("Survival Life/Weapons/Build Weapon Models")]
        public static void BuildModels()
        {
            var built = new HashSet<string>();
            foreach (string set in new[] { "ArsenalGuns", "ArsenalScar", "ArsenalOsa", "ArsenalThunder", "ArsenalArc", "ArsenalNail", "ArsenalCell", "ArsenalTools", "ArsenalKatana" })
            {
                Import(set);
                Material material = MaterialOf(set);
                foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(Folder + set + ".fbx").OfType<Mesh>())
                {
                    if (Models.Values.All(m => m.model != mesh.name) || (OwnSet(mesh.name) ?? set) != set)
                    {
                        continue;
                    }
                    var root = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                    root.GetComponent<MeshFilter>().sharedMesh = mesh;
                    root.GetComponent<MeshRenderer>().sharedMaterial = material;
                    foreach (Point point in PointsOf(mesh.name))
                    {
                        Transform child = new GameObject(point.Name).transform;
                        child.SetParent(root.transform, false);
                        child.localPosition = point.Position;
                        child.localRotation = point.Rotation;
                    }
                    if (mesh.name == "GrenadeLauncher")
                    {
                        AddDrum(root, set, material);
                    }
                    if (mesh.name == "ArcShotgun")
                    {
                        AddGlow(root, set, "ArcGlow", false);
                    }
                    if (mesh.name == "NailRifle")
                    {
                        AddGlow(root, set, "NailGlow", true);
                        AddMagazine(root, set, "NailMag", material);
                    }
                    if (mesh.name == "EnergyCell")
                    {
                        AddGlow(root, set, "CellGlow", false);
                    }
                    if (mesh.name == "AttLaser")
                    {
                        AttachmentsMenu.AddBeam(root);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, Folder + mesh.name + ".prefab");
                    Object.DestroyImmediate(root);
                    built.Add(mesh.name);
                }
            }
            HarpoonMenu.BuildModels(built);
            BuildKits();
            BuildShell();
            AttachmentsMenu.AddPoints();
            AssetDatabase.SaveAssets();
            string missing = string.Join(", ", Models.Values.Select(m => m.model).Where(m => !built.Contains(m)));
            Debug.Log("[Weapons] Моделей собрано " + built.Count + (missing.Length > 0 ? ", нет в fbx: " + missing : "") + ".");
        }

        /// <summary>Барабан гранатомёта — отдельная модель из того же файла, ноль на своей оси: крутится при выстреле и перезарядке.</summary>
        private static void AddDrum(GameObject root, string set, Material material)
        {
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(Folder + set + ".fbx").OfType<Mesh>().First(m => m.name == "GrenadeDrum");
            var drum = new GameObject("Drum", typeof(MeshFilter), typeof(MeshRenderer), typeof(DrumSpin));
            drum.transform.SetParent(root.transform, false);
            drum.transform.localPosition = new Vector3(0f, 0.0693f, 0f);
            drum.GetComponent<MeshFilter>().sharedMesh = mesh;
            drum.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Магазин отдельной моделью, ноль в своей середине: выходит при перезарядке.</summary>
        private static void AddMagazine(GameObject root, string set, string part, Material material)
        {
            var magazine = new GameObject("Magazine", typeof(MeshFilter), typeof(MeshRenderer), typeof(MagazineSwap));
            magazine.transform.SetParent(root.transform, false);
            magazine.transform.localPosition = new Vector3(0f, 0f, 0.1225f); // середина магазина: вокруг неё крутится, когда падает
            magazine.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAllAssetsAtPath(Folder + set + ".fbx").OfType<Mesh>().First(m => m.name == part);
            magazine.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>«Разряд»: колба и концы вилки — отдельная модель со светящимся материалом. Здесь же материал самой молнии.</summary>
        private static void AddGlow(GameObject root, string set, string part, bool rail)
        {
            var glow = new GameObject("Glow", typeof(MeshFilter), typeof(MeshRenderer), typeof(ArcGlow));
            glow.transform.SetParent(root.transform, false);
            glow.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAllAssetsAtPath(Folder + set + ".fbx").OfType<Mesh>().First(m => m.name == part);
            glow.GetComponent<MeshRenderer>().sharedMaterial = Plain(Folder + "ArcGlow.mat", "Universal Render Pipeline/Unlit", new Color(0.2f, 0.6f, 0.9f));
            glow.GetComponent<MeshRenderer>().sharedMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "ArcGlow.png")); // молнии в лампе
            var charge = new SerializedObject(glow.GetComponent<ArcGlow>());
            charge.FindProperty("rail").boolValue = rail;
            charge.ApplyModifiedPropertiesWithoutUndo();
            const string bolt = "Assets/_Project/Resources/" + ArcBolts.MaterialPath + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(bolt) == null)
            {
                AssetDatabase.CopyAsset("Assets/_Project/Art/Effects/M_FX_Spark.mat", bolt); // умеет цвет вершин и складывается со светом
            }
            var line = AssetDatabase.LoadAssetAtPath<Material>(bolt);
            line.SetTexture("_BaseMap", SoftLine()); // края линии тают, иначе вблизи видна плоская лента
            line.SetColor("_BaseColor", Color.white); // цвет самих линий задаёт ArcBolts
            EditorUtility.SetDirty(line);
        }

        /// <summary>Поперёк линии: светлая середина и плавно в ничто к краям.</summary>
        private static Texture2D SoftLine()
        {
            const string path = "Assets/_Project/Resources/Effects/ArcBoltSoft.png";
            if (!File.Exists(path))
            {
                var picture = new Texture2D(4, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                {
                    float d = Mathf.Abs((y + 0.5f) / 32f - 1f);
                    float a = Mathf.Clamp01(Mathf.Exp(-d * d * 5f) - 0.0067f) * Mathf.Clamp01((1f - d) * 6f);
                    for (int x = 0; x < 4; x++)
                    {
                        picture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Plain(string path, string shader, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Обвесы, сделанные под каждый ствол: модели, материалы и лист картинок берёт AttachmentVisuals из Resources.
        /// ScarParts — «Шрам», OsaParts — «Оса», ThunderParts — гранатомёт, GunParts — все остальные.
        /// </summary>
        private static void BuildKits()
        {
            const string resources = "Assets/_Project/Resources/";
            foreach ((string name, int size) in new[] { ("ScarParts", 1024), ("OsaParts", 2048), ("ThunderParts", 1024), ("GunParts", 2048) })
            {
                SetModel(resources + name + ".fbx");
                SetTexture(Folder + name + ".png", size);
                var material = AssetDatabase.LoadAssetAtPath<Material>(resources + name + ".mat");
                if (material == null)
                {
                    material = new Material(AssetDatabase.LoadAssetAtPath<Material>(DonorMaterial));
                    AssetDatabase.CreateAsset(material, resources + name + ".mat");
                }
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png"));
                EditorUtility.SetDirty(material);
            }
            var sheet = (TextureImporter)AssetImporter.GetAtPath(resources + "GunAttachmentSheet.png");
            if (sheet.mipmapEnabled || !sheet.alphaIsTransparency || sheet.maxTextureSize != 4096)
            {
                sheet.mipmapEnabled = false;
                sheet.alphaIsTransparency = true;
                sheet.wrapMode = TextureWrapMode.Clamp;
                sheet.maxTextureSize = 4096; // девять рядов по 240 точек
                sheet.textureCompression = TextureImporterCompression.CompressedHQ;
                sheet.SaveAndReimport();
            }
        }

        /// <summary>Снаряд гранатомёта — граната, которая рвётся от удара.</summary>
        private static void BuildShell()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath) == null)
            {
                AssetDatabase.CopyAsset(GrenadePath, ShellPath);
            }
            GameObject shell = PrefabUtility.LoadPrefabContents(ShellPath);
            shell.name = "P_LauncherShell";
            foreach (Transform child in shell.transform.Cast<Transform>().ToList())
            {
                Object.DestroyImmediate(child.gameObject);
            }
            foreach (Renderer old in shell.GetComponents<Renderer>())
            {
                Object.DestroyImmediate(old);
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "GrenadeRound.prefab"), shell.transform);
            model.transform.localScale = Vector3.one * (1.5f / shell.transform.localScale.x); // в полёте видно с камеры
            var data = new SerializedObject(shell.GetComponent<Grenade>());
            data.FindProperty("explodeOnImpact").boolValue = true;
            data.FindProperty("heroDamageFraction").floatValue = 0.45f; // вплотную больно, но не насмерть
            data.FindProperty("fuseTime").floatValue = 4f;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(shell, ShellPath);
            PrefabUtility.UnloadPrefabContents(shell);
        }

        private static void Import(string set)
        {
            SetModel(Folder + set + ".fbx");
            SetTexture(Folder + set + ".png", 2048);
        }

        private static void SetModel(string path)
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(path);
            bool sheathed = path.EndsWith("/ArsenalKatana.fbx"); // клинок прячется в ножны прямо в игре (SheathedBlade)
            if (model.materialImportMode != ModelImporterMaterialImportMode.None || model.importAnimation || sheathed && !model.isReadable)
            {
                model.importBlendShapes = false;
                model.importAnimation = false;
                model.importCameras = false;
                model.importLights = false;
                model.isReadable = sheathed;
                model.importNormals = ModelImporterNormals.Import;
                model.importTangents = ModelImporterTangents.None;
                model.meshCompression = ModelImporterMeshCompression.Low;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.SaveAndReimport();
            }
        }

        private static void SetTexture(string path, int size)
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(path);
            if (texture.maxTextureSize != size || !texture.mipmapEnabled)
            {
                texture.maxTextureSize = size;
                texture.mipmapEnabled = true;
                texture.anisoLevel = 4;
                texture.textureCompression = TextureImporterCompression.CompressedHQ;
                texture.SaveAndReimport();
            }
        }

        private static Material MaterialOf(string set)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + set + ".mat");
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(DonorMaterial));
                AssetDatabase.CreateAsset(material, Folder + set + ".mat");
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + set + ".png"));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
