using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Старого карьера (Raid_RaiderCamp): скалы, техника, вышки, вагончики рейдеров, склад взрывчатки, дробилка, столовая, штаб и хранилище
    /// поверх кубиков. Кубики остаются невидимыми коллайдерами. Модели лежат в Environment/QuarryModels, а у того, что взрывается, ломается или движется
    /// (взрывчатка, бочки, сирены, ремни, украденное, створка хранилища), — внутри самого объекта. Чего раньше не было — с коллайдерами в QuarrySupports.
    /// Помощники (Oil, OilWall, OilWalls...) — из OilDepotModels.cs. Исходники — RaidProps/Quarry. Генератор вызывает это сам;
    /// для готовой сцены — меню Survival Life → Models → Dress Raider Camp.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string Qr = "Quarry/", QuarryFolder = PropsFolder + Qr;

        [MenuItem("Survival Life/Models/Dress Raider Camp")]
        public static void DressQuarryInScene()
        {
            var scene = EditorSceneManager.OpenScene(QuarryScenePath);
            int count = DressQuarry(GameObject.Find("Environment").transform);
            PrebakeNavMesh(QuarryScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Карьер: моделей " + count + ".");
        }

        private static int DressQuarry(Transform environment)
        {
            foreach (string old in new[] { "QuarryModels", "QuarrySupports", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("QuarryModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("QuarrySupports").transform;
            supports.SetParent(environment, false);

            DressQuarryCliffs(environment, root);
            DressQuarryRoad(environment, root);
            DressQuarryCheckpoint(environment, root);
            DressQuarryMachinery(environment, root);
            DressQuarryExplosives(environment, root);
            DressQuarryCrusher(environment, root);
            DressQuarryCamp(environment, root);
            DressQuarryLedges(environment, root);
            DressQuarryHeadquarters(environment, root);
            foreach (Transform t in environment.GetComponentsInChildren<Transform>(true).ToList())
                if (!t)
                    continue; // прежняя модель внутри сирены уже убрана
                else if (t.name == "Watchtower")
                    DressQuarryTower(root, t);
                else if (t.name == "SandbagPost")
                    foreach (Transform bags in t.Cast<Transform>().ToList())
                        QuarryBags(root, bags);
                else if (t.GetComponent<CampSiren>())
                    DressQuarrySiren(t);
            // Скалы не повторяются: через одну зеркальные, высота гуляет
            foreach (Transform t in root)
                if (new[] { "Cliff_", "Rim_", "Ridge_", "Ledge_" }.Any(t.name.StartsWith))
                {
                    int h = StableHash(t.position.ToString("F1"));
                    t.localScale = Vector3.Scale(t.localScale, new Vector3((h >> 3) % 2 == 0 ? 1.03f : -1.03f, 0.90f + (h >> 5) % 9 * 0.025f, 1f));
                }
            DressQuarryExtras(root);
            QuarrySolids(root, supports);
            DressJunkStashCrates(environment);
            DressQuarryGround(environment, root); // земля, полы, наклейки (QuarryGround.cs)
            DressQuarryLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        // ---------- Помощники ----------

        private static string[] QuarryKinds(params string[] ids) => ids.Select(id => Qr + id).ToArray();

        private static GameObject QuarryModel(Transform root, string id, float x, float z, float yaw = 180f, Vector3? scale = null)
            => Oil(root, Qr + id, new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), scale);

        /// <summary>
        /// Что в моделях мешает пройти помимо старых кубиков: середина x, y и размеры по осям исходника (y — вглубь, от камеры), высота.
        /// </summary>
        private static (float x, float y, float sx, float sy, float height)[] QuarrySolid(string id)
        {
            switch (id)
            {
                case "Searchlight": return new[] { (0f, 0f, 0.9f, 0.9f, 0.4f) };
                case "MessTable": return new[] { (0f, -0.82f, 3.3f, 0.3f, 0.5f), (0f, 0.82f, 3.3f, 0.3f, 0.5f) };
                case "BossDesk": return new[] { (0f, 1.36f, 1.25f, 0.8f, 1.6f) };
                case "HqPart": return new[] { (3.7f, -0.33f, 1f, 0.42f, 0.95f) };
                case "Generator": return new[] { (1.75f, 0.3f, 0.35f, 0.25f, 0.4f) };
                case "StolenStash": return new[] { (0.68f, -0.03f, 0.55f, 1f, 0.7f) };
                case "CantE_A": return new[] { (-1.05f, -0.34f, 1f, 0.36f, 0.5f) };
                case "CantE_C": return new[] { (1.2f, -0.48f, 0.56f, 0.56f, 0.85f) };
                case "Trailer_A": return new[] { (-0.2f, -1.72f, 1f, 0.55f, 0.35f), (3.05f, -1.65f, 0.26f, 0.26f, 1.2f) };
                case "Trailer_B": return new[] { (2.3f, -1.72f, 1f, 0.55f, 0.35f), (-3f, -1.82f, 0.56f, 0.56f, 0.55f), (-2.3f, -1.85f, 0.56f, 0.56f, 0.85f) };
                case "Trailer_C": return new[] { (-2.4f, -1.72f, 1f, 0.55f, 0.35f), (1.2f, -1.75f, 1.7f, 0.42f, 0.35f) };
                case "TrailerS_A": return new[] { (2.55f, 0.62f, 2f, 0.88f, 1.8f), (2.65f, -1.05f, 1.1f, 0.62f, 0.8f), (-3f, 1.05f, 0.62f, 0.62f, 2f), (-2.75f, -2.02f, 0.56f, 0.56f, 0.85f) };
                case "TrailerN_A":
                case "TrailerN_B": return new[] { (-2.55f, 0.62f, 2f, 0.88f, 1.8f), (-2.65f, -0.95f, 1.1f, 0.62f, 0.8f), (3f, -1.05f, 0.62f, 0.62f, 2f), (2.75f, -2.02f, 0.56f, 0.56f, 0.85f) };
                case "DrillRig": return new[] { (0f, -0.3f, 1.8f, 2.9f, 2.4f) };
                case "Compressor": return new[] { (0f, 0f, 1.5f, 2.3f, 1.7f) };
                case "Reel": return new[] { (0f, 0f, 1.6f, 0.9f, 1.5f) };
                case "Hedgehog": return new[] { (0f, 0f, 1.2f, 1.2f, 1.2f) };
                case "Spikes": return new[] { (0f, 0f, 3f, 0.9f, 1.1f) };
                case "RaidFlag": return new[] { (0f, 0f, 0.7f, 0.7f, 2.2f) };
                case "Totem": return new[] { (0f, 0f, 0.86f, 0.86f, 2.2f) };
                case "Detonator": return new[] { (0f, 0f, 0.72f, 0.72f, 1.2f), (-0.75f, 0.1f, 0.42f, 0.42f, 0.36f) };
                case "Sacks": return new[] { (0f, -0.1f, 1.6f, 1.1f, 0.66f) };
                case "FieldStove": return new[] { (0f, 0f, 2.1f, 1.1f, 1.3f) };
                case "WashStand": return new[] { (0f, 0f, 2f, 0.7f, 1.8f), (1.35f, -0.1f, 0.5f, 0.5f, 0.4f) };
                case "GunRack": return new[] { (0f, -0.05f, 2.3f, 0.62f, 1.7f) };
                case "Firewood": return new[] { (0f, 0.1f, 2.3f, 0.95f, 1f), (1.75f, -0.3f, 0.56f, 0.56f, 0.6f) };
                case "Cart_A":
                case "Cart_B": return new[] { (0f, 0f, 1.6f, 1.02f, 1.1f) };
                case "Toilet": return new[] { (0f, 0f, 1.4f, 1.45f, 2.2f) };
                case "WaterTank": return new[] { (0f, 0f, 2.2f, 1.75f, 2.8f), (0.9f, -0.95f, 0.42f, 0.42f, 0.4f) };
                case "Tyres": return new[] { (0f, 0.05f, 1.9f, 0.95f, 0.95f), (0f, -0.76f, 0.9f, 0.9f, 0.5f), (1.2f, -0.35f, 0.7f, 0.9f, 0.7f) };
                case "Pipes": return new[] { (0f, 0f, 3.8f, 1.95f, 1.1f) };
                case "FireDrum": return new[] { (0f, 0f, 0.6f, 0.6f, 0.9f) };
                case "Conveyor": return new[] { (-3.5f, 0f, 4.1f, 1.3f, 1.8f), (-1.2f, 0f, 0.4f, 1.8f, 2f), (2.9f, 0f, 1.7f, 1.8f, 2.4f), (5.9f, 0f, 3f, 3f, 1.3f) };
                case "Boulder_A": return new[] { (0f, 0f, 1.75f, 1.4f, 1.3f) };
                case "Boulder_B": return new[] { (0.25f, -0.05f, 1.75f, 1.3f, 1f) };
                case "Blocks_A": return new[] { (0f, 0f, 2.3f, 1.5f, 0.9f) };
                case "Blocks_B": return new[] { (0f, 0f, 2.3f, 1.5f, 1.7f) };
                default: return null;
            }
        }

        private static void QuarrySolids(Transform root, Transform supports)
        {
            foreach (Transform t in root)
            {
                var solid = t.name.EndsWith(JunkModelSuffix) ? QuarrySolid(t.name.Substring(0, t.name.Length - JunkModelSuffix.Length)) : null;
                if (solid == null)
                    continue;
                foreach (var (x, y, sx, sy, height) in solid)
                    HospSupport(supports, t.position + t.rotation * Vector3.Scale(new Vector3(-x, height * 0.5f, -y), t.localScale), Vector3.Scale(new Vector3(sx, height, sy), t.localScale), t.eulerAngles.y);
            }
        }

        /// <summary>
        /// Комната из CreateRoomWalls: юг и запад видны снаружи, север и восток — изнутри, по углам столбы, в проёме косяк.
        /// inner — толщина коллайдера внутренних стен вместе с полками и столами вдоль них.
        /// </summary>
        private static void QuarryRoom(Transform root, Transform room, string[] outside, string[] inside, float section, float modelHeight, string post, string door, float opening, float inner)
        {
            float x = 0f, z = 0f, height = 0f;
            for (int side = 0; side < 4; side++)
            {
                List<Transform> boxes = MeatBoxes(room, "Wall_" + side);
                bool alongX = side < 2;
                Vector3 centre = (boxes[0].position + boxes[boxes.Count - 1].position) * 0.5f, size = boxes[0].lossyScale;
                height = size.y;
                if (alongX) z = Mathf.Abs(centre.z - room.position.z);
                else x = Mathf.Abs(centre.x - room.position.x);
                if (boxes.Count == 2)
                {
                    float gap = Vector3.Distance(boxes[0].position, boxes[1].position) - (alongX ? size.x : size.z);
                    Oil(root, Qr + door, new Vector3(centre.x, 0f, centre.z), alongX ? Vector3.back : Vector3.left, new Vector3(gap / opening, 1f, 1f));
                }
                foreach (Transform box in boxes)
                    OilWall(root, box, side % 2 == 0 ? outside : inside, section, modelHeight, side % 2 == 0 ? 0f : inner);
            }
            foreach (float px in new[] { -x, x })
                foreach (float pz in new[] { -z, z })
                    Oil(root, Qr + post, new Vector3(room.position.x + px, 0f, room.position.z + pz), Vector3.back, new Vector3(1f, height / modelHeight, 1f));
        }

        /// <summary>Мешки вдоль кубика любой длины: торцы по метру, между ними секции, чуть растянутые.</summary>
        private static void QuarryBags(Transform root, Transform wall)
        {
            HideJunkBox(wall);
            bool alongX = wall.lossyScale.x >= wall.lossyScale.z;
            float length = Mathf.Max(wall.lossyScale.x, wall.lossyScale.z), middle = length - 2f;
            var run = new GameObject("Bags").transform;
            run.SetParent(root, false);
            run.position = new Vector3(wall.position.x, 0f, wall.position.z);
            run.rotation = Quaternion.LookRotation(alongX ? Vector3.back : Vector3.left);
            string[] ids = { "A", "Wire", "B", "Sheet", "Torn", "Tarp" };
            int n = Mathf.Max(1, Mathf.RoundToInt(middle * 0.5f)), first = StableHash(wall.position.ToString("F0")) % ids.Length;
            PlaceSandbags("EndL", -length * 0.5f + 0.5f, run);
            for (int i = 0; i < n; i++)
            {
                PlaceSandbags(ids[(first + i) % ids.Length], -middle * 0.5f + middle * (i + 0.5f) / n, run);
                run.GetChild(run.childCount - 1).localScale = new Vector3(middle / (2f * n), 1f, 1f);
            }
            PlaceSandbags("EndR", length * 0.5f - 0.5f, run);
            MarkStatic(run.gameObject);
        }

        /// <summary>Камень вместо кубика: самая близкая по размеру глыба, растянутая под него.</summary>
        private static void QuarryRock(Transform root, Transform box)
        {
            var kinds = new[] { ("Rock_A", new Vector3(9f, 4.4f, 5.2f)), ("Rock_B", new Vector3(6f, 3.6f, 4.8f)), ("Rock_C", new Vector3(4.6f, 3f, 4.1f)), ("Rock_D", new Vector3(4.2f, 2.4f, 3f)) };
            Vector3 size = box.lossyScale;
            var (id, model) = kinds.OrderBy(k => Mathf.Abs(Mathf.Log(size.x / k.Item2.x)) + Mathf.Abs(Mathf.Log(size.y / k.Item2.y)) + Mathf.Abs(Mathf.Log(size.z / k.Item2.z))).First();
            HideJunkBox(box);
            Oil(root, Qr + id, new Vector3(box.position.x, 0f, box.position.z), box.rotation * Quaternion.LookRotation(Vector3.back), new Vector3(size.x / model.x, size.y / model.y, size.z / model.z) * 1.04f);
        }

        private static void QuarryPile(Transform root, Transform pile)
        {
            HideJunkBox(pile);
            Vector3 p = pile.position;
            QuarryModel(root, "Gravel_" + "ABC"[StableHash(p.ToString("F0")) % 3], p.x, p.z, 150f + StableHash(p.ToString("F1")) % 60);
        }

        // ---------- Районы с юга на север ----------

        private static void DressQuarryCliffs(Transform environment, Transform root)
        {
            // Север и восток — высокие скалы: их лицо видно камере. Запад ближе к камере — там низкий борт, чтобы не закрывать бой; коллайдер прежний.
            string[] cliffs = QuarryKinds("Cliff_A", "Cliff_B", "Cliff_C");
            OilWall(root, JunkChild(environment, "Rock_North"), cliffs, 10f, 8f, 0f, 1f, 0.35f);
            OilWall(root, JunkChild(environment, "Rock_East"), cliffs, 10f, 8f, 0f, 1f, 0.35f);
            OilWall(root, JunkChild(environment, "Rock_West"), QuarryKinds("Rim_A", "Rim_B", "Rim_C"), 6f, 8f, 0f, 1f, -0.4f);

            // Юг: посередине ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.6f);
            string[] fence = QuarryKinds("Fence_A", "Fence_B", "Fence_C", "Fence_A", "Fence_D", "Fence_C", "Fence_B");
            const float gate = 4.1f;
            const int sections = 25;
            float step = (QuarryHalfWidth + 0.5f - gate) / sections;
            for (int i = 0; i < sections; i++)
                foreach (float side in new[] { -1f, 1f })
                    Oil(root, fence[(i * 3 + (side > 0f ? 2 : 0)) % fence.Length], new Vector3(side * (gate + step * (i + 0.5f)), 0f, south.position.z), Vector3.back, new Vector3(step / 4f, 1f, 1f));
            QuarryModel(root, "MainGate", 0f, south.position.z);

            foreach (string line in new[] { "Ridge_Machinery", "Ridge_Camp", "Ridge_Ledges" })
                foreach (Transform box in MeatBoxes(JunkChild(environment, "Dividers"), line))
                    OilWall(root, box, QuarryKinds("Ridge_A", "Ridge_B", "Ridge_C"), 4f, 3f, 1.2f);
        }

        private static void DressQuarryRoad(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "QuarryRoad");
            foreach (Transform t in d)
                if (t.name == "Road")
                    HideJunkBox(t); // дорога нарисована на земле
                else if (t.name == "Rock")
                    QuarryRock(root, t);
            HospCars(root, d);
        }

        private static void DressQuarryCheckpoint(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "OuterCheckpoint");
            foreach (Transform t in d)
                if (t.name == "Sandbags")
                    QuarryBags(root, t);
                else if (t.name == "Searchlight")
                {
                    OilHide(t);
                    QuarryModel(root, "Searchlight", t.position.x, t.position.z, 180f + (t.position.x < 0f ? 14f : 34f));
                }
            HospCars(root, d);
        }

        private static void DressQuarryTower(Transform root, Transform tower)
        {
            OilHide(tower);
            QuarryModel(root, "Watchtower", tower.position.x, tower.position.z);
        }

        /// <summary>Модель внутри сирены; лампа остаётся своим кубиком: её материал меняет CampSiren.</summary>
        private static void DressQuarrySiren(Transform siren)
        {
            Transform lamp = JunkChild(siren, "Lamp");
            OilInside(siren, Qr + "Siren", siren.position, Quaternion.LookRotation(Vector3.back), false);
            lamp.GetComponent<Renderer>().enabled = true;
            lamp.localPosition = new Vector3(0f, 4.57f, 0f);
            lamp.localScale = new Vector3(0.22f, 0.40f, 0.22f);
        }

        private static void DressQuarryMachinery(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Machinery");
            int truck = 0;
            foreach (Transform t in d)
            {
                string id = t.name == "Excavator" || t.name == "Bulldozer" ? t.name : t.name.StartsWith("DumpTruck_") ? truck++ % 2 == 0 ? "DumpTruck_A" : "DumpTruck_B" : null;
                if (id != null)
                {
                    OilHide(t);
                    Oil(root, Qr + id, t.position, t.rotation);
                }
                else if (t.name == "GravelPile")
                    QuarryPile(root, t);
                else if (t.name == "FuelBarrel")
                    OilInside(t, "Barrel_" + "AB"[StableHash(t.position.ToString("F1")) & 1], new Vector3(t.position.x, 0f, t.position.z), Quaternion.Euler(0f, 150f + t.position.x * 20f, 0f), false);
            }
        }

        private static void DressQuarryExplosives(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Explosives");
            OilWalls(root, d, "Yard_", QuarryKinds("Yard_A", "Yard_B", "Yard_A", "Yard_C"), 4f, 2.2f, 0.5f, Qr + "YardPost", 0.1f, new List<Vector3>());
            QuarryRoom(root, JunkChild(d, "BlastShed"), QuarryKinds("ShedE_A", "ShedE_B", "ShedE_C"), QuarryKinds("ShedI_A", "ShedI_B", "ShedI_C"), 4f, 3.4f, "ShedPost", "ShedDoor", 2.86f, 0f);
            foreach (Transform t in d)
                if (t.name.StartsWith("Dynamite_"))
                    OilInside(t, Qr + (StableHash(t.name) % 2 == 0 ? "Dynamite_A" : "Dynamite_B"), t.position, Quaternion.LookRotation(Vector3.back), false);
            OilSwap(root, JunkChild(d, "WarningSign_1"), Qr + "WarnSign", Vector3.back);
            OilSwap(root, JunkChild(d, "WarningSign_2"), Qr + "WarnSign", Vector3.left);
        }

        private static void DressQuarryCrusher(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Crusher");
            foreach (Transform t in d.Cast<Transform>().ToList())
                if (t.name.StartsWith("CrusherBelt_"))
                    DressQuarryBelt(root, t);
                else if (t.name == "GravelPile")
                    QuarryPile(root, t);
            OilSwap(root, JunkChild(d, "Hopper"), Qr + "Hopper", Vector3.back);
            QuarryRoom(root, JunkChild(d, "ControlBooth"), QuarryKinds("BoothE_B", "BoothE_A", "BoothE_C"), QuarryKinds("BoothI_A", "BoothI_B"), 3f, 2.8f, "BoothPost", "BoothDoor", 1.78f, 1.1f);
        }

        /// <summary>Работающий ремень с камнями: полотно по секциям, планки едут сами, в конце щековая дробилка. Рубильник — от Мясокомбината.</summary>
        private static void DressQuarryBelt(Transform root, Transform belt)
        {
            Transform surface = JunkChild(belt, "Surface"), grinder = JunkChild(belt, "Grinder"), post = JunkChild(belt, "Switch"), lamp = JunkChild(post, "Lamp");
            float length = surface.localScale.z;
            Quaternion front = belt.rotation * Quaternion.LookRotation(Vector3.back);
            HideJunkBox(surface);
            HideJunkBox(grinder);
            HideJunkBox(JunkChild(belt, "Teeth"));
            int n = Mathf.CeilToInt(length / 4f);
            for (int i = 0; i < n; i++)
                Oil(root, Qr + "RBelt", belt.TransformPoint(new Vector3(0f, 0f, -length * 0.5f + length * (i + 0.5f) / n)), front, new Vector3(1f, 1f, length / (n * 4f)));
            foreach (Transform t in belt)
                if (t.name == "Slat")
                    OilInside(t, Qr + "RSlat", t.position, front, false);
            Oil(root, Qr + "Crusher", new Vector3(grinder.position.x, 0f, grinder.position.z), front);
            MeatInside(post, "Switch", new Vector3(post.position.x, 0f, post.position.z), Quaternion.LookRotation(Vector3.back), false);
            lamp.localPosition = new Vector3(0f, 0.475f, 0f);
            lamp.localScale = new Vector3(0.4f, 0.08f, 0.4f);
        }

        private static void DressQuarryCamp(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Camp");
            int closed = 0, opened = 0;
            foreach (Transform t in d.Cast<Transform>().ToList())
                if (t.name.StartsWith("Trailer_"))
                {
                    bool open = !t.Find("Body");
                    foreach (Transform part in t)
                        if (part.name == "Body" || part.name.StartsWith("Wall_"))
                            HideJunkBox(part);
                    // Дверь открытых смотрит туда же, куда проём в стене: у западных вагончиков на север, у восточных на юг
                    string id = !open ? "Trailer_" + "ABC"[closed++ % 3] : t.position.x > 0f ? "TrailerS_A" : opened++ % 2 == 0 ? "TrailerN_A" : "TrailerN_B";
                    QuarryModel(root, id, t.position.x, t.position.z);
                }
                else if (t.name == "Campfire")
                {
                    OilHide(t);
                    Oil(root, "JunkOffice/Campfire", t.position, Vector3.back);
                    OilFlame(root, t.position + Vector3.up * 0.32f, 0.85f, 0.24f, 0.9f);
                }
                else if (t.name.StartsWith("Laundry_"))
                {
                    OilHide(t);
                    QuarryModel(root, StableHash(t.name) % 2 == 0 ? "Laundry_A" : "Laundry_B", t.position.x, t.position.z);
                }
            Transform canteen = JunkChild(d, "Canteen");
            QuarryRoom(root, canteen, QuarryKinds("CantE_A", "CantE_B", "CantE_C"), QuarryKinds("CantI_A", "CantI_B"), 4f, 2.8f, "CantPost", "CantGate", 3.86f, 0f);
            foreach (Transform t in canteen)
                if (t.name.StartsWith("Table_"))
                    OilSwap(root, t, Qr + "MessTable", Vector3.back);
        }

        private static void DressQuarryLedges(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Ledges");
            foreach (Transform t in d.Cast<Transform>().ToList())
                if (t.name.StartsWith("Ledge_"))
                    OilWall(root, t, QuarryKinds("Ledge_A", "Ledge_B"), 4f, 5f, 1.3f); // рисуем на 60 см ниже коллайдера
                else if (t.name == "Rock")
                    QuarryRock(root, t);
        }

        private static void DressQuarryHeadquarters(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Headquarters"), office = JunkChild(d, "HQ_Office"), store = JunkChild(d, "Storehouse"), stash = JunkChild(d, "StolenStash");
            foreach (Transform t in d.Cast<Transform>().ToList())
                if (t.name == "Sandbags")
                    QuarryBags(root, t);
            HospCars(root, d);
            HideJunkBox(JunkChild(office, "HQ_Roof")); // крыша закрывала бы кабинеты и героя в них
            QuarryRoom(root, office, QuarryKinds("HqE_A", "HqE_B", "HqE_C"), QuarryKinds("HqI_A", "HqI_B", "HqI_C"), 4f, 3.6f, "HqPost", "HqDoor", 2.86f, 0.9f);
            foreach (string side in new[] { "Partition_W", "Partition_E" })
                OilWall(root, JunkChild(office, side), QuarryKinds("HqPart"), 10f, 3.6f, 0f);
            OilSwap(root, JunkChild(office, "Desk"), Qr + "BossDesk", Vector3.back);
            OilSwap(root, JunkChild(d, "Generator"), Qr + "Generator", Vector3.back);
            QuarryRoom(root, store, QuarryKinds("StoreE_A", "StoreE_B"), QuarryKinds("StoreI_A", "StoreI_B"), 4f, 3f, "StorePost", "StoreDoor", 2.38f, 1.1f);
            stash.position = new Vector3(-45f, stash.position.y, 197.6f); // ближе к дальней стене: у передней стены её не видно камере
            OilInside(stash, Qr + "StolenStash", new Vector3(stash.position.x, 0f, stash.position.z), Quaternion.LookRotation(Vector3.back), false);
            var so = new SerializedObject(stash.GetComponent<LootContainer>());
            so.FindProperty("separateVisual").objectReferenceValue = stash.Find("StolenStash" + JunkModelSuffix).gameObject; // темнеет после обыска
            so.ApplyModifiedPropertiesWithoutUndo();

            Transform vault = JunkChild(environment, "Vault"), gate = JunkChild(vault, "StashGate");
            foreach (string side in new[] { "StashWall_S", "StashWall_W_S", "StashWall_W_N" })
                OilWall(root, JunkChild(vault, side), QuarryKinds("VaultE_A", "VaultE_B", "VaultE_A", "VaultE_C"), 4f, 3.4f, 0f);
            foreach (string side in new[] { "StashWall_N", "StashWall_E" })
                OilWall(root, JunkChild(vault, side), QuarryKinds("VaultI_A", "VaultI_B"), 4f, 3.4f, 1.3f);
            foreach (float x in new[] { 40f, 64f })
                foreach (float z in new[] { 178f, 206f })
                    QuarryModel(root, "VaultPost", x, z);
            Oil(root, Qr + "VaultGate", gate.position, Vector3.left);
            OilInside(JunkChild(gate, "Door"), Qr + "VaultDoor", gate.position, Quaternion.LookRotation(Vector3.left), false);
        }

        /// <summary>Чего раньше не было: ежи, флаги рейдеров, бочки с огнём, трубы, вагонетки, утварь лагеря. Коллайдеры — в QuarrySolid. Посты охраны и проходы свободны.</summary>
        private static void DressQuarryExtras(Transform root)
        {
            void All(string id, params (float x, float z, float yaw)[] at)
            {
                foreach (var (x, z, yaw) in at)
                    QuarryModel(root, id, x, z, 180f + yaw);
            }
            void Fire(float x, float z)
            {
                QuarryModel(root, "FireDrum", x, z);
                OilFlame(root, new Vector3(x, 0.80f, z), 0.62f, 0.14f, 0.7f);
            }
            All("Hedgehog", (-9.5f, -164.5f, 10f), (10f, -164f, 50f), (-14f, -166f, 80f), (15f, -166.5f, 25f), (-70f, -165f, 40f), (66f, -165.5f, 15f), (-7f, 126f, 30f), (7f, 125.5f, 70f));
            All("Spikes", (-22f, -164f, 6f), (22f, -164f, -8f), (-38f, -164.5f, -4f), (40f, -164.2f, 5f), (-16f, 126.2f, 5f), (19f, 126f, -6f), (-54f, 126f, 3f), (58f, 126.3f, -3f));
            All("RaidFlag", (-7.4f, -157f, 0f), (7.2f, -157.4f, 0f), (-9f, -19.6f, 0f), (9f, -19.8f, 0f), (-6f, 187.5f, 0f), (6f, 187.5f, 0f), (37f, 187f, 0f));
            All("Totem", (-9f, -176f, 0f), (9f, -84.6f, 10f), (-8.6f, -83.6f, -10f), (-44f, 60.6f, 0f), (4f, 60.2f, 0f), (9.4f, 136f, 0f), (-9f, 136f, 0f));
            All("Tyres", (-30f, -178f, 0f), (52f, -176f, 20f), (-66f, -120f, 0f), (-26f, -104f, 30f), (70f, -88f, 0f), (28f, 48f, 0f), (-30f, 46f, 0f), (36f, 160f, 0f), (-62f, 140f, 0f));
            All("Pipes", (74f, -140f, 0f), (-62f, -138f, 90f), (98f, -76f, 90f), (-96f, 72f, 90f), (76f, 150f, 0f));
            All("Compressor", (-62f, -108f, 30f), (46f, -120f, -20f), (62f, 88f, 20f));
            All("DrillRig", (-66f, 90f, 10f), (24f, 108f, -20f), (92f, 76f, 10f), (-30f, -134f, 30f));
            All("Reel", (-58f, -126f, 0f), (66f, -120f, 0f), (28f, -52f, 0f), (12f, 180f, 0f));
            All("Conveyor", (52f, -62f, 0f));
            All("Blocks_A", (-50f, -188f, 10f), (84f, -186f, -20f), (-84f, 86f, 0f), (34f, 78f, 15f), (74f, 126f, 0f), (-40f, 176f, 0f));
            All("Blocks_B", (-52f, -178f, 0f), (90f, -140f, 0f), (-34f, 92f, 10f), (88f, 90f, -10f), (-84f, 140f, 0f));
            All("Boulder_A", (-14f, -208f, 20f), (14f, -196f, 70f), (-34f, -198f, 140f), (52f, -206f, 0f), (-98f, -146f, 60f), (30f, -140f, 10f), (-54f, -86f, 40f), (72f, -84f, 100f), (-20f, -22f, 0f), (26f, -26f, 60f), (-60f, 70f, 20f), (66f, 70f, 0f), (-26f, 88f, 50f), (52f, 108f, 10f),
                (-76f, 124f, 0f), (96f, 118f, 40f), (-80f, 160f, 0f), (90f, 170f, 30f), (76f, 214f, 0f), (-70f, 216f, 60f));
            All("Boulder_B", (-12f, -199f, 0f), (44f, -214f, 40f), (-46f, -214f, 10f), (74f, -170f, 0f), (-88f, -170f, 60f), (-12f, -140f, 0f), (54f, -138f, 30f), (-96f, -88f, 0f), (12f, -70f, 0f), (-12f, -58f, 40f), (14f, -36f, 10f), (-14f, -34f, 80f), (-96f, 20f, 0f), (96f, 52f, 0f),
                (-6f, 96f, 20f), (68f, 98f, 0f), (-56f, 118f, 0f), (36f, 122f, 60f), (-94f, 186f, 0f), (84f, 192f, 10f), (10f, 214f, 0f), (-24f, 214f, 40f));
            // Дальние углы и пустыри
            All("Blocks_A", (-9f, -216f, 8f), (70f, -190f, 0f), (64f, 138f, 12f), (-66f, 170f, -10f), (-90f, 176f, 0f), (74f, 200f, 20f), (92f, 150f, 0f));
            All("Blocks_B", (10f, -217f, -6f), (-74f, -200f, 0f), (67f, 138.4f, 0f), (-69f, 170.6f, 4f), (77f, 203f, 0f), (24f, 214f, 10f), (-24f, 172f, 0f));
            All("Pipes", (-84f, 206f, 0f), (44f, 168f, 90f), (-30f, -186f, 20f), (92f, -200f, 0f));
            All("Reel", (72f, 172f, 0f), (-56f, 150f, 30f), (-80f, -182f, 0f), (28f, 170f, 0f));
            All("Compressor", (-78f, 148f, 20f), (84f, 206f, -30f));
            All("DrillRig", (82f, 134f, 0f), (-86f, 196f, 20f));
            All("Conveyor", (-74f, 184f, 0f), (74f, 158f, 0f));
            All("Cart_A", (-34f, 140f, 20f), (60f, 160f, 80f));
            All("Cart_B", (16f, -206f, 60f), (-60f, 206f, 30f));
            All("Tyres", (8f, -200f, 0f), (54f, 150f, 30f), (-28f, 208f, 0f), (-90f, -196f, 0f));
            All("Hedgehog", (-3.6f, 176f, 0f), (-13f, 178f, 40f), (13f, 178f, 10f), (30f, 176f, 60f));
            // Узкоколейка с вагонетками вдоль дороги и у дробилки
            for (int i = 0; i < 6; i++)
            {
                QuarryModel(root, "Rail", 13f, -66f + i * 4f, 90f);
                QuarryModel(root, "Rail", -28f + i * 4f, 74.6f, 180f);
            }
            All("Cart_A", (13f, -62f, 90f), (-24f, 74.6f, 0f));
            All("Cart_B", (13f, -49f, 94f), (-13f, 74.6f, 3f), (34f, -104f, 40f));
            // Склад взрывчатки
            All("Detonator", (-54f, -46f, 0f), (-26f, -52f, 30f));
            All("Sacks", (-87f, -48.6f, 0f), (-36f, -38f, 20f), (-90f, -68f, 0f), (-70f, -70f, 0f), (31f, -38f, 0f));
            // Лагерь
            All("FieldStove", (-6.2f, 44.6f, 0f));
            All("WashStand", (-30f, 24f, 0f), (32f, 38f, 0f), (-52f, 34f, 0f));
            All("GunRack", (-14f, 32f, 0f), (28f, 8f, 0f), (-74f, 12f, 0f), (-10.6f, 200.4f, 0f));
            All("Firewood", (-24f, 14f, 0f), (26f, 20f, 0f), (12f, 28f, 0f), (74f, 34f, 0f));
            All("WaterTank", (-30f, 4f, 0f), (74f, 10f, 0f), (-32f, 186f, 0f));
            All("Toilet", (-96f, 34f, 0f), (-96f, 38f, 0f), (96f, 12f, 0f), (96f, 16f, 0f), (-60f, 188f, 0f));
            foreach (var (x, z) in new[] { (-16f, -164.6f), (17.6f, -157f), (-46f, -152.6f), (50f, -150.6f), (-31f, -104f), (12f, -84.4f), (-34f, -52f), (31f, -8f), (-12f, 14f), (-72f, 34f), (72f, 46f), (-42f, 70f), (14f, 87f), (-15f, 148f), (17f, 150f), (-3.2f, 189.4f), (3.2f, 189.4f), (37f, 197f) })
                Fire(x, z);
        }
    }
}
