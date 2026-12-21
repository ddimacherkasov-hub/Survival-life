using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Перегородки между боксами автосервиса (Art/Models/Props/JunkBuild, исходники — RaidProps/JunkBuild): кирпич с обвалившейся
    /// штукатуркой, колонны, проводка, полки. Кубики Partition_1…3 (16 × 4 × 0,3 м) остаются невидимыми коллайдерами.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Partitions.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkBuildFolder = "Assets/_Project/Art/Models/Props/JunkBuild/";

        [MenuItem("Survival Life/Models/Dress Junkyard Partitions")]
        public static void DressJunkyardPartitionsInScene() => DressJunkyardScene("перегородки автосервиса", DressJunkPartitions);

        private static int DressJunkPartitions(Transform environment)
        {
            Transform garage = JunkChild(environment, "AutoService/Garage");
            ClearJunkModels(garage, "Partition_");
            for (int i = 1; i <= 3; i++)
            {
                Transform box = JunkChild(garage, "Partition_" + i);
                Vector3 p = box.localPosition;
                PlaceJunkModel(garage, box.name, JunkBuildFolder + "Partition_" + "ABC"[i - 1] + ".prefab",
                    new Vector3(p.x, 0f, p.z), Vector3.left);
                HideJunkBox(box);
            }
            return 3;
        }
    }
}
