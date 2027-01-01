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

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Проба базы в «Карьере-4»: сцена Bunker_Probe с видом сбоку. Комнаты в разрезе стоят рядами вокруг лифта, свет запечён
    /// в цвет вершин (<see cref="BunkerShell"/>), живых ламп по одной на комнату. В игру сцена не входит и в сборку не добавлена.
    /// Меню: Survival Life → Bunker.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string BunkerFolder = PropsFolder + "Bunker/", BunkerScene = "Assets/_Project/Scenes/Bunker_Probe.unity";
        private const float RoomW = 8f, RoomH = 3.5f, RoomD = 4.6f, RoomWall = 0.5f, RoomSlab = 0.7f, LiftHalf = 1.5f, DoorH = 2.45f, DoorZ = 2f;
        private const float RoomStorey = RoomH + RoomSlab;

        private sealed class BunkerRoom
        {
            public string Kind;
            public int Floor, Column;                  // колонка: −1, −2… влево от лифта, 1, 2… вправо
            public float X => Mathf.Sign(Column) * (LiftHalf + RoomWall + RoomW * 0.5f + (Mathf.Abs(Column) - 1) * (RoomW + RoomWall));
            public float Y => -Floor * RoomStorey;
            public bool Last;                          // дальше комнат нет: наружная стена глухая
        }

        /// <summary>Сетка с цветом вершин: свет ламп и тень в углах посчитаны заранее, телефону остаётся только картинка.</summary>
        private sealed class BunkerShell
        {
            private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();
            public System.Func<Vector3, Vector3, Color> Light = (p, n) => Color.white;
            public float Tile = 4f, Cell = 0.4f;

            /// <summary>Прямоугольник от a вдоль u и v, лицом по normal.</summary>
            public void Panel(Vector3 a, Vector3 u, Vector3 v, Vector3 normal, Color tint)
            {
                if (u.sqrMagnitude < 1e-5f || v.sqrMagnitude < 1e-5f)
                    return;
                int nu = Mathf.Max(1, Mathf.CeilToInt(u.magnitude / Cell)), nv = Mathf.Max(1, Mathf.CeilToInt(v.magnitude / Cell)), first = points.Count;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        Vector3 p = a + u * (i / (float)nu) + v * (j / (float)nv);
                        points.Add(p);
                        normals.Add(normal);
                        colors.Add(tint.linear * Light(p, normal));
                        uvs.Add((Mathf.Abs(normal.y) > 0.5f ? new Vector2(p.x, p.z) : Mathf.Abs(normal.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / Tile);
                    }
                bool turn = Vector3.Dot(Vector3.Cross(v, u), normal) < 0f;
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int k = first + j * (nu + 1) + i, up = k + nu + 1;
                        triangles.AddRange(turn ? new[] { k, k + 1, up, k + 1, up + 1, up } : new[] { k, up, k + 1, k + 1, up, up + 1 });
                    }
            }

            /// <summary>Брусок: видны перед, верх, низ и бока.</summary>
            public void Box(Vector3 min, Vector3 max, Color tint)
            {
                Vector3 s = max - min, x = Vector3.right * s.x, y = Vector3.up * s.y, z = Vector3.forward * s.z;
                Panel(min, x, y, Vector3.back, tint);
                Panel(min + y, x, z, Vector3.up, tint);
                Panel(min, x, z, Vector3.down, tint);
                Panel(min, z, y, Vector3.left, tint);
                Panel(min + x, z, y, Vector3.right, tint);
            }

            public GameObject Place(Transform parent, string name, string file, Material material)
            {
                string path = BunkerFolder + file + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool made = !mesh;
                if (made)
                    mesh = new Mesh();
                mesh.Clear();
                mesh.name = file;
                mesh.indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                if (made)
                    AssetDatabase.CreateAsset(mesh, path);
                EditorUtility.SetDirty(mesh);
                GameObject go = LabModel(parent, name, mesh, material);
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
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
            if (!AssetDatabase.IsValidFolder(BunkerFolder.TrimEnd('/')))
                AssetDatabase.CreateFolder(PropsFolder.TrimEnd('/'), "Bunker");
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
            var three = new List<BunkerRoom>
            {
                new BunkerRoom { Kind = "workshop", Floor = 1, Column = -1, Last = true }, new BunkerRoom { Kind = "living", Floor = 1, Column = 1, Last = true },
                new BunkerRoom { Kind = "garden", Floor = 2, Column = -1, Last = true }, new BunkerRoom { Kind = "empty", Floor = 2, Column = 1, Last = true },
            };
            var all = new List<BunkerRoom>();
            string[] kinds = { "workshop", "garden", "living" };
            for (int floor = 1; floor <= 3; floor++)
                foreach (int column in new[] { -3, -2, -1, 1, 2, 3 })
                    all.Add(new BunkerRoom { Kind = kinds[(floor + column + 6) % 3], Floor = floor, Column = column, Last = Mathf.Abs(column) == 3 });
            BunkerProbe.Stage few = BuildBunkerStage("Few", three, 2), whole = BuildBunkerStage("Whole", all, 3);
            whole.root.SetActive(false);

            GameObject blob = BunkerBlob(null, "Shade", new Vector2(1.6f, 1.2f), 0.95f, false);
            blob.isStatic = false;
            blob.SetActive(false);
            var probe = new GameObject("Bunker").AddComponent<BunkerProbe>();
            probe.SetupInEditor(AssetDatabase.LoadAssetAtPath<SurvivorLooks>("Assets/_Project/Data/Survivors/SurvivorLooks.asset"),
                AssetDatabase.FindAssets("Skin_Grandpa t:CharacterSkin").Select(g => AssetDatabase.LoadAssetAtPath<CharacterSkin>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(),
                lift, blob, RoomStorey, few, whole);
            var view = eye.AddComponent<BunkerView>();
            view.SetupInEditor(probe);
            probe.gameObject.AddComponent<BunkerHud>().SetupInEditor(probe, view);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, BunkerScene);
            Debug.Log("[Survival Life] Проба бункера: комнат " + three.Count + " и " + all.Count + ", мест " + few.spots.Count + " и " + whole.spots.Count + ".");
        }

        // ---------- Порода, комнаты, свет ----------

        private static BunkerProbe.Stage BuildBunkerStage(string name, List<BunkerRoom> rooms, int floors)
        {
            var root = new GameObject(name).transform;
            int wide = rooms.Max(r => Mathf.Abs(r.Column));
            float half = LiftHalf + RoomWall + wide * (RoomW + RoomWall), bottom = -floors * RoomStorey - RoomSlab;
            var stage = new BunkerProbe.Stage { root = root.gameObject, view = Rect.MinMaxRect(-half - 1.2f, bottom - 0.9f, half + 1.2f, 5.6f) };
            BuildBunkerRock(root, name, half, bottom);
            BuildBunkerShaft(root, name, floors, bottom);
            BuildBunkerTop(root, name, half);
            var site = new WorksSite { Title = "Бункер", Environment = root, Root = root, Solids = new GameObject("Solids").transform };
            var things = new LabThings(site);
            foreach (BunkerRoom room in rooms)
            {
                var place = new GameObject("Room_" + room.Floor + "_" + room.Column + "_" + room.Kind).transform;
                place.SetParent(root, false);
                place.localPosition = new Vector3(room.X, room.Y, 0f);
                new BunkerFit { Room = room, Place = place, Site = site, Things = things, Stage = stage }.Build(name);
            }
            Object.DestroyImmediate(site.Solids.gameObject);
            return stage;
        }

        /// <summary>Земля вокруг бункера: срез в одной плоскости с комнатами, к краям темнее.</summary>
        private static void BuildBunkerRock(Transform root, string name, float half, float bottom)
        {
            var rock = new BunkerShell { Tile = 7f, Cell = 1.5f };
            float far = half + 46f, deep = bottom - 40f;
            rock.Light = (p, n) =>
            {
                float out2 = Mathf.Max(0f, Mathf.Abs(p.x) - half, bottom - p.y), layer = 1.15f + 0.22f * Mathf.Sin(p.y * 1.7f + Mathf.Sin(p.x * 0.21f) * 1.3f);
                return Color.white * (layer * Mathf.Lerp(0.95f, 0.30f, Mathf.Clamp01(out2 / 9f)));
            };
            Color earth = Rgb(1f, 0.90f, 0.78f);
            void Front(float x0, float y0, float x1, float y1) => rock.Panel(new Vector3(x0, y0, 0f), Vector3.right * (x1 - x0), Vector3.up * (y1 - y0), Vector3.back, earth);
            Front(-far, bottom, -half, 0f);
            Front(half, bottom, far, 0f);
            Front(-far, deep, far, bottom);
            rock.Place(root, "Rock", "Rock_" + name, BunkerMaterial("M_BunkerRock", JunkGroundFolder + "Earth.png"));
        }

        /// <summary>Шахта: задняя стена, направляющие, лестница и номера этажей.</summary>
        private static void BuildBunkerShaft(Transform root, string name, int floors, float bottom)
        {
            var s = new BunkerShell { Tile = 5f };
            s.Light = (p, n) =>
            {
                float lamp = 0f;
                for (int f = 1; f <= floors; f++)
                    lamp += 0.75f / (1f + Mathf.Pow((p.y + f * RoomStorey - 2.9f) / 1.3f, 2f));
                return Color.Lerp(Rgb(0.14f, 0.16f, 0.19f), Rgb(0.72f, 0.66f, 0.56f), Mathf.Clamp01(lamp)) * (Mathf.Abs(n.x) > 0.5f ? 0.8f : 1f);
            };
            Color wall = Rgb(0.44f, 0.46f, 0.47f), steel = Rgb(0.26f, 0.28f, 0.30f), yellow = Rgb(0.94f, 0.70f, 0.20f);
            const float back = 3.0f;
            s.Panel(new Vector3(-LiftHalf, bottom + RoomSlab - 0.22f, back), Vector3.right * LiftHalf * 2f, Vector3.up * (-bottom - RoomSlab + 1.22f), Vector3.back, wall);
            s.Box(new Vector3(-LiftHalf, bottom, 0f), new Vector3(LiftHalf, bottom + RoomSlab - 0.22f, back), Rgb(0.50f, 0.50f, 0.48f));
            foreach (float x in new[] { -1.34f, 1.22f })
                s.Box(new Vector3(x, bottom + RoomSlab, back - 0.16f), new Vector3(x + 0.12f, 0.9f, back - 0.02f), steel);
            for (float y = bottom + RoomSlab + 0.2f; y < 0.6f; y += 0.9f)
                s.Box(new Vector3(-1.34f, y, back - 0.10f), new Vector3(1.34f, y + 0.08f, back - 0.03f), steel);
            for (int f = 1; f <= floors; f++) // номер над кабиной: чёрточка и цифра
            {
                float y = -f * RoomStorey + 3.28f, x = 0.02f;
                void Bar(float x0, float y0, float x1, float y1) => s.Box(new Vector3(x + x0, y + y0, back - 0.22f), new Vector3(x + x1, y + y1, back - 0.17f), yellow);
                Bar(-0.42f, 0.24f, -0.16f, 0.31f);
                foreach (char part in new[] { "", "bc", "abged", "abgcd" }[f])
                    switch (part)
                    {
                        case 'a': Bar(0f, 0.50f, 0.30f, 0.57f); break;
                        case 'b': Bar(0.23f, 0.27f, 0.30f, 0.57f); break;
                        case 'c': Bar(0.23f, 0f, 0.30f, 0.30f); break;
                        case 'd': Bar(0f, 0f, 0.30f, 0.07f); break;
                        case 'e': Bar(0f, 0f, 0.07f, 0.30f); break;
                        case 'g': Bar(0f, 0.25f, 0.30f, 0.32f); break;
                    }
            }
            s.Place(root, "Shaft", "Shaft_" + name, BunkerMaterial("M_BunkerPlain", null));
        }

        /// <summary>Поверхность: площадка карьера, башня с красной гермодверью, антенна и небо.</summary>
        private static void BuildBunkerTop(Transform root, string name, float half)
        {
            float far = half + 46f;
            var sky = new BunkerShell { Cell = 2.5f };
            sky.Light = (p, n) => Color.Lerp(Rgb(0.86f, 0.52f, 0.30f), Rgb(0.20f, 0.27f, 0.38f), Mathf.Clamp01((p.y - 0.5f) / 9f)) * (1f - 0.35f * Mathf.Clamp01(Mathf.Abs(p.x) / far));
            sky.Panel(new Vector3(-far - 20f, -1f, 40f), Vector3.right * (far + 20f) * 2f, Vector3.up * 40f, Vector3.back, Color.white);
            sky.Place(root, "Sky", "Sky_" + name, BunkerMaterial("M_BunkerPlain", null));

            var hills = new BunkerShell { Cell = 2f, Tile = 9f };
            hills.Light = (p, n) => Color.white * (n.y > 0.5f ? 2.3f : Mathf.Lerp(1.5f, 2.2f, Mathf.Clamp01(p.y / 5f)));
            var dice = new System.Random(4);
            for (int step = 0; step < 3; step++) // уступы карьера
                for (float x = -far; x < far; x += 7f)
                {
                    float z = 12f + step * 7f, high = 1.1f + step * 1.35f + (float)dice.NextDouble() * 0.5f;
                    hills.Box(new Vector3(x, -0.5f, z), new Vector3(x + 7.05f, high, z + 7f), Color.Lerp(Rgb(0.86f, 0.70f, 0.54f), Rgb(0.80f, 0.76f, 0.78f), step * 0.5f));
                }
            hills.Panel(new Vector3(-far, 0f, 0f), Vector3.right * far * 2f, Vector3.forward * 12f, Vector3.up, Rgb(0.90f, 0.76f, 0.58f));
            hills.Place(root, "Quarry", "Quarry_" + name, BunkerMaterial("M_BunkerRock", JunkGroundFolder + "Earth.png"));

            var head = new BunkerShell { Tile = 5f };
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
            head.Place(root, "Gatehouse", "Head_" + name, BunkerMaterial("M_BunkerConcrete", LabFolder + "Bunker.png"));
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
            var s = new BunkerShell { Tile = 3f };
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
            GameObject body = s.Place(cab, "Cab", "LiftCab", BunkerMaterial("M_BunkerPlain", null));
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
            lift.SetupInEditor(RoomStorey, ropes, 0.9f);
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
