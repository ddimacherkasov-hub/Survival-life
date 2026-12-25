using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Зомби в машинах лабиринта Свалки (поведение — Enemies/CarZombie.cs). Половина сидит в машинах из стен, половина —
    /// в брошенных посреди прохода: мимо них идёшь вплотную. Окно всегда с той стороны, которую видит камера.
    /// Вызывается из FillJunkMaze, меню Survival Life → Models → Setup Junkyard Maze.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const int CarZombiesInWalls = 8, CarZombiesOnRoad = 6;
        private const float CarZombieSpacing = 19f;

        // Открытое переднее окно в координатах модели машины (капот — +Z)
        private static readonly Vector3 SedanWindow = new Vector3(0.88f, 1.1f, 0.27f);

        private static int AddCarZombies(Transform carsRoot, List<Transform> alarms, List<Vector3> busy)
        {
            var rng = new System.Random(2512);
            var taken = new List<Vector3>();
            Physics.SyncTransforms();

            bool Free(Vector3 p, float fromBusy) => busy.All(q => (q - p).sqrMagnitude > fromBusy * fromBusy) &&
                taken.All(q => (q - p).sqrMagnitude > CarZombieSpacing * CarZombieSpacing) &&
                alarms.All(a => (a.position - p).sqrMagnitude > 64f);

            // Посреди прохода: на пути через лабиринт, капотом вдоль него
            Vector2[] route = JunkMazeRoute();
            var spots = new List<(Vector3 at, bool alongX)>();
            for (int i = 1; i < route.Length - 1; i++)
            {
                Vector2 p = route[i], along = route[i + 1] - route[i - 1];
                if (p.y < MazeSouthZ + 12f || p.y > MazeZ(MazeRows) - 6f) continue;
                bool alongX = Mathf.Abs(along.x) > Mathf.Abs(along.y);
                spots.Add((new Vector3(p.x, 0f, p.y) + (alongX ? Vector3.forward : Vector3.right) * 0.5f, alongX));
            }
            int onRoad = 0;
            foreach (var (at, alongX) in spots.OrderBy(_ => rng.Next()))
            {
                if (onRoad >= CarZombiesOnRoad) break;
                if (!Free(at, 6.5f) || Physics.CheckBox(at + Vector3.up, alongX ? new Vector3(2.6f, 0.4f, 2.6f) : new Vector3(2.6f, 0.4f, 2.6f))) continue;
                CreateJunkyardCar(carsRoot, at, (alongX ? 0f : 90f) + rng.Next(-13, 14), false, 900 + onRoad++);
                SeatCarZombie(carsRoot.GetChild(carsRoot.childCount - 1), rng);
                taken.Add(at);
            }

            // В стенах
            int inWalls = 0;
            foreach (Transform car in carsRoot.Cast<Transform>().OrderBy(_ => rng.Next()).ToList())
            {
                if (inWalls >= CarZombiesInWalls) break;
                if (alarms.Contains(car) || car.GetComponent<CarZombie>() || car.GetComponent<BoxCollider>().size.y > 2f ||
                    car.position.z < MazeSouthZ + 8f || !Free(car.position, 9f)) continue;
                Vector3 side = CameraSide(car.GetChild(0));
                Vector3 spot = car.position + side * 2.5f;
                if (Physics.CheckBox(spot + Vector3.up, new Vector3(1.3f, 0.4f, 1.3f), car.rotation)) continue;
                SeatCarZombie(car, rng);
                taken.Add(car.position);
                inWalls++;
            }
            return onRoad + inWalls;
        }

        /// <summary>Бок машины, который видит игровая камера (она смотрит со стороны −X и −Z).</summary>
        private static Vector3 CameraSide(Transform model) =>
            Vector3.Dot(model.right, new Vector3(-1f, 0f, -1f)) > 0f ? model.right : -model.right;

        private static void SeatCarZombie(Transform car, System.Random rng)
        {
            Transform model = car.GetChild(0);
            Vector3 side = CameraSide(model), window = SedanWindow;
            if (Vector3.Dot(side, model.right) < 0f) window.x = -window.x;
            string prefab = rng.Next(4) == 0 ? "Runner" : "Walker";
            car.gameObject.AddComponent<CarZombie>().SetupInEditor(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_Zombie_" + prefab + ".prefab").GetComponent<ZombieAI>(),
                car.InverseTransformPoint(model.TransformPoint(window)), car.InverseTransformDirection(side), car.InverseTransformDirection(model.forward));
        }
    }
}
