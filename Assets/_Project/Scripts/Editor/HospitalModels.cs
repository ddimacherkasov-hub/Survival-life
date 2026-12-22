using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Больницы (Raid_Hospital): модели стен, палат, скорых, палаток, мебели, лаборатории и двора поверх кубиков.
    /// Кубики остаются невидимыми коллайдерами. Модели лежат в Environment/HospModels, а у того, что взрывается или движется
    /// (баллоны, мешки с телами, генератор, дверь аптеки), — внутри самого объекта. Чего раньше не было (перила, мачты) — с коллайдерами в HospSupports.
    /// Исходники моделей и текстур — RaidProps/Hospital. Генератор вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Hospital.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string HospFolder = "Assets/_Project/Art/Models/Props/Hospital/";

        private static readonly string[] HospStreet = { "MainE_A", "MainE_B", "MainE_A", "MainE_C" }, HospInner = { "MainI_A", "MainI_B" };

        [MenuItem("Survival Life/Models/Dress Hospital")]
        public static void DressHospitalInScene()
        {
            var scene = EditorSceneManager.OpenScene(HospitalScenePath);
            int count = DressHospital(GameObject.Find("Environment").transform);
            PrebakeNavMesh(HospitalScenePath); // стены стали тоньше
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Больница: моделей " + count + ".");
        }

        private static int DressHospital(Transform environment)
        {
            foreach (string old in new[] { "HospModels", "HospSupports", "GroundDecals", "HelipadDecal" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("HospModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("HospSupports").transform;
            supports.SetParent(environment, false);

            DressHospFences(environment, root);
            DressHospParking(environment, root);
            DressHospCamp(environment, root, supports);
            DressHospMain(environment, root, supports);
            DressHospYards(environment, root);
            DressHospCourtyard(environment, root, supports);
            DressHospMorgue(environment, root);
            DressHospBoiler(environment, root, supports);
            DressHospInfectious(environment, root);
            DressHospLab(environment, root, supports);
            DressHospPharmacy(environment, root);
            DressHospHelipad(environment, root, supports);
            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true).Where(t => t.name == "OxygenTank").ToList())
                HospInside(t, "Oxygen", new Vector3(t.position.x, 0f, t.position.z), Quaternion.Euler(0f, 150f + (StableHash(t.position.ToString("F1")) & 63), 0f), true);
            DressJunkStashCrates(environment);
            DressHospGround(environment, root); // земля, полы, наклейки (HospitalGround.cs)
            DressHospLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        // ---------- Помощники ----------

        /// <summary>Модель в координатах карты. scale — в осях самой модели: x — вдоль, y — вверх, z — вглубь.</summary>
        private static GameObject Hosp(Transform root, string id, Vector3 position, Quaternion rotation, Vector3? scale = null)
        {
            GameObject model = PlaceJunkModel(root, id, HospFolder + id + ".prefab", Vector3.zero, Vector3.back);
            model.transform.SetPositionAndRotation(position, rotation);
            model.transform.localScale = scale ?? Vector3.one;
            return model;
        }

        private static GameObject Hosp(Transform root, string id, Vector3 position, Vector3 facing, Vector3? scale = null)
            => Hosp(root, id, position, Quaternion.LookRotation(facing), scale);

        /// <summary>Модель внутри объекта, который взрывается или движется: масштаб кубика компенсируется.</summary>
        private static void HospInside(Transform owner, string id, Vector3 position, Quaternion rotation, bool isStatic)
        {
            ClearJunkModels(owner, id);
            GameObject model = Hosp(null, id, position, rotation);
            model.transform.SetParent(owner, true);
            if (!isStatic)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    t.gameObject.isStatic = false;
            HideJunkBox(owner);
        }

        /// <summary>Модель вместо кубика: стоит на земле под его центром.</summary>
        private static void HospSwap(Transform root, Transform box, string id, Vector3 facing, Vector3? scale = null)
        {
            HideJunkBox(box);
            Hosp(root, id, new Vector3(box.position.x, 0f, box.position.z), facing, scale);
        }

        private static void HospSupport(Transform supports, Vector3 centre, Vector3 size, float yaw = 0f)
        {
            var go = new GameObject("Support") { isStatic = true };
            go.transform.SetParent(supports, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>
        /// Стена из секций поверх кубика. Камера видит только стороны −X и −Z, поэтому секции смотрят туда.
        /// depth — во сколько раз секция глубже обычной, shift — сдвиг вглубь (к +X или +Z), thickness 0 — коллайдер не менять.
        /// </summary>
        private static void HospWall(Transform root, Transform box, string[] kinds, float section, float modelHeight, float thickness, float depth = 1f, float shift = 0f)
        {
            Vector3 size = box.lossyScale, centre = box.position;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / section));
            var rng = new System.Random(StableHash(box.name + Mathf.RoundToInt(centre.x) + "_" + Mathf.RoundToInt(centre.z)));
            int kind = rng.Next(kinds.Length);
            for (int i = 0; i < n; i++)
            {
                float s = -length * 0.5f + length * (i + 0.5f) / n;
                kind = (kind + 1 + (kinds.Length > 2 ? rng.Next(kinds.Length - 1) : 0)) % kinds.Length;
                Hosp(root, kinds[kind], new Vector3(centre.x + (alongX ? s : shift), 0f, centre.z + (alongX ? shift : s)), alongX ? Vector3.back : Vector3.left,
                    new Vector3(length / (n * section), size.y / modelHeight, depth));
            }
            HideJunkBox(box);
            if (thickness > 0f)
                FitMeatBox(box, alongX ? 0f : thickness, 0f, alongX ? thickness : 0f);
        }

        /// <summary>Наружные стены здания prefix_N: секции и стойка на каждом конце.</summary>
        private static void HospWalls(Transform root, Transform district, string prefix, string[] kinds, float modelHeight, float depth = 1.15f)
        {
            foreach (Transform box in MeatBoxes(district, prefix))
            {
                HospWall(root, box, kinds, 4f, modelHeight, 0.7f, depth);
                bool alongX = box.lossyScale.x >= box.lossyScale.z;
                float half = (alongX ? box.lossyScale.x : box.lossyScale.z) * 0.5f - 0.2f;
                foreach (float s in new[] { -half, half })
                    Hosp(root, "HJamb", new Vector3(box.position.x + (alongX ? s : 0f), 0f, box.position.z + (alongX ? 0f : s)), alongX ? Vector3.back : Vector3.left,
                        new Vector3(1f, box.lossyScale.y / 4f, 1.25f));
            }
        }

        /// <summary>Перемычки с вывеской над проёмами.</summary>
        private static void HospBeams(Transform root, float height, params (float x, float z, float width, bool alongX)[] gaps)
        {
            foreach (var g in gaps)
                Hosp(root, "HBeam", new Vector3(g.x, 0f, g.z), g.alongX ? Vector3.back : Vector3.left, new Vector3(g.width / 4f, height / 4f, 1.1f));
        }

        // ---------- Районы с юга на север ----------

        private static void DressHospFences(Transform environment, Transform root)
        {
            string[] slabs = { "HFence_A", "HFence_B", "HFence_A", "HFence_C" };
            foreach (string side in new[] { "Fence_East", "Fence_West", "Fence_North" })
                HospWall(root, JunkChild(environment, side), slabs, 6f, 2.5f, 0.4f);
            // Юг: посередине закрытые ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.4f);
            const int sections = 35;
            float step = (HospHalfWidth * 2f + 1f) / sections;
            for (int i = 0; i < sections; i++)
                Hosp(root, i == sections / 2 ? "HGate" : slabs[(i * 3 + i / 4) % 4], new Vector3(-HospHalfWidth - 0.5f + step * (i + 0.5f), 0f, -HospHalfLength), Vector3.back, new Vector3(step / 6f, 1f, 1f));

            Transform d = JunkChild(environment, "Dividers");
            foreach (Transform box in MeatBoxes(d, "Divider_"))
                if (box.name.StartsWith("Divider_Camp"))
                    HospWall(root, box, new[] { "Gabion_A", "Gabion_B" }, 2f, 1.6f, 0f);
                else
                    HospWall(root, box, new[] { "TWall_A", "TWall_A", "TWall_B", "TWall_A", "TWall_C" }, 2f, 2.2f, 0.6f);
        }

        private static void HospCars(Transform root, Transform district)
        {
            foreach (Transform car in district)
            {
                if (!car.name.StartsWith("Car_"))
                    continue;
                foreach (Transform part in car)
                    HideJunkBox(part);
                var rng = new System.Random(StableHash(car.name));
                string id = SedanFinishes[rng.Next(SedanFinishes.Length)];
                GameObject model = PlaceJunkModel(root, "Car_" + id, "Assets/_Project/Art/Models/Props/SalvageCars/" + id + ".prefab", car.position, Vector3.back);
                model.transform.rotation = car.rotation * Quaternion.Euler(0f, rng.Next(2) * 180f, 0f);
            }
        }

        private static void DressHospParking(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Parking");
            HospCars(root, d);
            foreach (Transform car in d)
            {
                if (!car.name.StartsWith("Ambulance_"))
                    continue;
                bool open = !car.Find("Body");
                foreach (Transform part in car)
                    if (part.name == "Body" || part.name == "Cab" || part.name == "Stripe" || part.name.StartsWith("Wall_"))
                        HideJunkBox(part);
                Hosp(root, open ? "Ambulance_Open" : "Ambulance", car.position, car.rotation * Quaternion.LookRotation(Vector3.back));
            }
        }

        private static void HospBags(Transform root, Transform wall)
        {
            HideJunkBox(wall);
            bool alongX = Mathf.Abs(wall.right.x) > 0.7f;
            int length = Mathf.RoundToInt(wall.lossyScale.x);
            var run = new GameObject("Bags").transform;
            run.SetParent(root, false);
            run.position = new Vector3(wall.position.x, 0f, wall.position.z);
            run.rotation = Quaternion.LookRotation(alongX ? Vector3.back : Vector3.left);
            string[] ids = { "A", "Wire", "B", "Sheet", "Torn", "Tarp" };
            int first = StableHash(wall.position.ToString("F0")) % ids.Length;
            PlaceSandbags("EndL", -length * 0.5f + 0.5f, run);
            for (int i = 0; i < length / 2 - 1; i++)
                PlaceSandbags(ids[(first + i) % ids.Length], -length * 0.5f + 2f + i * 2f, run);
            PlaceSandbags("EndR", length * 0.5f - 0.5f, run);
            MarkStatic(run.gameObject);
        }

        private static void DressHospCamp(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Quarantine");
            Transform booth = JunkChild(d, "Checkpoint");
            foreach (Transform box in MeatBoxes(booth, "Wall_"))
                HideJunkBox(box);
            Hosp(root, "Booth", booth.position, Vector3.back);
            HospSupport(supports, booth.position + new Vector3(-2.5f, 0.22f, -0.2f), new Vector3(0.4f, 0.45f, 4.2f));
            HospSupport(supports, booth.position + new Vector3(0f, 0.22f, -2.5f), new Vector3(4.2f, 0.45f, 0.4f));

            foreach (Transform t in d.Cast<Transform>().ToList())
            {
                if (t.name.StartsWith("Sandbag"))
                    HospBags(root, t);
                else if (t.name.StartsWith("ArmyTruck_"))
                {
                    foreach (Transform part in t)
                        HideJunkBox(part);
                    Hosp(root, "ArmyTruck", t.position, t.rotation * Quaternion.LookRotation(Vector3.back));
                }
                else if (t.name.StartsWith("Tent_"))
                {
                    bool open = !t.Find("Body");
                    foreach (Transform part in t)
                        if (part.name == "Body" || part.name.StartsWith("Roof_") || part.name.StartsWith("Wall_"))
                            HideJunkBox(part);
                    Hosp(root, open ? "Tent_Open" : "Tent_Closed", t.position, Vector3.back);
                    if (!open)
                        continue;
                    HospSwap(root, JunkChild(t, "Cot_L"), "Cot_B", Vector3.back);
                    HospSwap(root, JunkChild(t, "Cot_R"), "Cot_A", Vector3.back);
                }
            }
            foreach (Vector3 p in new[] { new Vector3(-14f, 0f, -133f), new Vector3(16f, 0f, -168f) })
            {
                Hosp(root, "HMast", p, Vector3.back);
                HospSupport(supports, p + Vector3.up * 1.2f, new Vector3(0.8f, 2.4f, 0.8f));
            }
        }

        // ---------- Главный корпус ----------

        /// <summary>
        /// Комната из CreateRoomWalls. Юг и запад камера видит снаружи: если там сосед вплотную — глухая секция. Север и восток видны изнутри.
        /// У стены с дверью только плоские секции: на ней лежат распахнутые створки. Углы собираются в corners.
        /// </summary>
        private static void HospRoom(Transform root, Transform room, bool southOpen, bool westOpen, string[] outside, string[] inside, string[] flatOut, string[] flatIn,
            float section, float modelHeight, string door, float doorWidth, List<Vector3> corners)
        {
            float x = 0f, z = 0f, height = 0f;
            for (int side = 0; side < 4; side++)
            {
                List<Transform> boxes = MeatBoxes(room, "Wall_" + side);
                bool hasDoor = boxes.Count > 1, outer = side % 2 == 0;
                bool hidden = side == 0 && !southOpen || side == 2 && !westOpen;
                height = boxes[0].lossyScale.y;
                foreach (Transform box in boxes)
                    if (hidden && !hasDoor)
                        HospWall(root, box, new[] { "WardB" }, 4f, 3.52f, 0f, 1.25f, -0.05f);
                    else
                        HospWall(root, box, hasDoor ? outer ? flatOut : flatIn : outer ? outside : inside, section, modelHeight, 0f);
                Vector3 centre = (boxes[0].position + boxes[boxes.Count - 1].position) * 0.5f;
                if (side < 2) z = Mathf.Abs(centre.z - room.position.z);
                else x = Mathf.Abs(centre.x - room.position.x);
                if (!hasDoor)
                    continue;
                bool alongX = side < 2;
                Vector3 a = boxes[0].position, b = boxes[1].position, s = boxes[0].lossyScale;
                float gap = alongX ? Mathf.Abs(a.x - b.x) - s.x : Mathf.Abs(a.z - b.z) - s.z;
                Hosp(root, door, new Vector3(centre.x, 0f, centre.z), alongX ? Vector3.back : Vector3.left, new Vector3(gap / doorWidth, height / 3.5f, 1f));
            }
            foreach (float px in new[] { -x, x })
                foreach (float pz in new[] { -z, z })
                    corners.Add(new Vector3(room.position.x + px, height, room.position.z + pz));
        }

        /// <summary>Столбики на углах комнат: у соседних комнат углы рядом — столбик один, шире.</summary>
        private static void HospCorners(Transform root, List<Vector3> corners)
        {
            var left = new List<Vector3>(corners);
            while (left.Count > 0)
            {
                var near = left.Where(p => Mathf.Abs(p.x - left[0].x) < 0.6f && Mathf.Abs(p.z - left[0].z) < 0.6f).ToList();
                left.RemoveAll(near.Contains);
                float x0 = near.Min(p => p.x), x1 = near.Max(p => p.x), z0 = near.Min(p => p.z), z1 = near.Max(p => p.z);
                Hosp(root, "HPost", new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), Vector3.back,
                    new Vector3((0.44f + x1 - x0) / 0.44f, near[0].y / 3.5f, (0.48f + z1 - z0) / 0.48f));
            }
        }

        private static void DressHospMain(Transform environment, Transform root, Transform supports)
        {
            Vector3[] crates = environment.GetComponentsInChildren<SurvivalLife.Items.LootContainer>(true).Select(c => c.transform.position).ToArray();
            Transform reception = JunkChild(environment, "Reception"), wards = JunkChild(environment, "Wards");
            HideJunkBox(JunkChild(wards, "BuildingFloor"));
            HospWalls(root, wards, "Wall_South", HospStreet, 4f);
            HospWalls(root, wards, "Wall_West", HospStreet, 4f);
            HospWalls(root, wards, "Wall_North", HospInner, 4f);
            HospWalls(root, wards, "Wall_East", HospInner, 4f);
            HospWalls(root, reception, "Wall_Reception", HospInner, 4f);
            HospWalls(root, wards, "Wall_Reception", HospInner, 4f);
            Hosp(root, "Entrance", new Vector3(0f, 0f, BldSouth), Vector3.back);
            HospBeams(root, 4f, (-40f, BldSouth, 4f, true), (40f, BldSouth, 4f, true), (0f, BldNorth, 6f, true), (-54f, BldNorth, 4f, true), (54f, BldNorth, 4f, true),
                (BldWest, -104f, 4f, false), (BldWest, -51f, 4f, false), (BldWest, -10f, 4f, false), (BldEast, -104f, 4f, false), (BldEast, -51f, 4f, false), (BldEast, -10f, 4f, false));

            foreach (Transform t in reception)
                if (t.name.StartsWith("Desk_"))
                    HospSwap(root, t, "RecDesk", Vector3.back);
                else if (t.name.StartsWith("Chairs_"))
                    HospSwap(root, t, "Chairs", Vector3.back);

            var corners = new List<Vector3>();
            string[] outside = { "WardE_A", "WardE_B" }, inside = { "WardI_A", "WardI_B", "WardI_C" }, surgery = { "OpI_A", "OpI_B" };
            foreach (Transform room in wards)
            {
                bool operating = room.name.StartsWith("Operating_");
                if (!operating && !room.name.StartsWith("Room_") && !room.name.StartsWith("Storage_"))
                    continue;
                float south = JunkChild(room, "Wall_0").position.z;
                bool doorWest = room.Find("Wall_2_a");
                HospRoom(root, room, Mathf.Abs(south + 49f) < 0.4f || Mathf.Abs(south + 8f) < 0.4f, doorWest, outside, operating ? surgery : inside,
                    new[] { "WardE_A" }, new[] { operating ? "OpI_A" : "WardI_B" }, 2.6f, 3.5f, "WardDoor", 2.4f, corners);
                int seed = StableHash(room.name);
                foreach (Transform t in room)
                {
                    if (t.name.StartsWith("Bed_"))
                        HospSwap(root, t, "Bed_" + "AB"[(seed + t.GetSiblingIndex()) % 2], t.localPosition.x > 0f ? Vector3.back : Vector3.forward);
                    else if (t.name == "Shelf_Back" || t.name == "Shelf_Mid")
                        HospShelf(root, t, seed);
                    else if (t.name == "OperatingTable")
                        HospSwap(root, t, "OpTable", Vector3.back);
                    else if (t.name == "SurgeryLamp")
                    {
                        // Светится кольцо под тарелкой лампы: его материал меняет генератор
                        Hosp(root, "OpLamp", new Vector3(t.position.x, 0f, t.position.z), Vector3.back);
                        t.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                        t.localScale = new Vector3(0.66f, 0.02f, 0.66f); // у встроенного цилиндра радиус 1 м
                        t.localPosition = new Vector3(0f, 2.96f, 0f);
                    }
                }
                if (!operating && !doorWest && !room.Find("Shelf_Back")) // койки у западной стены камере не видны: занимаем видимую
                    HospSpareRoom(root, supports, room, JunkChild(room, "Wall_1").position.z - 0.2f, seed, crates);
            }
            HospCorners(root, corners);

            foreach (Transform t in wards)
                if (t.name.StartsWith("Gurney_"))
                {
                    HideJunkBox(t);
                    Hosp(root, "Gurney", new Vector3(t.position.x, 0f, t.position.z), Quaternion.Euler(0f, (StableHash(t.name) & 1) * 180f + StableHash(t.name) % 9 - 4f, 0f));
                }
            foreach (Transform lamp in JunkChild(wards, "WallLamps"))
            {
                bool facesEast = HospCorridors.Any(c => lamp.position.x < c.x && lamp.position.x > c.x - c.half);
                Hosp(root, "LampCase", new Vector3(lamp.position.x, 3f, lamp.position.z), facesEast ? Vector3.right : Vector3.left);
                lamp.localScale = new Vector3(0.13f, 0.30f, 0.86f);
            }
        }

        /// <summary>Палата с дверью на восток: мебель у северной стены (дверь всегда сбоку), с коллайдерами. Место рядом с ящиками не занимаем.</summary>
        private static void HospSpareRoom(Transform root, Transform supports, Transform room, float wall, int seed, Vector3[] crates)
        {
            void Put(string id, float dx, float depth, Vector3 size, Quaternion rotation)
            {
                var p = new Vector3(room.position.x + dx, 0f, wall - depth);
                if (crates.Any(c => Mathf.Abs(c.x - p.x) < size.x * 0.5f + 1.6f && Mathf.Abs(c.z - p.z) < size.z * 0.5f + 1.6f))
                    return;
                Hosp(root, id, p, rotation);
                HospSupport(supports, p + Vector3.up * size.y * 0.5f, size);
            }
            Quaternion front = Quaternion.LookRotation(Vector3.back), side = Quaternion.LookRotation(Vector3.right);
            switch (seed % 4)
            {
                case 0: // ожидание
                    Put("Chairs", -0.4f, 0.55f, new Vector3(5f, 0.8f, 0.7f), front);
                    break;
                case 1: // процедурная
                    Put("MedShelf_" + "ABC"[seed / 4 % 3], -2.4f, 0.45f, new Vector3(2f, 2f, 0.8f), front);
                    Put("Gurney", 1.8f, 0.75f, new Vector3(2f, 0.9f, 0.8f), side);
                    break;
                case 2: // склад каталок
                    Put("Gurney", -2.3f, 0.75f, new Vector3(2f, 0.9f, 0.8f), side);
                    Put("Gurney", 1.2f, 0.75f, new Vector3(2f, 0.9f, 0.8f), Quaternion.LookRotation(Vector3.left));
                    break;
                default: // кабинет
                    Put("MedShelf_B", 0.2f, 0.45f, new Vector3(2f, 2f, 0.8f), front);
                    Put("MedShelf_C", 2.25f, 0.45f, new Vector3(2f, 2f, 0.8f), front);
                    Put("HBench", -2.6f, 0.45f, new Vector3(2f, 0.9f, 0.7f), front);
                    break;
            }
        }

        private static void HospShelf(Transform root, Transform box, int seed)
        {
            HideJunkBox(box);
            bool alongX = box.lossyScale.x > box.lossyScale.z;
            float length = alongX ? box.lossyScale.x : box.lossyScale.z;
            int n = Mathf.RoundToInt(length / 2f);
            for (int i = 0; i < n; i++)
            {
                float s = -length * 0.5f + length * (i + 0.5f) / n;
                Hosp(root, "MedShelf_" + "ABC"[(seed + i) % 3], new Vector3(box.position.x + (alongX ? s : 0f), 0f, box.position.z + (alongX ? 0f : s)),
                    alongX ? Vector3.back : Vector3.left, new Vector3(length / (n * 2f), 1f, 1f));
            }
        }

        private static void DressHospYards(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "BackYards");
            HospCars(root, d);
            foreach (Transform bin in MeatBoxes(d, "Dumpster_"))
            {
                HideJunkBox(bin);
                Meat(root, "Dumpster", new Vector3(bin.position.x, 0f, bin.position.z), Vector3.back);
            }
        }

        private static void DressHospCourtyard(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Courtyard");
            HideJunkBox(JunkChild(d, "Grass"));
            HideJunkBox(JunkChild(d, "Water"));
            Transform fountain = JunkChild(d, "Fountain");
            HospSwap(root, fountain, "Fountain", Vector3.back);
            fountain.GetComponent<BoxCollider>().enabled = false; // квадрат шире круглого бортика: вместо него шесть повёрнутых
            for (int i = 0; i < 6; i++)
                HospSupport(supports, new Vector3(fountain.position.x, 0.45f, fountain.position.z), new Vector3(6.8f, 0.9f, 1.8f), i * 30f);

            string[] trees = { "Tree_A", "Tree_B", "Tree_C" };
            int bench = 0;
            foreach (Transform t in d)
            {
                int hash = StableHash(t.name + t.position.ToString("F1"));
                if (t.name == "Tree")
                {
                    HideJunkBox(JunkChild(t, "Trunk"));
                    HideJunkBox(JunkChild(t, "Crown"));
                    FarmModel(root, trees[hash % 3], t.position.x, t.position.z, hash % 360, 0.62f + hash % 7 * 0.03f);
                }
                else if (t.name == "Gazebo")
                {
                    foreach (Transform part in t)
                        HideJunkBox(part);
                    Hosp(root, "Gazebo", t.position, Vector3.back);
                    foreach (float side in new[] { -2f, 2f })
                        HospSupport(supports, t.position + new Vector3(side, 0.5f, 0f), new Vector3(0.14f, 1f, 3.9f));
                    HospSupport(supports, t.position + new Vector3(1.68f, 0.28f, 0f), new Vector3(0.4f, 0.55f, 3.4f));
                    BoxCollider table = JunkChild(t, "Table").GetComponent<BoxCollider>(); // стол модели стоит севернее середины
                    table.center = new Vector3(0f, 0f, 0.3f / 1.6f);
                    table.size = new Vector3(1.5f / 1.6f, 1f, 1.1f / 1.6f);
                }
                else if (t.name.StartsWith("Bench_"))
                    HospSwap(root, t, "HBench", bench++ % 2 == 0 ? Vector3.right : Vector3.left);
            }
        }

        private static void DressHospMorgue(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Morgue");
            HideJunkBox(JunkChild(d, "MorgueFloor"));
            string[] inside = { "MorgI_A", "MorgI_B", "MorgI_B" };
            HospWalls(root, d, "Morgue_S", HospStreet, 4f);
            HospWalls(root, d, "Morgue_W", HospStreet, 4f);
            HospWalls(root, d, "Morgue_N", inside, 3.6f);
            HospWalls(root, d, "Morgue_E", inside, 3.6f);
            HospBeams(root, 3.6f, (73f, 40f, 3f, true), (80f, 80f, 3f, true), (46f, 60f, 3f, false));
            foreach (Transform t in d)
                if (t.name == "ColdDrawers")
                    HospSwap(root, t, "Drawers", Vector3.left);
                else if (t.name == "AutopsyTable")
                    HospSwap(root, t, "Autopsy", Vector3.back);
                else if (t.name.StartsWith("BodyBag_"))
                    HospInside(JunkChild(t, "Bag"), "BodyBag", new Vector3(t.position.x, 0f, t.position.z), t.rotation * Quaternion.LookRotation(Vector3.back), false);
        }

        private static void DressHospBoiler(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Boiler");
            foreach ((string side, string[] kinds) in new[] { ("S", new[] { "BoE_A", "BoE_B", "BoE_C" }), ("W", new[] { "BoE_A", "BoE_B", "BoE_C" }), ("N", new[] { "BoI_A", "BoI_B" }), ("E", new[] { "BoI_A", "BoI_B" }) })
                MeatWalls(root, d, "Boiler_" + side + "_", kinds, 4f, 5f, 0.5f, "Jamb", 4f, 0.2f);
            MeatRollGates(root, 3.6f, (80f, 86f, 3f, true), (46f, 102f, 4f, false));
            foreach (Transform t in d.Cast<Transform>().ToList())
            {
                if (t.name.StartsWith("Boiler_") && !t.GetComponent<BoxCollider>())
                {
                    HideJunkBox(t);
                    Meat(root, "Boiler", new Vector3(t.position.x, 0f, t.position.z), Vector3.left, new Vector3(0.9f, 0.9f, 0.9f));
                }
                else if (t.name.StartsWith("Pipe_"))
                {
                    HideJunkBox(t);
                    for (int i = 0; i < 7; i++) // от котла до восточной стены
                        Meat(root, "SteamPipe", new Vector3(65f + i * 5.1f, 3.78f, t.position.z), Vector3.left, new Vector3(0.9f, 0.9f, 5.1f / 4f));
                    foreach (float x in new[] { 70f, 79f, 90f })
                        MeatPost(supports, "Jamb", new Vector3(x, 0f, t.position.z), Vector3.back, new Vector3(0.7f, 0.83f, 0.7f), 0.36f, 3.4f);
                }
                else if (t.name == "FuelDrum")
                    HospSwap(root, t, "FuelDrum", Quaternion.Euler(0f, StableHash(t.position.ToString("F1")) % 70, 0f) * Vector3.back);
            }
            Transform body = JunkChild(d, "PowerGenerator/Body"), lamp = JunkChild(body, "GenLamp");
            foreach (string part in new[] { "Frame", "Engine", "Exhaust" })
                HideJunkBox(JunkChild(body, part));
            HospInside(body, "Generator", body.position, Quaternion.LookRotation(Vector3.back), false);
            lamp.localPosition = new Vector3(-0.62f, 1.76f, -0.45f); // маячок на крышке: загорается вместе со всеми лампами
            lamp.localScale = new Vector3(0.22f, 0.18f, 0.22f);
        }

        // ---------- Инфекционное отделение ----------

        private static void DressHospInfectious(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Infectious");
            HideJunkBox(JunkChild(d, "InfectiousFloor"));
            HospWalls(root, d, "Inf_S", HospStreet, 4f);
            HospWalls(root, d, "Inf_W", HospStreet, 4f);
            HospWalls(root, d, "Inf_N", HospInner, 4f);
            HospWalls(root, d, "Inf_E", HospInner, 4f);
            HospBeams(root, 3.8f, (-86f, 40f, 3.2f, true), (-58f, 116f, 3.2f, true), (-44f, 75f, 3.2f, false));
            string[] inside = { "WardI_A", "WardI_B", "WardI_C" };
            Material film = HospFilmMaterial();
            foreach (Transform box in d)
            {
                if (box.name != "Box")
                    continue;
                // Между боксами щель 0,6 м: стена южного соседа видна изнутри, вторая — глухая и закрывает щель
                HospWall(root, JunkChild(box, "Side_N"), inside, 2.6f, 3.5f, 0f);
                bool corridor = Mathf.Abs(box.position.z - 87f) < 1f;
                if (corridor) HospWall(root, JunkChild(box, "Side_S"), new[] { "InfP_A", "InfP_B" }, 4f, 2.8f, 0f);
                else HospWall(root, JunkChild(box, "Side_S"), new[] { "WardB" }, 4f, 3.52f, 0f, 1.5f, -0.15f);
                Transform back = box.Find("Back"), bed = JunkChild(box, "Bed");
                if (back)
                {
                    if (back.localPosition.x > 0f) HospWall(root, back, inside, 2.6f, 3.5f, 0f);
                    else HospWall(root, back, new[] { "WardB" }, 4f, 3.52f, 0f, 1.2f, -0.08f);
                }
                HospSwap(root, bed, "Bed_" + "AB"[StableHash(box.position.ToString("F0")) % 2], bed.localPosition.x > 0f ? Vector3.back : Vector3.forward);
            }
            foreach (Transform sheet in d.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sheet").ToList())
                DressHospCurtain(root, sheet, film);
        }

        private static Material HospFilmMaterial()
        {
            string path = HospFolder + "M_HospFilm.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(GetOrCreateTransparentMaterial("Hosp_Curtain", new Color(0.86f, 0.92f, 0.9f, 0.62f)));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", GroundTexture(HospFolder + "Film.png", true, TextureWrapMode.Repeat, 1024));
            material.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.92f, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Плёнка волнами вместо плоского листа, стойки и перекладина с кольцами. Качается по-прежнему весь шарнир.</summary>
        private static void DressHospCurtain(Transform root, Transform sheet, Material film)
        {
            float width = sheet.localScale.x;
            string path = HospFolder + "Film_" + Mathf.RoundToInt(width * 10f) + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                int nx = Mathf.RoundToInt(width * 8f);
                const int ny = 5;
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float x = (i / (float)nx - 0.5f) * width, y = j / (float)ny;
                        float wave = 0.055f * Mathf.Sin(x * 7.1f) + 0.03f * Mathf.Sin(x * 12.3f + 1.7f + y);
                        v.Add(new Vector3(i / (float)nx - 0.5f, y - 0.5f, wave * (1.25f - y * 0.6f) / 0.04f)); // лист сжат по z до 4 см
                        uv.Add(new Vector2(x / 3.4f + 0.5f, y));
                        if (i < nx && j < ny)
                        {
                            int a = j * (nx + 1) + i;
                            t.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 });
                        }
                    }
                mesh = new Mesh { name = "Film" };
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
            sheet.GetComponent<MeshRenderer>().sharedMaterial = film;
            Transform curtain = sheet.parent.parent;
            Vector3 centre = curtain.position, along = curtain.right;
            Vector3 facing = Mathf.Abs(along.x) > 0.7f ? Vector3.back : Vector3.left;
            foreach (float s in new[] { -0.5f, 0.5f })
                Hosp(root, "CurtPole", centre + along * (s * (width - 0.12f)), facing, new Vector3(1f, 1.1f, 1f));
            int n = Mathf.RoundToInt(width);
            for (int i = 0; i < n; i++)
                Hosp(root, "CurtRail", centre + along * (width * ((i + 0.5f) / n - 0.5f)), facing, new Vector3(width / n, 1.1f, 1f));
        }

        // ---------- Лаборатория и аптека ----------

        private static void DressHospLab(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Lab");
            HideJunkBox(JunkChild(d, "LabFloor"));
            HospWalls(root, d, "Lab_S", HospStreet, 4f);
            HospWalls(root, d, "Lab_W", HospStreet, 4f);
            HospWalls(root, d, "Lab_N", HospInner, 4f);
            HospWalls(root, d, "Lab_E", HospInner, 4f);
            HospBeams(root, 3.8f, (-70f, 128f, 3f, true), (-20f, 128f, 3f, true), (-40f, 184f, 3f, true), (-96f, 156f, 3f, false), (18f, 156f, 3f, false));
            var corners = new List<Vector3>();
            string[] outside = { "LabE_A", "LabE_B" }, inside = { "LabI_A", "LabI_B" };
            foreach (Transform room in d)
            {
                if (!room.name.StartsWith("Lab_") || !room.Find("Bench"))
                    continue;
                bool north = room.Find("Wall_0_a");
                HospRoom(root, room, north, false, outside, inside, new[] { "LabE_B" }, new[] { "LabI_B" }, 4f, 3.4f, "LabDoor", 2.6f, corners);
                // Между комнатами щель 0,7 м: закрыта глухой стеной той же высоты
                Transform west = JunkChild(room, "Wall_2");
                float depth = west.lossyScale.z + 0.3f, height = west.lossyScale.y;
                for (int i = 0; i < 6; i++)
                    Hosp(root, "WardB", new Vector3(west.position.x - 0.5f, 0f, west.position.z + depth * ((i + 0.5f) / 6f - 0.5f)), Vector3.left, new Vector3(depth / 24f, height / 3.54f, 2.3f));
                HospSupport(supports, new Vector3(west.position.x - 0.5f, height * 0.5f, west.position.z), new Vector3(0.8f, height, depth));

                Transform bench = JunkChild(room, "Bench"), hood = JunkChild(room, "Hood"), island = JunkChild(room, "Island");
                HideJunkBox(bench);
                int seed = StableHash(room.name);
                for (int i = 0; i < 3; i++)
                    Hosp(root, "LabBench_" + "ABC"[(seed + i) % 3], new Vector3(bench.position.x + bench.lossyScale.x * ((i + 0.5f) / 3f - 0.5f), 0f, bench.position.z),
                        north ? Vector3.back : Vector3.forward, new Vector3(bench.lossyScale.x / 12.15f, 1f, 1f));
                HospSwap(root, hood, "Hood", Vector3.left);
                HospSwap(root, island, "Island", Vector3.left);
            }
            HospCorners(root, corners);
        }

        private static void DressHospPharmacy(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Pharmacy");
            foreach (string side in new[] { "StashWall_S", "StashWall_W_S", "StashWall_W_N" })
                HospWalls(root, d, side, HospStreet, 4f, 1f);
            foreach (string side in new[] { "StashWall_N", "StashWall_E" })
                HospWalls(root, d, side, HospInner, 4f, 1f);
            foreach (Transform shelf in MeatBoxes(d, "PharmacyShelf_"))
            {
                HideJunkBox(shelf);
                for (int i = 0; i < 8; i++)
                    Hosp(root, "PharmShelf_" + "AB"[(StableHash(shelf.name) + i) % 2], new Vector3(shelf.position.x, 0f, shelf.position.z - 7f + i * 2f), Vector3.left);
            }
            Transform gate = JunkChild(d, "StashGate"), door = JunkChild(gate, "Door"), box = JunkChild(gate, "ElectricLock"), lamp = JunkChild(gate, "LockLamp");
            HospInside(door, "PharmDoor", gate.position, Quaternion.LookRotation(Vector3.left), false);
            HideJunkBox(box);
            Hosp(root, "PharmLock", new Vector3(gate.position.x - 0.30f, 1.4f, box.position.z), Vector3.left);
            lamp.localPosition = new Vector3(-0.545f, 1.68f, -2.8f); // экран щитка
            lamp.localScale = new Vector3(0.03f, 0.14f, 0.36f);
        }

        private static void DressHospHelipad(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Helipad");
            foreach (Transform t in d.Cast<Transform>().ToList())
                if (t.name == "Pad" || t.name == "H")
                    HideJunkBox(t);
                else if (t.name.StartsWith("Sandbags_"))
                    HospBags(root, t);
                else if (t.name == "CrashedHelicopter")
                {
                    foreach (Transform part in t)
                        HideJunkBox(part);
                    Hosp(root, "Heli", t.position, t.rotation * Quaternion.LookRotation(Vector3.back));
                }
            foreach ((string id, Vector3 p, float w) in new[] { ("HMast", new Vector3(27f, 0f, 203f), 0.8f), ("WindSock", new Vector3(-6f, 0f, 220f), 0.6f) })
            {
                Hosp(root, id, p, Vector3.back);
                HospSupport(supports, p + Vector3.up * 1.2f, new Vector3(w, 2.4f, w));
            }
        }
    }
}
