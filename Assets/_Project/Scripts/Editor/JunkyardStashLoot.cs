using System.Linq;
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
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Stash Keys.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string StashKeyPrefabPath = "Assets/_Project/Art/Models/Props/StashLoot/StashKey.prefab";
        private const string StashKeyModelName = "StashKey_Model";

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
    }
}
