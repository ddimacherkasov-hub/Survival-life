using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Нефтебазы (Raid_OilDepot): модели заборов, бензовозов, вагонов, резервуаров, труб, конторы, депо, насосной и бункера поверх кубиков.
    /// Кубики остаются невидимыми коллайдерами. Модели лежат в Environment/OilModels, а у того, что взрывается или движется
    /// (бочки, цистерны на рельсах, баки с кислотой, штурвалы, створка бункера), — внутри самого объекта. Чего раньше не было (столбики, рамы, мачты) — с коллайдерами в OilSupports.
    /// Исходники моделей и текстур — RaidProps/OilDepot. Генератор вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Oil Depot.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string PropsFolder = "Assets/_Project/Art/Models/Props/", OilFolder = PropsFolder + "OilDepot/";

        [MenuItem("Survival Life/Models/Dress Oil Depot")]
        public static void DressOilDepotInScene()
        {
            var scene = EditorSceneManager.OpenScene(OilDepotScenePath);
            int count = DressOilDepot(GameObject.Find("Environment").transform);
            PrebakeNavMesh(OilDepotScenePath); // стены стали тоньше, резервуары круглые
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Нефтебаза: моделей " + count + ".");
        }

        private static int DressOilDepot(Transform environment)
        {
            foreach (string old in new[] { "OilModels", "OilSupports", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("OilModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("OilSupports").transform;
            supports.SetParent(environment, false);

            DressOilFences(environment, root);
            DressOilLoading(environment, root, supports);
            DressOilRailway(environment, root, supports);
            DressOilAdmin(environment, root, supports);
            DressOilValves(environment, root, supports);
            DressOilFireStation(environment, root);
            DressOilTanks(environment, root, supports);
            DressOilBurning(environment, root, supports);
            DressOilPipes(environment, root);
            DressOilSludge(environment, root);
            DressOilPumps(environment, root, supports);
            DressOilBunker(environment, root);
            DressOilExtras(root, supports);
            DressOilStores(root, supports);
            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Barrel").ToList())
            {
                int hash = StableHash(t.position.ToString("F1"));
                OilInside(t, "Barrel_" + "AABC"[hash & 3], new Vector3(t.position.x, 0f, t.position.z), Quaternion.Euler(0f, 130f + (hash >> 3 & 127), 0f), false);
            }
            DressJunkStashCrates(environment);
            DressOilGround(environment, root); // земля, полы, лужи, наклейки (OilDepotGround.cs)
            DressOilLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        // ---------- Помощники ----------

        /// <summary>Модель в координатах карты. scale — в осях самой модели: x — вдоль, y — вверх, z — вглубь.</summary>
        private static GameObject Oil(Transform root, string id, Vector3 position, Quaternion rotation, Vector3? scale = null)
        {
            int slash = id.IndexOf('/'); // «Treatment/Div_A» — модель другой локации
            GameObject model = PlaceJunkModel(root, id.Substring(slash + 1), (slash < 0 ? OilFolder : PropsFolder) + id + ".prefab", Vector3.zero, Vector3.back);
            model.transform.SetPositionAndRotation(position, rotation);
            model.transform.localScale = scale ?? Vector3.one;
            return model;
        }

        private static GameObject Oil(Transform root, string id, Vector3 position, Vector3 facing, Vector3? scale = null)
            => Oil(root, id, position, Quaternion.LookRotation(facing), scale);

        /// <summary>Модель внутри объекта, который взрывается или движется: масштаб кубика компенсируется.</summary>
        private static void OilInside(Transform owner, string id, Vector3 position, Quaternion rotation, bool isStatic)
        {
            foreach (Transform old in owner.Cast<Transform>().Where(t => t.name.EndsWith(JunkModelSuffix)).ToList())
                Object.DestroyImmediate(old.gameObject);
            OilHide(owner);
            GameObject model = Oil(null, id, position, rotation);
            model.transform.SetParent(owner, true);
            if (!isStatic)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    t.gameObject.isStatic = false;
        }

        /// <summary>Прячет кубик вместе с кубиками внутри него; модели и ящики не трогает.</summary>
        private static void OilHide(Transform box)
        {
            HideJunkBox(box);
            foreach (Transform t in box)
                if (!t.name.EndsWith(JunkModelSuffix) && !t.GetComponent<LootContainer>())
                    OilHide(t);
        }

        /// <summary>Модель вместо кубика: стоит на земле под его центром.</summary>
        private static void OilSwap(Transform root, Transform box, string id, Vector3 facing, Vector3? scale = null)
        {
            OilHide(box);
            Oil(root, id, new Vector3(box.position.x, 0f, box.position.z), facing, scale);
        }

        /// <summary>Оставляет от коллайдера нижнюю часть: над низкой стенкой пролетают пули и видно врагов.</summary>
        private static void OilLow(Transform box, float height)
        {
            var c = box.GetComponent<BoxCollider>();
            float part = height / box.lossyScale.y;
            c.size = new Vector3(c.size.x, part, c.size.z);
            c.center = new Vector3(c.center.x, (part - 1f) * 0.5f, c.center.z);
        }

        /// <summary>Круглый коллайдер из повёрнутых коробок.</summary>
        private static void OilRound(Transform supports, Vector3 centre, float radius, float height)
        {
            const int n = 6;
            for (int i = 0; i < n; i++)
                HospSupport(supports, centre + Vector3.up * (height * 0.5f),
                    new Vector3(2f * radius * Mathf.Sin(Mathf.PI * 0.5f / n), height, 2f * radius * Mathf.Cos(Mathf.PI * 0.5f / n)), i * 180f / n);
        }

        /// <summary>
        /// Стена из секций поверх кубика. Камера видит только стороны −X и −Z, поэтому секции смотрят туда.
        /// depth — во сколько раз секция глубже обычной, shift — сдвиг вглубь (к +X или +Z), thickness 0 — коллайдер не менять.
        /// </summary>
        private static void OilWall(Transform root, Transform box, string[] kinds, float section, float modelHeight, float thickness, float depth = 1f, float shift = 0f)
        {
            Vector3 size = box.lossyScale, centre = box.position;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, ground = centre.y - size.y * 0.5f;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / section));
            var rng = new System.Random(StableHash(box.name + Mathf.RoundToInt(centre.x) + "_" + Mathf.RoundToInt(centre.z)));
            int kind = rng.Next(kinds.Length);
            for (int i = 0; i < n; i++)
            {
                float s = -length * 0.5f + length * (i + 0.5f) / n;
                kind = (kind + 1 + (kinds.Length > 2 ? rng.Next(kinds.Length - 1) : 0)) % kinds.Length;
                Oil(root, kinds[kind], new Vector3(centre.x + (alongX ? s : shift), ground, centre.z + (alongX ? shift : s)), alongX ? Vector3.back : Vector3.left,
                    new Vector3(length / (n * section), size.y / modelHeight, depth));
            }
            HideJunkBox(box);
            if (thickness > 0f)
                FitMeatBox(box, alongX ? 0f : thickness, 0f, alongX ? thickness : 0f);
        }

        /// <summary>Все куски стены prefix_N и столбы на концах; на углах, где столб уже стоит, второй не нужен.</summary>
        private static void OilWalls(Transform root, Transform district, string prefix, string[] kinds, float section, float modelHeight, float thickness,
            string post, float inset, List<Vector3> posts)
        {
            foreach (Transform box in MeatBoxes(district, prefix))
            {
                OilWall(root, box, kinds, section, modelHeight, thickness);
                bool alongX = box.lossyScale.x >= box.lossyScale.z;
                float half = (alongX ? box.lossyScale.x : box.lossyScale.z) * 0.5f - inset;
                foreach (float s in new[] { -half, half })
                {
                    var at = new Vector3(box.position.x + (alongX ? s : 0f), 0f, box.position.z + (alongX ? 0f : s));
                    if (Mathf.Abs(at.x) > OilHalfWidth - 1.2f || posts.Any(p => Mathf.Abs(p.x - at.x) < 1f && Mathf.Abs(p.z - at.z) < 1f))
                        continue;
                    posts.Add(at);
                    Oil(root, post, at, Vector3.back, new Vector3(1f, box.lossyScale.y / modelHeight, 1f));
                }
            }
        }

        /// <summary>Штурвал: модель лежит плашмя внутри вертящегося Wheel.</summary>
        private static void OilWheel(Transform wheel, string id) => OilInside(wheel, id, wheel.position, Quaternion.LookRotation(Vector3.back), false);

        private static readonly string[] OilDividers = { "Div_A", "Div_B", "Div_C", "Div_A", "Div_B" }, OilStreet = { "AdmE_A", "AdmE_B", "AdmE_C", "AdmE_A", "AdmE_D" },
            OilInner = { "AdmI_A", "AdmI_B", "AdmI_A", "AdmI_C" }, OilOffice = { "Off_A", "Off_B", "Off_C" };

        // ---------- Районы с юга на север ----------

        private static void DressOilFences(Transform environment, Transform root)
        {
            string[] slabs = { "Fence_A", "Fence_A", "Fence_B", "Fence_A", "Fence_A", "Fence_C", "Fence_A" };
            foreach (string side in new[] { "Fence_East", "Fence_West", "Fence_North" })
                OilWall(root, JunkChild(environment, side), slabs, 4f, 3f, 0.4f);
            // Юг: посередине закрытые ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.5f);
            const float gate = 4.1f;
            const int sections = 25;
            float step = (OilHalfWidth + 0.5f - gate) / sections;
            for (int i = 0; i < sections; i++)
                foreach (float side in new[] { -1f, 1f })
                    Oil(root, slabs[(i * 3 + (side > 0f ? 2 : 0)) % slabs.Length], new Vector3(side * (gate + step * (i + 0.5f)), 0f, south.position.z), Vector3.back, new Vector3(step / 4f, 1f, 1f));
            Oil(root, "MainGate", new Vector3(0f, 0f, south.position.z), Vector3.back);

            Transform dividers = JunkChild(environment, "Dividers");
            var posts = new List<Vector3>();
            foreach (string line in new[] { "Divider_Rail", "Divider_Admin", "Divider_Farm", "Divider_North", "Divider_Top" })
                OilWalls(root, dividers, line, OilDividers, 4f, 2.5f, 0.6f, "Div_P", 0.25f, posts);
        }

        /// <summary>Бензовоз из CreateFuelTanker: кабина — к −X самого объекта.</summary>
        private static void OilTanker(Transform root, Transform truck, string id)
        {
            OilHide(truck);
            Oil(root, id, truck.position, truck.rotation * Quaternion.LookRotation(Vector3.left));
        }

        private static void DressOilLoading(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Loading"), booth = JunkChild(d, "GuardBooth"), barrier = JunkChild(d, "Barrier"), scale = JunkChild(d, "Weighbridge");
            OilHide(booth);
            Oil(root, "Booth", booth.position, Vector3.back);
            foreach (Transform wall in MeatBoxes(booth, "Wall_"))
                if (wall.name != "Wall_1") // стёкла выбиты: стенка до пояса, глухая только северная
                    OilLow(wall, 1.05f);

            HideJunkBox(barrier);
            var at = new Vector3(barrier.position.x, 0f, barrier.position.z);
            Meat(root, "Barrier", at, Vector3.back);
            foreach ((float x, float w) in new[] { (-5f, 0.45f), (4.85f, 0.3f) })
                HospSupport(supports, at + new Vector3(x, 0.6f, 0f), new Vector3(w, 1.2f, w));
            HideJunkBox(scale);
            Meat(root, "Weighbridge", new Vector3(scale.position.x, 0f, scale.position.z), Vector3.back);

            Transform rack = JunkChild(d, "LoadingRack");
            HideJunkBox(JunkChild(rack, "Roof"));
            for (int i = 0; i < 5; i++)
            {
                foreach (string part in new[] { "Post_S_", "Post_N_", "Riser_" })
                    HideJunkBox(JunkChild(rack, part + i));
                Vector3 p = rack.position + new Vector3(-24f + i * 12f, 0f, 0f);
                Oil(root, "RackFrame", p, Vector3.back);
                Oil(root, "LoadArm", p, Vector3.back);
                HospSupport(supports, p + Vector3.up * 0.5f, new Vector3(3.5f, 1f, 1.4f));
                if (i < 4)
                    Oil(root, i % 2 == 0 ? "RackRoof_A" : "RackRoof_B", p + new Vector3(6f, 0f, 0f), Vector3.back);
            }
            OilTanker(root, JunkChild(rack, "Tanker_1"), "Tanker_A");
            OilTanker(root, JunkChild(rack, "Tanker_2"), "Tanker_B");
            OilTanker(root, JunkChild(d, "Tanker_3"), "Tanker_B");
        }

        private static void DressOilRailway(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Railway");
            foreach (Transform t in d)
                if (t.name == "Rail")
                    HideJunkBox(t);
            foreach (float z in new[] { -164f, -150f, -136f })
                for (int i = -13; i <= 13; i++) // путь уходит и за ограду
                    Oil(root, "Track", new Vector3(i * 10f, 0f, z), Vector3.back);
            int tank = 0, box = 0;
            foreach (Transform t in d)
            {
                var at = new Vector3(t.position.x, 0f, t.position.z);
                if (t.name.StartsWith("TankWagon_")) // рама остаётся после взрыва, цистерна пропадает вместе с TankCar
                {
                    foreach (string part in new[] { "Frame", "Bogie" })
                        foreach (Transform p in t.Cast<Transform>().Where(p => p.name == part))
                            HideJunkBox(p);
                    Oil(root, "WagFrame", at, Vector3.back);
                    HospSupport(supports, at + Vector3.up * 0.62f, new Vector3(11.3f, 1.24f, 2.2f));
                    OilInside(JunkChild(t, "TankCar"), ++tank % 3 == 0 ? "TankCar_B" : "TankCar_A", at, Quaternion.LookRotation(Vector3.back), false);
                }
                else if (t.name.StartsWith("Boxcar_"))
                {
                    OilSwap(root, t, ++box % 2 == 0 ? "Boxcar_A" : "Boxcar_B", Vector3.back);
                    HospSupport(supports, at + Vector3.up * 0.62f, new Vector3(11.3f, 1.24f, 2.2f));
                }
                else if (t.name.StartsWith("OpenBoxcar_")) // ближняя стенка сорвана с восточной половины: ящик внутри видно
                {
                    bool south = !t.Find("Wall_0");
                    OilHide(t);
                    Oil(root, south ? "Boxcar_OS" : "Boxcar_ON", at, Vector3.back);
                    HospSupport(supports, at + Vector3.up * 0.11f, new Vector3(10f, 0.22f, 2.8f)); // пол вагона
                    if (south)
                        OilLow(JunkChild(t, "Wall_0_a"), 0.8f);
                    else
                    {
                        var near = JunkChild(t, "Wall_0").GetComponent<BoxCollider>();
                        near.size = new Vector3(0.5f, 1f, 1f);
                        near.center = new Vector3(-0.25f, 0f, 0f);
                        HospSupport(supports, at + new Vector3(2.5f, 0.5f, -1.4f), new Vector3(5f, 1f, 0.3f));
                    }
                    foreach (LootContainer crate in t.GetComponentsInChildren<LootContainer>(true))
                        crate.transform.position = new Vector3(crate.transform.position.x, 0.72f, crate.transform.position.z);
                }
            }
        }

        private static void DressOilAdmin(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Admin");
            var posts = new List<Vector3>();
            OilWalls(root, d, "Adm_S", OilStreet, 4f, 3.6f, 0.7f, "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_W", OilStreet, 4f, 3.6f, 0.7f, "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_N", OilInner, 4f, 3.6f, 0.7f, "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_E", OilInner, 4f, 3.6f, 0.7f, "AdmJamb", 0.2f, posts);
            const float corridor = -98f, south = -120f, north = -76f, west = -76f, east = -22f;
            Oil(root, "AdmBeam", new Vector3(west, 0f, corridor), Vector3.left);
            Oil(root, "AdmBeam", new Vector3(east, 0f, corridor), Vector3.left);
            // Проёмы на юг и север упираются в стены кабинетов — это заколоченные двери
            foreach (var at in new[] { new Vector3(-50f, 0f, south), new Vector3(-40f, 0f, north) })
            {
                Oil(root, "AdmBeam", at, Vector3.back);
                Oil(root, "AdmShut", at, Vector3.back);
                HospSupport(supports, at + Vector3.up * 1.8f, new Vector3(3f, 3.6f, 0.5f));
            }

            var corners = new List<Vector3>();
            foreach (Transform room in d)
            {
                if (!room.name.StartsWith("Office_"))
                    continue;
                bool isSouth = room.position.z < corridor;
                Transform right = JunkChild(room, "Wall_3");
                bool last = right.position.x > east - 1.5f;
                foreach (Transform wall in MeatBoxes(room, "Wall_"))
                    HideJunkBox(wall);
                // Видны только стена с дверью в коридор и восточная: остальные закрыты соседней стеной вплотную
                Transform[] door = { JunkChild(room, isSouth ? "Wall_1_a" : "Wall_0_a"), JunkChild(room, isSouth ? "Wall_1_b" : "Wall_0_b") };
                foreach (Transform wall in door)
                    OilWall(root, wall, OilOffice, 4f, 3.3f, 0.34f);
                var gap = new Vector3((door[0].position.x + door[1].position.x) * 0.5f, 0f, door[0].position.z);
                Oil(root, "OffDoor", gap, Vector3.back);
                if (last)
                    right.GetComponent<BoxCollider>().enabled = false; // здесь видна стена самого здания
                else
                    OilWall(root, right, OilOffice, 4f, 3.3f, 0f, 1.6f, 0.1f);
                if (!isSouth)
                    JunkChild(room, "Wall_1").GetComponent<BoxCollider>().enabled = false;
                float left = JunkChild(room, "Wall_2").position.x, x = right.position.x + 0.1f;
                corners.Add(new Vector3(last ? right.position.x + 0.15f : x, 0f, gap.z));
                if (left < west + 1.5f)
                    corners.Add(new Vector3(left - 0.05f, 0f, gap.z));
                if (!last && !isSouth)
                    corners.Add(new Vector3(x, 0f, north - 0.4f));

                Transform desk = JunkChild(room, "Desk"), cabinet = JunkChild(room, "Cabinet");
                OilSwap(root, desk, "Desk", Vector3.back);
                OilSwap(root, cabinet, "Cabinet", Vector3.left);
            }
            foreach (Vector3 at in corners)
                Oil(root, "OffPost", at, Vector3.back, new Vector3(1.2f, 1f, 1f));
            HospCars(root, JunkChild(environment, "Yard"));
        }

        private static void DressOilValves(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "ValveYard"), valve = JunkChild(d, "MainValve"), line = JunkChild(environment, "MainPipeline");
            OilWalls(root, d, "VY_", OilDividers, 4f, 2.5f, 0.6f, "Div_P", 0.25f, new List<Vector3>());
            for (int i = 0; i < 3; i++)
                OilSwap(root, JunkChild(d, "Manifold_" + i), "Manifold", Vector3.back);
            OilSwap(root, JunkChild(valve, "Body"), "MainValve", Vector3.back);
            OilWheel(JunkChild(valve, "Wheel"), "MainWheel");

            // Магистраль: труба вдоль западной ограды, поворот и через север к бункеру; с обоих концов уходит в землю
            const float edgeX = -101.5f, northZ = 212f, bend = 2.5f;
            OilHide(line);
            Oil(root, "MainRise", new Vector3(edgeX, 0f, -100f), Vector3.left);
            Oil(root, "MainBend", new Vector3(edgeX, 0f, northZ), Vector3.right);
            Oil(root, "MainLink", new Vector3(edgeX + bend + 2.25f, 0f, northZ), Vector3.back);
            Oil(root, "MainRise", new Vector3(62.5f, 0f, northZ), Vector3.back);
            foreach (Transform t in line)
                if (t.name == "Support")
                {
                    bool alongZ = Mathf.Abs(t.position.x - edgeX) < 0.1f;
                    float length = 14f;
                    if (alongZ && t.position.z > northZ - 10f) // последний пролёт короче: дальше поворот
                    {
                        length = northZ - bend - 197f;
                        t.position = new Vector3(edgeX, t.position.y, 197f + length * 0.5f);
                    }
                    Oil(root, "MainPipe", new Vector3(t.position.x, 0f, t.position.z), alongZ ? Vector3.left : Vector3.back, new Vector3(length / 14f, 1f, 1f));
                }
            foreach (var at in new[] { new Vector3(edgeX, 1.6f, -100f), new Vector3(62.5f, 1.6f, northZ), new Vector3(edgeX, 1.6f, northZ) })
                HospSupport(supports, at, new Vector3(1.1f, 3.2f, 1.1f));
        }

        private static void DressOilFireStation(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "FireStation"), barracks = JunkChild(d, "Barracks");
            string[] outside = { "FGar_A", "FGar_B" }, inside = { "FGarI_A", "FGarI_B" };
            var posts = new List<Vector3>();
            OilWalls(root, d, "Garage_S", outside, 4f, 5f, 0.7f, "FJamb", 0.25f, posts);
            OilWalls(root, d, "Garage_W", outside, 4f, 5f, 0.7f, "FJamb", 0.25f, posts);
            OilWalls(root, d, "Garage_N", inside, 4f, 5f, 0.7f, "FJamb", 0.25f, posts);
            OilWalls(root, d, "Garage_E", inside, 4f, 5f, 0.7f, "FJamb", 0.25f, posts);
            foreach (float x in new[] { 30f, 43f, 56f })
                Oil(root, "FGate", new Vector3(x, 0f, -120f), Vector3.back);
            foreach (string truck in new[] { "FireTruck_1", "FireTruck_2" })
            {
                Transform t = JunkChild(d, truck);
                OilHide(t);
                Oil(root, "FireTruck", t.position, t.rotation * Quaternion.LookRotation(Vector3.back));
            }
            OilSwap(root, JunkChild(d, "HoseRack"), "HoseRack", Vector3.back);
            OilSwap(root, JunkChild(d, "DrillTower"), "DrillTower", Vector3.back);

            foreach (Transform wall in MeatBoxes(barracks, "Wall_"))
            {
                bool seenOutside = wall.name == "Wall_0" || wall.name == "Wall_2";
                OilWall(root, wall, seenOutside ? new[] { "BarE_A", "BarE_B" } : OilInner, 4f, seenOutside ? 3.4f : 3.6f, 0.42f, seenOutside ? 1f : 0.75f);
            }
            var ends = new List<Vector3>();
            foreach (float x in new[] { -13f, 13f })
                foreach (float z in new[] { -8f, 8f })
                    ends.Add(new Vector3(x, 0f, z));
            ends.Add(new Vector3(-1.7f, 0f, 8f));
            ends.Add(new Vector3(1.7f, 0f, 8f));
            foreach (Vector3 at in ends)
                Oil(root, "FJamb", barracks.position + at, Vector3.back, new Vector3(0.85f, 0.69f, 0.72f));
            for (int i = 0; i < 4; i++)
                OilSwap(root, JunkChild(barracks, "Bunk_" + i), "Bunk", Vector3.left);
        }

        private static void DressOilTanks(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "TankFarm");
            const string kinds = "ABBAABABCCAB"; // ряды с юга на север; два сгоревших — у горящего участка
            void At(Vector3 centre, float angle, float radius, Vector3 size) // коробка у стенки: angle — от +X против часовой, как в исходнике модели
            {
                var side = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
                HospSupport(supports, centre + side * radius + Vector3.up * (size.y * 0.5f), size, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 12; i++)
            {
                Transform tank = JunkChild(d, "Tank_" + (i + 1)), dike = JunkChild(d, "Dike_" + (i + 1)), shell = JunkChild(tank, "Shell");
                OilHide(tank);
                Oil(root, "Tank_" + kinds[i], tank.position, Vector3.back);
                shell.GetComponent<BoxCollider>().size = new Vector3(0.7f, 2f, 0.7f); // углы прежней коробки торчали из круглой стенки
                OilRound(supports, tank.position, 7.1f, 10f);
                if (kinds[i] == 'A')
                {
                    At(tank.position, 299f, 7.75f, new Vector3(2.8f, 2.1f, 1.3f)); // низ лестницы
                    At(tank.position, 262f, 7.5f, new Vector3(0.7f, 0.9f, 1.2f));  // патрубок
                }
                else
                {
                    At(tank.position, 194f, 7.8f, new Vector3(0.9f, 1.1f, 1.6f));
                    if (kinds[i] == 'B')
                        At(tank.position, 290f, 7.5f, new Vector3(0.7f, 0.9f, 1.2f));
                }

                float x = 12f, z = 12f;
                foreach (Transform wall in MeatBoxes(dike, "Wall_"))
                {
                    OilWall(root, wall, new[] { "Dike_A", "Dike_A", "Dike_B" }, 5f, 1f, 0.46f);
                    if (!wall.name.EndsWith("_a") && !wall.name.EndsWith("_b"))
                        continue;
                    Vector3 end = wall.position + new Vector3(0f, 0f, wall.name.EndsWith("_a") ? -1f : 1f) * (wall.lossyScale.z * 0.5f - 0.2f);
                    Oil(root, "DikeCorner", new Vector3(end.x, 0f, end.z), Vector3.back);
                }
                foreach (float dx in new[] { -x, x })
                    foreach (float dz in new[] { -z, z })
                        Oil(root, "DikeCorner", tank.position + new Vector3(dx, 0f, dz), Vector3.back);
            }
            foreach (Transform box in MeatBoxes(d, "PipeRack_"))
                OilWall(root, box, new[] { "RackPipe" }, 9f, 1.2f, 1.1f);
            foreach (float z in new[] { -31f, 4f })
            {
                Oil(root, "Arch10", new Vector3(0f, 0f, z), Vector3.back);
                foreach (float x in new[] { -95f, -53f, 53f, 95f })
                    Oil(root, "Arch6", new Vector3(x, 0f, z), Vector3.back);
            }
            OilTrough(root, JunkChild(d, "Trough_Farm"));
        }

        /// <summary>Лоток с вентилем: жёлоб из секций по 4 м, вентиль со штурвалом.</summary>
        private static void OilTrough(Transform root, Transform trough)
        {
            Transform channel = JunkChild(trough, "Channel"), valve = JunkChild(trough, "TroughValve");
            HideJunkBox(channel);
            Vector3 size = channel.lossyScale, c = channel.position;
            bool alongX = size.x > size.z;
            float length = Mathf.Max(size.x, size.z);
            int n = Mathf.RoundToInt(length / 4f);
            for (int i = 0; i < n; i++)
            {
                float s = -length * 0.5f + length * (i + 0.5f) / n;
                Oil(root, "Trough", new Vector3(c.x + (alongX ? s : 0f), 0f, c.z + (alongX ? 0f : s)), alongX ? Vector3.back : Vector3.left, new Vector3(length / (n * 4f), 1f, 1f));
            }
            OilSwap(root, JunkChild(valve, "Pipe"), "TroughValve", Vector3.back);
            OilWheel(JunkChild(valve, "Wheel"), "SmallWheel");
        }

        private static void DressOilBurning(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Burning"), flare = JunkChild(d, "FlareStack");
            HideJunkBox(JunkChild(d, "Scorched"));
            for (int i = 0; i < 6; i++)
            {
                Transform pipe = JunkChild(d, "BrokenPipe_" + i);
                HideJunkBox(pipe);
                Oil(root, i % 2 == 0 ? "BrokenPipe_A" : "BrokenPipe_B", new Vector3(pipe.position.x, 0f, pipe.position.z), pipe.rotation * Quaternion.LookRotation(Vector3.left));
            }
            OilTanker(root, JunkChild(d, "BurntTanker"), "Tanker_Burnt");
            OilSwap(root, JunkChild(d, "Debris_1"), "Debris_A", Vector3.back);
            OilSwap(root, JunkChild(d, "Debris_2"), "Debris_B", Vector3.back);

            OilHide(flare);
            Oil(root, "Flare", flare.position, Vector3.back);
            foreach (float a in new[] { 200f, 250f, 320f, 80f, 140f }) // якоря растяжек
                HospSupport(supports, flare.position + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 3.4f, 0.2f, Mathf.Sin(a * Mathf.Deg2Rad) * 3.4f), new Vector3(0.5f, 0.4f, 0.5f), 90f - a);
            OilFlame(root, flare.position + Vector3.up * 16.2f);
        }

        /// <summary>Живое пламя на верху факела: частицы из FX_Fire, но горят всегда и крупнее.</summary>
        private static void OilFlame(Transform root, Vector3 position, float size = 1.7f, float radius = 0.6f, float rate = 2.2f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Effects/FX_Fire.prefab");
            if (!prefab)
                return;
            GameObject fire = Object.Instantiate(prefab, root);
            fire.name = "FlareFire";
            fire.transform.SetPositionAndRotation(position, Quaternion.identity);
            Object.DestroyImmediate(fire.GetComponent<SurvivalLife.Combat.FireArea>());
            foreach (Light glow in fire.GetComponentsInChildren<Light>(true))
                Object.DestroyImmediate(glow.gameObject == fire ? glow : (Object)glow.gameObject);
            foreach (ParticleSystem part in fire.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = part.main;
                var shape = part.shape;
                var emission = part.emission;
                bool burn = part.name.ToLowerInvariant().Contains("scorch") || !main.loop;
                main.playOnAwake = !burn;
                if (burn)
                    continue;
                if (main.startSize3D)
                {
                    main.startSizeXMultiplier *= size;
                    main.startSizeYMultiplier *= size;
                }
                else
                {
                    main.startSizeMultiplier *= size;
                }
                main.startSpeedMultiplier *= size > 1f ? 1.5f : size;
                shape.radius = radius;
                emission.rateOverTimeMultiplier *= rate;
            }
        }

        private static void DressOilPipes(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "PipeRacks");
            foreach (Transform t in d)
                if (t.name == "Support")
                    OilSwap(root, t, "HighRack", Vector3.left);
                else if (t.name == "OverheadPipes")
                    HideJunkBox(t);
                else if (t.name.StartsWith("LowPipe_"))
                    OilLowPipe(root, t);
            OilTrough(root, JunkChild(d, "Trough_Pipes"));
        }

        /// <summary>Труба на опорах вместо длинного кубика, на среднем стыке — задвижка.</summary>
        private static void OilLowPipe(Transform root, Transform box)
        {
            OilWall(root, box, new[] { "LowPipe" }, 5f, 1.2f, 0f);
            float length = box.lossyScale.x, x = length > 12f ? -length / 6f : 0f;
            Oil(root, "PipeValve", new Vector3(box.position.x + x, 0f, box.position.z), Vector3.back);
        }

        private static void DressOilSludge(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Sludge");
            foreach (Transform rim in d)
                if (rim.name == "PondRim")
                    foreach (Transform wall in MeatBoxes(rim, "Wall_"))
                        OilWall(root, wall, new[] { "Rim_A", "Rim_A", "Rim_B" }, 2f, 0.4f, 0f);
            OilSwap(root, JunkChild(d, "PumpSkid"), "Pump", Vector3.back);
        }

        private static void DressOilPumps(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "PumpStation"), house = JunkChild(d, "PumpHouse");
            var posts = new List<Vector3>();
            foreach (string side in new[] { "ArenaFence_S", "ArenaFence_W", "ArenaFence_N", "ArenaFence_E" })
                OilWalls(root, d, side, new[] { "Arena_A", "Arena_B" }, 4f, 3f, 0.6f, "Arena_P", 0.4f, posts);
            OilSwap(root, house, "PumpHouse", Vector3.back);
            HospSupport(supports, new Vector3(house.position.x - 3.75f, 0.5f, house.position.z - 4.4f), new Vector3(1.3f, 1f, 0.9f)); // трубы у стены
            OilSwap(root, JunkChild(d, "Pump_1"), "Pump", Vector3.back);
            OilSwap(root, JunkChild(d, "Pump_2"), "Pump", Vector3.back);
            OilLowPipe(root, JunkChild(d, "ArenaPipe"));
            for (int i = 1; i <= 3; i++)
            {
                Transform tank = JunkChild(d, "AcidTank_" + i);
                OilInside(JunkChild(tank, "Shell"), "AcidTank", tank.position, Quaternion.LookRotation(Vector3.back), false);
            }
        }

        private static void DressOilBunker(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Bunker"), gate = JunkChild(d, "StashGate"), pipe = JunkChild(d, "BrokenMain");
            foreach (string side in new[] { "StashWall_S", "StashWall_W_S", "StashWall_W_N" })
                OilWall(root, JunkChild(d, side), new[] { "BunkE_A", "BunkE_B", "BunkE_C", "BunkE_B" }, 4f, 3.5f, 0f);
            foreach (string side in new[] { "StashWall_N", "StashWall_E" })
                OilWall(root, JunkChild(d, side), new[] { "BunkI_A", "BunkI_A", "BunkI_B" }, 4f, 3.5f, 0f);
            foreach (float x in new[] { 44f, OilHalfWidth - 3f })
                foreach (float z in new[] { 128f, 214f })
                    Oil(root, "BunkPost", new Vector3(x, 0f, z), Vector3.back);
            Oil(root, "BunkGate", gate.position, Vector3.left);
            OilInside(JunkChild(gate, "Door"), "BunkDoor", gate.position, Quaternion.LookRotation(Vector3.left), false);
            OilSwap(root, JunkChild(d, "Block_1"), "BunkBlock", Vector3.back);
            OilSwap(root, JunkChild(d, "Block_2"), "BunkBlock", Vector3.back);
            OilSwap(root, JunkChild(d, "Block_3"), "BunkBlock", Vector3.left, new Vector3(1.25f, 1f, 1f));
            HideJunkBox(pipe);
            Oil(root, "BrokenPipe_A", new Vector3(pipe.position.x, 0f, pipe.position.z), pipe.rotation * Quaternion.LookRotation(Vector3.back), new Vector3(6f / 7f, 1f, 1f));
        }

        /// <summary>Чего раньше не было: мачты освещения вдоль проездов и пожарные щиты.</summary>
        private static void DressOilExtras(Transform root, Transform supports)
        {
            foreach (var (x, z) in new[]
                     {
                         (-8f, -208f), (-9f, -181f), (9.5f, -157f), (-9.5f, -143f), (-8f, -121f), (8f, -98f), (-8f, -76f), (10f, -46f), (-10f, -18f), (10f, 16f), (-8f, 40f), (-46f, -20f), (54f, -20f),
                         (24f, 120f), (24f, 150f), (24f, 196f), (-68f, 140f), (-68f, 190f), (0f, 128f), (-60f, 176f), (62f, 82f), (92f, 112f), (20f, -186f), (82f, -204f), (-46f, -186f), (96f, -92f),
                     })
            {
                Oil(root, "LampMast", new Vector3(x, 0f, z), Vector3.back);
                HospSupport(supports, new Vector3(x, 1f, z), new Vector3(0.55f, 2f, 0.55f));
            }
            foreach (var (x, z) in new[] { (-17f, -40f), (17f, -8f), (-17f, 28f), (24f, -190f), (18f, -76f), (-24f, 121.5f), (-3f, 131f), (30f, 122f) })
            {
                Oil(root, "FirePoint", new Vector3(x, 0f, z), Vector3.back);
                HospSupport(supports, new Vector3(x, 1f, z - 0.25f), new Vector3(2f, 2f, 0.8f));
            }
        }

        /// <summary>Обстановка пустых помещений: стеллажи и погрузчик в бункере, койки и шкафчики в казарме, поддоны на площадке налива.</summary>
        private static void DressOilStores(Transform root, Transform supports)
        {
            const float bay = 2.7f;
            void Racks(float x, float z, int count, bool alongX) // от ближнего к камере торца
            {
                for (int i = 0; i < count; i++)
                {
                    float s = bay * (i + 0.5f);
                    Meat(root, "Rack_" + "CBACBCAB"[(i + (alongX ? 0 : 3)) & 7], alongX ? new Vector3(x + s, 0f, z) : new Vector3(x, 0f, z + s), alongX ? Vector3.back : Vector3.left);
                }
                float length = bay * count;
                Meat(root, "RackEnd", new Vector3(x, 0f, z), alongX ? Vector3.forward : Vector3.left);
                HospSupport(supports, alongX ? new Vector3(x + length * 0.5f, 1.6f, z) : new Vector3(x, 1.6f, z + length * 0.5f), alongX ? new Vector3(length, 3.2f, 1.2f) : new Vector3(1.2f, 3.2f, length));
            }
            Racks(68f, 212.5f, 6, true);
            Racks(100.2f, 148f, 5, false);
            Racks(100.2f, 178f, 5, false);
            Meat(root, "Forklift", new Vector3(64.4f, 0f, 208.6f), Quaternion.Euler(0f, 200f, 0f));
            HospSupport(supports, new Vector3(64.4f, 0.9f, 208.6f), new Vector3(1.4f, 1.8f, 2.6f), 20f);
            foreach (var (x, z, kind) in new[]
                     {
                         (65.4f, 212.2f, "Pallets_A"), (86.6f, 209.2f, "Pallets_B"), (99.4f, 145.4f, "Pallets_A"), (97.2f, 163.4f, "Pallets_B"), (99.4f, 164.6f, "Pallets_A"), (99.4f, 193.6f, "Pallets_B"),
                         (-97.6f, -184f, "Pallets_B"), (-97.6f, -186.2f, "Pallets_A"), (-95f, -184.6f, "Pallets_B"), (-20f, -179.2f, "Pallets_B"), (-22.6f, -179f, "Pallets_A"), (20f, -179f, "Pallets_B"),
                     })
            {
                var at = new Vector3(x, 0f, z);
                Meat(root, kind, at, Vector3.back);
                HospSupport(supports, at + Vector3.up * 0.6f, new Vector3(2f, 1.2f, 1.6f));
            }
            foreach (var (x, z) in new[] { (71.6f, -103.6f), (74.2f, -103.6f), (76.8f, -103.6f), (84.4f, -103.6f) }) // казарма, у дальней стены
            {
                Oil(root, "Bunk", new Vector3(x, 0f, z), Vector3.back);
                HospSupport(supports, new Vector3(x, 0.45f, z), new Vector3(1f, 0.9f, 2f));
            }
            foreach (float z in new[] { -108.4f, -110.9f, -113.4f })
            {
                Meat(root, "Lockers", new Vector3(92f, 0f, z), Vector3.forward);
                HospSupport(supports, new Vector3(92f, 1f, z), new Vector3(1f, 2f, 2.4f));
            }
        }
    }
}
