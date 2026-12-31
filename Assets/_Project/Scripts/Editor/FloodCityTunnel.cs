using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Тоннель Затопленного города: дорога под рекой к Научному комплексу. Лежит в той же сцене севернее реки (z от <see cref="TunnelZ"/>),
    /// камера сверху его не видит. Две трубы с запада на восток, между ними служебные комнаты с генератором. Ближняя половина сухая:
    /// к воротам не подойти, пока не открыты шлюзы рынка и порта. Дальняя под водой навсегда: её держит главный затвор на пристани.
    /// Темнота, спуск и свой снимок карты — <see cref="LowerLevel"/>. Координаты z здесь — от южной стены тоннеля.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float TunnelZ = 320f, TunnelWest = -60f, TunnelEast = 46f, TunnelDeep = 44f, TunnelRoomsEnd = 8f;
        private const string TunnelSplat = CityFolder + "TunnelSplat.png";

        private static readonly (string name, Rect area)[] TunnelPlan =
        {
            ("South", Rect.MinMaxRect(TunnelWest, 0f, TunnelEast, 16f)), ("North", Rect.MinMaxRect(TunnelWest, 28f, TunnelEast, TunnelDeep)),
            ("Guard", Rect.MinMaxRect(TunnelWest, 16f, -38f, 28f)), ("Stores", Rect.MinMaxRect(-38f, 16f, -14f, 28f)), ("Power", Rect.MinMaxRect(-14f, 16f, TunnelRoomsEnd, 28f)),
        };

        private static Rect Below(Rect r) => new Rect(r.x, r.y + TunnelZ, r.width, r.height);
        private static Rect[] TunnelRooms => TunnelPlan.Select(r => Below(r.area)).ToArray();
        private static Rect TunnelArea => Rect.MinMaxRect(TunnelWest - 3f, TunnelZ - 3f, TunnelEast + 3f, TunnelZ + TunnelDeep + 3f);

        // Лужи на сухой половине: x, z, радиус, глубина
        private static readonly (float x, float z, float r, float depth)[] TunnelPools = { (-24f, 7f, 5f, 0.3f), (-7f, 8f, 6f, 0.55f), (-42f, 37f, 5f, 0.3f), (-7f, 34f, 6.5f, 0.55f), (-27f, 21f, 4f, 0.25f) };

        private static readonly (float x, float z)[] TunnelDead = { (-7f, 8f), (8f, 4f), (9f, 12f), (-7f, 34f), (8f, 31.5f), (9f, 40f) };

        /// <summary>Глубина в тоннеле: дно уходит под воду к востоку, обратно она не поднимется и не упадёт.</summary>
        private static float TunnelDepth(float x, float worldZ)
        {
            float z = worldZ - TunnelZ, depth = -0.45f;
            if (z > 16f && z < 28f && x > TunnelRoomsEnd)
                return -1f; // толща между трубами
            foreach (var p in TunnelPools)
            {
                float far = Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z)) / p.r + (Mathf.PerlinNoise(x * 0.3f + 40f, z * 0.3f + 9f) - 0.5f) * 0.5f;
                depth = Mathf.Max(depth, Mathf.Lerp(p.depth, -0.45f, Mathf.SmoothStep(0f, 1f, far)));
            }
            if (z > 16f && z < 28f)
                return depth;
            float down = (x - 3f + (Mathf.PerlinNoise(z * 0.22f + 7f, 3f) - 0.5f) * 5f) / 16f;
            return Mathf.Max(depth, Mathf.Lerp(-0.45f, 2.6f, Mathf.SmoothStep(0f, 1f, down)));
        }

        private static ZombieZoneSpawner.Zone[] TunnelZones()
        {
            const float u = TunnelZ;
            string[] road = { "walker", "runner", "spitter" };
            return new[]
            {
                CityZone("TunnelSouth", -46f, u + 2f, 3f, u + 14f, 4, 2, 2, road), CityZone("TunnelNorth", -56f, u + 30f, 3f, u + 42f, 5, 2, 3, "walker", "runner", "brute"),
                CityZone("TunnelGuard", -58f, u + 18f, -40f, u + 26f, 2, 1, 2, road), CityZone("TunnelStores", -36f, u + 18f, -16f, u + 26f, 2, 1, 2, road),
                CityZone("TunnelDiver", -14f, u + 30f, 4f, u + 42f, 1, 1, 1, "diver"),
            };
        }

        /// <summary>Ящики тоннеля — самые богатые в городе. Энергоячеек, снарядов 40 мм и деталей радио здесь нет, как и в другой добыче.</summary>
        private static LootTable TunnelLoot(EnvContext ctx) => SaveLootTable("LT_CityTunnel", 3, 4, ctx.Items,
            ("ammo_rifle", 20, 34, 0.8f), ("ammo_rifle_ap", 12, 22, 0.6f), ("ammo_rifle_inc", 8, 16, 0.35f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 12, 20, 0.3f),
            ("metal", 4, 7, 0.6f), ("parts", 3, 6, 0.85f), ("fuel", 2, 4, 0.5f), ("cloth", 2, 4, 0.25f), ("food_can", 2, 3, 0.3f), ("water", 1, 3, 0.25f),
            ("medkit", 1, 1, 0.35f), ("bandage", 1, 3, 0.3f), ("grenade", 1, 2, 0.35f), ("molotov", 1, 2, 0.15f), ("serum", 1, 1, 0.1f),
            ("assault_rifle_fragment", 1, 1, 0.25f), ("armor_plate", 1, 2, 0.35f));

        private static FloodWater CityTunnel(WorksSite s, Transform wetOnly)
        {
            const float u = TunnelZ;
            GroundPiece(s.Environment, "TunnelGround", TunnelArea.xMin, TunnelArea.xMax, TunnelArea.yMin, TunnelArea.yMax, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            HideJunkBox(JunkChild(s.Environment, "TunnelGround"));
            Material road = SplatFloor(TunnelSplat, TunnelArea, "M_TunnelRoad.mat", "OilDepot/Slab.png", "MeatPlant/Asphalt2.png", false),
                rooms = SplatFloor(TunnelSplat, TunnelArea, "M_TunnelRooms.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png", false);
            road.SetColor("_Tint", new Color(0.80f, 0.84f, 0.86f));
            rooms.SetColor("_Tint", new Color(0.76f, 0.80f, 0.80f));
            foreach (var (name, area) in TunnelPlan)
            {
                MeatFloor(s.Root, "Floor_Tunnel" + name, Below(area), 0.01f, area.height > 14f ? road : rooms);
                s.Rooms.Add(Below(area));
            }

            // ---------- Стены ----------
            string[] walls = PlantKinds("TunI_A", "TunI_B", "TunI_D", "TunI_A", "TunI_D"); // без TunI_C: там труба с кислотой Очистных
            int count = 0;
            void Row(float z, float from, float to, params float[] doors)
            {
                s.Wall("TunnelX" + (++count), true, u + z, from, to, doors.Select(d => (d, 4f)).ToArray(), walls, 4f, 3.5f, 0.66f, Tp + "TunPost");
                foreach (float d in doors)
                    s.Door(Ml + "BkDoor", new Vector3(d, 0f, u + z), 4f, Vector3.back);
            }
            void Column(float x, float from, float to, params float[] doors)
            {
                s.Wall("TunnelZ" + (++count), false, x, u + from, u + to, doors.Select(d => (u + d, 4f)).ToArray(), walls, 4f, 3.5f, 0.66f, Tp + "TunPost");
                foreach (float d in doors)
                    s.Door(Ml + "BkDoor", new Vector3(x, 0f, u + d), 4f, Vector3.left);
            }
            Row(0f, TunnelWest, TunnelEast);
            Row(16f, TunnelWest, TunnelEast, -49f, -26f, -3f);
            Row(28f, TunnelWest, TunnelEast, -49f, 2f);
            Row(TunnelDeep, TunnelWest, TunnelEast);
            Column(TunnelWest, 0f, TunnelDeep);
            Column(TunnelEast, 0f, 16f); // глухой конец: в сухом городе до него доходят
            Column(TunnelEast, 28f, TunnelDeep);
            Column(-38f, 16f, 28f, 22f);
            Column(-14f, 16f, 28f);
            Column(TunnelRoomsEnd, 16f, 28f);

            // ---------- Свет ----------
            Transform lampRoot = JunkDistrict(s.Environment, "TunnelLamps"), power = JunkDistrict(s.Environment, "TunnelPower");
            var bulbs = new List<Renderer>(); // ламп немного, зато свет широкий: каждая рядом с героем стоит телефону времени
            foreach (var (x, wall) in new[]
                     {
                         (-54f, 16f), (-36f, 16f), (-17f, 16f), (4f, 16f), (-43f, 28f), (-26f, 28f), (-7f, 28f), (-52f, 44f), (-34f, 44f), (-16f, 44f), (2f, 44f),
                     })
            {
                bulbs.Add(MilBulb(lampRoot, new Vector3(x, 2.85f, u + wall - 0.5f), new Vector3(1.7f, 0.2f, 0.16f), MilLampOff));
                s.Lit(new Vector3(x, 2.7f, u + wall - 1.5f), 13.5f, new Color(1f, 0.86f, 0.62f), 1, bulbs.Count % 5 == 0); // натриевые, как в настоящем тоннеле
            }
            // Аварийные красные горят всегда: у дверей и дальше над водой, чтобы было видно, что дорога идёт туда
            foreach (var (x, z) in new[] { (-49f, 16f), (-3f, 16f), (2f, 28f), (20f, 16f), (20f, 44f) })
            {
                MilBulb(lampRoot, new Vector3(x, 3.05f, u + z - 0.52f), new Vector3(0.5f, 0.22f, 0.2f), MilLampRed);
                s.Lit(new Vector3(x, 2.6f, u + z - 1.2f), x > TunnelRoomsEnd ? 7.5f : 5.6f, new Color(1f, 0.20f, 0.12f) * 0.85f, 9, x > TunnelRoomsEnd);
            }

            // ---------- Генератор ----------
            var generator = new GameObject("Generator");
            generator.transform.SetParent(power, false);
            generator.transform.position = new Vector3(-9.5f, 0f, u + 24.4f);
            Transform body = MilLoose(generator.transform, Ml + "Dynamo", generator.transform.position).transform;
            var solid = generator.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.9f, 0f);
            solid.size = new Vector3(3.5f, 1.8f, 1.6f);
            s.Take(Ml + "Dynamo", new Rect(-11.3f, u + 23.5f, 3.6f, 1.8f));
            s.Free.Add(new Rect(-11.5f, u + 20.5f, 4f, 3f));
            generator.AddComponent<HoldSpot>().SetupInEditor(4f, 2.8f, 3.8f, 26f, false, 2.9f, "ui.raid.lower_start", "ui.raid.lower_lost", new Vector3(0f, 0f, -1.2f));
            generator.AddComponent<LowerPower>().SetupInEditor(1, Below(Rect.MinMaxRect(TunnelWest, 0f, TunnelEast, TunnelDeep)), body, bulbs.ToArray(), MilLampOn);

            // ---------- Ворота: на берегу у плотины и внизу ----------
            HoldSpot Spot(string name, Vector3 at, string started)
            {
                var go = new GameObject(name);
                go.transform.SetParent(power, false);
                go.transform.position = at;
                return go.AddComponent<HoldSpot>().SetupInEditor(2.5f, 1.9f, 2.6f, 0f, true, 3.4f, started, "");
            }
            s.Put(Ml + "BkSeal", TunnelWest + 0.8f, u + 8f, 90f);
            s.Free.Add(Rect.MinMaxRect(TunnelWest + 1f, u + 3f, -49f, u + 13f));
            var way = new LowerLevel.Way
            {
                top = Spot("GateDown", new Vector3(CityTunnelGate.x, 0f, CityTunnelGate.z - 1.8f), "ui.raid.tunnel_in"), bottom = Spot("GateUp", new Vector3(TunnelWest + 2.8f, 0f, u + 8f), "ui.raid.tunnel_out"),
                topStand = CityTunnelGate + Vector3.back * 5.2f, bottomStand = new Vector3(TunnelWest + 6.4f, 0f, u + 8f),
            };
            GameObject beyond = UnderBeyond(power, Below(Rect.MinMaxRect(TunnelWest, 0f, TunnelEast, TunnelDeep)));
            UnderBlack(beyond.transform, Below(Rect.MinMaxRect(TunnelRoomsEnd + 0.4f, 16.4f, TunnelEast + 0.4f, 27.6f)), 3.45f); // толща между трубами
            power.gameObject.AddComponent<LowerLevel>().SetupInEditor(beyond, new[] { way },
                new Bounds(new Vector3(TunnelArea.center.x, 0f, TunnelArea.center.y), new Vector3(TunnelArea.width, 10f, TunnelArea.height))).SetWordsInEditor("ui.raid.tunnel_first", "ui.raid.tunnel_again", "city_tunnel");
            // У воды: почему дальше не пройти
            foreach (float z in new[] { 8f, 36f })
            {
                var note = new GameObject("WaterNote");
                note.transform.SetParent(wetOnly, false);
                note.transform.position = new Vector3(10f, 0f, u + z);
                note.AddComponent<NoticeSpot>().SetupInEditor(9f, 8f, "", "", "ui.raid.tunnel_water");
            }
            FloodWater flood = BuildFloodWater(s.Environment, "WaterTunnel", Below(Rect.MinMaxRect(TunnelWest, 0f, TunnelEast, TunnelDeep)), TunnelDepth, TunnelDrop, CityFolder + "WaterTunnel.asset");

            // ---------- Обстановка ----------
            void All(string id, params (float x, float z, float yaw)[] places)
            {
                foreach (var (x, z, yaw) in places) s.Put(id, x, u + z, yaw);
            }
            // Южная труба: пробка, люди бросили машины, когда пошла вода
            s.Put("SalvageCars/Ash", -42f, u + 4.4f, 88f);
            s.Put("SalvageCars/Oxide", -33f, u + 11.2f, 96f);
            s.Put("MeatPlant/Truck_B", -16f, u + 4f, 91f);
            s.Put("SalvageCars/Moss", -14f, u + 12f, 84f);
            CitySunk(s, "SalvageCars/Lagoon", 13f, u + 11.4f, 97f);
            CitySunk(s, "SalvageCars/Ochre", 20f, u + 4.6f, 86f, 0.7f);
            CitySunk(s, "MeatPlant/Truck_A", 32f, u + 11f, 92f, 1.1f);
            // Северная: колонна роты с бочками из Карьера шла к комплексу и не доехала
            s.Put(MilTruck, -30f, u + 32.6f, 90f);
            s.Put(MilTruck, -14f, u + 40f, 86f);
            CitySunk(s, MilTruck, 16f, u + 33f, 93f, 0.9f);
            CitySunk(s, MilTruck, 28f, u + 39f, 87f, 1.3f);
            All("Treatment/ToxDrums", (-24f, 40.6f, 180f), (-20f, 32f, 200f), (-5f, 41.6f, 180f));
            All("Treatment/ToxBarrel", (-22f, 37f, 180f), (-18.4f, 35.4f, 140f), (0f, 36f, 220f));
            All("Hospital/BodyBag", (-36f, 39f, 120f), (-24.6f, 36f, 80f), (-46f, 31.4f, 160f));
            All(Ml + "Rubble", (-57f, 39.6f, 180f), (-56f, 32f, 210f), (-46f, 13.6f, 180f));
            MilBags(s, -40f, u + 34f, 6f, true);
            MilBags(s, 4f, u + 40f, 5f, true);
            All("Quarry/Hedgehog", (-44f, 40f, 200f));
            // Пост у ворот
            All(Ml + "WeaponRack", (-55f, 26.6f, 180f));
            All(Ml + "Bunk", (-57f, 19.6f, 180f), (-43f, 26f, 180f));
            All(Ml + "Console", (-41.6f, 18f, 180f));
            // Склад колонны
            All("MeatPlant/Rack_A", (-34f, 26.4f, 180f));
            All(Ml + "LongCrate", (-19f, 21.4f, 180f), (-32.4f, 18f, 180f));
            All(Ml + "AmmoCrates_A", (-23f, 26f, 180f));
            // Насосная
            All(Tp + "BigPump", (5f, 24f, 180f));
            All(Wk + "Cabinets", (-5f, 26.8f, 180f));
            s.Air("FX_WorksDrip", -7f, 3f, u + 8f);
            s.Air("FX_WorksDrip", -7f, 3f, u + 34f);
            s.Air("FX_WorksDrip", -27f, 3f, u + 21f);
            s.Air("FX_WorksSparks", -38f, 2.6f, u + 15f);
            s.Air("FX_WorksSparks", 6f, 2.6f, u + 43f);

            // Ящики из одной таблицы, остальные города о ней не знают
            var rich = new EnvContext { Ground = s.Ctx.Ground, Wall = s.Ctx.Wall, Crate = s.Ctx.Crate, CrateLoot = TunnelLoot(s.Ctx), PickupPrefab = s.Ctx.PickupPrefab, Items = s.Ctx.Items };
            EnvContext city = s.Ctx;
            s.Ctx = rich;
            foreach (var (x, z) in new[]
                     {
                         (-58f, 25.6f), (-51.6f, 18f), (-36f, 23.4f), (-28f, 26.4f), (-16f, 25.8f), (-16f, 18f), (-35.6f, 18f), (-12f, 18f), (6f, 18.2f),
                         (-29f, 1.8f), (-22f, 14f), (2.6f, 1.8f), (-33f, 42.2f), (-20f, 42.2f), (-52f, 42.2f), (0f, 42.2f), (-8.6f, 30f),
                     })
                s.Crate(x, u + z);
            s.Ctx = city;
            foreach (var (name, step, seed, ids) in new (string, float, int, string[])[]
                     {
                         ("Guard", 5f, 471, new[] { Ml + "FootLocker", Wk + "Locker", Ml + "AmmoCrates_B" }), ("Stores", 5f, 472, new[] { Ml + "AmmoCrates_B", "MeatPlant/Pallets_A", Ml + "FootLocker" }),
                         ("Power", 5f, 473, new[] { Tp + "PipePile", "Hospital/FuelDrum", Wk + "Bin" }),
                     })
                s.FillRoom(Below(TunnelPlan.First(r => r.name == name).area), step, 1.6f, seed, ids);
            s.Indoors = true;
            foreach (var (z0, z1, seed) in new[] { (1f, 15f, 474), (29f, 43f, 475) })
                s.Fill(Rect.MinMaxRect(-48f, u + z0, 4f, u + z1), 8.4f, 2.4f, seed, "OilDepot/Debris_A", "Quarry/Tyres", Ml + "Rubble", "MeatPlant/Pallets_B", "Quarry/Reel");
            s.Indoors = false;
            PaintSplat(s, TunnelSplat, TunnelArea, 512, 256, TunnelRooms, new List<Rect> { TunnelArea }, new Rect[0], null);
            return flood;
        }

        /// <summary>Разметка дороги и следы колёс в трубах.</summary>
        private static List<GroundDecal> TunnelDecals()
        {
            const float u = TunnelZ;
            var b = new DecalBrush(10471);
            Color white = new Color(1f, 1f, 1f, 0.72f), yellow = new Color(1f, 0.74f, 0.20f, 0.80f);
            foreach (float z in new[] { 8f, 36f })
            {
                b.Line(-56f, u + z, 8f, u + z, white, 1.4f, 3f);
                b.Line(-58f, u + z - 6.6f, 8f, u + z - 6.6f, yellow, 1.1f);
                b.Line(-58f, u + z + 6.6f, 8f, u + z + 6.6f, yellow, 1.1f);
                b.Tyres(2.7f, (-54f, u + z - 3.4f), (6f, u + z - 3.4f));
                b.Tyres(2.7f, (-54f, u + z + 3.2f), (6f, u + z + 3.2f));
                for (float x = -56f; x < 6f; x += 7f)
                    b.Add(b.Over, x + b.R(-2f, 2f), u + z + b.R(-6f, 6f), b.R(1.3f, 2.4f), b.Dice() < 0.5 ? 6 : 8);
            }
            return b.Done();
        }
    }
}
