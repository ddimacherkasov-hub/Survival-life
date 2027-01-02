using System.Collections.Generic;
using SurvivalLife.Camp;
using UnityEditor;
using UnityEngine;
using static SurvivalLife.Camp.BunkerSize;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Комнаты бункера: бетонная коробка без передней стены и обстановка, каждая — отдельный префаб (<see cref="BunkerRoomView"/>).
    /// Мебель — готовые модели Дома, свалки и рейдов; грядки под лампами, баки, карта и трубы собраны кодом (<see cref="SlabMesh"/>).
    /// Новая комната или уровень — строка в <see cref="BunkerList"/> и обстановка в Furnish.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Какие комнаты есть и каких уровней. id вида — id постройки, где она есть: пойдут в сохранение, не менять.</summary>
        private static readonly (string kind, int levels)[] BunkerList =
        {
            ("empty", 1), ("storage", 4), ("garden", 3), ("command", 1), ("living", 2), ("water", 2), ("workshop", 4), ("generator", 3), ("infirmary", 2), ("range", 3), ("radio", 2), ("trade", 2),
        };

        [MenuItem("Survival Life/Bunker/Build Rooms (комнаты бункера)")]
        public static void BuildBunkerRoomsMenu() => BuildBunkerRooms();

        private static BunkerKit BuildBunkerRooms()
        {
            foreach (string folder in new[] { BunkerFolder, BunkerRoomFolder, "Assets/_Project/Data/Bunker/" })
                if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/')))
                    AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder.TrimEnd('/')), System.IO.Path.GetFileName(folder.TrimEnd('/')));
            var kit = AssetDatabase.LoadAssetAtPath<BunkerKit>(BunkerKitPath);
            if (!kit)
            {
                kit = ScriptableObject.CreateInstance<BunkerKit>();
                AssetDatabase.CreateAsset(kit, BunkerKitPath);
            }
            kit.rock = BunkerMaterial("M_BunkerRock", JunkGroundFolder + "Earth.png");
            kit.concrete = BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png");
            kit.plain = BunkerMaterial("M_BunkerPlain", null);
            kit.rubble = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + "Military/Rubble.prefab");
            kit.cart = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + "Works/Bin.prefab");
            kit.dust = AssetDatabase.LoadAssetAtPath<Material>(BunkerFolder + "M_BunkerDust.mat");
            if (!kit.dust)
            {
                kit.dust = new Material(Shader.Find("SurvivalLife/ContactShade")) { renderQueue = 3000 }; // после породы, иначе она закрасит пыль
                AssetDatabase.CreateAsset(kit.dust, BunkerFolder + "M_BunkerDust.mat");
            }
            kit.flash = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Effects/FX_Muzzle_Rifle.prefab").GetComponent<SurvivalLife.Combat.EffectBurst>();
            kit.pick = BunkerPick().Save(BunkerFolder + "Pick.asset");
            kit.mat = BunkerFit.Shape("Mattress").Save(BunkerFolder + "Mattress.asset");
            kit.merging = new List<string> { "garden", "water", "storage", "living", "generator", "workshop", "infirmary", "range" };
            kit.rooms.Clear();
            var bench = new GameObject("Bench").transform; // верстак: здесь комнаты собираются перед записью в префаб
            var site = new WorksSite { Title = "Бункер", Environment = bench, Root = bench, Solids = bench };
            var things = new LabThings(site);
            foreach (var (kind, levels) in BunkerList)
                for (int level = 1; level <= levels; level++)
                {
                    var place = new GameObject(kind + "_" + level).transform;
                    place.SetParent(bench, false);
                    var view = place.gameObject.AddComponent<BunkerRoomView>();
                    new BunkerFit { Kind = kind, Level = level, Place = place, Site = site, Things = things, View = view }.Build();
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(place.gameObject, BunkerRoomFolder + "Room_" + kind + "_" + level + ".prefab");
                    kit.rooms.Add(new BunkerKit.Room { kind = kind, level = level, prefab = prefab.GetComponent<BunkerRoomView>() });
                }
            Object.DestroyImmediate(bench.gameObject);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Комнаты бункера собраны: " + kit.rooms.Count + ".");
            return kit;
        }

        /// <summary>Кирка: рукоять вниз от начала, остриё вдоль z — туда же, куда смотрело полотно тяпки.</summary>
        private static SlabMesh BunkerPick()
        {
            var m = new SlabMesh { Grounded = false, Tint = Rgb(0.52f, 0.36f, 0.21f) };
            m.Tube(new[] { new Vector3(0f, -1.31f, 0f), new Vector3(0f, 0.03f, 0f) }, 0.021f, 8, 0f, Color.white);
            m.Tint = Rgb(0.40f, 0.43f, 0.46f);
            m.Box(new Vector3(-0.034f, -0.10f, -0.045f), new Vector3(0.034f, 0.01f, 0.045f), true);
            foreach (float way in new[] { 1f, -1f }) // два клюва, загнуты к земле и сходятся к острию
            {
                Vector3 before = new Vector3(0f, -0.045f, way * 0.04f);
                for (int i = 1; i <= 4; i++)
                {
                    float t = i / 4f;
                    Vector3 next = new Vector3(0f, -0.045f - 0.085f * t * t, way * (0.04f + 0.27f * t));
                    m.Tint = i == 4 ? Rgb(0.66f, 0.69f, 0.72f) : Rgb(0.40f, 0.43f, 0.46f);
                    m.Tube(new[] { before, next }, Mathf.Lerp(0.034f, 0.014f, t), 6, 0f, Color.white);
                    before = next;
                }
            }
            return m;
        }

        /// <summary>Числа раскопок и стройки: готовые правят в ассете и здесь не трогают, новые комнаты дописываются.</summary>
        private static BunkerRules BunkerNumbers()
        {
            const string path = "Assets/_Project/Data/Bunker/BunkerRules.asset";
            var rules = AssetDatabase.LoadAssetAtPath<BunkerRules>(path);
            bool fresh = !rules;
            if (fresh)
                rules = ScriptableObject.CreateInstance<BunkerRules>();
            List<BunkerRules.Price> Cost(params (string item, int count)[] parts) => System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(parts, p => new BunkerRules.Price { item = p.item, count = p.count }));
            if (fresh)
                rules.rockLoot = Cost(("metal", 4), ("parts", 1));
            BunkerRules.RoomRule Room(string kind, float minutes, int power, params (string, int)[] cost)
            {
                var room = new BunkerRules.RoomRule { kind = kind, minutes = minutes, power = power, cost = Cost(cost) };
                if (rules.Room(kind) == null)
                    rules.rooms.Add(room);
                return room;
            }
            Room("generator", 30f, 0, ("metal", 40), ("parts", 20));
            BunkerRules.RoomRule workshop = Room("workshop", 30f, 3, ("wood", 30), ("metal", 30), ("parts", 15));
            workshop.max = 2;
            workshop.nextToTwin = true;
            Room("garden", 20f, 2, ("wood", 30), ("metal", 20), ("parts", 5));
            Room("water", 20f, 2, ("metal", 30), ("parts", 10));
            Room("living", 25f, 1, ("wood", 40), ("cloth", 20));
            Room("storage", 15f, 1, ("wood", 30), ("metal", 20));
            foreach (BunkerRules.RoomRule twin in new[]
            {
                Room("infirmary", 25f, 2, ("wood", 20), ("cloth", 20), ("parts", 5)),
                Room("range", 20f, 2, ("wood", 30), ("metal", 20)),
            })
            {
                twin.max = 2;
                twin.nextToTwin = true;
            }
            Room("radio", 30f, 2, ("metal", 30), ("parts", 20)).max = 1;
            Room("trade", 25f, 1, ("wood", 40), ("metal", 20), ("cloth", 10)).max = 1;
            BunkerRules.RoomRule command = Room("command", 1f, 1);
            command.max = 1;
            command.given = true;
            // По этим постройкам бункер помнит уровень с фермы и знает, сколько комната даёт и вмещает
            foreach (var (kind, building) in new[] { ("storage", "Storage"), ("garden", "Garden"), ("water", "Well"), ("workshop", "Workshop"), ("infirmary", "Infirmary"), ("range", "Range"), ("radio", "RadioTower"), ("trade", "TradingPost"), ("command", "Hq"), ("generator", "Generator") })
                if (!rules.Room(kind).building)
                    rules.Room(kind).building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/_Project/Data/Buildings/B_" + building + ".asset");
            if (fresh)
                AssetDatabase.CreateAsset(rules, path);
            else
                EditorUtility.SetDirty(rules);
            return rules;
        }

        private sealed class BunkerFit
        {
            public string Kind;
            public int Level;
            public Transform Place;
            public WorksSite Site;
            public LabThings Things;
            public BunkerRoomView View;

            private Color wall, floor, lamp;
            private float power = 1f;
            private bool openLeft, openRight; // с этой стороны стены нет: угла и тени в нём тоже

            public void Build()
            {
                switch (Kind)
                {
                    case "workshop": wall = Rgb(0.66f, 0.75f, 0.80f); floor = Rgb(0.62f, 0.62f, 0.62f); lamp = Rgb(1f, 0.93f, 0.80f); break;
                    case "living": wall = Rgb(0.90f, 0.78f, 0.62f); floor = Rgb(0.76f, 0.60f, 0.46f); lamp = Rgb(1f, 0.84f, 0.60f); break;
                    case "garden": wall = Rgb(0.68f, 0.80f, 0.66f); floor = Rgb(0.60f, 0.63f, 0.60f); lamp = Rgb(1f, 0.86f, 0.94f); break;
                    case "storage": wall = Rgb(0.76f, 0.72f, 0.64f); floor = Rgb(0.60f, 0.58f, 0.54f); lamp = Rgb(1f, 0.90f, 0.72f); break;
                    case "command": wall = Rgb(0.70f, 0.72f, 0.52f); floor = Rgb(0.66f, 0.54f, 0.42f); lamp = Rgb(1f, 0.88f, 0.66f); break;
                    case "water": wall = Rgb(0.56f, 0.76f, 0.86f); floor = Rgb(0.52f, 0.60f, 0.64f); lamp = Rgb(0.86f, 0.96f, 1f); break;
                    case "generator": wall = Rgb(0.52f, 0.62f, 0.72f); floor = Rgb(0.54f, 0.55f, 0.56f); lamp = Rgb(1f, 0.90f, 0.70f); break;
                    case "infirmary": wall = Rgb(0.90f, 0.93f, 0.93f); floor = Rgb(0.66f, 0.74f, 0.73f); lamp = Rgb(0.94f, 0.98f, 1f); break;
                    case "range": wall = Rgb(0.60f, 0.62f, 0.40f); floor = Rgb(0.58f, 0.54f, 0.44f); lamp = Rgb(1f, 0.90f, 0.70f); break;
                    case "radio": wall = Rgb(0.42f, 0.60f, 0.70f); floor = Rgb(0.50f, 0.54f, 0.55f); lamp = Rgb(1f, 0.88f, 0.66f); break;
                    case "trade": wall = Rgb(0.84f, 0.64f, 0.45f); floor = Rgb(0.70f, 0.54f, 0.40f); lamp = Rgb(1f, 0.86f, 0.62f); break;
                    default: wall = Rgb(0.42f, 0.41f, 0.39f); floor = Rgb(0.36f, 0.35f, 0.33f); lamp = Rgb(0.62f, 0.70f, 0.80f); power = 0.34f; break;
                }
                View.title = Name;
                Shell();
                switch (Kind)
                {
                    case "workshop": Workshop(); break;
                    case "living": Living(); break;
                    case "garden": Garden(); break;
                    case "storage": Storage(); break;
                    case "command": Command(); break;
                    case "water": Water(); break;
                    case "generator": Generator(); break;
                    case "infirmary": Infirmary(); break;
                    case "range": Range(); break;
                    case "radio": Radio(); break;
                    case "trade": Trade(); break;
                    default: Empty(); break;
                }
                if (power > 0.5f)
                {
                    var light = new GameObject("Light", typeof(Light)).GetComponent<Light>();
                    light.transform.SetParent(Place, false);
                    light.transform.localPosition = new Vector3(0f, 2.3f, 0.9f);
                    light.type = LightType.Point;
                    light.range = 6.2f;
                    light.intensity = 3.5f;
                    light.color = lamp;
                    light.shadows = LightShadows.None;
                }
            }

            private string Name => Kind == "trade" ? "building.trading_post.name" : Kind is "workshop" or "storage" or "infirmary" or "range" ? "building." + Kind + ".name" : "ui.bunker.room." + Kind;

            private Color Lit(Vector3 p, Vector3 n)
            {
                float sum = 0.20f;
                foreach (float x in new[] { -2.1f, 2.1f })
                {
                    Vector3 to = new Vector3(x, RoomH - 0.25f, 2.1f) - p;
                    float away = to.magnitude;
                    sum += (0.30f + 0.70f * Mathf.Clamp01(Vector3.Dot(n, to / Mathf.Max(0.01f, away)))) * 1.0f / (1f + away * away / 5.5f);
                }
                float Corner(float gap) => 1f - 0.42f * Mathf.Exp(-Mathf.Max(0f, gap) / 0.34f);
                if (Mathf.Abs(n.x) < 0.5f && !(p.x < 0f ? openLeft : openRight)) sum *= Corner(Half - Mathf.Abs(p.x));
                if (Mathf.Abs(n.y) < 0.5f) sum *= Corner(p.y) * Corner(RoomH - p.y);
                if (Mathf.Abs(n.z) < 0.5f) sum *= Corner(RoomD - p.z);
                return Color.Lerp(Color.white, lamp, 0.55f) * (sum * Mathf.Lerp(0.9f, 2.1f, power)); // картинка бетона тёмная
            }

            /// <summary>Пол, потолок и задняя стена одним куском; боковые стены и заглушки проёмов отдельно: сосед может появиться позже.</summary>
            private void Shell()
            {
                Material concrete = BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png");
                BunkerMesh New() => new BunkerMesh { Light = Lit, Tile = 5f };
                Color ceiling = Color.Lerp(wall, Rgb(0.45f, 0.45f, 0.44f), 0.6f), low = wall * 0.70f, trim = Rgb(0.30f, 0.29f, 0.28f);
                low.a = 1f;
                Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
                // Объединяются не все, а только до трёх подряд: объединённая сторона длиннее на половину бывшей стены
                int kinds = Kind == "empty" || Kind == "command" ? 1 : 4;
                View.shells = new GameObject[kinds];
                for (int joins = 0; joins < kinds; joins++)
                {
                    openLeft = (joins & 1) != 0;
                    openRight = (joins & 2) != 0;
                    BunkerMesh s = New();
                    float from = -Half - (openLeft ? Wall * 0.5f : 0f), to = Half + (openRight ? Wall * 0.5f : 0f);
                    Vector3 along = X * (to - from);
                    s.Panel(new Vector3(from, 0f, 0f), along, Z * RoomD, Vector3.up, floor);
                    s.Panel(new Vector3(from, RoomH, 0f), along, Z * RoomD, Vector3.down, ceiling);
                    s.Panel(new Vector3(from, 1.15f, RoomD), along, Y * (RoomH - 1.15f), Vector3.back, wall);
                    s.Panel(new Vector3(from, 0f, RoomD), along, Y * 1.1f, Vector3.back, low);
                    s.Box(new Vector3(from, 1.1f, RoomD - 0.05f), new Vector3(to, 1.16f, RoomD), trim);
                    foreach (float x in new[] { -3.3f, 0f, 3.3f }) // балки под потолком
                        s.Box(new Vector3(x - 0.13f, RoomH - 0.20f, 0.02f), new Vector3(x + 0.13f, RoomH, RoomD), ceiling * 0.85f);
                    View.shells[joins] = s.Put(Place, "Shell_" + joins, "Shell_" + Kind + (joins > 0 ? "_" + joins : ""), concrete);
                    View.shells[joins].SetActive(joins == 0);
                }
                openLeft = openRight = false;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 inward = new Vector3(-side, 0f, 0f);
                    string mark = side < 0f ? "_L" : "_R";
                    BunkerMesh w = New(), plug = New();
                    w.Panel(new Vector3(side * Half, 1.1f, DoorZ), Z * (RoomD - DoorZ), Y * (RoomH - 1.1f), inward, wall);
                    w.Panel(new Vector3(side * Half, 0f, DoorZ), Z * (RoomD - DoorZ), Y * 1.1f, inward, low);
                    w.Panel(new Vector3(side * Half, DoorH, 0f), Z * DoorZ, Y * (RoomH - DoorH), inward, wall);
                    plug.Panel(new Vector3(side * Half, 1.1f, 0f), Z * DoorZ, Y * (DoorH - 1.1f), inward, wall);
                    plug.Panel(new Vector3(side * Half, 0f, 0f), Z * DoorZ, Y * 1.1f, inward, low);
                    GameObject a = w.Put(Place, "Wall" + mark, "Wall_" + Kind + mark, concrete), b = plug.Put(Place, "Plug" + mark, "Plug_" + Kind + mark, concrete);
                    if (side < 0f)
                        (View.leftWall, View.leftPlug) = (a, b);
                    else
                        (View.rightWall, View.rightPlug) = (a, b);
                }
                foreach (float x in new[] { -2.1f, 2.1f })
                    MilBulb(Place, new Vector3(x, RoomH - 0.26f, 2.1f), new Vector3(1.5f, 0.10f, 0.24f), power > 0.5f ? MilLampOn : MilLampOff);
            }

            // ---------- Обстановка ----------

            private void Spot(float x, float z, float yaw, BunkerPose pose, string doing, string trade = "", float around = 0f) => View.spots.Add(new BunkerSpot
            {
                At = new Vector3(x, 0f, z), Yaw = yaw, Pose = pose, RoomKey = Name, DoingKey = "ui.bunker.do." + doing, Trade = trade, Around = around,
            });

            /// <summary>Больничная кровать вдоль стены и место раненого на ней: подушка справа.</summary>
            private const float BedScale = 1.12f; // под рост жителей

            private void Bed(float x)
            {
                Prop("Hospital/Bed_A", x, 0.25f, 180f, 0f, BedScale);
                float deep = RoomD - 0.25f - Turned(Site.Size("Hospital/Bed_A"), 180f, BedScale).extents.z;
                Spot(x, deep - 0.95f, 180f, BunkerPose.Sleep, "lie");
                View.spots[^1].Lie = new Vector3(0f, 0.565f * BedScale, 0.95f);
            }

            /// <summary>Спальное место на готовой кровати: x и z — середина матраса, side — у какого края встают, turn — куда головой.</summary>
            private void Nap(float x, float y, float z, float side, float turn, float off = 1.05f)
            {
                float stand = z - off;
                Spot(x + side, stand, 180f, BunkerPose.Sleep, "sleep");
                View.spots[^1].Lie = new Vector3(-side, y, z - stand);
                View.spots[^1].Turn = turn;
            }

            /// <summary>Готовая модель: середина по x, спиной к задней стене с зазором gap. Возвращает верх модели.</summary>
            private float Prop(string id, float x, float gap, float yaw = 180f, float y = 0f, float scale = 1f)
            {
                Bounds b = Turned(Site.Size(id), yaw, scale);
                GameObject go = Oil(Place, id, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
                go.transform.localPosition = new Vector3(x - b.center.x, y - b.min.y, RoomD - gap - b.max.z);
                Shadow(x, RoomD - gap - b.extents.z, b.size, y);
                return y + b.size.y;
            }

            /// <summary>Вещь из кода (LabThings).</summary>
            private float Thing(string id, float x, float gap, float yaw = 0f, float y = 0f)
            {
                Bounds b = Turned(Things.Shape(id).bounds, yaw, 1f);
                GameObject go = Things.Put(id, 0f, 0f, yaw, 10f);
                go.transform.SetParent(Place, false);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                go.transform.localPosition = new Vector3(x - b.center.x, y - b.min.y, RoomD - gap - b.max.z);
                Shadow(x, RoomD - gap - b.extents.z, b.size, y);
                return y + b.size.y;
            }

            private void Shadow(float x, float z, Vector3 size, float y)
            {
                if (y > 0.1f || size.y < 0.15f)
                    return;
                BunkerBlob(Place, "Shade", new Vector2(size.x * 1.12f + 0.45f, size.z * 1.12f + 0.55f), 0.8f, true).transform.localPosition = new Vector3(x, 0.02f, z - 0.06f);
            }

            private static Bounds Turned(Bounds b, float yaw, float scale)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                var result = new Bounds(turn * b.center * scale, Vector3.zero);
                for (int i = 0; i < 8; i++)
                    result.Encapsulate(turn * (b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1))) * scale);
                return result;
            }

            private void Workshop()
            {
                Prop(Level > 3 ? "Workbench/Bench_B" : "Workbench/Bench_A", -2.3f, 0.12f);
                Prop(Level > 3 ? "Works/ShelfParts" : "Works/Locker", -0.25f, 0.05f);
                if (Level > 1)
                    Prop("Works/Lathe", 1.75f, 0.15f, 180f, 0f, 0.92f);
                else
                    Prop("Works/SheetStack", 2.1f, 0.3f);
                if (Level > 2)
                    Prop("Works/Welder", 3.2f, 0.9f, 180f, 0f, 0.9f);
                Made("Anvil", -0.75f, 2.1f, 20f); // дальше от прохода
                // Мест столько же, сколько работников берёт Мастерская этого уровня
                Spot(-1.25f, 1.9f, 75f, BunkerPose.Repair, "repair", "workshop");
                if (Level > 1)
                    Spot(1.7f, 2.2f, 0f, BunkerPose.Heal, "lathe", "workshop");
                if (Level > 2)
                    Spot(-2.6f, 2.5f, 0f, BunkerPose.Heal, "make", "workshop");
                if (Level > 3)
                    Spot(2.9f, 1.6f, 25f, BunkerPose.Repair, "repair", "workshop");
                Spot(0.5f, 1.5f, 20f, BunkerPose.Stand, "rest");
            }

            /// <summary>Модели вдоль задней стены с равными промежутками: «id», «id@поворот», «id*размер».</summary>
            private void Row(params string[] ids)
            {
                var items = new List<(string id, float yaw, float scale, float width)>();
                float used = 0f;
                foreach (string line in ids)
                {
                    string[] size = line.Split('*'), turn = size[0].Split('@');
                    float yaw = turn.Length > 1 ? float.Parse(turn[1]) : 180f, scale = size.Length > 1 ? float.Parse(size[1], System.Globalization.CultureInfo.InvariantCulture) : 1f;
                    float width = Turned(Site.Size(turn[0]), yaw, scale).size.x;
                    items.Add((turn[0], yaw, scale, width));
                    used += width;
                }
                float gap = (RoomW - 0.2f - used) / (items.Count + 1), x = -Half + 0.1f + gap;
                if (gap < 0f)
                    Debug.LogError("[Бункер] Комната " + Kind + " " + Level + ": мебель шире комнаты на " + (used - RoomW).ToString("0.0") + " м.");
                foreach (var (id, yaw, scale, width) in items)
                {
                    Prop(id, x + width * 0.5f, 0.12f, yaw, 0f, scale);
                    x += width + gap;
                }
            }

            private void Storage()
            {
                if (Level == 1)
                    Row("JunkOffice/Shelves", "MeatPlant/Pallets_A", "Quarry/Sacks");
                else if (Level == 2)
                {
                    Row("JunkOffice/Shelves*0.95", "MeatPlant/Rack_A");
                    Prop("Quarry/Sacks", -2.9f, 1.55f, 165f);
                }
                else
                {
                    Row("MeatPlant/Rack_A", "MeatPlant/Rack_B", Level == 3 ? "MeatPlant/Pallets_A*0.95" : "Works/Locker*0.8");
                    Prop("Quarry/Sacks", -2.9f, 1.55f, 165f);
                    if (Level > 3)
                        Prop("Military/AmmoCrates_B", 2.95f, 1.45f, 180f, 0f, 0.7f);
                }
                Spot(-1.1f, 2.3f, 10f, BunkerPose.Stand, "sort");
                Spot(1.7f, 2.0f, -15f, BunkerPose.Stand, "sort");
            }

            /// <summary>Командный пункт вместо Дома деда и Штаба: карта, стол и две кровати.</summary>
            private void Command()
            {
                Prop("MeatPlant/Desk", -2.2f, 0.25f);
                Made("WallMap", -1.9f, RoomD - 0.06f, 0f, 1.62f);
                Prop("Military/FootLocker", 0.1f, 0.12f);
                Prop("Rooms/furn_bed_a", 1.55f, 0.1f, 0f); // изголовьем к стене
                Prop("Rooms/furn_bed_b", 3.15f, 0.1f, 0f); // первая кровать — Вилли, эта — жителя
                Nap(3.15f, 0.47f, RoomD - 0.1f - 1.23f, 0f, -90f, 1.5f); // встаёт в ногах, а не в щели между кроватями
                Trophies(0.05f, 3.85f);
                Spot(-0.55f, 2.6f, -40f, BunkerPose.Stand, "map");
                Spot(-3.1f, 2.2f, 30f, BunkerPose.Stand, "map");
                Spot(0.9f, 1.4f, 170f, BunkerPose.Stand, "rest");
            }

            /// <summary>
            /// Две полки с трофеями деда над кроватями. Модели — дети стены трофеев Дома (<see cref="TrophySet"/>), имена — id локаций:
            /// по ним игра оставит только завоёванные, а проба показывает все.
            /// </summary>
            private void Trophies(float left, float right)
            {
                TrophySet set = TrophySet.Load();
                var shelf = new GameObject("Trophies").transform;
                shelf.SetParent(Place, false);
                int below = (set.trophies.Count + 1) / 2;
                foreach (float y in new[] { 1.30f, 2.14f })
                    Made("TrophyShelf", (left + right) * 0.5f, RoomD - 0.18f, 0f, y);
                for (int i = 0; i < set.trophies.Count; i++)
                {
                    bool up = i >= below;
                    int count = up ? set.trophies.Count - below : below, at = up ? i - below : i;
                    string id = set.trophies[i].locationId;
                    Transform model = set.wall.transform.Find(id);
                    if (!model)
                    {
                        Debug.LogError("[Бункер] На стене трофеев нет модели " + id);
                        continue;
                    }
                    GameObject copy = Object.Instantiate(model.gameObject, shelf);
                    copy.name = id;
                    copy.SetActive(true);
                    Bounds Size()
                    {
                        var parts = copy.GetComponentsInChildren<Renderer>();
                        Bounds b = parts[0].bounds;
                        foreach (Renderer part in parts)
                            b.Encapsulate(part.bounds);
                        return b;
                    }
                    Bounds size = Size();
                    copy.transform.localScale *= Mathf.Min((right - left) / below * 0.90f / size.size.x, 0.64f / size.size.y, 0.40f / size.size.z);
                    size = Size();
                    Vector3 want = Place.TransformPoint(new Vector3(left + (right - left) * (at + 0.5f) / count, (up ? 2.14f : 1.30f) + 0.05f, RoomD - 0.20f));
                    copy.transform.position += want - new Vector3(size.center.x, size.min.y, size.center.z);
                }
            }

            private void Living()
            {
                if (Level > 1)
                {
                    Made("BunkBed_1", -2.80f, RoomD - 0.62f, 0f);
                    Made("BunkBed_2", -0.42f, RoomD - 0.62f, 0f);
                    Prop("Rooms/furn_stove", 1.19f, 0.12f, 0f, 0f, 0.8f);
                    Made("BunkBed_3", 2.80f, RoomD - 0.62f, 0f);
                    foreach (float x in new[] { -2.80f, -0.42f, 2.80f })
                        Nap(x, 0.55f, RoomD - 0.62f, -0.35f, 180f);
                    foreach (float x in new[] { -2.80f, -0.42f, 2.80f }) // наверх лезут по лесенке
                        Nap(x, 1.50f, RoomD - 0.62f, 0.86f, 180f);
                }
                else // кровати вдоль стены: за высоким изножьем спящих не было бы видно
                    foreach (string bed in new[] { "Rooms/furn_bed_a", "Rooms/furn_bed_b", "", "Rooms/furn_bed_a" })
                    {
                        float x = bed.Length == 0 ? 1.22f : View.spots.Count == 0 ? -2.80f : View.spots.Count == 1 ? -0.46f : 2.82f;
                        if (bed.Length == 0)
                        {
                            Prop("Rooms/furn_stove", x, 0.12f);
                            continue;
                        }
                        Prop(bed, x, 0.12f, 270f, 0f, 0.93f);
                        Nap(x, 0.44f, RoomD - 0.12f - 0.54f, 0.2f, 180f);
                    }
                Thing("Rug", 0.4f, 1.95f);
                Spot(0.1f, 1.7f, 150f, BunkerPose.Stand, "rest");
                Spot(1.6f, 1.5f, 215f, BunkerPose.Stand, "rest");
                Spot(-1.6f, 1.5f, 160f, BunkerPose.Heal, "heal", "infirmary");
            }

            private void Garden()
            {
                string rack = Level > 2 ? "GrowRackTall" : "GrowRack";
                Made(rack, -2.35f, 3.75f, 0f);
                if (Level > 1)
                {
                    Made(rack, 0.35f, 3.75f, 0f);
                    Made("GrowBed", -1.2f, 2.35f, 0f);
                }
                else
                    Prop("Quarry/Sacks", 0.4f, 0.3f);
                Made("WaterTank", 2.95f, 3.7f, 0f);
                Spot(0.75f, 2.1f, -80f, Level > 1 ? BunkerPose.Dig : BunkerPose.Stand, Level > 1 ? "dig" : "water", "garden");
                if (Level > 1)
                    Spot(2.3f, 2.2f, 30f, BunkerPose.Heal, "water", "garden");
                else
                    Spot(2.3f, 2.2f, 30f, BunkerPose.Stand, "water");
                if (Level > 2)
                    Spot(-2.9f, 2.3f, 0f, BunkerPose.Heal, "harvest", "garden");
            }

            private void Water()
            {
                if (Level == 1)
                    Row("Quarry/WaterTank*0.9", "Quarry/WashStand", "OilDepot/PipeValve");
                else
                {
                    Made("WaterTank", -3.0f, 3.75f, 0f);
                    Made("WaterTank", -1.45f, 3.75f, 0f);
                    Thing("PipeStand", 0.75f, 0.15f);
                    Prop("Quarry/WashStand", 2.95f, 0.15f, 180f, 0f, 0.75f);
                }
                Made("WallPipes", 0f, RoomD - 0.25f, 0f, 2.55f);
                Spot(-0.35f, 2.3f, 20f, BunkerPose.Heal, "water", "water");
                if (Level > 1)
                    Spot(2.2f, 2.3f, 15f, BunkerPose.Heal, "water", "water");
                else
                    Spot(2.2f, 2.3f, 15f, BunkerPose.Stand, "water");
            }

            /// <summary>1 — жёлтый генератор с фермы, 2 — большой дизель, 3 — дизель и трансформатор.</summary>
            private void Generator()
            {
                if (Level == 1)
                {
                    Prop("Hospital/Generator", -1.9f, 0.5f);
                    Made("PowerPanel", 1.35f, RoomD - 0.22f, 0f);
                    Prop("OilDepot/Barrel_A", 3.1f, 0.35f, 195f);
                }
                else if (Level == 2)
                {
                    Prop("Quarry/Generator", -1.7f, 0.35f, 180f, 0f, 0.95f);
                    Made("PowerPanel", 1.5f, RoomD - 0.22f, 0f);
                    Prop("OilDepot/Barrel_A", 2.75f, 0.3f, 170f);
                    Prop("OilDepot/Barrel_A", 3.4f, 0.85f, 200f);
                }
                else
                {
                    Prop("Quarry/Generator", -2.05f, 0.3f, 180f, 0f, 0.88f);
                    Prop("Works/Trafo", 1.95f, 0.15f, 180f, 0f, 0.86f);
                }
                Made("WallCables", 0f, RoomD - 0.14f, 0f, 2.72f);
                Spot(Level == 3 ? 1.5f : 1.1f, Level == 3 ? 1.75f : 2.5f, 12f, BunkerPose.Stand, "generator");
                Spot(-0.5f, 1.7f, -40f, BunkerPose.Repair, "repair");
            }

            /// <summary>1 — кровать с капельницей и шкаф лекарств, 2 — вторая кровать, кислород, лампа хирурга.</summary>
            private void Infirmary()
            {
                Made("CrossSign", Level == 1 ? 0.55f : 0.1f, RoomD - 0.05f, 0f, 2.05f);
                Bed(-2.75f);
                Made("Screen", -0.95f, 3.4f, 62f);
                if (Level == 1)
                    Prop("Hospital/HBench", 0.6f, 0.15f);
                else
                {
                    Bed(0.75f);
                    Prop("Hospital/Oxygen", -1.45f, 0.1f);
                    Prop("Hospital/OpLamp", 1.75f, 0.9f, 180f, 0f, 0.85f);
                }
                Prop(Level == 1 ? "Hospital/MedShelf_B" : "Hospital/PharmShelf_A", 2.85f, 0.1f);
                Spot(Level == 1 ? 1.75f : 1.95f, 2.5f, 35f, BunkerPose.Heal, "heal", "infirmary");
                Spot(-0.9f, 1.75f, -40f, BunkerPose.Stand, "ward");
            }

            /// <summary>Стреляют вдоль комнаты: слева барьер, справа мишени. 2 — ружья и ящики, 3 — оружейный щит, мишени ездят.</summary>
            private void Range()
            {
                Made("Bullseye", 1.35f, RoomD - 0.05f, 0f, 2.35f);
                Made("FireLine", -1.55f, 3.1f, 0f);
                Made("BulletTrap", 3.68f, 3.45f, 0f);
                if (Level == 1)
                {
                    Prop("Hospital/HBench", -2.6f, 0.12f);
                    Prop("Quarry/Sacks", -0.35f, 0.2f);
                }
                else if (Level == 2)
                {
                    Prop("Quarry/GunRack", -2.55f, 0.1f);
                    Prop("Military/AmmoCrates_B", -0.3f, 0.1f, 180f, 0f, 0.75f);
                }
                else
                {
                    Prop("Military/WeaponRack", -2.45f, 0.1f, 180f, 0.85f);
                    Prop("Military/AmmoCrates_B", -2.6f, 0.1f, 180f, 0f, 0.8f);
                    Prop("Military/AmmoCrates_A", -0.35f, 0.1f, 180f, 0f, 0.72f);
                    Made("TargetRail", 2.15f, 3.35f, 0f, 2.75f);
                }
                for (int i = 0; i < 3; i++)
                {
                    GameObject target = Made(Level > 2 ? "TargetHung" : "Target", 1.25f + i * 0.9f, 4.0f - i * 0.55f, 42f);
                    if (Level > 2)
                    {
                        target.isStatic = false;
                        var ride = target.AddComponent<BunkerSlider>();
                        ride.reach = new Vector3(0.28f, 0f, 0f);
                        ride.period = 4.2f + i * 0.9f;
                    }
                }
                Spot(-2.35f, 3.05f, 90f, BunkerPose.Aim, "aim");
                Spot(-3.3f, 2.0f, 70f, BunkerPose.Stand, "aim_look"); // за спиной стрелка
            }

            /// <summary>1 — рация на столе, шкаф с журналами, 2 — два шкафа аппаратуры.</summary>
            private void Radio()
            {
                Made("RadioDesk", -1.75f, 3.95f, 0f);
                Made("Stool", -1.95f, 2.85f, 0f);
                if (Level == 1)
                    Prop("Treatment/Cabinet", 1.95f, 0.12f, 180f, 0f, 0.95f);
                else
                {
                    Prop("Military/Server", 0.75f, 0.1f);
                    Prop("Military/Server", 2.75f, 0.1f);
                }
                Made("SkyMap", Level == 1 ? 1.9f : 1.75f, RoomD - 0.05f, 0f, 2.42f);
                Made("AntennaLine", -3.1f, RoomD - 0.2f, 0f);
                Spot(-1.95f, 2.85f, 0f, BunkerPose.Sit, "radio");
                Spot(1.3f, 2.3f, 20f, BunkerPose.Stand, "listen");
            }

            /// <summary>Прилавок под полосатым навесом, продавец за ним. 1 — полки и ящики, 2 — высокий стеллаж, автомат, сейф.</summary>
            private void Trade()
            {
                Made("Counter", -1.35f, 2.85f, 0f);
                if (Level == 1)
                {
                    Prop("JunkOffice/Shelves", -1.6f, 0.08f, 180f, 0f, 0.95f);
                    Prop("MeatPlant/Pallets_A", 2.5f, 0.3f);
                }
                else
                {
                    Prop("MeatPlant/Rack_A", -2.4f, 0.05f, 180f, 0f, 0.92f);
                    Prop("JunkOffice/Shelves", 0.05f, 0.08f, 180f, 0f, 0.8f);
                    Prop("Park/Vending", 3.05f, 0.1f);
                    Prop("MeatPlant/Safe", 1.75f, 0.15f);
                }
                Spot(-1.35f, 3.4f, 180f, BunkerPose.Stand, "trade", "", 0.5f);
                Spot(0.75f, 1.9f, -62f, BunkerPose.Stand, "buy");
            }

            private void Empty()
            {
                Prop("Military/Rubble", -2.5f, 0.3f, 160f);
                Prop("MeatPlant/Pallets_A", 1.9f, 0.4f, 170f);
                Spot(0.6f, 2f, 200f, BunkerPose.Stand, "plan");
            }

            // ---------- Чего среди моделей нет ----------

            private GameObject Made(string id, float x, float z, float yaw, float y = 0f)
            {
                Mesh mesh = Shape(id).Save(BunkerFolder + id + ".asset");
                GameObject go = LabModel(Place, id, mesh, BunkerMaterial("M_BunkerPlain", null));
                go.transform.localPosition = new Vector3(x, y, z);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Vector3 size = mesh.bounds.size;
                Shadow(x, z, size, y);
                return go;
            }

            public static SlabMesh Shape(string id)
            {
                var m = new SlabMesh { Grounded = false };
                void B(Color c, float x0, float y0, float z0, float x1, float y1, float z1)
                {
                    m.Tint = c;
                    m.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), y0 > 0.2f);
                }
                void T(Color c, float r, params Vector3[] path)
                {
                    m.Tint = c;
                    int sides = r > 0.2f ? 20 : 10;
                    m.Tube(path, r, sides, 0f, Color.white);
                    m.Disc(path[0], path[0] - path[1], r, sides);
                    m.Disc(path[path.Length - 1], path[path.Length - 1] - path[path.Length - 2], r, sides);
                }
                Color steel = Rgb(0.46f, 0.49f, 0.51f), dark = Rgb(0.20f, 0.21f, 0.23f), white = Rgb(0.74f, 0.77f, 0.76f), soil = Rgb(0.27f, 0.19f, 0.13f), wood = Rgb(0.50f, 0.35f, 0.21f);
                var dice = new System.Random(id.Length * 31);
                float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
                void Plant(float x, float y, float z, float high, int kind)
                {
                    Color leaf = kind == 0 ? Rgb(0.36f, 0.66f, 0.22f) : kind == 1 ? Rgb(0.24f, 0.52f, 0.20f) : Rgb(0.52f, 0.72f, 0.26f);
                    int blades = kind == 1 ? 7 : 6;
                    float spin = R(0f, 6f);
                    for (int i = 0; i < blades; i++)
                    {
                        float a = spin + i * Mathf.PI * 2f / blades, lean = R(0.45f, 0.8f), tall = high * R(0.75f, 1.1f);
                        Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-way.z, 0f, way.x) * high * 0.24f, root = new Vector3(x, y, z);
                        Vector3 middle = root + way * tall * lean * 0.55f + Vector3.up * tall * 0.62f, tip = root + way * tall * lean + Vector3.up * tall * (kind == 1 ? 0.95f : 0.6f);
                        m.Tint = leaf * R(0.82f, 1.1f);
                        foreach (float face in new[] { 1f, -1f })
                        {
                            Vector3 up = Vector3.Cross(side, middle - root).normalized * face;
                            m.Quad(root - side * 0.15f, root + side * 0.15f, middle + side, middle - side, up);
                            m.Quad(middle - side, middle + side, tip + side * 0.1f, tip - side * 0.1f, up);
                        }
                    }
                    if (kind == 1)
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 at = new Vector3(x + R(-0.12f, 0.12f), y + high * R(0.3f, 0.7f), z - R(0.06f, 0.14f));
                            m.Tint = Rgb(0.86f, 0.20f, 0.12f);
                            Ball(at, 0.045f);
                        }
                }
                void Ball(Vector3 at, float r)
                {
                    Vector3 On(int i, int k)
                    {
                        float a = i * Mathf.PI / 3f, h = k * Mathf.PI / 4f - Mathf.PI * 0.5f;
                        return at + new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h)) * r;
                    }
                    for (int i = 0; i < 6; i++)
                        for (int k = 1; k < 3; k++)
                            m.Quad(On(i, k), On(i, k + 1), On(i + 1, k + 1), On(i + 1, k), On(i, k) + On(i + 1, k + 1) - at * 2f);
                }
                switch (id)
                {
                    case "GrowRack": // две полки: салат внизу, помидоры сверху, над каждой лампа; у высокого стеллажа полок три
                    case "GrowRackTall":
                    {
                        int shelves = id == "GrowRack" ? 2 : 3;
                        float step = shelves == 2 ? 1.05f : 0.93f, foot = shelves == 2 ? 0.45f : 0.28f, high = foot + step * shelves - 0.05f;
                        foreach (float x in new[] { -1.2f, 1.12f })
                            foreach (float z in new[] { -0.42f, 0.34f })
                                B(steel, x, 0f, z, x + 0.08f, high, z + 0.08f);
                        for (int shelf = 0; shelf < shelves; shelf++)
                        {
                            float y = foot + shelf * step;
                            bool salad = shelf % 2 == 0;
                            B(white, -1.18f, y, -0.44f, 1.18f, y + 0.20f, 0.42f);
                            B(soil, -1.12f, y + 0.20f, -0.38f, 1.12f, y + 0.215f, 0.36f);
                            for (int i = 0; i < 6; i++)
                                foreach (float z in new[] { -0.2f, 0.18f })
                                    Plant(-0.95f + i * 0.38f + R(-0.04f, 0.04f), y + 0.2f, z, salad ? 0.30f : 0.46f, salad ? (i % 2) * 2 : 1);
                            B(dark, -1.1f, y + step - 0.13f, -0.12f, 1.1f, y + step - 0.07f, 0.10f);
                            B(Rgb(1f, 0.62f, 0.92f) * 1.6f, -1.05f, y + step - 0.155f, -0.09f, 1.05f, y + step - 0.13f, 0.07f);
                        }
                        T(Rgb(0.25f, 0.45f, 0.62f), 0.035f, new Vector3(-1.25f, 0.1f, 0.3f), new Vector3(-1.25f, 2.3f, 0.3f));
                        break;
                    }
                    case "GrowBed": // низкая грядка: здесь рыхлят тяпкой
                        B(wood, -1.5f, 0f, -0.45f, 1.5f, 0.24f, -0.38f);
                        B(wood, -1.5f, 0f, 0.38f, 1.5f, 0.24f, 0.45f);
                        B(wood, -1.5f, 0f, -0.45f, -1.43f, 0.24f, 0.45f);
                        B(wood, 1.43f, 0f, -0.45f, 1.5f, 0.24f, 0.45f);
                        B(soil, -1.43f, 0f, -0.38f, 1.43f, 0.18f, 0.38f);
                        for (int i = 0; i < 6; i++)
                            foreach (float z in new[] { -0.16f, 0.18f })
                                Plant(-1.25f + i * 0.34f, 0.17f, z, 0.30f + (i % 3) * 0.05f, i % 2 * 2);
                        break;
                    case "WaterTank":
                        T(Rgb(0.30f, 0.52f, 0.68f), 0.62f, new Vector3(0f, 0.12f, 0f), new Vector3(0f, 1.75f, 0f));
                        T(Rgb(0.24f, 0.43f, 0.57f), 0.65f, new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0.63f, 0f));
                        T(Rgb(0.24f, 0.43f, 0.57f), 0.65f, new Vector3(0f, 1.25f, 0f), new Vector3(0f, 1.33f, 0f));
                        T(steel, 0.24f, new Vector3(0f, 1.75f, 0f), new Vector3(0f, 1.9f, 0f));
                        B(dark, -0.7f, 0f, -0.7f, 0.7f, 0.12f, 0.7f);
                        T(steel, 0.05f, new Vector3(-0.3f, 0.3f, -0.5f), new Vector3(-0.3f, 0.3f, -0.8f), new Vector3(-0.3f, 0.18f, -0.85f));
                        T(steel, 0.05f, new Vector3(0f, 1.85f, 0f), new Vector3(0f, 2.5f, 0.1f), new Vector3(-1.2f, 2.55f, 0.3f));
                        break;
                    case "BunkBed_1": // двухъярусная кровать: у каждой свои одеяла
                    case "BunkBed_2":
                    case "BunkBed_3":
                    {
                        Color[] wool = { Rgb(0.66f, 0.24f, 0.18f), Rgb(0.26f, 0.44f, 0.60f), Rgb(0.78f, 0.58f, 0.24f), Rgb(0.34f, 0.52f, 0.34f) };
                        int first = id[id.Length - 1] - '1';
                        Color plank = Rgb(0.62f, 0.43f, 0.25f), sheet = Rgb(0.86f, 0.83f, 0.75f);
                        foreach (float x in new[] { -1.18f, 1.09f }) // между спинками 2,2 м: лежащий с вытянутыми ступнями — 2,1
                            foreach (float z in new[] { -0.47f, 0.38f })
                                B(wood, x, 0f, z, x + 0.09f, 1.98f, z + 0.09f);
                        for (int deck = 0; deck < 2; deck++)
                        {
                            float y = 0.30f + deck * 0.95f;
                            Color cover = wool[(first + deck * 2) % wool.Length];
                            B(plank, -1.10f, y, -0.45f, 1.10f, y + 0.14f, -0.39f);
                            B(plank, -1.10f, y, 0.39f, 1.10f, y + 0.14f, 0.45f);
                            foreach (float x in new[] { -1.165f, 1.115f }) // спинки
                                B(plank, x, y + 0.20f, -0.38f, x + 0.05f, y + 0.50f, 0.38f);
                            B(sheet, -1.10f, y + 0.05f, -0.385f, 1.10f, y + 0.24f, 0.385f);
                            B(Rgb(0.94f, 0.92f, 0.86f), -1.08f, y + 0.24f, -0.28f, -0.70f, y + 0.33f, 0.28f);
                            B(cover, -0.44f, y + 0.02f, -0.475f, 1.10f, y + 0.28f, 0.40f);
                            B(cover * 1.25f, -0.52f, y + 0.02f, -0.480f, -0.38f, y + 0.29f, 0.40f);
                            foreach (float x in new[] { 0.10f, 0.56f }) // полосы
                                B(cover * 0.72f, x, y + 0.015f, -0.482f, x + 0.07f, y + 0.285f, 0.40f);
                        }
                        foreach (float x in new[] { 0.70f, 1.02f }) // лесенка
                            B(wood, x, 0f, -0.56f, x + 0.06f, 1.62f, -0.50f);
                        for (int i = 0; i < 4; i++)
                            B(plank, 0.74f, 0.28f + i * 0.34f, -0.55f, 1.04f, 0.33f + i * 0.34f, -0.51f);
                        break;
                    }
                    case "Mattress": // полосатый матрас на полу, подушка справа
                        B(Rgb(0.72f, 0.68f, 0.58f), -1.10f, 0f, -0.40f, 1.10f, 0.14f, 0.40f);
                        for (int i = 0; i < 6; i++)
                            B(Rgb(0.44f, 0.50f, 0.58f), -0.98f + i * 0.31f, 0.005f, -0.405f, -0.90f + i * 0.31f, 0.145f, 0.405f);
                        B(Rgb(0.90f, 0.88f, 0.80f), 0.70f, 0.14f, -0.27f, 1.07f, 0.22f, 0.27f);
                        break;
                    case "TrophyShelf":
                        B(wood, -1.95f, 0f, -0.18f, 1.95f, 0.05f, 0.18f);
                        foreach (float x in new[] { -1.6f, 0f, 1.6f })
                            B(dark, x - 0.02f, -0.16f, 0.02f, x + 0.02f, 0f, 0.18f);
                        break;
                    case "WallMap": // карта округи: рамка, дороги, лес и красные флажки
                        B(wood, -1.45f, 0f, -0.03f, 1.45f, 1.45f, 0.05f);
                        B(Rgb(0.80f, 0.74f, 0.56f), -1.37f, 0.08f, -0.045f, 1.37f, 1.37f, -0.02f);
                        foreach (var (x0, y0, x1, y1, tint) in new[]
                        {
                            (-1.25f, 0.85f, -0.60f, 1.28f, Rgb(0.44f, 0.58f, 0.32f)), (-0.20f, 0.95f, 0.35f, 1.30f, Rgb(0.50f, 0.62f, 0.36f)), (0.55f, 0.16f, 1.28f, 0.50f, Rgb(0.44f, 0.58f, 0.32f)),
                            (0.85f, 0.70f, 1.30f, 1.25f, Rgb(0.36f, 0.56f, 0.70f)), (-1.28f, 0.16f, -0.95f, 0.45f, Rgb(0.62f, 0.56f, 0.48f)), (-0.25f, 0.30f, 0.15f, 0.55f, Rgb(0.62f, 0.56f, 0.48f)),
                        })
                            B(tint, x0, y0, -0.05f, x1, y1, -0.04f);
                        B(dark, -1.30f, 0.62f, -0.055f, 1.30f, 0.66f, -0.04f);
                        B(dark, -0.48f, 0.12f, -0.055f, -0.44f, 1.32f, -0.04f);
                        B(dark, 0.42f, 0.64f, -0.055f, 0.46f, 1.30f, -0.04f);
                        foreach (var (x, y) in new[] { (-0.46f, 0.64f), (-1.10f, 0.30f), (-0.90f, 1.05f), (0.10f, 1.10f), (0.44f, 0.90f), (-0.05f, 0.42f), (1.00f, 0.34f), (1.05f, 0.98f) })
                        {
                            B(dark, x - 0.008f, y, -0.10f, x + 0.008f, y + 0.17f, -0.08f);
                            B(Rgb(0.84f, 0.16f, 0.10f), x, y + 0.08f, -0.11f, x + 0.13f, y + 0.17f, -0.08f);
                        }
                        break;
                    case "WallPipes": // трубы под потолком вдоль всей стены
                        foreach (var (y, r, tint) in new[] { (0.42f, 0.09f, Rgb(0.30f, 0.52f, 0.68f)), (0.12f, 0.06f, steel) })
                        {
                            T(tint, r, new Vector3(-4.25f, y, 0f), new Vector3(4.25f, y, 0f));
                            for (float x = -3.2f; x < 3.5f; x += 1.6f)
                                T(dark, r + 0.025f, new Vector3(x - 0.05f, y, 0f), new Vector3(x + 0.05f, y, 0f));
                        }
                        foreach (float x in new[] { -3.0f, -1.45f })
                            T(Rgb(0.30f, 0.52f, 0.68f), 0.06f, new Vector3(x, 0.42f, -0.05f), new Vector3(x, -0.72f, -0.35f));
                        break;
                    case "PowerPanel": // щит: стрелки, рубильники, лампочки и кабели вверх
                        B(Rgb(0.42f, 0.47f, 0.46f), -0.75f, 0.12f, -0.20f, 0.75f, 1.95f, 0.20f);
                        B(dark, -0.80f, 0f, -0.22f, 0.80f, 0.12f, 0.22f);
                        B(Rgb(0.56f, 0.61f, 0.59f), -0.70f, 0.95f, -0.225f, 0.70f, 1.88f, -0.20f);
                        B(Rgb(0.52f, 0.56f, 0.54f), -0.70f, 0.20f, -0.225f, -0.02f, 0.88f, -0.20f);
                        B(Rgb(0.52f, 0.56f, 0.54f), 0.02f, 0.20f, -0.225f, 0.70f, 0.88f, -0.20f);
                        for (int i = 0; i < 3; i++)
                        {
                            float x = -0.44f + i * 0.44f;
                            T(dark, 0.15f, new Vector3(x, 1.66f, -0.22f), new Vector3(x, 1.66f, -0.25f));
                            T(Rgb(0.92f, 0.89f, 0.78f), 0.125f, new Vector3(x, 1.66f, -0.24f), new Vector3(x, 1.66f, -0.262f));
                            T(Rgb(0.75f, 0.12f, 0.08f), 0.010f, new Vector3(x, 1.61f, -0.268f), new Vector3(x + 0.07f - i * 0.05f, 1.74f, -0.268f));
                            B((i == 2 ? Rgb(1f, 0.25f, 0.15f) : Rgb(0.35f, 1f, 0.35f)) * 1.5f, x - 0.035f, 1.40f, -0.25f, x + 0.035f, 1.47f, -0.22f);
                        }
                        for (int i = 0; i < 5; i++)
                        {
                            float x = -0.52f + i * 0.26f;
                            B(dark, x - 0.06f, 1.02f, -0.25f, x + 0.06f, 1.30f, -0.22f);
                            B(i == 3 ? Rgb(0.80f, 0.18f, 0.12f) : Rgb(0.92f, 0.70f, 0.20f), x - 0.035f, i == 3 ? 1.06f : 1.17f, -0.30f, x + 0.035f, i == 3 ? 1.15f : 1.26f, -0.25f);
                        }
                        foreach (float x in new[] { -0.10f, 0.10f })
                            B(dark, x - 0.02f, 0.48f, -0.25f, x + 0.02f, 0.62f, -0.22f);
                        for (int i = 0; i < 4; i++)
                            T(i % 2 == 0 ? dark : Rgb(0.55f, 0.22f, 0.14f), 0.035f, new Vector3(-0.45f + i * 0.3f, 1.95f, 0.08f), new Vector3(-0.45f + i * 0.3f, 2.85f, 0.08f));
                        break;
                    case "WallCables": // лоток с кабелями вдоль всей стены
                        B(steel, -4.25f, 0f, -0.16f, 4.25f, 0.03f, 0.12f); // до середины стены: у объединённых комнат трубы и кабели сходятся
                        B(steel, -4.25f, 0.03f, -0.16f, 4.25f, 0.09f, -0.14f);
                        for (int i = 0; i < 4; i++)
                            T(i % 2 == 0 ? dark : i == 1 ? Rgb(0.60f, 0.24f, 0.15f) : Rgb(0.80f, 0.60f, 0.18f), 0.032f, new Vector3(-4.25f, 0.07f + (i % 2) * 0.03f, -0.09f + i * 0.06f), new Vector3(4.25f, 0.07f + (i % 2) * 0.03f, -0.09f + i * 0.06f));
                        for (float x = -3.2f; x < 3.5f; x += 1.6f)
                            B(dark, x - 0.03f, -0.02f, -0.17f, x + 0.03f, 0.55f, -0.15f);
                        break;
                    case "CrossSign": // зелёная светящаяся вывеска с белым крестом
                        B(dark, -0.48f, 0f, -0.06f, 0.48f, 0.96f, 0.05f);
                        B(Rgb(0.16f, 0.62f, 0.40f) * 1.3f, -0.43f, 0.05f, -0.08f, 0.43f, 0.91f, -0.05f);
                        B(Color.white * 1.6f, -0.11f, 0.14f, -0.10f, 0.11f, 0.82f, -0.07f);
                        B(Color.white * 1.6f, -0.34f, 0.37f, -0.10f, 0.34f, 0.59f, -0.07f);
                        break;
                    case "Screen": // ширма из трёх створок
                        for (int i = 0; i < 3; i++)
                        {
                            float z0 = i % 2 == 0 ? -0.22f : 0.22f, x0 = -0.72f + i * 0.48f;
                            var a = new Vector3(x0, 0f, z0);
                            var b = new Vector3(x0 + 0.48f, 0f, -z0);
                            foreach (Vector3 post in new[] { a, b })
                                T(steel * 1.4f, 0.022f, post, post + Vector3.up * 1.72f);
                            foreach (float y in new[] { 0.22f, 1.68f })
                                T(steel * 1.4f, 0.018f, a + Vector3.up * y, b + Vector3.up * y);
                            Vector3 face = Vector3.Cross(Vector3.up, b - a).normalized;
                            face = face.z > 0f ? -face : face;
                            for (int fold = 0; fold < 6; fold++) // складки ткани
                            {
                                Vector3 p = Vector3.Lerp(a, b, 0.04f + fold * 0.92f / 6f), q = Vector3.Lerp(a, b, 0.04f + (fold + 1) * 0.92f / 6f);
                                m.Tint = (fold % 2 == 0 ? Rgb(0.66f, 0.86f, 0.86f) : Rgb(0.54f, 0.76f, 0.78f));
                                foreach (float way in new[] { 1f, -1f })
                                    m.Quad(p + Vector3.up * 0.26f, q + Vector3.up * 0.26f, q + Vector3.up * 1.66f, p + Vector3.up * 1.66f, face * way);
                            }
                        }
                        break;
                    case "Bullseye": // знак тира на стене
                        for (int i = 0; i < 5; i++)
                            T(i == 4 ? Rgb(0.95f, 0.78f, 0.20f) : i % 2 == 0 ? Rgb(0.80f, 0.18f, 0.12f) : Rgb(0.94f, 0.90f, 0.80f), 0.62f - i * 0.13f, new Vector3(0f, 0.3f, 0.04f), new Vector3(0f, 0.3f, -0.03f - i * 0.012f));
                        break;
                    case "FireLine": // барьер стрелка: доски и мешок под цевьё
                        foreach (float z in new[] { -0.62f, 0.54f })
                            B(wood, -0.09f, 0f, z, 0.09f, 0.98f, z + 0.09f);
                        for (int i = 0; i < 3; i++)
                            B(Rgb(0.60f, 0.42f, 0.25f) * (1f - i % 2 * 0.12f), -0.06f, 0.10f + i * 0.28f, -0.66f, 0.06f, 0.34f + i * 0.28f, 0.66f);
                        B(wood, -0.22f, 0.94f, -0.68f, 0.22f, 1.00f, 0.68f);
                        m.Tint = Rgb(0.62f, 0.56f, 0.38f);
                        T(Rgb(0.62f, 0.56f, 0.38f), 0.10f, new Vector3(0.02f, 1.08f, -0.30f), new Vector3(0.02f, 1.08f, 0.22f));
                        B(Rgb(0.36f, 0.42f, 0.24f), -0.15f, 1.00f, 0.34f, 0.13f, 1.16f, 0.60f);
                        break;
                    case "BulletTrap": // стена из мешков за мишенями
                        for (int row = 0; row < 6; row++)
                            for (int i = 0; i < 4; i++)
                            {
                                float z = -1.05f + i * 0.52f + (row % 2) * 0.22f, y = 0.13f + row * 0.235f;
                                T(Rgb(0.60f, 0.53f, 0.36f) * R(0.84f, 1.06f), 0.145f, new Vector3(R(-0.03f, 0.03f), y, z), new Vector3(R(-0.03f, 0.03f), y, z + 0.47f));
                            }
                        break;
                    case "Target": // щит с силуэтом: на стойке, у третьего уровня висит на рельсе
                    case "TargetHung":
                    {
                        bool hung = id == "TargetHung";
                        float y = hung ? 0.95f : 0.78f;
                        Color paper = Rgb(0.95f, 0.90f, 0.76f), ink = Rgb(0.15f, 0.16f, 0.18f);
                        B(hung ? steel : wood, -0.36f, y, -0.02f, 0.36f, y + 1.06f, 0.02f);
                        B(paper, -0.33f, y + 0.03f, -0.035f, 0.33f, y + 1.03f, -0.02f);
                        B(ink, -0.25f, y + 0.08f, -0.045f, 0.25f, y + 0.60f, -0.035f); // плечи
                        B(ink, -0.17f, y + 0.60f, -0.045f, 0.17f, y + 0.68f, -0.035f);
                        T(ink, 0.125f, new Vector3(0f, y + 0.82f, -0.03f), new Vector3(0f, y + 0.82f, -0.045f));
                        T(paper, 0.17f, new Vector3(0f, y + 0.36f, -0.04f), new Vector3(0f, y + 0.36f, -0.052f));
                        T(ink, 0.125f, new Vector3(0f, y + 0.36f, -0.04f), new Vector3(0f, y + 0.36f, -0.058f));
                        T(Rgb(0.86f, 0.18f, 0.12f), 0.07f, new Vector3(0f, y + 0.36f, -0.04f), new Vector3(0f, y + 0.36f, -0.064f));
                        if (hung)
                            foreach (float x in new[] { -0.24f, 0.24f })
                                T(dark, 0.014f, new Vector3(x, y + 1.05f, 0f), new Vector3(x * 0.4f, 2.76f, 0f));
                        else
                        {
                            foreach (float x in new[] { -0.28f, 0.22f })
                                B(wood, x, 0f, 0.02f, x + 0.06f, y + 0.6f, 0.07f);
                            B(wood, -0.40f, 0f, -0.22f, 0.40f, 0.06f, 0.26f);
                        }
                        break;
                    }
                    case "TargetRail": // рельсы под потолком
                        for (int i = 0; i < 3; i++)
                        {
                            float x = -0.9f + i * 0.9f, z = 0.65f - i * 0.55f;
                            B(steel, x - 0.55f, 0f, z - 0.05f, x + 0.55f, 0.07f, z + 0.05f);
                            foreach (float side in new[] { -0.5f, 0.46f })
                                B(dark, x + side, 0.07f, z - 0.02f, x + side + 0.04f, 0.56f, z + 0.02f);
                        }
                        break;
                    case "RadioDesk": // стол, большая рация со светящейся шкалой, микрофон, наушники, лампа
                    {
                        Color body = Rgb(0.33f, 0.38f, 0.30f), amber = Rgb(1f, 0.56f, 0.16f) * 1.3f, plank = Rgb(0.58f, 0.41f, 0.25f);
                        B(plank, -1.45f, 0.76f, -0.46f, 1.45f, 0.84f, 0.46f);
                        B(wood, -1.38f, 0f, -0.38f, -0.72f, 0.76f, 0.40f);
                        for (int i = 0; i < 3; i++)
                        {
                            B(plank * 0.9f, -1.34f, 0.08f + i * 0.225f, -0.40f, -0.76f, 0.28f + i * 0.225f, -0.38f);
                            B(steel, -1.12f, 0.17f + i * 0.225f, -0.43f, -0.98f, 0.20f + i * 0.225f, -0.40f);
                        }
                        foreach (float z in new[] { -0.38f, 0.32f })
                            B(wood, 1.28f, 0f, z, 1.36f, 0.76f, z + 0.08f);
                        B(body, -0.86f, 0.84f, -0.10f, 0.86f, 1.74f, 0.42f);
                        B(dark, -0.90f, 0.84f, -0.12f, 0.90f, 0.90f, 0.44f);
                        B(dark, -0.90f, 1.70f, -0.12f, 0.90f, 1.76f, 0.44f);
                        B(body * 1.25f, -0.80f, 0.94f, -0.13f, 0.80f, 1.66f, -0.10f);
                        foreach (float x in new[] { -0.50f, 0.50f }) // два круглых прибора
                        {
                            T(dark, 0.215f, new Vector3(x, 1.40f, -0.11f), new Vector3(x, 1.40f, -0.16f));
                            T(amber, 0.18f, new Vector3(x, 1.40f, -0.14f), new Vector3(x, 1.40f, -0.168f));
                            T(Rgb(0.20f, 0.10f, 0.05f), 0.012f, new Vector3(x, 1.33f, -0.175f), new Vector3(x + (x < 0f ? 0.09f : -0.06f), 1.52f, -0.175f));
                        }
                        B(dark, -0.24f, 1.28f, -0.15f, 0.24f, 1.56f, -0.12f); // шкала
                        B(amber, -0.21f, 1.31f, -0.16f, 0.21f, 1.53f, -0.14f);
                        for (int i = 0; i < 7; i++)
                            B(dark, -0.185f + i * 0.06f, 1.34f, -0.166f, -0.175f + i * 0.06f, i % 3 == 0 ? 1.49f : 1.43f, -0.158f);
                        B(Rgb(0.85f, 0.14f, 0.10f), 0.05f, 1.32f, -0.17f, 0.065f, 1.52f, -0.158f);
                        for (int i = 0; i < 5; i++)
                            T(i == 2 ? Rgb(0.80f, 0.20f, 0.14f) : dark, i == 2 ? 0.075f : 0.05f, new Vector3(-0.56f + i * 0.28f, 1.06f, -0.12f), new Vector3(-0.56f + i * 0.28f, 1.06f, -0.20f));
                        for (int i = 0; i < 3; i++)
                            B((i == 0 ? Rgb(0.3f, 1f, 0.35f) : i == 1 ? Rgb(1f, 0.7f, 0.2f) : Rgb(1f, 0.25f, 0.15f)) * 1.5f, -0.12f + i * 0.10f, 1.19f, -0.145f, -0.08f + i * 0.10f, 1.23f, -0.12f);
                        // микрофон на гибкой ножке
                        T(dark, 0.09f, new Vector3(0.52f, 0.84f, -0.28f), new Vector3(0.52f, 0.87f, -0.28f));
                        T(steel, 0.014f, new Vector3(0.52f, 0.86f, -0.28f), new Vector3(0.50f, 1.02f, -0.27f), new Vector3(0.42f, 1.14f, -0.33f));
                        T(dark, 0.045f, new Vector3(0.44f, 1.12f, -0.31f), new Vector3(0.36f, 1.19f, -0.39f));
                        // наушники висят сбоку
                        T(dark, 0.018f, new Vector3(0.93f, 1.30f, 0.02f), new Vector3(0.95f, 1.46f, 0.06f), new Vector3(0.95f, 1.52f, 0.15f), new Vector3(0.95f, 1.46f, 0.24f), new Vector3(0.93f, 1.30f, 0.28f));
                        foreach (float z in new[] { 0.02f, 0.28f })
                            T(Rgb(0.55f, 0.20f, 0.14f), 0.075f, new Vector3(0.90f, 1.26f, z), new Vector3(0.97f, 1.26f, z));
                        B(Rgb(0.90f, 0.87f, 0.76f), -0.55f, 0.84f, -0.42f, -0.22f, 0.855f, -0.18f); // журнал
                        T(steel, 0.015f, new Vector3(-1.15f, 0.84f, 0.1f), new Vector3(-1.25f, 1.18f, 0.1f), new Vector3(-1.05f, 1.42f, -0.05f));
                        T(Rgb(0.22f, 0.46f, 0.34f), 0.10f, new Vector3(-1.05f, 1.44f, -0.05f), new Vector3(-1.00f, 1.34f, -0.09f));
                        T(amber, 0.08f, new Vector3(-1.005f, 1.35f, -0.086f), new Vector3(-0.998f, 1.333f, -0.092f));
                        T(Rgb(0.74f, 0.22f, 0.16f), 0.05f, new Vector3(1.15f, 0.84f, -0.12f), new Vector3(1.15f, 0.95f, -0.12f)); // кружка
                        break;
                    }
                    case "Stool":
                        T(Rgb(0.55f, 0.22f, 0.16f), 0.20f, new Vector3(0f, 0.44f, 0f), new Vector3(0f, 0.50f, 0f));
                        T(steel, 0.03f, new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0.44f, 0f));
                        T(dark, 0.17f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0.05f, 0f));
                        break;
                    case "AntennaLine": // кабель антенны уходит в потолок
                        T(dark, 0.035f, new Vector3(0.55f, 1.5f, 0f), new Vector3(0.30f, 1.62f, 0.08f), new Vector3(0.10f, 1.95f, 0.10f), new Vector3(0f, 2.3f, 0.10f), new Vector3(0f, 3.45f, 0.10f));
                        foreach (float y in new[] { 2.45f, 2.95f })
                            B(steel, -0.07f, y, 0.02f, 0.07f, y + 0.06f, 0.16f);
                        B(steel, -0.16f, 3.25f, -0.04f, 0.16f, 3.48f, 0.16f);
                        break;
                    case "SkyMap": // карта частот: волны и метки принятых сигналов
                        B(dark, -0.95f, 0f, -0.02f, 0.95f, 0.82f, 0.05f);
                        B(Rgb(0.10f, 0.24f, 0.22f), -0.90f, 0.05f, -0.035f, 0.90f, 0.77f, -0.02f);
                        for (int i = 1; i < 6; i++)
                            B(Rgb(0.20f, 0.44f, 0.38f), -0.90f + i * 0.30f, 0.05f, -0.040f, -0.89f + i * 0.30f, 0.77f, -0.034f);
                        for (int i = 0; i < 34; i++)
                        {
                            float x = -0.86f + i * 0.0515f, y = 0.40f + Mathf.Sin(i * 0.75f) * 0.20f * Mathf.Exp(-Mathf.Abs(x) * 1.1f) + Mathf.Sin(i * 2.1f) * 0.05f;
                            B(Rgb(0.45f, 1f, 0.55f) * 1.5f, x, y, -0.050f, x + 0.052f, y + 0.035f, -0.040f);
                        }
                        break;
                    case "Counter": // прилавок: весы, касса, банки, полосатый навес на стойках
                    {
                        Color plank = Rgb(0.64f, 0.45f, 0.27f), red = Rgb(0.80f, 0.22f, 0.15f), cream = Rgb(0.95f, 0.90f, 0.78f);
                        for (int i = 0; i < 7; i++)
                            B(plank * (i % 2 == 0 ? 1f : 0.88f), -1.45f + i * 0.4143f, 0.06f, -0.30f, -1.05f + i * 0.4143f, 0.92f, -0.24f);
                        B(wood, -1.45f, 0f, -0.28f, 1.45f, 0.06f, 0.26f);
                        foreach (float x in new[] { -1.45f, 1.39f })
                            B(wood, x, 0.06f, -0.24f, x + 0.06f, 0.92f, 0.26f);
                        B(Rgb(0.46f, 0.30f, 0.18f), -1.55f, 0.92f, -0.38f, 1.55f, 1.00f, 0.32f);
                        foreach (float x in new[] { -1.52f, 1.44f })
                            B(wood, x, 1.00f, -0.34f, x + 0.08f, 2.52f, -0.26f);
                        B(wood, -1.56f, 2.50f, -0.36f, 1.56f, 2.58f, -0.24f);
                        for (int i = 0; i < 10; i++) // навес: скат и зубчатый край
                        {
                            float x0 = -1.60f + i * 0.32f, x1 = x0 + 0.32f;
                            m.Tint = i % 2 == 0 ? red : cream;
                            Vector3 a = new Vector3(x0, 2.42f, -0.72f), b = new Vector3(x1, 2.42f, -0.72f), c = new Vector3(x1, 2.86f, 0.10f), d = new Vector3(x0, 2.86f, 0.10f), up = new Vector3(0f, 1f, -0.5f);
                            m.Quad(a, b, c, d, up);
                            m.Quad(a, b, c, d, -up);
                            var tip = new Vector3((x0 + x1) * 0.5f, 2.22f, -0.72f);
                            m.Quad(a, b, new Vector3(x1 - 0.06f, 2.27f, -0.72f), new Vector3(x0 + 0.06f, 2.27f, -0.72f), Vector3.back);
                            m.Quad(new Vector3(x0 + 0.06f, 2.27f, -0.72f), new Vector3(x1 - 0.06f, 2.27f, -0.72f), tip + Vector3.right * 0.04f, tip - Vector3.right * 0.04f, Vector3.back);
                        }
                        // весы с чашами
                        B(dark, 0.72f, 1.00f, -0.16f, 1.18f, 1.05f, 0.10f);
                        T(Rgb(0.80f, 0.62f, 0.26f), 0.022f, new Vector3(0.95f, 1.05f, -0.03f), new Vector3(0.95f, 1.42f, -0.03f));
                        T(Rgb(0.80f, 0.62f, 0.26f), 0.018f, new Vector3(0.66f, 1.36f, -0.03f), new Vector3(1.24f, 1.42f, -0.03f));
                        foreach (var (x, y) in new[] { (0.66f, 1.14f), (1.24f, 1.20f) })
                        {
                            T(Rgb(0.86f, 0.68f, 0.30f), 0.13f, new Vector3(x, y, -0.03f), new Vector3(x, y + 0.03f, -0.03f));
                            foreach (float side in new[] { -0.1f, 0.1f })
                                T(dark, 0.006f, new Vector3(x + side, y + 0.03f, -0.03f), new Vector3(x, y + 0.22f, -0.03f));
                        }
                        // касса и банки
                        B(Rgb(0.34f, 0.44f, 0.50f), -1.30f, 1.00f, -0.20f, -0.85f, 1.20f, 0.14f);
                        B(Rgb(0.44f, 0.55f, 0.61f), -1.27f, 1.20f, -0.04f, -0.88f, 1.38f, 0.12f);
                        B(Rgb(0.95f, 0.85f, 0.45f) * 1.2f, -1.20f, 1.25f, -0.05f, -0.95f, 1.34f, -0.03f);
                        for (int i = 0; i < 3; i++)
                        {
                            T(i == 0 ? Rgb(0.84f, 0.42f, 0.18f) : i == 1 ? Rgb(0.46f, 0.62f, 0.26f) : Rgb(0.76f, 0.24f, 0.24f), 0.065f, new Vector3(-0.55f + i * 0.17f, 1.00f, -0.12f), new Vector3(-0.55f + i * 0.17f, 1.17f, -0.12f));
                            T(steel, 0.068f, new Vector3(-0.55f + i * 0.17f, 1.17f, -0.12f), new Vector3(-0.55f + i * 0.17f, 1.20f, -0.12f));
                        }
                        break;
                    }
                    case "Anvil":
                        T(wood, 0.26f, Vector3.zero, new Vector3(0f, 0.52f, 0f));
                        B(dark, -0.16f, 0.52f, -0.12f, 0.16f, 0.60f, 0.12f);
                        B(dark, -0.09f, 0.60f, -0.07f, 0.09f, 0.70f, 0.07f);
                        B(Rgb(0.34f, 0.36f, 0.38f), -0.26f, 0.70f, -0.10f, 0.24f, 0.82f, 0.10f);
                        B(Rgb(0.34f, 0.36f, 0.38f), 0.24f, 0.74f, -0.05f, 0.42f, 0.81f, 0.05f);
                        break;
                }
                return m;
            }
        }
    }
}
