using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Спрессованные кузова у пресса Свалки (Art/Models/Props/CrushedCar, исходники — RaidProps/CrushedCar).
    /// Кубы CarPress_Cubes* остаются невидимыми коллайдерами 2 × 1,2 × 2 м: модель целиком внутри них.
    /// Стопка из двух стоит на видимой с игровой камеры стороне пресса (PressStackOffset), одиночный — слева от пресса.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Crushed Cars.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string CrushedCarFolder = "Assets/_Project/Art/Models/Props/CrushedCar/";
        /// <summary>Нижний кубик стопки относительно центра пресса на земле; верхний — на 1,2 м выше и чуть сдвинут.</summary>
        internal static readonly Vector3 PressStackOffset = new Vector3(3f, 0.6f, -3.6f);
        internal static readonly Vector3 PressStackTopShift = new Vector3(0f, 1.2f, -0.2f);
        private static readonly (string box, string bale, float yaw)[] CrushedCars =
        {
            ("CarPress_Cubes", "Bale_A", 0f), ("CarPress_Cubes_2", "Bale_B", 90f), ("CarPress_Cubes_3", "Bale_C", 0f),
        };

        [MenuItem("Survival Life/Models/Dress Junkyard Crushed Cars")]
        public static void DressJunkyardCrushedCarsInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            // сцена, собранная до переноса стопки: ставим кубики туда же, куда их теперь ставит генератор
            Transform press = FindDeep(environment.transform, "CarPress");
            Transform low = FindDeep(environment.transform, "CarPress_Cubes"), high = FindDeep(environment.transform, "CarPress_Cubes_2");
            if (press && low && high)
            {
                Vector3 ground = press.localPosition - new Vector3(0f, press.localScale.y / 2f, 0f);
                low.localPosition = ground + PressStackOffset;
                high.localPosition = ground + PressStackOffset + PressStackTopShift;
            }
            int count = DressJunkCrushedCars(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            PrebakeNavMesh(JunkyardScenePath);
            Debug.Log("[Survival Life] Свалка: спрессованные кузова — " + count + ".");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }

        /// <summary>Ставит модель кузова на каждый кубик у пресса. Повторный вызов пересобирает.</summary>
        private static int DressJunkCrushedCars(Transform environment)
        {
            int count = 0;
            foreach (var (boxName, bale, yaw) in CrushedCars)
            {
                Transform box = FindDeep(environment, boxName);
                if (!box)
                    continue;
                Transform parent = box.parent;
                string modelName = boxName + "_Model";
                var old = parent.Find(modelName);
                if (old)
                    Object.DestroyImmediate(old.gameObject);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrushedCarFolder + bale + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Missing " + CrushedCarFolder + bale + ".prefab");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                model.name = modelName;
                model.transform.localPosition = box.localPosition - new Vector3(0f, box.localScale.y / 2f, 0f);
                model.transform.localRotation = box.localRotation * Quaternion.Euler(0f, yaw, 0f);
                MarkStatic(model);
                box.GetComponent<MeshRenderer>().enabled = false;   // коллайдер кубика остаётся как был
                count++;
            }
            return count;
        }
    }
}
