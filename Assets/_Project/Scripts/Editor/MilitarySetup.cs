using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Военный сектор, всё живое на поверхности: прожекторы плаца с тревогой и щит, который их гасит, мины, замок на красную карту,
    /// офицер с картой, посты роты, рация Норы. Подземелье — MilitaryUnder.cs.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string NoraRadioStat = "nora_radio"; // счётчик задания «Голос снизу», не менять

        private static Health MilHealth(GameObject target, float amount, Team team, float aimPriority)
        {
            var health = target.TryGetComponent(out Health old) ? old : target.AddComponent<Health>();
            var so = new SerializedObject(health);
            so.FindProperty("maxHealth").floatValue = amount;
            so.FindProperty("team").enumValueIndex = (int)team;
            so.FindProperty("aimPriority").floatValue = aimPriority;
            so.ApplyModifiedPropertiesWithoutUndo();
            return health;
        }

        /// <summary>Модель, которая будет двигаться или гаснуть: не статичная.</summary>
        internal static GameObject MilLoose(Transform parent, string id, Vector3 at, float yaw = 180f, float scale = 1f)
        {
            GameObject model = Oil(parent, id, at, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            return model;
        }

        /// <summary>Лампочка-коробочка без коллайдера.</summary>
        private static Renderer MilBulb(Transform parent, Vector3 at, Vector3 size, Material material)
        {
            GameObject box = CreateBox("Lamp", at, size, material, parent);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.isStatic = false;
            var look = box.GetComponent<Renderer>();
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return look;
        }

        private static Material MilLampOn => GetOrCreateUnlitMaterial("MilLampOn", new Color(0.90f, 0.97f, 1f));
        private static Material MilLampOff => GetOrCreateMaterial("MilLampOff", new Color(0.42f, 0.45f, 0.46f));
        private static Material MilLampRed => GetOrCreateUnlitMaterial("MilLampRed", new Color(1f, 0.20f, 0.12f));

        /// <summary>Названия мест на карте рейда: пустышки с именем из ключа ui.map.zone.…</summary>
        private static void MilPlaceNames(WorksSite s)
        {
            foreach (string icon in new[] { "card", "lift" })
            {
                PrototypeSceneBuilder.EventIcon("Assets/_Project/Resources/UI/MapIcons/" + icon + ".png");
            }
            foreach (var (name, x, z) in new[]
                     {
                         ("mil_checkpoint", 0f, -194f), ("mil_camp", -112f, -198f), ("mil_mines_south", 115f, -200f), ("mil_mines_north", -119f, 180f), ("mil_barracks_west", -94f, -145f),
                         ("mil_barracks_east", 94f, -145f), ("mil_power", -84f, -114f), ("mil_parade", 0f, -104f), ("mil_hq", 94f, -82f), ("mil_motor", 0f, -24f), ("mil_repair", -96f, -27f),
                         ("mil_fuel", 104f, -26f), ("mil_store_west", -94f, 51f), ("mil_store_red", 0f, 44f), ("mil_store_east", 94f, 51f), ("mil_airfield", 0f, 137f), ("mil_tower", -34f, 180f),
                         ("mil_vent", -119f, 206f), ("low_lift", 0f, MilUnderZ + 5f), ("low_gen_south", -57f, MilUnderZ + 9f), ("low_gen_east", 56f, MilUnderZ + 9f),
                         ("low_vent", -53f, MilUnderZ + 92f), ("low_tanks", -54f, MilUnderZ + 42f), ("low_lab", -21f, MilUnderZ + 42f), ("low_cells", 37f, MilUnderZ + 42f),
                         ("low_seal", 0f, MilUnderZ + 90f), ("low_radio", 53f, MilUnderZ + 92f),
                     })
            {
                Transform mark = new GameObject(name).transform;
                mark.SetParent(s.Environment, false);
                mark.position = new Vector3(x, 0f, z);
            }
        }

        // ---------- Прожекторы и щитовая ----------

        private static void MilSearchlights(WorksSite s)
        {
            Transform group = JunkDistrict(s.Environment, "Searchlights");
            var lights = new List<Searchlight>();
            foreach (var (x, z) in MilTowers)
            {
                var root = new GameObject("Searchlight_" + (lights.Count + 1)).transform;
                root.SetParent(group, false);
                root.position = new Vector3(x, 0f, z);
                var box = root.gameObject.AddComponent<BoxCollider>(); // пули летят низко: попасть можно в саму вышку
                box.center = new Vector3(0f, 3f, 0f);
                box.size = new Vector3(2.6f, 6f, 2.6f);
                Vector3 top = new Vector3(x, 5.75f, z);
                Transform head = MilLoose(root, Ml + "LightHead", top).transform;
                GameObject broken = MilLoose(root, Ml + "LightHeadX", top);
                broken.SetActive(false);
                MilHealth(root.gameObject, 70f, Team.Enemy, 0.35f);
                float side = Mathf.Sign(x);
                Vector3[] path = z < -120f
                    ? new[] { new Vector3(side * 33f, 0f, -152f), new Vector3(side * 4f, 0f, -151f), new Vector3(side * 6f, 0f, -131f), new Vector3(side * 35f, 0f, -127f) }
                    : new[] { new Vector3(side * 35f, 0f, -114f), new Vector3(side * 6f, 0f, -108f), new Vector3(side * 4f, 0f, -88f), new Vector3(side * 31f, 0f, -86f) };
                if (lights.Count % 2 == 1)
                    path = path.Reverse().ToArray();
                var light = root.gameObject.AddComponent<Searchlight>();
                light.SetupInEditor(head, broken, path);
                lights.Add(light);
            }

            // Щит в щитовой: постоял рядом — плац погас
            var at = new Vector3(-80f, 0f, -107.2f);
            s.Put(Ml + "PowerBoard", at.x, at.z);
            var board = new GameObject("PowerBoardSwitch");
            board.transform.SetParent(group, false);
            board.transform.position = at;
            var bulbs = new List<Renderer>();
            for (int i = 0; i < lights.Count; i++)
                bulbs.Add(MilBulb(board.transform, at + new Vector3(-0.75f + i * 0.5f, 2.32f, -0.2f), new Vector3(0.2f, 0.2f, 0.2f), MilLampRed));
            HoldSpot spot = board.AddComponent<HoldSpot>().SetupInEditor(3f, 2.2f, 3.2f, 12f, false, 3f, "ui.raid.board_start", "", new Vector3(0f, 0f, -1.4f));
            s.Free.Add(new Rect(at.x - 1.6f, at.z - 3.2f, 3.2f, 3f));
            group.gameObject.AddComponent<SearchlightYard>().SetupInEditor(lights.ToArray(), spot, bulbs.ToArray(), MilLampOff);
        }

        // ---------- Мины ----------

        /// <summary>Мины с огоньком: ложатся редко, между ними можно пройти. Зовёт MilMines, пока поле ещё свободно.</summary>
        /// <summary>Красное пятно света вокруг мины: ночью его видно издалека.</summary>
        private static Renderer MilMineGlow(Transform mine)
        {
            const string path = MilGroundFolder + "/M_MineGlow.mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made == null)
            {
                made = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Models/Props/StashLoot/M_StashKeyGlow.mat"));
                made.SetColor("_BaseColor", new Color(1f, 0.12f, 0.06f, 0.75f));
                AssetDatabase.CreateAsset(made, path);
            }
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Glow";
            quad.transform.SetParent(mine, false);
            quad.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * 2f;
            var look = quad.GetComponent<MeshRenderer>();
            look.sharedMaterial = made;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return look;
        }

        private static void MilPlantMines(WorksSite s, Rect field, int seed)
        {
            Transform group = s.Environment.Find("Mines") ? s.Environment.Find("Mines") : JunkDistrict(s.Environment, "Mines");
            var rng = new System.Random(seed);
            var places = new List<Vector2>();
            for (int attempt = 0; attempt < 600 && places.Count < 26; attempt++)
            {
                var p = new Vector2(Mathf.Lerp(field.xMin + 2.5f, field.xMax - 2.5f, (float)rng.NextDouble()), Mathf.Lerp(field.yMin + 2.5f, field.yMax - 2.5f, (float)rng.NextDouble()));
                if (places.Any(q => (q - p).sqrMagnitude < 5.2f * 5.2f) || !s.Clear(new Rect(p.x - 0.5f, p.y - 0.5f, 1f, 1f), 1.6f) ||
                    (p - new Vector2(MilVent.x, MilVent.z)).sqrMagnitude < 36f || s.Taken.Any(t => t.id == "Ящик" && (t.area.center - p).sqrMagnitude < 9f))
                    continue;
                places.Add(p);
                var at = new Vector3(p.x, 0f, p.y);
                GameObject mine = MilMine("Mine_" + (group.childCount + 1), rng.Next(360));
                mine.transform.SetParent(group, false);
                mine.transform.position = at;
            }
        }

        private static GameObject MilMine(string name, float yaw)
        {
            var mine = new GameObject(name);
            MilLoose(mine.transform, Ml + "Mine", Vector3.zero, yaw);
            var body = mine.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.12f, 0f);
            body.size = new Vector3(0.6f, 0.22f, 0.6f);
            MilHealth(mine, 10f, Team.Neutral, 0f);
            mine.AddComponent<LandMine>().SetupInEditor(MilBulb(mine.transform, Vector3.up * 0.27f, Vector3.one * 0.15f, MilLampRed), MilMineGlow(mine.transform));
            return mine;
        }

        /// <summary>Мина, которую ставит сапёр роты.</summary>
        internal static GameObject MilMinePrefab()
        {
            GameObject mine = MilMine("P_LandMine", 0f);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(mine, "Assets/_Project/Prefabs/P_LandMine.prefab");
            Object.DestroyImmediate(mine);
            return prefab;
        }

        // ---------- Склад на красной карте, посты ----------

        private static readonly (string id, float x, float z, float facing)[] MilGuards =
        {
            ("company_shooter", -8f, -169.6f, 180f), ("company_shield", 8f, -169.6f, 180f), ("company_shooter", -44f, -186f, 200f),  // КПП
            ("company_shooter", -20f, -96f, 180f), ("company_shield", 20f, -98f, 180f), ("company_sniper", 3f, -76.4f, 180f),        // плац: стоят у трибуны
            ("company_shooter", -100f, -114f, 160f), ("company_sapper", -76f, -100f, 190f),                                          // щитовая
            ("company_officer", 94f, -75f, 180f), ("company_brawler", 86f, -75f, 160f), ("company_shooter", 110f, -76f, 200f), ("company_shield", 94f, -104.6f, 180f), // штаб
            ("company_shooter", -8f, -42f, 170f), ("company_sapper", 10f, -30f, 200f), ("company_sniper", 28f, -2f, 180f),           // автопарк
            ("company_shield", -4f, 10f, 180f), ("company_brawler", 5f, 10f, 180f), ("company_shooter", 42f, 50f, 200f), ("company_shooter", -42f, 34f, 160f), // склады
            ("company_shooter", -22f, 124f, 180f), ("company_sapper", 14f, 126f, 180f), ("company_sniper", -28f, 167f, 180f), ("company_shooter", -40f, 162f, 150f), ("company_brawler", 70f, 160f, 200f), // аэродром
        };

        private static void PlaceMilitaryCompany(Dictionary<string, RaiderAI> raiders)
        {
            var root = new GameObject("CompanyGuards").transform;
            Health officer = null;
            int index = 0;
            foreach (var (id, x, z, facing) in MilGuards.Concat(MilUnderGuards.Select(g => (g.id, g.x, g.z + MilUnderZ, g.facing))))
            {
                if (!raiders.TryGetValue(id, out RaiderAI prefab) && !raiders.TryGetValue(id == "company_shield" ? "company_brawler" : "company_shooter", out prefab))
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root);
                go.name = "Guard_" + (++index) + "_" + id;
                go.transform.SetPositionAndRotation(new Vector3(x, prefab.Data != null ? prefab.Data.scale : 1f, z), Quaternion.Euler(0f, facing, 0f));
                if (id == "company_officer" && officer == null)
                    officer = go.GetComponent<Health>();
            }

            // Ворота среднего склада
            var gate = new GameObject("StoreLock");
            gate.transform.position = new Vector3(0f, 0f, MilStoreB.yMin);
            var door = new GameObject("Door").transform;
            door.SetParent(gate.transform, false);
            MilLoose(door, Ml + "HgLock", gate.transform.position);
            var block = door.gameObject.AddComponent<BoxCollider>();
            block.center = new Vector3(0f, 2f, 0f);
            block.size = new Vector3(5f, 4f, 0.4f);
            var hole = door.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            hole.center = block.center;
            hole.size = block.size;
            hole.carving = true;
            var lockOn = gate.AddComponent<StashGate>();
            lockOn.SetCardInEditor(door, 5.2f, Vector3.forward, 4.2f, "ui.raid.card_locked", "ui.raid.card_found", "ui.raid.card_opened");

            var card = new GameObject("RedCard");
            Transform look = new GameObject("Look").transform;
            look.SetParent(card.transform, false);
            MilLoose(look, Ml + "PassCard", new Vector3(0f, 0.12f, 0f), 200f, 1.5f);
            GroundItemsMenu.AddHalo(look);
            look.gameObject.SetActive(false);
            card.AddComponent<PassCard>().SetupInEditor(officer, lockOn, look.gameObject);

            // Рация у лифта: голос Норы
            var radio = new GameObject("NoraRadio");
            radio.transform.position = new Vector3(9f, 0f, 83f);
            radio.AddComponent<NoticeSpot>().SetupInEditor(5f, 6f, NoraRadioStat, "switch_heavy", "ui.raid.nora_1", "ui.raid.nora_2", "ui.raid.nora_3", "ui.raid.nora_4");
        }
    }
}
