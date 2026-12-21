using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Въезд на арену Бугая (Art/Models/Props/JunkMach, исходники — RaidProps/JunkMach): две стойки из шин и дверей машин
    /// поверх кубиков ArenaGate_L/R и ферма с бычьим черепом над проездом (выше 3,8 м, без коллайдера).
    /// Кубики 0,5 × 3,5 × 0,8 м остаются невидимыми коллайдерами, ширина проезда не меняется.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Arena Gate.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkMachFolder = "Assets/_Project/Art/Models/Props/JunkMach/";

        [MenuItem("Survival Life/Models/Dress Junkyard Arena Gate")]
        public static void DressJunkyardArenaGateInScene() => DressJunkyardScene("въезд на арену", DressJunkArenaGate);

        private static int DressJunkArenaGate(Transform environment)
        {
            Transform arena = JunkChild(environment, "BruteArena");
            ClearJunkModels(arena, "ArenaGate_");
            Transform left = JunkChild(arena, "ArenaGate_L"), right = JunkChild(arena, "ArenaGate_R");
            foreach (Transform box in new[] { left, right })
            {
                PlaceJunkModel(arena, box.name, JunkMachFolder + (box == left ? "Arena_PostL" : "Arena_PostR") + ".prefab",
                    new Vector3(box.localPosition.x, 0f, box.localPosition.z), Vector3.back);
                HideJunkBox(box);
            }
            Vector3 middle = (left.localPosition + right.localPosition) * 0.5f;
            PlaceJunkModel(arena, "ArenaGate_Arch", JunkMachFolder + "Arena_Arch.prefab", new Vector3(middle.x, 0f, middle.z), Vector3.back);
            return 3;
        }
    }
}
