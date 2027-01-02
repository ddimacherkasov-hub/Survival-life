using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace SurvivalLife.EditorTools
{
    /// <summary>«Ночная смена»: место грузчика на востоке лагеря роты, аккумулятор на подстанции и капот грузовика в гараже.</summary>
    public static partial class NightShiftMenu
    {
        private const float KegSize = 0.6f;
        [NoAutoStaticsCleanup] private static readonly Vector3 Stack = new Vector3(88f, 0f, 137.6f), Pile = new Vector3(87f, 0f, 125.4f);

        private static void BuildCamp(Transform root, NightShift shift)
        {
            // Штабель поперёк: из-за него охрана не видит, кто стоит с севера
            Transform yard = Child(root, "Yard", Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                bool top = i >= 3;
                Prop(yard, i % 2 == 0 ? "MeatPlant/Pallets_A" : "MeatPlant/Pallets_B", Stack + new Vector3((i % 3 - 1) * 2.25f + (top ? 0.12f : 0f), top ? 1.16f : 0f, 0f), top ? 184f + i : 180f);
            }
            var wall = new GameObject("StackWall");
            wall.transform.SetParent(yard, false);
            wall.transform.position = Stack;
            var solid = wall.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 1.2f, 0f);
            solid.size = new Vector3(6.8f, 2.4f, 1.8f);
            var hole = wall.AddComponent<NavMeshObstacle>();
            hole.center = solid.center;
            hole.size = solid.size;
            hole.carving = true;
            foreach (var (x, z) in new[] { (-2.9f, 1.5f), (-2.35f, 1.75f), (-1.8f, 1.45f), (-1.2f, 1.7f) })
            {
                Prop(yard, "Hospital/FuelDrum", Stack + new Vector3(x, 0f, z), x * 90f, KegSize);
            }
            var pile = new GameObject[6];
            for (int i = 0; i < pile.Length; i++)
            {
                pile[i] = Prop(yard, "Hospital/FuelDrum", Pile + new Vector3((i % 3 - 1) * 0.56f, 0f, i < 3 ? 0f : 0.54f), i * 50f, KegSize);
            }
            Transform keg = Child(yard, "Keg", Stack); // точка — середина бочонка
            Prop(keg, "Hospital/FuelDrum", Stack + Vector3.down * (0.565f * KegSize), 0f, KegSize);

            HoldSpot call = Child(root, "DriverCall", Stack).gameObject.AddComponent<HoldSpot>().SetupInEditor(1.6f, 2f, 3.2f, 0f, false, 2.5f, "ui.raid.ethan_call");
            var ropes = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            GameObject bang = Object.Instantiate(ropes.transform.Find("Bang").gameObject, root);
            bang.name = "Sign";
            bang.transform.localPosition = Vector3.down * 20f; // образец: копия встаёт над водителем
            bang.GetComponent<Renderer>().sharedMaterial = PrototypeSceneBuilder.GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));

            RaiderAI Guard(string id) => AssetDatabase.LoadAssetAtPath<RaiderAI>("Assets/_Project/Prefabs/P_Raider_" + id + ".prefab");
            // Стрелок близко к штабелю: его тень накрывает весь подход с севера
            Vector3 gunner = new Vector3(85.2f, 0f, 130.8f), brute = new Vector3(91.2f, 0f, 124.6f);
            shift.SetupDriverInEditor(yard.gameObject, new[] { new Vector3(88.6f, 0f, 140.4f), new Vector3(92.7f, 0f, 139.6f), new Vector3(92.7f, 0f, 134.6f), new Vector3(87.2f, 0f, 127f) }, call, keg, pile,
                new[]
                {
                    new NightShift.Sentry { prefab = Guard("CompanyShooter"), post = gunner, idle = brute },
                    new NightShift.Sentry { prefab = Guard("CompanyBrawler"), post = brute, idle = gunner + Vector3.back * 4f },
                }, bang, new NightShift.Worker { look = "Nick", at = new Vector3(-2f, 0f, -2.7f), yaw = 195f });
        }

        private static void BuildBattery(Transform root, NightShift shift)
        {
            Transform place = Child(root, "BatteryPlace", Vector3.zero);
            Material wood = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftBoard", new Color(0.50f, 0.34f, 0.20f)), frame = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftFrame", new Color(0.27f, 0.18f, 0.11f)),
                dark = Carried("ShiftLid", new Color(0.15f, 0.16f, 0.19f)), steel = Carried("ShiftGrip", new Color(0.62f, 0.63f, 0.60f)),
                red = Carried("ShiftPole", new Color(0.86f, 0.24f, 0.16f)), body = Carried("ShiftCase", new Color(0.18f, 0.31f, 0.37f)),
                yellow = Carried("ShiftPlate", new Color(0.95f, 0.72f, 0.16f));
            var at = new Vector3(131.4f, 0f, -167.5f);
            Transform stand = Child(place, "Stand", at);
            Box(stand, "Top", new Vector3(0f, 0.47f, 0f), new Vector3(0.95f, 0.07f, 0.62f), wood);
            foreach (float x in new[] { -0.4f, 0.4f })
            {
                Box(stand, "Side", new Vector3(x, 0.22f, 0f), new Vector3(0.07f, 0.44f, 0.56f), frame);
            }
            var solid = stand.gameObject.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.4f, 0f);
            solid.size = new Vector3(0.95f, 0.8f, 0.62f);
            var hole = stand.gameObject.AddComponent<NavMeshObstacle>();
            hole.center = solid.center;
            hole.size = solid.size;
            hole.carving = true;

            const float middle = 0.3f, handles = 0.33f;
            Transform battery = Child(place, "Battery", at);
            HoldSpot pick = battery.gameObject.AddComponent<HoldSpot>().SetupInEditor(1.4f, 1.8f, 2.6f, 0f, true, 1.9f);
            Transform view = Child(battery, "View", at + Vector3.up * (0.5f + middle));
            Box(view, "Case", new Vector3(0f, -0.13f, 0f), new Vector3(0.56f, 0.34f, 0.36f), body);
            Box(view, "Lid", new Vector3(0f, 0.065f, 0f), new Vector3(0.59f, 0.06f, 0.39f), dark);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(view, "Pole", new Vector3(side * 0.18f, 0.12f, 0.08f), new Vector3(0.08f, 0.07f, 0.08f), side > 0f ? red : steel);
                Box(view, "Handle", new Vector3(side * handles, 0f, 0f), new Vector3(0.04f, 0.04f, 0.24f), steel);
                foreach (float end in new[] { -0.1f, 0.1f })
                {
                    Box(view, "Hinge", new Vector3(side * (handles - 0.03f), 0f, end), new Vector3(0.06f, 0.04f, 0.03f), steel);
                }
                // Молния на передней и задней стенке
                Transform plate = Child(view, "Plate", view.position);
                plate.localRotation = Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f);
                Box(plate, "Yellow", new Vector3(0f, -0.13f, -0.181f), new Vector3(0.3f, 0.2f, 0.012f), yellow);
                Box(plate, "BoltUp", new Vector3(0.015f, -0.095f, -0.19f), new Vector3(0.035f, 0.1f, 0.01f), dark).localRotation = Quaternion.Euler(0f, 0f, -28f);
                Box(plate, "BoltDown", new Vector3(-0.015f, -0.165f, -0.19f), new Vector3(0.035f, 0.1f, 0.01f), dark).localRotation = Quaternion.Euler(0f, 0f, -28f);
                Box(plate, "BoltMiddle", new Vector3(0f, -0.13f, -0.19f), new Vector3(0.09f, 0.025f, 0.01f), dark);
            }
            var load = battery.gameObject.AddComponent<HeavyLoad>();
            load.SetupInEditor(pick, view, handles, middle);
            HoldSpot hood = Child(place, "Hood", new Vector3(97f, 0f, -216.9f)).gameObject.AddComponent<HoldSpot>().SetupInEditor(3.5f, 2.2f, 3.4f, 14f, false, 2.9f, "ui.raid.battery_plug");
            shift.SetupBatteryInEditor(place.gameObject, load, hood);
        }

        /// <summary>Материал вещи, которую герой носит перед собой: рисуется после самого героя и его перчаток (2501), иначе силуэт «герой за препятствием» красит её синим.</summary>
        private static Material Carried(string name, Color color)
        {
            Material material = PrototypeSceneBuilder.GetOrCreateMaterial(name, color);
            material.renderQueue = 2502;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Prop(Transform root, string name, Vector3 at, float yaw, float size = 1f)
        {
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Props + name + ".prefab"), root);
            prop.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            prop.transform.localScale *= size;
            return prop;
        }
    }
}
