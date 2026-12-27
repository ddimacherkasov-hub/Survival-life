using System.Linq;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Брошенная граната, Молотов и кислотная выглядят как сам предмет: вместо шара и капсулы — его модель с земли (ItemData.pickupModel).
    /// Граната рейдера и Сорванца поверх этого надевает свою модель из руки (ThrownLook).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Thrown Items")]
        public static void DressThrownItems()
        {
            foreach (var (path, item) in new[] { (GrenadePrefabPath, "grenade"), (MolotovPrefabPath, "molotov"), (AcidPrefabPath, "acid_grenade") })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                DressThrown(root, item);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Survival Life] Бросок: модели предметов в P_Grenade, P_Molotov, P_AcidGrenade. Сцены пересоздавать не нужно.");
        }

        /// <summary>Высота брошенного в метрах: чуть крупнее настоящего, но меньше головы героя (0,25 м). На земле предмет крупнее.</summary>
        private static float ThrownHeight(string itemId)
        {
            switch (itemId)
            {
                case "molotov": return 0.32f;
                case "acid_grenade": return 0.22f;
                default: return 0.17f;
            }
        }

        private static void DressThrown(GameObject thrown, string itemId)
        {
            ItemData item = AssetDatabase.FindAssets("t:ItemData").Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(i => i.id == itemId);
            if (item == null || item.pickupModel == null)
            {
                return; // модели нет — остаётся простая фигура
            }
            if (thrown.transform.Find("Model") is Transform old)
            {
                Object.DestroyImmediate(old.gameObject);
            }
            if (thrown.TryGetComponent(out MeshRenderer shape))
            {
                Object.DestroyImmediate(shape);
                Object.DestroyImmediate(thrown.GetComponent<MeshFilter>());
            }
            thrown.transform.localScale = Vector3.one;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(item.pickupModel, thrown.transform);
            model.name = "Model";
            float scale = ThrownHeight(itemId) / BoundsOf(model).size.y;
            model.transform.localScale *= scale;
            // Кувыркается вокруг своей середины
            model.transform.localPosition = -thrown.transform.InverseTransformPoint(BoundsOf(model).center);
        }

        private static Bounds BoundsOf(GameObject model)
        {
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();
            Bounds bounds = parts[0].bounds;
            foreach (Renderer part in parts)
            {
                bounds.Encapsulate(part.bounds);
            }
            return bounds;
        }
    }
}
