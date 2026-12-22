using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кострище в лагере мародёров Свалки (Art/Models/Props/JunkOffice/Campfire, исходники — RaidProps).
    /// Камни и брёвна лежат внутри зоны огня (1,2 м) и без коллайдеров.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Campfire.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Campfire")]
        public static void DressJunkyardCampfireInScene() => DressJunkyardScene("кострище", DressJunkCampfire);

        private static int DressJunkCampfire(Transform environment)
        {
            Transform camp = JunkChild(environment, "MarauderCamp"), fire = JunkChild(camp, "Campfire");
            ClearJunkModels(camp, "Campfire");
            PlaceJunkModel(camp, "Campfire", JunkOfficeFolder + "Campfire.prefab", fire.localPosition, Vector3.back);
            return 1;
        }
    }
}
