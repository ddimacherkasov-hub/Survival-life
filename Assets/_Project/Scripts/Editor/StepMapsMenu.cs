using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Sound → Build Step Maps: снимает со сцен рейда и базы карты поверхностей для шагов (<see cref="StepGround"/>).
    /// Смотрит на то же, что видит игрок: пол или земля, где на карте смешивания асфальт, а где грунт, лужи и решётки из наклеек.
    /// Сами сцены не меняет.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static partial class StepMapsMenu
    {
        private const string Folder = "Assets/_Project/Resources/" + StepGround.Folder;
        private const int Margin = 6; // метров за краем площадки

        // Какая текстура земли чем звучит. Новая текстура — новая строка, иначе в Console будет предупреждение
        private static readonly Dictionary<string, StepSurface> Textures = new Dictionary<string, StepSurface>
        {
            ["Earth"] = StepSurface.Dirt, ["Dirt"] = StepSurface.Dirt, ["Saw"] = StepSurface.Dirt, ["QSand"] = StepSurface.Dirt,
            ["QGravel"] = StepSurface.Dirt, ["Ballast"] = StepSurface.Dirt,
            ["Grass"] = StepSurface.Grass,
            ["Asphalt"] = StepSurface.Concrete, ["Asphalt2"] = StepSurface.Concrete, ["Concrete"] = StepSurface.Concrete, ["Slab"] = StepSurface.Concrete,
            ["Paving"] = StepSurface.Concrete, ["PPave"] = StepSurface.Concrete, ["Tile"] = StepSurface.Concrete, ["PTile"] = StepSurface.Concrete,
            ["HTile"] = StepSurface.Concrete, ["Lino"] = StepSurface.Concrete, ["Check"] = StepSurface.Concrete,
            ["Steel"] = StepSurface.Metal,
            ["Parquet"] = StepSurface.Wood, ["Planks"] = StepSurface.Wood,
            ["Mud"] = StepSurface.Water,
        };

        // Наклейки на земле: какие ячейки листа 4 на 4 — вода, какие — решётки и железо
        private static readonly Dictionary<string, (int[] water, int[] metal)> Decals = new Dictionary<string, (int[], int[])>
        {
            ["Decals"] = (new[] { 6 }, new[] { 11 }), ["MeatDecals"] = (new[] { 0, 1, 15 }, new[] { 4 }), ["HospDecals"] = (new[] { 0, 1, 14 }, new[] { 12 }),
            ["OilDecals"] = (new[] { 0, 1, 14 }, new[] { 12 }), ["TDecals"] = (new[] { 0, 1, 14 }, new[] { 12 }), ["ParkDecals"] = (new[] { 0, 1, 14 }, new[] { 12 }),
            ["QDecals"] = (new[] { 0, 1 }, new int[0]),
        };

        // Мостки и железные плиты, которые лежат поверх пола: имя объекта на сцене
        private static readonly Dictionary<string, StepSurface> Decks = new Dictionary<string, StepSurface>
        {
            ["Raid_TreatmentPlant/Walkway"] = StepSurface.Metal, ["Raid_TreatmentPlant/Bridge"] = StepSurface.Metal,
            ["Raid_AmusementPark/Bridge"] = StepSurface.Wood, ["Raid_OilDepot/Weighbridge"] = StepSurface.Metal, ["Raid_MeatPlant/Weighbridge"] = StepSurface.Metal,
            ["Raid_FloodedCity/BridgeDeck_L0"] = StepSurface.Wood,
        };

        [MenuItem("Survival Life/Sound/Build Step Maps")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            string back = EditorSceneManager.GetActiveScene().path;
            Directory.CreateDirectory(Folder);
            foreach (string path in EditorBuildSettings.scenes.Select(s => s.path).Where(p => p.Contains("/Raid_") || p.EndsWith("Base_Prototype.unity")))
            {
                EditorSceneManager.OpenScene(path);
                Bake(Path.GetFileNameWithoutExtension(path));
            }
            AssetDatabase.Refresh();
            if (!string.IsNullOrEmpty(back))
            {
                EditorSceneManager.OpenScene(back);
            }
        }

        private static void Bake(string scene)
        {
            string[] open = Resources.Load<RaidConditionSettings>("RaidConditions").openFloors;
            var grounds = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.shader.name == "SurvivalLife/Ground" && !r.name.StartsWith("Outskirts"))
                .OrderBy(r => r.bounds.max.y).ToArray(); // верхний пол кладётся последним
            if (grounds.Length == 0)
            {
                Debug.LogWarning("[Steps] На сцене " + scene + " нет земли");
                return;
            }
            Bounds all = grounds[0].bounds;
            foreach (MeshRenderer r in grounds)
            {
                all.Encapsulate(r.bounds);
            }
            int x0 = Mathf.FloorToInt(all.min.x) - Margin, z0 = Mathf.FloorToInt(all.min.z) - Margin;
            int width = Mathf.CeilToInt(all.max.x) + Margin - x0, height = Mathf.CeilToInt(all.max.z) + Margin - z0;
            var cells = new byte[width * height];
            foreach (MeshRenderer r in grounds)
            {
                Paint(r, cells, x0, z0, width, height, r.name.StartsWith("Floor_") && !open.Any(o => r.name.StartsWith(o)));
            }
            int decals = Stick(cells, x0, z0, width, height);
            var map = new Rect(x0, z0, width, height);
            int puddles = Flood(cells, map), decks = Lay(scene, cells, map);
            var location = UnityEngine.Object.FindAnyObjectByType<RaidLocation>();
            foreach (RaidRoom room in Resources.Load<RaidConditionSettings>("RaidConditions").rooms.Where(r => location != null && r.locationId == location.LocationId))
            {
                Fill(cells, map, room.area, (_, _) => true, cell => (byte)(cell | StepGround.Roof)); // комнаты без своего пола
            }

            using (var file = new BinaryWriter(File.Create(Folder + scene + ".bytes")))
            {
                file.Write(width);
                file.Write(height);
                file.Write((float)x0);
                file.Write((float)z0);
                file.Write(cells);
            }
            string share = string.Join(", ", Enumerable.Range(0, StepGround.Names.Length)
                .Select(k => StepGround.Names[k] + " " + (100f * cells.Count(c => (c & 7) == k) / cells.Length).ToString("0.#") + "%"));
            Debug.Log($"[Steps] {scene}: {width}×{height} м, полов {grounds.Length}, наклеек {decals}, опасных луж {puddles}, мостков {decks}; {share}, под крышей {100f * cells.Count(c => (c & StepGround.Roof) != 0) / cells.Length:0.#}%");
        }

        private static void Paint(MeshRenderer ground, byte[] cells, int x0, int z0, int width, int height, bool roof)
        {
            Material m = ground.sharedMaterial;
            StepSurface first = SurfaceOf(m, "_Earth"), second = SurfaceOf(m, "_Asphalt");
            Texture2D splat = Read(m.GetTexture("_Splat"));
            Vector4 area = m.GetVector("_Area");
            // Форма у пола бывает любой (арена круглая): смотрим по треугольникам, а не по рамке
            var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] points = mesh.vertices.Select(ground.transform.TransformPoint).ToArray();
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                Each(a, b, c, x0, z0, width, height, (index, x, z) =>
                {
                    float road = splat != null ? splat.GetPixelBilinear((x - area.x) / area.z, (z - area.y) / area.w).g : 0f;
                    cells[index] = (byte)((byte)(road > 0.5f ? second : first) | (roof ? StepGround.Roof : 0));
                });
            }
        }

        private static int Stick(byte[] cells, int x0, int z0, int width, int height)
        {
            int count = 0;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                Material m = r.sharedMaterial;
                if (m == null || m.shader.name != "SurvivalLife/GroundDecal" || m.GetTexture("_BaseMap") == null || !Decals.TryGetValue(m.GetTexture("_BaseMap").name, out var kinds) ||
                    !r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                {
                    continue;
                }
                Mesh mesh = filter.sharedMesh;
                Vector3[] points = mesh.vertices;
                Vector2[] uv = mesh.uv;
                int[] triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector2 middle = (uv[triangles[t]] + uv[triangles[t + 1]] + uv[triangles[t + 2]]) / 3f;
                    int cell = Mathf.Clamp((int)(middle.x * 4f), 0, 3) + Mathf.Clamp((int)(middle.y * 4f), 0, 3) * 4;
                    bool water = Array.IndexOf(kinds.water, cell) >= 0;
                    if (!water && Array.IndexOf(kinds.metal, cell) < 0)
                    {
                        continue;
                    }
                    Vector3 a = r.transform.TransformPoint(points[triangles[t]]), b = r.transform.TransformPoint(points[triangles[t + 1]]),
                        c = r.transform.TransformPoint(points[triangles[t + 2]]);
                    // Край наклейки прозрачный: лужа — это её середина
                    Vector3 centre = Centre(a, b, c);
                    float keep = water ? 0.72f : 0.95f;
                    Each(centre + (a - centre) * keep, centre + (b - centre) * keep, centre + (c - centre) * keep, x0, z0, width, height, (index, _, _) =>
                        cells[index] = (byte)((cells[index] & StepGround.Roof) | (byte)(water ? StepSurface.Water : StepSurface.Metal)));
                    count++;
                }
            }
            return count / 2;
        }

        /// <summary>Кислота, вода в прудах и у щитков Седьмого, яд и нефть: всё, где вязнут ноги.</summary>
        private static int Flood(byte[] cells, Rect map)
        {
            int count = 0;
            void Wet(Rect area, Func<float, float, bool> inside)
            {
                Fill(cells, map, area, inside, cell => (byte)((cell & StepGround.Roof) | (byte)StepSurface.Water));
                count++;
            }
            foreach (AcidPool pool in UnityEngine.Object.FindObjectsByType<AcidPool>(FindObjectsInactive.Exclude))
            {
                Wet(Flat(pool.GetComponent<Collider>().bounds), (_, _) => true);
            }
            foreach (ToxicPuddle puddle in UnityEngine.Object.FindObjectsByType<ToxicPuddle>(FindObjectsInactive.Exclude))
            {
                Rect area = puddle.Area;
                area.position += new Vector2(puddle.transform.position.x, puddle.transform.position.z);
                Wet(area, (x, z) => puddle.Depth(new Vector3(x, 0f, z)) > 0f);
            }
            foreach (OilPuddle puddle in UnityEngine.Object.FindObjectsByType<OilPuddle>(FindObjectsInactive.Exclude))
            {
                float radius = new SerializedObject(puddle).FindProperty("radius").floatValue;
                var at = new Vector2(puddle.transform.position.x, puddle.transform.position.z);
                Wet(new Rect(at - Vector2.one * radius, Vector2.one * radius * 2f), (x, z) => (new Vector2(x, z) - at).sqrMagnitude < radius * radius);
            }
            foreach (ShockBreaker breaker in UnityEngine.Object.FindObjectsByType<ShockBreaker>(FindObjectsInactive.Exclude))
            {
                float radius = breaker.Radius;
                var at = new Vector2(breaker.WaterCenter.x, breaker.WaterCenter.z);
                Wet(new Rect(at - Vector2.one * radius, Vector2.one * radius * 2f), (x, z) => (new Vector2(x, z) - at).sqrMagnitude < radius * radius);
            }
            return count;
        }

        private static int Lay(string scene, byte[] cells, Rect map)
        {
            int count = 0;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (Decks.TryGetValue(scene + "/" + r.name, out StepSurface surface))
                {
                    Fill(cells, map, Flat(r.bounds), (_, _) => true, cell => (byte)((cell & StepGround.Roof) | (byte)surface));
                    count++;
                }
            }
            return count;
        }

        private static Rect Flat(Bounds b) => new Rect(b.min.x, b.min.z, b.size.x, b.size.z);

        private static void Fill(byte[] cells, Rect map, Rect area, Func<float, float, bool> inside, Func<byte, byte> paint)
        {
            int width = (int)map.width, height = (int)map.height;
            for (int j = Mathf.Max(0, Mathf.FloorToInt(area.yMin - map.y)); j < Mathf.Min(height, Mathf.CeilToInt(area.yMax - map.y)); j++)
            {
                for (int i = Mathf.Max(0, Mathf.FloorToInt(area.xMin - map.x)); i < Mathf.Min(width, Mathf.CeilToInt(area.xMax - map.x)); i++)
                {
                    float x = map.x + i + 0.5f, z = map.y + j + 0.5f;
                    if (x >= area.xMin && x <= area.xMax && z >= area.yMin && z <= area.yMax && inside(x, z))
                    {
                        cells[j * width + i] = paint(cells[j * width + i]);
                    }
                }
            }
        }

        /// <summary>Середина самой длинной стороны: у половинки прямоугольника это центр всего прямоугольника.</summary>
        private static Vector3 Centre(Vector3 a, Vector3 b, Vector3 c)
        {
            float ab = (a - b).sqrMagnitude, bc = (b - c).sqrMagnitude, ca = (c - a).sqrMagnitude;
            return ab >= bc && ab >= ca ? (a + b) / 2f : bc >= ca ? (b + c) / 2f : (c + a) / 2f;
        }

        private static void Each(Vector3 a, Vector3 b, Vector3 c, int x0, int z0, int width, int height, Action<int, float, float> paint)
        {
            int fromX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)) - x0), toX = Mathf.Min(width - 1, Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x)) - x0);
            int fromZ = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.z, b.z, c.z)) - z0), toZ = Mathf.Min(height - 1, Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z)) - z0);
            for (int j = fromZ; j <= toZ; j++)
            {
                for (int i = fromX; i <= toX; i++)
                {
                    float x = x0 + i + 0.5f, z = z0 + j + 0.5f;
                    float s = Side(a, b, x, z), t = Side(b, c, x, z), u = Side(c, a, x, z);
                    if ((s >= 0f && t >= 0f && u >= 0f) || (s <= 0f && t <= 0f && u <= 0f))
                    {
                        paint(j * width + i, x, z);
                    }
                }
            }
        }

        private static float Side(Vector3 a, Vector3 b, float x, float z) => (b.x - a.x) * (z - a.z) - (b.z - a.z) * (x - a.x);

        private static StepSurface SurfaceOf(Material material, string property)
        {
            Texture texture = material.GetTexture(property);
            if (texture != null && Textures.TryGetValue(texture.name, out StepSurface surface))
            {
                return surface;
            }
            Debug.LogWarning("[Steps] Не знаю, как звучит земля " + (texture != null ? texture.name : "без текстуры") + " у " + material.name);
            return StepSurface.Dirt;
        }

        /// <summary>Карту смешивания игра читать не разрешает, поэтому берём её прямо из файла.</summary>
        private static Texture2D Read(Texture texture)
        {
            string path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".png"))
            {
                return null;
            }
            var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            copy.LoadImage(File.ReadAllBytes(path));
            return copy;
        }
    }
}
