using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стены офиса Свалки снаружи и внутри, пол, окна и дверь (Art/Models/Props/JunkOffice, исходники — RaidProps/JunkOffice).
    /// Кубики остаются невидимыми коллайдерами. Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Office.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkOfficeFolder = "Assets/_Project/Art/Models/Props/JunkOffice/";

        [MenuItem("Survival Life/Models/Dress Junkyard Office")]
        public static void DressJunkyardOfficeInScene() => DressJunkyardScene("офис", DressJunkOffice);

        private static int DressJunkOffice(Transform environment)
        {
            Transform room = JunkChild(environment, "Entrance/Office");
            ClearJunkModels(room, "Walls");
            foreach (string side in new[] { "0", "1", "2_a", "2_b", "3" })
                HideJunkBox(JunkChild(room, "Wall_" + side));
            PlaceJunkModel(room, "Walls", JunkOfficeFolder + "Office.prefab", Vector3.zero, Vector3.back);
            return 1;
        }
    }
}
