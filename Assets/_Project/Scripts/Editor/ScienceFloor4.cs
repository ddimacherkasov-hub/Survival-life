using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Этаж −4 «Сектор 4. Очистка»: здесь всё и началось. Лопнувшая труба, насосы, реагенты, камера за стеклом с красной кнопкой,
    /// карантин и зал отстойников, где засела Матка.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Science/Create Floor −4 (очистка, Матка)")]
        public static void CreateScienceFloor4() => CreateStorey(new LabStorey
        {
            Number = 4,
            Lift = new Vector3(-26f, 0f, 53.2f),
            Rooms = new[]
            {
                ("F4_Lift", Rect.MinMaxRect(-36f, 40f, -16f, 56f)), ("F4_Pump", Rect.MinMaxRect(-36f, 20f, -16f, 40f)), ("F4_Chem", Rect.MinMaxRect(-36f, 0f, -16f, 20f)),
                ("F4_Pipe", Rect.MinMaxRect(-16f, 0f, -8f, 56f)), ("F4_Glass", Rect.MinMaxRect(-8f, 32f, 12f, 48f)), ("F4_Cell", Rect.MinMaxRect(-8f, 48f, 12f, 56f)),
                ("F4_Quar", Rect.MinMaxRect(12f, 32f, 36f, 56f)), ("F4_Tank", Rect.MinMaxRect(-8f, 0f, 36f, 32f)),
            },
            Walls = new[] { Tp + "TunI_A", Tp + "TunI_B", Tp + "TunI_D", Tp + "TunI_A", Tp + "TunI_C" },
            Height = 3.5f, Thick = 0.8f,
            Air = new Color(0.44f, 0.49f, 0.44f), Ceiling = new Color(0.41f, 0.47f, 0.41f), Tint = new Color(0.76f, 0.82f, 0.75f), Lamp = new Color(0.90f, 1f, 0.78f) * 0.85f,
            Lamps = new[]
            {
                (-33f, 56f), (-19f, 56f), (-32f, 40f), (-19.6f, 40f), (-32f, 20f), (-19.6f, 20f), (-3f, 32f), (7.6f, 32f), (17f, 32f), (30f, 32f),
                (16f, 56f), (24f, 56f), (32f, 56f), (0.5f, 21.8f), (27.5f, 9.8f),
            },
            SideLamps = new[] { (-16f, 36f), (-16f, 24f), (-16f, 3f), (-8f, 16f), (12f, 36f), (36f, 38f), (36f, 26f), (36f, 6f) },
            RedLamps = new[] { (-12f, 56f), (-5f, 56f), (9f, 56f) },
            Zombies = new[] { "walker", "runner", "spitter", "larva" },
            Furnish = FurnishFloor4,
            Boss = ctx => GuardFloor(MakeBossMatriarch(ctx, LabBossData(GetOrCreateBossMatriarchData(), "LabMatriarch", "Матка «Карьера-4»"), LabBossLoot("LabMatriarch", ctx), Raid.LabFloors.BossId(4), new Vector3(14f, 0f, 16f), null,
                new[] { new Vector3(2.6f, 0f, 14.4f), new Vector3(25.4f, 0f, 18.6f), new Vector3(15f, 0f, 5.2f) }), 17f, 225f),
            Zones = new[]
            {
                CityZone("F4Pump", -34f, 22f, -18f, 38f, 3, 1, 2, "walker", "runner"), CityZone("F4Chem", -34f, 2f, -18f, 18f, 3, 1, 1, "spitter", "walker"), CityZone("F4Pipe", -15f, 2f, -9f, 30f, 2, 1, 1, "walker"),
                CityZone("F4Glass", -6f, 34f, 10f, 45f, 2, 1, 2, "walker"), CityZone("F4Cell", -6f, 50f, 10f, 54f, 2, 1, 1, "walker"), CityZone("F4Quar", 14f, 34f, 34f, 46f, 3, 1, 2, "spitter", "walker"),
            },
            Loot = items => SaveLootTable("LT_LabFloor4", 2, 3, items, // очистка: огонь против Матки и её кладок
                ("ammo_rifle", 20, 34, 0.8f), ("ammo_rifle_ap", 14, 26, 0.6f), ("ammo_rifle_inc", 14, 24, 0.7f), ("ammo_shotgun_inc", 8, 16, 0.4f), ("ammo_pistol_ap", 12, 20, 0.2f),
                ("metal", 4, 8, 0.55f), ("parts", 4, 8, 0.7f), ("fuel", 2, 5, 0.55f), ("water", 1, 3, 0.25f),
                ("bandage", 2, 4, 0.6f), ("medkit", 1, 1, 0.5f), ("molotov", 1, 2, 0.6f), ("serum", 1, 1, 0.12f), ("armor_plate", 1, 1, 0.32f)),
        });

        private static void FurnishFloor4(LabRig r)
        {
            WorksSite s = r.Site;
            LabThings t = r.Things;
            DecalBrush b = r.Paint;
            const string concrete = "MeatPlant/Concrete.png", slab = "OilDepot/Slab.png", tile = "Treatment/PTile.png";
            r.Floor("F4_Lift", concrete, slab);
            r.Floor("F4_Pump", slab, concrete);
            r.Floor("F4_Chem", tile, concrete, new Color(0.76f, 0.80f, 0.64f));
            r.Floor("F4_Pipe", concrete, slab, new Color(0.66f, 0.70f, 0.66f));
            r.Floor("F4_Glass", "Hospital/Lino.png", "Hospital/Lino.png", new Color(0.66f, 0.72f, 0.72f));
            r.Floor("F4_Cell", "Hospital/HTile.png", tile, new Color(0.84f, 0.72f, 0.68f));
            r.Floor("F4_Quar", "Hospital/HTile.png", tile);
            r.Floor("F4_Tank", concrete, tile, new Color(0.70f, 0.77f, 0.66f));

            r.Row(0f, -36f, 36f);
            r.Row(56f, -36f, 36f);
            r.Row(40f, -36f, -16f, -26f);
            r.Row(20f, -36f, -16f, -26f);
            r.Row(32f, -8f, 36f, 2f, 24f);
            r.Column(-36f, 0f, 56f);
            r.Column(36f, 0f, 56f);
            r.Column(-16f, 0f, 56f, 10f, 30f, 47f);
            r.Column(-8f, 0f, 56f, 9f, 24f, 42f);
            r.Column(12f, 32f, 56f, 40f);

            // Холл лифта
            s.Put(Ml + "Server", -17.8f, 54.6f);
            s.Put(Ml + "PowerBoard", -20.4f, 54.8f);
            s.Put(Tp + "WarnBoard", -31.4f, 42.6f, 200f);
            s.Put(Tp + "Vent", -34.4f, 48.6f);
            s.Put(Wk + "Locker", -31f, 54.6f);
            s.Put(Tp + "ToxDrums", -19f, 42f);
            s.Crate(-34.4f, 54.4f);
            s.Crate(-34.4f, 41.8f);

            // Насосная
            s.All("OilDepot/Pump", 180f, (-31.4f, 36f), (-31.4f, 32f), (-31.4f, 28f));
            s.Put(Tp + "BigPump", -19.4f, 36.6f, 90f);
            s.Put(Tp + "BigValve", -28.9f, 38.7f);
            s.Put(Tp + "BigValve", -22.4f, 38.8f);
            s.Put(Tp + "Blower", -33f, 24.2f, 180f);
            s.Put(Tp + "Blower", -19f, 23f, 180f);
            s.Put("OilDepot/MainValve", -25.6f, 30.4f, 90f);
            s.Put(Tp + "PipePile", -21.6f, 26.4f, 175f);
            s.Put(Wk + "Drums", -29f, 24.2f);
            s.Crate(-34.4f, 38.4f);
            s.Crate(-17.6f, 33f);
            s.Air("FX_WorksDrip", -30f, 2.2f, 33f);
            foreach (var (x, z) in new[] { (-30.6f, 34.4f), (-30.4f, 30f), (-24.4f, 34f), (-23f, 24f) })
                b.Add(b.Under, x, z, b.R(2f, 3f), b.Pick(2), 0.9f);

            // Реагенты
            s.Put(Tp + "Caustic", -33f, 16.4f);
            s.Put("OilDepot/AcidTank", -33.4f, 11.6f);
            s.Put(Tp + "ChemRack_B", -20f, 18.6f);
            s.Put(Tp + "ChemRack_D", -17.3f, 4.6f, 270f);
            s.Put(Tp + "ChemRack_A", -31.4f, 5f);
                        s.All(Tp + "ToxBarrel", 160f, (-28.6f, 13.6f), (-21.8f, 13.4f));
            s.Put(Tp + "Ibc", -20.8f, 4.4f);
            s.Put(Tp + "Shower", -17.4f, 14.4f, 270f);
            s.Crate(-34.4f, 1.6f);
            s.Crate(-24.6f, 1.6f);
            s.Puddle(-25.4f, 7f, (0f, 0f, 1.7f), (1.5f, 0.9f, 1.2f));

            // Труба: лопнула там, где всё началось
            foreach (float z in new[] { 4.4f, 29.4f, 33.4f, 37.4f })
                s.Put(Tp + "BigPipe", -9.4f, z, 90f);
            s.Put("OilDepot/BrokenPipe_A", -9.7f, 16.4f, 90f);
            s.Put(Tp + "BigValve", -9.4f, 45.6f, 90f);
            s.Put("OilDepot/LowPipe", -9.5f, 49.6f, 90f);
            s.Put(Wk + "ToxSign", -9.6f, 20.8f, 215f);
            s.Put(Ml + "Rubble", -14.4f, 51f, 95f);
            s.Crate(-9.4f, 54.4f);
            s.Crate(-9.4f, 1.6f);
            for (float z = 4f; z < 53f; z += 2f) // решётка посередине: под ней шумит вода
                if (Mathf.Abs(z - 16.4f) > 2.7f)
                    t.Put("Grate", -11.7f, z, 0f, 0.012f);
            s.Puddle(-11.4f, 16.6f, (0f, 0f, 1.5f), (-0.9f, 1.5f, 1f));
            s.Air("FX_WorksSteam", -10f, 1.1f, 17.4f, false, 270f, 50f);
            s.Air("FX_WorksSteam", -10f, 1.2f, 15.2f, false, 235f, 35f);
            s.Air("FX_WorksSteam", -9.6f, 1.6f, 44.8f, true);
            s.Air("FX_WorksSparks", -8.6f, 2.6f, 33f);
            s.Lit(new Vector3(-10.8f, 1.9f, 16.4f), 7f, new Color(1f, 0.24f, 0.14f) * 0.9f, 9, true);
            LabNotice(s, "Pipe", new Vector3(-12.4f, 0f, 19f), 5f, "ui.raid.lab_pipe");

            // Камера за стеклом. Кнопку нажали с этой стороны
            foreach (float x in new[] { -6f, -2f, 2f, 6f, 10f })
                LabGlass(r, x, 48f);
            foreach (var (x, y, turn) in new[] { (-5.2f, 1.5f, 8f), (-4.8f, 1.62f, -14f), (-1.1f, 1.72f, -6f), (0.9f, 1.4f, 20f), (1.3f, 1.55f, -4f), (2.9f, 1.8f, 12f), (5.4f, 1.48f, -20f), (9.2f, 1.66f, 6f), (9.6f, 1.5f, -9f) })
                t.Put("Hand", x, 47.9f, 0f, y).transform.Rotate(0f, 0f, turn, Space.Self);
            t.Put("ButtonPost", 2f, 46.6f);
            s.Lit(new Vector3(2f, 1.7f, 46f), 4.5f, new Color(1f, 0.24f, 0.14f) * 0.8f, 9, false);
            s.Put(Ml + "Console", -6.6f, 36.4f, 90f);
            s.Put(Ml + "Console", 8.6f, 33.4f, 0f);
            t.Put("OfficeChair", -4.8f, 36.2f, 80f);
            t.Put("OfficeChair", 6.6f, 44.6f, 160f);
            s.Put("OilDepot/Desk", 6.6f, 42.8f, 0f);
            s.Put(Tp + "WarnBoard", 9.8f, 46.4f, 180f);
            s.Crate(-6.6f, 45.8f);
            s.Crate(-6.4f, 33.4f);
            LabNotice(s, "Glass", new Vector3(2f, 0f, 45f), 4.5f, "ui.raid.lab_glass");
            s.Put(Ml + "BunkX", -4.6f, 53.8f, 30f); // внутри
            s.Put("Hospital/BodyBag", 0.4f, 54f, 120f);
            s.Put("Hospital/HBench", 4.8f, 55f);
            s.Put(Tp + "Nest_A", 9f, 53.6f);

            // Карантин: клетки у стены, посередине койки
            foreach (float x in new[] { 14.2f, 18.2f, 22.2f, 26.2f, 30.2f, 34f })
                s.Put(Ml + (x == 22.2f ? "CellB" : "CellA"), x, 50.4f);
            foreach (float x in new[] { 20.2f, 28.2f })
                s.Put("Hospital/InfP_B", x, 53.2f, 90f);
            s.Put(Ml + "Bunk", 15f, 54.4f);
            s.Put(Ml + "BunkX", 24.4f, 53.6f, 200f);
            s.Put(Ml + "Bunk", 32.6f, 54.4f);
            s.All("Hospital/Cot_B", 180f, (18.6f, 44f), (28.6f, 44.4f));
            s.All("Hospital/Cot_A", 180f, (21.4f, 44.2f), (31.4f, 44f));
            s.Put("Hospital/InfP_A", 25f, 43.6f, 90f);
            s.Put(Tp + "Shower", 34.4f, 33.6f, 0f);
            s.Put(Tp + "Shower", 32.6f, 33.6f, 0f);
            s.Put("Hospital/MedShelf_B", 34.6f, 41f, 270f);
            s.Put(Tp + "WarnBoard", 14.2f, 44.4f, 200f);
            s.Put(Ml + "Gurney", 17.6f, 35.6f, 20f);
            s.Crate(34.6f, 46.8f);
            s.Crate(13.6f, 33.6f);
            foreach (var (x, z) in new[] { (23.4f, 48.6f), (29.6f, 37.4f) })
                Oil(s.Root, Tp + "Nest_B", new Vector3(x, 0f, z), Quaternion.Euler(0f, x * 31f, 0f), Vector3.one);
            LabNotice(s, "Quarantine", new Vector3(15f, 0f, 40f), 4f, "ui.raid.lab_quarantine");

            // Зал отстойников: борта и глыбы — укрытие от плевков, бочки — против кладок
            LabBasin(r, 13f, 28f, 12f, 5f);
            LabBasin(r, 32f, 20f, 5f, 12f);
            LabBasin(r, 32f, 6.6f, 5f, 7f);
            LabBasin(r, 3.2f, 6f, 12f, 4f);
            s.Put(Tp + "ResBlock_A", 8.6f, 11f, 160f);
            s.Put(Tp + "ResBlock_B", 21f, 10.4f, 205f);
            s.Put(Tp + "ResBlock_A", 6.4f, 21.6f, 200f);
            s.Put(Tp + "ResBlock_B", 21.6f, 22.6f, 170f);
            s.Put(Tp + "ResPier", 0.5f, 22f);
            s.Put(Tp + "ResPier", 27.5f, 10f);
            s.All("OilDepot/Barrel_A", 180f, (0.6f, 16.6f), (27.4f, 16.6f), (17.8f, 5.6f));
            s.Put(Tp + "Sluice", 34.4f, 12.1f);
            s.Put(Tp + "Skip", -3.4f, 27.6f, 170f);
            s.Put(Tp + "Rings", 24.4f, 5f);
            s.Crate(-6.4f, 19.4f);
            s.Crate(34.6f, 29.6f);
            s.Crate(28.2f, 29.6f);
            s.Crate(12.6f, 1.8f);
            foreach (var (x, z, id) in new[] { (11f, 13.4f, "Nest_A"), (17.6f, 18.8f, "Nest_B"), (4.6f, 16.8f, "Nest_B"), (23.4f, 16.6f, "Nest_A"), (13f, 7.2f, "Nest_A"), (10f, 22.4f, "Nest_B") })
            {
                Oil(s.Root, Tp + id, new Vector3(x, 0f, z), Quaternion.Euler(0f, x * 31f + z * 17f, 0f), Vector3.one * 1.1f);
                b.Add(b.Over, x + 1.2f, z - 0.8f, 2f, 3);
            }
            for (int i = 0; i < 16; i++)
                b.Add(b.Under, b.R(-5f, 28f), b.R(6f, 24f), b.R(1.8f, 3.4f), i % 3 == 0 ? 11 : i % 2, 0.8f);

            Color yellow = new Color(1f, 0.74f, 0.20f, 0.8f);
            r.Number(-26f, 45f, yellow);
            b.Line(-28.4f, 50.2f, -23.6f, 50.2f, yellow, 1.5f);
            foreach (var (id, x, z) in new[] { ("f4_lift", -26f, 46f), ("f4_pump", -26f, 29.6f), ("f4_chem", -26f, 11f), ("f4_pipe", -11f, 32f), ("f4_glass", 2f, 40f), ("f4_quar", 23f, 40f), ("f4_tank", 14f, 11.6f) })
                r.Name(id, x, z);
        }
    }
}
