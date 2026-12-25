using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Местность за оградой шести локаций: у каждой свой набор построек, предметов, дорог и цвет дымки. Строит <see cref="BuildOutskirts"/>
    /// (Outskirts.cs), вызывается в конце Dress…Look; Свалка — JunkyardOutskirts.cs. С юга и запада у самой ограды только низкое.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly string[] OutskirtsTrees = { "Farm/Tree_A", "Farm/Tree_B", "Farm/Tree_C", "Farm/Tree_B" };

        private static OutskirtsPlan NewOutskirts(string folder, int seed, string ground, Color haze, string[] tall, string[] low) => new OutskirtsPlan
        {
            Folder = OutskirtsFolder(folder), HalfWidth = 105f, HalfLength = 225f, Seed = seed, Haze = haze, HazeRange = new Vector2(4f, 23f),
            Ground = AssetDatabase.LoadAssetAtPath<Material>(ground), Plants = JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
            Trees = OutskirtsTrees, Tall = tall, Low = low,
        };

        private static void Mark(OutskirtsPlan plan, MapSide side, float along, float away, string model, float yaw) => plan.Landmarks.Add((side, along, away, model, yaw));

        private static void Block(OutskirtsPlan plan, MapSide side, float along, float away, int x, int z, int floors, float width, float height, params string[] panels) =>
            plan.Blocks.Add(new OutskirtsBlock { Side = side, Along = along, Away = away, X = x, Z = z, Floors = floors, Width = width, Height = height, Panels = panels });

        /// <summary>Шоссе вдоль южной ограды, съезд к воротам и столбы вдоль дороги.</summary>
        private static void Highway(OutskirtsPlan plan, string lamp, float step = 27f)
        {
            float w = plan.HalfWidth, l = plan.HalfLength;
            plan.Roads.Add((new Vector2(-w - 45f, -l - 15f), new Vector2(w + 45f, -l - 15f), 8f, true));
            plan.Roads.Add((new Vector2(0f, -l), new Vector2(0f, -l - 14f), 7f, true));
            for (float x = -95f; x < 110f; x += step)
                Mark(plan, MapSide.South, x, 9.4f, lamp, 0f);
        }

        /// <summary>Грунтовка от выхода с карты.</summary>
        private static void Track(OutskirtsPlan plan, MapSide side, float along, float bend = 5f) =>
            plan.Roads.Add((OutskirtsPoint(plan, side, along, 0.5f), OutskirtsPoint(plan, side, along + bend, 45f), 4f, false));

        private static int FinishOutskirts(Transform environment, OutskirtsPlan plan) =>
            BuildOutskirts(environment, JunkChild(environment, "Look").GetComponent<SceneLook>(), plan);

        // Мясокомбинат: шоссе со скотовозами, кукурузное поле, фермы и склады комбината
        private static int DressMeatOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("MeatOutside", 6121, MeatFolder + "M_MeatStreet.mat", new Color(0.50f, 0.48f, 0.44f, 0.6f),
                new[] { "MeatPlant/Truck_B", "Farm/Tractor", "MeatPlant/Dumpster", "Farm/WindPump", "OilDepot/LampMast" },
                new[] { "Farm/HayBale", "Farm/HayBale", "MeatPlant/Pallets_A", "MeatPlant/Pallets_B", "MeatPlant/Trough", "MeatPlant/Pen5_A", "MeatPlant/Pen5_B", "Farm/FarmFence", "SalvageCars/Ash", "Base/Ruin_A" });
            Highway(plan, "OilDepot/LampMast");
            Track(plan, MapSide.East, -130f);
            Track(plan, MapSide.West, -50f);
            Track(plan, MapSide.East, 95f);
            Mark(plan, MapSide.South, -42f, 13.5f, "MeatPlant/Truck_A", 90f);
            Mark(plan, MapSide.South, 58f, 16.5f, "MeatPlant/Truck_B", 270f);
            plan.Corn.Add(new Vector4(-133f, 20f, -109f, 150f));
            plan.Corn.Add(new Vector4(109f, -216f, 134f, -150f));
            string[] store = { "MeatPlant/WhE_A", "MeatPlant/WhE_B", "MeatPlant/WhE_A", "MeatPlant/WhE_C" }, hall = { "MeatPlant/HallE_A", "MeatPlant/HallE_B", "MeatPlant/HallE_A" }, office = { "MeatPlant/OffE_A", "MeatPlant/OffE_B" };
            Block(plan, MapSide.East, -92f, 8f, 4, 6, 1, 4f, 4f, store);
            Mark(plan, MapSide.East, -52f, 8f, "MeatPlant/Chimney", 180f);
            Block(plan, MapSide.East, -20f, 7f, 4, 7, 2, 4f, 4.5f, hall);
            Mark(plan, MapSide.East, 20f, 12f, "Farm/House", 270f);
            Mark(plan, MapSide.East, 62f, 9f, "MeatPlant/WaterTower", 180f);
            Block(plan, MapSide.East, 128f, 8f, 4, 5, 2, 4f, 3.4f, office);
            Block(plan, MapSide.East, 180f, 8f, 4, 7, 1, 4f, 4f, store);
            Block(plan, MapSide.North, -78f, 8f, 7, 4, 1, 4f, 4f, store);
            Mark(plan, MapSide.North, -42f, 12f, "Farm/WindPump", 20f);
            Mark(plan, MapSide.North, -14f, 12f, "Farm/House", 180f);
            Block(plan, MapSide.North, 26f, 7f, 6, 4, 2, 4f, 4.5f, hall);
            Mark(plan, MapSide.North, 66f, 10f, "MeatPlant/Truck_A", 75f);
            Mark(plan, MapSide.North, 92f, 12f, "Farm/House", 190f);
            return FinishOutskirts(environment, plan);
        }

        // Больница: городской квартал — многоэтажки, улица с брошенными машинами, скорыми и бетонными блоками карантина
        private static int DressHospOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("HospOutside", 5121, HospFolder + "M_HospStreet.mat", new Color(0.44f, 0.47f, 0.49f, 0.6f),
                new[] { "SalvageCars/Lagoon", "Hospital/TWall_B", "Hospital/HMast", "Hospital/Booth", "SalvageCars/Ash", "Hospital/HMast" },
                new[] { "SalvageCars/Ash", "SalvageCars/Moss", "SalvageCars/Lagoon", "SalvageCars/Ochre", "Hospital/HBench", "Hospital/Gabion_A", "Hospital/Gabion_B", "MeatPlant/Dumpster" });
            Highway(plan, "Hospital/HMast", 24f);
            float w = plan.HalfWidth, l = plan.HalfLength;
            plan.Roads.Add((new Vector2(w + 5.7f, -l - 11f), new Vector2(w + 5.7f, l + 5.7f), 5.6f, true)); // улица вдоль восточной ограды
            plan.Roads.Add((new Vector2(w + 5.7f, l + 5.7f), new Vector2(-w - 45f, l + 5.7f), 5.6f, true)); // и северной
            for (float z = -200f; z < 220f; z += 46f)
                Mark(plan, MapSide.East, z, 1.9f, "Hospital/HMast", 90f);
            for (float x = -92f; x < 100f; x += 46f)
                Mark(plan, MapSide.North, x, 1.9f, "Hospital/HMast", 0f);
            Mark(plan, MapSide.South, -30f, 13f, "Hospital/Ambulance", 78f);
            Mark(plan, MapSide.South, 34f, 17f, "Hospital/ArmyTruck", 270f);
            Mark(plan, MapSide.South, 74f, 13.2f, "SalvageCars/Ochre", 100f);
            foreach (var (z, model, yaw) in new[] { (-176f, "SalvageCars/Lagoon", 8f), (-118f, "Hospital/Ambulance", 172f), (-62f, "SalvageCars/Ochre", 350f), (-6f, "SalvageCars/Moss", 184f), (52f, "Hospital/ArmyTruck", 0f), (122f, "SalvageCars/Ash", 200f), (176f, "SalvageCars/Oxide", 4f) })
                Mark(plan, MapSide.East, z, 5.7f + (yaw > 90f && yaw < 270f ? -1.3f : 1.3f), model, yaw);
            foreach (var (x, model, yaw) in new[] { (-84f, "SalvageCars/Moss", 88f), (-30f, "SalvageCars/Ash", 275f), (16f, "Hospital/Ambulance", 95f), (68f, "SalvageCars/Lagoon", 262f) })
                Mark(plan, MapSide.North, x, 5.7f + (yaw > 180f ? 1.3f : -1.3f), model, yaw);
            string[] main = { "Hospital/MainE_A", "Hospital/MainE_B", "Hospital/MainE_C", "Hospital/MainE_B" }, lab = { "Hospital/LabE_A", "Hospital/LabE_B" }, brick = { "MeatPlant/BoE_A", "MeatPlant/BoE_B", "MeatPlant/BoE_C" }, office = { "MeatPlant/OffE_B", "MeatPlant/OffE_A", "MeatPlant/OffE_B" };
            string[][] kinds = { main, office, lab, brick, main, office };
            float[] heights = { 4f, 3.4f, 3.4f, 5f, 4f, 3.4f };
            for (int i = 0; i < 8; i++)
                Block(plan, MapSide.East, -196f + i * 56f, 9.8f, 4, 6 + i % 3, 2 + i % 2, 4f, heights[i % 6], kinds[i % 6]);
            for (int i = 0; i < 4; i++)
                Block(plan, MapSide.North, -80f + i * 50f, 9.8f, 7 + i % 2, 4, 3 - i % 2, 4f, heights[(i + 3) % 6], kinds[(i + 3) % 6]);
            return FinishOutskirts(environment, plan);
        }

        // Нефтебаза: парк резервуаров, вагоны на ветке, факел и трубы, уходящие за ограду
        private static int DressOilOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("OilOutside", 6122, OilFolder + "M_OilStreet.mat", new Color(0.40f, 0.33f, 0.26f, 0.66f),
                new[] { "OilDepot/Tanker_Burnt", "OilDepot/LampMast", "OilDepot/AcidTank", "OilDepot/LampMast", "OilDepot/Boxcar_B" },
                new[] { "OilDepot/Debris_A", "OilDepot/Debris_B", "OilDepot/Barrel_A", "OilDepot/Barrel_C", "OilDepot/Pump", "Quarry/Pipes", "Quarry/Reel", "SalvageCars/Oxide", "Base/Ruin_B" });
            plan.TreeStep = 8f;
            Highway(plan, "OilDepot/LampMast");
            Track(plan, MapSide.West, -20f, -6f);
            Track(plan, MapSide.East, 80f);
            Mark(plan, MapSide.South, -56f, 13.4f, "OilDepot/Tanker_A", 90f);
            Mark(plan, MapSide.South, 46f, 16.8f, "OilDepot/Tanker_B", 270f);
            foreach (float z in OilTracks)
                foreach (float side in new[] { -1f, 1f })
                    plan.Keep.Add((new Vector2(side * 105f, z), new Vector2(side * 150f, z), 4f)); // сами рельсы кладёт DressOilRailway
            Mark(plan, MapSide.East, OilTracks[0], 14f, "OilDepot/TankCar_A", 180f);
            Mark(plan, MapSide.East, OilTracks[1], 9f, "OilDepot/Boxcar_A", 180f);
            Mark(plan, MapSide.East, OilTracks[2], 12f, "OilDepot/TankCar_B", 180f);
            Mark(plan, MapSide.West, OilTracks[1], 12f, "OilDepot/TankCar_B", 180f);
            foreach (float z in new[] { -31f, 4f }) // трубы парка уходят за ограду
                foreach (float side in new[] { -1f, 1f })
                {
                    plan.Keep.Add((new Vector2(side * 105f, z), new Vector2(side * 134f, z), 2.4f));
                    foreach (float x in new[] { 4.5f, 13.5f, 22.5f })
                        Mark(plan, side > 0f ? MapSide.East : MapSide.West, z, x, "OilDepot/RackPipe", 180f);
                }
            foreach (var (z, model) in new[] { (-84f, "Tank_B"), (-58f, "Tank_A"), (26f, "Tank_B"), (52f, "Tank_C"), (150f, "Tank_A"), (178f, "Tank_B") })
                Mark(plan, MapSide.East, z, 13f, "OilDepot/" + model, 180f);
            Mark(plan, MapSide.East, 104f, 8f, "MeatPlant/Chimney", 180f);
            Mark(plan, MapSide.East, -12f, 10f, "OilDepot/PumpHouse", 270f);
            Mark(plan, MapSide.East, -196f, 10f, "OilDepot/PumpHouse", 270f);
            Mark(plan, MapSide.East, -112f, 9f, "OilDepot/DrillTower", 180f);
            Mark(plan, MapSide.East, 206f, 10f, "OilDepot/Flare", 180f);
            foreach (var (x, model) in new[] { (-76f, "Tank_B"), (-48f, "Tank_A"), (66f, "Tank_B"), (92f, "Tank_C") })
                Mark(plan, MapSide.North, x, 13f, "OilDepot/" + model, 180f);
            Mark(plan, MapSide.North, -20f, 10f, "OilDepot/PumpHouse", 180f);
            Mark(plan, MapSide.North, 6f, 9f, "OilDepot/Flare", 180f);
            Mark(plan, MapSide.North, 32f, 10f, "MeatPlant/WaterTower", 180f);
            return FinishOutskirts(environment, plan);
        }

        // Очистные: цеха и ёмкости с реагентами, трубы и кольца, заросшая камышом сырая низина
        private static int DressPlantOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("PlantOutside", 5122, PlantFolder + "M_PlantStreet.mat", new Color(0.42f, 0.45f, 0.31f, 0.62f),
                new[] { "Treatment/Caustic", "Treatment/Ibc", "OilDepot/LampMast", "Treatment/BigPump", "Treatment/Caustic" },
                new[] { "Treatment/PipePile", "Treatment/Rings", "Treatment/ToxBarrel", "Treatment/ToxDrums", "Treatment/Skip", "Treatment/BigPipe", "Treatment/Aerator", "Park/Reeds", "Park/Reeds", "Park/Reeds", "Park/Reeds", "Park/Reeds" });
            plan.LowStep = 9f;
            Highway(plan, "OilDepot/LampMast");
            Track(plan, MapSide.East, -148f);
            Track(plan, MapSide.West, -20f, -6f);
            Track(plan, MapSide.East, 60f);
            Mark(plan, MapSide.South, -48f, 13.4f, "Treatment/Truck_A", 90f);
            Mark(plan, MapSide.South, 62f, 16.8f, "Treatment/Truck_B", 270f);
            string[] hall = { "Treatment/HalE_A", "Treatment/HalE_B", "Treatment/HalE_C", "Treatment/HalE_D" }, chem = { "Treatment/ChemE_A", "Treatment/ChemE_B", "Treatment/ChemE_C" };
            Block(plan, MapSide.East, -190f, 8f, 4, 7, 1, 4f, 4.5f, hall);
            Mark(plan, MapSide.East, -112f, 9f, "OilDepot/Tank_C", 180f);
            Block(plan, MapSide.East, -66f, 8f, 4, 6, 2, 4f, 4f, chem);
            Mark(plan, MapSide.East, -30f, 8f, "Treatment/PipePile", 180f);
            Mark(plan, MapSide.East, -8f, 9f, "MeatPlant/WaterTower", 180f);
            Block(plan, MapSide.East, 30f, 8f, 4, 6, 1, 4f, 4.5f, hall);
            Mark(plan, MapSide.East, 112f, 8f, "MeatPlant/Chimney", 180f);
            Block(plan, MapSide.East, 150f, 8f, 4, 6, 2, 4f, 4f, chem);
            Mark(plan, MapSide.East, 196f, 11f, "OilDepot/PumpHouse", 270f);
            Block(plan, MapSide.North, -76f, 8f, 7, 4, 1, 4f, 4.5f, hall);
            Mark(plan, MapSide.North, -36f, 10f, "OilDepot/Tank_C", 180f);
            Mark(plan, MapSide.North, -12f, 9f, "MeatPlant/WaterTower", 180f);
            Block(plan, MapSide.North, 26f, 8f, 6, 4, 2, 4f, 4f, chem);
            Mark(plan, MapSide.North, 72f, 11f, "OilDepot/PumpHouse", 180f);
            return FinishOutskirts(environment, plan);
        }

        // Луна-парк: остатки аттракционов, ларьки и вагончики артистов среди разросшихся деревьев
        private static int DressParkOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("ParkOutside", 6123, ParkFolder + "M_ParkLot.mat", new Color(0.52f, 0.43f, 0.40f, 0.6f),
                new[] { "Park/CartCandy", "Park/CartHot", "Park/KioskIce", "Park/PosterCol", "Park/ParkLamp", "Park/CageWagon", "Park/SwingBoat_C", "Park/ParkLamp" },
                new[] { "Park/BumpCar_A", "Park/BumpCar_C", "Park/ParkBench", "Park/ParkBin", "Park/BumpRim_A", "Park/FlowerBed", "Park/Scrap", "SalvageCars/Ochre", "SalvageCars/Lagoon", "Farm/FarmFence" });
            Highway(plan, "Park/ParkLamp", 18f);
            Track(plan, MapSide.East, -140f);
            Track(plan, MapSide.West, 64f, -6f);
            Track(plan, MapSide.East, 100f);
            Mark(plan, MapSide.South, -46f, 13.2f, "SalvageCars/Ochre", 95f);
            Mark(plan, MapSide.South, 38f, 16.8f, "SchoolBus/Finishes/Bus_Ivory", 270f);
            foreach (var (z, away, model, yaw) in new[]
                     {
                         (-196f, 12f, "Farm/House", 270f), (-168f, 8f, "Park/CageWagon", 200f), (-112f, 9f, "Park/GateTower", 180f), (-104f, 9f, "Park/GateTower", 180f), (-72f, 13f, "Park/CoastHill", 90f), (-40f, 8f, "Park/KioskCorn", 270f),
                         (-14f, 12f, "Park/RadioHouse", 270f), (20f, 8f, "Park/CageWagon", 160f), (58f, 11f, "MeatPlant/WaterTower", 180f), (80f, 13f, "Park/CoastHill", 180f), (124f, 8f, "Park/KioskToy", 270f), (158f, 13f, "Park/CoastHill", 90f), (192f, 8f, "Park/CageWagon", 190f),
                     })
                Mark(plan, MapSide.East, z, away, model, yaw);
            foreach (var (x, away, model, yaw) in new[]
                     {
                         (-86f, 8f, "Park/CageWagon", 170f), (-62f, 8f, "Park/KioskIce", 180f), (-38f, 10f, "Park/CoastHill", 180f), (-14f, 8f, "Park/KioskToy", 180f), (20f, 8f, "Park/CageWagon", 200f), (38f, 12f, "Farm/House", 180f), (64f, 11f, "Park/CoastHill", 180f), (92f, 8f, "Park/KioskCorn", 180f),
                     })
                Mark(plan, MapSide.North, x, away, model, yaw);
            return FinishOutskirts(environment, plan);
        }

        // Карьер: наверху скал — брошенная техника и вышки дозорных, за забором и низким бортом — степь с валунами и отвалами
        private static int DressQuarryOutskirts(Transform environment)
        {
            OutskirtsPlan plan = NewOutskirts("QuarryOutside", 5123, QuarryFolder + "M_QuarryPit.mat", new Color(0.66f, 0.55f, 0.41f, 0.58f),
                new[] { "Quarry/Rock_C", "Quarry/Rock_D", "Quarry/Gravel_B", "Quarry/Compressor", "Quarry/Hopper", "Quarry/RaidFlag", "Quarry/Rock_B" },
                new[] { "Quarry/Boulder_A", "Quarry/Boulder_B", "Quarry/Boulder_A", "Quarry/Stones_A", "Quarry/Stones_B", "Quarry/Tyres", "Quarry/Pipes", "Quarry/Cart_A", "Quarry/Spikes", "Quarry/Hedgehog", "SalvageCars/Oxide" });
            plan.Raised = QuarryPlateau;
            plan.TreeStep = 11f;
            plan.LowStep = 9f;
            plan.TallStep = 18f;
            plan.Roads.Add((new Vector2(0f, -225f), new Vector2(0f, -270f), 6f, false));
            plan.Roads.Add((new Vector2(0f, -241f), new Vector2(-150f, -247f), 5f, false));
            Track(plan, MapSide.West, -100f, -6f);
            for (int i = 0; i < 5; i++) // скалы тянутся дальше углов карты, иначе сбоку виден край плато
            {
                string cliff = "Quarry/Cliff_" + "BCA"[i % 3];
                Mark(plan, MapSide.West, 225.9f, 5.5f + i * 10f, cliff, 180f);
                Mark(plan, MapSide.South, 105.9f, 5.5f + i * 10f, cliff, 270f);
            }
            Mark(plan, MapSide.South, -26f, 15f, "Quarry/DumpTruck_A", 80f);
            Mark(plan, MapSide.South, 40f, 13f, "Quarry/Gravel_A", 0f);
            Mark(plan, MapSide.South, 74f, 12f, "Quarry/Gravel_C", 40f);
            Mark(plan, MapSide.West, -20f, 14f, "Quarry/Gravel_C", 90f);
            Mark(plan, MapSide.West, 90f, 14f, "Quarry/Gravel_A", 0f);
            foreach (var (z, away, model, yaw) in new[]
                     {
                         (-206f, 8f, "Quarry/Conveyor", 90f), (-170f, 6f, "Quarry/Watchtower", 180f), (-118f, 11f, "Quarry/DumpTruck_B", 250f), (-76f, 9f, "Quarry/Trailer_A", 262f), (-40f, 13f, "Quarry/Excavator", 230f), (-4f, 5.5f, "Quarry/RaidFlag", 180f),
                         (40f, 8f, "Quarry/DrillRig", 200f), (84f, 6f, "Quarry/Watchtower", 180f), (128f, 9f, "Quarry/Compressor", 160f), (170f, 5.5f, "Quarry/RaidFlag", 180f), (194f, 11f, "Quarry/Trailer_C", 268f),
                     })
                Mark(plan, MapSide.East, z, away, model, yaw);
            foreach (var (x, away, model, yaw) in new[]
                     {
                         (-90f, 6f, "Quarry/Watchtower", 180f), (-52f, 11f, "Quarry/DumpTruck_A", 200f), (-24f, 5.6f, "Quarry/RaidFlag", 180f), (2f, 6.5f, "Quarry/Watchtower", 180f), (28f, 5.6f, "Quarry/RaidFlag", 180f), (48f, 13f, "Quarry/Excavator", 150f), (88f, 6f, "Quarry/Watchtower", 180f),
                     })
                Mark(plan, MapSide.North, x, away, model, yaw);
            return FinishOutskirts(environment, plan);
        }
    }
}
