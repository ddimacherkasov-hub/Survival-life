using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Техника Свалки (Art/Models/Props/JunkMach, исходники — RaidProps/JunkMach): магнитный кран, пресс для машин, насос и труба
    /// масляного болота, кучи металлолома на плите крана. Кубики (у трубы — капсула) остаются невидимыми коллайдерами.
    /// Стрела крана и магнит висят выше 3,5 м и коллайдеров не имеют, как и прежняя стрела.
    /// Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Machines.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Machines")]
        public static void DressJunkyardMachinesInScene() => DressJunkyardScene("техника", DressJunkMachines);

        private static int DressJunkMachines(Transform environment)
        {
            Transform maze = JunkChild(environment, "CarMaze"), swamp = JunkChild(environment, "OilSwamp");
            ClearJunkModels(maze, "Crane_");
            ClearJunkModels(maze, "Scrap_");
            ClearJunkModels(maze, "CarPress" + JunkModelSuffix); // не трогаем CarPress_Cubes*: это спрессованные кузова
            ClearJunkModels(swamp, "Pump");
            ClearJunkModels(swamp, "Pipe_");

            Vector3 crane = Machine(maze, "Crane_Base", "Crane");
            HideJunkBox(JunkChild(maze, "Crane_Tower"));
            HideJunkBox(JunkChild(maze, "Crane_Arm"));
            // Кучи лежат на плите крана 5 × 5 м, где и так не пройти
            var heaps = new[] { new Vector3(-1.75f, 0.5f, 1.7f), new Vector3(1.8f, 0.5f, -1.8f), new Vector3(1.8f, 0.5f, 1.6f) };
            for (int i = 0; i < heaps.Length; i++)
            {
                GameObject heap = PlaceJunkModel(maze, "Scrap_" + (i + 1), JunkMachFolder + "Scrap_" + "ABC"[i] + ".prefab",
                    crane + heaps[i], Vector3.back);
                heap.transform.localScale = Vector3.one * 0.68f;
            }
            Machine(maze, "CarPress", "Press");
            Machine(swamp, "Pump", "Pump");
            Machine(swamp, "Pipe_1", "Pipe");
            return 4 + heaps.Length;

            Vector3 Machine(Transform district, string box, string id)
            {
                Transform cube = JunkChild(district, box);
                var at = new Vector3(cube.localPosition.x, 0f, cube.localPosition.z);
                PlaceJunkModel(district, box, JunkMachFolder + id + ".prefab", at, Vector3.back);
                HideJunkBox(cube);
                return at;
            }
        }
    }
}
