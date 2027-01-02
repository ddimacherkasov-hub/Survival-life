using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static SurvivalLife.Camp.BunkerSize;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Проба базы в «Карьере-4»: сцена Bunker_Probe с видом сбоку. Комнаты — готовые префабы (Build Rooms), свет в них запечён
    /// в цвет вершин (<see cref="BunkerMesh"/>), живых ламп по одной на комнату; по клеткам их расставляет сама игра (<see cref="BunkerGrid"/>). В игру сцена не входит и в сборку не добавлена.
    /// Меню: Survival Life → Bunker.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string BunkerFolder = PropsFolder + "Bunker/", BunkerScene = "Assets/_Project/Scenes/Bunker_Probe.unity";
        private const string BunkerRoomFolder = "Assets/_Project/Prefabs/Bunker/", BunkerKitPath = "Assets/_Project/Data/Bunker/BunkerKit.asset";

        /// <summary>Сохранить сетку бункера ассетом и поставить на сцену.</summary>
        private static GameObject Put(this BunkerMesh shape, Transform parent, string name, string file, Material material)
        {
            string path = BunkerFolder + file + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = !mesh;
            if (made)
                mesh = new Mesh();
            mesh.name = file;
            shape.Fill(mesh);
            if (made)
                AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            GameObject go = LabModel(parent, name, mesh, material);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b);

        private static Material BunkerMaterial(string file, string texture)
        {
            string path = BunkerFolder + file + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                AssetDatabase.CopyAsset(PropsFolder + "Military/M_Military.mat", path);
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            material.SetTexture("_BaseMap", texture == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
            material.SetFloat("_Snow", 0f);
            material.SetFloat("_Rim", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Survival Life/Bunker/Build Probe Scene (проба бункера)")]
        public static void CreateBunkerProbe()
        {
            BunkerKit kit = BuildBunkerRooms();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var eye = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = eye.GetComponent<Camera>();
            camera.fieldOfView = 22f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Rgb(0.035f, 0.032f, 0.030f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var sun = new GameObject("Front", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38f, -24f, 0f);
            sun.color = Rgb(1f, 0.94f, 0.84f);
            sun.intensity = 0.42f;
            sun.shadows = LightShadows.None;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Rgb(0.35f, 0.36f, 0.38f);
            RenderSettings.fog = false;
            var volume = new GameObject("Look", typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = RegionLookProfile(BunkerFolder + "BunkerLook.asset");
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            BunkerLift lift = BuildBunkerLift();
            BuildBunkerTop(new GameObject("Surface").transform, Reach);
            // Этаж −1 сразу после переезда, слева направо — как на последнем кадре комикса «Переезд в бункер»
            var start = new List<BunkerCell>();
            string[] order = { "storage", "garden", "command", "living", "water", "" };
            for (int i = 0; i < order.Length; i++)
                start.Add(new BunkerCell { floor = 1, place = i + 1, kind = order[i], level = order[i] == "living" ? 1 : 2 });
            var all = new List<BunkerCell>();
            string[][] kinds = // объединённые по две и по три, генераторная всех нужных уровней
            {
                new[] { "storage", "garden", "command", "living", "water", "workshop" },
                new[] { "garden", "garden", "garden", "water", "water", "living" },
                new[] { "generator", "generator", "storage", "living", "living", "living" },
                new[] { "trade", "range", "range", "radio", "infirmary", "infirmary" },
            };
            for (int floor = 1; floor <= kinds.Length; floor++)
                for (int i = 0; i < Places; i++)
                    all.Add(new BunkerCell { floor = floor, place = i + 1, kind = kinds[floor - 1][i], level = Mathf.Min(floor + 1, kit.Levels(kinds[floor - 1][i])) });

            GameObject blob = BunkerBlob(null, "Shade", new Vector2(1.6f, 1.2f), 0.95f, false);
            blob.isStatic = false;
            blob.SetActive(false);
            var probe = new GameObject("Bunker").AddComponent<BunkerProbe>();
            probe.gameObject.AddComponent<BunkerGround>();
            var grid = probe.gameObject.AddComponent<BunkerGrid>();
            grid.SetupInEditor(kit);
            var work = probe.gameObject.AddComponent<BunkerWork>();
            work.SetupInEditor(BunkerNumbers(), grid, probe, AssetDatabase.LoadAssetAtPath<SurvivorSettings>("Assets/_Project/Data/Survivors/SurvivorSettings.asset"), 30f); // проба: час копки за две минуты
            probe.gameObject.AddComponent<BunkerDigFx>().SetupInEditor(probe);
            probe.SetupInEditor(AssetDatabase.LoadAssetAtPath<SurvivorLooks>("Assets/_Project/Data/Survivors/SurvivorLooks.asset"),
                AssetDatabase.FindAssets("Skin_Grandpa t:CharacterSkin").Select(g => AssetDatabase.LoadAssetAtPath<CharacterSkin>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(),
                lift, blob, grid, work, start, all, AssetDatabase.LoadAssetAtPath<SurvivalLife.Items.ItemDatabase>("Assets/_Project/Data/Items/ItemDatabase.asset"),
                AssetDatabase.LoadAssetAtPath<SurvivalLife.Core.LocationDatabase>("Assets/_Project/Data/Locations/LocationDatabase.asset"), AssetDatabase.LoadAssetAtPath<ExpeditionSettings>("Assets/_Project/Data/Survivors/ExpeditionSettings.asset"));
            var view = eye.AddComponent<BunkerView>();
            view.SetupInEditor(probe);
            probe.gameObject.AddComponent<BunkerHud>().SetupInEditor(probe, view);
            BaseSceneBuilder.BuildBunkerCraftWindow(SurvivalLife.UI.MenuUi.CreateCanvas(probe.transform, "BunkerCraft", 40).gameObject);
            var trader = probe.gameObject.AddComponent<TraderController>();
            trader.SetupInEditor(TraderMenu.GetOrCreateSettings(), null);
            trader.SetBunkerInEditor(work);
            probe.SetTraderInEditor(trader, AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_trader.asset"), HeroProgressionMenu.GetOrCreate());
            BaseSceneBuilder.BuildBunkerTraderWindow(SurvivalLife.UI.MenuUi.CreateCanvas(probe.transform, "BunkerTrader", 41).gameObject, trader);
            // Еда, эфир и сигналы — те же, что на ферме; часы без солнца и сезонов
            var clock = probe.gameObject.AddComponent<DayCycle>();
            clock.SetClockInEditor(SurvivorsMenu.GetOrCreateDayCycle());
            var folk = probe.gameObject.AddComponent<SurvivorController>();
            folk.SetupInEditor(null, work.Settings);
            folk.SetBunkerInEditor(work);
            var air = probe.gameObject.AddComponent<RadioBroadcast>();
            air.SetupInEditor(null, folk, null, null);
            air.SetBunkerInEditor(work);
            var signals = probe.gameObject.AddComponent<RadioEventController>();
            signals.SetupInEditor(null, folk, air, RadioEventsMenu.GetOrCreateSettings());
            signals.SetBunkerInEditor(work);
            probe.SetLifeInEditor(clock, folk, air, signals);
            BaseSceneBuilder.BuildBunkerRadioWindow(SurvivalLife.UI.MenuUi.CreateCanvas(probe.transform, "BunkerRadio", 39).gameObject, signals);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, BunkerScene);
            Debug.Log("[Survival Life] Проба бункера: видов комнат " + kit.rooms.Count + ", на этаже −1 клеток " + start.Count + ", на «всей базе» " + all.Count + ".");
        }

        // ---------- Поверхность и лифт ----------

        /// <summary>Поверхность: площадка карьера, башня с красной гермодверью, антенна и небо.</summary>
        private static void BuildBunkerTop(Transform root, float half)
        {
            float far = half + 46f;
            var sky = new BunkerMesh { Cell = 2.5f };
            sky.Light = (p, n) => Color.Lerp(Rgb(0.86f, 0.52f, 0.30f), Rgb(0.20f, 0.27f, 0.38f), Mathf.Clamp01((p.y - 0.5f) / 9f)) * (1f - 0.35f * Mathf.Clamp01(Mathf.Abs(p.x) / far));
            sky.Panel(new Vector3(-far - 20f, -1f, 40f), Vector3.right * (far + 20f) * 2f, Vector3.up * 40f, Vector3.back, Color.white);
            sky.Put(root, "Sky", "Sky", BunkerMaterial("M_BunkerPlain", null));

            var hills = new BunkerMesh { Cell = 2f, Tile = 9f };
            hills.Light = (p, n) => Color.white * (n.y > 0.5f ? 2.3f : Mathf.Lerp(1.5f, 2.2f, Mathf.Clamp01(p.y / 5f)));
            var dice = new System.Random(4);
            for (int step = 0; step < 3; step++) // уступы карьера
                for (float x = -far; x < far; x += 7f)
                {
                    float z = 12f + step * 7f, high = 1.1f + step * 1.35f + (float)dice.NextDouble() * 0.5f;
                    hills.Box(new Vector3(x, -0.5f, z), new Vector3(x + 7.05f, high, z + 7f), Color.Lerp(Rgb(0.86f, 0.70f, 0.54f), Rgb(0.80f, 0.76f, 0.78f), step * 0.5f));
                }
            hills.Panel(new Vector3(-far, 0f, 0f), Vector3.right * far * 2f, Vector3.forward * 12f, Vector3.up, Rgb(0.90f, 0.76f, 0.58f));
            hills.Put(root, "Quarry", "Quarry", BunkerMaterial("M_BunkerRock", JunkGroundFolder + "Earth.png"));

            var head = new BunkerMesh { Tile = 5f };
            head.Light = (p, n) => Color.white * (n.y > 0.5f ? 1.9f : Mathf.Lerp(1.2f, 1.75f, Mathf.Clamp01(p.y / 2.5f))) * (Mathf.Abs(n.x) > 0.5f ? 0.72f : 1f);
            Color concrete = Rgb(0.60f, 0.60f, 0.57f), red = Rgb(0.66f, 0.15f, 0.11f), dark = Rgb(0.20f, 0.20f, 0.21f), yellow = Rgb(0.90f, 0.68f, 0.18f);
            void B(float x0, float y0, float z0, float x1, float y1, float z1, Color c) => head.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), c);
            B(-3.6f, 0f, 1.4f, 3.6f, 3.9f, 5f, concrete);
            B(-3.9f, 3.9f, 1.2f, 3.9f, 4.25f, 5.2f, Rgb(0.50f, 0.50f, 0.48f));
            B(-2.1f, 0f, 1.15f, 2.1f, 3.2f, 1.45f, dark);
            B(-1.85f, 0.06f, 1.02f, -0.03f, 3.0f, 1.2f, red);
            B(0.03f, 0.06f, 1.02f, 1.85f, 3.0f, 1.2f, red);
            foreach (float y in new[] { 0.55f, 1.45f, 2.35f })
                foreach (float x in new[] { -1.72f, 0.16f })
                    B(x, y, 0.92f, x + 1.56f, y + 0.18f, 1.04f, Rgb(0.50f, 0.11f, 0.08f));
            for (int i = 0; i < 7; i++)
                B(-2.1f + i * 0.6f, 3.2f, 1.1f, -1.8f + i * 0.6f, 3.38f, 1.42f, i % 2 == 0 ? yellow : dark);
            B(2.5f, 4.25f, 2.6f, 2.62f, 7.4f, 2.72f, dark);
            foreach (float y in new[] { 5.6f, 6.3f, 6.9f })
                B(2.1f, y, 2.62f, 3.02f, y + 0.07f, 2.70f, dark);
            head.Put(root, "Gatehouse", "Head", BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png"));
            void Yard(string id, float x, float z, float yaw) => PlaceJunkModel(root, id, "Assets/_Project/Art/Models/" + id + ".prefab", new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            foreach (var (id, x, z, yaw) in BunkerYard)
                if (Mathf.Abs(x) < half + 1f)
                    Yard(id, x, z, yaw);
            MilBulb(root, new Vector3(0f, 3.62f, 1.3f), new Vector3(0.9f, 0.2f, 0.2f), MilLampOn);
            MilBulb(root, new Vector3(2.56f, 7.48f, 2.66f), new Vector3(0.2f, 0.2f, 0.2f), MilLampRed);
        }

        /// <summary>Что стоит на площадке у двери: намёк на оборону и хозяйство, пока только вид.</summary>
        private static readonly (string, float, float, float)[] BunkerYard = 
        {
            ("Buildings/turret_1", 6.2f, 3f, 180f), ("Buildings/turret_1", -6.2f, 3f, 180f), ("Props/Sandbags/Bags_A", 8.8f, 1.6f, 180f), ("Props/Sandbags/Bags_B", -8.6f, 1.6f, 180f),
            ("Props/Military/LightTower", 11.5f, 5f, 180f), ("Buildings/truck_1", -13.5f, 5f, 100f), ("Buildings/watchtower_1", 17.5f, 6.5f, 180f), ("Buildings/woodpile_1", -20.5f, 4.5f, 180f),
            ("Props/Hospital/Gabion_A", 23.5f, 2.6f, 180f), ("Props/Sandbags/Bags_Wire", 13.2f, 1.6f, 180f),
        };

        private static BunkerLift BuildBunkerLift()
        {
            var cab = new GameObject("Lift").transform;
            var s = new BunkerMesh { Tile = 3f };
            s.Light = (p, n) => Rgb(1f, 0.92f, 0.76f) * Mathf.Clamp(0.55f + 0.5f / (1f + (new Vector3(0f, 2.45f, 1.6f) - p).sqrMagnitude * 0.25f) + (n.y > 0.5f ? 0.1f : 0f), 0f, 1.1f);
            Color yellow = Rgb(0.88f, 0.64f, 0.18f), steel = Rgb(0.50f, 0.53f, 0.55f), dark = Rgb(0.22f, 0.23f, 0.25f);
            void B(float x0, float y0, float z0, float x1, float y1, float z1, Color c) => s.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), c);
            B(-1.42f, -0.16f, 0.25f, 1.42f, 0f, 2.55f, dark);
            B(-1.42f, 2.6f, 0.25f, 1.42f, 2.76f, 2.55f, yellow);
            B(-1.42f, 0f, 2.45f, 1.42f, 2.6f, 2.55f, steel);
            foreach (float x in new[] { -1.42f, 1.34f })
            {
                B(x, 0f, 0.25f, x + 0.08f, 2.6f, 0.33f, yellow);
                B(x, 0f, 2.37f, x + 0.08f, 2.6f, 2.45f, yellow);
            }
            for (int i = -2; i <= 2; i++) // рёбра задней стенки
                B(i * 0.5f - 0.03f, 0.1f, 2.41f, i * 0.5f + 0.03f, 2.5f, 2.46f, Rgb(0.42f, 0.45f, 0.47f));
            B(-1.3f, 0.95f, 2.34f, 1.3f, 1.02f, 2.40f, yellow);
            B(-0.25f, 2.76f, 1.2f, 0.25f, 2.92f, 1.6f, dark);
            GameObject body = s.Put(cab, "Cab", "LiftCab", BunkerMaterial("M_BunkerPlain", null));
            body.isStatic = false;
            MilBulb(cab, new Vector3(0f, 2.55f, 1.3f), new Vector3(1.0f, 0.07f, 0.4f), MilLampOn);

            var ropes = new GameObject("Cables").transform; // растут вверх от крыши кабины
            ropes.SetParent(cab, false);
            ropes.localPosition = new Vector3(0f, 2.7f, 1.4f);
            foreach (float x in new[] { -0.12f, 0f, 0.12f })
            {
                GameObject rope = CreateBox("Cable", new Vector3(x, 0.5f, 0f), new Vector3(0.035f, 1f, 0.035f), GetOrCreateMaterial("MilLampOff", Color.grey), ropes);
                Object.DestroyImmediate(rope.GetComponent<Collider>());
                rope.isStatic = false;
            }
            var lift = cab.gameObject.AddComponent<BunkerLift>();
            lift.SetupInEditor(Storey, ropes, 0.9f);
            return lift;
        }

        /// <summary>Мягкая тень на полу: цвет и прозрачность в вершинах, шейдер общий с картами.</summary>
        private static GameObject BunkerBlob(Transform parent, string name, Vector2 size, float dark, bool boxy)
        {
            string file = BunkerFolder + (boxy ? "Box_" : "Blob_") + Mathf.RoundToInt(dark * 100f) + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if (!mesh)
            {
                const int sides = 24;
                var points = new List<Vector3> { Vector3.zero };
                var colors = new List<Color> { new Color(0.10f, 0.09f, 0.09f, dark) };
                var triangles = new List<int>();
                foreach (var (radius, share) in boxy ? new[] { (0.36f, 1f), (0.43f, 0.5f), (0.52f, 0f) } : new[] { (0.2f, 0.85f), (0.34f, 0.45f), (0.5f, 0f) })
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides, x = Mathf.Cos(a), z = Mathf.Sin(a);
                        float far = boxy ? radius / Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 6f) + Mathf.Pow(Mathf.Abs(z), 6f), 1f / 6f) : radius; // у мебели тень почти прямоугольная
                        points.Add(new Vector3(x * far, 0f, z * far));
                        colors.Add(new Color(0.10f, 0.09f, 0.09f, dark * share));
                    }
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    triangles.AddRange(new[] { 0, 1 + next, 1 + i });
                    for (int ring = 0; ring < 2; ring++)
                    {
                        int a = 1 + ring * sides, b = a + sides;
                        triangles.AddRange(new[] { a + i, a + next, b + i, a + next, b + next, b + i });
                    }
                }
                mesh = new Mesh { name = "Blob" };
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, file);
            }
            string path = BunkerFolder + "M_BunkerShade.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("SurvivalLife/ContactShade"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.renderQueue = 2600; // после полов: у них очередь позже обычной
            GameObject blob = LabModel(parent, name, mesh, material);
            blob.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            blob.transform.localScale = new Vector3(size.x, 1f, size.y);
            return blob;
        }
    }
}
