using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Этаж −2 «Сектор 2. Жильё»: здесь жили учёные с семьями. Холл лифта, комната отдыха, спортзал, спальни с детскими рисунками,
    /// кухня с холодильниками и столовая с колоннами, где ждёт Мясник: столы так и остались накрытыми.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Science/Create Floor −2 (жильё, Мясник)")]
        public static void CreateScienceFloor2() => CreateStorey(new LabStorey
        {
            Number = 2,
            Lift = new Vector3(26f, 0f, 53.2f),
            Rooms = new[]
            {
                ("F2_Lift", Rect.MinMaxRect(16f, 40f, 36f, 56f)), ("F2_Lounge", Rect.MinMaxRect(16f, 20f, 36f, 40f)), ("F2_Gym", Rect.MinMaxRect(16f, 0f, 36f, 20f)),
                ("F2_Hall", Rect.MinMaxRect(10f, 0f, 16f, 56f)), ("F2_BedEast", Rect.MinMaxRect(-2f, 0f, 10f, 18f)), ("F2_BedWest", Rect.MinMaxRect(-14f, 0f, -2f, 18f)),
                ("F2_Kitchen", Rect.MinMaxRect(-36f, 0f, -14f, 18f)), ("F2_Canteen", Rect.MinMaxRect(-36f, 18f, 10f, 56f)),
            },
            Walls = new[] { "Hospital/WardI_A", "Hospital/WardI_B", "Hospital/WardI_A", "Hospital/WardI_C" },
            Section = 2.6f, Height = 3.5f, Thick = 0.6f,
            Air = new Color(0.50f, 0.50f, 0.50f), Ceiling = new Color(0.52f, 0.49f, 0.44f), Tint = new Color(0.88f, 0.87f, 0.82f), Lamp = new Color(1f, 0.88f, 0.68f) * 0.95f,
            Lamps = new[]
            {
                (20f, 56f), (33f, 56f), (19.5f, 40f), (32.6f, 40f), (20f, 20f), (32.4f, 20f), (13f, 56f), (1f, 18f), (7.6f, 18f), (-12f, 18f), (-4.4f, 18f),
                (-32f, 18f), (-18.6f, 18f), (-32f, 56f), (-20f, 56f), (-7f, 56f), (5f, 56f), (-26f, 37.5f), (0f, 37.5f), (-13f, 47.5f), (-13f, 27.5f),
            },
            SideLamps = new[] { (16f, 36f), (16f, 20f), (16f, 3f), (36f, 30f), (36f, 8f), (10f, 32f), (10f, 22f), (10f, 4f), (-2f, 4f), (-14f, 4f) },
            Furnish = FurnishFloor2,
            Boss = ctx => GuardFloor(MakeBossButcher(ctx, LabBossData(GetOrCreateBossButcherData(), "LabButcher", "Мясник «Карьера-4»"), LabBossLoot("LabButcher", ctx), Raid.LabFloors.BossId(2), new Vector3(-15f, 0f, 45f), null), 18f, 135f),
            Zones = new[]
            {
                CityZone("F2Lounge", 18f, 22f, 34f, 37f, 3, 1, 2, "walker"), CityZone("F2Gym", 18f, 2f, 34f, 18f, 3, 2, 3, "walker", "runner"), CityZone("F2Hall", 11f, 2f, 15f, 36f, 2, 1, 1, "walker"),
                CityZone("F2BedEast", -1f, 2f, 9f, 14f, 2, 1, 1, "walker"), CityZone("F2BedWest", -13f, 2f, -3f, 14f, 2, 1, 2, "walker"), CityZone("F2Kitchen", -34f, 2f, -16f, 15f, 4, 2, 2, "walker", "runner"),
            },
            Loot = items => SaveLootTable("LT_LabFloor2", 2, 3, items, // жильё: еда, вода и лекарства чаще
                ("ammo_rifle", 20, 34, 0.9f), ("ammo_rifle_ap", 14, 24, 0.65f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 10, 18, 0.25f),
                ("metal", 3, 6, 0.45f), ("parts", 3, 7, 0.75f), ("cloth", 3, 6, 0.7f), ("food_can", 2, 5, 0.7f), ("water", 2, 5, 0.7f),
                ("bandage", 1, 3, 0.55f), ("medkit", 1, 1, 0.4f), ("grenade", 1, 2, 0.3f), ("serum", 1, 1, 0.09f), ("armor_plate", 1, 1, 0.28f)),
        });

        private static void FurnishFloor2(LabRig r)
        {
            WorksSite s = r.Site;
            LabThings t = r.Things;
            DecalBrush b = r.Paint;
            const string lino = "Hospital/Lino.png", parquet = "MeatPlant/Parquet.png", tile = "Hospital/HTile.png";
            r.Floor("F2_Lift", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            r.Floor("F2_Lounge", parquet, parquet);
            r.Floor("F2_Gym", lino, lino, new Color(0.72f, 0.74f, 0.76f));
            r.Floor("F2_Hall", lino, lino);
            r.Floor("F2_BedEast", parquet, parquet);
            r.Floor("F2_BedWest", parquet, parquet);
            r.Floor("F2_Kitchen", tile, tile);
            r.Floor("F2_Canteen", "MeatPlant/Tile.png", "MeatPlant/Tile.png", new Color(0.90f, 0.86f, 0.78f));

            r.Row(0f, -36f, 36f);
            r.Row(56f, -36f, 36f);
            r.Row(40f, 16f, 36f, 26f);
            r.Row(20f, 16f, 36f, 26f);
            r.Row(18f, -36f, 10f, -25f, -8f);
            r.Column(-36f, 0f, 56f);
            r.Column(36f, 0f, 56f);
            r.Column(16f, 0f, 56f, 9f, 30f);
            r.Column(10f, 0f, 56f, 9f, 40f);
            r.Column(-2f, 0f, 18f, 9f);
            r.Column(-14f, 0f, 18f, 9f);

            // Холл лифта
            s.Put("Hospital/Chairs", 20.6f, 54.6f);
            s.Put(Tp + "Cabinet", 32.6f, 54.6f);
            s.Put("OilDepot/Desk", 32.4f, 46.4f, 180f);
            s.Put("Hospital/HBench", 18.4f, 48f, 90f);
            s.Put("Park/Vending", 17.8f, 54.4f);
            s.Crate(34.4f, 41.8f);
            s.Crate(17.6f, 43f);

            // Комната отдыха
            t.Put("Tv", 20.2f, 39f);
            t.Put("Rug", 20.4f, 36f);
            t.Put("Sofa", 20.4f, 34f, 180f);
            t.Put("Armchair", 17.7f, 36.2f, 270f);
            t.Put("PingPong", 31.6f, 30.6f, 8f);
            s.All("OilDepot/Cabinet", 180f, (31f, 39f), (34f, 39f));
            s.Put("Quarry/MessTable", 32f, 23.4f, 180f);
            t.Put("Rug", 26.6f, 34.6f, 90f);
            t.Put("Sofa", 28.6f, 35.8f, 90f);
            t.Put("Armchair", 25.2f, 37.4f, 20f);
            s.Put("Rooms/furn_shelves", 23.4f, 39.1f);
            s.Put("Rooms/furn_table", 21.6f, 28.4f, 90f);
            s.Put("Park/Vending", 34.8f, 27.4f, 270f);
            t.Put("Armchair", 20f, 23.2f, 30f);
            t.Put("Armchair", 22.6f, 22.8f, 335f);
            s.Crate(34.4f, 36f);
            s.Crate(17.6f, 21.6f);

            // Спортзал
            t.Put("Treadmill", 18f, 18f, 180f);
            t.Put("Treadmill", 19.6f, 18f, 180f);
            t.Put("Treadmill", 21.2f, 18f, 180f);
            t.Put("Dumbbells", 31f, 19f);
            t.Put("Dumbbells", 33.8f, 19f);
            t.Put("BenchPress", 32.4f, 14.6f);
            t.Put("BenchPress", 32.4f, 10.6f);
            t.Put("Bag", 20f, 3.4f);
            t.Put("Bag", 23.4f, 2.8f, 20f);
            t.Put("Mat", 29.6f, 4.6f);
            t.Put("Mat", 24.6f, 8.6f, 90f);
            t.Put("Mat", 24.4f, 14f);
            t.Put("BenchPress", 28.6f, 14.6f);
            t.Put("BenchPress", 28.6f, 10.6f);
            t.Put("Bag", 26.8f, 3f, 340f);
            t.Put("Dumbbells", 34.8f, 6.4f, 270f);
            s.All("Hospital/HBench", 180f, (19f, 12.6f), (32.6f, 1.4f));
            s.Crate(34.6f, 1.6f);
            s.Crate(17.6f, 1.6f);

            // Коридор: бельё так и висит
            s.Put("Quarry/Laundry_A", 13f, 47f, 90f);
            s.Put(Ml + "Gurney", 14.6f, 22f, 90f);
            s.Put(Ml + "FootLocker", 11.2f, 33f, 270f);
            s.Crate(11.6f, 1.6f);
            s.Crate(14.4f, 54.4f);

            // Спальни: в восточной жили дети
            foreach (float x in new[] { -0.6f, 2.4f, 5.4f, 8.4f })
                s.Put("Rooms/furn_bed_a", x, 15.8f);
            foreach (float x in new[] { 2f, 5f })
                s.Put("Rooms/furn_bed_a", x, 2.2f, 0f);
            string[] art = { "Drawing_House", "Drawing_Family", "Drawing_Monster", "Drawing_House", "Drawing_Family" };
            for (int i = 0; i < 5; i++)
                t.Put(art[i], 0.9f + i * 1.75f, 17.4f, 0f, 1.35f + (i % 2) * 0.22f).transform.Rotate(0f, 0f, new[] { -4f, 3f, -2f, 5f, -3f }[i], Space.Self);
            s.Put("Park/BigBear", 8.4f, 4f, 215f, 0.55f);
            s.Put("Park/Doll_A", 1f, 6.4f, 200f, 0.6f);
            s.Put("Park/CircusBall", 6.6f, 6.6f, 180f, 0.4f);
            t.Put("Rug", 4f, 9f);
            s.Crate(8.6f, 1.6f);
            LabNotice(s, "Drawings", new Vector3(4.4f, 0f, 14f), 5f, "ui.raid.lab_drawings");
            foreach (float x in new[] { -12.6f, -4.2f })
                s.Put("Rooms/furn_bed_a", x, 15.8f);
            foreach (float x in new[] { -12.6f, -9.6f, -6.6f })
                s.Put(Ml + "Bunk", x, 1.8f);
            s.All(Wk + "Locker", 180f, (-11.6f, 6f));
            s.Put("Rooms/furn_shelves", -10.8f, 17f);
            s.Put("Rooms/furn_table", -5.4f, 5.4f);
            t.Put("Rug", -8f, 10.4f);
            t.Put("Armchair", -4f, 12.6f, 60f);
            s.Crate(-3.4f, 1.6f);

            // Кухня
            foreach (float x in new[] { -34.6f, -33.3f, -32f, -30.7f, -29.4f })
                t.Put("Fridge", x, 16.9f);
            foreach (float x in new[] { -21f, -19.7f })
                t.Put("Fridge", x, 16.9f);
            t.Put("Counter", -31f, 11.6f);
            t.Put("Counter", -28f, 11.6f);
            t.Put("Counter", -22f, 11.6f);
            t.Put("Counter", -19f, 11.6f);
            s.Put("Rooms/furn_table", -24.6f, 6.4f, 90f);
            t.Put("Counter", -31f, 6f);
            t.Put("Counter", -28f, 6f);
            s.Put("Quarry/FieldStove", -20.6f, 4.4f);
            s.Put("Quarry/FieldStove", -17.6f, 4.4f);
            s.Put("Hospital/Hood", -16.4f, 16.6f);
            s.All("Quarry/Sacks", 180f, (-34.4f, 2f), (-24f, 2f));
            s.Crate(-34.6f, 8.8f);
            s.Crate(-15.6f, 1.6f);

            // Столовая: колонны, накрытые столы вдоль стен, посередине место для боя
            foreach (float x in new[] { -26f, -13f, 0f })
                foreach (float z in new[] { 28f, 38f, 48f })
                    if (x != -13f || z != 38f)
                        r.Pillar(x == -13f ? "MeatPlant/Column_B" : "MeatPlant/Column_A", x, z);
            foreach (float z in new[] { 26f, 34f, 42f, 50f })
                s.Put("MeatPlant/Table", -33f, z);
            foreach (float z in new[] { 24.4f, 31.6f, 49f })
                s.Put("MeatPlant/Table", 6.6f, z);
            foreach (float x in new[] { -19.6f, -6.6f })
                s.Put("MeatPlant/Table", x, 24.6f, 90f);
            foreach (float x in new[] { -30f, -26f, -22f, -18f, -14f, -10f, -6f, -2f })
                Oil(s.Root, "Quarry/CantI_A", new Vector3(x, 0f, 55.3f), Vector3.back);
            HospSupport(s.Solids, new Vector3(-16f, 1.4f, 55.3f), new Vector3(32f, 2.8f, 0.8f));
            s.Crate(-34.6f, 54.4f);
            s.Crate(8.4f, 54.4f);
            s.Crate(-34.6f, 19.8f);
            s.Crate(8.6f, 19.6f);
            LabNotice(s, "Tables", new Vector3(5f, 0f, 40f), 5f, "ui.raid.lab_tables");
            Color yellow = new Color(1f, 0.74f, 0.20f, 0.8f);
            r.Number(26f, 45f, yellow);
            b.Line(23.6f, 50.2f, 28.4f, 50.2f, yellow, 1.5f);

            foreach (var (id, x, z) in new[] { ("f2_lift", 26f, 46f), ("f2_lounge", 26f, 30f), ("f2_gym", 26f, 10f), ("f2_beds", -2f, 9f), ("f2_kitchen", -25f, 9f), ("f2_canteen", -13f, 38f) })
                r.Name(id, x, z);
        }
    }
}
