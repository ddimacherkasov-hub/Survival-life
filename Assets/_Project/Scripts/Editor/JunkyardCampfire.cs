using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кострище и убитый мародёр в лагере Свалки (Art/Models/Props/JunkOffice/Campfire, Props/JunkBody; исходники — RaidProps).
    /// Камни и брёвна лежат внутри зоны огня (1,2 м) и без коллайдеров; у тела остаётся коллайдер кубика.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Campfire / Dead Marauder.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Campfire")]
        public static void DressJunkyardCampfireInScene() => DressJunkyardScene("кострище", DressJunkCampfire);

        [MenuItem("Survival Life/Models/Dress Junkyard Dead Marauder")]
        public static void DressJunkyardBodyInScene() => DressJunkyardScene("тело мародёра", DressJunkBody);

        private static int DressJunkCampfire(Transform environment)
        {
            Transform camp = JunkChild(environment, "MarauderCamp"), fire = JunkChild(camp, "Campfire");
            ClearJunkModels(camp, "Campfire");
            PlaceJunkModel(camp, "Campfire", JunkOfficeFolder + "Campfire.prefab", fire.localPosition, Vector3.back);
            return 1;
        }

        private static int DressJunkBody(Transform environment)
        {
            Transform camp = JunkChild(environment, "MarauderCamp"), box = JunkChild(camp, "DeadMarauder");
            ClearJunkModels(camp, "DeadMarauder");
            PlaceJunkModel(camp, "DeadMarauder", "Assets/_Project/Art/Models/Props/JunkBody/DeadMarauder.prefab",
                new Vector3(box.localPosition.x, 0f, box.localPosition.z), Vector3.back);
            HideJunkBox(box);
            return 1;
        }
    }
}
