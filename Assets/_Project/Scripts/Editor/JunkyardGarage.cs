using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стены гаража автосервиса (Art/Models/Props/JunkBuild, исходники — RaidProps/JunkBuild): задняя стена четырьмя секциями
    /// по 13 м, боковые по 22 м, простенки по 3,5 м и балки с рольставнями над воротами (выше 3 м, без коллайдеров).
    /// Кубики Wall_* остаются невидимыми коллайдерами, проёмы ворот по 6 м не меняются.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Garage.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Garage")]
        public static void DressJunkyardGarageInScene() => DressJunkyardScene("стены гаража, частей", DressJunkGarage);

        private static int DressJunkGarage(Transform environment)
        {
            Transform garage = JunkChild(environment, "AutoService/Garage");
            ClearJunkModels(garage, "Wall_");
            ClearJunkModels(garage, "Gate_");
            int count = 0;
            void Put(string name, string id, Vector3 at, Vector3 facing)
            {
                PlaceJunkModel(garage, name, JunkBuildFolder + "Garage_" + id + ".prefab", new Vector3(at.x, 0f, at.z), facing);
                count++;
            }

            Transform north = JunkChild(garage, "Wall_N");
            float bay = north.localScale.x / 4f;
            HideJunkBox(north);
            foreach (string side in new[] { "W", "E" })
            {
                Transform wall = JunkChild(garage, "Wall_" + side);
                Put(wall.name, side, wall.localPosition, Vector3.left);
                HideJunkBox(wall);
            }
            for (int i = 0; i < 4; i++)
            {
                float cx = (i - 1.5f) * bay;
                Put("Wall_N_" + i, "N" + i, new Vector3(cx, 0f, north.localPosition.z), Vector3.back);
                Transform left = JunkChild(garage, "Wall_S_" + i + "_a"), right = JunkChild(garage, "Wall_S_" + i + "_b");
                Put(left.name, "PillarL", left.localPosition, Vector3.back);
                Put(right.name, "PillarR", right.localPosition, Vector3.back);
                Put("Gate_" + i, "Gate" + i, new Vector3(cx, 0f, left.localPosition.z), Vector3.back);
                HideJunkBox(left);
                HideJunkBox(right);
            }
            return count;
        }
    }
}
