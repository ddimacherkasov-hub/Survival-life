using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Этаж −5 «Сектор 5. R-7», последний: пульты, лаборатория, кабинет Хейла, тихий коридор и круглый зал с колбами, где лежит
    /// Восьмой. До зала — никого. Сам зал — <c>ScienceHall.cs</c>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Science/Create Floor −5 (R-7, Восьмой)")]
        public static void CreateScienceFloor5()
        {
            SetupEight();
            CreateStorey(new LabStorey
            {
                Number = 5,
                Lift = new Vector3(-26f, 0f, 53.2f),
                Rooms = new[]
                {
                    ("F5_Lift", Rect.MinMaxRect(-36f, 40f, -16f, 56f)), ("F5_Desk", Rect.MinMaxRect(-36f, 18f, -16f, 40f)), ("F5_Lab", Rect.MinMaxRect(-36f, 0f, -2f, 18f)),
                    ("F5_Quiet", Rect.MinMaxRect(-16f, 18f, -2f, 38f)), ("F5_Hale", Rect.MinMaxRect(-16f, 38f, -2f, 56f)), ("F5_Hall", Rect.MinMaxRect(-2f, 0f, 36f, 56f)),
                },
                Walls = new[] { "Hospital/LabE_A", "Hospital/LabI_B", "Hospital/LabE_B", "Hospital/LabE_A", "Hospital/LabI_A" },
                Height = 3.4f, Thick = 0.7f,
                Air = new Color(0.40f, 0.43f, 0.50f), Ceiling = new Color(0.38f, 0.41f, 0.47f), Tint = new Color(0.72f, 0.77f, 0.84f), Lamp = new Color(0.84f, 0.93f, 1f) * 0.82f,
                Lamps = new[]
                {
                    (-32f, 56f), (-20f, 56f), (-31f, 40f), (-20.6f, 40f), (-32f, 18f), (-20f, 18f), (-15f, 18f), (-13.4f, 38f), (-4.6f, 38f), (-12f, 56f),
                },
                SideLamps = new[] { (-16f, 34f), (-16f, 23f), (-2f, 21f), (-2f, 34f), (-2f, 12f), (-2f, 3.4f), (-2f, 50f) },
                Zombies = new[] { "walker" },
                Furnish = FurnishFloor5,
                Boss = BuildFloorEight,
                Zones = new ZombieZoneSpawner.Zone[0], // тихо
                Loot = items => SaveLootTable("LT_LabFloor5", 3, 4, items, // последний запас перед Восьмым
                    ("ammo_rifle", 24, 40, 0.9f), ("ammo_rifle_ap", 18, 32, 0.8f), ("ammo_rifle_inc", 14, 24, 0.5f), ("ammo_shotgun", 10, 18, 0.45f), ("ammo_pistol_ap", 14, 24, 0.3f),
                    ("parts", 5, 9, 0.5f), ("bandage", 2, 4, 0.7f), ("medkit", 1, 2, 0.7f), ("serum", 1, 1, 0.2f), ("grenade", 1, 2, 0.5f), ("armor_plate", 1, 2, 0.45f)),
            });
        }

        private static BossBase BuildFloorEight(BossContext ctx)
        {
            BossBase boss = BuildBossEight(ctx, HallCentre + new Vector3(2.5f, 0f, 0f));
            boss.transform.rotation = Quaternion.Euler(0f, 270f, 0f); // лицом ко входу
            Raid.EightHall hall = Object.FindAnyObjectByType<EightHall>();
            hall.SetBossInEditor(boss);
            var so = new SerializedObject(boss);
            so.FindProperty("locationId").stringValue = LabId;
            so.FindProperty("wakeRadius").floatValue = 15f;
            so.FindProperty("lootTable").objectReferenceValue = SaveLootTable("LT_Boss_Eight", 6, 8, ctx.Items,
                ("assault_rifle_fragment", 1, 2, 0.9f), ("armor_plate", 2, 4, 0.9f), ("serum", 1, 2, 0.8f), ("medkit", 1, 2, 0.8f), ("parts", 12, 18, 1f), ("metal", 14, 22, 1f),
                ("ammo_rifle_ap", 26, 40, 0.9f), ("ammo_rifle_inc", 16, 26, 0.6f), ("grenade", 2, 3, 0.8f));
            so.ApplyModifiedPropertiesWithoutUndo();
            return boss;
        }

        private static void FurnishFloor5(LabRig r)
        {
            WorksSite s = r.Site;
            LabThings t = r.Things;
            DecalBrush b = r.Paint;
            const string lino = "Hospital/Lino.png", tile = "Hospital/HTile.png", slab = "OilDepot/Slab.png", concrete = "MeatPlant/Concrete.png";
            r.Floor("F5_Lift", concrete, slab);
            r.Floor("F5_Desk", lino, lino, new Color(0.62f, 0.68f, 0.74f));
            r.Floor("F5_Lab", tile, tile, new Color(0.78f, 0.80f, 0.86f));
            r.Floor("F5_Quiet", slab, concrete, new Color(0.60f, 0.64f, 0.72f));
            r.Floor("F5_Hale", lino, lino, new Color(0.74f, 0.62f, 0.54f));
            r.Floor("F5_Hall", concrete, slab, new Color(0.66f, 0.68f, 0.74f));

            r.Row(0f, -36f, -2f);
            r.Row(56f, -36f, -2f);
            r.Row(40f, -36f, -16f, -26f);
            r.Row(18f, -36f, -2f, -26f, -9f);
            r.Row(38f, -16f, -2f, -9f);
            r.Column(-36f, 0f, 56f);
            r.Column(-16f, 18f, 56f);
            r.Column(-2f, 0f, 56f, HallCentre.z);

            // Холл лифта
            s.Put(Ml + "Server", -17.8f, 54.6f);
            s.Put(Ml + "Server", -19.4f, 54.6f);
            s.Put(Ml + "PowerBoard", -31.4f, 54.8f);
            t.Put("PipeStand", -34.6f, 47f, 270f);
            t.Put("SmallFlasks", -17.4f, 47.6f, 90f);
            s.Put("Hospital/HBench", -33.6f, 41.4f, 0f);
            s.Crate(-34.4f, 54.4f);
            s.Crate(-17.6f, 41.8f);

            // Пульты: стена экранов и три ряда столов, стулья отодвинуты
            Material live = GetOrCreateUnlitMaterial("LabScreen", new Color(0.45f, 0.86f, 0.84f) * 0.85f), alarm = GetOrCreateUnlitMaterial("LabScreenAlarm", new Color(1f, 0.26f, 0.18f) * 0.9f),
                line = GetOrCreateUnlitMaterial("LabScreenLine", new Color(0.10f, 0.26f, 0.28f)), dead = GetOrCreateMaterial("LabScreenDead", new Color(0.10f, 0.12f, 0.13f)), pale = GetOrCreateUnlitMaterial("LabScreenText", new Color(1f, 0.86f, 0.80f));
            t.Put("BigScreen", -31f, 39.35f);
            MilBulb(s.Root, new Vector3(-31f, 1.84f, 39.17f), new Vector3(4.7f, 2.2f, 0.02f), alarm);
            for (int i = 0; i < 8; i++) // «8»: пульс Восьмого, ровная линия с зубцами
            {
                float x = -33f + i * 0.57f, high = new[] { 0.06f, 0.06f, 0.5f, 1.1f, 0.3f, 0.06f, 0.7f, 0.06f }[i];
                MilBulb(s.Root, new Vector3(x, 1.7f + (i % 2 == 0 ? 0.1f : -0.1f) * high, 39.15f), new Vector3(0.09f, high, 0.02f), pale);
                MilBulb(s.Root, new Vector3(x + 0.28f, 1.7f, 39.15f), new Vector3(0.5f, 0.07f, 0.02f), pale);
            }
            s.Lit(new Vector3(-31f, 1.9f, 38.2f), 7f, new Color(1f, 0.26f, 0.18f) * 0.8f, 9, false);
            t.Put("MonitorWall", -20.4f, 39.1f);
            for (int i = 0; i < 8; i++)
            {
                var centre = new Vector3(-20.4f - 2.295f + i % 4 * 1.53f, 1.46f + i / 4 * 1.04f, 38.88f);
                MilBulb(s.Root, centre, new Vector3(1.27f, 0.8f, 0.02f), i == 2 || i == 5 ? dead : i == 4 ? alarm : live);
                if (i != 2 && i != 5 && i != 4)
                    foreach (float up in new[] { -0.2f, 0f, 0.2f })
                        MilBulb(s.Root, centre + new Vector3(-0.1f + up * 0.6f, up, -0.015f), new Vector3(0.8f - Mathf.Abs(up), 0.05f, 0.01f), line);
            }
            foreach (float z in new[] { 33.4f, 28f })
                foreach (float x in new[] { -31.4f, -21f })
                {
                    t.Put("ControlDesk", x, z);
                    foreach (float side in new[] { -0.82f, 0.82f })
                        MilBulb(s.Root, new Vector3(x + side, 1.45f, z + 0.125f), new Vector3(1.1f, 0.68f, 0.02f), (int)(x + z + side) % 3 == 0 ? dead : live);
                }
            t.Put("OfficeChair", -31.8f, 31.4f, 200f);
            t.Put("OfficeChair", -20.2f, 31.2f, 150f);
            t.Put("OfficeChair", -29.4f, 25.6f, 250f);
            t.Put("OfficeChair", -21.6f, 26f, 185f);
            s.Put(Ml + "Server", -17.7f, 24f, 270f);
            s.Put(Ml + "Server", -17.7f, 22.4f, 270f);
            s.Put("Hospital/MedShelf_A", -34.6f, 22f, 90f);
            s.Crate(-34.4f, 19.8f);
            s.Crate(-17.6f, 19.8f);
            LabNotice(s, "Desks", new Vector3(-30f, 0f, 36.6f), 4.5f, "ui.raid.lab_pulse");

            // Лаборатория R-7: рабочие столы, малые колбы, две большие разбиты давно
            foreach (float x in new[] { -32.6f, -20.4f })
                t.Put("FlaskDead", x, 15.4f);
            t.Put("PipeStand", -30f, 16.9f);
            t.Put("PipeStand", -17.8f, 16.9f);
            s.Put("Hospital/Island", -29f, 9.4f);
            s.Put("Hospital/Island", -19f, 9.4f);
            t.Put("SmallFlasks", -24f, 9.4f);
            t.Put("SmallFlasks", -12f, 9.6f);
            s.Put("Hospital/LabBench_A", -31f, 1.4f, 0f);
            s.Put("Hospital/LabBench_B", -24f, 1.4f, 0f);
            s.Put("Hospital/LabBench_C", -13f, 1.4f, 0f);
            s.Put("Hospital/Hood", -13f, 16.6f);
            s.Put("Hospital/Drawers", -6.4f, 3.6f, 270f, 0.5f);
            t.Put("Fridge", -3.1f, 9.6f, 90f);
            t.Put("Fridge", -3.1f, 11f, 90f);
            s.Put(Ml + "Gurney", -7.4f, 9.4f, 100f);
            s.Put("Hospital/OpLamp", -34f, 9f);
            t.Put("OfficeChair", -26.6f, 7f, 160f);
            t.Put("OfficeChair", -16.4f, 6.6f, 220f);
            s.Crate(-34.4f, 1.8f);
            s.Crate(-4f, 16f);
            s.Crate(-18.4f, 1.8f);
            LabNotice(s, "Flasks", new Vector3(-22f, 0f, 13f), 5f, "ui.raid.lab_serum");
            foreach (var (x, z) in new[] { (-32f, 13.4f), (-20f, 13.6f), (-24.6f, 7.6f) })
                b.Add(b.Under, x, z, b.R(2.2f, 3f), 2, 0.9f);

            // Кабинет Хейла: стол, диван, на стене семь перечёркнутых номеров
            t.Put("Rug", -9f, 47.6f);
            s.Put("OilDepot/Desk", -9f, 50.4f);
            t.Put("OfficeChair", -9f, 52f, 180f);
            s.Put("Rooms/furn_shelves", -13.4f, 54.9f);
            t.Put("Sofa", -14.6f, 46f, 270f);
            t.Put("Armchair", -4.4f, 44.6f, 60f);
            s.Put(Ml + "PowerBoard", -3.1f, 52.6f, 270f);
            t.Put("Drawing_Family", -7.6f, 55.6f, 0f, 1.5f).transform.Rotate(0f, 0f, -3f, Space.Self);
            t.Put("Numbers", -4.6f, 55.62f, 0f, 1.55f);
            s.Crate(-14.4f, 40f);
            s.Crate(-3.6f, 40f);
            LabNotice(s, "Hale", new Vector3(-8f, 0f, 47f), 4.5f, "ui.raid.lab_hale");

            // Коридор перед залом: пусто, только каталки и след
            s.Put(Ml + "Gurney", -14f, 33.6f, 95f);
            s.Put("Hospital/BodyBag", -13.4f, 21.6f, 20f);
            s.Put(Ml + "Rubble", -13.6f, 28.4f, 80f);
            t.Put("PipeStand", -11.6f, 37.1f);
            s.Crate(-3.6f, 36.4f);
            s.Crate(-3.6f, 19.8f);
            for (float x = -12f; x < 0f; x += 2.2f) // что-то тяжёлое тащили в зал
                b.Add(b.Under, x, HallCentre.z + b.R(-0.4f, 0.4f), 2.6f, 2, 0.95f);
            LabNotice(s, "Quiet", new Vector3(-8f, 0f, 27f), 4f, "ui.raid.lab_quiet");

            BuildEightHall(r);
            for (int i = 0; i < 14; i++)
            {
                Vector3 at = HallAt(b.R(0f, 360f), b.R(6f, 14.5f));
                b.Add(b.Under, at.x, at.z, b.R(2f, 3.4f), b.Pick(3), 0.75f);
            }

            Color red = new Color(0.92f, 0.22f, 0.16f, 0.85f);
            r.Number(-26f, 45f, red);
            b.Line(-28.4f, 50.2f, -23.6f, 50.2f, red, 1.5f);
            foreach (var (id, x, z) in new[] { ("f5_lift", -26f, 46f), ("f5_desk", -26f, 29f), ("f5_lab", -20f, 8f), ("f5_hale", -9f, 47f), ("f5_quiet", -9f, 28f), ("f5_hall", 17f, 27f) })
                r.Name(id, x, z);
        }
    }
}
