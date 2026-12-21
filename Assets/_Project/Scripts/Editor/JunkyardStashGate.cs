using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ворота тайника Свалки (Art/Models/Props/StashGate, исходники — RaidProps/StashGate): сдвижная створка поверх кубика Door,
    /// навесной замок с цепями поверх кубика Lock, рельс с колючкой над проёмом. Створка висит снаружи стены и уезжает вдоль неё.
    /// Кубики остаются невидимыми коллайдерами, подогнанными под модель; преграда NavMeshObstacle, ключ и взрыв замка не меняются
    /// (StashGate): модель створки — ребёнок Door и едет с ним, цепи — дети Lock и исчезают вместе с замком.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Stash Gate.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string StashGateFolder = "Assets/_Project/Art/Models/Props/StashGate/";

        [MenuItem("Survival Life/Models/Dress Junkyard Stash Gate")]
        public static void DressJunkyardStashGateInScene()
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            DressJunkStashGate(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: ворота тайника.");
        }

        /// <summary>Ставит модели ворот, рельса и замка. Повторный вызов пересобирает.</summary>
        private static void DressJunkStashGate(Transform environment)
        {
            Transform district = environment.Find("Stash");
            var stash = district ? district.GetComponentInChildren<StashGate>(true) : null;
            if (!stash)
                throw new System.InvalidOperationException("No StashGate in the junkyard environment");
            Transform gate = stash.transform, door = gate.Find("Door"), lockBox = gate.Find("Lock");

            PlaceGateModel("StashGate", gate, door, door);
            PlaceGateModel("StashLock", gate, door, lockBox);
            MarkStatic(PlaceGateModel("StashGateRail", gate, door, gate));
            door.GetComponent<MeshRenderer>().enabled = false;
            lockBox.GetComponent<MeshRenderer>().enabled = false;

            // Коллайдеры по размеру модели (в метрах от середины проёма; x −0,17…−0,30 — створка, −0,34…−0,61 — замок).
            FitGateCollider(door, gate, new Vector3(-0.235f, 1.5f, 0f), new Vector3(0.13f, 3f, 4.4f));
            FitGateCollider(lockBox, gate, new Vector3(-0.47f, 1.21f, 0f), new Vector3(0.27f, 0.72f, 0.58f));
        }

        private static GameObject PlaceGateModel(string id, Transform gate, Transform door, Transform parent)
        {
            Transform old = parent.Find(id + "_Model");
            if (old)
                Object.DestroyImmediate(old.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StashGateFolder + id + ".prefab");
            if (!prefab)
                throw new System.InvalidOperationException("Missing " + StashGateFolder + id + ".prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gate);
            model.name = id + "_Model";
            model.transform.SetPositionAndRotation(gate.position, door.rotation); // начало моделей — середина проёма на земле
            model.transform.SetParent(parent, true);                              // масштаб кубика компенсируется
            return model;
        }

        private static void FitGateCollider(Transform box, Transform gate, Vector3 centre, Vector3 size)
        {
            var c = box.GetComponent<BoxCollider>();
            c.center = box.InverseTransformPoint(gate.TransformPoint(centre));
            Vector3 s = box.InverseTransformVector(gate.TransformVector(size));
            c.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }
    }
}
