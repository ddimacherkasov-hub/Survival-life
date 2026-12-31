using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Подземные этажи «Карьера-4»: у каждого своя сцена <c>Raid_ScienceFloorN</c>, 72 × 56 м, свой босс и своя обстановка
    /// (ScienceFloor1.cs, ScienceFloor2.cs…). Здесь общее: стены, полы, лампы, кабина лифта, свет подземелья и уменьшенные боссы.
    /// Локация у всех одна — science_complex. Меню: Survival Life → Science → Create Floor …
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float FloorHalf = 36f, FloorDeep = 56f;
        private static readonly Rect FloorArea = Rect.MinMaxRect(-FloorHalf, 0f, FloorHalf, FloorDeep), FloorWide = Rect.MinMaxRect(-FloorHalf - 3f, -3f, FloorHalf + 3f, FloorDeep + 3f);

        /// <summary>Из чего собирают один этаж.</summary>
        private sealed class LabStorey
        {
            public int Number;
            public Vector3 Lift;                                  // середина кабины, вход с юга
            public (string name, Rect area)[] Rooms;
            public string[] Walls;
            public float Section = 4f, Height = 3.6f, Thick = 0.7f;
            public Color Air, Ceiling, Tint;                      // рассеянный свет, ровный свет с потолка, оттенок пола
            public Color Lamp;
            public (float x, float wall)[] Lamps;                 // над чем висит: x и z северной стены комнаты
            public (float wall, float z)[] SideLamps;             // то же на восточных стенах: коридор
            public (float x, float wall)[] RedLamps = new (float, float)[0]; // аварийные: красные, моргают
            public string[] Zombies = { "walker", "runner" };
            public System.Action<LabRig> Furnish;
            public System.Func<BossContext, BossBase> Boss;
            public ZombieZoneSpawner.Zone[] Zones;
            public System.Func<ItemDatabase, LootTable> Loot;

            public string Scene => LabFloors.Scene(Number);
            public Rect[] Areas => Rooms.Select(r => r.area).ToArray();
        }

        /// <summary>Инструменты, которыми обставляют этаж.</summary>
        private sealed class LabRig
        {
            public LabStorey Plan;
            public WorksSite Site;
            public LabThings Things;
            public DecalBrush Paint;
            private int walls;

            private string Splat => LabFloorsFolder + "Floor" + Plan.Number + "Splat.png";

            /// <summary>Пол комнаты из двух картинок.</summary>
            public void Floor(string room, string first, string second, Color? tint = null)
            {
                Material material = SplatFloor(Splat, FloorWide, "M_F" + Plan.Number + "_" + room + ".mat", first, second, false);
                material.SetColor("_Tint", tint ?? Plan.Tint);
                MeatFloor(Site.Root, "Floor_" + room, Plan.Rooms.First(r => r.name == room).area, 0.01f, material);
            }

            public void PaintFloors() => PaintSplat(Site, Splat, FloorWide, 512, 512, Plan.Areas, new List<Rect> { FloorWide }, new Rect[0], null);

            /// <summary>Стена вдоль x с дверями по 4 м.</summary>
            public void Row(float z, float from, float to, params float[] doors) => Wall(true, z, from, to, doors);
            /// <summary>Стена вдоль z.</summary>
            public void Column(float x, float from, float to, params float[] doors) => Wall(false, x, from, to, doors);

            private void Wall(bool alongX, float line, float from, float to, float[] doors)
            {
                Site.Wall("Deep" + (alongX ? "X" : "Z") + (++walls), alongX, line, from, to, doors.Select(d => (d, 4f)).ToArray(), Plan.Walls, Plan.Section, Plan.Height, Plan.Thick, Ml + "BkPost");
                foreach (float d in doors)
                    Site.Door(Ml + "BkDoor", alongX ? new Vector3(d, 0f, line) : new Vector3(line, 0f, d), 4f, alongX ? Vector3.back : Vector3.left);
            }

            /// <summary>Номер этажа краской: чёрточка и цифра высотой 3 м.</summary>
            public void Number(float x, float z, Color color)
            {
                void Bar(float x0, float z0, float x1, float z1) => Paint.Line(x + x0, z + z0, x + x1, z + z1, color, 1.9f);
                Bar(-1.9f, 0f, -0.7f, 0f);
                foreach (char part in new[] { "", "bc", "abged", "abgcd", "fgbc", "afgcd" }[Plan.Number])
                    switch (part)
                    {
                        case 'a': Bar(0f, 1.5f, 1.5f, 1.5f); break;
                        case 'b': Bar(1.5f, 0f, 1.5f, 1.5f); break;
                        case 'c': Bar(1.5f, -1.5f, 1.5f, 0f); break;
                        case 'd': Bar(0f, -1.5f, 1.5f, -1.5f); break;
                        case 'e': Bar(0f, -1.5f, 0f, 0f); break;
                        case 'f': Bar(0f, 0f, 0f, 1.5f); break;
                        case 'g': Bar(0f, 0f, 1.5f, 0f); break;
                    }
            }

            /// <summary>Твёрдое, обо что босс разбивает лоб (<see cref="StunPillar"/>).</summary>
            public void Pillar(string id, float x, float z)
            {
                int before = Site.Solids.childCount;
                Site.Put(id, x, z);
                for (int i = before; i < Site.Solids.childCount; i++)
                    Site.Solids.GetChild(i).gameObject.AddComponent<StunPillar>();
            }

            /// <summary>Подпись на карте, ключ ui.map.zone.…</summary>
            public void Name(string id, float x, float z)
            {
                Transform mark = new GameObject(id).transform;
                mark.SetParent(Site.Environment, false);
                mark.position = new Vector3(x, 0f, z);
            }
        }

        private static void CreateStorey(LabStorey f)
        {
            BuildRaidScene(new RaidLayout
            {
                ScenePath = "Assets/_Project/Scenes/" + f.Scene + ".unity",
                Title = f.Scene,
                LocationId = LabId,
                OutOfGame = true, // до шага 7, вместе с периметром
                BuildEnvironment = ctx => BuildStorey(f, ctx),
                CrateLoot = f.Loot,
                PlayerStart = f.Lift + new Vector3(0f, 0f, -4.4f),
                ExtractionPosition = f.Lift + new Vector3(0f, 0f, -0.6f),
                RaiderAmbush = false,
                RescueChance = 0f,
                SpawnPoints = new Vector3[0],
                ZombieIds = f.Zombies,
                Zones = f.Zones,
                BuildBoss = ctx => FinishStorey(f, ctx),
                NavMeshCenter = new Vector3(0f, 0f, FloorDeep * 0.5f),
                NavMeshSize = new Vector3(FloorHalf * 2f + 6f, 10f, FloorDeep + 6f),
                MapArea = new Bounds(new Vector3(0f, 0f, FloorDeep * 0.5f), new Vector3(FloorHalf * 2f + 4f, 10f, FloorDeep + 4f)),
            });
        }

        private static BossBase FinishStorey(LabStorey f, BossContext ctx)
        {
            BossBase boss = f.Boss(ctx);
            ExtractionZone lift = Object.FindAnyObjectByType<ExtractionZone>();
            lift.SetupLiftInEditor(1.9f, 1.6f, "ui.raid.lift_wait");
            var ring = lift.transform.Find("Ring");
            ring.localScale = new Vector3(3.8f, 0.02f, 3.8f);
            new GameObject("LabFloor").AddComponent<LabFloor>().SetupInEditor(f.Number, boss, lift);
            return boss;
        }

        private static void BuildStorey(LabStorey f, EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            foreach (string group in new[] { "Walls", "Crates", "Puddles", "LabModels", "LabSolids", "LabAir", "LabLamps" })
                JunkDistrict(environment, group);
            var s = new WorksSite
            {
                Title = "Карьер-4", HalfWidth = 200f, Closed = f.Areas,
                Environment = environment, Root = environment.Find("LabModels"), Solids = environment.Find("LabSolids"), Ctx = ctx,
                Effects = environment.Find("LabAir").gameObject.AddComponent<PlaceEffects>(), Night = environment.Find("LabAir").gameObject.AddComponent<NightLamps>(),
                Grey = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)),
            };
            s.Rooms.AddRange(f.Areas);
            GroundPiece(environment, "Ground", FloorWide.xMin, FloorWide.xMax, FloorWide.yMin, FloorWide.yMax, GetOrCreateMaterial("Plant_Ground", new Color(0.40f, 0.42f, 0.40f)));
            HideJunkBox(JunkChild(environment, "Ground"));
            var rig = new LabRig { Plan = f, Site = s, Things = new LabThings(s), Paint = new DecalBrush(12000 + f.Number) };

            // Кабина лифта и лампа над ней
            Transform lamps = environment.Find("LabLamps");
            s.Put(Ml + "LiftTop", f.Lift.x, f.Lift.z);
            s.Free.Add(new Rect(f.Lift.x - 3f, f.Lift.z - 9f, 6f, 9f));
            MilBulb(lamps, f.Lift + new Vector3(0f, 4.3f, -2.6f), new Vector3(0.9f, 0.26f, 0.2f), MilLampGreen);
            s.Lit(f.Lift + new Vector3(0f, 4.2f, -2.85f), 7.5f, new Color(0.45f, 1f, 0.55f) * 0.8f, 9, false);
            int n = 0;
            foreach (var (x, wall) in f.Lamps)
            {
                MilBulb(lamps, new Vector3(x, 2.85f, wall - 0.5f), new Vector3(1.7f, 0.2f, 0.16f), MilLampOn);
                s.Lit(new Vector3(x, 2.85f, wall - 0.75f), 13f, f.Lamp, 9, ++n % 5 == 0);
            }

            foreach (var (wall, z) in f.SideLamps)
            {
                MilBulb(lamps, new Vector3(wall - 0.5f, 2.85f, z), new Vector3(0.16f, 0.2f, 1.7f), MilLampOn);
                s.Lit(new Vector3(wall - 0.75f, 2.85f, z), 13f, f.Lamp, 9, false);
            }

            foreach (var (x, wall) in f.RedLamps)
            {
                MilBulb(lamps, new Vector3(x, 2.95f, wall - 0.5f), new Vector3(0.6f, 0.3f, 0.2f), MilLampRed);
                s.Lit(new Vector3(x, 2.9f, wall - 0.75f), 9f, new Color(1f, 0.24f, 0.14f) * 0.95f, 9, ++n % 2 == 0);
            }

            f.Furnish(rig);
            if (s.Puddles.Count > 0)
                DressToxicPuddles(s, LabFloorsFolder + "Floor" + f.Number + "Puddles.asset");
            rig.PaintFloors();
            StoreyLitter(rig);
            BuildDecalMeshes(environment, rig.Paint.Done().Where(d => FloorArea.Contains(d.Position)).ToList(), LabFloorsFolder + "Floor" + f.Number + "Decals.asset", GroundMaterialAsset(PlantFolder + "M_PlantDecals.mat", "GroundDecal.shader"));
            DressJunkStashCrates(environment);
            Transform look = SetSceneLook(environment);
            look.GetComponent<Volume>().sharedProfile = RegionLookProfile(LabFloorsFolder + "FloorsLook.asset");
            BuildJunkContact(environment, look, LabFloorsFolder + "Floor" + f.Number + "Contact.asset");

            Transform deep = JunkDistrict(environment, "Deep");
            GameObject solid = UnderBeyond(deep, FloorArea);
            deep.gameObject.AddComponent<LowerLevel>().SetWholeInEditor(solid, new Bounds(new Vector3(0f, 0f, FloorDeep * 0.5f), new Vector3(FloorWide.width, 10f, FloorWide.height)), f.Air, f.Ceiling);
            Debug.Log("[Survival Life] Карьер-4, этаж −" + f.Number + ": моделей " + s.Root.childCount + ", ящиков " + s.Crates.Value + ", накладок " + s.Clashes + ".");
        }

        /// <summary>Мусор, трещины, следы: по всему этажу и гуще у мебели.</summary>
        private static void StoreyLitter(LabRig r)
        {
            DecalBrush b = r.Paint;
            foreach (var (id, area) in r.Site.Taken)
            {
                float x = area.center.x, z = area.yMin, w = area.width * 0.5f;
                if (id.Contains("Desk") || id.Contains("Cabinet") || id == Ml + "Console")
                {
                    if (b.Dice() < 0.7) b.Add(b.Over, x + b.R(-1.6f, 1.6f), z - b.R(0.5f, 1.6f), b.R(1.2f, 1.8f), 4);
                }
                else if (id.Contains("Forklift") || id.Contains("Drums") || id.Contains("Barrel"))
                    b.Add(b.Under, x + b.R(-w, w), z + b.R(-1.2f, 0.4f), b.R(1.4f, 2.4f), b.Pick(2), 0.8f);
                else if (id == "Стена")
                {
                    bool alongX = area.width > area.height;
                    float length = Mathf.Max(area.width, area.height);
                    for (float at = b.R(2f, 8f); at < length; at += b.R(7f, 15f))
                        b.Add(b.Over, alongX ? area.xMin + at : area.xMin - b.R(0.8f, 1.5f), alongX ? area.yMin - b.R(0.8f, 1.5f) : area.yMin + at, b.R(1.2f, 1.9f), 6);
                }
            }
            for (float x = -FloorHalf + 3f; x < FloorHalf; x += 6f)
                for (float z = 3f; z < FloorDeep; z += 6f)
                {
                    double kind = b.Dice();
                    float px = x + b.R(-2.4f, 2.4f), pz = z + b.R(-2.4f, 2.4f);
                    if (kind < 0.16) b.Add(b.Over, px, pz, b.R(1.1f, 1.7f), 4);
                    else if (kind < 0.26) b.Add(b.Over, px, pz, b.R(1.2f, 1.9f), 7);
                    else if (kind < 0.40) b.Add(b.Under, px, pz, b.R(1.6f, 2.8f), 8, 0.7f);
                    else if (kind < 0.52) b.Add(b.Under, px, pz, b.R(1.6f, 2.4f), 9, 0.7f);
                }
        }

        // ---------- Уменьшенные боссы ----------

        /// <summary>
        /// Босс этажа из данных настоящего: рост 80 %, здоровье, урон и броня вдвое ниже, скорость и частота ударов прежние.
        /// Готовый ассет не переписываем: дальше числа правят в нём.
        /// </summary>
        private static ZombieData LabBossData(ZombieData source, string id, string devName)
        {
            string path = ZombieDataFolder + "/Z_" + id + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(path);
            if (data != null)
                return data;
            string hardPath = "Assets/_Project/Data/Bosses/BD_" + id + ".asset";
            BossDifficulty hard = Object.Instantiate(source.bossDifficulty);
            hard.damage *= 0.5f;
            hard.barrageDamage = Mathf.Round(hard.barrageDamage * 0.5f);
            hard.lineDamage = Mathf.Round(hard.lineDamage * 0.5f);
            AssetDatabase.CreateAsset(hard, hardPath);
            data = Object.Instantiate(source);
            data.id = "lab_" + id.Substring(3).ToLowerInvariant(); // LabBrute → lab_brute
            data.devName = devName;
            data.maxHealth *= 0.5f; // урон ударов режет hard.damage, attackDamage трогать нельзя: вышла бы четверть
            data.armor = Mathf.Floor(data.armor * 50f + 0.01f) / 100f;
            data.scale *= 0.8f;
            data.xpReward = Mathf.RoundToInt(data.xpReward * 0.5f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();
            return data;
        }

        /// <summary>Победа на этаже не делает локацию пройденной и не идёт в счёт Свалке или Мясокомбинату.</summary>
        private static BossBase GuardFloor(BossBase boss, float wake, float facing)
        {
            var so = new SerializedObject(boss);
            so.FindProperty("guardsFloor").boolValue = true;
            so.FindProperty("wakeRadius").floatValue = wake;
            so.ApplyModifiedPropertiesWithoutUndo();
            boss.transform.rotation = Quaternion.Euler(0f, facing, 0f);
            return boss;
        }

        /// <summary>С каждого босса этажа — патроны и лечение: внизу ждёт следующий.</summary>
        private static LootTable LabBossLoot(string id, BossContext ctx) => SaveLootTable("LT_" + id, 5, 6, ctx.Items,
            ("ammo_rifle", 24, 40, 1f), ("ammo_rifle_ap", 14, 24, 1f), ("ammo_shotgun", 10, 16, 0.6f), ("ammo_pistol_ap", 14, 24, 0.4f),
            ("medkit", 1, 2, 1f), ("bandage", 2, 3, 0.9f), ("serum", 1, 1, 0.3f), ("grenade", 1, 2, 0.5f), ("armor_plate", 1, 1, 0.4f));
    }
}
