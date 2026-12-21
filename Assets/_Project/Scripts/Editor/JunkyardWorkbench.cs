using System.Linq;
using SurvivalLife.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Верстаки автосервиса Свалки (Art/Models/Props/Workbench, исходники — RaidProps/Workbench).
    /// Кубики Workbench_0…3 гаража (4 × 0,9 × 1,2 м) остаются невидимыми коллайдерами того же размера, что и стол;
    /// поверх ставятся четыре разные модели Bench_A…D. Середина столешниц пустая — на Workbench_2 может лежать ключ от тайника.
    /// Верстак можно обыскать как ящик: таблица LT_Junkyard_Workbench (металл, шанс — lootChance в ассете).
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Workbenches.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string WorkbenchFolder = "Assets/_Project/Art/Models/Props/Workbench/";
        private const string WorkbenchPrefix = "Workbench_";
        private const string WorkbenchModelSuffix = "_Model";
        private const string WorkbenchSearchSuffix = "_Search";
        private const float WorkbenchLootChance = 0.4f; // только для новой таблицы, дальше баланс крутится в ассете

        [MenuItem("Survival Life/Models/Dress Junkyard Workbenches")]
        public static void DressJunkyardWorkbenchesInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            var pickup = AssetDatabase.LoadAssetAtPath<ItemPickup>(PickupPrefabPath);
            int count = DressJunkWorkbenches(environment.transform, GetItemDatabase(), pickup);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: верстаки — " + count + ".");
        }

        /// <summary>Заменяет вид кубиков верстаков моделями и добавляет обыск. Повторный вызов всё пересобирает.</summary>
        private static int DressJunkWorkbenches(Transform environment, ItemDatabase items, ItemPickup pickupPrefab)
        {
            Transform garage = environment.Find("AutoService/Garage");
            if (!garage)
                throw new System.InvalidOperationException("No AutoService/Garage in the junkyard environment");
            foreach (var old in garage.Cast<Transform>().Where(t => t.name.StartsWith(WorkbenchPrefix) &&
                         (t.name.EndsWith(WorkbenchModelSuffix) || t.name.EndsWith(WorkbenchSearchSuffix))).ToList())
                Object.DestroyImmediate(old.gameObject);

            LootTable loot = GetWorkbenchLoot(items);
            string[] ids = { "Bench_A", "Bench_B", "Bench_C", "Bench_D" };
            int count = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                Transform box = garage.Find(WorkbenchPrefix + i);
                if (!box)
                {
                    Debug.LogWarning("[Survival Life] Свалка: нет верстака " + WorkbenchPrefix + i + ".");
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorkbenchFolder + ids[i] + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + WorkbenchFolder + ids[i] + ".prefab");

                // Рядом с кубиком, а не внутри: у кубика неравномерный масштаб.
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, garage);
                model.name = box.name + WorkbenchModelSuffix;
                Vector3 p = box.localPosition;
                model.transform.localPosition = new Vector3(p.x, p.y - box.localScale.y * 0.5f, p.z);
                model.transform.localRotation = Quaternion.identity; // перед модели смотрит на −Z, спина к стене гаража
                MarkStatic(model);
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                {
                    // Без статического батчинга: модель темнеет после обыска
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                        GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~StaticEditorFlags.BatchingStatic);
                }
                box.GetComponent<MeshRenderer>().enabled = false;    // коллайдер остаётся
                AddWorkbenchSearch(box, model, loot, pickupPrefab);
                count++;
            }
            return count;
        }

        /// <summary>
        /// Обыск верстака: точка на полу перед столом, триггер — внутри стола у переднего края.
        /// Поэтому верстак не обыскать сквозь заднюю стену гаража, а лишнее (рюкзак полон) падает внутри бокса.
        /// </summary>
        private static void AddWorkbenchSearch(Transform box, GameObject model, LootTable loot, ItemPickup pickupPrefab)
        {
            const float standOff = 1.5f; // от передней кромки стола до точки
            Vector3 size = box.localScale;
            Vector3 p = box.localPosition;

            var go = new GameObject(box.name + WorkbenchSearchSuffix);
            go.transform.SetParent(box.parent, false);
            go.transform.localPosition = new Vector3(p.x, p.y, p.z - size.z * 0.5f - standOff);

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(size.x - 0.2f, size.y - 0.2f, 0.3f);
            trigger.center = new Vector3(0f, 0f, standOff + 0.25f);

            var so = new SerializedObject(go.AddComponent<LootContainer>());
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
            so.FindProperty("separateVisual").objectReferenceValue = model;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static LootTable GetWorkbenchLoot(ItemDatabase items)
        {
            const string name = "LT_Junkyard_Workbench";
            bool isNew = AssetDatabase.LoadAssetAtPath<LootTable>(LootTablesFolder + "/" + name + ".asset") == null;
            LootTable table = SaveLootTable(name, 1, 1, items, ("metal", 2, 5, 1f)); // металла — как в ящиках Свалки
            if (isNew)
            {
                table.lootChance = WorkbenchLootChance;
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssets();
            }
            return table;
        }
    }
}
