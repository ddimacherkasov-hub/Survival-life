using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Этаж −1 «Сектор 1. Приёмка»: сюда спускали людей, грузы и бочки. Шлюз лифта, досмотр с очередью чемоданов, санпропускник,
    /// склад бочек, погрузчики и большой склад, где ждёт Бугай.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Science/Create Floor −1 (приёмка, Бугай)")]
        public static void CreateScienceFloor1() => CreateStorey(new LabStorey
        {
            Number = 1,
            Lift = new Vector3(-26f, 0f, 53.2f),
            Rooms = new[]
            {
                ("F1_Lift", Rect.MinMaxRect(-36f, 40f, -16f, 56f)), ("F1_Check", Rect.MinMaxRect(-36f, 14f, -16f, 40f)), ("F1_Wash", Rect.MinMaxRect(-36f, 0f, -16f, 14f)),
                ("F1_Hall", Rect.MinMaxRect(-16f, 0f, -10f, 56f)), ("F1_Drums", Rect.MinMaxRect(-10f, 0f, 12f, 22f)), ("F1_Lifters", Rect.MinMaxRect(12f, 0f, 36f, 22f)),
                ("F1_Store", Rect.MinMaxRect(-10f, 22f, 36f, 56f)),
            },
            Walls = new[] { Ml + "BkW_A", Ml + "BkW_B", Ml + "BkW_A", Ml + "BkW_C", Ml + "BkW_A", Ml + "BkW_D", Ml + "BkW_E" },
            Air = new Color(0.48f, 0.52f, 0.56f), Ceiling = new Color(0.46f, 0.50f, 0.56f), Tint = new Color(0.80f, 0.84f, 0.84f), Lamp = new Color(0.82f, 0.94f, 1f) * 0.9f,
            Lamps = new[]
            {
                (-33f, 56f), (-19f, 56f), (-33f, 40f), (-19.5f, 40f), (-32f, 14f), (-20f, 14f), (-13f, 56f), (-6f, 22f), (7f, 22f), (17f, 22f), (33f, 22f),
                (-5f, 56f), (6f, 56f), (17f, 56f), (29f, 56f), (4f, 41.95f), (24f, 41.95f), (-3f, 30.95f), (17f, 29.95f), (28.6f, 30.95f),
            },
            SideLamps = new[] { (-10f, 34f), (-10f, 16f), (-10f, 3f), (36f, 45f), (36f, 26f), (36f, 8f), (12f, 4f), (-16f, 20f), (-16f, 3f), (-16f, 45f) },
            Furnish = FurnishFloor1,
            Boss = ctx =>
            {
                var chunk = AssetDatabase.LoadAssetAtPath<GameObject>(LabFloorsFolder + "CrateChunk.prefab");
                return GuardFloor(MakeBossBrute(ctx, LabBossData(GetOrCreateBossBruteData(), "LabBrute", "Бугай «Карьера-4»"), LabBossLoot("LabBrute", ctx), Raid.LabFloors.BossId(1), new Vector3(15f, 0f, 45f), null, chunk), 16f, 215f);
            },
            Zones = new[]
            {
                CityZone("F1Check", -34f, 16f, -18f, 34f, 3, 1, 2, "walker"), CityZone("F1Wash", -34f, 2f, -18f, 12f, 2, 1, 1, "walker"), CityZone("F1Hall", -15f, 2f, -11f, 26f, 2, 1, 1, "walker"),
                CityZone("F1Drums", -8f, 2f, 10f, 20f, 3, 1, 2, "walker"), CityZone("F1Lifters", 14f, 2f, 34f, 20f, 3, 2, 3, "walker", "runner"),
            },
            Loot = items => SaveLootTable("LT_LabFloor1", 2, 3, items, // чуть богаче периметра
                ("ammo_rifle", 20, 32, 0.9f), ("ammo_rifle_ap", 12, 22, 0.6f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 10, 18, 0.25f),
                ("metal", 4, 8, 0.7f), ("parts", 3, 7, 0.8f), ("cloth", 2, 5, 0.5f), ("fuel", 2, 4, 0.45f), ("food_can", 1, 3, 0.3f), ("water", 1, 3, 0.3f),
                ("bandage", 1, 3, 0.5f), ("medkit", 1, 1, 0.35f), ("grenade", 1, 2, 0.3f), ("serum", 1, 1, 0.08f), ("armor_plate", 1, 1, 0.25f)),
        });

        private static void FurnishFloor1(LabRig r)
        {
            WorksSite s = r.Site;
            const string concrete = "MeatPlant/Concrete.png", slab = "OilDepot/Slab.png";
            r.Floor("F1_Lift", concrete, slab);
            r.Floor("F1_Check", "Hospital/Lino.png", "Hospital/Lino.png");
            r.Floor("F1_Wash", "Hospital/HTile.png", "Treatment/PTile.png");
            r.Floor("F1_Hall", concrete, slab, new Color(0.70f, 0.75f, 0.76f));
            r.Floor("F1_Drums", concrete, slab, new Color(0.74f, 0.78f, 0.74f));
            r.Floor("F1_Lifters", slab, concrete);
            r.Floor("F1_Store", slab, concrete, new Color(0.84f, 0.85f, 0.82f));

            r.Row(0f, -36f, 36f);
            r.Row(56f, -36f, 36f);
            r.Row(40f, -36f, -16f, -26f);
            r.Row(14f, -36f, -16f, -26f);
            r.Row(22f, -10f, 36f, 1f, 26f);
            r.Column(-36f, 0f, 56f);
            r.Column(36f, 0f, 56f);
            r.Column(-16f, 0f, 56f, 7f, 30f);
            r.Column(-10f, 0f, 56f, 10f, 40f);
            r.Column(12f, 0f, 22f, 10f);

            // Шлюз: пост у лифта
            s.Put(Ml + "Console", -20.4f, 54.4f);
            s.Put(Ml + "Server", -17.6f, 54.4f);
            s.Put(Wk + "Locker", -31.4f, 54.6f);
            MilBags(s, -31.4f, 45.4f, 4f);
            s.Put(Ml + "LongCrate", -19.4f, 43.4f, 90f);
            s.Put(Tp + "Vent", -34.6f, 48.4f);
            s.Put(Ml + "AmmoCrates_A", -34.2f, 43.8f);
            s.Put(Ml + "PowerBoard", -17f, 48.6f, 90f);
            s.Crate(-34.4f, 54.4f);
            s.Crate(-34.4f, 41.8f);

            // Досмотр: люди поставили чемоданы в очередь и ушли без них
            r.Things.Put("Scanner", -31.6f, 25f);
            r.Things.Put("Scanner", -20.4f, 23f);
            r.Things.Frame(-28.4f, 25f);
            r.Things.Frame(-23.6f, 25f);
            string[] cases = { "Case_A", "Case_B", "Case_A", "Case_C", "Case_B" };
            var b = r.Paint;
            int k = 0;
            void Queue(float x, float from, float to, float gapFrom = 0f, float gapTo = 0f)
            {
                for (float z = from; z < to; z += b.R(0.72f, 0.95f))
                    if (z < gapFrom || z > gapTo)
                        r.Things.Put(cases[k++ % cases.Length], x + b.R(-0.14f, 0.14f), z, b.R(-12f, 12f) + (k % 4 == 0 ? 90f : 0f));
            }
            Queue(-31.6f, 28.4f, 38.6f);
            Queue(-30.3f, 29.6f, 36f);
            Queue(-20.4f, 26.2f, 38.4f, 27.4f, 32.6f);
            foreach (var (x, z) in new[] { (-31.6f, 26.7f), (-31.6f, 22.9f), (-20.4f, 24.8f), (-20.4f, 21f) }) // на ленте
                r.Things.Put(cases[k++ % cases.Length], x, z, b.R(70f, 110f), 0.79f);
            foreach (var (x, z, yaw) in new[] { (-33.4f, 20.6f, 40f), (-32.2f, 19.6f, 110f), (-33.8f, 18.8f, 5f), (-18.6f, 18.6f, 65f), (-19.8f, 17.4f, 150f) }) // проверенные, так и не забрали
                r.Things.Put(cases[k++ % cases.Length], x, z, yaw);
            s.Put("Hospital/Chairs", -34.8f, 33.6f, 90f);
            s.Put("OilDepot/Desk", -32.6f, 16.4f);
            s.Put("OilDepot/Desk", -22.4f, 17.6f, 180f);
            s.Put(Ml + "Gurney", -29.4f, 19f, 70f);
            s.All("Hospital/HBench", 180f, (-28.6f, 37.6f), (-23.4f, 37.6f));
            s.Put(Tp + "Cabinet", -19f, 15.4f);
            s.Crate(-34.4f, 38.4f);
            s.Crate(-17.6f, 34.4f);
            LabNotice(s, "Cases", new Vector3(-26f, 0f, 33.5f), 5f, "ui.raid.lab_cases");

            // Санпропускник: душ, шкафчики, одежду складывали в бочки
            s.All(Tp + "Shower", 180f, (-34.4f, 12.8f), (-32.8f, 12.8f), (-31.2f, 12.8f), (-22.4f, 12.8f), (-20.8f, 12.8f), (-19.2f, 12.8f));
            s.All(Wk + "Locker", 180f, (-33.4f, 5f), (-30.6f, 5f));
            s.All("Hospital/HBench", 180f, (-33f, 7.6f), (-22.4f, 4.4f));
            s.All(Tp + "ToxDrums", 180f, (-25.6f, 2f));
            s.Crate(-34.4f, 1.6f);
            s.Crate(-17.8f, 1.6f);
            foreach (float x in new[] { -33.6f, -31f, -21.6f, -19.4f })
                b.Add(b.Under, x, 10.6f, 1.2f, 12, 0.95f, 0f);
            s.Air("FX_WorksDrip", -32.8f, 2.4f, 12f);
            s.Air("FX_WorksDrip", -20.8f, 2.4f, 12f);

            // Коридор
            s.Put(Ml + "Gurney", -11.6f, 19f, 90f);
            s.Put(Ml + "Rubble", -13.4f, 47.4f);
            s.Put(Wk + "Duct", -11.2f, 26f, 90f);
            s.Crate(-14.6f, 54.4f);
            s.Crate(-14.6f, 1.6f);
            s.Air("FX_WorksSparks", -10.6f, 2.6f, 25f);

            // Склад бочек: та самая зелёная дрянь
            s.All(Tp + "ChemRack_A", 180f, (-7.6f, 20.4f), (5.4f, 20.4f));
            s.All(Tp + "ChemRack_C", 180f, (9f, 20.4f));
            s.All(Tp + "ToxDrums", 180f, (-7.4f, 3f), (-3.8f, 2.6f), (3f, 7f), (8.8f, 3f));
            s.All(Tp + "ToxBarrel", 150f, (-5f, 6.4f), (5.8f, 6f), (0.4f, 12.6f), (-3.4f, 15.6f));
            s.All(Tp + "Ibc", 180f, (0f, 2.8f), (6.8f, 14f));
            s.Put(Wk + "ToxSign", -8.6f, 13.4f, 215f);
            s.Crate(-8.4f, 17.4f);
            s.Crate(10.4f, 6f);
            foreach (var (x, z, size) in new[] { (-4.6f, 4.6f, 3.4f), (4.6f, 5f, 3f), (0.8f, 11f, 2.6f), (6f, 11.8f, 2.4f) })
            {
                b.Add(b.Under, x, z, size, b.Pick(2), 0.95f);
                b.Add(b.Over, x + 0.6f, z - 0.4f, 1.3f, 3);
            }
            foreach (var (x, z) in new[] { (-5f, 4f), (4.4f, 6f) }) // светится само
                s.Lit(new Vector3(x, 0.35f, z), 5f, new Color(0.45f, 1f, 0.35f) * 0.7f, 9, false);

            // Погрузчики
            s.Put("MeatPlant/Forklift", 16f, 18.4f, 180f);
            s.Put("MeatPlant/Forklift", 19.4f, 18.6f, 176f);
            s.Put("MeatPlant/Forklift", 21.6f, 7.4f, 235f);
            s.Put(Ml + "PowerBoard", 31.6f, 20.8f);
            s.Put("MeatPlant/Rack_B", 34.2f, 15f, 270f);
            s.Put("MeatPlant/Rack_A", 34.2f, 11.6f, 270f);
            s.All("MeatPlant/Pallets_A", 180f, (15f, 3f), (27.4f, 9.4f), (30.6f, 3f));
            s.All("MeatPlant/Pallets_B", 180f, (17.8f, 3f), (34f, 3f));
            s.Put(Wk + "Bin", 23.4f, 2.4f);
            s.Crate(13.6f, 6f);
            s.Crate(34.4f, 6.4f);
            b.Tyres(2.2f, (16f, 16f), (18f, 11f), (25f, 13f), (26f, 24f), (24f, 34f));
            b.Tyres(2.2f, (21f, 8f), (14f, 10f), (8f, 10f));
            foreach (float x in new[] { 14.3f, 17.7f, 21.1f })
                b.Line(x, 16.2f, x, 20.8f, new Color(1f, 0.74f, 0.20f, 0.85f), 1.2f);

            s.Put("MeatPlant/Pallets_C", 28f, 15.4f);
            s.Put(Wk + "Drums", 18f, 12.6f);

            // Большой склад: стеллажи по стене, контейнеры и штабели — укрытие от ящиков Бугая
            s.All("MeatPlant/Rack_A", 180f, (-7.4f, 54.4f), (3.6f, 54.4f), (12.4f, 54.4f), (26f, 54.4f));
            s.All("MeatPlant/Rack_B", 180f, (-4.4f, 54.4f), (9.4f, 54.4f), (20.6f, 54.4f), (32f, 54.4f));
            s.All("MeatPlant/Rack_C", 180f, (0.6f, 54.4f), (23.6f, 54.4f));
            s.Put("Container40/Container40_Harbor", 7f, 31f, 90f);
            s.Put("Container40/Container40_Harbor", 32.6f, 37f, 180f);
            s.All("MeatPlant/Pallets_A", 180f, (-4f, 47f), (20.6f, 36f), (8f, 48f));
            s.All("MeatPlant/Pallets_B", 180f, (-1.4f, 46.8f), (25.8f, 48f));
            s.All("MeatPlant/Pallets_C", 180f, (23.4f, 35.8f), (-6.4f, 28f));
            s.All(Ml + "LongCrate", 180f, (18f, 25.6f), (28.6f, 47.8f));
            s.All(Wk + "Drums", 180f, (-8f, 36f), (13.6f, 27.6f));
            s.Put("MeatPlant/Pallets_B", 32f, 28f);
            s.Put("MeatPlant/Pallets_A", 0.4f, 35.6f);
            s.Put(Ml + "AmmoCrates_B", 15.6f, 50.4f);
            s.Put("MeatPlant/Forklift", 22f, 29.6f, 200f);
            s.All(Wk + "Column", 180f, (4f, 42f), (24f, 42f), (-3f, 31f), (17f, 30f), (28.6f, 31f));
            s.Put("MeatPlant/Forklift", 12.4f, 36.4f, 120f);
            s.Crate(-8.4f, 24f);
            s.Crate(34.4f, 24.2f);
            s.Crate(34.4f, 51.6f);
            s.Crate(16.6f, 54.4f);
            Color yellow = new Color(1f, 0.74f, 0.20f, 0.85f);
            foreach (float z in new[] { 38f, 42f })
                b.Line(-8f, z, 3f, z, yellow, 1.3f);
            b.Line(-6f, 51.6f, 33f, 51.6f, yellow, 1.3f);
            b.Tyres(2.2f, (26f, 24f), (22f, 32f), (16f, 40f), (12f, 48f));

            r.Number(-26f, 44f, yellow);
            b.Line(-28.4f, 50.2f, -23.6f, 50.2f, yellow, 1.5f);
            LabCrateChunk(r.Things, s);

            foreach (var (id, x, z) in new[] { ("f1_lift", -26f, 46f), ("f1_check", -26f, 27f), ("f1_wash", -26f, 7f), ("f1_drums", 1f, 11f), ("f1_lifters", 24f, 11f), ("f1_store", 13f, 40f) })
                r.Name(id, x, z);
        }
    }
}
