using System.Linq;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ключ от тайника Свалки (Art/Models/Props/StashLoot, исходники — RaidProps/StashLoot): вместо жёлтых брусков StashKey_*/Key
    /// ставится золотой ключ с биркой. Крутится объект Spin, сияние Glow стоит на месте и повёрнуто к игровой камере (35°/45°).
    /// Подбор и шанс ключа не меняются (RaidKey, StashGate). Другие локации со своими ключами не затронуты.
    /// Золотые ящики StashCrate_*: кубик 1 × 1 × 1 м остаётся невидимым коллайдером, в нём модель с двумя видами —
    /// Closed и Open; после обыска LootContainer включает Open. Лут и обыск не меняются.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Stash Keys / Stash Crates.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string StashKeyPrefabPath = "Assets/_Project/Art/Models/Props/StashLoot/StashKey.prefab";
        private const string StashKeyModelName = "StashKey_Model";
        private const string StashCratePrefabPath = "Assets/_Project/Art/Models/Props/StashLoot/StashCrate.prefab";
        private const string StashCrateModelName = "StashCrate_Model";

        [MenuItem("Survival Life/Models/Dress Junkyard Stash Keys")]
        public static void DressJunkyardStashKeysInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkStashKeys(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: ключи тайника — " + count + ".");
        }

        /// <summary>Заменяет вид ключей моделью. Повторный вызов пересобирает модели.</summary>
        private static int DressJunkStashKeys(Transform environment)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StashKeyPrefabPath);
            if (!prefab)
                throw new System.InvalidOperationException("Missing " + StashKeyPrefabPath);

            RaidKey[] keys = environment.GetComponentsInChildren<RaidKey>(true); // ключи выключены до старта рейда
            foreach (RaidKey key in keys)
            {
                foreach (Transform old in key.transform.Cast<Transform>().Where(t => t.name == "Key" || t.name == StashKeyModelName).ToList())
                    Object.DestroyImmediate(old.gameObject);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, key.transform);
                model.name = StashKeyModelName;
                var so = new SerializedObject(key);
                so.FindProperty("spin").objectReferenceValue = model.transform.Find("Spin");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return keys.Length;
        }

        [MenuItem("Survival Life/Models/Dress Junkyard Stash Crates")]
        public static void DressJunkyardStashCratesInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = DressJunkStashCrates(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: ящики тайника — " + count + ".");
        }

        /// <summary>Заменяет вид золотых ящиков моделью. Повторный вызов пересобирает модели.</summary>
        private static int DressJunkStashCrates(Transform environment)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StashCratePrefabPath);
            if (!prefab)
                throw new System.InvalidOperationException("Missing " + StashCratePrefabPath);

            var crates = environment.GetComponentsInChildren<LootContainer>(true).Where(c => c.name.StartsWith("StashCrate_")).ToList();
            foreach (LootContainer crate in crates)
            {
                Transform old = crate.transform.Find(StashCrateModelName);
                if (old)
                    Object.DestroyImmediate(old.gameObject);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, crate.transform);
                model.name = StashCrateModelName;
                model.transform.localPosition = Vector3.down * 0.5f; // центр кубика на высоте 0,5 м
                crate.GetComponent<MeshRenderer>().enabled = false;   // коллайдер остаётся
                var so = new SerializedObject(crate);
                so.FindProperty("separateVisual").objectReferenceValue = model.transform.Find("Closed").gameObject;
                so.FindProperty("searchedVisual").objectReferenceValue = model.transform.Find("Open").gameObject;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return crates.Count;
        }
    }
}
