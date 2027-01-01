using System.Linq;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Завод, конец «Ночной смены»: грузовик роты в гараже, его дорога, заслон на повороте и главные ворота, которые открываются
    /// (<see cref="WorksConvoy"/>). Дорогу от россыпи бережёт <see cref="ConvoyRoads"/>: поменял её — поменяй и точки <see cref="ConvoyRoute"/>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float ConvoyLane = -200.4f, ConvoyBay = 97f;
        private static readonly Vector3[] ConvoyRoute =
        {
            new Vector3(ConvoyBay, 0f, -224f), new Vector3(ConvoyBay, 0f, ConvoyLane), new Vector3(0f, 0f, ConvoyLane), new Vector3(0f, 0f, -276f),
        };

        /// <summary>Место в гараже, выезд, дорога вдоль забора и место, куда отъезжают щиты заслона.</summary>
        private static readonly Rect[] ConvoyRoads =
        {
            Rect.MinMaxRect(ConvoyBay - 3f, -229f, ConvoyBay + 3f, -196.9f), Rect.MinMaxRect(-6f, -203.5f, ConvoyBay + 3f, -196.9f), Rect.MinMaxRect(9.8f, -208f, 17f, -203f),
        };

        private static void IndConvoy(WorksSite s)
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(CompanyTruckMenu.TruckPath) || !AssetDatabase.LoadAssetAtPath<GameObject>(CompanyTruckMenu.GatePath))
                CompanyTruckMenu.Build();
            var root = new GameObject("NightShiftConvoy").transform; // не в Environment: оттуда карта берёт названия мест

            var gate = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CompanyTruckMenu.GatePath), root);
            gate.transform.SetPositionAndRotation(new Vector3(0f, 0f, -IndHalfLength), Quaternion.LookRotation(Vector3.back));
            var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CompanyTruckMenu.TruckPath), root);
            var truck = car.GetComponent<WorksTruck>();
            truck.SetupRouteInEditor(ConvoyRoute);
            PrefabUtility.RecordPrefabInstancePropertyModifications(truck);
            PrefabUtility.RecordPrefabInstancePropertyModifications(car.transform);

            HoldSpot Spot(string name, Transform parent, Vector3 at, float time, float near, float far, float loud, bool again, float bar)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = at;
                return go.AddComponent<HoldSpot>().SetupInEditor(time, near, far, loud, again, bar);
            }
            var cab = new Vector3(0f, 0f, 2.2f); // подойти можно с любой стороны кабины
            HoldSpot start = Spot("EngineStart", car.transform, cab, 4f, 3.4f, 4.6f, 24f, false, 4f), restart = Spot("EngineRestart", car.transform, cab, 3f, 3.4f, 4.6f, 24f, true, 4f);
            HoldSpot wall = Spot("Barricade", root, new Vector3(15.8f, 0f, ConvoyLane), 6f, 2.6f, 3.8f, 28f, false, 3f);
            HoldSpot lockSpot = Spot("GateLock", root, new Vector3(3f, 0f, -IndHalfLength + 1.7f), 4f, 2f, 3.2f, 20f, false, 3.4f);

            var shields = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var shield = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + Wk + "Barricade.prefab"), wall.transform);
                shield.transform.SetPositionAndRotation(new Vector3(13.4f, 0f, ConvoyLane + (i == 0 ? 1.85f : -1.85f)), Quaternion.LookRotation(Vector3.right));
                var solid = shield.AddComponent<BoxCollider>();
                solid.center = new Vector3(0f, 0.9f, -0.2f);
                solid.size = new Vector3(3.6f, 1.8f, 0.9f);
                var hole = shield.AddComponent<NavMeshObstacle>();
                hole.center = solid.center;
                hole.size = solid.size;
                hole.carving = true;
                shields[i] = shield.transform;
            }
            root.gameObject.AddComponent<WorksConvoy>().SetupInEditor(truck, gate.GetComponent<WorksGate>(), new[] { start, restart, wall, lockSpot }, shields,
                new[] { new Vector3(15.2f, 0f, -205.6f), new Vector3(11.6f, 0f, -205.6f) }, new Vector3(24f, 0f, ConvoyLane), new Vector3(0f, 0f, -IndHalfLength + 8.6f));
        }
    }
}
