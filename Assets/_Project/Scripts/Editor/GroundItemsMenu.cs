using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели предметов, лежащих на земле в рейдах (Art/Models/Props/GroundItems, исходники — RaidProps/GroundItems).
    /// Survival Life → Models → Setup Ground Items: делает префаб P_&lt;id&gt; для каждого предмета, записывает его в ItemData.pickupModel
    /// и добавляет в P_ItemPickup светлый кружок на земле. Сцены пересоздавать не нужно: везде один и тот же P_ItemPickup.
    /// Меш предмета называется Item&lt;Id&gt;_L0 (ammo_pistol → ItemAmmoPistol_L0); у ружей берутся модели из Art/Models/Weapons.
    /// Нет модели — остаётся цветной кубик. Радиус подбора, количество и лут здесь не меняются.
    /// </summary>
    public static class GroundItemsMenu
    {
        private const string Folder = "Assets/_Project/Art/Models/Props/GroundItems/";
        private const string PrefabsFolder = Folder + "Prefabs";
        private const string WeaponsFolder = "Assets/_Project/Art/Models/Weapons/";
        private const string ItemsFolder = "Assets/_Project/Data/Items";
        private const string PickupPrefabPath = "Assets/_Project/Prefabs/P_ItemPickup.prefab";
        private const string HaloName = "Halo";

        private const float DefaultScale = 1.35f; // крупнее настоящих: иначе с высоты игровой камеры не разглядеть
        private const float BaseHeight = -0.21f;  // низ модели относительно центра предмета (центр — 0,35 м над землёй)

        /// <summary>Высокие предметы уменьшаем, маленький пистолет увеличиваем.</summary>
        private static float ScaleOf(string id)
        {
            switch (id)
            {
                case "molotov": return 0.6f;       // 0,49 м
                case "grenade": return 0.5f;       // 0,27 м — с голову героя, раньше была вдвое больше головы
                case "ammo_rifle":
                case "ammo_rifle_ap":
                case "ammo_rifle_inc":
                case "water":
                case "food_can": return 1.2f;
                case "acid_grenade": return 0.55f; // 0,35 м
                case "serum": return 1.25f;
                case "pistol": return 1.5f;
                default: return DefaultScale;
            }
        }

        /// <summary>Имя модели в Art/Models/Weapons или null — обычный предмет.</summary>
        private static string WeaponModel(string id)
        {
            switch (id)
            {
                case "shotgun": return "Shotgun";
                case "rifle": return "Rifle";
                case "assault_rifle": return "AssaultRifle";
                case "uzi_dual": return "UziDual";
                default: return ArsenalMenu.ModelName(id);
            }
        }

        [MenuItem("Survival Life/Models/Setup Ground Items")]
        public static void SetupGroundItems()
        {
            Material material = SetupMaterial();
            if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            {
                AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Prefabs");
            }

            Dictionary<string, GameObject> meshes = AssetDatabase.LoadAllAssetsAtPath(Folder + "GroundItems_LOD0.fbx").OfType<GameObject>()
                .Where(g => g.GetComponent<MeshFilter>()).ToDictionary(g => g.GetComponent<MeshFilter>().sharedMesh.name);
            var missing = new List<string>();
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:ItemData", new[] { ItemsFolder }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                var root = new GameObject("P_" + item.id);
                string weapon = WeaponModel(ItemsMenu.BaseId(item.id));
                bool built = weapon != null
                    ? BuildWeapon(root.transform, weapon, ItemsMenu.BaseId(item.id) == "uzi_dual")
                    : BuildItem(root.transform, ItemsMenu.BaseId(item.id), meshes, material);
                if (built)
                {
                    item.pickupModel = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/P_" + item.id + ".prefab");
                    EditorUtility.SetDirty(item);
                    count++;
                }
                else
                {
                    missing.Add(item.id);
                }
                Object.DestroyImmediate(root);
            }

            GameObject pickup = PrefabUtility.LoadPrefabContents(PickupPrefabPath);
            AddHalo(pickup.transform);
            PrefabUtility.SaveAsPrefabAsset(pickup, PickupPrefabPath);
            PrefabUtility.UnloadPrefabContents(pickup);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Предметы на земле: моделей " + count +
                      (missing.Count > 0 ? ", без модели (кубик): " + string.Join(", ", missing) : "") + ".");
        }

        /// <summary>Светлый кружок на земле под предметом: лежит на месте, пока предмет качается и крутится.</summary>
        internal static void AddHalo(Transform pickup)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "M_ItemHalo.mat");
            if (material == null || pickup.Find(HaloName) != null)
            {
                return;
            }
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            halo.name = HaloName;
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.transform.SetParent(pickup, false);
            halo.transform.localPosition = new Vector3(0f, -0.31f, 0f);
            halo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            halo.transform.localScale = Vector3.one * 1.7f;
            var renderer = halo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static bool BuildItem(Transform root, string id, Dictionary<string, GameObject> meshes, Material material)
        {
            string name = "Item" + string.Concat(id.Split('_').Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
            if (!meshes.TryGetValue(name + "_L0", out GameObject source))
            {
                return false;
            }
            float scale = ScaleOf(id);
            Renderer part = AddPart(root, source.GetComponent<MeshFilter>().sharedMesh, material, source.transform.localRotation, source.transform.localScale * scale);
            Bounds b = part.bounds;
            part.transform.localPosition = new Vector3(-b.center.x, BaseHeight - b.min.y, -b.center.z); // крутится вокруг середины
            return true;
        }

        private static bool BuildWeapon(Transform root, string name, bool pair)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponsFolder + name + ".prefab") ??
                         AssetDatabase.LoadAssetAtPath<GameObject>(ArsenalMenu.Folder + name + ".prefab");
            if (prefab == null)
            {
                return false;
            }
            // Копия материала без метки героя: оружие на земле не должно попадать в его обводку
            Material source = prefab.GetComponent<MeshRenderer>().sharedMaterial;
            string path = Folder + "M_Ground" + (source.name.StartsWith("Arsenal") ? source.name : name) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(source);
            material.SetFloat("_HeroMask", 0f);
            material.renderQueue = 2501;
            EditorUtility.SetDirty(material);

            Mesh mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < (pair ? 2 : 1); i++)
            {
                // Лежит на боку, боком к камере; два УЗИ — крест-накрест
                float yaw = pair ? (i == 0 ? 55f : 125f) : 90f;
                Renderer part = AddPart(root, mesh, material, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-12f, 0f, 75f), Vector3.one * (pair ? 1.3f : ArsenalMenu.GroundScale(name)));
                part.transform.localPosition = new Vector3(0f, i * 0.09f, 0f) - part.bounds.center;
                foreach (string extra in new[] { "Drum", "Glow", "Magazine", "Coil" }) // барабан, лампа, магазин, катушка — отдельные модели
                {
                    if (prefab.transform.Find(extra) is Transform own)
                    {
                        Material look = extra == "Glow" || extra == "Coil" ? own.GetComponent<MeshRenderer>().sharedMaterial : material;
                        AddPart(part.transform, own.GetComponent<MeshFilter>().sharedMesh, look, Quaternion.identity, Vector3.one).transform.localPosition = own.localPosition;
                    }
                }
            }
            return true;
        }

        private static Renderer AddPart(Transform root, Mesh mesh, Material material, Quaternion rotation, Vector3 scale)
        {
            var part = new GameObject("Model", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, false);
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        /// <summary>Настройки импорта и общий материал: один на все предметы, поэтому они рисуются дёшево.</summary>
        private static Material SetupMaterial()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Folder + "GroundItems_LOD0.fbx");
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation)
            {
                importer.importBlendShapes = false;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.isReadable = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Material>(Folder + "M_GroundItems.mat");
        }
    }
}
