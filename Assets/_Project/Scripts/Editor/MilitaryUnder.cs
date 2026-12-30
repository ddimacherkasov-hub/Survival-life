using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Нижний ярус Военного сектора. Лежит в той же сцене севернее базы (z от <see cref="MilUnderZ"/>), камера сверху его не видит.
    /// Три отсека, у каждого свой генератор: 1 — юг (лифт, насосная, караулка), 2 — середина (лаборатория, камеры), 3 — север
    /// (вентиляция, рубка связи). Круглый зал изолятора посередине севера заварен: там будет бой с Седьмым. Координаты здесь — от угла яруса.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float MilUnderZ = 320f, MilUnderHalf = 70f, MilUnderDeep = 112f;

        private static readonly (string name, Rect area, int group)[] MilUnderPlan =
        {
            ("GenSouth", Rect.MinMaxRect(-70f, 0f, -44f, 18f), 1), ("Pumps", Rect.MinMaxRect(-44f, 0f, -14f, 18f), 1), ("Lift", Rect.MinMaxRect(-14f, 0f, 14f, 18f), 1),
            ("Watch", Rect.MinMaxRect(14f, 0f, 42f, 18f), 1), ("GenEast", Rect.MinMaxRect(42f, 0f, 70f, 18f), 1), ("HallSouth", Rect.MinMaxRect(-70f, 18f, 70f, 26f), 1),
            ("Tanks", Rect.MinMaxRect(-70f, 26f, -38f, 60f), 2), ("Lab", Rect.MinMaxRect(-38f, 26f, -4f, 60f), 2), ("Cross", Rect.MinMaxRect(-4f, 26f, 4f, 60f), 2),
            ("Cells", Rect.MinMaxRect(4f, 26f, 70f, 60f), 2), ("HallNorth", Rect.MinMaxRect(-70f, 60f, 70f, 68f), 3),
            ("Vent", Rect.MinMaxRect(-70f, 68f, -36f, 112f), 3), ("Isolator", Rect.MinMaxRect(-36f, 68f, 36f, 112f), 3), ("Radio", Rect.MinMaxRect(36f, 68f, 70f, 112f), 3),
        };

        private static Rect Under(Rect r) => new Rect(r.x, r.y + MilUnderZ, r.width, r.height);
        private static Rect[] MilUnderRooms => MilUnderPlan.Select(r => Under(r.area)).ToArray();
        private static Rect UnderRoom(string name) => Under(MilUnderPlan.First(r => r.name == name).area);
        private static Rect MilUnderArea => Rect.MinMaxRect(-MilUnderHalf - 3f, MilUnderZ - 3f, MilUnderHalf + 3f, MilUnderZ + MilUnderDeep + 3f);
        private static readonly string MilUnderSplat = PropsFolder + "MilitaryGround/UnderSplat.png";

        private static readonly (string id, float x, float z, float facing)[] MilUnderGuards =
        {
            ("company_shooter", 20f, 13f, 200f), ("company_shield", 34f, 13f, 180f), ("company_sapper", 10f, 43f, 270f), ("company_shooter", 50f, 80f, 180f), ("company_sniper", 60f, 64f, 270f),
        };

        private static ZombieZoneSpawner.Zone[] MilUnderZones() => new (string name, int count)[]
        {
            ("GenSouth", 4), ("Pumps", 5), ("GenEast", 4), ("HallSouth", 6), ("Tanks", 7), ("Lab", 7), ("Cells", 10), ("HallNorth", 6), ("Vent", 5), ("Radio", 5),
        }.Select(z => IndZone("Under" + z.name, z.name == "Radio" ? Under(Rect.MinMaxRect(49.5f, 68f, 70f, 112f)) : UnderRoom(z.name), z.count)).ToArray(); // в запертой рубке зомби нет

        private static Material MilBlack()
        {
            const string path = "Assets/_Project/Art/Models/Props/MilitaryGround/M_UnderSolid.mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made == null)
            {
                made = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
                AssetDatabase.CreateAsset(made, path);
            }
            return made;
        }

        /// <summary>Чёрная толща вокруг подземелья: видна только внизу (<see cref="LowerLevel"/>).</summary>
        private static GameObject UnderBeyond(Transform parent, Rect r)
        {
            var solid = new GameObject("Beyond");
            solid.transform.SetParent(parent, false);
            const float gap = 0.4f, wide = 120f, far = 90f;
            UnderBlack(solid.transform, Rect.MinMaxRect(r.xMin - wide, r.yMin - far, r.xMax + wide, r.yMin - gap), 0.7f);
            UnderBlack(solid.transform, Rect.MinMaxRect(r.xMin - wide, r.yMax + gap, r.xMax + wide, r.yMax + far), 0.7f);
            UnderBlack(solid.transform, Rect.MinMaxRect(r.xMin - wide, r.yMin - gap, r.xMin - gap, r.yMax + gap), 0.7f);
            UnderBlack(solid.transform, Rect.MinMaxRect(r.xMax + gap, r.yMin - gap, r.xMax + wide, r.yMax + gap), 0.7f);
            solid.SetActive(false);
            return solid;
        }

        private static void UnderBlack(Transform parent, Rect r, float y)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Solid";
            quad.transform.SetParent(parent, false);
            quad.transform.SetPositionAndRotation(new Vector3(r.center.x, y, r.center.y), Quaternion.Euler(90f, 0f, 0f));
            quad.transform.localScale = new Vector3(r.width, r.height, 1f);
            var skin = quad.GetComponent<MeshRenderer>();
            skin.sharedMaterial = MilBlack();
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void MilUnderground(WorksSite s)
        {
            const float u = MilUnderZ;
            GroundPiece(s.Environment, "UnderGround", MilUnderArea.xMin, MilUnderArea.xMax, MilUnderArea.yMin, MilUnderArea.yMax, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            HideJunkBox(JunkChild(s.Environment, "UnderGround"));
            Material hall = SplatFloor(MilUnderSplat, MilUnderArea, "M_UnderHall.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png", false),
                clean = SplatFloor(MilUnderSplat, MilUnderArea, "M_UnderLab.mat", "MeatPlant/Concrete.png", "Hospital/Lino.png", false);
            hall.SetColor("_Tint", new Color(0.74f, 0.78f, 0.78f));
            clean.SetColor("_Tint", new Color(0.78f, 0.84f, 0.82f));
            foreach (var (name, area, _) in MilUnderPlan)
            {
                MeatFloor(s.Root, "Floor_Under" + name, Under(area), 0.01f, name == "Lab" || name == "Tanks" || name == "Cells" || name == "Radio" ? clean : hall);
                s.Rooms.Add(Under(area));
            }

            // ---------- Стены ----------
            string[] walls = new[] { "BkW_A", "BkW_B", "BkW_A", "BkW_C", "BkW_A", "BkW_D", "BkW_E" }.Select(k => Ml + k).ToArray();
            int count = 0;
            void Row(float z, float from, float to, params float[] doors)
            {
                s.Wall("UnderX" + (++count), true, u + z, from, to, doors.Select(d => (d, 4f)).ToArray(), walls, 4f, 3.6f, 0.7f, Ml + "BkPost");
                foreach (float d in doors)
                    s.Door(Ml + "BkDoor", new Vector3(d, 0f, u + z), 4f, Vector3.back);
            }
            void Column(float x, float from, float to, params float[] doors)
            {
                s.Wall("UnderZ" + (++count), false, x, u + from, u + to, doors.Select(d => (u + d, 4f)).ToArray(), walls, 4f, 3.6f, 0.7f, Ml + "BkPost");
                foreach (float d in doors)
                    s.Door(Ml + "BkDoor", new Vector3(x, 0f, u + d), 4f, Vector3.left);
            }
            Row(0f, -70f, 70f);
            Row(18f, -70f, 70f, -57f, -29f, -9f, 9f, 28f, 56f);
            Row(26f, -70f, 70f, -54f, -20f, 0f, 20f, 56f);
            Row(60f, -70f, 70f, -54f, -20f, 0f, 38f);
            Row(68f, -70f, 70f, -53f, 0f, 53f);
            Row(112f, -70f, 70f);
            Column(-70f, 0f, 112f);
            Column(70f, 0f, 112f);
            foreach (var (x, door) in new[] { (-44f, 9f), (-14f, -1f), (14f, -1f), (42f, 9f) })
                if (door > 0f) Column(x, 0f, 18f, door);
                else Column(x, 0f, 18f);
            Column(-38f, 26f, 60f, 43f);
            Column(-4f, 26f, 60f, 43f);
            Column(4f, 26f, 60f, 43f);
            Column(-36f, 68f, 112f);
            Column(36f, 68f, 112f, 103f); // дверь в рубку, где держат Нору
            Row(96f, 36f, 48f);
            Column(48f, 96f, 112f);
            for (float x = 14f; x < 69f; x += 8f)
                if (Mathf.Abs(x - 38f) > 1f)
                    Column(x, 48f, 60f);

            // ---------- Свет ----------
            Transform lampRoot = JunkDistrict(s.Environment, "UnderLamps");
            var bulbs = new Dictionary<int, List<Renderer>> { [1] = new List<Renderer>(), [2] = new List<Renderer>(), [3] = new List<Renderer>() };
            // Лампа висит на северной стене комнаты и светит в неё
            void Glow(float x, float wall, int group, float range = 11f)
            {
                bulbs[group].Add(MilBulb(lampRoot, new Vector3(x, 2.85f, u + wall - 0.5f), new Vector3(1.7f, 0.2f, 0.16f), MilLampOff));
                var at = new Vector3(x, 2.7f, u + wall - 1.5f);
                s.Lit(at, range, new Color(0.80f, 0.94f, 1f) * 0.92f, group, bulbs[group].Count % 5 == 0);
            }
            foreach (var (x, wall, group) in new[]
                     {
                         (-63f, 18f, 1), (-50f, 18f, 1), (-37f, 18f, 1), (-20f, 18f, 1), (0f, 18f, 1), (19f, 18f, 1), (36f, 18f, 1), (48f, 18f, 1), (64f, 18f, 1),
                         (-64f, 26f, 1), (-44f, 26f, 1), (-30f, 26f, 1), (-10f, 26f, 1), (10f, 26f, 1), (32f, 26f, 1), (46f, 26f, 1), (65f, 26f, 1),
                         (-64f, 60f, 2), (-44f, 60f, 2), (-31f, 60f, 2), (-10f, 60f, 2), (10f, 60f, 2), (22f, 60f, 2), (32f, 60f, 2), (50f, 60f, 2), (64f, 60f, 2),
                         (-64f, 68f, 3), (-42f, 68f, 3), (-24f, 68f, 3), (-10f, 68f, 3), (12f, 68f, 3), (30f, 68f, 3), (44f, 68f, 3), (64f, 68f, 3),
                         (-62f, 112f, 3), (-46f, 112f, 3), (44f, 112f, 3), (62f, 112f, 3),
                     })
                Glow(x, wall, group);
            // Середина больших комнат: лампы на колоннах
            foreach (var (x, z, group) in new[] { (-54f, 38f, 2), (-22f, 36f, 2), (24f, 38f, 2), (52f, 38f, 2), (-53f, 88f, 3), (53f, 88f, 3) })
            {
                s.Put(Wk + "Column", x, u + z);
                Glow(x, z - 0.2f, group, 13f);
            }
            // Аварийные красные горят всегда: по ним видно двери
            foreach (var (x, z) in new[] { (-9f, 18f), (9f, 18f), (-57f, 18f), (56f, 18f), (0f, 26f), (0f, 60f), (-54f, 26f), (20f, 26f), (-53f, 68f), (53f, 68f), (0f, 68f), (38f, 60f) })
            {
                MilBulb(lampRoot, new Vector3(x, 3.05f, u + z - 0.52f), new Vector3(0.5f, 0.22f, 0.2f), MilLampRed);
                s.Lit(new Vector3(x, 2.6f, u + z - 1.2f), 5.6f, new Color(1f, 0.20f, 0.12f) * 0.85f, 9, false);
            }

            // ---------- Генераторы ----------
            Transform power = JunkDistrict(s.Environment, "UnderPower");
            void Generator(int group, float x, float z, float from, float to)
            {
                var root = new GameObject("Generator_" + group);
                root.transform.SetParent(power, false);
                root.transform.position = new Vector3(x, 0f, u + z);
                Transform body = MilLoose(root.transform, Ml + "Dynamo", root.transform.position).transform;
                var solid = root.AddComponent<BoxCollider>();
                solid.center = new Vector3(0f, 0.9f, 0f);
                solid.size = new Vector3(3.5f, 1.8f, 1.6f);
                s.Take(Ml + "Dynamo", new Rect(x - 1.8f, u + z - 0.9f, 3.6f, 1.8f));
                s.Free.Add(new Rect(x - 2f, u + z - 3.4f, 4f, 2.4f));
                bulbs[group].Add(MilBulb(root.transform, new Vector3(x + 1.3f, 1.45f, u + z - 0.95f), new Vector3(0.24f, 0.24f, 0.12f), MilLampOff));
                root.AddComponent<HoldSpot>().SetupInEditor(4f, 2.8f, 3.8f, 26f, false, 2.9f, "ui.raid.lower_start", "ui.raid.lower_lost", new Vector3(0f, 0f, -1.2f));
                root.AddComponent<LowerPower>().SetupInEditor(group, Rect.MinMaxRect(-MilUnderHalf, u + from, MilUnderHalf, u + to), body, bulbs[group].ToArray(), MilLampOn);
            }
            Generator(1, -62f, 10f, 0f, 26f);
            Generator(2, 58f, 10f, 26f, 60f);
            Generator(3, -60f, 100f, 60f, 112f);

            // ---------- Спуски ----------
            HoldSpot Spot(string name, Vector3 at, string started)
            {
                var go = new GameObject(name);
                go.transform.SetParent(power, false);
                go.transform.position = at;
                return go.AddComponent<HoldSpot>().SetupInEditor(2.5f, 1.9f, 2.6f, 0f, true, 3.4f, started, "");
            }
            s.Put(Ml + "LiftTop", 0f, u + 12f);
            s.Free.Add(Rect.MinMaxRect(-3f, u + 1f, 3f, u + 10f));
            s.Put(Ml + "Ladder", MilVent.x + 0f, MilVent.z + 0.7f);
            s.Put(Ml + "Ladder", -52f, u + 111.2f);
            s.Free.Add(Rect.MinMaxRect(-55f, u + 104f, -49f, u + 111f));
            var ways = new[]
            {
                new LowerLevel.Way
                {
                    top = Spot("LiftDown", MilLift + Vector3.back * 0.6f, "ui.raid.lift_down"), bottom = Spot("LiftUp", new Vector3(0f, 0f, u + 11.4f), "ui.raid.lift_up"),
                    topStand = MilLift + Vector3.back * 3.4f, bottomStand = new Vector3(0f, 0f, u + 8f),
                },
                new LowerLevel.Way
                {
                    top = Spot("VentDown", MilVent + Vector3.back * 0.3f, "ui.raid.vent_down"), bottom = Spot("VentUp", new Vector3(-52f, 0f, u + 109.8f), "ui.raid.vent_up"),
                    topStand = MilVent + Vector3.back * 3.4f, bottomStand = new Vector3(-52f, 0f, u + 106.4f),
                },
            };
            GameObject solid = UnderBeyond(power, Rect.MinMaxRect(-MilUnderHalf, u, MilUnderHalf, u + MilUnderDeep));
            power.gameObject.AddComponent<LowerLevel>().SetupInEditor(solid, ways, new Bounds(new Vector3(0f, 0f, u + MilUnderDeep * 0.5f), new Vector3(MilUnderHalf * 2f + 6f, 10f, MilUnderDeep + 6f)));

            // ---------- Обстановка ----------
            void All(string id, params (float x, float z)[] places)
            {
                foreach (var (x, z) in places) s.Put(id, x, u + z);
            }
            // Насосная: трубы, насосы, лужа
            All(Tp + "BigPump", (-38f, 13.6f), (-22f, 13.6f));
            All(Tp + "BigValve", (-30f, 5f));
            s.Air("FX_WorksVent", -26f, 0.8f, u + 8f);
            // Караулка
            All(Ml + "WeaponRack", (24f, 16.6f), (33f, 16.6f));
            All(Ml + "Bunk", (17f, 3f), (17f, 6f), (39f, 4f));
            All("OilDepot/Desk", (28f, 8f));
            All(Ml + "Console", (24f, 3f));
            // Колбы: ряд целых и разбитых, у разбитых натекло
            foreach (var (x, z, broken) in new[] { (-64f, 52f, false), (-58f, 52f, true), (-50f, 52f, false), (-44f, 52f, false), (-64f, 44f, true), (-58f, 44f, false), (-50f, 45f, true), (-64f, 32f, false), (-46f, 32f, false) })
                s.Put(Ml + (broken ? "TankB" : "TankA"), x, u + z);
            s.Puddle(-60f, u + 48f, (0f, 0f, 1.9f), (2.2f, -0.6f, 1.3f));
            s.Puddle(-48f, u + 40f, (0f, 0f, 1.7f), (-1.8f, 0.7f, 1.2f));
            foreach (var (x, z) in new[] { (-64f, 50f), (-50f, 50f), (-44f, 50f), (-58f, 42f), (-64f, 30f), (-46f, 30f) }) // растворы светятся сами
                s.Lit(new Vector3(x, 1.6f, u + z), 4.6f, new Color(0.45f, 1f, 0.35f) * 0.7f, 9, false);
            // Лаборатория
            All("Hospital/LabBench_A", (-32f, 56f), (-26f, 50f));
            All("Hospital/LabBench_B", (-14f, 56f), (-32f, 33f));
            All("Hospital/LabBench_C", (-12f, 50f));
            All("Hospital/Autopsy", (-22f, 45f));
            All(Ml + "Chair", (-14f, 34f), (-30f, 42f));
            All(Ml + "Console", (-26f, 57.6f), (-9f, 57.6f));
            All(Ml + "Server", (-36f, 51f));
            All(Ml + "Gurney", (-10f, 40f));
            All("Hospital/Hood", (-34f, 28.6f));
            // Камеры: у каждой решётка на полширины, у выломанных прутья наружу
            for (int i = 0; i < 8; i++)
            {
                float x = 8f + i * 8f;
                if (Mathf.Abs(x - 40f) < 3f || x > 66f) continue;
                s.Put(Ml + (i % 3 == 1 ? "CellB" : "CellA"), x, u + 48f);
                s.Put(i % 2 == 0 ? Ml + "Bunk" : "Hospital/Cot_B", x, u + 57f);
                if (i % 3 == 0) s.Put(Ml + "Ring", x + 2.4f, u + 59.2f);
            }
            All(Ml + "Gurney", (30f, 42f), (58f, 33f));
            All(Ml + "Chair", (44f, 30f));
            MilBags(s, 14f, u + 36f, 6f);
            MilBags(s, 44f, u + 42f, 6f);
            // Коридоры: осыпи, каталки, баррикада
            All(Ml + "Rubble", (-38f, 23.6f), (42f, 21f), (-32f, 65f), (24f, 62.6f));
            All(Ml + "Gurney", (-15f, 20.6f), (62f, 62f));
            MilBags(s, 26f, u + 22f, 5f, true);
            MilBags(s, -12f, u + 64f, 5f, true);
            s.Air("FX_WorksSparks", -38f, 2.6f, u + 24f);
            s.Air("FX_WorksSparks", 26f, 2.6f, u + 66f);
            s.Air("FX_WorksVent", 48f, 0.4f, u + 22f);
            // Вентиляция
            All(Tp + "Blower", (-44f, 100f));
            All(Tp + "BigPipe", (-62f, 80f));
            s.Air("FX_WorksVent", -47f, 1f, u + 96f);
            // Рубка связи, в углу за дверью в зал держат Нору
            MilNoraCell(s, power, lampRoot);
            All(Ml + "Console", (44f, 109.6f), (50f, 109.6f), (62f, 109.6f));
            All(Ml + "Server", (56f, 110f), (66.6f, 104f), (66.6f, 98f));
            All("OilDepot/Desk", (54f, 100f), (60f, 94f));
            All(Tp + "Cabinet", (45.8f, 98.4f), (52f, 90f));
            All(Ml + "Bunk", (41f, 78f), (45.4f, 108.6f));
            MilSevenHall(s, power, lampRoot);

            foreach (var (x, z) in new[]
                     {
                         (-67f, 4f), (-46.4f, 4f), (-40f, 3f), (-17f, 3f), (20f, 10f), (39f, 14f), (45f, 3f), (67f, 4f), (-67f, 38f), (-41f, 57f), (-7f, 29f), (-35f, 58f), (-20f, 57.6f),
                         (12f, 57.6f), (28f, 57.6f), (52f, 57.6f), (67f, 29f), (32f, 29f), (-67f, 72f), (-39f, 109f), (-67f, 109f), (39f, 109f), (67f, 90f), (45f, 72f), (-67f, 64f), (67f, 22f),
                     })
                s.Crate(x, u + z);
            foreach (var (name, step, seed, ids) in new (string, float, int, string[])[]
                     {
                         ("GenSouth", 5.6f, 301, new[] { "OilDepot/Barrel_A", Tp + "PipePile", "Hospital/FuelDrum", Ml + "FootLocker" }), ("Pumps", 6f, 302, new[] { Tp + "PipePile", "OilDepot/Barrel_B", Wk + "Bin" }),
                         ("Lift", 5.4f, 303, new[] { Ml + "AmmoCrates_A", "MeatPlant/Pallets_A", Ml + "FootLocker" }), ("Watch", 5.2f, 304, new[] { Ml + "FootLocker", Wk + "Locker", Ml + "AmmoCrates_B" }),
                         ("GenEast", 5.6f, 305, new[] { Ml + "LongCrate", "Hospital/FuelDrum", Ml + "AmmoCrates_A", "Quarry/Reel" }), ("Tanks", 6.4f, 306, new[] { "Hospital/LabBench_C", "Treatment/ToxBarrel", "Hospital/Oxygen", "Treatment/ToxDrums" }),
                         ("Lab", 6.2f, 307, new[] { "Hospital/MedShelf_A", "Hospital/Gurney", "Hospital/Drawers", Tp + "Cabinet", "Hospital/LabBench_B" }), ("Cells", 7f, 308, new[] { "Hospital/BodyBag", Ml + "Rubble", "Hospital/Gurney", Ml + "FootLocker" }),
                         ("Vent", 6.6f, 309, new[] { Tp + "PipePile", Ml + "Rubble", "Hospital/FuelDrum", Wk + "Bin", Tp + "Vent" }), ("Radio", 6f, 310, new[] { Tp + "Cabinet", Ml + "FootLocker", "Hospital/Drawers", Ml + "Server", "Quarry/Reel" }),
                     })
                s.FillRoom(UnderRoom(name), step, 1.5f, seed, ids);
            PaintSplat(s, MilUnderSplat, MilUnderArea, 1024, 1024, MilUnderRooms, new List<Rect> { MilUnderArea }, new Rect[0], null);
        }
    }
}
