using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стол директора; середина столешницы пустая, там лежит ключ от тайника (Art/Models/Props/JunkOffice, исходники — RaidProps/JunkOffice).
    /// Кубики остаются невидимыми коллайдерами. Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Desk.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Desk")]
        public static void DressJunkyardDeskInScene() => DressJunkyardScene("стол", DressJunkDesk);

        private static int DressJunkDesk(Transform environment)
        {
            Transform room = JunkChild(environment, "Entrance/Office");
            Transform box = JunkChild(room, "Desk");
            ClearJunkModels(room, box.name);
            PlaceJunkModel(room, box.name, JunkOfficeFolder + "Desk.prefab", new Vector3(box.localPosition.x, 0f, box.localPosition.z), Vector3.back);
            HideJunkBox(box);
            return 1;
        }
    }
}
