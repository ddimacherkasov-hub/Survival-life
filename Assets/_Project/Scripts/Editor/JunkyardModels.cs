using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Общие помощники для моделей Свалки, которые ставятся поверх кубиков: кубик остаётся невидимым коллайдером,
    /// модель кладётся рядом с ним. Перед модели смотрит на игровую камеру (она видит только стороны −X и −Z).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkModelSuffix = "_Model";

        /// <summary>Открывает готовую сцену Свалки, вызывает dress и сохраняет.</summary>
        private static void DressJunkyardScene(string label, System.Func<Transform, int> dress)
        {
            var scene = EditorSceneManager.OpenScene(JunkyardScenePath);
            var environment = GameObject.Find("Environment");
            if (!environment)
                throw new System.InvalidOperationException("No Environment in " + JunkyardScenePath);
            int count = dress(environment.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Свалка: " + label + " — " + count + ".");
        }

        private static Transform JunkChild(Transform environment, string path)
        {
            Transform t = environment.Find(path);
            if (!t)
                throw new System.InvalidOperationException("No " + path + " in the junkyard environment");
            return t;
        }

        /// <summary>Убирает модели прошлого вызова: детей parent с именем prefix…_Model.</summary>
        private static void ClearJunkModels(Transform parent, string prefix)
        {
            foreach (Transform old in parent.Cast<Transform>()
                         .Where(t => t.name.StartsWith(prefix) && t.name.EndsWith(JunkModelSuffix)).ToList())
                Object.DestroyImmediate(old.gameObject);
        }

        /// <summary>Ставит модель: position — в координатах parent, facing — куда смотрит её перед (в мире).</summary>
        private static GameObject PlaceJunkModel(Transform parent, string name, string prefabPath, Vector3 position, Vector3 facing)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab)
                throw new System.InvalidOperationException("Missing " + prefabPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            model.name = name + JunkModelSuffix;
            model.transform.localPosition = position;
            model.transform.rotation = Quaternion.LookRotation(facing);
            MarkStatic(model);
            return model;
        }

        /// <summary>Прячет вид кубика, коллайдер остаётся.</summary>
        private static void HideJunkBox(Transform box)
        {
            var view = box.GetComponent<MeshRenderer>();
            if (view)
                view.enabled = false;
        }
    }
}
