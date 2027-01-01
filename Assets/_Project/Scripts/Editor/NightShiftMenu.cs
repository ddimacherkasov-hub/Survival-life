using System;
using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Raid → Build Night Shift: щит с ключами, шкафчик Тома, вагоны с номерами и дверью, таблички путей (<see cref="NightShift"/>).
    /// Вагоны — те же модели, что стоят на заводе: дверь отрезана и ездит, за ней проём и пол. Номера и цифры путей — одна картинка wk_numbers.png
    /// (три ряда по два номера, под ними цифры 1, 2, 3); меняешь номер — поменяй и на картинке.
    /// </summary>
    public static partial class NightShiftMenu
    {
        private const string Props = "Assets/_Project/Art/Models/Props/", Works = Props + "Works/", Prefab = "Assets/_Project/Resources/NightShift.prefab";
        private const string Numbers = Works + "wk_numbers.png", NumbersMaterial = Works + "M_wk_numbers.mat", RailMaterial = Props + "OilDepot/M_OD_Box.mat";
        private const float TrackZ = 80f, Floor = 1.3f, Front = -1.53f;
        [NoAutoStaticsCleanup] private static readonly string[] Plates = { "3172", "3127", "3712", "3271", "3217", "3721" }; // по порядку на картинке
        // Вагоны третьего пути слева направо. Ноль зомби — ночная смена
        [NoAutoStaticsCleanup] private static readonly (float x, string kind, string number, int dead)[] Wagons =
        {
            (-109.2f, "B", "3721", 3), (-34.8f, "A", "3217", 3), (-10f, "A", "3271", 2), (27.2f, "A", "3712", 3), (89.2f, "A", "3172", 0), (101.6f, "B", "3127", 4),
        };
        [NoAutoStaticsCleanup] private static readonly (float x, float z, string name)[] Lockers =
        {
            (-88.4f, -223f, "ui.raid.shift_locker_tom"), (-104.2f, -223f, "ui.raid.shift_locker_1"), (-120.4f, -223f, "ui.raid.shift_locker_2"), (-118.5f, -209f, "ui.raid.shift_locker_3"),
        };

        [MenuItem("Survival Life/Raid/Build Night Shift")]
        public static void Build()
        {
            PrototypeSceneBuilder.BuildLastingGifts();
            foreach (string icon in new[] { "key", "talk", "wagon", "battery", "truck" })
            {
                PrototypeSceneBuilder.EventIcon("Assets/_Project/Resources/UI/MapIcons/" + icon + ".png");
            }
            var root = new GameObject("NightShift");
            var shift = root.AddComponent<NightShift>();
            BuildOffice(root.transform, shift);
            BuildTrack(root.transform, shift);
            BuildCamp(root.transform, shift);
            BuildBattery(root.transform, shift);
            BuildGateRoad(shift);
            BuildHomeRun();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Works] «Ночная смена» собрана");
        }

        // ---------- Проходная ----------

        private static void BuildOffice(Transform root, NightShift shift)
        {
            Transform office = Child(root, "Office", Vector3.zero);
            Material wood = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftBoard", new Color(0.50f, 0.34f, 0.20f)), frame = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftFrame", new Color(0.27f, 0.18f, 0.11f)),
                steel = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftHook", new Color(0.62f, 0.63f, 0.60f)), dark = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftDark", new Color(0.06f, 0.07f, 0.09f)),
                tag = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftTag", new Color(0.86f, 0.24f, 0.16f));
            // Шкаф для ключей между дверью и шкафчиком, глубже книжной полки: пустые крючки и одна связка
            Transform board = Child(office, "KeyBoard", new Vector3(-107.1f, 1.5f, -222.78f));
            Box(board, "Back", new Vector3(0f, 0f, 0.27f), new Vector3(1.7f, 1.05f, 0.56f), wood);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(board, "Edge", new Vector3(side * 0.86f, 0f, 0.24f), new Vector3(0.08f, 1.15f, 0.64f), frame);
                Box(board, "Edge", new Vector3(0f, side * 0.54f, 0.24f), new Vector3(1.8f, 0.08f, 0.64f), frame);
            }
            for (int i = 0; i < 8; i++)
            {
                Box(board, "Hook", new Vector3(-0.6f + 0.4f * (i % 4), i < 4 ? 0.3f : -0.12f, -0.07f), new Vector3(0.045f, 0.045f, 0.12f), steel);
            }
            Transform bunch = Child(office, "TomKeys", board.position + new Vector3(0.2f, 0.28f, -0.17f));
            Ring(bunch, steel);
            var key = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "StashLoot/StashKey.prefab");
            for (int i = 0; i < 3; i++)
            {
                // Ключ в модели стоит головкой вверх: вешаем за головку, каждый под своим углом
                Transform hang = Child(bunch, "Key_" + i, bunch.position + new Vector3(0f, -0.13f, -0.02f - 0.03f * i));
                var model = (GameObject)PrefabUtility.InstantiatePrefab(key, hang);
                model.transform.localScale *= 0.72f;
                model.transform.localPosition = new Vector3(0.03f, -0.74f, 0f);
                hang.localRotation = Quaternion.Euler(0f, 0f, (i - 1) * 24f);
                foreach (Collider solid in model.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(solid);
                }
                foreach (Transform glow in model.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Glow").ToList())
                {
                    glow.gameObject.SetActive(i == 1);
                }
            }
            Box(bunch, "Tag", new Vector3(0.3f, -0.34f, -0.1f), new Vector3(0.2f, 0.28f, 0.03f), tag);

            // Шкафчик Тома, крайний слева: на модели уже есть распахнутая дверца, её зеркальная копия закрывает и открывает его
            var (x, z, _) = Lockers[0];
            Transform tom = Child(office, "TomLocker", new Vector3(x, 0f, z));
            (Mesh leafMesh, Material blue, Vector3 along, float height) = LockerLeaf();
            const float left = -1.21f, right = -0.63f, face = -0.36f, middle = (left + right) * 0.5f;
            Transform leaf = Child(tom, "Leaf", tom.position + new Vector3(right, 0f, face - 0.03f));
            leaf.gameObject.AddComponent<MeshFilter>().sharedMesh = leafMesh;
            leaf.gameObject.AddComponent<MeshRenderer>().sharedMaterial = blue;
            leaf.localRotation = Quaternion.FromToRotation(along, Vector3.left); // закрыта; распахнутая стоит ровно
            Transform inside = Child(tom, "Inside", tom.position);
            Box(inside, "Dark", new Vector3(middle, 0.1f + height * 0.5f, face), new Vector3(right - left - 0.06f, height - 0.06f, 0.01f), dark);
            Box(inside, "Shelf", new Vector3(middle, 1.02f, face - 0.03f), new Vector3(right - left - 0.06f, 0.04f, 0.07f), steel);
            var page = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Works + "works_log.fbx"), inside);
            page.transform.localPosition = new Vector3(middle, 1.38f, face - 0.2f);
            page.transform.localRotation = Quaternion.Euler(-78f, 0f, 0f) * page.transform.localRotation;
            HoldSpot spot = tom.gameObject.AddComponent<HoldSpot>().SetupInEditor(2f, 1.7f, 2.6f, 0f, false, 2.5f, "", "", new Vector3(middle, 0f, face - 1f));
            shift.SetupOfficeInEditor(bunch, Lockers.Select(l => new NightShift.Locker { place = new Vector3(l.x, 0f, l.z - 1f), nameKey = l.name }).ToArray(), spot, leaf, inside.gameObject);
        }

        private static void Ring(Transform root, Material steel)
        {
            const int parts = 14;
            for (int i = 0; i < parts; i++)
            {
                float a = i * Mathf.PI * 2f / parts;
                Transform bit = Box(root, "Ring", new Vector3(Mathf.Sin(a) * 0.15f, Mathf.Cos(a) * 0.15f - 0.13f, 0f), new Vector3(0.075f, 0.028f, 0.028f), steel);
                bit.localRotation = Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
            }
        }

        /// <summary>Распахнутая дверца шкафчика, зеркально: петля справа, чтобы она не закрывала лист. Третье — куда она смотрит от петли.</summary>
        private static (Mesh, Material, Vector3, float) LockerLeaf()
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Works + "Locker.prefab"));
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            var view = (MeshRenderer)source.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            List<Corner[]> door = Pieces(Read(view)).Where(p => Box(p).min.z < -0.42f && Box(p).min.y > 0.05f).SelectMany(p => p).ToList();
            Bounds box = Box(door);
            List<Vector3> points = door.SelectMany(f => f).Select(c => c.at).ToList();
            Vector3 Middle(Func<Vector3, bool> which) => points.Where(which).Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Count(which);
            Vector3 hinge = Middle(p => p.z > box.max.z - 0.05f), tip = Middle(p => p.z < box.min.z + 0.05f);
            hinge.y = tip.y = 0f;
            Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            var mesh = new List<Corner>();
            door.ForEach(f => mesh.AddRange(f.Reverse().Select(c => new Corner { at = Flip(c.at - hinge), normal = Flip(c.normal), uv = c.uv, color = c.color })));
            Mesh leaf = Save(mesh, Vector3.zero, Works + "WkLockerLeaf.asset");
            Material paint = view.sharedMaterial;
            Object.DestroyImmediate(source);
            Debug.Log("[Works] Дверца: " + door.Count + " граней, " + box.min.ToString("0.00") + " — " + box.max.ToString("0.00") + ", длина " + (tip - hinge).magnitude.ToString("0.00"));
            return (leaf, paint, Flip(tip - hinge).normalized, box.size.y);
        }

        // ---------- Третий путь ----------

        private static void BuildTrack(Transform root, NightShift shift)
        {
            Transform track = Child(root, "Track", Vector3.zero);
            Material rail = AssetDatabase.LoadAssetAtPath<Material>(RailMaterial), paint = NumbersPaint();
            List<Corner[]> plank = null;
            (Mesh body, Mesh door) b = Cut("B", new Rect(-1.06f, 1.37f, 2.12f, 2.09f), ref plank), a = Cut("A", new Rect(-0.91f, 1.37f, 2.1f, 2.09f), ref plank);
            var all = new List<NightShift.Wagon>();
            foreach (var (x, kind, number, dead) in Wagons)
            {
                Transform wagon = Child(track, "Wagon_" + number, new Vector3(x, 0f, TrackZ));
                View(wagon, "Body", kind == "A" ? a.body : b.body, rail);
                Transform door = View(wagon, "Door", kind == "A" ? a.door : b.door, rail);
                Rect plate = PlateRect(Array.IndexOf(Plates, number));
                foreach (var (side, wide) in new[] { (-3.05f, 1.5f), (4.24f, 1.34f) }) // правая уже: до неё доезжает дверь
                {
                    Quad(wagon, "Number", new Vector3(side, 2.25f, Front), new Vector2(wide, wide * 0.443f), 0f, paint, plate, number + (side < 0f ? "_left" : "_right"));
                }
                HoldSpot spot = wagon.gameObject.AddComponent<HoldSpot>().SetupInEditor(2.5f, 1.9f, 2.8f, 0f, false, 3.9f, "", "", new Vector3(0.1f, 0f, -2.9f));
                all.Add(new NightShift.Wagon { number = number, spot = spot, door = door, dead = dead });
            }
            Material post = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftPost", new Color(0.33f, 0.34f, 0.34f));
            Transform third = null;
            foreach (float x in new[] { -56f, 5f, 63f })
            {
                for (int i = 0; i < 3; i++)
                {
                    Transform sign = Child(track, "Track_" + (i + 1), new Vector3(x + 1.8f, 0f, TrackZ - 2.5f - (2 - i) * 12f));
                    Box(sign, "Post", new Vector3(0f, 1f, 0f), new Vector3(0.1f, 2f, 0.1f), post);
                    Quad(sign, "Digit", new Vector3(-0.05f, 1.95f, -0.05f), new Vector2(0.84f, 1.1f), 45f, paint, DigitRect(i), "digit" + (i + 1));
                    if (i == 2 && x > 60f)
                    {
                        third = sign;
                    }
                }
            }

            var lamp = new GameObject("ShiftLamp");
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0.45f, Floor + 0.02f, -1.2f);
            Material iron = PrototypeSceneBuilder.GetOrCreateMaterial("ShiftIron", new Color(0.20f, 0.20f, 0.21f)), fire = PrototypeSceneBuilder.GetOrCreateUnlitMaterial("ShiftFire", new Color(1f, 0.80f, 0.42f));
            Box(lamp.transform, "Foot", new Vector3(0f, 0.05f, 0f), new Vector3(0.22f, 0.1f, 0.22f), iron);
            Box(lamp.transform, "Glass", new Vector3(0f, 0.2f, 0f), new Vector3(0.14f, 0.2f, 0.14f), fire);
            Box(lamp.transform, "Cap", new Vector3(0f, 0.33f, 0f), new Vector3(0.2f, 0.06f, 0.2f), iron);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp.transform, false);
            light.transform.localPosition = new Vector3(-0.3f, 0.9f, -0.3f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.range = 5f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            shift.SetupTrackInEditor(third, all.ToArray(), AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Worker.prefab"),
                new[] { new Vector3(-2.1f, 0f, -3.2f), new Vector3(2.5f, 0f, -3.3f), new Vector3(0.2f, 0f, -4.9f), new Vector3(-3.4f, 0f, -4.4f) },
                // Проём виден наискосок: чем глубже человек, тем правее его сажать
                new[]
                {
                    new NightShift.Worker { look = "Helen", at = new Vector3(-0.42f, 0f, -1.4f), yaw = 200f },
                    new NightShift.Worker { look = "Earl", at = new Vector3(1.05f, 0f, -0.75f), yaw = 215f, sits = true },
                    new NightShift.Worker { look = "Tina", at = new Vector3(1.85f, 0f, -0.7f), yaw = 235f, sits = true },
                    new NightShift.Worker { look = "Ted", at = new Vector3(1.75f, 0f, 0.15f), yaw = 210f, sits = true },
                }, lamp, SurvivorsMenu.GetOrCreateLooks());
        }

        private static Material NumbersPaint()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(NumbersMaterial);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(RailMaterial)) { name = "M_wk_numbers" };
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Numbers));
                AssetDatabase.CreateAsset(material, NumbersMaterial);
            }
            return material;
        }

        // Картинка 1024 × 1024: номера 512 × 226, цифры 256 × 340
        private static Rect PlateRect(int i) => new Rect((i % 2) * 0.5f, 1f - (i / 2 + 1) * 226f / 1024f, 0.5f, 226f / 1024f);
        private static Rect DigitRect(int i) => new Rect(i * 0.25f, 1f - (678f + 340f) / 1024f, 0.25f, 340f / 1024f);

        /// <summary>
        /// Вагон с проёмом вместо двери и дверь отдельно. Закрашенные полоски вместо номеров убраны, направляющая двери длиннее, внутри — пол из досок.
        /// </summary>
        private static (Mesh, Mesh) Cut(string kind, Rect hole, ref List<Corner[]> plank)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Props + "OilDepot/Boxcar_" + kind + ".prefab"));
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            LOD[] lods = source.GetComponent<LODGroup>().GetLODs();
            List<List<Corner[]>> pieces = Pieces(Read((MeshRenderer)lods[lods.Length - 1].renderers[0]));
            Object.DestroyImmediate(source);
            List<Corner> body = new List<Corner>(), door = new List<Corner>();
            List<Bounds> plates = pieces.Select(Box).Where(b => b.max.z < -1.45f && b.size.x > 0.55f && b.size.x < 0.85f && b.size.y > 0.35f && b.size.y < 0.55f && Mathf.Abs(b.center.x) > 2f && b.max.y < 2.9f).ToList();
            foreach (List<Corner[]> piece in pieces)
            {
                Bounds box = Box(piece);
                if (box.max.z < -1.3f && plates.Exists(p => Inside(p, box)))
                {
                    continue;
                }
                bool front = box.max.z < -1.36f;
                if (front && box.min.x > hole.xMin - 0.25f && box.max.x < hole.xMax + 0.45f && box.min.y > 1.34f && box.max.y < 3.5f)
                {
                    piece.ForEach(door.AddRange);
                    continue;
                }
                bool rail = front && box.size.x > 3.8f && box.size.x < 4.2f;
                foreach (Corner[] face in piece)
                {
                    if (rail)
                    {
                        body.AddRange(face.Select(c => c.at.x > 2f ? c.Moved(Vector3.right * 1f) : c));
                    }
                    else if (face.All(c => c.at.z < -1.2f && c.at.z > -1.5f) && !front)
                    {
                        Clip(face, hole, body);
                    }
                    else
                    {
                        body.AddRange(face);
                    }
                }
            }
            plank ??= pieces.Where(p => Box(p).min.y > 3.6f && Box(p).size.x > 8f && Box(p).size.z < 0.6f).OrderBy(p => Box(p).size.z).First(); // доска с крыши: из таких же кладём пол
            Bounds board = Box(plank);
            Debug.Log("[Works] Доска пола " + board.size.ToString("0.00") + ", граней " + plank.Count);
            for (float z = -1.3f; z < 1.1f; z += board.size.z + 0.02f)
            {
                var to = new Vector3(0f, Floor - board.max.y, z - board.min.z);
                plank.ForEach(f => body.AddRange(f.Select(c => c.Moved(to))));
            }
            return (Save(body, Vector3.zero, Works + "WkWagon" + kind + "_Body.asset"), Save(door, Vector3.zero, Works + "WkWagon" + kind + "_Door.asset"));
        }

        private static bool Inside(Bounds big, Bounds small) => small.min.x > big.min.x - 0.01f && small.max.x < big.max.x + 0.01f && small.min.y > big.min.y - 0.01f && small.max.y < big.max.y + 0.01f;

        /// <summary>Грань без прямоугольника двери: что слева, справа, ниже и выше него.</summary>
        private static void Clip(Corner[] face, Rect hole, List<Corner> into)
        {
            List<Corner> rest = face.ToList();
            void Cutoff(Func<Vector3, float> side) // side > 0 — снаружи
            {
                List<Corner> outer = Half(rest, side), inner = Half(rest, p => -side(p));
                Fan(outer, into);
                rest = inner;
            }
            Cutoff(p => hole.xMin - p.x);
            Cutoff(p => p.x - hole.xMax);
            Cutoff(p => hole.yMin - p.y);
            Cutoff(p => p.y - hole.yMax);
        }

        private static List<Corner> Half(List<Corner> shape, Func<Vector3, float> side)
        {
            var result = new List<Corner>();
            for (int i = 0; i < shape.Count; i++)
            {
                Corner a = shape[i], b = shape[(i + 1) % shape.Count];
                float from = side(a.at), to = side(b.at);
                if (from >= 0f)
                {
                    result.Add(a);
                }
                if (from > 0f && to < 0f || from < 0f && to > 0f)
                {
                    result.Add(Corner.Mix(a, b, from / (from - to)));
                }
            }
            return result;
        }

        private static void Fan(List<Corner> shape, List<Corner> into)
        {
            for (int i = 2; i < shape.Count; i++)
            {
                into.AddRange(new[] { shape[0], shape[i - 1], shape[i] });
            }
        }

        // ---------- Сетка ----------

        private struct Corner
        {
            public Vector3 at, normal;
            public Vector2 uv;
            public Color color;

            public Corner Moved(Vector3 by) => new Corner { at = at + by, normal = normal, uv = uv, color = color };
            public static Corner Mix(Corner a, Corner b, float t) => new Corner
            {
                at = Vector3.Lerp(a.at, b.at, t), normal = Vector3.Lerp(a.normal, b.normal, t), uv = Vector2.Lerp(a.uv, b.uv, t), color = Color.Lerp(a.color, b.color, t),
            };
        }

        private static List<Corner> Read(MeshRenderer view)
        {
            Mesh mesh = view.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 to = view.transform.localToWorldMatrix;
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Color[] colors = mesh.colors;
            return mesh.triangles.Select(i => new Corner
            {
                at = to.MultiplyPoint3x4(points[i]), normal = to.MultiplyVector(normals[i]).normalized, uv = uvs[i], color = colors.Length > 0 ? colors[i] : Color.white,
            }).ToList();
        }

        private static IEnumerable<Corner[]> Faces(List<Corner> all)
        {
            for (int i = 0; i < all.Count; i += 3)
            {
                yield return new[] { all[i], all[i + 1], all[i + 2] };
            }
        }

        private static float Area(Corner[] f) => Vector3.Cross(f[1].at - f[0].at, f[2].at - f[0].at).magnitude * 0.5f;

        private static Bounds Box(List<Corner[]> piece)
        {
            var box = new Bounds(piece[0][0].at, Vector3.zero);
            piece.ForEach(f => Array.ForEach(f, c => box.Encapsulate(c.at)));
            return box;
        }

        /// <summary>Куски модели, которые не касаются друг друга.</summary>
        private static List<List<Corner[]>> Pieces(List<Corner> all)
        {
            var ids = new Dictionary<Vector3Int, int>();
            var parent = new List<int>();
            int Root(int i)
            {
                while (parent[i] != i)
                {
                    i = parent[i] = parent[parent[i]];
                }
                return i;
            }
            int Id(Corner c)
            {
                Vector3Int key = Vector3Int.RoundToInt(c.at * 1000f);
                if (!ids.TryGetValue(key, out int id))
                {
                    ids[key] = id = parent.Count;
                    parent.Add(id);
                }
                return id;
            }
            List<Corner[]> faces = Faces(all).ToList();
            foreach (Corner[] f in faces)
            {
                int first = Root(Id(f[0]));
                parent[Root(Id(f[1]))] = first;
                parent[Root(Id(f[2]))] = Root(first);
            }
            return faces.GroupBy(f => Root(Id(f[0]))).Select(g => g.ToList()).ToList();
        }

        private static Mesh Save(List<Corner> all, Vector3 pivot, string path)
        {
            var map = new Dictionary<Corner, int>();
            var order = new List<Corner>();
            var faces = new List<int>();
            foreach (Corner corner in all)
            {
                if (!map.TryGetValue(corner, out int at))
                {
                    map[corner] = at = order.Count;
                    order.Add(corner);
                }
                faces.Add(at);
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            mesh = created ? new Mesh() : mesh;
            mesh.Clear();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            mesh.SetVertices(order.Select(c => c.at - pivot).ToList());
            mesh.SetNormals(order.Select(c => c.normal.normalized).ToList());
            mesh.SetUVs(0, order.Select(c => c.uv).ToList());
            mesh.SetColors(order.Select(c => c.color).ToList());
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void Quad(Transform root, string name, Vector3 at, Vector2 size, float yaw, Material material, Rect uv, string mesh)
        {
            float w = size.x * 0.5f, h = size.y * 0.5f;
            Corner At(float x, float y) => new Corner
            {
                at = new Vector3(x * w, y * h, 0f), normal = Vector3.back, color = Color.white,
                uv = new Vector2(x < 0f ? uv.xMin + 0.002f : uv.xMax - 0.002f, y < 0f ? uv.yMin + 0.002f : uv.yMax - 0.002f),
            };
            Transform quad = View(root, name, Save(new List<Corner> { At(-1, -1), At(-1, 1), At(1, 1), At(-1, -1), At(1, 1), At(1, -1) }, Vector3.zero, Works + "Numbers/wk_" + mesh + ".asset"), material);
            quad.localPosition = at;
            quad.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static Transform View(Transform root, string name, Mesh mesh, Material material)
        {
            Transform part = Child(root, name, root.position);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static Transform Child(Transform root, string name, Vector3 at)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(root, false);
            child.position = at;
            return child;
        }

        private static Transform Box(Transform root, string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject box = PrototypeSceneBuilder.CreateBox(name, at, size, material, root);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.isStatic = false;
            return box.transform;
        }
    }
}
