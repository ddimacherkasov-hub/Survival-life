using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Луна-парка (Raid_AmusementPark): модели ограды, киосков, колеса, карусели, автодрома, автоматов, дома страха, пруда, тира, горок, шатра и радиорубки
    /// поверх кубиков. Кубики остаются невидимыми коллайдерами. Модели лежат в Environment/ParkModels, а у того, что движется или ломается
    /// (лошадки, машинки, вагонетка, рубильники, громкоговорители, манекены, створка приза), — внутри самого объекта. Чего раньше не было — с коллайдерами в ParkSupports.
    /// Помощники (Oil, OilWall, OilWalls...) — из OilDepotModels.cs. Исходники — RaidProps/Park. Генератор вызывает это сам;
    /// для готовой сцены — меню Survival Life → Models → Dress Amusement Park.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string Pk = "Park/", ParkFolder = PropsFolder + Pk;

        [MenuItem("Survival Life/Models/Dress Amusement Park")]
        public static void DressAmusementParkInScene()
        {
            var scene = EditorSceneManager.OpenScene(ParkScenePath);
            Transform environment = GameObject.Find("Environment").transform, pond = JunkChild(environment, "Pond");
            if (!pond.Find("WaterBlocks")) // сцена старше генератора: по воде ещё ходили, а северный мостик упирался в бортик
            {
                Transform water = JunkChild(pond, "Water"), rim = JunkChild(pond, "PondRim");
                Material waterMat = water.GetComponent<Renderer>().sharedMaterial, rimMat = rim.GetChild(0).GetComponent<Renderer>().sharedMaterial;
                Object.DestroyImmediate(water.gameObject);
                Object.DestroyImmediate(rim.gameObject);
                BuildPondWater(pond, waterMat, rimMat);
            }
            int count = DressAmusementPark(environment);
            DressParkStages(GameObject.Find("Stages").transform); // в генераторе то же делает BuildBossRingmaster
            PrebakeNavMesh(ParkScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Луна-парк: моделей " + count + ".");
        }

        private static int DressAmusementPark(Transform environment)
        {
            foreach (string old in new[] { "ParkModels", "ParkSupports", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("ParkModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("ParkSupports").transform;
            supports.SetParent(environment, false);

            DressParkFences(environment, root);
            DressParkEntrance(environment, root, supports);
            DressParkAlley(environment, root, supports);
            DressParkWheel(environment, root, supports);
            DressParkCarousel(environment, root);
            DressParkBumper(environment, root, supports);
            DressParkArcade(environment, root);
            DressParkFear(environment, root, supports);
            DressParkPond(environment, root);
            DressParkGallery(environment, root);
            DressParkCoaster(environment, root, supports);
            DressParkTent(environment, root, supports);
            DressParkRadio(environment, root, supports);
            foreach (Loudspeaker speaker in environment.GetComponentsInChildren<Loudspeaker>(true))
                DressParkSpeaker(root, speaker);
            DressParkExtras(root, supports);
            DressJunkStashCrates(environment);
            DressParkGround(environment, root); // земля, полы, вода, наклейки (AmusementParkGround.cs)
            DressParkLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        private static string[] ParkKinds(params string[] ids) => ids.Select(id => Pk + id).ToArray();

        private static GameObject ParkModel(Transform root, string id, float x, float y, float z, Vector3 facing, Vector3? scale = null)
            => Oil(root, Pk + id, new Vector3(x, y, z), facing, scale);

        /// <summary>
        /// Плоское, по чему ходят, рисуем как пол — до меток опасных зон: обычные модели рисуются позже (очередь 2501) и закрасили бы их.
        /// Чтобы пол не обводил контур, убираем его из карты нормалей. Верх такой модели должен быть ниже 3 см.
        /// </summary>
        private static void ParkFlat(GameObject model, string atlas)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(ParkFolder + "M_" + atlas + ".mat");
            string path = ParkFolder + "M_" + atlas + "_Floor.mat";
            var floor = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!floor)
                AssetDatabase.CreateAsset(floor = new Material(source), path);
            floor.CopyPropertiesFromMaterial(source);
            floor.renderQueue = 2002;
            floor.SetShaderPassEnabled("DepthNormals", false);
            floor.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(floor);
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterial = floor;
        }

        private static void DressParkFences(Transform environment, Transform root)
        {
            string[] slabs = ParkKinds("Fence_A", "Fence_D", "Fence_B", "Fence_C", "Fence_A", "Fence_B", "Fence_D");
            foreach (string side in new[] { "Fence_East", "Fence_West", "Fence_North" })
                OilWall(root, JunkChild(environment, side), slabs, 4f, 2.5f, 0.5f);
            // Юг: посередине закрытые ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.6f);
            const float gate = 4.1f;
            const int sections = 25;
            float step = (ParkHalfWidth + 0.5f - gate) / sections;
            for (int i = 0; i < sections; i++)
                foreach (float side in new[] { -1f, 1f })
                    Oil(root, slabs[(i * 3 + (side > 0f ? 2 : 0)) % slabs.Length], new Vector3(side * (gate + step * (i + 0.5f)), 0f, south.position.z), Vector3.back, new Vector3(step / 4f, 1f, 1f));
            ParkModel(root, "MainGate", 0f, 0f, south.position.z, Vector3.back);

            Transform dividers = JunkChild(environment, "Dividers");
            var posts = new List<Vector3>();
            foreach (string line in new[] { "Divider_Wheel", "Divider_Fear", "Divider_Coaster", "Divider_Tent" })
                OilWalls(root, dividers, line, ParkKinds("Div_A", "Div_B", "Div_C", "Div_A", "Div_B"), 4f, 2f, 0.6f, Pk + "Div_P", 0.4f, posts);
        }

        private static void DressParkEntrance(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "ParkEntrance");
            HospCars(root, d);
            OilWalls(root, d, "ParkFence", ParkKinds("Pf_A", "Pf_A", "Pf_B", "Pf_A"), 4f, 2f, 0.62f, Pk + "Div_P", 0.4f, new List<Vector3> { new Vector3(-5f, 0f, ParkFenceZ), new Vector3(5f, 0f, ParkFenceZ) });
            foreach (string side in new[] { "Gate_L", "Gate_R" })
                OilSwap(root, JunkChild(d, side), Pk + "GateTower", Vector3.back);
            OilSwap(root, JunkChild(d, "Gate_Arch"), Pk + "GateArch", Vector3.back);
            OilSwap(root, JunkChild(d, "TicketBooth_L/Body"), Pk + "Booth_A", Vector3.back);
            OilSwap(root, JunkChild(d, "TicketBooth_R/Body"), Pk + "Booth_B", Vector3.back);
            OilHide(JunkChild(d, "TicketBooth_L"));
            OilHide(JunkChild(d, "TicketBooth_R"));
            for (int i = 0; i < 4; i++)
                OilSwap(root, JunkChild(d, "Turnstile_" + i), Pk + "Turnstile", Vector3.back);
        }

        private static void DressParkAlley(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Alley");
            HideJunkBox(JunkChild(environment, "MainAlley"));
            for (int k = 1; k <= 10; k++)
            {
                Transform kiosk = JunkChild(d, "Kiosk_" + k);
                OilHide(kiosk);
                // Западный ряд смотрит на юг, восточный — на аллею: камера видит только эти стороны
                ParkModel(root, new[] { "KioskIce", "KioskCorn", "KioskToy" }[k % 3], kiosk.position.x, 0f, kiosk.position.z, k % 2 == 0 ? Vector3.left : Vector3.back);
            }
            Transform swings = JunkChild(d, "SwingBoats");
            Vector3 c = swings.position;
            for (int i = 0; i < 4; i++)
            {
                Transform frame = JunkChild(swings, "Frame_" + i), boat = JunkChild(swings, "Boat_" + i);
                OilSwap(root, frame, Pk + "SwingFrame", Vector3.back);
                FitMeatBox(frame, 0.5f, 0f, 4.2f);
                if (i < 3)
                    ParkModel(root, "SwingBeam", c.x - 6f + 6f * i, 0f, c.z, Vector3.back);
                OilHide(boat);
                // Последняя лодка сорвалась и лежит за качелями
                Oil(root, Pk + (i == 3 ? "SwingBoat_C" : i == 1 ? "SwingBoat_B" : "SwingBoat_A"), new Vector3(boat.position.x, i == 3 ? -0.40f : 0f, boat.position.z), Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(i == 3 ? 4f : 0f, 0f, i == 3 ? 9f : 0f));
            }
            for (int i = 0; i < 5; i++)
                OilSwap(root, JunkChild(d, "FoodCart_" + i), Pk + (i % 2 == 0 ? "CartHot" : "CartCandy"), Vector3.back);
        }

        private static void DressParkWheel(Transform environment, Transform root, Transform supports)
        {
            Transform wheel = JunkChild(environment, "WheelSide/FerrisWheel");
            OilHide(wheel);
            const float hub = 22.4f, radius = 19.2f;
            Vector3 c = wheel.position, axle = c + Vector3.up * hub;
            Quaternion front = Quaternion.LookRotation(Vector3.back);
            for (int i = 0; i < 8; i++)
            {
                Quaternion turn = Quaternion.AngleAxis(i * 45f, Vector3.forward);
                Oil(root, Pk + "WheelSeg", axle, turn * front);
                Oil(root, Pk + (i % 2 == 0 ? "WheelCab_A" : "WheelCab_B"), axle + turn * Vector3.up * radius, front);
            }
            Oil(root, Pk + "WheelHub", axle, front);
            Oil(root, Pk + "WheelLegs", c, front);
            Oil(root, Pk + "WheelBase", c, front);
            HospSupport(supports, c + new Vector3(0f, 0.4f, -3.8f), new Vector3(3.4f, 0.8f, 1.2f)); // ступени
        }

        /// <summary>Рубильник: в рейде наклоняется только рукоять (раньше падала вся стойка). Герой находит его на том же месте.</summary>
        private static void DressParkLever(Transform root, ParkRide ride, Transform lever)
        {
            OilHide(lever);
            OilSwap(root, JunkChild(lever, "Box"), Pk + "LeverBox", Vector3.back);
            Transform pivot = lever.Find("Pivot");
            if (!pivot)
            {
                pivot = new GameObject("Pivot").transform;
                pivot.SetParent(lever, false);
            }
            pivot.localPosition = new Vector3(0f, 1.2f, 0f);
            OilInside(pivot, Pk + "LeverHandle", lever.position + Vector3.up * 1.6f, Quaternion.LookRotation(Vector3.back), false);
            var so = new SerializedObject(ride);
            so.FindProperty("lever").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DressParkCarousel(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "WheelSide"), carousel = JunkChild(d, "Carousel"), pole = JunkChild(carousel, "CenterPole");
            Quaternion front = Quaternion.LookRotation(Vector3.back);
            Vector3 c = carousel.position;
            // Крыша, столб и бортик крутятся вместе с каруселью
            OilInside(carousel, Pk + "CarRoof", c, front, false);
            foreach (string id in new[] { "CarPole", "CarRim" })
            {
                GameObject part = Oil(null, Pk + id, c, front);
                part.transform.SetParent(carousel, true);
                foreach (Transform t in part.GetComponentsInChildren<Transform>(true))
                    t.gameObject.isStatic = false;
            }
            pole.gameObject.isStatic = false;
            for (int i = 0; i < 8; i++)
            {
                Transform horse = JunkChild(carousel, "Horse_" + i);
                OilInside(horse, Pk + new[] { "Horse_A", "Horse_B", "Horse_C" }[i % 3], new Vector3(horse.position.x, 0f, horse.position.z), horse.rotation, false);
            }
            DressParkLever(root, carousel.GetComponent<ParkRide>(), JunkChild(d, "RideLever"));
        }

        private static void DressParkBumper(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "RidesSide"), arena = JunkChild(d, "BumperCars");
            Vector3 c = arena.position;
            foreach (Transform old in arena.Cast<Transform>().Where(t => t.name.StartsWith("Roof")).ToList())
                Object.DestroyImmediate(old.gameObject); // крыша из старой версии сцены закрывала героя
            foreach (Transform wall in MeatBoxes(arena, "Rim_"))
                OilWall(root, wall, ParkKinds("BumpRim_A", "BumpRim_B", "BumpRim_C"), 4f, 1f, 0.72f);
            for (int i = 0; i < 10; i++)
            {
                Transform car = JunkChild(arena, "BumperCar_" + i);
                OilInside(car, Pk + "BumpCar_" + "ABC"[i % 3], new Vector3(car.position.x, 0f, car.position.z), car.rotation, false);
            }
            // Крыши нет, остался каркас сзади: фермы с лампами по северной и восточной стороне
            const float hx = 16f, hz = 12f, span = 32f / 3f;
            void Post(float x, float z)
            {
                ParkModel(root, "BumpPost", c.x + x, 0f, c.z + z, Vector3.back);
                HospSupport(supports, c + new Vector3(x, 2.5f, z), new Vector3(0.5f, 5f, 0.5f));
            }
            for (int i = 0; i < 4; i++)
                Post(-hx + span * i, hz);
            for (int i = 0; i < 3; i++)
            {
                ParkModel(root, "BumpTruss", c.x - hx + span * (i + 0.5f), 0f, c.z + hz, Vector3.back, new Vector3(span / 8f, 1f, 1f));
                ParkModel(root, "BumpTruss", c.x + hx, 0f, c.z - hz + 8f * (i + 0.5f), Vector3.left);
                Post(hx, -hz + 8f * i);
            }
            Post(-hx, -hz);
            DressParkLever(root, arena.GetComponent<ParkRide>(), JunkChild(d, "RideLever"));
        }

        private static void DressParkArcade(Transform environment, Transform root)
        {
            Transform room = JunkChild(environment, "RidesSide/Arcade");
            Vector3 c = room.position;
            string[] outside = ParkKinds("ArcE_A", "ArcE_B", "ArcE_C"), inside = ParkKinds("ArcI_A", "ArcI_B", "ArcI_C");
            var posts = new List<Vector3>();
            foreach (Transform wall in MeatBoxes(room, "Wall_"))
                OilWalls(root, room, wall.name, wall.position.z < c.z - 5f || wall.position.x < c.x - 14f ? outside : inside, 4f, 3.5f, 0.5f, Pk + "ArcPost", 0.32f, posts);
            ParkModel(root, "ArcBeam", c.x, 0f, c.z - 9f, Vector3.back);
            string[] machines = { "ArcCab_A", "ArcClaw", "ArcSlot", "ArcCab_B", "ArcPin", "ArcCab_A" };
            for (int i = 0; i < 6; i++)
                foreach (var (name, shift) in new[] { ("Machine_", 0), ("MachineB_", 3) })
                {
                    Transform box = JunkChild(room, name + i);
                    string id = machines[(i + shift) % 6];
                    OilSwap(root, box, Pk + id, Vector3.back);
                    FitMeatBox(box, id == "ArcClaw" ? 1.3f : 1f, 0f, 1.1f);
                }
        }

        private static void DressParkFear(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "FearHouse");
            HideJunkBox(JunkChild(d, "DarkFloor"));
            string[] outside = ParkKinds("FearE_A", "FearE_B", "FearE_C"), inside = ParkKinds("FearI_A", "FearI_B", "FearI_C"), maze = ParkKinds("FearM_A", "FearM_B", "FearM_C");
            var posts = new List<Vector3> { new Vector3(-41.5f, 0f, -6f), new Vector3(-38.5f, 0f, -6f) }; // у входа вместо столбов щёки клоуна
            foreach (string side in new[] { "Fear_S", "Fear_W" })
                OilWalls(root, d, side, outside, 4f, 3.8f, 0.64f, Pk + "FearPost", 0.38f, posts);
            foreach (string side in new[] { "Fear_N", "Fear_E" })
                OilWalls(root, d, side, inside, 4f, 3.8f, 0.64f, Pk + "FearPost", 0.38f, posts);
            foreach (string side in new[] { "Maze_", "MazeCol_" })
                OilWalls(root, d, side, maze, 4f, 3.8f, 0.6f, Pk + "FearPost", 0.38f, posts);
            // Вход — пасть огромного клоуна
            ParkModel(root, "FearGate", -40f, 0f, -6.62f, Vector3.back);
            foreach (float s in new[] { -1f, 1f })
                HospSupport(supports, new Vector3(-40f + s * 2.45f, 1.6f, -6.9f), new Vector3(1.8f, 3.2f, 1.2f));
            void Door(float x, float z, Vector3 facing, float width = 3f) => ParkModel(root, "FearDoor", x, 0f, z, facing, new Vector3(width / 3f, 1f, 1f));
            Door(-92f, 60f, Vector3.back);
            Door(-32f, 30f, Vector3.left);
            for (int i = 0; i < 4; i++)
            {
                Door(-66f, 6f + 12f * i, Vector3.back);
                Door(i % 2 == 0 ? -38f : -94f, 6f + 12f * i, Vector3.back, 3.5f);
            }
            foreach (var (x, z, yaw) in new[] { (-97.6f, 1.6f, 180f), (-34.6f, 12f, 200f), (-97.4f, 38f, 170f), (-34.4f, 54f, 190f), (-72f, 57.6f, 90f) })
            {
                Oil(root, Pk + "Coffin", new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                HospSupport(supports, new Vector3(x, 0.45f, z), new Vector3(1f, 0.9f, 2.2f), yaw);
            }
            foreach (Transform mannequin in d)
                if (mannequin.name.StartsWith("Mannequin_") && !mannequin.name.EndsWith(JunkModelSuffix))
                    OilInside(JunkChild(mannequin, "Clown"), Pk + (StableHash(mannequin.name) % 2 == 0 ? "Doll_A" : "Doll_B"), mannequin.position, mannequin.rotation, false);
        }

        private static void DressParkPond(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Pond"), rim = JunkChild(d, "PondRim");
            var c = new Vector3(-4f, 0f, 26f);
            foreach (Transform t in d)
                if (t.name == "Water" || t.name == "Island" || t.name == "Bridge" || t.name == "GazeboRoof" || t.name == "GazeboPost")
                    OilHide(t);
            var posts = new List<Vector3>();
            OilWalls(root, rim, "Rim_", ParkKinds("PondRim_A", "PondRim_A", "PondRim_B"), 4f, 0.35f, 0.62f, Pk + "PondPost", 0.4f, posts);
            // Мостки: доски лежат как пол, перила по краям — только вид
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float z = c.z + side * (5f + 4.25f * (i + 0.5f));
                    ParkFlat(ParkModel(root, "BridgeDeck", c.x, -0.017f, z, Vector3.back), "OD_Pond");
                    foreach (float x in new[] { -1.62f, 1.62f })
                        ParkModel(root, "BridgeRail", c.x + x, 0f, z, Vector3.back);
                }
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -4f, 4f })
                    ParkModel(root, "IslandEdge", c.x + x, 0f, c.z + s * 5f, Vector3.back);
                foreach (float z in new[] { -3f, 0f, 3f })
                    ParkModel(root, "IslandEdge", c.x + s * 6f, 0f, c.z + z, Vector3.left);
            }
            ParkModel(root, "Pergola", c.x, 0f, c.z, Vector3.back);
            foreach (Transform post in MeatBoxes(d, "GazeboPost"))
                FitMeatBox(post, 0.36f, 0f, 0.36f);
            int n = 0;
            foreach (Transform swan in d)
                if (swan.name == "SwanBoat")
                {
                    OilHide(swan);
                    float yaw = 180f + new[] { 14f, -12f, 8f, -16f }[n++ % 4];
                    Oil(root, Pk + "Swan", swan.position, Quaternion.Euler(0f, yaw, 0f));
                    Transform hull = JunkChild(swan, "Hull");
                    FitMeatBox(hull, 1.8f, 0f, 2.9f);
                }
            foreach (var (x, z, s) in new[] { (-16f, -6f, 1.3f), (-9f, -17f, 1.1f), (10f, 3f, 1.4f), (16f, -16f, 1.2f), (-16f, 6f, 1.2f), (8f, 17f, 1.3f), (-5f, 11f, 1f), (17f, 7f, 1.1f), (5f, -13f, 1f) })
                Oil(root, Pk + "Lily", c + new Vector3(x, 0.008f, z), Quaternion.Euler(0f, x * 37f + z * 11f, 0f), new Vector3(s, 1f, s));
            foreach (var (x, z) in new[] { (-18.6f, 20.6f), (-15f, 21f), (18.4f, 20.8f), (18.8f, 4f), (18.7f, 0.6f), (-7.4f, 4.6f), (7.2f, 3.4f), (13f, 21f), (-18.8f, -20f), (6.9f, -5.6f) })
                Oil(root, Pk + "Reeds", c + new Vector3(x, 0f, z), Quaternion.Euler(0f, 180f + (Mathf.Abs(x) > 17f && z < 15f ? 90f : 0f), 0f));
        }

        private static void DressParkGallery(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Gallery"), g = JunkChild(d, "ShootingGallery"), gate = JunkChild(d, "StashGate"), sign = JunkChild(d, "Sign");
            Vector3 c = g.position;
            OilHide(g);
            ParkModel(root, "GalCounter", c.x, 0f, c.z - 1f, Vector3.back);
            ParkModel(root, "GalFront", c.x, 0f, c.z - 1.2f, Vector3.back);
            ParkModel(root, "GalBack", c.x, 0f, c.z + 6f, Vector3.back);
            foreach (float s in new[] { -6f, 6f })
                ParkModel(root, "GalSide", c.x + s, 0f, c.z + 2.5f, Vector3.left);
            ParkModel(root, "GalShelf", c.x + 5.74f, 0f, c.z + 2.3f, Vector3.left, new Vector3(0.94f, 1f, 1f));
            OilHide(sign);
            ParkModel(root, "GalSign", sign.position.x, 0f, sign.position.z, Vector3.back);
            FitMeatBox(sign, 1.7f, 0f, 0.3f);
            var so = new SerializedObject(g.GetComponent<ShootingGalleryGame>());
            so.FindProperty("targetModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ParkFolder + "GalTarget.prefab");
            so.ApplyModifiedPropertiesWithoutUndo();

            var posts = new List<Vector3>();
            foreach (string side in new[] { "StashWall_S", "StashWall_W_S", "StashWall_W_N" })
                OilWalls(root, d, side, ParkKinds("PrizeE_A", "PrizeE_B", "PrizeE_C"), 4f, 3f, 0.6f, Pk + "PrizePost", 0f, posts);
            foreach (string side in new[] { "StashWall_N", "StashWall_E" })
                OilWalls(root, d, side, ParkKinds("PrizeI_A", "PrizeI_B", "PrizeI_C"), 4f, 3f, 0.6f, Pk + "PrizePost", 0f, posts);
            OilInside(JunkChild(gate, "Door"), Pk + "PrizeDoor", gate.position, Quaternion.LookRotation(Vector3.left), false);
        }

        private static void DressParkCoaster(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Coaster"), station = JunkChild(d, "Station"), cart = JunkChild(d, "CoasterCart");
            foreach (Transform t in d)
                if (t.name == "Rail")
                    HideJunkBox(t);
            SerializedProperty points = new SerializedObject(d.GetComponent<ParkCoaster>()).FindProperty("loop");
            Vector3[] loop = Enumerable.Range(0, points.arraySize).Select(i => points.GetArrayElementAtIndex(i).vector3Value).ToArray();
            for (int i = 0; i < loop.Length; i++)
            {
                Vector3 a = loop[i], b = loop[(i + 1) % loop.Length], before = loop[(i + loop.Length - 1) % loop.Length], dir = b - a;
                Quaternion turn = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, 0f);
                int n = Mathf.RoundToInt(dir.magnitude / 4f);
                var scale = new Vector3(dir.magnitude / (n * 4f), 1f, 1f);
                for (int k = 0; k < n; k++)
                {
                    Vector3 at = a + dir * ((k + 0.5f) / n);
                    Oil(root, Pk + "CoastRail", at, turn, scale);
                    ParkFlat(Oil(root, Pk + "CoastTies", at + Vector3.down * 0.02f, turn, scale), "OD_Coast");
                }
                Oil(root, Pk + "CoastJoint", a, Quaternion.LookRotation(dir.normalized + (a - before).normalized) * Quaternion.Euler(0f, 90f, 0f));
            }
            OilHide(station);
            Vector3 s = station.position;
            ParkModel(root, "CoastStage", s.x, 0f, s.z, Vector3.back);
            HospSupport(supports, s + new Vector3(0f, 0.25f, -6.27f), new Vector3(1.6f, 0.5f, 0.55f)); // ступени
            const float portal = 7.4f / 6f;
            foreach (float z in new[] { -5.6f, 0f, 5.6f })
            {
                ParkModel(root, "CoastGate", s.x + 2f, 0f, s.z + z, Vector3.back, new Vector3(portal, 1f, 1f));
                foreach (float x in new[] { -1.7f, 5.7f })
                    HospSupport(supports, s + new Vector3(x, 1.8f, z), new Vector3(0.44f, 3.6f, 0.44f));
            }
            ParkModel(root, "CoastCloth", s.x + 2f, 0f, s.z + 4.1f, Vector3.back, new Vector3(portal, 1f, 1f));
            ParkModel(root, "CoastCloth", s.x + 2f, 0f, s.z - 4.1f, Vector3.back, new Vector3(portal * 0.8f, 1f, 1f));

            cart.position = loop[0] + Vector3.up * 0.8f; // отсюда она и стартует
            cart.rotation = Quaternion.LookRotation(loop[1] - loop[0]);
            OilInside(cart, Pk + "CoastCart", loop[0] + Vector3.up * 0.14f, cart.rotation, false);
            // Обрушенные горки внутри петли: видны издалека
            foreach (var (x, z, facing) in new[] { (-60f, 111f, Vector3.back), (58f, 108f, Vector3.back), (22f, 97f, Vector3.back) })
            {
                ParkModel(root, "CoastHill", x, 0f, z, facing);
                HospSupport(supports, new Vector3(x + 1.6f, 1.5f, z), new Vector3(11.6f, 3f, 3.6f));
                HospSupport(supports, new Vector3(x - 6.2f, 0.6f, z), new Vector3(4f, 1.2f, 2.5f));
            }
        }

        private static void DressParkTent(Transform environment, Transform root, Transform supports)
        {
            Transform tent = JunkChild(environment, "CircusTent/CircusTent"), ring = JunkChild(tent, "TentWall_Red");
            OilHide(JunkChild(tent, "Stripes"));
            HideJunkBox(JunkChild(tent, "Manege"));
            Vector3 c = TentCenter;
            int n = 0;
            foreach (Transform segment in ring)
            {
                Vector3 side = Vector3.ProjectOnPlane(segment.position - c, Vector3.up).normalized;
                HideJunkBox(segment);
                Oil(root, Pk + "Tent_" + "ABACAB"[n % 6], c + side * TentRadius, Quaternion.LookRotation(side));
                // Лоскуты купола остались только на дальней стороне: там они не закрывают бой
                if (side.x + side.z > 0.75f && n % 2 == 0)
                    Oil(root, Pk + "TentRag", c + side * TentRadius, Quaternion.LookRotation(side));
                n++;
            }
            for (int i = 0; i < 24; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                ParkFlat(Oil(root, Pk + "RingKerb", c + side * 8f + Vector3.down * 0.05f, Quaternion.LookRotation(side)), "OD_Tent");
            }
            // Порталы входов снаружи стены; занавес подвязан наружу
            foreach (var (z, half) in new[] { (-27.1f, 2.7f), (26.9f, 5.5f) })
            {
                ParkModel(root, "TentArch", c.x, 0f, c.z + z, Vector3.back, new Vector3(half * 2f / 7f, 1f, 1f));
                foreach (float s in new[] { -1f, 1f })
                {
                    ParkModel(root, "TentPole", c.x + s * half, 0f, c.z + z, s > 0f ? Vector3.back : Vector3.forward);
                    HospSupport(supports, c + new Vector3(s * (half + 0.4f), 2f, z), new Vector3(1.2f, 4f, 0.5f));
                }
            }
        }

        /// <summary>Тумбы для трюков Конферансье (корень Stages вне Environment): диски лежат как пол, ниже меток опасных зон.</summary>
        private static void DressParkStages(Transform stages)
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(ParkFolder + "Podium.prefab"))
                return;
            foreach (Transform disc in stages)
            {
                OilInside(disc, Pk + "Podium", new Vector3(disc.position.x, -0.024f, disc.position.z), Quaternion.LookRotation(Vector3.back), true);
                ParkFlat(disc.gameObject, "OD_Tent");
            }
        }

        private static void DressParkRadio(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "RadioRoom"), house = JunkChild(d, "RadioRoom_Body");
            OilSwap(root, house, Pk + "RadioHouse", Vector3.back);
            HideJunkBox(JunkChild(d, "RadioMast"));
            ParkModel(root, "RadioMast", -13.6f, 0f, 215.6f, Vector3.back); // раньше тонкий столб стоял прямо на рубке
            HospSupport(supports, new Vector3(-13.6f, 2f, 215.6f), new Vector3(1.7f, 4f, 1.7f));
        }

        /// <summary>Громкоговоритель: рупор внутри Horn, он дышит под марш и повисает, когда столб прострелили.</summary>
        private static void DressParkSpeaker(Transform root, Loudspeaker speaker)
        {
            Transform t = speaker.transform, horn = JunkChild(t, "Horn");
            OilHide(JunkChild(t, "Pole"));
            Oil(root, Pk + "SpkPole", t.position, Vector3.back);
            // Рупор без сжатия по осям: иначе повёрнутая модель перекосится
            horn.localPosition = new Vector3(0f, 4.15f, 0f);
            horn.localRotation = Quaternion.identity;
            horn.localScale = Vector3.one;
            float yaw = 180f + StableHash(speaker.name) % 5 * 22f; // от юга к западу: раструб видно камере
            OilInside(horn, Pk + "SpkHorn", horn.position, Quaternion.Euler(14f, yaw, 0f), false);
        }

        /// <summary>Чего раньше не было: фонари, скамейки, клумбы, тумбы, автоматы, реквизит цирка; всё с коллайдерами, кроме мусора и шариков.</summary>
        private static void DressParkExtras(Transform root, Transform supports)
        {
            void Put(string id, float x, float z, Vector3 size, Vector3 shift = default, float yaw = 180f)
            {
                var at = new Vector3(x, 0f, z);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Oil(root, Pk + id, at, turn);
                if (size.y > 0f)
                    HospSupport(supports, at + turn * shift + Vector3.up * (size.y * 0.5f), size, yaw);
            }
            void All(string id, Vector3 size, Vector3 shift, params (float x, float z)[] at)
            {
                foreach (var (x, z) in at)
                    Put(id, x, z, size, shift);
            }
            // shift — в осях модели: у повёрнутой к камере модели +z смотрит к камере
            All("ParkLamp", new Vector3(0.5f, 2.2f, 0.5f), Vector3.zero, (-7.4f, -160f), (7.4f, -148f), (-7.4f, -136f), (7.4f, -120f), (-8.4f, -96f), (8.4f, -84f), (-8.4f, -66f), (8.4f, -44f), (-8.4f, -28f), (-26.4f, 0f), (18.4f, 0f),
                (-26.6f, 50f), (18.6f, 52f), (30f, 12f), (-60f, -56f), (-36f, -58f), (42f, -60f), (82f, -58f), (-96f, -105f), (62f, -105f), (-62f, -112f), (-20f, 66f), (24f, 64f), (-62f, 66f), (64f, 66f), (-7f, 118f), (7f, 90f), (-20f, 139f), (20f, 139f), (-56f, 139f), (56f, 139f), (-22f, 208f), (12f, 206f), (-24f, -204f), (24f, -212f), (62f, -212f), (-62f, -208f));
            All("ParkBench", new Vector3(1.9f, 1f, 0.7f), new Vector3(0f, 0f, -0.05f), (-9.2f, -154f), (-9.2f, -130f), (-6.6f, -72f), (6.8f, -88f), (-12f, 1.4f), (6f, 1.4f), (-14f, 54f), (6f, 54f), (-52f, -51.4f), (52f, -49.6f), (72f, -49.6f), (-70f, -65f), (-46f, 138.6f), (40f, 138.6f), (28f, 4f));
            Put("ParkBench", 22.8f, 16f, new Vector3(1.9f, 1f, 0.7f), Vector3.zero, 270f);
            Put("ParkBench", 22.8f, 34f, new Vector3(1.9f, 1f, 0.7f), Vector3.zero, 270f);
            All("ParkBin", new Vector3(0.7f, 1.1f, 0.7f), Vector3.zero, (-8f, -152.6f), (8.4f, -132f), (-5f, -70.6f), (8.4f, -58f), (-8.4f, 1.6f), (22.6f, 40f), (46.8f, 10f), (-49f, -51f), (56f, -48.4f), (-30f, 138f), (46f, -60f), (31f, 24f));
            var beds = new[] { (-5f, -150f), (5f, -126f), (-24f, -140f), (26f, -128f), (-20f, -54f), (22f, -92f), (-32f, -10.6f), (28f, -10f), (-60f, 67f), (26f, 58f), (-12f, 143.6f), (12f, 143.6f), (-30f, 64f) };
            All("FlowerBed", Vector3.zero, Vector3.zero, beds);
            foreach (var (x, z) in beds)
                OilRound(supports, new Vector3(x, 0f, z), 1.45f, 0.5f); // круглые: герой не цепляется за углы
            All("PosterCol", new Vector3(1.25f, 3f, 1.25f), Vector3.zero, (-9f, -112.6f), (9.4f, -100f), (-26f, -84f), (26f, -70f), (-9f, -9f), (24f, 2f), (-10f, 60f), (10f, 126f), (-30f, 150f), (30f, 148f), (-34f, -172f), (34f, -172f));
            All("Vending", new Vector3(1.1f, 2f, 0.9f), new Vector3(0f, 0f, 0.05f), (-19f, -157f), (18.6f, -138f), (43f, -48.6f), (81.6f, -48.6f), (-34f, -52f), (31.4f, 27f), (-29.4f, 26f), (-98f, 76f));
            All("HeightClown", new Vector3(1f, 2f, 0.5f), Vector3.zero, (-54f, -138f), (-55f, -88f), (-42f, -50.6f), (45f, -93f), (-91f, 76f));
            All("Signpost", new Vector3(0.44f, 2.4f, 0.44f), Vector3.zero, (-7.2f, -172f), (7.4f, -112f), (-7.4f, -20f), (9f, 64f), (-7.2f, 128f), (-46f, -106f), (46f, -106f), (-34f, 68f), (34f, 68f));
            All("Parasol", new Vector3(1.2f, 0.8f, 1.2f), Vector3.zero, (-20f, -166f), (22f, -152f), (24f, -164f), (-22f, -122f), (46f, -128f), (60f, -160f), (74f, -128f), (28f, -46f), (-30f, 4f), (32f, 0f));
            All("Garland", Vector3.zero, Vector3.zero, (0f, -168f), (0f, -114.4f), (0f, -24f), (0f, 60f), (0f, 128f), (-60f, -128f), (58f, -118f), (40f, 6f));
            foreach (var (x, z) in new[] { (0f, -168f), (0f, -114.4f), (0f, -24f), (0f, 60f), (0f, 128f), (-60f, -128f), (58f, -118f), (40f, 6f) })
                foreach (float s in new[] { -4f, 4f })
                    HospSupport(supports, new Vector3(x + s, 1.2f, z), new Vector3(0.44f, 2.4f, 0.44f));
            All("Balloons", Vector3.zero, Vector3.zero, (-12.6f, -145f), (9.2f, -168f), (-31f, -47f), (47f, -47.6f), (35f, 16f), (-3f, 151f), (24.6f, -8f), (-26f, 60f));
            All("Gifts", new Vector3(1.9f, 1.1f, 1.1f), Vector3.zero, (76f, 31.6f), (56.6f, 31.6f), (75.6f, 10.4f), (57f, 10.4f));
            All("BigBear", new Vector3(2f, 2.4f, 1.8f), Vector3.zero, (66f, 32f), (75.6f, 21f), (33f, 32f));
            All("CageWagon", new Vector3(3.8f, 2.6f, 2f), Vector3.zero, (-42f, 160f), (-50f, 186f), (44f, 164f), (52f, 192f), (-36f, 206f));
            All("CircusGun", new Vector3(1.6f, 1.7f, 3f), Vector3.zero, (-34f, 148.6f), (36f, 156f), (38f, 200f));
            All("CircusBall", new Vector3(1.1f, 1.2f, 1.1f), Vector3.zero, (-38f, 154f), (40f, 174f), (-46f, 196f), (31f, 206f), (-24f, 143f));
            All("Pedestal", new Vector3(1.3f, 0.7f, 1.3f), Vector3.zero, (-46f, 170f), (34f, 144f), (48f, 180f), (-33f, 200f), (22f, 144f));
            var rng = new System.Random(6161);
            foreach (var (x, z) in new[] { (-4f, -164f), (5f, -140f), (-6f, -122f), (3f, -92f), (-3f, -46f), (-44f, -146f), (-70f, -138f), (44f, -140f), (66f, -156f), (-50f, -54f), (-60f, -72f), (52f, -62f), (62f, -50f), (-20f, 56f), (12f, -3f), (38f, 15f), (50f, 12f),
                         (-84f, 74f), (-10f, 88f), (6f, 140f), (-28f, 162f), (30f, 170f), (-12f, 206f), (-30f, -184f), (18f, -196f), (70f, -186f) })
                Oil(root, Pk + "Scrap", new Vector3(x, 0f, z), Quaternion.Euler(0f, rng.Next(360), 0f));
        }
    }
}
