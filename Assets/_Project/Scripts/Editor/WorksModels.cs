using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кирпичики Промышленного района: префабы моделей из Art/Models/Props/Works (Works_LOD0/1.fbx, раскраска Works.png) и помощник
    /// <see cref="WorksSite"/>, который ставит модель сразу вместе с коллайдером и следит, чтобы предметы не влезали друг в друга.
    /// Саму карту собирает IndustrialLocation.cs, землю и свет — IndustrialGround.cs, эффекты — WorksEffects.cs.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string Wk = "Works/", WorksFolder = PropsFolder + Wk;

        [MenuItem("Survival Life/Models/Build Works Props")]
        public static void BuildWorksProps() => BuildPropKit("Works");

        /// <summary>Префабы набора: Props/&lt;имя&gt;/&lt;имя&gt;_LOD0/1.fbx с общей раскраской &lt;имя&gt;.png.</summary>
        private static void BuildPropKit(string kit)
        {
            string folder = PropsFolder + kit + "/", sheet = folder + kit + ".png", materialPath = folder + "M_" + kit + ".mat";
            var texture = (TextureImporter)AssetImporter.GetAtPath(sheet);
            if (texture.maxTextureSize != 2048 || texture.wrapMode != TextureWrapMode.Clamp)
            {
                texture.maxTextureSize = 2048;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 4;
                texture.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                AssetDatabase.CopyAsset(PropsFolder + "Base/M_Base.mat", materialPath);
                material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sheet));
            EditorUtility.SetDirty(material);

            var parts = new Dictionary<string, MeshFilter>[2];
            for (int i = 0; i < 2; i++)
            {
                string path = folder + kit + "_LOD" + i + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.SaveAndReimport();
                }
                parts[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.sharedMesh.name);
            }
            int built = 0;
            foreach (string id in parts[0].Keys.Select(k => k.Substring(0, k.Length - 3)))
            {
                var root = new GameObject(id);
                var lods = new LOD[2];
                for (int i = 0; i < 2; i++)
                {
                    MeshFilter source = parts[i][id + "_L" + i];
                    var go = new GameObject(id + "_L" + i, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(root.transform, false);
                    go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * source.transform.localRotation; // лицо модели — +Z, как у остальных
                    go.transform.localScale = source.transform.localScale;
                    go.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    go.GetComponent<MeshRenderer>().sharedMaterial = material;
                    lods[i] = new LOD(i == 0 ? 0.05f : 0.003f, new Renderer[] { go.GetComponent<MeshRenderer>() });
                }
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.RecalculateBounds();
                MarkStatic(root);
                PrefabUtility.SaveAsPrefabAsset(root, folder + id + ".prefab");
                Object.DestroyImmediate(root);
                built++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] " + kit + ": моделей " + built + ".");
        }

        /// <summary>
        /// Твёрдые части модели: x, y — место в осях исходника (перед смотрит в −y), размеры и высота. null — коробка по самой модели,
        /// пусто — без коллайдера (под этим ходят).
        /// </summary>
        private static (float x, float y, float sx, float sy, float height)[] WorksSolid(string id)
        {
            var none = new (float, float, float, float, float)[0];
            (float, float, float, float, float)[] One(float sx, float sy, float h, float x = 0f, float y = 0f) => new[] { (x, y, sx, sy, h) };
            switch (id)
            {
                case Wk + "CraneBeam":
                case Wk + "CraneRail":
                case Wk + "WkGate":
                case Wk + "WkGateS":
                case "Treatment/Hatch":
                case "OilDepot/Track":
                case "Quarry/Laundry_A": return none;
                case Wk + "Column": return One(0.95f, 0.95f, 5f);
                case Wk + "PipeSpill": return One(5f, 0.9f, 1.5f);
                case Wk + "Drums": return One(1.6f, 1.3f, 1.1f, -0.15f, 0.1f);
                case Wk + "ToxSign": return One(0.5f, 0.3f, 2f);
                case Wk + "Welder": return One(1.7f, 0.9f, 1.4f, 0.05f, 0f);
                case Wk + "Mixer": return One(1.5f, 1.5f, 2.6f);
                case Wk + "Duct": return One(3.4f, 1f, 1f);
                case Wk + "Cabinets": return One(2.5f, 0.85f, 2.1f);
                case Wk + "Furnace": return new[] { (0f, 0f, 3.7f, 2.4f, 5f), (0f, 0f, 2.4f, 3.7f, 5f), (0f, -2.1f, 1f, 0.9f, 0.9f) };
                case Wk + "Slag": return One(3.2f, 2.3f, 1.1f);
                case Wk + "CoFlag": return One(0.7f, 0.7f, 2.2f);
                case Wk + "Totem": return One(0.6f, 0.6f, 2.2f);
                case Wk + "CageLamp": return One(0.42f, 0.42f, 2.4f);
                case Wk + "WkLight":
                case Wk + "WkLightX": return One(0.6f, 0.6f, 3f);
                case Wk + "Stack": return One(4.2f, 4.2f, 8f);
                case Wk + "Portal": return new[] { (-4.2f, 0f, 1f, 1f, 3f), (4.2f, 0f, 1f, 1f, 3f) };
                case Wk + "Reactor":
                case Wk + "ReactorX": return new[] { (0f, 0f, 2.8f, 1.8f, 5f), (0f, 0f, 1.8f, 2.8f, 5f) };
                case "OilDepot/LampMast": return One(0.55f, 0.55f, 2f);
                case "OilDepot/FirePoint": return One(2f, 0.8f, 2f, 0f, -0.25f);
                case "Quarry/Watchtower": return new[] { (-1.5f, -1.5f, 0.45f, 0.45f, 4f), (1.5f, -1.5f, 0.45f, 0.45f, 4f), (-1.5f, 1.5f, 0.45f, 0.45f, 4f), (1.5f, 1.5f, 0.45f, 0.45f, 4f) };
                case "Quarry/Searchlight": return One(0.6f, 0.6f, 3f);
                case "Hospital/Tent_Open": return new[] { (0f, 4f, 7.8f, 0.4f, 2.6f), (-3.85f, 0f, 0.3f, 8f, 2.2f), (3.85f, 0f, 0.3f, 8f, 2.2f) };
                case "Hospital/Tent_Closed": return One(7.8f, 8.3f, 3f);
                case "OilDepot/Boxcar_OS":
                    return new[]
                    {
                        (0f, 0f, 10f, 2.8f, 0.22f), (0f, 1.4f, 10f, 0.3f, 3.3f), (-2.55f, -1.4f, 4.9f, 0.3f, 3.3f), (-4.9f, 0f, 0.3f, 2.8f, 3.3f),
                        (4.9f, 0f, 0.3f, 2.8f, 3.3f), (4.3f, -1.4f, 1.4f, 0.3f, 0.9f),
                    };
                case "JunkOffice/Campfire": return One(1.1f, 1.1f, 0.5f);
                case "SalvageCars/Stack":
                case "SalvageCars/StackSea":
                case "SalvageCars/StackGold": return null;
            }
            if (id.StartsWith(Ml))
                return MilitarySolid(id.Substring(Ml.Length));
            if (id == MilTruck)
                return new[] { (0f, 0f, 2.75f, 7.2f, 3.2f) };
            if (id == MilApc)
                return new[] { (0f, 0f, 3.2f, 7.4f, 2.5f) };
            if (id.StartsWith("Quarry/Gravel"))
                return new[] { (0f, 0f, 5.6f, 3.6f, 1.5f), (0f, 0f, 3.6f, 5.4f, 1.5f) };
            return id.StartsWith("Quarry/") ? QuarrySolid(id.Substring(7)) : null;
        }

        /// <summary>Площадка, на которую ставят модели: место занято — видно сразу, при сборке, а не в игре.</summary>
        private sealed class WorksSite
        {
            public Transform Environment, Root, Solids;
            public EnvContext Ctx;
            public readonly Counter Crates = new Counter();
            public readonly List<(string id, Rect area)> Taken = new List<(string, Rect)>();
            public NightLamps Night;
            public readonly List<Rect> Free = new List<Rect>();          // дороги и проходы: сюда россыпь не ставить
            public readonly List<Rect> Rooms = new List<Rect>();          // полы под крышей: дождя нет
            public readonly List<ToxicPuddle> Puddles = new List<ToxicPuddle>();
            public PlaceEffects Effects;
            public Material Grey;
            public string Title = "Завод";
            public float HalfWidth = IndHalfWidth;
            public Rect[] Closed = IndRooms;                             // здания: свет ламп не проходит сквозь их стены
            public int Clashes;
            public bool Indoors;                                         // россыпь ставится внутри цеха
            private readonly Dictionary<string, Bounds> sizes = new Dictionary<string, Bounds>();
            private readonly List<Vector3> posts = new List<Vector3>();

            /// <summary>Размер модели в её собственных осях.</summary>
            public Bounds Size(string id)
            {
                if (sizes.TryGetValue(id, out Bounds known))
                    return known;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + id + ".prefab");
                if (!prefab)
                    throw new System.InvalidOperationException("Нет модели " + id);
                var group = prefab.GetComponentInChildren<LODGroup>();
                Renderer[] parts = group ? group.GetLODs()[0].renderers : prefab.GetComponentsInChildren<Renderer>();
                bool any = false;
                Bounds all = default;
                foreach (MeshFilter filter in parts.Where(p => p).Select(p => p.GetComponent<MeshFilter>()).Where(f => f && f.sharedMesh))
                {
                    Matrix4x4 to = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    Bounds b = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 p = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                        if (any) all.Encapsulate(p);
                        else all = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                }
                sizes[id] = all;
                return all;
            }

            private List<(Vector3 centre, Vector3 size)> Parts(string id, Vector3 scale)
            {
                var solid = WorksSolid(id);
                var result = new List<(Vector3, Vector3)>();
                if (solid == null)
                {
                    Bounds b = Size(id);
                    float height = Mathf.Min(b.max.y, 6f) * scale.y;
                    result.Add((new Vector3(b.center.x * scale.x, height * 0.5f, b.center.z * scale.z), new Vector3(b.size.x * 0.93f * scale.x, height, b.size.z * 0.93f * scale.z)));
                }
                else
                    foreach (var (x, y, sx, sy, height) in solid)
                        result.Add((new Vector3(-x * scale.x, height * 0.5f * scale.y, -y * scale.z), new Vector3(sx * scale.x, height * scale.y, sy * scale.z)));
                return result;
            }

            private static Rect Cover(Vector3 centre, Vector3 size, float yaw)
            {
                float c = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), s = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
                float w = size.x * c + size.z * s, d = size.x * s + size.z * c;
                return new Rect(centre.x - w * 0.5f, centre.z - d * 0.5f, w, d);
            }

            /// <summary>Сколько места модель займёт здесь.</summary>
            public List<Rect> Footprint(string id, float x, float z, float yaw, float scale = 1f) =>
                Parts(id, Vector3.one * scale).Select(p => Cover(new Vector3(x, 0f, z) + Quaternion.Euler(0f, yaw, 0f) * p.centre, p.size, yaw)).ToList();

            /// <summary>Модель и её коллайдеры. yaw 180 — лицом к камере (на юг).</summary>
            private Transform barrels;

            /// <summary>Красная бочка взрывается, как на Нефтебазе: выглядит так же — и ведёт себя так же.</summary>
            private GameObject Barrel(string id, Vector3 at, Quaternion turn)
            {
                Transform parent = barrels != null ? barrels : barrels = JunkDistrict(Environment, "Barrels");
                CreateFuelBarrel(parent, "Barrel", at, GetOrCreateMaterial("Oil_Barrel", new Color(0.75f, 0.15f, 0.10f)),
                    GetOrCreateMaterial("Explosion", new Color(1.00f, 0.55f, 0.15f)), GetOrCreateMaterial("Hazard", Color.white));
                Transform barrel = parent.GetChild(parent.childCount - 1);
                OilInside(barrel, id, at, turn, false);
                Take(id, new Rect(at.x - 0.6f, at.z - 0.6f, 1.2f, 1.2f));
                return barrel.gameObject;
            }

            public GameObject Put(string id, float x, float z, float yaw = 180f, float scale = 1f, float y = 0f)
            {
                var at = new Vector3(x, y, z);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                if (id.StartsWith("OilDepot/Barrel_"))
                    return Barrel(id, at, turn);
                GameObject model = Oil(Root, id, at, turn, Vector3.one * scale);
                foreach (var (centre, size) in Parts(id, Vector3.one * scale))
                {
                    HospSupport(Solids, at + turn * centre, size, yaw);
                    if (y < 0.5f)
                        Take(id, Cover(at + turn * centre, size, yaw));
                }
                return model;
            }

            public void All(string id, float yaw, params (float x, float z)[] places)
            {
                foreach (var (x, z) in places)
                    Put(id, x, z, yaw);
            }

            public void Take(string id, Rect area)
            {
                foreach (var (other, rect) in Taken)
                {
                    float w = Mathf.Min(rect.xMax, area.xMax) - Mathf.Max(rect.xMin, area.xMin), d = Mathf.Min(rect.yMax, area.yMax) - Mathf.Max(rect.yMin, area.yMin);
                    if (w > 0.3f && d > 0.3f && other != id && area.height > 0.6f)
                    {
                        Clashes++;
                        Debug.LogWarning($"[{Title}] {id} ({area.center.x:0.0}; {area.center.y:0.0}) налезает на {other} ({rect.center.x:0.0}; {rect.center.y:0.0}) на {w:0.0} x {d:0.0} м");
                    }
                }
                Taken.Add((id, area));
            }

            public bool Clear(Rect area, float gap)
            {
                var wide = new Rect(area.x - gap, area.y - gap, area.width + gap * 2f, area.height + gap * 2f);
                return !Taken.Any(t => t.area.Overlaps(wide)) && !Free.Any(f => f.Overlaps(area)) && (Indoors || !Rooms.Any(r => r.Overlaps(wide))) &&
                       !Puddles.Any(p => { Rect a = p.Area; a.position += new Vector2(p.transform.position.x, p.transform.position.z); return a.Overlaps(wide); });
            }

            /// <summary>Россыпь: на каждой клетке step × step пробует поставить что-нибудь из списка, оставляя проходы не уже gap.</summary>
            public int Fill(Rect area, float step, float gap, int seed, params string[] ids)
            {
                var rng = new System.Random(seed);
                int placed = 0, kind = rng.Next(ids.Length);
                for (float x = area.xMin + step * 0.5f; x < area.xMax; x += step)
                    for (float z = area.yMin + step * 0.5f; z < area.yMax; z += step)
                        for (int attempt = 0; attempt < 6; attempt++)
                        {
                            string id = ids[(kind + attempt) % ids.Length];
                            float px = x + ((float)rng.NextDouble() - 0.5f) * step * 0.7f, pz = z + ((float)rng.NextDouble() - 0.5f) * step * 0.7f;
                            float yaw = 180f + (rng.Next(3) - 1) * 90f + ((float)rng.NextDouble() - 0.5f) * 30f;
                            if (Footprint(id, px, pz, yaw).Any(r => !area.Contains(r.min) || !area.Contains(r.max) || !Clear(r, gap)))
                                continue;
                            Put(id, px, pz, yaw);
                            kind += attempt + 1 + rng.Next(3);
                            placed++;
                            break;
                        }
                return placed;
            }

            /// <summary>Ряд вдоль забора или стены: через каждые step метров что-нибудь из списка.</summary>
            public int Line(Rect area, float step, float gap, int seed, params string[] ids)
            {
                var rng = new System.Random(seed);
                int placed = 0, kind = rng.Next(ids.Length);
                for (float x = area.xMin + step * 0.5f; x < area.xMax; x += step)
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        string id = ids[(kind + attempt) % ids.Length];
                        float px = x + ((float)rng.NextDouble() - 0.5f) * step * 0.6f, pz = area.center.y + ((float)rng.NextDouble() - 0.5f) * area.height * 0.4f;
                        float yaw = (attempt % 2 == 0 ? 180f : 90f) + ((float)rng.NextDouble() - 0.5f) * 16f;
                        if (Footprint(id, px, pz, yaw).Any(r => !area.Contains(r.min) || !area.Contains(r.max) || !Clear(r, gap)))
                            continue;
                        Put(id, px, pz, yaw);
                        kind += attempt + 1 + rng.Next(3);
                        placed++;
                        break;
                    }
                return placed;
            }

            /// <summary>Россыпь внутри цеха; проходы, отмеченные в Free, остаются чистыми.</summary>
            public void FillRoom(Rect room, float step, float gap, int seed, params string[] ids)
            {
                Indoors = true;
                Fill(Rect.MinMaxRect(room.xMin + 0.9f, room.yMin + 0.9f, room.xMax - 0.9f, room.yMax - 0.9f), step, gap, seed, ids);
                Indoors = false;
            }

            public void Crate(float x, float z)
            {
                JunkCrate(Environment.Find("Crates"), Ctx, Crates, new Vector3(x, 0f, z));
                Take("Ящик", new Rect(x - 0.6f, z - 0.6f, 1.2f, 1.2f));
            }

            /// <summary>Стена с проёмами из секций и столбов.</summary>
            public void Wall(string name, bool alongX, float line, float from, float to, (float, float)[] gaps, string[] kinds, float section, float modelHeight, float thickness, string post, float height = 0f)
            {
                Transform parent = Environment.Find("Walls");
                if (height <= 0f)
                    height = modelHeight;
                if (alongX) CreateWallAlongX(parent, name, line, from, to, gaps, Grey, height);
                else CreateWallAlongZ(parent, name, line, from, to, gaps, Grey, height);
                foreach (Transform box in MeatBoxes(parent, name + "_"))
                {
                    OilWall(Root, box, kinds, section, modelHeight, thickness);
                    Vector3 size = box.lossyScale;
                    Taken.Add(("Стена", new Rect(box.position.x - size.x * 0.5f, box.position.z - size.z * 0.5f, size.x, size.z)));
                    float half = (alongX ? size.x : size.z) * 0.5f - 0.2f;
                    foreach (float s in new[] { -half, half })
                    {
                        var at = new Vector3(box.position.x + (alongX ? s : 0f), 0f, box.position.z + (alongX ? 0f : s));
                        if (post == null || Mathf.Abs(at.x) > HalfWidth - 1.2f || posts.Any(p => Mathf.Abs(p.x - at.x) < 1f && Mathf.Abs(p.z - at.z) < 1f))
                            continue;
                        posts.Add(at);
                        Oil(Root, post, at, Vector3.back, new Vector3(1f, height / modelHeight, 1f));
                    }
                }
            }

            /// <summary>Здание без крыши: юг и запад видны снаружи, север и восток — изнутри. Пол «Floor_…»: внутри не идёт дождь.</summary>
            public void Hall(string name, Rect r, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east, Material floor) =>
                Building(name, r, south, north, west, east, floor, new[] { Wk + "WkE_A", Wk + "WkE_B", Wk + "WkE_A", Wk + "WkE_C", Wk + "WkE_D", Wk + "WkE_A" },
                    new[] { Wk + "WkI_A", Wk + "WkI_B", Wk + "WkI_C", Wk + "WkI_D" }, 4.6f, 0.7f, Wk + "WkPost", width => Wk + (width > 4.5f ? "WkGate" : "WkGateS"));

            /// <summary>То же из любых стен: outside и inside — секции по 4 м, gate — модель проёма по его ширине.</summary>
            public void Building(string name, Rect r, (float, float)[] south, (float, float)[] north, (float, float)[] west, (float, float)[] east, Material floor,
                string[] outside, string[] inside, float height, float thickness, string post, System.Func<float, string> gate)
            {
                Wall(name + "S", true, r.yMin, r.xMin, r.xMax, south, outside, 4f, height, thickness, post);
                Wall(name + "W", false, r.xMin, r.yMin, r.yMax, west, outside, 4f, height, thickness, post);
                Wall(name + "N", true, r.yMax, r.xMin, r.xMax, north, inside, 4f, height, thickness, post);
                Wall(name + "E", false, r.xMax, r.yMin, r.yMax, east, inside, 4f, height, thickness, post);
                void Gates((float at, float width)[] gaps, System.Func<float, Vector3> place, Vector3 facing)
                {
                    foreach (var (at, width) in gaps)
                        Door(gate(width), place(at), width, facing);
                }
                Gates(south, x => new Vector3(x, 0f, r.yMin), Vector3.back);
                Gates(north, x => new Vector3(x, 0f, r.yMax), Vector3.back);
                Gates(west, z => new Vector3(r.xMin, 0f, z), Vector3.left);
                Gates(east, z => new Vector3(r.xMax, 0f, z), Vector3.left);
                Rooms.Add(r);
                MeatFloor(Root, "Floor_" + name, r, 0.01f, floor);
            }

            /// <summary>Проём в стене: рама и свободный проход по обе стороны.</summary>
            public void Door(string model, Vector3 p, float width, Vector3 facing)
            {
                Oil(Root, model, p, facing);
                Free.Add(new Rect(p.x - width * 0.5f - 0.6f, p.z - width * 0.5f - 0.6f, width + 1.2f, width + 1.2f));
                Free.Add(facing == Vector3.back ? new Rect(p.x - width * 0.5f, p.z - 5f, width, 10f) : new Rect(p.x - 5f, p.z - width * 0.5f, 10f, width));
            }

            /// <summary>Эффект на карте. extra — украшение, которого нет на телефоне.</summary>
            public GameObject Air(string effect, float x, float y, float z, bool extra = false, float yaw = 0f, float tilt = 0f)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorksEffects + effect + ".prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f));
                Effects.AddInEditor(go, extra);
                return go;
            }

            /// <summary>Лампа на стойке со светом: старая моргает.</summary>
            public void Lamp(float x, float z, bool extra = false)
            {
                Put(Wk + "CageLamp", x, z);
                Air("FX_WorksLamp", x, 3.05f, z - 0.9f, extra);
                Light(new Vector3(x, 3.2f, z - 0.72f), 7.5f, new Color(1f, 0.80f, 0.48f) * 0.85f, extra);
            }

            /// <summary>Фонарь на столбе у дороги: горит, моргает или разбит (тогда света нет).</summary>
            public void Street(float x, float z, float yaw, int state = 0)
            {
                Put(Wk + (state == 2 ? "WkLightX" : "WkLight"), x, z, yaw);
                if (state < 2)
                    Light(new Vector3(x, 5.05f, z) + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.45f, 9f, new Color(1f, 0.72f, 0.38f) * 0.95f, state == 1);
            }

            /// <summary>Прожектор: длинный луч в сторону toX, toZ.</summary>
            public void Beam(Vector3 at, float toX, float toZ, float range = 17f, bool flickers = false)
            {
                var way = new Vector2(toX - at.x, toZ - at.z);
                Night.AddInEditor(new NightLamps.Lamp { at = at, range = range, color = new Color(0.86f, 0.94f, 1f) * 1.05f, aim = way.normalized, angle = 21f, bounds = Bounds(at, range), flickers = flickers });
            }

            /// <summary>Ночной свет вокруг точки.</summary>
            public void Light(Vector3 at, float range, Color color, bool flickers = false, bool fire = false) =>
                Night.AddInEditor(new NightLamps.Lamp { at = at, range = range, color = color, bounds = Bounds(at, range), flickers = flickers, fire = fire });

            /// <summary>Лампа со своей сетью (подземелье): ждёт тока, горит и днём.</summary>
            public void Lit(Vector3 at, float range, Color color, int group, bool flickers) =>
                Night.AddInEditor(new NightLamps.Lamp { at = at, range = range, color = color, bounds = Bounds(at, range), flickers = flickers, group = group });

            /// <summary>Свет в цехе не выходит за его стены, а с улицы не попадает внутрь.</summary>
            private Vector4 Bounds(Vector3 at, float range)
            {
                const float wall = 0.36f; // половина толщины стены: сама стена с этой стороны освещена
                var b = new Vector4(at.x - range, at.z - range, at.x + range, at.z + range);
                foreach (Rect r in Closed)
                {
                    if (r.Contains(new Vector2(at.x, at.z)))
                        return new Vector4(r.xMin - wall, r.yMin - wall, r.xMax + wall, r.yMax + wall);
                    if (r.xMin > b.z || r.xMax < b.x || r.yMin > b.w || r.yMax < b.y)
                        continue;
                    float west = r.xMin - at.x, east = at.x - r.xMax, south = r.yMin - at.z, north = at.z - r.yMax, most = Mathf.Max(Mathf.Max(west, east), Mathf.Max(south, north));
                    if (most == west) b.z = Mathf.Min(b.z, r.xMin + wall);
                    else if (most == east) b.x = Mathf.Max(b.x, r.xMax - wall);
                    else if (most == south) b.w = Mathf.Min(b.w, r.yMin + wall);
                    else b.y = Mathf.Max(b.y, r.yMax - wall);
                }
                return b;
            }

            /// <summary>Ядовитая лужа: круги (x, z, радиус) относительно середины.</summary>
            public ToxicPuddle Puddle(float x, float z, params (float x, float z, float r)[] blobs)
            {
                var go = new GameObject("ToxicPuddle_" + (Puddles.Count + 1));
                go.transform.SetParent(Environment.Find("Puddles"), false);
                go.transform.position = new Vector3(x, 0f, z);
                var puddle = go.AddComponent<ToxicPuddle>();
                puddle.SetupInEditor(blobs.Select(b => new Vector3(b.x, b.r, b.z)).ToArray());
                Puddles.Add(puddle);
                return puddle;
            }
        }
    }
}
