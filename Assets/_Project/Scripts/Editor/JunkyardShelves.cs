using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стеллаж с папками и коробками в офисе, лицом в комнату (Art/Models/Props/JunkOffice, исходники — RaidProps/JunkOffice).
    /// Кубики остаются невидимыми коллайдерами. Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Shelves.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Shelves")]
        public static void DressJunkyardShelvesInScene() => DressJunkyardScene("стеллаж", DressJunkShelves);

        private static int DressJunkShelves(Transform environment)
        {
            Transform room = JunkChild(environment, "Entrance/Office");
            Transform box = JunkChild(room, "Shelves");
            ClearJunkModels(room, box.name);
            PlaceJunkModel(room, box.name, JunkOfficeFolder + "Shelves.prefab", new Vector3(box.localPosition.x, 0f, box.localPosition.z), Vector3.left);
            HideJunkBox(box);
            return 1;
        }
    }
}
