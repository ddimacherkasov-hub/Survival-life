using System.Collections.Generic;
using SurvivalLife.Enemies;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Этаж −3 «Сектор 3. Лазарет»: сюда свозили тех, кого не успели отправить наверх. Длинный коридор, три палаты с проходами
    /// между ними (по ним убегает Крикун), пост наблюдения, архив, аптека, операционная и заваренная дверь, из щели которой тянутся руки.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Science/Create Floor −3 (лазарет, Крикун)")]
        public static void CreateScienceFloor3() => CreateStorey(new LabStorey
        {
            Number = 3,
            Lift = new Vector3(0f, 0f, 53.2f),
            Rooms = new[]
            {
                ("F3_Lift", Rect.MinMaxRect(-10f, 30f, 10f, 56f)), ("F3_Post", Rect.MinMaxRect(-36f, 42f, -10f, 56f)), ("F3_Archive", Rect.MinMaxRect(-36f, 30f, -10f, 42f)),
                ("F3_Op", Rect.MinMaxRect(10f, 42f, 36f, 56f)), ("F3_Pharm", Rect.MinMaxRect(10f, 30f, 36f, 42f)), ("F3_Hall", Rect.MinMaxRect(-36f, 24f, 36f, 30f)),
                ("F3_WardA", Rect.MinMaxRect(-36f, 0f, -12f, 24f)), ("F3_WardB", Rect.MinMaxRect(-12f, 0f, 12f, 24f)), ("F3_WardC", Rect.MinMaxRect(12f, 0f, 36f, 24f)),
            },
            Walls = new[] { "Hospital/LabI_A", "Hospital/MorgI_B", "Hospital/LabI_B", "Hospital/LabI_A" },
            Height = 3.5f, Thick = 0.7f,
            Air = new Color(0.46f, 0.51f, 0.51f), Ceiling = new Color(0.44f, 0.50f, 0.50f), Tint = new Color(0.80f, 0.86f, 0.85f), Lamp = new Color(0.84f, 1f, 0.95f) * 0.88f,
            Lamps = new[]
            {
                (-32.6f, 56f), (-13.4f, 56f), (-6.6f, 56f), (6.6f, 56f), (14f, 56f), (24f, 56f), (33f, 56f), (-32f, 42f), (-15f, 42f), (15f, 42f), (32f, 42f),
                (-31f, 30f), (-11f, 30f), (11f, 30f), (31f, 30f), (-24f, 24f), (0f, 24f), (24f, 24f),
            },
            SideLamps = new[] { (-10f, 36f), (10f, 37f), (-12f, 4f), (-12f, 18f), (12f, 4f), (12f, 18f), (36f, 5f), (36f, 18f), (36f, 48f), (36f, 35f) },
            RedLamps = new[] { (34.6f, 30f) },
            Furnish = FurnishFloor3,
            Boss = ctx =>
            {
                var flee = new List<Vector3>();
                foreach (var (x, z) in new[] { (-31f, 12f), (-19f, 12f), (-7f, 12f), (7f, 12f), (19f, 12f), (31f, 12f), (-32f, 27f), (-12f, 27f), (12f, 27f), (30f, 27f), (-23f, 36f), (23f, 34.6f), (-23f, 48f), (23f, 48f) })
                    flee.Add(new Vector3(x, 0f, z));
                BossBase boss = GuardFloor(MakeBossScreamer(ctx, LabBossData(GetOrCreateBossScreamerData(), "LabScreamer", "Крикун «Карьера-4»"), LabBossLoot("LabScreamer", ctx), Raid.LabFloors.BossId(3), new Vector3(0f, 0f, 8f), null, flee), 14f, 0f);
                var so = new SerializedObject(boss);
                so.FindProperty("screamNoiseRadius").floatValue = 30f; // этаж меньше больницы: пусть не сбегаются все сразу
                so.FindProperty("maxMinionsAlive").intValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
                return boss;
            },
            Zones = new[]
            {
                CityZone("F3Post", -34f, 44f, -14f, 53f, 2, 1, 2, "walker"), CityZone("F3Archive", -34f, 32f, -13f, 40f, 2, 1, 1, "walker"), CityZone("F3Op", 14f, 44f, 34f, 54f, 3, 1, 2, "walker"),
                CityZone("F3HallWest", -34f, 25.4f, -16f, 28.6f, 2, 1, 1, "walker"), CityZone("F3HallEast", 16f, 25.4f, 32f, 28.6f, 2, 1, 2, "walker", "runner"),
                CityZone("F3WardA", -34f, 6f, -15f, 18f, 3, 1, 2, "walker", "runner"), CityZone("F3WardC", 15f, 6f, 34f, 18f, 3, 1, 2, "walker"),
            },
            Loot = items => SaveLootTable("LT_LabFloor3", 2, 3, items, // лазарет: лечение и винтовочные патроны под голову Крикуна
                ("ammo_rifle", 22, 36, 0.95f), ("ammo_rifle_ap", 14, 26, 0.7f), ("ammo_shotgun", 8, 14, 0.4f), ("ammo_pistol_ap", 12, 20, 0.25f),
                ("metal", 3, 6, 0.4f), ("parts", 3, 7, 0.6f), ("cloth", 4, 8, 0.75f), ("water", 1, 3, 0.3f),
                ("bandage", 2, 4, 0.8f), ("medkit", 1, 2, 0.6f), ("grenade", 1, 2, 0.35f), ("serum", 1, 1, 0.14f), ("armor_plate", 1, 1, 0.28f)),
        });

        private static void FurnishFloor3(LabRig r)
        {
            WorksSite s = r.Site;
            LabThings t = r.Things;
            DecalBrush b = r.Paint;
            const string lino = "Hospital/Lino.png", tile = "Hospital/HTile.png", old = "Treatment/PTile.png";
            r.Floor("F3_Lift", "MeatPlant/Concrete.png", "OilDepot/Slab.png");
            r.Floor("F3_Post", lino, lino, new Color(0.62f, 0.68f, 0.74f));
            r.Floor("F3_Archive", "MeatPlant/Parquet.png", "MeatPlant/Parquet.png", new Color(0.74f, 0.72f, 0.68f));
            r.Floor("F3_Op", tile, old);
            r.Floor("F3_Pharm", tile, tile, new Color(0.88f, 0.90f, 0.84f));
            r.Floor("F3_Hall", lino, lino);
            r.Floor("F3_WardA", lino, lino);
            r.Floor("F3_WardB", tile, tile);
            r.Floor("F3_WardC", old, tile, new Color(0.78f, 0.82f, 0.78f));

            r.Row(0f, -36f, 36f);
            r.Row(56f, -36f, 36f);
            r.Row(42f, -36f, -10f, -23f);
            r.Row(42f, 10f, 36f, 23f);
            r.Row(30f, -36f, 36f, -23f, 0f, 23f);
            r.Row(24f, -36f, 36f, -30f, -18f, -6f, 6f, 18f, 30f);
            r.Column(-36f, 0f, 56f);
            r.Column(36f, 0f, 56f);
            r.Column(-10f, 30f, 56f, 47f);
            r.Column(10f, 30f, 56f, 47f);
            r.Column(-12f, 0f, 24f, 9f);
            r.Column(12f, 0f, 24f, 9f);

            // Холл лифта: каталки так и стоят в очереди на подъём
            s.Put(Ml + "Gurney", -4.6f, 41f, 90f);
            s.Put(Ml + "Gurney", -4.4f, 38.2f, 84f);
            s.Put(Ml + "Gurney", 4.6f, 40.2f, 96f);
            s.Put("Hospital/BodyBag", 4.4f, 37f, 172f);
            s.Put("Hospital/BodyBag", 5.8f, 36.8f, 188f);
            s.Put("Hospital/Chairs", -6.6f, 32.4f, 180f);
            s.Put("Hospital/MedShelf_C", 6.8f, 55f);
            s.Put("Hospital/Oxygen", -8.8f, 43f);
            s.Put("Hospital/Oxygen", -8.8f, 42.2f);
            s.Crate(-8.6f, 54.4f);
            s.Crate(8.6f, 33f);

            // Пост наблюдения: стена экранов, половина ещё работает
            Color teal = new Color(0.45f, 0.86f, 0.84f), grey = new Color(0.52f, 0.60f, 0.60f), red = new Color(1f, 0.26f, 0.18f);
            Material live = GetOrCreateUnlitMaterial("LabScreen", teal * 0.85f), snow = GetOrCreateUnlitMaterial("LabScreenSnow", grey), dead = GetOrCreateMaterial("LabScreenDead", new Color(0.10f, 0.12f, 0.13f));
            Material line = GetOrCreateUnlitMaterial("LabScreenLine", new Color(0.10f, 0.26f, 0.28f)), alarm = GetOrCreateUnlitMaterial("LabScreenAlarm", red * 0.9f);
            const float wall = 54.9f;
            foreach (float at in new[] { -26.4f, -19.8f })
            {
                t.Put("MonitorWall", at, wall);
                for (int i = 0; i < 8; i++)
                {
                    int kind = (i * 5 + (at < -23f ? 0 : 3)) % 8; // 0–2 коридоры, 3–4 рябь, 5 тревога, 6–7 погасли
                    var centre = new Vector3(at - 2.295f + i % 4 * 1.53f, 1.46f + i / 4 * 1.04f, wall - 0.215f);
                    MilBulb(s.Root, centre, new Vector3(1.27f, 0.8f, 0.02f), kind < 3 ? live : kind < 5 ? snow : kind == 5 ? alarm : dead);
                    if (kind < 3) // на экране пустой коридор: пол, стены, дверь вдали
                    {
                        MilBulb(s.Root, centre + new Vector3(0f, -0.02f, -0.015f), new Vector3(0.26f, 0.32f, 0.01f), line);
                        foreach (float side in new[] { -1f, 1f })
                            foreach (float up in new[] { -1f, 1f })
                                MilBulb(s.Root, centre + new Vector3(side * 0.37f, up * 0.26f, -0.015f), new Vector3(0.54f, 0.025f, 0.01f), line).transform.localRotation = Quaternion.Euler(0f, 0f, side * up * 28f);
                    }
                    else if (kind < 5)
                        foreach (float up in new[] { -0.22f, 0.04f, 0.17f })
                            MilBulb(s.Root, centre + new Vector3(0f, up, -0.015f), new Vector3(1.27f, 0.035f, 0.01f), line);
                }
                s.Lit(new Vector3(at, 1.9f, wall - 1.1f), 6f, teal * 0.75f, 9, false);
                t.Put("OfficeChair", at - 1.2f, 52.8f, 200f);
                t.Put("OfficeChair", at + 1.4f, 52.4f, 130f);
            }
            s.Put(Ml + "Console", -34.6f, 49f, 90f);
            s.Put(Ml + "Server", -34.8f, 45f, 90f);
            s.Put("OilDepot/Desk", -29f, 46.6f);
            s.Put("OilDepot/Desk", -17.6f, 46.2f, 180f);
            t.Put("OfficeChair", -28.8f, 48.4f, 15f);
            t.Put("OfficeChair", -16.6f, 47.8f, 330f);
            s.Put("Hospital/HBench", -13.6f, 43.4f, 0f);
            s.Crate(-34.4f, 54.4f);
            s.Crate(-11.6f, 54.4f);
            LabNotice(s, "Screens", new Vector3(-23f, 0f, 51f), 5f, "ui.raid.lab_screens");

            // Архив: ряды шкафов, бумаги на полу
            foreach (float x in new[] { -33.4f, -29.4f, -16.4f, -12.6f })
                s.Put("OilDepot/Cabinet", x, 40.9f);
            foreach (float x in new[] { -32.6f, -28.6f })
                s.Put("JunkOffice/Shelves", x, 36.4f, 180f);
            s.Put("JunkOffice/Shelves", -16f, 36.4f, 180f);
            s.Put("OilDepot/Cabinet", -11.2f, 34.2f, 270f);
            s.Put("OilDepot/Desk", -17.4f, 33.4f, 160f);
            t.Put("OfficeChair", -17.2f, 34.9f, 10f);
            s.Crate(-34.6f, 38.6f);
            s.Crate(-11.4f, 38.6f);
            foreach (var (x, z) in new[] { (-25.6f, 38.6f), (-22f, 35f), (-19f, 38.4f), (-24.6f, 33f), (-20f, 32.4f), (-30f, 34f), (-18f, 34f) })
                b.Add(b.Over, x, z, b.R(1.5f, 2.2f), 4);

            // Аптека: длинная стойка, за ней полки
            s.All("Hospital/PharmShelf_A", 180f, (12.4f, 40.9f), (17.4f, 40.9f), (29f, 40.9f), (34.2f, 40.9f));
            s.All("Hospital/PharmShelf_B", 180f, (18.8f, 36.6f), (31.4f, 40.9f));
            s.Put("Hospital/MedShelf_A", 34.8f, 36.4f, 270f);
            s.Put("Hospital/MedShelf_B", 34.8f, 34f, 270f);
            s.Put("Hospital/RecDesk", 29.4f, 34.6f);
            s.Put("Hospital/PharmShelf_A", 15f, 36.6f);
            s.Crate(34.4f, 31.4f);
            s.Crate(11.6f, 34f);
            b.Add(b.Over, 21.4f, 34.4f, 1.9f, 7);
            b.Add(b.Over, 26f, 36.6f, 1.6f, 7);

            // Операционная: два стола под лампами
            foreach (float x in new[] { 17.6f, 28.4f })
            {
                s.Put("Hospital/OpTable", x, 49.4f, x < 20f ? 180f : 160f);
                Oil(s.Root, "Hospital/OpLamp", new Vector3(x + 0.1f, 0f, 50.7f), Vector3.back);
                s.Lit(new Vector3(x + 0.1f, 2.6f, 49.4f), 5.5f, new Color(1f, 0.97f, 0.86f) * 0.8f, 9, x > 20f);
                b.Add(b.Under, x - 0.8f, 48f, 2.2f, 2, 0.7f);
            }
            s.Put("Hospital/Autopsy", 33.6f, 45.6f, 200f);
            s.Put("Hospital/LabBench_A", 18f, 54.8f);
            s.Put("Hospital/LabBench_C", 28f, 54.8f);
            s.Put("Hospital/Hood", 22.8f, 54.8f);
            s.Put("Hospital/MedShelf_C", 34.6f, 51.4f, 270f);
            s.All("Hospital/Oxygen", 180f, (15.4f, 50.2f), (30.8f, 50.4f), (31.4f, 49.8f));
            s.Put(Ml + "Gurney", 13.6f, 43.6f, 175f);
            s.Put("Hospital/BodyBag", 29f, 44.4f, 95f);
            s.Crate(34.6f, 54.4f);
            s.Crate(11.6f, 54.4f);

            // Коридор: в конце дверь, которую заварили снаружи
            s.Put(Ml + "Gurney", -26.8f, 29f, 178f);
            s.Put(Ml + "Gurney", 10.4f, 25.2f, 184f);
            s.Put("Hospital/Chairs", -14.6f, 29.2f);
            s.Put(Ml + "FootLocker", 14.8f, 29.2f);
            s.Put("Hospital/HBench", -0.6f, 24.9f, 0f);
            t.Put("WarpDoor", 35.3f, 27f, 90f);
            s.Crate(-34.8f, 25.4f);
            for (int i = 0; i < 6; i++)
                b.Add(b.Under, 33.2f - i * 0.9f, 27f + b.R(-1f, 1f), b.R(1.2f, 2f), i % 2, 0.8f);
            LabNotice(s, "WarpDoor", new Vector3(32f, 0f, 27f), 4.5f, "ui.raid.lab_warp_door");

            // Палата А: койки в ряд, между ними ширмы
            Beds(-36f, new[] { 1.8f, 9.9f, 12.2f, 14.5f, 22f }, new[] { 2.4f, 5.4f, 9f, 12f, 15.6f, 18.6f });
            foreach (float x in new[] { -28.8f, -22.2f })
                s.Put("Hospital/InfP_A", x, 6f, 90f);
            s.Put("Hospital/InfP_B", -25.8f, 14.4f, 90f);
            s.Put("Hospital/Bed_B", -29.4f, 14.6f, 195f);
            s.Put("Hospital/Oxygen", -29.8f, 16f);
            s.Put("Hospital/MedShelf_A", -13.1f, 19.4f, 270f);
            s.Put("Hospital/MedShelf_B", -13.1f, 4f, 270f);
            s.Put(Ml + "Gurney", -21.4f, 13.6f, 150f);
            s.Crate(-34.4f, 9.6f);
            s.Crate(-13.6f, 14.6f);

            // Палата Б, реанимация: здесь держится Крикун. Койки сдвинуты, посередине пусто
            Beds(-12f, new[] { 1.8f, 11f, 13f, 22f }, new[] { 2.4f, 5.6f, 17.4f, 20f });
            s.All("Hospital/Oxygen", 180f, (-10.8f, 19.2f), (0f, 22.8f), (10.8f, 19.2f), (-8f, 5f), (6.7f, 5f));
            s.Put("Hospital/InfP_B", -4f, 5.2f, 90f);
            s.Put("Hospital/InfP_A", 3.8f, 5.2f, 90f);
            s.Put("Hospital/Bed_B", -4.8f, 16f, 40f);
            s.Put("Hospital/Bed_A", 5f, 14.8f, 205f);
            s.Put("Hospital/MedShelf_C", 10.8f, 4.4f, 270f);
            s.Put(Ml + "Console", 10.7f, 14.4f, 270f);
            s.Crate(-10.6f, 14.6f);
            LabNotice(s, "Beds", new Vector3(-24f, 0f, 12f), 5f, "ui.raid.lab_beds");

            // Палата В, изолятор: мешки рядами, три вскрыты изнутри
            for (int i = 0; i < 7; i++)
                for (int k = 0; k < 2; k++)
                    if (!(k == 0 && (i == 2 || i == 5)))
                        s.Put("Hospital/BodyBag", 18f + i * 1.45f + b.R(-0.1f, 0.1f), 4.6f + k * 2.7f, b.R(-7f, 7f) + 180f);
            foreach (var (x, z) in new[] { (20.9f, 4.6f), (25.25f, 4.6f) }) // тут лежали
                b.Add(b.Under, x, z, 1.9f, 2, 0.9f, 90f);
            s.All("Hospital/Cot_B", 180f, (22.6f, 22.2f), (25.2f, 22.2f), (13.8f, 22.2f), (34.6f, 22f));
            s.All("Hospital/Cot_A", 180f, (23.9f, 22.2f), (26.5f, 22.2f));
            s.Put("Hospital/InfP_B", 29.4f, 5f, 90f);
            s.Put("Hospital/Autopsy", 31.8f, 5.4f, 180f);
            s.Put("Hospital/InfP_A", 24f, 14.6f, 90f);
            s.Put(Ml + "Gurney", 19.4f, 14f, 30f);
            s.Put("Hospital/Drawers", 33.4f, 11.4f, 270f);
            s.Crate(34.6f, 1.6f);
            s.Crate(13.6f, 14.6f);
            LabNotice(s, "Bags", new Vector3(22f, 0f, 9.6f), 4.5f, "ui.raid.lab_bags");

            Color yellow = new Color(1f, 0.74f, 0.20f, 0.8f);
            r.Number(0f, 45.4f, yellow);
            b.Line(-2.4f, 50.2f, 2.4f, 50.2f, yellow, 1.5f);
            foreach (float z in new[] { 25.1f, 28.9f }) // направляющие по коридору
                b.Line(-33f, z, 31f, z, new Color(0.30f, 0.66f, 0.62f, 0.75f), 1.1f);
            foreach (var (id, x, z) in new[] { ("f3_lift", 0f, 44f), ("f3_post", -23f, 49f), ("f3_archive", -23f, 34.4f), ("f3_op", 23f, 47f), ("f3_pharm", 23f, 35.4f), ("f3_ward_a", -24f, 11f), ("f3_ward_b", 0f, 10f), ("f3_ward_c", 21f, 10f) })
                r.Name(id, x, z);

            // Койки у северной и южной стен палаты, x от её западного края
            void Beds(float west, float[] north, float[] south)
            {
                int k = 0;
                foreach (float x in north)
                    s.Put(++k % 3 == 0 ? "Hospital/Bed_B" : "Hospital/Bed_A", west + x, 22.4f, 90f);
                foreach (float x in south)
                    s.Put(++k % 3 == 0 ? "Hospital/Bed_B" : "Hospital/Bed_A", west + x, 5.4f, 270f);
            }
        }
    }
}
