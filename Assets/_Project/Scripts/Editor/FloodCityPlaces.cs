using System.Linq;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>Что где стоит в Затопленном городе, с юга на север. Числа — метры карты; занятое место сборщик пишет в журнал.</summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string Rm = "Rooms/";

        /// <summary>Машина, ушедшая под воду: видна крыша и стёкла.</summary>
        private static void CitySunk(WorksSite s, string id, float x, float z, float yaw, float down = 0.55f) => s.Put(id, x, z, yaw, 1f, -down);

        // ---------- 1. Эстакада (z −200…−148) ----------

        private static void CityOverpass(WorksSite s)
        {
            // Пробка на выезде: люди бросили машины и ушли пешком
            foreach (var (id, x, z, yaw) in new[]
                     {
                         ("Ash", -118f, -169f, 88f), ("Lagoon", -108f, -174.6f, 94f), ("Ochre", -97f, -169.4f, 82f), ("Moss", -84f, -174f, 91f), ("Oxide", -44f, -169.6f, 97f), ("Lagoon", -32f, -174.8f, 86f),
                         ("Ash", -20f, -169.2f, 104f), ("Ochre", 26f, -174.4f, 88f), ("Moss", 36f, -169.6f, 95f), ("Ash", 50f, -174.6f, 80f), ("Oxide", 108f, -169.4f, 92f), ("Lagoon", 120f, -174.8f, 98f), ("Ochre", 134f, -169.2f, 84f),
                     })
                s.Put("SalvageCars/" + id, x, z, yaw);
            s.Put("SchoolBus/Finishes/Bus_Ivory", 66f, -171f, 96f);
            s.Put("MeatPlant/Truck_B", -134f, -174f, 88f);
            s.Put(MilTruck, 12f, -159f, 150f);
            s.Put("Hospital/Ambulance", -18f, -184f, 214f);
            s.Put("OilDepot/FireTruck", 30f, -187f, 70f);
            MilBags(s, -9f, -160f, 7f);
            MilBags(s, 0f, -156f, 8f);
            s.All("Quarry/Hedgehog", 200f, (22f, -155f), (-30f, -156f), (72f, -157f), (104f, -156f), (-52f, -157f));
            // У въезда: шлагбаум, указатели, последняя колонна
            s.Put(Ml + "Boom", 5f, -180f, 180f);
            s.Put(Ml + "Booth", -9f, -180.6f, 90f);
            s.All("Quarry/WarnSign", 180f, (9.4f, -194f), (-12f, -161f), (82f, -153f), (-76f, -153f));
            s.Put("SalvageCars/Ash", 14f, -190f, 24f);
            s.Put("SalvageCars/Moss", -12f, -193f, 160f);
            s.Put("MeatPlant/Truck_A", 2f, -170f, 82f);
            // Палатки пункта сбора: отсюда увозили последних
            foreach (var (x, z, open) in new[] { (-112f, -190f, true), (-98f, -190f, false), (-84f, -190f, true) })
                s.Put("Hospital/Tent_" + (open ? "Open" : "Closed"), x, z);
            s.All("Hospital/Cot_A", 180f, (-114f, -190f), (-110f, -190f), (-86f, -190f));
            s.All("Quarry/Sacks", 170f, (-105f, -183f), (-76f, -184f));
            s.Put("Quarry/WaterTank", -70f, -192f);
            s.Put("Quarry/FieldStove", -62f, -188f);
            s.All("Hospital/Gabion_A", 180f, (56f, -160f), (-80f, -158f), (118f, -160f));
            s.Crate(-112f, -187.4f);
            s.Crate(-83f, -187.4f);
            s.Crate(-128f, -160f);
            s.Crate(44f, -192f);
            s.Crate(96f, -188f);
            s.Crate(136f, -158f);
            s.Crate(18f, -183f);
            foreach (var (x, z, state) in new[] { (-124f, -164f, 0), (-90f, -164f, 2), (-50f, -164f, 0), (-10f, -164f, 1), (32f, -164f, 0), (76f, -164f, 0), (114f, -164f, 2), (142f, -164f, 1) })
                s.Street(x, z, 180f, state);
            IndFire(s, -56f, -182f);
            IndFire(s, 10f, -186f);
            s.Fill(Rect.MinMaxRect(38f, -198f, 148f, -180f), 8.4f, 2f, 401, "MeatPlant/Pallets_A", "Quarry/Sacks", "SalvageCars/Moss", "OilDepot/Debris_A", "Quarry/Tyres", "MeatPlant/Dumpster", "Hospital/Gabion_B", "SalvageCars/Ash");
            s.Fill(Rect.MinMaxRect(-58f, -198f, -8f, -180f), 8f, 2f, 402, "Quarry/Sacks", "Hospital/FuelDrum", "MeatPlant/Pallets_B", "Quarry/Reel", "Hospital/Gabion_A");
        }

        // ---------- 2. Жилой квартал (z −148…−74) ----------

        private static void CityQuarter(WorksSite s)
        {
            Material parquet = CityFloor("M_CityRooms.mat", "MeatPlant/Parquet.png", "Hospital/Lino.png");
            var none = new (float, float)[0];
            foreach (var (name, style, r, south, north, west, east, wall, seed) in new[]
                     {
                         ("HouseA", "brick", CityHouseA, new[] { (-124f, 3f) }, new[] { (-118f, 3f) }, none, new[] { (-131f, 3f) }, -122f, 411),
                         ("HouseB", "grey", CityHouseB, new[] { (-87f, 3f) }, none, new[] { (-136f, 3f) }, new[] { (-131f, 3f) }, -87f, 412),
                         ("HouseC", "plaster", CityHouseC, new[] { (-36f, 3f) }, new[] { (-42f, 3f) }, new[] { (-131f, 3f) }, none, -42f, 413),
                         ("HouseD", "brick", CityHouseD, new[] { (-10f, 3f) }, new[] { (2f, 3f) }, none, new[] { (-136f, 3f) }, -6f, 414),
                         ("HouseE", "plaster", CityHouseE, new[] { (-118f, 3f) }, none, new[] { (-92f, 3f) }, new[] { (-96f, 3f) }, -116f, 415),
                         ("HouseF", "brick", CityHouseF, new[] { (-86f, 3f) }, new[] { (-90f, 3f) }, none, new[] { (-92f, 3f) }, -86f, 416),
                         ("HouseG", "grey", CityHouseG, new[] { (-34f, 3f) }, none, new[] { (-92f, 3f) }, none, -41f, 417),
                         ("HouseH", "plaster", CityHouseH, new[] { (6f, 3f) }, new[] { (-10f, 3f) }, new[] { (-88f, 3f) }, none, -2f, 418),
                     })
            {
                CityHouse(s, style, name, r, south, north, west, east, parquet);
                float middle = r.center.y + 1f;
                CityPartition(s, style, name + "Row", true, middle, r.xMin, r.xMax, r.xMin + 5f, r.xMax - 5f);
                if (r.width > 20f)
                    CityPartition(s, style, name + "Side", false, wall, middle, r.yMax);
                // Кровати у северной стены, стол и плита у южной
                float back = r.yMax - 2f;
                s.Indoors = true;
                foreach (var (id, x, z, yaw) in new[]
                         {
                             (Rm + "furn_bed_a", r.xMin + 2.2f, back, 180f), (Rm + "furn_shelves", r.xMin + 5.4f, r.yMax - 0.9f, 180f), (Rm + "furn_bed_b", r.xMax - 2.2f, back, 180f), (Rm + "furn_shelves", r.xMax - 5.4f, r.yMax - 0.9f, 180f),
                             (Rm + "furn_stove", r.xMin + 1.6f, middle - 1.3f, 180f), (Rm + "furn_table", r.center.x + 2f, r.yMin + 3.4f, 180f), (Tp + "Cabinet", r.center.x - 2f, middle - 0.9f, 180f), (Wk + "Locker", r.xMax - 1.4f, middle - 1f, 180f),
                         })
                    if (s.Footprint(id, x, z, yaw).All(f => s.Clear(f, 0.1f)))
                        s.Put(id, x, z, yaw);
                s.Indoors = false;
                s.Crate(r.xMin + 1.6f, r.yMin + 1.6f);
                if (r.width > 20f)
                    s.Crate(r.xMax - 1.6f, middle + 1.8f);
                s.Lamp(r.center.x + 4.4f, middle - 1.4f, seed % 2 == 0);
                s.FillRoom(r, 5.4f, 1.6f, seed, "Quarry/Sacks", Ml + "FootLocker", "MeatPlant/Pallets_C", Tp + "Cabinet", "OilDepot/Desk");
            }

            // Главная улица: автобус поперёк брода — первое укрытие; машины, унесённые в канал
            s.Put("SchoolBus/Finishes/Bus_Ivory", -53f, -113f, 14f);
            CitySunk(s, "SalvageCars/Ochre", -92f, -113f, 64f);
            CitySunk(s, "SalvageCars/Ash", -138f, -112f, 120f);
            CitySunk(s, "SalvageCars/Lagoon", -12f, -113f, 32f);
            CitySunk(s, "MeatPlant/Truck_B", -106f, -112.6f, 78f, 1.1f);
            s.Put("SalvageCars/Moss", -80f, -146f, 84f);
            s.Put("SalvageCars/Oxide", -102f, -132f, 176f);
            s.Put("SalvageCars/Ash", 14f, -146f, 100f);
            s.Put("SalvageCars/Lagoon", -22f, -92f, 8f);
            s.Put("SalvageCars/Ochre", 18f, -96f, 170f);
            s.All("MeatPlant/Dumpster", 90f, (-104f, -141f), (-24f, -136f), (-98f, -80f));
            s.All("Park/Vending", 180f, (-27f, -127f), (9.4f, -127f));
            s.All("Park/ParkBench", 180f, (-86f, -95f + 18f), (19f, -128f));
            s.Crate(-104f, -127.4f);
            s.Crate(20f, -126.6f);
            s.Crate(-73f, -88f);
            s.Crate(-24f, -79f);
            s.Crate(-139f, -80f);
            s.Crate(22f, -78f);
            foreach (var (x, z, yaw, state) in new[] { (-76f, -144f, 90f, 0), (-56f, -100f, 270f, 1), (-76f, -84f, 90f, 0), (-134f, -103f, 180f, 1), (17f, -103f, 270f, 0), (-101f, -124f, 90f, 2) })
                s.Street(x, z, yaw, state);
            // Вдоль главной улицы: брошенные машины, скамейки, баррикада из мебели
            foreach (var (id, x, z, yaw) in new[] { ("SalvageCars/Oxide", -60.5f, -141f, 4f), ("SalvageCars/Lagoon", -72f, -133f, 184f), ("SalvageCars/Ash", -60f, -124.6f, 28f), ("SalvageCars/Moss", -72.4f, -97f, 172f), ("SalvageCars/Ochre", -60f, -88f, 12f) })
                s.Put(id, x, z, yaw);
            s.All(Wk + "Barricade", 180f, (-70f, -127.4f));
            s.Put("OilDepot/FireTruck", -28f, -146.4f + 1.6f - 0.4f, 90f);
            s.Fill(Rect.MinMaxRect(-144f, -147f, 18f, -76f), 7.6f, 2f, 419, "SalvageCars/Moss", "MeatPlant/Pallets_A", "OilDepot/Debris_A", "Quarry/Tyres", "MeatPlant/Dumpster", "SalvageCars/Oxide", "OilDepot/Debris_B", "Quarry/Toilet");
        }

        // ---------- 3. Рынок (z −148…−66) ----------

        private static void CityMarket(WorksSite s)
        {
            Material floor = CityFloor("M_CityMarket.mat", "Park/PPave.png", "Hospital/Lino.png");
            var none = new (float, float)[0];
            // Ряды: до шлюза южные стоят по колено, северные — под водой по крышу
            // Прилавок — стол под зонтом или навесом, рядом мешки и поддоны; ларьков всего несколько
            int k = 0;
            foreach (float z in new[] { -143f, -134f, -125f })
                foreach (float x in new[] { 57f, 65f, 73f, 103f, 111f, 119f, 138f })
                {
                    k++;
                    if (k % 7 == 3)
                        s.Put(k % 2 == 0 ? "Park/Booth_B" : "Park/KioskIce", x, z, 180f);
                    else if (k % 7 != 6)
                    {
                        s.Put(k % 3 == 0 ? "MeatPlant/Table" : "Quarry/MessTable", x, z, 180f);
                        s.Put(k % 3 == 1 ? "Quarry/Sacks" : k % 3 == 2 ? "MeatPlant/Pallets_B" : "MeatPlant/Trough", x - 0.6f, z + (k % 3 == 0 ? 4.6f : 2.9f), k % 3 == 0 ? 180f : 180f + k * 11f);
                        if (k % 2 == 0)
                            s.Put("Park/Parasol", x + 3f, z + 1.6f);
                    }
                }
            s.Put("Base/TraderVan", 98f, -137f, 100f);
            s.Put("MeatPlant/Truck_B", 78f, -118f, 90f);
            s.All("MeatPlant/Carcass_B", 180f, (108f, -118f), (114f, -117f));
            s.Put("Park/CartHot", 99f, -128f, 160f);
            s.Put("MeatPlant/Truck_Open", 45f, -141f, 168f);

            // Крытый зал и холодильный склад: лучшая еда, до шлюза не достать
            s.Building("Market", CityHall, new[] { (69f, 5f) }, new[] { (69f, 5f) }, none, new[] { (-91f, 5f) }, floor, Of4(Wk, "WkE_A", "WkE_B", "WkE_C", "WkE_D"), Of4(Wk, "WkI_A", "WkI_B", "WkI_C", "WkI_D"), 4.6f, 0.7f, Wk + "WkPost", w => Wk + "WkGate");
            foreach (float x in new[] { 61.5f, 76.5f })
                foreach (float z in new[] { -99f, -84f })
                    s.Put("MeatPlant/Rack_A", x, z);
            s.All("MeatPlant/Table", 180f, (66f, -95f), (73f, -86f));
            s.Crate(60f, -80f);
            s.Crate(78f, -102f);
            s.Crate(64f, -89f);
            s.Crate(78.4f, -80f);
            s.Lamp(71f, -94f);
            s.FillRoom(CityHall, 4.8f, 1.5f, 421, "Quarry/Sacks", "MeatPlant/Pallets_A", "MeatPlant/Trough", "Quarry/Sacks");
            MilStore(s, "ColdStore", CityStore, new[] { (124f, 5f) }, none, new[] { (-88f, 5f) }, none, floor);
            foreach (float x in new[] { 111f, 118f, 130f, 137f })
                foreach (float z in new[] { -95f, -81f })
                    s.Put((int)x % 2 == 0 ? "MeatPlant/Rack_B" : "MeatPlant/Rack_A", x, z);
            s.All("MeatPlant/Carcass_A", 180f, (124f, -84f), (127f, -88f));
            s.Put("MeatPlant/Forklift", 116f, -88f, 210f);
            s.Crate(108f, -78f);
            s.Crate(140f, -78f);
            s.Crate(140f, -98f);
            s.Crate(124f, -78f);
            s.Lamp(122f, -90f);
            s.FillRoom(CityStore, 5.4f, 1.6f, 422, "MeatPlant/Pallets_A", "Quarry/Sacks", "MeatPlant/Pallets_B", "MeatPlant/Trough");

            // Провал с машинами и то, что лежит на дне проезда
            CitySunk(s, "SalvageCars/Lagoon", 42f, -88f, 40f, 0.7f);
            CitySunk(s, "SalvageCars/Moss", 47f, -80f, 150f, 0.6f);
            s.Put("SalvageCars/Ash", 98f, -106f, 66f);
            s.Put("MeatPlant/Truck_A", 100f, -88f, 176f);
            s.Crate(56f, -108f);
            s.Crate(96f, -73f);
            s.Crate(36f, -106f);
            s.Crate(130f, -108f);
            s.Crate(52f, -146f);
            s.Crate(124f, -133f);
            s.Crate(146f, -128f);
            s.Crate(106f, -148f);
            foreach (var (x, z, yaw, state) in new[] { (79f, -146f, 90f, 0), (97f, -122f, 270f, 0), (34f, -128f, 90f, 1), (97f, -98f, 270f, 1), (80.4f, -71f, 90f, 0), (146f, -140f, 270f, 2) })
                s.Street(x, z, yaw, state);
            s.Fill(Rect.MinMaxRect(33f, -147f, 147f, -109f), 8.6f, 2.2f, 423, "Quarry/Sacks", "MeatPlant/Pallets_A", "MeatPlant/Trough", "MeatPlant/Dumpster", "Quarry/Cart_A", "MeatPlant/Pallets_B");
            s.Fill(Rect.MinMaxRect(33f, -108f, 147f, -68f), 8.6f, 2.2f, 424, "MeatPlant/Pallets_A", "OilDepot/Debris_A", "Quarry/Sacks", "SalvageCars/Oxide", "MeatPlant/Dumpster");
        }

        private static string[] Of4(string folder, params string[] ids) => ids.Select(id => folder + id).ToArray();

        // ---------- 4. «Причал»: крыши (z −56…6) ----------

        private static void CityHaven(WorksSite s)
        {
            Material roof = CityFloor("M_CityRoof.mat", "OilDepot/Slab.png", "MeatPlant/Concrete.png");
            var none = new (float, float)[0];
            CityRoof(s, 0, roof, none, new[] { (-110f, 4f) }, none, new[] { (-43f, 4f) });
            CityRoof(s, 1, roof, new[] { (-69f, 4f) }, new[] { (-68f, 4f) }, new[] { (-43f, 4f) }, new[] { (-41f, 4f) });
            CityRoof(s, 2, roof, none, none, new[] { (-41f, 4f) }, none);
            CityRoof(s, 3, roof, new[] { (-110f, 4f) }, none, none, new[] { (-7f, 4f) });
            CityRoof(s, 4, roof, new[] { (-68f, 4f) }, none, new[] { (-7f, 4f) }, new[] { (-5f, 4f) });
            CityRoof(s, 5, roof, none, none, new[] { (-5f, 4f) }, new[] { (-10f, 4f) });

            // Спальная крыша
            foreach (var (x, z, open) in new[] { (-122f, -36f, true), (-112f, -36f, false), (-100f, -36f, true) })
                s.Put("Hospital/Tent_" + (open ? "Open" : "Closed"), x, z);
            s.All("Hospital/Cot_A", 180f, (-124f, -36f), (-120f, -36f), (-102f, -36f), (-98f, -36f));
            s.All("Quarry/Laundry_A", 180f, (-118f, -49f), (-104f, -50f));
            s.All("Hospital/Cot_B", 180f, (-124f, -52f), (-98f, -53f));
            s.Put("Quarry/WashStand", -110f, -53f);
            // Причальная: сюда приходят с улицы
            s.Put(Wk + "Cooler", -77.4f, -49f);
            s.Put("Quarry/Watchtower", -60f, -50f);
            s.All("Quarry/Firewood", 180f, (-80f, -34f), (-76f, -34f));
            MilBags(s, -62f, -54f, 6f);
            // Огород в ящиках и бочки с дождевой водой
            foreach (float x in new[] { -41f, -34f, -27f })
                foreach (float z in new[] { -48f, -42f })
                    s.Put("Park/FlowerBed", x, z);
            s.All("Quarry/WaterTank", 180f, (-18f, -48f), (-18f, -42f));
            s.All("OilDepot/Barrel_B", 180f, (-42f, -30f));
            s.Put("Quarry/Compressor", -20f, -30f);
            // Склад «Причала»
            s.All("Container40/Container40_Harbor", 90f, (-112f, 2f));
            s.All("MeatPlant/Pallets_A", 180f, (-124f, -12f), (-120f, -12f), (-116f, -8f));
            s.All("Quarry/Sacks", 160f, (-102f, -13f), (-100f, -1f));
            s.Put(MilNet, -122f, -4f);
            // Середина: кухня, рация и место Ады
            s.Put("JunkOffice/Campfire", -68f, -9f);
            s.All("Quarry/MessTable", 180f, (-74f, -12f), (-62f, -12f), (-74f, -4f));
            s.Put("Quarry/FieldStove", -84f, -17f);
            s.Put("Base/RadioMast", -56f, 1f);
            s.Put(Tp + "Desk", -60f, 2.4f);
            s.Put(MilNet, -78f, 0.9f);
            s.Put("OilDepot/LampMast", -54f, -16f);
            // Мастерская лодочников
            s.All("Workbench/Bench_A", 180f, (-36f, 4f), (-30f, 4f));
            s.Put("Quarry/Generator", -20f, 2f);
            s.All(Tp + "PipePile", 180f, (-24f, -13f));
            s.Put("Park/Swan", -34f, -11f, 200f);
            foreach (var (x, z) in new[] { (-104f, -46f), (-57f, -33f), (-15f, -52f), (-99f, 3f), (-53f, -9f), (-15f, 3f), (-39f, -14f) })
                s.Crate(x, z);
            foreach (var (x, z) in new[] { (-114f, -45f), (-72f, -38f), (-31f, -35f), (-106f, -5f), (-66f, -2f), (-25f, -5f) })
                s.Lamp(x, z);
            IndFire(s, -94f + 1.4f - 4f, -48f);
            IndFire(s, -46f + 8f, -7f - 8f + 13f);
            foreach (Rect r in CityRoofs)
                s.Fill(Rect.MinMaxRect(r.xMin + 1.4f, r.yMin + 1.4f, r.xMax - 1.4f, r.yMax - 1.4f), 7f, 2f, (int)(r.xMin * 3f + r.yMin), Tp + "Vent", "Quarry/Sacks", "MeatPlant/Pallets_C", Ml + "FootLocker", "Quarry/Firewood");
        }

        // ---------- 5. Речной порт и спуск к тоннелю (z −66…47) ----------

        private static void CityPort(WorksSite s)
        {
            Material floor = CityFloor("M_CityStore.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            var none = new (float, float)[0];
            MilStore(s, "Depot", CityDepot, new[] { (38f, 5f) }, new[] { (38f, 5f) }, none, new[] { (-45f, 5f) }, floor);
            foreach (float x in new[] { 24f, 31f, 46f, 52f })
                foreach (float z in new[] { -53f, -37f })
                    s.Put((int)x % 2 == 0 ? "MeatPlant/Rack_A" : Ml + "LongCrate", x, z);
            s.Put("MeatPlant/Forklift", 44f, -45f, 140f);
            s.Crate(22f, -45f);
            s.Crate(54f, -55f);
            s.Crate(34f, -35f);
            s.Lamp(35f, -44f);
            s.FillRoom(CityDepot, 5.4f, 1.6f, 441, "MeatPlant/Pallets_A", "Quarry/Reel", Ml + "AmmoCrates_A", "MeatPlant/Pallets_B");

            // Контейнерный двор: ряды с проездами
            string[] boxes = { "Container40/Container40_Harbor", "Container40/Container40_Brick", "Container40/Container40_Olive" };
            int n = 0;
            foreach (float x in new[] { 101f, 108f, 120f, 127f, 139f })
                foreach (float z in new[] { -49f, -34f, -18f })
                    if (n++ % 5 != 3)
                        s.Put(boxes[(n * 2 + (int)x) % 3], x, z, n % 4 == 0 ? 176f : 180f);
            s.Put("OilDepot/DrillTower", 114f, -26f);
            s.Put("MeatPlant/Truck_A", 133f, -42f, 184f);
            s.Put("MeatPlant/Forklift", 114f, -44f, 60f);
            s.All("OilDepot/LampMast", 180f, (97.6f, -26f), (133f, -13f), (114f, -56f));
            foreach (var (x, z) in new[] { (97.6f, -26f), (133f, -13f) })
                s.Light(new Vector3(x, 5.6f, z - 0.8f), 9f, new Color(1f, 0.80f, 0.48f) * 0.9f, x > 100f);
            foreach (var (x, z) in new[] { (104.4f, -55f), (123.6f, -26f), (144f, -28f), (130.6f, -54f), (111f, -13f), (144f, -55f) })
                s.Crate(x, z);

            // Баржа в затоне: до неё трап с причала
            MeatFloor(s.Root, "Barge", CityBarge, 0.012f, CityFloor("M_CityPlanks.mat", CityPlanks, CityPlanks));
            CityRim(s, "BargeS", true, CityBarge.yMin, CityBarge.xMin, CityBarge.xMax);
            CityRim(s, "BargeN", true, CityBarge.yMax, CityBarge.xMin, CityBarge.xMax);
            CityRim(s, "BargeW", false, CityBarge.xMin, CityBarge.yMin, CityBarge.yMax);
            CityRim(s, "BargeE", false, CityBarge.xMax, CityBarge.yMin, CityBarge.yMax, (-1f, 4f));
            s.Put("Container40/Container40_Olive", 45f, 2.6f, 90f);
            s.Put(Ml + "Booth", 37f, -3.6f, 90f);
            s.All("MeatPlant/Pallets_A", 180f, (52f, -4f), (56f, -4.4f));
            s.Crate(41f, -5f);
            s.Crate(63f, 4f);
            s.Crate(48f, -2.2f);
            s.Lamp(60f, -4.6f);

            // Набережная и дорога к плотине
            s.Put("OilDepot/Tanker_Burnt", 126f, 14f, 96f);
            s.All("MeatPlant/Pallets_B", 180f, (134f, 18f), (121f, 20f));
            s.Crate(137f, 9f);
            s.Crate(118f, -2f);
            s.Crate(92f, 22f);
            s.Crate(16f, -26f);
            CitySunk(s, "SalvageCars/Ochre", 84f, 36f, 74f);
            CitySunk(s, "SalvageCars/Ash", 52f, 34f, 20f);
            s.Put("SalvageCars/Moss", 82f, 44f, 160f);
            foreach (var (x, z, yaw, state) in new[] { (80f, -58f, 90f, 0), (96f, -7f, 270f, 0), (58.6f, 20f, 90f, 1), (79f, 28f, 270f, 0), (22f, 14f, 90f, 0), (146f, 0f, 270f, 1) })
                s.Street(x, z, yaw, state);
            // Ворота тоннеля (FloodCityTunnel.cs): стоят на дне спуска, до шлюза порта к ним не подойти
            s.Put(Ml + "BkSeal", CityTunnelGate.x, CityTunnelGate.z);
            s.Wall("TunnelPortal", true, CityTunnelGate.z + 0.75f, 21f, 41f, none, new[] { Ml + "BkW_A", Ml + "BkW_B", Ml + "BkW_A" }, 4f, 3.6f, 0.7f, Ml + "BkPost");
            s.Free.Add(Rect.MinMaxRect(27f, 36f, 35f, 44f));
            s.Light(new Vector3(31f, 3.4f, 43.4f), 7f, new Color(1f, 0.45f, 0.35f) * 0.8f);
            foreach (float x in new[] { 26.4f, 35.6f })
                s.Put(Tp + "BigPipe", x, 41f, 90f);
            s.Put(Tp + "WarnBoard", 22f, 24f);
            s.Crate(41f, 26f);
            s.Fill(Rect.MinMaxRect(14f, -29f, 146f, 25f), 7.4f, 2f, 442, "MeatPlant/Pallets_A", "Quarry/Reel", "OilDepot/Debris_A", "Quarry/Tyres", "MeatPlant/Dumpster", "Hospital/FuelDrum", Tp + "PipePile", "SalvageCars/Oxide");
            s.Fill(Rect.MinMaxRect(58f, -57f, 96f, -40f), 8f, 2.2f, 443, "MeatPlant/Pallets_A", "Quarry/Reel", "MeatPlant/Dumpster", "Quarry/Tyres");
        }

        // ---------- 7. Плотина (z 47…107) ----------

        private static void CityDam(WorksSite s)
        {
            Material floor = CityFloor("M_CityStore.mat", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            var none = new (float, float)[0];
            // Машинный зал: насосы в ряд
            s.Hall("Turbines", CityTurbines, new[] { (-30f, 5f), (14f, 5f) }, new[] { (-20f, 5f), (18f, 5f) }, new[] { (73f, 5f) }, new[] { (73f, 5f) }, floor);
            foreach (float x in new[] { -34f, -20f, -6f, 8f, 20f })
            {
                s.Put(Tp + "BigPump", x, 80f);
                s.Put(Tp + "Blower", x + 2f, 64f);
            }
            s.All(Wk + "Cabinets", 180f, (-38f, 88.6f), (-10f, 88.6f), (6f, 88.6f));
            s.Put(Wk + "CraneBeam", -8f, 73f);
            s.Crate(-42f, 58f);
            s.Crate(26f, 88f);
            s.Crate(-27f, 72f);
            s.Crate(1f, 58f);
            foreach (var (x, z) in new[] { (-28f, 70f), (0f, 70f), (24f, 66f) })
                s.Lamp(x, z);
            s.Free.Add(Rect.MinMaxRect(-44f, 70f, 28f, 76f));
            s.FillRoom(CityTurbines, 6.4f, 1.8f, 461, Wk + "GearPile", "OilDepot/Barrel_B", Wk + "SheetStack", Tp + "PipePile", "Quarry/Reel", Wk + "Bin");

            // Щитовая: здесь лежит приказ Заказчика (шаг 7 плана)
            MilHouse(s, "Switch", CitySwitch, new[] { (-108f, 3f) }, none, none, new[] { (74f, 3f) }, floor);
            MilPartition(s, "SwitchRow", true, 74f, CitySwitch.xMin, CitySwitch.xMax, -120f, -98f);
            s.All(Ml + "Console", 180f, (-114f, 83.6f), (-108f, 83.6f), (-102f, 83.6f));
            s.All(Ml + "Server", 180f, (-124f, 84f), (-120f, 84f), (-95f, 84f));
            s.Put("Quarry/BossDesk", -106f, 79f);
            s.All("OilDepot/Desk", 180f, (-120f, 66f), (-98f, 65f));
            s.All(Wk + "Trafo", 180f, (-134f, 80f), (-134f, 70f));
            s.Crate(-124f, 62f);
            s.Crate(-94f, 79f);
            s.Crate(-112f, 72f);
            s.Lamp(-112f, 77f);
            s.Lamp(-104f, 63f, true);
            s.FillRoom(CitySwitch, 5.4f, 1.6f, 462, Ml + "FootLocker", Tp + "Cabinet", "Quarry/Sacks", Ml + "AmmoCrates_A");

            // Последний пост роты
            MilHouse(s, "Post", CityPost, new[] { (110f, 3f) }, none, new[] { (72f, 3f) }, none, floor);
            s.All(Ml + "Bunk", 180f, (120f, 76f), (124f, 76f), (128f, 76f));
            s.All(Ml + "WeaponRack", 180f, (106f, 76.6f));
            s.Crate(128f, 60f);
            s.Crate(102f, 60f);
            s.Lamp(114f, 70f);
            s.FillRoom(CityPost, 5f, 1.6f, 463, Ml + "FootLocker", "Quarry/MessTable", Ml + "AmmoCrates_B");
            foreach (var (x, z, along) in new[] { (58f, 60f, false), (80f, 60f, false), (56f, 84f, true), (100f, 88f, true), (12f, 98f, true), (-12f, 98f, true), (-60f, 90f, true) })
                MilBags(s, x, z, 6f, along);
            s.All(Wk + "CoFlag", 180f, (60f, 53f), (78f, 53f), (-10f, 92f), (10f, 92f));
            s.Put(MilTruck, 44f, 66f, 170f);
            s.Put(MilTruck, 44f, 84f, 20f);
            s.Put(MilNet, 116f, 90f);
            s.All(Ml + "AmmoCrates_A", 180f, (108f, 90f), (124f, 89f));
            s.All("Quarry/Hedgehog", 200f, (56f, 52f), (84f, 52f), (30f, 98f - 4f), (-36f, 99f - 5f + 8f));
            s.Put(Ml + "LightTower", 90f, 54f);
            s.Put(Ml + "LightTower", -72f, 60f);
            foreach (var (x, z) in new[] { (-70f, 84f), (-86f, 54f), (38f, 52f), (138f, 98f), (92f, 72f), (-138f, 100f), (134f, 52f) })
                s.Crate(x, z);
            foreach (var (x, z, yaw, state) in new[] { (-130f, 92.4f, 180f, 0), (-90f, 92.4f, 180f, 1), (-52f, 92.4f, 180f, 0), (36f, 92.4f, 180f, 0), (76f, 92.4f, 180f, 1), (132f, 92.4f, 180f, 2), (61f, 90f, 90f, 0) })
                s.Street(x, z, yaw, state);
            IndFire(s, 52f, 74f);
            IndFire(s, 106f, 84f);
            s.Fill(Rect.MinMaxRect(-148f, 49f, -48f, 92f), 8.6f, 2.2f, 464, Tp + "BigPipe", "Hospital/Gabion_A", Tp + "PipePile", "Quarry/Reel", "MeatPlant/Dumpster", Tp + "Rings", "OilDepot/Debris_A");
            s.Fill(Rect.MinMaxRect(32f, 49f, 148f, 92f), 8.6f, 2.2f, 465, "Hospital/Gabion_A", Ml + "AmmoCrates_A", "Quarry/Tyres", Ml + "LongCrate", "Hospital/FuelDrum", "MeatPlant/Pallets_A", "Hospital/Gabion_B");
        }

        // ---------- 8. Паромная пристань (z 107…196) ----------

        private static void CityFerryPier(WorksSite s)
        {
            Material planks = CityFloor("M_CityPlanks.mat", CityPlanks, CityPlanks);
            // Настил вокруг двух полыней
            foreach (var (name, r) in new[]
                     {
                         ("PierS", Rect.MinMaxRect(-62f, 122f, 62f, 138f)), ("PierN", Rect.MinMaxRect(-62f, 160f, 62f, 178f)), ("PierW", Rect.MinMaxRect(-62f, 138f, -44f, 160f)), ("PierM", Rect.MinMaxRect(-22f, 138f, 22f, 160f)),
                         ("PierE", Rect.MinMaxRect(44f, 138f, 62f, 160f)), ("Ferry", CityFerry),
                     })
                MeatFloor(s.Root, name, r, 0.012f, planks);
            CityRim(s, "PierRimS", true, 122f, -62f, 62f, (0f, 14f));
            CityRim(s, "PierRimN", true, 178f, -62f, 62f, (0f, 8f));
            CityRim(s, "PierRimW", false, -62f, 122f, 178f);
            CityRim(s, "PierRimE", false, 62f, 122f, 178f);
            CityRim(s, "FerryS", true, CityFerry.yMin, CityFerry.xMin, CityFerry.xMax, (0f, 8f));
            CityRim(s, "FerryN", true, CityFerry.yMax, CityFerry.xMin, CityFerry.xMax);
            CityRim(s, "FerryW", false, CityFerry.xMin, CityFerry.yMin, CityFerry.yMax);
            CityRim(s, "FerryE", false, CityFerry.xMax, CityFerry.yMin, CityFerry.yMax);

            // Очередь на паром, который не вернулся
            foreach (var (id, x, z, yaw) in new[] { ("SalvageCars/Ash", -56f, 130f, 4f), ("SalvageCars/Moss", -56f, 142f, 356f), ("SalvageCars/Lagoon", 56f, 132f, 2f), ("SalvageCars/Oxide", 56f, 146f, 184f) })
                s.Put(id, x, z, yaw);
            s.Put("SchoolBus/Finishes/Bus_Ivory", -34f, 172f, 92f);
            s.Put(Ml + "Booth", 33f, 173f, 180f);
            s.All("MeatPlant/Pallets_A", 180f, (-30f, 128f), (26f, 132f), (52f, 164f));
            s.All("Quarry/Sacks", 170f, (-14f, 134f), (14f, 164f));
            s.All("OilDepot/LampMast", 180f, (-20f, 124f), (20f, 124f), (-20f, 176f), (20f, 176f));
            foreach (var (x, z) in new[] { (-20f, 124f), (20f, 124f), (-20f, 176f), (20f, 176f) })
                s.Light(new Vector3(x, 5.6f, z - 0.8f), 10f, new Color(0.80f, 0.92f, 1f) * 0.9f, x < 0f && z > 150f);
            // Груз на настиле: за ним прячутся от волны (бой — шаг 5 плана)
            s.Put("Container40/Container40_Harbor", -53f, 164f, 90f);
            s.Put("Container40/Container40_Brick", 52f, 174f, 90f);
            s.All("Quarry/Reel", 180f, (-15f, 146f), (16f, 154f), (48f, 152f));
            s.All("MeatPlant/Pallets_B", 180f, (0f, 142f), (-48f, 150f), (12f, 128f), (-14f, 168f));
            s.All(Tp + "PipePile", 180f, (0f, 158f), (36f, 126f));
            s.All("Hospital/FuelDrum", 180f, (-34f, 134f), (24f, 166f));
            s.All("OilDepot/Debris_A", 180f, (-38f, 164f), (47f, 138f));
            s.Put("MeatPlant/Dumpster", -46f, 126f, 90f);
            s.Put(Ml + "Booth", 20f, 191f);
            s.All("SalvageCars/Ochre", 90f, (-18f, 188f));
            s.All("Hospital/BodyBag", 200f, (-6f, 190f), (6f, 187f), (-10f, 185f));
            s.Lamp(8f, 193f);
            foreach (var (x, z) in new[] { (-59f, 175f), (59f, 125f), (-59f, 124f), (-25f, 193f), (25f, 193f), (0f, 191f) })
                s.Crate(x, z);
        }
    }
}
