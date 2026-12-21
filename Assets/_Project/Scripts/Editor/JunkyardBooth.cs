using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Будка охраны у въезда на Свалку (Art/Models/Props/JunkOffice, исходники — RaidProps/JunkOffice).
    /// Кубики остаются невидимыми коллайдерами. Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Guard Booth.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Guard Booth")]
        public static void DressJunkyardBoothInScene() => DressJunkyardScene("будка охраны", DressJunkBooth);

        private static int DressJunkBooth(Transform environment)
        {
            Transform room = JunkChild(environment, "Entrance/GuardBooth");
            ClearJunkModels(room, "Walls");
            foreach (string side in new[] { "0", "1", "2", "3_a", "3_b" })
                HideJunkBox(JunkChild(room, "Wall_" + side));
            PlaceJunkModel(room, "Walls", JunkOfficeFolder + "Booth.prefab", Vector3.zero, Vector3.back);
            return 1;
        }
    }
}
