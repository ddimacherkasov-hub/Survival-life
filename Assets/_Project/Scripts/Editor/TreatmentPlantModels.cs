using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид Очистных (Raid_TreatmentPlant): модели заборов, конторы, цехов, отстойников, туннелей, склада, насосной, ямы-тайника и резервуара поверх кубиков.
    /// Кубики остаются невидимыми коллайдерами. Модели лежат в Environment/PlantModels, а у того, что движется или ломается
    /// (створка шлюза, штурвал, кладки, баки с кислотой), — внутри самого объекта. Чего раньше не было — с коллайдерами в PlantSupports.
    /// Помощники (Oil, OilWall, OilWalls...) — из OilDepotModels.cs. Исходники — RaidProps/Treatment. Генератор вызывает это сам;
    /// для готовой сцены — меню Survival Life → Models → Dress Treatment Plant.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string Tp = "Treatment/", PlantFolder = PropsFolder + Tp;
        private const float RimInner = 0.31f; // половина бортика
        // Уровень кислоты и настила: ниже 3 см, иначе они закроют лужи и метки опасных зон (их диски лежат на 3–5 см)
        private const float AcidLevel = 0.018f, DeckTop = 0.016f;

        [MenuItem("Survival Life/Models/Dress Treatment Plant")]
        public static void DressTreatmentPlantInScene()
        {
            var scene = EditorSceneManager.OpenScene(TreatmentScenePath);
            int count = DressTreatmentPlant(GameObject.Find("Environment").transform);
            foreach (EggClutch clutch in Object.FindObjectsByType<EggClutch>(FindObjectsInactive.Include))
                DressEggClutch(clutch.transform); // в генераторе то же делает CreateEggClutch
            PrebakeNavMesh(TreatmentScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Очистные: моделей " + count + ".");
        }

        private static int DressTreatmentPlant(Transform environment)
        {
            foreach (string old in new[] { "PlantModels", "PlantSupports", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("PlantModels").transform;
            root.SetParent(environment, false);
            var supports = new GameObject("PlantSupports").transform;
            supports.SetParent(environment, false);

            DressPlantFences(environment, root);
            DressPlantAdmin(environment, root, supports);
            DressPlantScreens(environment, root, supports);
            DressPlantSettling(environment, root);
            DressPlantAeration(environment, root);
            DressPlantBeds(environment, root);
            DressPlantTunnels(environment, root);
            DressPlantChemicals(environment, root, supports);
            DressPlantPit(environment, root, supports);
            DressPlantPumpHouse(environment, root);
            DressPlantReservoir(environment, root);
            DressPlantExtras(root, supports);
            DressJunkStashCrates(environment);
            DressPlantGround(environment, root); // земля, полы, кислота, наклейки (TreatmentPlantGround.cs)
            DressPlantLook(environment, root);   // свет, тени у основания, трава, окрестности; вызывать последним
            return root.childCount;
        }

        private static readonly string[] PlantDividers = PlantKinds("Div_A", "Div_B", "Div_C", "Div_A", "Div_A"), PlantRimOut = PlantKinds("RimE_A", "RimE_B", "RimE_C", "RimE_A"),
            PlantRimIn = PlantKinds("RimI_A", "RimI_B", "RimI_A"), PlantHallOut = PlantKinds("HalE_A", "HalE_B", "HalE_C", "HalE_A", "HalE_D"), PlantHallIn = PlantKinds("HalI_A", "HalI_B", "HalI_C");

        private static string[] PlantKinds(params string[] ids) => ids.Select(id => Tp + id).ToArray();

        private static void DressPlantFences(Transform environment, Transform root)
        {
            string[] slabs = PlantKinds("Fence_A", "Fence_A", "Fence_B", "Fence_A", "Fence_A", "Fence_C", "Fence_A");
            foreach (string side in new[] { "Fence_East", "Fence_West", "Fence_North" })
                OilWall(root, JunkChild(environment, side), slabs, 4f, 3f, 0.5f);
            // Юг: посередине закрытые ворота, через которые приехал герой
            Transform south = JunkChild(environment, "Fence_South");
            HideJunkBox(south);
            FitMeatBox(south, 0f, 0f, 0.6f);
            const float gate = 4.1f;
            const int sections = 25;
            float step = (PlantHalfWidth + 0.5f - gate) / sections;
            for (int i = 0; i < sections; i++)
                foreach (float side in new[] { -1f, 1f })
                    Oil(root, slabs[(i * 3 + (side > 0f ? 2 : 0)) % slabs.Length], new Vector3(side * (gate + step * (i + 0.5f)), 0f, south.position.z), Vector3.back, new Vector3(step / 4f, 1f, 1f));
            Oil(root, Tp + "MainGate", new Vector3(0f, 0f, south.position.z), Vector3.back);

            Transform dividers = JunkChild(environment, "Dividers");
            var posts = new List<Vector3>();
            foreach (string line in new[] { "Divider_Admin", "Divider_Screens", "Divider_Settling", "Divider_Aeration", "Divider_North" })
                OilWalls(root, dividers, line, PlantDividers, 4f, 2.5f, 0.6f, Tp + "Div_P", 0.25f, posts);
        }

        private static void DressPlantAdmin(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "PlantAdmin");
            string[] street = PlantKinds("AdmE_A", "AdmE_B", "AdmE_C", "AdmE_A", "AdmE_D"), inner = PlantKinds("AdmI_A", "AdmI_B", "AdmI_A", "AdmI_C"), office = PlantKinds("Off_A", "Off_B", "Off_C");
            var posts = new List<Vector3>();
            OilWalls(root, d, "Adm_S", street, 4f, 3.6f, 0.7f, Tp + "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_W", street, 4f, 3.6f, 0.7f, Tp + "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_N", inner, 4f, 3.6f, 0.7f, Tp + "AdmJamb", 0.2f, posts);
            OilWalls(root, d, "Adm_E", inner, 4f, 3.6f, 0.7f, Tp + "AdmJamb", 0.2f, posts);
            Oil(root, Tp + "AdmBeam", new Vector3(-70f, 0f, -186f), Vector3.back);
            Oil(root, Tp + "AdmBeam", new Vector3(-44f, 0f, -192f), Vector3.left);

            for (int i = 0; i < 4; i++)
            {
                Transform room = JunkChild(d, "Office_" + i), right = JunkChild(room, "Wall_3");
                foreach (Transform wall in MeatBoxes(room, "Wall_"))
                    HideJunkBox(wall);
                // Видны только стена с дверью в коридор и восточная: остальные закрыты соседней стеной вплотную
                Transform[] door = { JunkChild(room, "Wall_1_a"), JunkChild(room, "Wall_1_b") };
                foreach (Transform wall in door)
                    OilWall(root, wall, office, 4f, 3.3f, 0.34f);
                float z = door[0].position.z;
                Oil(root, Tp + "OffDoor", new Vector3((door[0].position.x + door[1].position.x) * 0.5f, 0f, z), Vector3.back);
                if (i == 3)
                    right.GetComponent<BoxCollider>().enabled = false; // здесь видна стена самого здания
                else
                    OilWall(root, right, office, 4f, 3.3f, 0f, 1.6f, 0.1f);
                Oil(root, Tp + "OffPost", new Vector3(right.position.x + (i == 3 ? 0.15f : 0.1f), 0f, z), Vector3.back, new Vector3(1.2f, 1f, 1f));
                if (i == 0)
                    Oil(root, Tp + "OffPost", new Vector3(JunkChild(room, "Wall_2").position.x - 0.05f, 0f, z), Vector3.back, new Vector3(1.2f, 1f, 1f));

                OilSwap(root, JunkChild(room, "Desk"), Tp + "Desk", Vector3.back);
                var cabinet = new Vector3(right.position.x - (i == 3 ? 0.75f : 0.7f), 0f, -203.2f);
                Oil(root, Tp + "Cabinet", cabinet, Vector3.left);
                HospSupport(supports, cabinet + Vector3.up * 1.1f, new Vector3(0.84f, 2.2f, 3f));
            }
            for (int i = 0; i < 4; i++)
                OilTanker(root, JunkChild(d, "SewageTruck_" + i), Tp + (i % 2 == 0 ? "Truck_A" : "Truck_B"));
        }

        /// <summary>Балки ворот в проёмах стены.</summary>
        private static void PlantGates(Transform root, string id, float z, params float[] xs)
        {
            foreach (float x in xs)
                Oil(root, Tp + id, new Vector3(x, 0f, z), Vector3.back);
        }

        private static void DressPlantScreens(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Screens");
            HideJunkBox(JunkChild(d, "ScreensFloor"));
            var posts = new List<Vector3>();
            OilWalls(root, d, "Scr_S", PlantHallOut, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Scr_W", PlantHallOut, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Scr_N", PlantHallIn, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Scr_E", PlantHallIn, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            PlantGates(root, "HalGate4", -166f, -60f, 60f);
            PlantGates(root, "HalGate5", -166f, 0f);
            PlantGates(root, "HalGate4", -132f, -40f, 20f, 70f);
            foreach (float x in new[] { -92f, 92f })
                Oil(root, Tp + "HalGate4", new Vector3(x, 0f, -149f), Vector3.left);
            for (int i = 1; i <= 14; i++)
            {
                Transform machine = JunkChild(d, "ScreenMachine_" + i);
                OilSwap(root, machine, Tp + (i % 3 == 2 ? "Screen_B" : "Screen_A"), Vector3.back);
                OilLow(machine, 1.3f); // каналы низкие, высокая только сама решётка с приводом
                HospSupport(supports, new Vector3(machine.position.x, 1.45f, machine.position.z + 0.55f), new Vector3(2.8f, 2.9f, 4.3f));
            }
            foreach (Transform belt in MeatBoxes(d, "Belt_"))
                OilSwap(root, belt, Tp + "ScreenBelt", Vector3.back);
        }

        /// <summary>Бортик бассейна: у южной и западной сторон видна наружная грань, у северной и восточной — мокрая внутренняя; тумбы на концах кусков.</summary>
        private static void PlantRims(Transform root, Transform basin, string prefix, List<Vector3> done)
        {
            Vector3 End(Transform wall, float side)
            {
                bool alongX = wall.lossyScale.x >= wall.lossyScale.z;
                return new Vector3(wall.position.x + (alongX ? side * wall.lossyScale.x * 0.5f : 0f), 0f, wall.position.z + (alongX ? 0f : side * wall.lossyScale.z * 0.5f));
            }
            List<Transform> walls = MeatBoxes(basin, prefix);
            foreach (Transform wall in walls)
            {
                char side = wall.name[prefix.Length];
                OilWall(root, wall, side == 'S' || side == 'W' ? PlantRimOut : PlantRimIn, 4f, 1f, RimInner * 2f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 end = End(wall, s);
                    if (done.Any(c => (c - end).sqrMagnitude < 0.5f))
                        continue;
                    done.Add(end);
                    // На углу тумба стоит на стыке, у прохода — внутри бортика, чтобы не сужать проход
                    bool corner = walls.Any(o => o != wall && ((End(o, -1f) - end).sqrMagnitude < 0.5f || (End(o, 1f) - end).sqrMagnitude < 0.5f));
                    Oil(root, Tp + "RimC", corner ? end : Vector3.MoveTowards(end, End(wall, -s), 0.46f), Vector3.back);
                }
            }
        }

        /// <summary>Настил между бассейнами: секции по 4 м вдоль Z.</summary>
        private static void PlantDeck(Transform root, float x, float z0, float z1)
        {
            // Обычные модели рисуются позже меток опасных зон (очередь 2501) и закрасили бы их. Настил рисуем как пол — до меток и луж,
            // а чтобы его не обводил контур, убираем из карты нормалей.
            var floor = AssetDatabase.LoadAssetAtPath<Material>(PlantFolder + "M_PlantDeck.mat");
            var source = AssetDatabase.LoadAssetAtPath<Material>(PlantFolder + "M_TP_Basin.mat");
            if (!floor)
                AssetDatabase.CreateAsset(floor = new Material(source), PlantFolder + "M_PlantDeck.mat");
            floor.CopyPropertiesFromMaterial(source);
            floor.renderQueue = 2001;
            floor.SetShaderPassEnabled("DepthNormals", false);
            floor.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(floor);

            int n = Mathf.RoundToInt((z1 - z0) / 4f);
            for (int i = 0; i < n; i++)
            {
                GameObject deck = Oil(root, Tp + (i % 3 == 1 ? "Deck_B" : "Deck_A"), new Vector3(x, DeckTop - 0.045f, z0 + (z1 - z0) * (i + 0.5f) / n), Vector3.left, new Vector3((z1 - z0) / (n * 4f), 1f, 1f));
                foreach (MeshRenderer r in deck.GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterial = floor;
            }
        }

        private static void DressPlantSettling(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Settling");
            foreach (Transform t in d)
                if (t.name.StartsWith("Basin_"))
                    PlantRims(root, t, "Rim_", new List<Vector3>());
                else if (t.name == "Walkway")
                {
                    HideJunkBox(t);
                    PlantDeck(root, t.position.x, t.position.z - t.lossyScale.z * 0.5f - 0.35f, t.position.z + t.lossyScale.z * 0.5f + 0.35f);
                }
            // Половина хлама утонула и разъедена: без коллайдеров, в кислоту никто не ходит
            foreach (var (id, x, z, yaw) in new[]
                     {
                         ("Aerator", -80f, -84f, 0f), ("Sunk_A", -64f, -106f, 30f), ("Sunk_C", -61f, -80f, 200f), ("Sunk_B", -36f, -104f, 160f), ("Aerator", -18.4f, -88f, 80f), ("Sunk_A", -35f, -76f, 220f),
                         ("Sunk_C", 19f, -104f, 170f), ("Sunk_B", 36f, -80f, 190f), ("Aerator", 35.4f, -106f, 140f), ("Sunk_A", 63.6f, -92f, 100f), ("Aerator", 80.6f, -76f, 220f), ("Sunk_B", 82f, -108f, 170f),
                     })
                Oil(root, Tp + id, new Vector3(x, AcidLevel, z), Quaternion.Euler(0f, yaw, 0f));
        }

        private static void DressPlantAeration(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Aeration");
            foreach (Transform t in d)
                if (t.name.StartsWith("Aerotank_"))
                    PlantRims(root, t, "Rim_", new List<Vector3>());
                else if (t.name == "Bridge")
                {
                    HideJunkBox(t);
                    PlantDeck(root, t.position.x, t.position.z - 7.35f, t.position.z + 7.35f);
                }
                else if (t.name == "AcidGeyser")
                {
                    HideJunkBox(JunkChild(t, "Vent"));
                    bool bridge = Mathf.Abs(t.position.x) > 20f;
                    Oil(root, Tp + "Vent", new Vector3(t.position.x, bridge ? DeckTop - 0.01f : 0f, t.position.z), Quaternion.Euler(0f, 180f + t.position.x * 7f, 0f));
                }
            foreach (var (id, x, z, yaw) in new[]
                     {
                         ("Aerator", -87f, -41f, 20f), ("Aerator", -57f, -39f, 130f), ("Aerator", -26f, -41f, 70f), ("Aerator", 27f, -39f, 200f), ("Aerator", 58f, -41f, 10f), ("Aerator", 87f, -40f, 90f),
                         ("Sunk_A", -64f, -7f, 190f), ("Aerator", -50f, -5f, 50f), ("Sunk_B", -28f, -7f, 170f), ("Sunk_C", 24f, -6f, 190f), ("Aerator", 48f, -5f, 150f), ("Sunk_A", 63f, -8f, 40f), ("Sunk_B", 88f, -6f, 180f), ("Sunk_C", -88f, -6f, 160f),
                     })
                Oil(root, Tp + id, new Vector3(x, AcidLevel, z), Quaternion.Euler(0f, yaw, 0f));
        }

        private static void DressPlantBeds(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "SludgeBeds");
            foreach (Transform bed in d)
            {
                if (!bed.name.StartsWith("Bed_"))
                    continue;
                var posts = new List<Vector3>();
                foreach (Transform wall in MeatBoxes(bed, "Wall_"))
                {
                    OilWall(root, wall, PlantKinds("Bed_A", "Bed_B", "Bed_A", "Bed_C"), 2f, 0.5f, 0.34f);
                    bool alongX = wall.lossyScale.x >= wall.lossyScale.z;
                    float half = (alongX ? wall.lossyScale.x : wall.lossyScale.z) * 0.5f;
                    foreach (float s in new[] { -half, half })
                    {
                        var at = new Vector3(wall.position.x + (alongX ? s : 0f), 0f, wall.position.z + (alongX ? 0f : s));
                        if (posts.Any(p => (p - at).sqrMagnitude < 0.5f))
                            continue;
                        posts.Add(at);
                        Oil(root, Tp + "BedPost", at, Vector3.back);
                    }
                }
            }
        }

        private static void DressPlantTunnels(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Tunnels");
            HideJunkBox(JunkChild(d, "TunnelFloor"));
            string[] outside = PlantKinds("TunE_A", "TunE_B", "TunE_C", "TunE_A"), inside = PlantKinds("TunI_A", "TunI_B", "TunI_C", "TunI_D");
            var posts = new List<Vector3>();
            foreach (string side in new[] { "Tun_S", "Tun_W" })
                OilWalls(root, d, side, outside, 4f, 3.5f, 0.66f, Tp + "TunPost", 0.3f, posts);
            foreach (string side in new[] { "Tun_N", "Tun_E", "Tun_X_", "Tun_Spine" })
                OilWalls(root, d, side, inside, 4f, 3.5f, 0.66f, Tp + "TunPost", 0.3f, posts);
            void Arch(float x, float z, Vector3 facing, float width = 3.5f) => Oil(root, Tp + "TunArch", new Vector3(x, 0f, z), facing, new Vector3(width / 3.5f, 1f, 1f));
            foreach (var (x, z) in new[] { (-18f, 45f), (-18f, 90f), (18f, 60f), (18f, 98f), (0f, 45f), (0f, 63f), (0f, 81f) })
                Arch(x, z, Vector3.left);
            for (int i = 0; i < 4; i++)
                Arch(i % 2 == 0 ? 12f : -12f, 36f + 18f * i, Vector3.back);
            Arch(0f, 20f, Vector3.back, 4f);
            Arch(-6f, 108f, Vector3.back, 4f);
        }

        private static void DressPlantChemicals(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "Chemicals");
            string[] outside = PlantKinds("ChemE_A", "ChemE_B", "ChemE_A", "ChemE_C"), inside = PlantKinds("ChemI_A", "ChemI_B", "ChemI_A");
            var posts = new List<Vector3>();
            OilWalls(root, d, "Chem_S", outside, 4f, 4f, 0.56f, Tp + "ChemJamb", 0.25f, posts);
            OilWalls(root, d, "Chem_W", outside, 4f, 4f, 0.56f, Tp + "ChemJamb", 0.25f, posts);
            OilWalls(root, d, "Chem_N", inside, 4f, 4f, 0.56f, Tp + "ChemJamb", 0.25f, posts);
            OilWalls(root, d, "Chem_E", inside, 4f, 4f, 0.56f, Tp + "ChemJamb", 0.25f, posts);
            PlantGates(root, "ChemGate", 24f, 48f);
            PlantGates(root, "ChemGate", 72f, 40f);
            Oil(root, Tp + "ChemGate", new Vector3(26f, 0f, 48f), Vector3.left);
            Oil(root, Tp + "ChemGate", new Vector3(70f, 0f, 60f), Vector3.left);
            for (int i = 0; i < 4; i++)
                OilWall(root, JunkChild(d, "Shelf_" + i), PlantKinds("ChemRack_A", "ChemRack_B", "ChemRack_C", "ChemRack_D"), 3f, 2.8f, 0f);
            for (int i = 1; i <= 3; i++)
            {
                Transform tank = JunkChild(d, "AcidTank_" + i);
                OilInside(JunkChild(tank, "Shell"), "AcidTank", tank.position, Quaternion.LookRotation(Vector3.back), false);
            }
            foreach (Transform tank in d.Cast<Transform>().Where(t => t.name == "CausticTank"))
            {
                OilSwap(root, tank, Tp + "Caustic", Vector3.back);
                tank.GetComponent<Collider>().enabled = false; // капсула со скруглёнными краями: вместо неё ровный круг
                OilRound(supports, new Vector3(tank.position.x, 0f, tank.position.z), 1.96f, 4f);
            }
        }

        private static void DressPlantPit(Transform environment, Transform root, Transform supports)
        {
            Transform d = JunkChild(environment, "DrainPit"), parapet = JunkChild(d, "Parapet"), ramp = JunkChild(d, "Ramp"), gate = JunkChild(d, "PitGate");
            foreach (string side in new[] { "PitWall_S", "PitWall_W" }) // отвёрнуты от камеры
                HideJunkBox(JunkChild(d, side));
            foreach (string side in new[] { "PitWall_N", "PitWall_E" })
            {
                Transform wall = JunkChild(d, side);
                HideJunkBox(wall);
                bool alongX = side == "PitWall_N";
                for (int i = 0; i < 10; i++)
                {
                    float s = -18f + 4f * i;
                    Oil(root, Tp + new[] { "Pit_A", "Pit_B", "Pit_A", "Pit_C" }[(i + (alongX ? 0 : 1)) % 4], alongX ? new Vector3(66f + s, 0f, wall.position.z) : new Vector3(wall.position.x, 0f, 180f + s), alongX ? Vector3.back : Vector3.left);
                }
            }
            PlantRims(root, parapet, "Par_", new List<Vector3> { new Vector3(PitX0, 0f, PitZ1 + 0.3f), new Vector3(PitX0 + 4f, 0f, PitZ1 + 0.3f) }); // у пандуса столбы ворот

            HideJunkBox(ramp);
            Oil(root, Tp + "PitRamp", ramp.position + ramp.up * 0.2f, ramp.rotation * Quaternion.LookRotation(Vector3.left));
            Oil(root, Tp + "PitFrame", gate.position, Vector3.back);
            foreach (float s in new[] { -2.5f, 2.5f })
                HospSupport(supports, gate.position + new Vector3(s, 1.4f, 0f), new Vector3(0.5f, 2.8f, 0.7f));
            OilInside(JunkChild(gate, "Door"), Tp + "PitDoor", gate.position, Quaternion.LookRotation(Vector3.back), false);
            foreach (var (x, z, yaw) in new[] { (54f, 178f, 20f), (66f, 190f, 190f), (78f, 166f, 80f), (70f, 163f, 140f), (82f, 182f, 250f), (57f, 194f, 300f) })
                Oil(root, Tp + "PitCrust", new Vector3(x, -PitDepth + 0.01f, z), Quaternion.Euler(0f, yaw, 0f));
        }

        private static void DressPlantPumpHouse(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "PumpHouse"), sluice = JunkChild(d, "Sluice");
            var posts = new List<Vector3>();
            OilWalls(root, d, "Pump_S", PlantHallOut, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Pump_W", PlantHallOut, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Pump_N", PlantHallIn, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            OilWalls(root, d, "Pump_E", PlantHallIn, 4f, 4.5f, 0.74f, Tp + "HalJamb", 0.3f, posts);
            PlantGates(root, "HalGate4", 125f, -80f);
            Oil(root, Tp + "HalGate4", new Vector3(-60f, 0f, 145f), Vector3.left);
            for (int i = 0; i < 3; i++)
            {
                Transform pump = JunkChild(d, "Pump_" + i), pipe = JunkChild(d, "Pipe_" + i);
                OilSwap(root, pump, Tp + "BigPump", Vector3.back);
                OilWall(root, pipe, PlantKinds("BigPipe"), 4f, 1.2f, 0f);
                Oil(root, Tp + "BigValve", new Vector3(pipe.position.x - 4f + 4f * i, 0f, pipe.position.z), Vector3.back);
            }
            OilSwap(root, JunkChild(sluice, "Stand"), Tp + "Sluice", Vector3.back);
            OilWheel(sluice.Cast<Transform>().First(t => t.name != "Stand" && !t.name.EndsWith(JunkModelSuffix)), Tp + "SluiceWheel");
        }

        private static void DressPlantReservoir(Transform environment, Transform root)
        {
            Transform d = JunkChild(environment, "Reservoir"), ring = JunkChild(d, "ReservoirWall"), pool = JunkChild(d, "ReservoirPool");
            Vector3 c = ReservoirCenter;
            int n = 0;
            foreach (Transform segment in ring)
            {
                Vector3 side = Vector3.ProjectOnPlane(segment.position - c, Vector3.up).normalized;
                HideJunkBox(segment);
                FitMeatBox(segment, 0.62f, 0f, 0f);
                bool seenInside = side.x + side.z > 0f; // нарост виден только изнутри
                Oil(root, Tp + "ResWall_" + (seenInside ? "BAB"[n++ % 3] : "ACA"[n++ % 3]), c + side * ReservoirRadius, side);
            }
            foreach (float a in new[] { 262.4f, 277.6f })
            {
                var side = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                Oil(root, Tp + "ResPier", c + side * ReservoirRadius, side);
            }
            int block = 0;
            foreach (Transform t in d)
                if (t.name == "Block")
                    OilSwap(root, t, Tp + (++block % 2 == 0 ? "ResBlock_B" : "ResBlock_A"), Vector3.back);
            OilHide(pool);
            Oil(root, Tp + "ResPool", pool.position, Vector3.back);
            // Гнездо Матки: наросты лежат на полу, через них ходят
            foreach (var (x, z) in new[] { (-7.4f, 11f), (7f, 10.6f), (-13f, 16.5f), (12.6f, 17f), (-19.5f, 4f), (19f, 2f), (-12f, -12f), (12.4f, -13f), (3f, 22f), (-5f, 21.4f), (-21f, -4f), (4f, -7f) })
                Oil(root, Tp + (x > 0f ? "Nest_A" : "Nest_B"), c + new Vector3(x, 0f, z), Quaternion.Euler(0f, x * 31f + z * 17f, 0f), Vector3.one * (1f + 0.2f * Mathf.Sin(x * 5f)));
        }

        /// <summary>Кладка яиц: модель внутри Eggs, вместе с ним она сдувается, когда кладку уничтожили. Без модели остаются прежние шары.</summary>
        private static void DressEggClutch(Transform clutch)
        {
            string id = Tp + (StableHash(clutch.name) % 2 == 0 ? "Clutch_A" : "Clutch_B");
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + id + ".prefab"))
                return;
            Transform eggs = JunkChild(clutch, "Eggs");
            foreach (Transform old in eggs.Cast<Transform>().ToList())
                Object.DestroyImmediate(old.gameObject);
            GameObject model = Oil(eggs, id, clutch.position, Quaternion.Euler(0f, StableHash(clutch.name + "yaw") % 360, 0f), Vector3.one * 1.1f);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = false;
        }

        /// <summary>Чего раньше не было: мачты, щиты, компрессоры, бочки, кольца, трубы; всё с коллайдерами, кроме люков.</summary>
        private static void DressPlantExtras(Transform root, Transform supports)
        {
            void Put(string id, float x, float z, Vector3 size, Vector3 shift = default, float yaw = 180f)
            {
                var at = new Vector3(x, 0f, z);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Oil(root, id, at, turn);
                if (size.y > 0f)
                    HospSupport(supports, at + turn * shift + Vector3.up * (size.y * 0.5f), size, yaw);
            }
            void All(string id, Vector3 size, Vector3 shift, params (float x, float z)[] at)
            {
                foreach (var (x, z) in at)
                    Put(id, x, z, size, shift);
            }
            // shift — в осях модели: у повёрнутой к камере модели +z смотрит к камере
            All("LampMast", new Vector3(0.55f, 2f, 0.55f), Vector3.zero, (-8f, -208f), (8f, -184f), (-34f, -181f), (60f, -181f), (-8.4f, -100f), (8.4f, -84f), (49.5f, -96f), (-49.5f, -78f), (-10f, -53f), (10f, -23f),
                (-9f, 8f), (62f, -20f), (-62f, -26f), (24.4f, 62f), (-52f, 121f), (22f, 132f), (24f, 198f), (-50f, 186f), (92f, 132f), (98f, 196f), (42f, 152f), (76f, 78f));
            All("FirePoint", new Vector3(2f, 2f, 0.8f), new Vector3(0f, 0f, 0.25f), (14f, -177f), (-14f, 17.4f), (32f, 117.4f), (-96f, 121.6f));
            All(Tp + "WarnBoard", new Vector3(1.9f, 2.2f, 0.2f), Vector3.zero, (-38f, -121.4f), (38f, -121.4f), (-84f, -121.4f), (84f, -121.4f), (-24f, -50.4f), (24f, -50.4f), (-3.4f, 146.2f), (54.4f, 203.4f), (43.6f, 21.6f));
            All(Tp + "Blower", new Vector3(3.4f, 1.6f, 1.3f), new Vector3(-0.35f, 0f, 0f), (-65f, -57f), (-59f, -57f), (59f, -57f), (65f, -57f));
            All(Tp + "PipePile", new Vector3(4f, 1.1f, 1.9f), Vector3.zero, (-85f, -20f), (74f, -26f), (30f, -215f), (-90f, 176f), (82f, 128f));
            All(Tp + "Rings", new Vector3(2.8f, 1.2f, 1.9f), new Vector3(0f, 0f, 0.3f), (-72f, -27f), (34f, -20f), (-14f, 121f), (92f, 207f), (-58f, 204f), (66f, 146f));
            All(Tp + "ToxDrums", new Vector3(1.2f, 1.1f, 1.2f), Vector3.zero, (66.4f, 28f), (86f, 44f), (75f, 62f), (98f, 90f), (29.4f, 66f), (-56f, -210.8f + 32f), (-64f, 162f));
            All(Tp + "Ibc", new Vector3(1.2f, 2.2f, 1.2f), new Vector3(-0.05f, 0f, 0f), (66.6f, 44f), (74f, 30f), (100f, 82f), (84f, 102f), (29f, 56f), (-97.6f, 126.8f + 0.6f), (44f, 80f));
            All(Tp + "Shower", new Vector3(0.7f, 2.4f, 0.7f), Vector3.zero, (73f, 52f), (28.4f, 42f));
            All(Tp + "Skip", new Vector3(3.1f, 1.6f, 2f), Vector3.zero, (-10f, -134.6f), (52f, -134.6f), (-32f, -163.4f), (84.6f, -163.4f));
            All(Tp + "ToxBarrel", new Vector3(0.62f, 0.95f, 0.62f), Vector3.zero, (20f, -207f), (21f, -206.2f), (97f, -199f), (-12f, -196f), (-47.6f, -121f), (46.6f, -70f), (-94f, -58f), (-93f, -57.2f), (13f, -22f),
                (-34f, 17.6f), (-22f, 28f), (22f, 100f), (73.4f, 92f), (74.2f, 93f), (90f, 40f), (-54f, 124f), (-27f, 146f), (12f, 146f), (36f, 176f), (90f, 156f), (-76f, 214f), (-75f, 213.2f), (-62f, 134f));
            All(Tp + "Hatch", Vector3.zero, Vector3.zero, (2.6f, -190f), (-49.5f, -100f), (49.5f, -76f), (-2f, -68f), (2f, 17.6f), (22f, 80f), (-21.6f, 50f), (-40f, 117.6f), (30f, 162f), (-43f, 178f), (70f, 117.4f), (-30f, -22f), (32f, -26f));
            Put(Tp + "Truck_B", -82f, 197f, new Vector3(2.7f, 3f, 10.8f), new Vector3(0f, 0f, 0.5f), 240f);
            foreach (var (x, z, kind) in new[] { (30f, 69.4f, "Pallets_A"), (66f, 69.4f, "Pallets_B"), (-63f, 126.8f + 36f, "Pallets_B"), (-38f, -214f, "Pallets_A"), (-35f, -214.4f, "Pallets_B"), (-98f, 206f, "Pallets_A") })
            {
                var at = new Vector3(x, 0f, z);
                Meat(root, kind, at, Vector3.back);
                HospSupport(supports, at + Vector3.up * 0.6f, new Vector3(2f, 1.2f, 1.6f));
            }
        }
    }
}
