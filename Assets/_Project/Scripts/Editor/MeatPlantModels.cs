using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Мясокомбината (Raid_MeatPlant): модели стен, фур, загонов, стеллажей, котлов, лент, туш и мебели поверх кубиков.
    /// Кубики остаются невидимыми коллайдерами; стены при этом тоньше прежних — по толщине модели. Модели лежат в Environment/MeatModels,
    /// а у того, что взрывается или движется (баллоны, планки ленты, рубильник), — внутри самого объекта.
    /// Исходники моделей и текстур — RaidProps/MeatPlant. Генератор вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Meat Plant.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MeatFolder = "Assets/_Project/Art/Models/Props/MeatPlant/";

        [MenuItem("Survival Life/Models/Dress Meat Plant")]
        public static void DressMeatPlantInScene()
        {
            var scene = EditorSceneManager.OpenScene(MeatPlantScenePath);
            Transform environment = GameObject.Find("Environment").transform;
            int opened = OpenMeatPens(JunkChild(environment, "CattleYard"));
            int count = DressMeatPlant(environment);
            PrebakeNavMesh(MeatPlantScenePath); // стены стали тоньше
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Мясокомбинат: моделей " + count + ", открыто загонов " + opened + ".");
        }

        private static int DressMeatPlant(Transform environment)
        {
            foreach (string old in new[] { "MeatModels", "MeatSupports", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("MeatModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("MeatSupports").transform; // стойки, которых раньше не было: с тонкими коллайдерами
            supports.SetParent(environment, false);

            DressMeatFences(environment, root);
            DressMeatCheckpoint(environment, root, supports);
            DressMeatPens(environment, root);
            DressMeatWarehouse(environment, root);
            DressMeatBoilers(environment, root, supports);
            DressMeatColdRooms(environment, root);
            DressMeatCompressor(environment, root, supports);
            DressMeatWorkshops(environment, root, supports);
            DressMeatAdmin(environment, root);
            DressMeatDrains(environment, root);
            DressMeatHall(environment, root, supports);
            DressJunkStashWalls(environment);
            DressJunkStashGate(environment);
            DressJunkStashKeys(environment);
            DressJunkStashCrates(environment);
            DressMeatGround(environment, root); // земля, полы, наклейки (MeatPlantGround.cs)
            DressMeatLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        // ---------- Помощники ----------

        /// <summary>Модель в координатах карты. scale — в осях самой модели: x — вдоль, y — вверх, z — вглубь.</summary>
        private static GameObject Meat(Transform root, string id, Vector3 position, Quaternion rotation, Vector3? scale = null)
        {
            GameObject model = PlaceJunkModel(root, id, MeatFolder + id + ".prefab", Vector3.zero, Vector3.back);
            model.transform.SetPositionAndRotation(position, rotation);
            model.transform.localScale = scale ?? Vector3.one;
            return model;
        }

        private static GameObject Meat(Transform root, string id, Vector3 position, Vector3 facing, Vector3? scale = null)
            => Meat(root, id, position, Quaternion.LookRotation(facing), scale);

        /// <summary>Модель внутри объекта, который взрывается или едет: масштаб кубика компенсируется.</summary>
        private static GameObject MeatInside(Transform owner, string id, Vector3 position, Quaternion rotation, bool isStatic)
        {
            ClearJunkModels(owner, id.Split('_')[0]);
            GameObject model = PlaceJunkModel(null, id, MeatFolder + id + ".prefab", Vector3.zero, Vector3.back);
            model.transform.localScale = Vector3.one;
            model.transform.SetPositionAndRotation(position, rotation);
            model.transform.SetParent(owner, true);
            if (!isStatic)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    t.gameObject.isStatic = false;
            HideJunkBox(owner);
            return model;
        }

        private static bool MeatAlongX(Transform box) => box.lossyScale.x >= box.lossyScale.z;

        /// <summary>Коллайдер кубика по размеру модели, в метрах; ноль — ось не менять.</summary>
        private static void FitMeatBox(Transform box, float x, float y, float z)
        {
            var c = box.GetComponent<BoxCollider>();
            Vector3 s = box.lossyScale;
            c.size = new Vector3(x > 0f ? x / s.x : 1f, y > 0f ? y / s.y : 1f, z > 0f ? z / s.z : 1f);
        }

        /// <summary>
        /// Стена из секций поверх кубика. Камера видит только стороны −X и −Z, поэтому все секции смотрят туда:
        /// у южной и западной стены здания это улица, у северной и восточной — внутренняя сторона.
        /// </summary>
        private static void MeatWall(Transform root, Transform box, string[] kinds, float section, float modelHeight, float thickness)
        {
            Vector3 size = box.lossyScale, centre = box.position;
            bool alongX = MeatAlongX(box);
            float length = alongX ? size.x : size.z;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / section));
            var rng = new System.Random(StableHash(box.name + Mathf.RoundToInt(centre.x) + "_" + Mathf.RoundToInt(centre.z)));
            int kind = rng.Next(kinds.Length);
            for (int i = 0; i < n; i++)
            {
                float s = -length * 0.5f + length * (i + 0.5f) / n;
                kind = (kind + 1 + (kinds.Length > 2 ? rng.Next(kinds.Length - 1) : 0)) % kinds.Length;
                Meat(root, kinds[kind], new Vector3(centre.x + (alongX ? s : 0f), 0f, centre.z + (alongX ? 0f : s)), alongX ? Vector3.back : Vector3.left,
                    new Vector3(length / (n * section), size.y / modelHeight, 1f));
            }
            HideJunkBox(box);
            FitMeatBox(box, alongX ? 0f : thickness, 0f, alongX ? thickness : 0f);
        }

        /// <summary>Все кубики-стены prefix_N: секции и стойка на каждом свободном конце.</summary>
        private static void MeatWalls(Transform root, Transform district, string prefix, string[] kinds, float section, float modelHeight, float thickness,
            string post, float postHeight, float postInset)
        {
            foreach (Transform box in MeatBoxes(district, prefix))
            {
                MeatWall(root, box, kinds, section, modelHeight, thickness);
                if (post == null)
                    continue;
                bool alongX = MeatAlongX(box);
                float half = (alongX ? box.lossyScale.x : box.lossyScale.z) * 0.5f - postInset;
                foreach (float s in new[] { -half, half })
                    Meat(root, post, new Vector3(box.position.x + (alongX ? s : 0f), 0f, box.position.z + (alongX ? 0f : s)), alongX ? Vector3.back : Vector3.left,
                        new Vector3(1f, box.lossyScale.y / postHeight, 1f));
            }
        }

        private static List<Transform> MeatBoxes(Transform parent, string prefix) => parent.Cast<Transform>()
            .Where(t => t.name.StartsWith(prefix) && !t.name.EndsWith(JunkModelSuffix) && t.GetComponent<BoxCollider>()).ToList();

        private static void MeatDividers(Transform root, Transform district, string prefix)
            => MeatWalls(root, district, prefix, new[] { "Div_A", "Div_B", "Div_C", "Div_A" }, 4f, 2.4f, 0.4f, "Div_Pier", 2.4f, 0.3f);

        /// <summary>Стойка с тонким коллайдером (слой обычный: пули и зомби её обходят).</summary>
        private static void MeatPost(Transform supports, string id, Vector3 position, Vector3 facing, Vector3 scale, float width, float height)
        {
            GameObject post = Meat(supports, id, position, facing, scale);
            var c = post.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, height * 0.5f / scale.y, 0f);
            c.size = new Vector3(width / scale.x, height / scale.y, width / scale.z);
        }

        /// <summary>Комната из CreateRoomWalls: снаружи — kindsOut (юг, запад), внутри — kindsIn (север, восток), столбики по углам, перемычка над дверью.</summary>
        private static void MeatRoom(Transform root, Transform room, string[] kindsOut, string[] kindsIn, float modelHeight, string lintel, float lintelWidth)
        {
            float height = 0f, x = 0f, z = 0f;
            for (int side = 0; side < 4; side++)
            {
                string[] kinds = side % 2 == 0 ? kindsOut : kindsIn;
                List<Transform> boxes = MeatBoxes(room, "Wall_" + side);
                foreach (Transform box in boxes)
                    MeatWall(root, box, kinds, 4f, modelHeight, 0.3f);
                Vector3 centre = (boxes[0].position + boxes[boxes.Count - 1].position) * 0.5f;
                height = boxes[0].lossyScale.y;
                if (side < 2) z = Mathf.Abs(centre.z - room.position.z);
                else x = Mathf.Abs(centre.x - room.position.x);
                if (boxes.Count < 2 || lintel == null)
                    continue;
                bool alongX = side < 2;
                Vector3 a = boxes[0].position, b = boxes[1].position, s = boxes[0].lossyScale;
                float gap = alongX ? Mathf.Abs(a.x - b.x) - s.x : Mathf.Abs(a.z - b.z) - s.z;
                Meat(root, lintel, new Vector3(centre.x, 0f, centre.z), alongX ? Vector3.back : Vector3.left, new Vector3(gap / lintelWidth, height / modelHeight, 1f));
            }
            foreach (float px in new[] { -x, x })
                foreach (float pz in new[] { -z, z })
                    Meat(root, "EndPost", new Vector3(room.position.x + px, 0f, room.position.z + pz), Vector3.back, new Vector3(1f, height / 3.5f, 1f));
        }

        // ---------- Районы с юга на север ----------

        private static void DressMeatFences(Transform environment, Transform root)
        {
            string[] slabs = { "Perim_A", "Perim_B", "Perim_A", "Perim_C" };
            MeatWall(root, JunkChild(environment, "Wall_East"), slabs, 6f, 4f, 0.4f);
            MeatWall(root, JunkChild(environment, "Wall_West"), slabs, 6f, 4f, 0.4f);

            // Север: посередине это внутренняя стена главного цеха
            Transform north = JunkChild(environment, "Wall_North");
            HideJunkBox(north);
            FitMeatBox(north, 0f, 0f, 0.5f);
            for (int i = 0; i < 30; i++)
                Meat(root, i % 4 == 1 ? "HallI_A" : "HallI_B", new Vector3(-58f + i * 4f, 0f, MeatHalfLength), Vector3.back);
            const float side = MeatHalfWidth + 0.5f - MeatHallHalfWidth;
            for (int i = 0; i < 8; i++)
                foreach (float sign in new[] { -1f, 1f })
                    Meat(root, slabs[(i * 3 + (sign > 0f ? 1 : 0)) % 4], new Vector3(sign * (MeatHallHalfWidth + side * (i + 0.5f) / 8f), 0f, MeatHalfLength), Vector3.back,
                        new Vector3(side / 48f, 1f, 1f));

            // Юг: посередине закрытые ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.4f);
            const int sections = 35;
            float step = (MeatHalfWidth * 2f + 1f) / sections;
            for (int i = 0; i < sections; i++)
                Meat(root, i == sections / 2 ? "South_Gate" : i % 3 == 0 ? "South_B" : "South_A", new Vector3(-MeatHalfWidth - 0.5f + step * (i + 0.5f), 0f, -MeatHalfLength),
                    Vector3.back, new Vector3(step / 6f, 1f, 1f));
        }

        private static void DressMeatCheckpoint(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Checkpoint");
            Transform booth = JunkChild(d, "GuardBooth");
            MeatRoom(root, booth, new[] { "OffE_A" }, new[] { "OffI_B" }, 3.4f, "OffDoor", 2f);
            HideJunkBox(JunkChild(booth, "Desk"));
            Meat(root, "Desk", booth.position + new Vector3(-1f, 0f, 1f), Vector3.back, new Vector3(2f / 2.4f, 1f, 1f / 1.2f));

            Transform barrier = JunkChild(d, "Barrier");
            HideJunkBox(barrier);
            Vector3 at = new Vector3(barrier.position.x, 0f, barrier.position.z);
            Meat(root, "Barrier", at, Vector3.back);
            foreach ((float x, float w) in new[] { (-5f, 0.45f), (4.85f, 0.3f) })
            {
                var c = supports.gameObject.AddComponent<BoxCollider>();
                c.center = at + new Vector3(x, 0.6f, 0f);
                c.size = new Vector3(w, 1.2f, w);
            }

            foreach (Transform truck in d)
            {
                bool open = truck.name.StartsWith("OpenTruck_");
                if (!open && !truck.name.StartsWith("Truck_"))
                    continue;
                foreach (BoxCollider box in truck.GetComponentsInChildren<BoxCollider>())
                    if (box.transform.parent == truck && (box.name == "Trailer" || box.name == "Cab" || box.name.StartsWith("Wall_")))
                        HideJunkBox(box.transform);
                string id = open ? "Truck_Open" : (truck.name[truck.name.Length - 1] - '0') % 2 == 0 ? "Truck_A" : "Truck_B";
                Meat(root, id, truck.position, truck.rotation * Quaternion.LookRotation(Vector3.back));
            }

            Transform scale = JunkChild(d, "Weighbridge");
            HideJunkBox(scale);
            Meat(root, "Weighbridge", new Vector3(scale.position.x, 0f, scale.position.z), Vector3.back);
            MeatPallets(root, d);
            MeatDividers(root, d, "Divider_Checkpoint_");
        }

        private static void MeatPallets(Transform root, Transform district)
        {
            int i = 0;
            foreach (Transform box in MeatBoxes(district, "Pallets_"))
            {
                HideJunkBox(box);
                Meat(root, "Pallets_" + "ABC"[i++ % 3], new Vector3(box.position.x, 0f, box.position.z), Vector3.back);
            }
        }

        private static void DressMeatPens(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "CattleYard");
            // У соседних загонов ограда общая: два кубика в одном месте, модель нужна одна. Сплошная сторона закрывает и проём соседа.
            var lines = new Dictionary<(bool alongX, int x, int z), (bool whole, bool low, bool high)>();
            foreach (Transform pen in d)
            {
                if (!pen.name.StartsWith("Pen_"))
                    continue;
                foreach (Transform box in MeatBoxes(pen, "Fence_"))
                {
                    HideJunkBox(box);
                    int side = box.name[6] - '0';
                    bool alongX = side < 2;
                    float offset = side % 2 == 0 ? -5f : 5f;
                    Vector3 centre = pen.position + (alongX ? new Vector3(0f, 0f, offset) : new Vector3(offset, 0f, 0f));
                    var key = (alongX, Mathf.RoundToInt(centre.x), Mathf.RoundToInt(centre.z));
                    lines.TryGetValue(key, out var have);
                    if (box.name.EndsWith("_a")) have.high = true;
                    else if (box.name.EndsWith("_b")) have.low = true;
                    else have.whole = true;
                    lines[key] = have;
                }
                Transform trough = pen.Find("Trough");
                if (trough)
                {
                    HideJunkBox(trough);
                    Meat(root, "Trough", new Vector3(trough.position.x, 0f, trough.position.z), Vector3.back);
                }
            }
            foreach (var line in lines)
            {
                (bool alongX, int x, int z) = line.Key;
                void Piece(string id, float s) => Meat(root, id, new Vector3(x + (alongX ? s : 0f), 0f, z + (alongX ? 0f : s)), alongX ? Vector3.back : Vector3.left);
                if (line.Value.whole)
                {
                    int hash = Mathf.Abs(x * 7 + z * 3 + (alongX ? 1 : 0));
                    Piece(hash % 5 == 0 ? "Pen5_B" : "Pen5_A", -2.5f);
                    Piece(hash % 3 == 0 ? "Pen5_B" : "Pen5_A", 2.5f);
                    continue;
                }
                if (line.Value.low) Piece("Pen35", -3.25f);
                if (line.Value.high) Piece("Pen35", 3.25f);
            }
            MeatDividers(root, d, "Divider_Yard_");
        }

        private static void MeatRollGates(Transform root, float y, params (float x, float z, float width, bool alongX)[] gates)
        {
            foreach (var g in gates)
                Meat(root, "RollGate", new Vector3(g.x, y, g.z), g.alongX ? Vector3.back : Vector3.left, new Vector3(g.width / 5f, 1f, 1f));
        }

        private static void DressMeatWarehouse(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Warehouse");
            string[] street = { "WhE_A", "WhE_B", "WhE_A", "WhE_C", "WhE_B" }, inside = { "WhI_A", "WhI_A", "WhI_B" };
            MeatWalls(root, d, "WH_S_", street, 4f, 4f, 0.4f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "WH_W_", street, 4f, 4f, 0.4f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "WH_N_", inside, 4f, 4f, 0.4f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "WH_E_", inside, 4f, 4f, 0.4f, "Jamb", 4f, 0.2f);
            MeatRollGates(root, 3.2f, (-75f, -82f, 5f, true), (-40f, -82f, 5f, true), (-60f, -24f, 5f, true), (-28f, -24f, 5f, true), (-96f, -50f, 5f, false), (-15f, -50f, 5f, false));

            foreach (Transform rack in MeatBoxes(d, "Rack_"))
            {
                HideJunkBox(rack);
                const float bay = 2.7f;
                float length = rack.lossyScale.z;
                int n = Mathf.RoundToInt(length / bay), seed = StableHash(rack.name) & 0xffff;
                for (int i = 0; i < n; i++)
                    Meat(root, "Rack_" + "ABC"[(seed + i * 2 + i / 3) % 3], new Vector3(rack.position.x, 0f, rack.position.z - length * 0.5f + length * (i + 0.5f) / n), Vector3.left,
                        new Vector3(length / (n * bay), 1f, 1f));
                Meat(root, "RackEnd", new Vector3(rack.position.x, 0f, rack.position.z - length * 0.5f), Vector3.left);
            }
            foreach (Transform lift in MeatBoxes(d, "Forklift_"))
            {
                HideJunkBox(lift);
                Meat(root, "Forklift", new Vector3(lift.position.x, 0f, lift.position.z), Vector3.back);
            }
        }

        private static void DressMeatBoilers(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "BoilerHouse");
            string[] street = { "BoE_A", "BoE_B", "BoE_C", "BoE_B" }, inside = { "BoI_A", "BoI_A", "BoI_B" };
            MeatWalls(root, d, "BH_S_", street, 4f, 5f, 0.5f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "BH_W_", street, 4f, 5f, 0.5f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "BH_N_", inside, 4f, 5f, 0.5f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "BH_E_", inside, 4f, 5f, 0.5f, "Jamb", 4f, 0.2f);
            MeatRollGates(root, 4.15f, (35f, -82f, 5f, true), (75f, -82f, 5f, true), (55f, -24f, 6f, true), (15f, -50f, 5f, false));

            foreach (Transform t in d)
            {
                if (t.name.EndsWith(JunkModelSuffix))
                    continue;
                if (t.name.StartsWith("Boiler_"))
                {
                    HideJunkBox(t);
                    Meat(root, "Boiler", new Vector3(t.position.x, 0f, t.position.z), Vector3.back);
                }
                else if (t.name.StartsWith("Pipe_"))
                {
                    HideJunkBox(t);
                    for (int i = 0; i < 9; i++) // от котла до северной стены
                        Meat(root, "SteamPipe", new Vector3(t.position.x, 4.2f, -58.2f + i * 4f), Vector3.back);
                    foreach (float z in new[] { -50.2f, -38.2f })
                        MeatPost(supports, "Jamb", new Vector3(t.position.x, 0f, z), Vector3.back, new Vector3(1f, 0.92f, 0.7f), 0.46f, 3.8f);
                }
                else if (t.name.StartsWith("GasTank_"))
                    MeatInside(t, "GasTank", new Vector3(t.position.x, 0f, t.position.z), Quaternion.LookRotation(Vector3.back), true);
            }
            Transform bin = JunkChild(d, "Dumpster");
            HideJunkBox(bin);
            Meat(root, "Dumpster", new Vector3(bin.position.x, 0f, bin.position.z), Vector3.back);
            MeatDividers(root, d, "Divider_Mid_");
        }

        private static void MeatCarcass(Transform root, Transform carcass)
        {
            foreach (Transform part in carcass)
                HideJunkBox(part);
            int hash = StableHash(carcass.name + Mathf.RoundToInt(carcass.position.x * 2f + carcass.position.z * 5f)) & 0xffff;
            Meat(root, "Carcass_" + "ABC"[hash % 3], carcass.position, Quaternion.Euler(0f, 180f + hash % 50 - 25f, 0f));
        }

        private static void DressMeatColdRooms(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "ColdRooms");
            int closed = 0;
            foreach (Transform cell in d)
            {
                if (cell.name.StartsWith("Ammonia_"))
                {
                    MeatInside(cell, "Ammonia", new Vector3(cell.position.x, 0f, cell.position.z), Quaternion.LookRotation(Vector3.back), true);
                    continue;
                }
                Transform block = cell.Find("Block");
                if (block)
                {
                    HideJunkBox(block);
                    Meat(root, ++closed % 2 == 0 ? "ColdBlock_A" : "ColdBlock_B", cell.position, Vector3.back);
                    continue;
                }
                MeatRoom(root, cell, new[] { "ColdE_A", "ColdE_B" }, new[] { "ColdI_A", "ColdI_B" }, 3.5f, "ColdLintel", 2.4f);
                foreach (Transform carcass in cell)
                {
                    if (carcass.name != "Carcass")
                        continue;
                    MeatCarcass(root, carcass);
                    Meat(root, "Rail", new Vector3(carcass.position.x, 3.1f, cell.position.z), Vector3.back, new Vector3(1f, 1f, 7.8f / 6f));
                }
            }
        }

        private static void DressMeatCompressor(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Compressor");
            MeatWalls(root, d, "Comp_W_", new[] { "CompE" }, 4f, 3.5f, 0.4f, "Jamb", 4f, 0.2f);
            MeatWalls(root, d, "Comp_E_", new[] { "CompI" }, 4f, 3.5f, 0.4f, "Jamb", 4f, 0.2f);
            foreach (Transform t in d)
                if (t.name.StartsWith("Ammonia_"))
                    MeatInside(t, "Ammonia", new Vector3(t.position.x, 0f, t.position.z), Quaternion.LookRotation(Vector3.back), true);
            HideJunkBox(JunkChild(d, "AmmoniaPipe"));
            for (int i = 0; i < 8; i++)
                Meat(root, "AmmoniaPipe", new Vector3(0f, 3.2f, 4f + i * 6f), Vector3.back);
            foreach (float z in new[] { 2.2f, 17f, 32f, 47.8f })
                MeatPost(supports, "Jamb", new Vector3(0f, 0f, z), Vector3.back, new Vector3(0.8f, 0.72f, 0.6f), 0.4f, 2.95f);
        }

        /// <summary>Подвесной путь вдоль Z со стойками; arm: 1 — стойка западнее пути, −1 — восточнее.</summary>
        private static void MeatRail(Transform root, Transform supports, float x, float z0, float z1, int arm, float[] posts)
        {
            int n = Mathf.RoundToInt((z1 - z0) / 6f);
            for (int i = 0; i < n; i++)
                Meat(root, "Rail", new Vector3(x, 3.1f, z0 + (z1 - z0) * (i + 0.5f) / n), Vector3.back, new Vector3(1f, 1f, (z1 - z0) / (n * 6f)));
            foreach (float z in posts)
                MeatPost(supports, "RailPost", new Vector3(x - arm * 1.05f, 0f, z), arm > 0 ? Vector3.back : Vector3.forward, Vector3.one, 0.3f, 3.6f);
        }

        private static void DressMeatWorkshops(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Workshops");
            foreach (Transform t in d)
            {
                if (t.name.StartsWith("Conveyor_"))
                {
                    Transform frame = JunkChild(t, "Frame");
                    HideJunkBox(frame);
                    HideJunkBox(JunkChild(t, "Belt"));
                    float length = frame.lossyScale.z;
                    int n = Mathf.RoundToInt(length / 4f), first = StableHash(t.name) & 0xff;
                    for (int i = 0; i < n; i++)
                        Meat(root, "Conv_" + "ABC"[(first + i) % 3], new Vector3(t.position.x, 0f, t.position.z - length * 0.5f + length * (i + 0.5f) / n), Vector3.back,
                            new Vector3(1f, 1f, length / (n * 4f)));
                }
                else if (t.name.StartsWith("Belt_"))
                    DressMeatBelt(root, t);
                else if (t.name.StartsWith("Carcass_"))
                    MeatCarcass(root, t);
                else if (t.name.StartsWith("Rail_"))
                {
                    HideJunkBox(t);
                    MeatRail(root, supports, t.position.x, -8f, 58f, 1, new[] { -7.6f, 9f, 27f, 42f, 57.6f });
                }
            }
            MeatDividers(root, d, "Divider_Shops_");
        }

        private static void DressMeatBelt(Transform root, Transform belt)
        {
            Transform surface = JunkChild(belt, "Surface");
            HideJunkBox(surface);
            HideJunkBox(JunkChild(belt, "Teeth"));
            float length = surface.localScale.z;
            Quaternion back = belt.rotation * Quaternion.LookRotation(Vector3.back);
            int n = Mathf.CeilToInt(length / 4f);
            for (int i = 0; i < n; i++)
                Meat(root, "Belt", belt.TransformPoint(new Vector3(0f, 0f, -length * 0.5f + length * (i + 0.5f) / n)), back, new Vector3(1f, 1f, length / (n * 4f)));
            foreach (Transform t in belt)
                if (t.name == "Slat")
                    MeatInside(t, "Slat", t.position, back, false);
            Transform grinder = JunkChild(belt, "Grinder");
            HideJunkBox(grinder);
            Meat(root, "Grinder", new Vector3(grinder.position.x, 0f, grinder.position.z), back);

            // Рубильник: пульт всегда лицом к камере, лампа (её красит ConveyorSwitch) — маячок на крышке
            Transform post = JunkChild(belt, "Switch"), lamp = JunkChild(post, "Lamp");
            MeatInside(post, "Switch", new Vector3(post.position.x, 0f, post.position.z), Quaternion.LookRotation(Vector3.back), false);
            lamp.localPosition = new Vector3(0f, 0.475f, 0f);
            lamp.localScale = new Vector3(0.4f, 0.08f, 0.4f);
        }

        private static void DressMeatAdmin(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "AdminBuilding");
            foreach (Transform room in d)
            {
                MeatRoom(root, room, new[] { "OffE_A", "OffE_B", "OffE_A" }, new[] { "OffI_A", "OffI_B" }, 3.4f, "OffDoor", 2f);
                foreach (Transform t in room)
                {
                    string id = t.name == "Desk" || t.name == "DirectorDesk" || t.name == "Safe" ? t.name
                        : t.name.StartsWith("Table_") ? "Table" : t.name.StartsWith("Lockers_") ? "Lockers" : null;
                    if (id == null)
                        continue;
                    HideJunkBox(t);
                    Meat(root, id, new Vector3(t.position.x, 0f, t.position.z), Vector3.back);
                }
            }
        }

        private static void DressMeatDrains(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Drains");
            Transform pit = JunkChild(d, "BonePit");
            foreach (Transform box in MeatBoxes(pit, "BonePit_"))
            {
                HideJunkBox(box);
                // Кровь на плите — с той стороны, которую видит камера
                Vector3 across = box.right;
                if (across.x + across.z > 0f)
                    across = -across;
                Meat(root, StableHash(box.name) % 4 == 0 ? "PitWall_B" : "PitWall", new Vector3(box.position.x, 0f, box.position.z), across, new Vector3(box.lossyScale.z / 1.9f, 1f, 1f));
            }
            Transform pipe = JunkChild(d, "DrainPipe");
            HideJunkBox(pipe);
            Meat(root, "DrainPipe", new Vector3(pipe.position.x, 0f, pipe.position.z), Vector3.back);
        }

        private static void DressMeatHall(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "ButcherHall");
            string[] street = { "HallE_A", "HallE_B", "HallE_B" }, inside = { "HallI_A", "HallI_B", "HallI_B" };
            foreach (Transform box in MeatBoxes(d, "HallWall_"))
                MeatWall(root, box, box.name == "HallWall_E" ? inside : street, 4f, 4.5f, 0.5f);
            foreach (Transform box in MeatBoxes(d, "HallGate_"))
            {
                HideJunkBox(box);
                Meat(root, "HallPost", new Vector3(box.position.x, 0f, box.position.z), Vector3.back);
            }
            foreach (float x in new[] { -MeatHallHalfWidth, MeatHallHalfWidth })
                Meat(root, "HallPost", new Vector3(x, 0f, MeatHallZ), Vector3.back, new Vector3(1f, 0.92f, 0.8f));
            MeatRollGates(root, 4.1f, (0f, MeatHallZ, 6f, true));

            int i = 0;
            foreach (Transform column in MeatBoxes(d, "Column_"))
            {
                HideJunkBox(column);
                Meat(root, i++ % 2 == 0 ? "Column_A" : "Column_B", new Vector3(column.position.x, 0f, column.position.z), Vector3.back);
            }
            foreach (Transform t in d)
                if (t.name.StartsWith("Carcass_Hall"))
                    MeatCarcass(root, t);
            float[] posts = { 134.5f, 151.5f, 168f, 184.5f, 201f, 223f };
            MeatRail(root, supports, -MeatHallHalfWidth + 1.5f, 134f, 224f, 1, posts);
            MeatRail(root, supports, MeatHallHalfWidth - 1.5f, 134f, 224f, -1, posts);
            MeatPallets(root, d);
        }
    }
}
