using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели построек, собранные кодом (18.12) — без сторонних сервисов. Доски, профнастил, кирпич — коробки,
    /// призмы, трубы и цилиндры в одном меше (подмеш на материал), текстуры рисуются кодом. Префабы
    /// <c>&lt;id&gt;_&lt;уровень&gt;.prefab</c> кладутся в Art/Models/Buildings/ и ставятся в BuildingData как FBX
    /// (BuildingModelsMenu). Меню: Survival Life → Models → Build Procedural Buildings.
    /// Модель смотрит фасадом в +Z: во двор, а у ограды (стена, турель, тир) — наружу, к зомби.
    /// Детали — ProceduralBuildings.Parts.cs, постройки — ProceduralBuildings.Models*.cs.
    /// </summary>
    public static partial class ProceduralBuildings
    {
        private const string Gen = BuildingModelsMenu.Folder + "/Procedural";

        // Материалы — порядок = номер подмеша
        private const int Siding = 0, Wood = 1, Deck = 2, Roof = 3, Brick = 4, Stone = 5, Dark = 6, Metal = 7,
            Barn = 8, Galv = 9, Sandbag = 10, Canvas = 11, CanvasTan = 12, Red = 13, White = 14, Soil = 15, Leaf = 16,
            Olive = 17, Hazard = 18, Paint = 19, Glass = 20, Fire = 21, Solar = 22, Water = 23, Shade = 24,
            RoofYellow = 25, RoofGreen = 26, Rope = 27, GreenPaint = 28;
        private static readonly string[] MatNames =
        {
            "Siding", "Wood", "Deck", "Roof", "Brick", "Stone", "Dark", "Metal", "Barn", "Galv", "Sandbag", "Canvas",
            "CanvasTan", "Red", "White", "Soil", "Leaf", "Olive", "Hazard", "Paint", "Glass", "Fire", "Solar", "Water",
            "Shade", "RoofYellow", "RoofGreen", "Rope", "GreenPaint"
        };
        /// <summary>Сколько метров покрывает одна текстура.</summary>
        private static readonly float[] Tile =
            { 2f, 1.5f, 1.5f, 2f, 1f, 1.5f, 1f, 1.5f, 2f, 2f, 0.6f, 2f, 2f, 1f, 1f, 1f, 0.5f, 1f, 0.5f, 1.5f, 1f, 1f, 0.5f, 1f, 1f, 2f, 2f, 0.5f, 1f };
        /// <summary>Волокна вдоль длинной стороны детали (доски, брёвна), а не по фиксированной оси.</summary>
        private static bool AlongLong(int mat) => mat == Wood || mat == Deck;

        /// <summary>Все модели: имя префаба → сборка.</summary>
        private static IEnumerable<(string name, System.Func<Kit> build)> Models()
        {
            for (int l = 1; l <= 3; l++) { int lv = l; yield return ("house_" + l, () => House(lv)); }
            for (int l = 1; l <= 4; l++) { int lv = l; yield return ("storage_" + l, () => Storage(lv)); }
            for (int l = 1; l <= 4; l++) { int lv = l; yield return ("workshop_" + l, () => Workshop(lv)); }
            for (int l = 1; l <= 4; l++) { int lv = l; yield return ("wall_" + l, () => Wall(lv)); }
            yield return ("turret_1", () => Turret("", 1));
            yield return ("turret_2", () => Turret("", 2));
            yield return ("turret_flamethrower", () => Turret("flamethrower", 2));
            yield return ("turret_minigun", () => Turret("minigun", 2));
            for (int l = 1; l <= 2; l++) { int lv = l; yield return ("woodpile_" + l, () => Woodpile(lv)); }
            for (int l = 1; l <= 3; l++) { int lv = l; yield return ("garden_" + l, () => Garden(lv)); }
            for (int l = 1; l <= 2; l++) { int lv = l; yield return ("well_" + l, () => Well(lv)); }
            for (int l = 1; l <= 2; l++) { int lv = l; yield return ("infirmary_" + l, () => Infirmary(lv)); }
            yield return ("generator_1", Generator);
            for (int l = 1; l <= 2; l++) { int lv = l; yield return ("radio_tower_" + l, () => RadioTower(lv)); }
            yield return ("tent_1", Tent);
            for (int l = 1; l <= 3; l++) { int lv = l; yield return ("range_" + l, () => Range(lv)); }
            for (int l = 1; l <= 2; l++) { int lv = l; yield return ("truck_" + l, () => Truck(lv)); }
            for (int l = 1; l <= 3; l++)
            {
                int lv = l;
                for (int v = 1; v <= FenceVariants; v++) { int vv = v; yield return ($"fence_{lv}_{vv}", () => FenceSpanKit(lv, vv)); }
                yield return ("fence_post_" + l, () => FencePostKit(lv));
                yield return ("gate_leaf_" + l, () => GateLeafKit(lv));
                yield return ("gate_frame_" + l, () => GateFrameKit(lv));
            }
        }

        [MenuItem("Survival Life/Models/Build Procedural Buildings")]
        public static void BuildAll()
        {
            Material[] materials = Materials();
            foreach ((string name, System.Func<Kit> build) in Models())
            {
                Save(name, build(), materials);
            }
            AssetDatabase.SaveAssets();
            BuildingModelsMenu.Assign(true);
        }

        /// <summary>Имена всех моделей (для тестов и отчёта).</summary>
        public static IEnumerable<string> ModelNames()
        {
            foreach ((string name, _) in Models())
            {
                yield return name;
            }
        }

        // ---------- Сохранение ----------

        private static void Save(string name, Kit kit, Material[] materials)
        {
            Folder(Gen + "/Meshes");
            Mesh mesh = kit.ToMesh(name);
            string meshPath = Gen + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            PrefabUtility.SaveAsPrefabAsset(go, BuildingModelsMenu.Folder + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static Material[] Materials()
        {
            Folder(Gen + "/Textures");
            Folder(Gen + "/Materials");
            Shader shader = Shader.Find(ComicStyleMenu.ToonShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            var result = new Material[MatNames.Length];
            for (int i = 0; i < MatNames.Length; i++)
            {
                Texture2D tex = TextureFor(i);
                string matPath = Gen + "/Materials/M_Proc_" + MatNames[i] + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = shader;
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(mat);
                result[i] = mat;
            }
            return result;
        }

        // ---------- Текстуры ----------

        private const int Size = 256;

        private static Texture2D TextureFor(int index)
        {
            string path = Gen + "/Textures/T_Proc_" + MatNames[index] + ".png";
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    px[y * Size + x] = PaintPixel(index, x, y);
                }
            }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = Size;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color PaintPixel(int index, int x, int y)
        {
            switch (index)
            {
                case Siding:
                {
                    int board = y / 32, within = y % 32;
                    float v = 0.88f + 0.16f * Hash(board, 3);
                    Color paint = new Color(0.68f, 0.54f, 0.34f) * v;
                    Color bare = new Color(0.52f, 0.47f, 0.40f) * (0.9f + 0.2f * Fbm(x, y * 6, 32, 11));
                    float peel = Fbm(x, y, 8, 5);
                    Color c = peel > 0.5f ? bare : paint;
                    if (peel > 0.47f && peel <= 0.5f)
                    {
                        c *= 0.75f; // край облезшей краски
                    }
                    c *= 0.92f + 0.12f * Fbm(x * 4, y / 2, 64, 21); // волокна
                    c *= 0.85f + 0.15f * Fbm(x, y, 4, 9);          // грязь
                    if (within < 3)
                    {
                        c *= 0.5f; // тень под доской
                    }
                    else if (within > 28)
                    {
                        c *= 1.08f;
                    }
                    return Opaque(c);
                }
                case Wood:
                case Deck:
                {
                    int plank = x / 64, within = x % 64;
                    Color baseC = index == Wood ? new Color(0.55f, 0.43f, 0.31f) : new Color(0.42f, 0.34f, 0.27f);
                    Color c = baseC * (0.85f + 0.25f * Hash(plank, index));
                    c *= 0.8f + 0.3f * Fbm(x * 8, y / 2 + plank * 37, 64, 13 + plank); // волокна вдоль доски
                    c = Color.Lerp(c, new Color(0.5f, 0.5f, 0.48f), 0.3f * Fbm(x, y, 4, 17)); // посерело
                    if (within < 3 || (index == Deck && (y + plank * 90) % 256 < 3))
                    {
                        c *= 0.45f; // щель между досками
                    }
                    return Opaque(c);
                }
                case Roof:
                case RoofYellow:
                case RoofGreen:
                {
                    float wave = 0.82f + 0.18f * Mathf.Sin(x * Mathf.PI * 2f / 16f);
                    Color tone = index == RoofYellow ? new Color(0.60f, 0.52f, 0.30f)
                        : index == RoofGreen ? new Color(0.42f, 0.46f, 0.30f) : new Color(0.60f, 0.58f, 0.54f);
                    Color metal = tone * (0.9f + 0.15f * Fbm(x, y, 4, 31));
                    float rust = Fbm(x * 4, y / 2, 32, 33) * 0.7f + Fbm(x, y, 8, 35) * 0.5f;
                    Color c = Color.Lerp(metal, new Color(0.54f, 0.30f, 0.18f), Mathf.SmoothStep(0f, 1f, (rust - (index == Roof ? 0.45f : 0.55f)) * 3f));
                    if (rust > 0.82f)
                    {
                        c *= 0.7f;
                    }
                    c *= wave;
                    if (y % 128 < 3)
                    {
                        c *= 0.55f; // нахлёст листов
                    }
                    return Opaque(c);
                }
                case Brick:
                {
                    int row = y / 16, col = (x + (row % 2) * 16) / 32;
                    bool mortar = y % 16 < 2 || (x + (row % 2) * 16) % 32 < 2;
                    if (mortar)
                    {
                        return Opaque(new Color(0.62f, 0.6f, 0.55f) * (0.85f + 0.2f * Hash(x, y)));
                    }
                    Color c = new Color(0.58f, 0.26f, 0.18f) * (0.8f + 0.3f * Hash(row * 13 + col, 5));
                    c *= 0.88f + 0.15f * Fbm(x, y, 16, 41);
                    float moss = Fbm(x, y, 4, 43);
                    return Opaque(Color.Lerp(c, new Color(0.36f, 0.45f, 0.2f), Mathf.Clamp01((moss - 0.62f) * 4f)));
                }
                case Stone:
                {
                    int row = y / 32, col = (x + Mathf.FloorToInt(Hash(row, 9) * 64)) / 64;
                    bool joint = y % 32 < 3 || (x + Mathf.FloorToInt(Hash(row, 9) * 64)) % 64 < 3;
                    Color c = new Color(0.58f, 0.52f, 0.44f) * (0.8f + 0.3f * Hash(row * 7 + col, 2));
                    c *= 0.85f + 0.2f * Fbm(x, y, 16, 51);
                    return Opaque(joint ? c * 0.5f : c);
                }
                case Dark:
                    return Opaque(new Color(0.11f, 0.1f, 0.1f) * (0.8f + 0.4f * Fbm(x, y, 8, 61)));
                case Metal:
                {
                    Color c = new Color(0.17f, 0.18f, 0.2f) * (0.8f + 0.25f * Fbm(x, y, 8, 71));
                    float rust = Fbm(x * 2, y, 16, 73);
                    c = Color.Lerp(c, new Color(0.5f, 0.26f, 0.13f), Mathf.Clamp01((rust - 0.38f) * 2.5f));
                    return Opaque(c * 0.85f);
                }
                case Barn:
                {
                    int plank = x / 48, within = x % 48;
                    Color c = new Color(0.56f, 0.39f, 0.24f) * (0.82f + 0.28f * Hash(plank, 8));
                    c *= 0.8f + 0.3f * Fbm(x * 8, y / 2 + plank * 31, 64, 81 + plank);
                    c = Color.Lerp(c, new Color(0.45f, 0.43f, 0.4f), 0.25f * Fbm(x, y, 4, 83));
                    return Opaque(within < 3 ? c * 0.4f : c);
                }
                case Galv:
                {
                    float wave = 0.78f + 0.22f * Mathf.Sin(x * Mathf.PI * 2f / 16f);
                    Color c = new Color(0.46f, 0.47f, 0.44f) * (0.88f + 0.14f * Fbm(x, y, 4, 91));
                    float rust = Fbm(x * 4, y / 2, 32, 93) * 0.7f + Fbm(x, y, 8, 95) * 0.5f;
                    c = Color.Lerp(c, new Color(0.58f, 0.35f, 0.18f), Mathf.SmoothStep(0f, 1f, (rust - 0.52f) * 3f));
                    return Opaque(c * wave);
                }
                case Sandbag:
                {
                    float weave = (x % 4 < 2) ^ (y % 4 < 2) ? 0.94f : 1.04f;
                    Color c = new Color(0.62f, 0.54f, 0.40f) * weave * (0.85f + 0.2f * Fbm(x, y, 8, 101));
                    return Opaque(Color.Lerp(c, new Color(0.45f, 0.38f, 0.28f), 0.55f * Mathf.Clamp01((Fbm(x, y, 4, 103) - 0.5f) * 3f)));
                }
                case Canvas:
                case CanvasTan:
                {
                    Color baseC = index == Canvas ? new Color(0.42f, 0.46f, 0.27f) : new Color(0.72f, 0.62f, 0.40f);
                    Color c = baseC * (0.88f + 0.18f * Fbm(x, y, 8, 111 + index));
                    c *= (y % 6 < 1) ? 0.95f : 1f;
                    float stain = Fbm(x, y, 4, 115 + index);
                    return Opaque(Color.Lerp(c, c * 0.82f, Mathf.Clamp01((stain - 0.62f) * 4f)));
                }
                case Red:
                {
                    Color c = new Color(0.55f, 0.18f, 0.12f) * (0.85f + 0.2f * Fbm(x, y, 8, 121));
                    return Opaque(Color.Lerp(c, new Color(0.4f, 0.22f, 0.14f), Mathf.Clamp01((Fbm(x, y, 8, 123) - 0.5f) * 3f)));
                }
                case White:
                    return Opaque(new Color(0.78f, 0.75f, 0.68f) * (0.86f + 0.16f * Fbm(x, y, 8, 131)));
                case Soil:
                {
                    Color c = new Color(0.32f, 0.23f, 0.15f) * (0.7f + 0.45f * Fbm(x, y, 32, 141));
                    return Opaque(c);
                }
                case Leaf:
                {
                    Color c = new Color(0.38f, 0.50f, 0.28f) * (0.75f + 0.4f * Fbm(x, y, 16, 151));
                    return Opaque(Color.Lerp(c, new Color(0.5f, 0.55f, 0.3f), 0.3f * Fbm(x, y, 4, 153)));
                }
                case Olive:
                {
                    Color c = new Color(0.34f, 0.38f, 0.22f) * (0.85f + 0.2f * Fbm(x, y, 8, 161));
                    bool scratch = Fbm(x * 6, y / 3, 64, 163) > 0.72f;
                    return Opaque(scratch ? new Color(0.45f, 0.43f, 0.38f) : c);
                }
                case Hazard:
                {
                    bool stripe = ((x + y) / 32) % 2 == 0;
                    Color c = stripe ? new Color(0.92f, 0.72f, 0.12f) : new Color(0.12f, 0.11f, 0.1f);
                    c *= 0.85f + 0.2f * Fbm(x, y, 8, 171);
                    return Opaque(Color.Lerp(c, new Color(0.45f, 0.42f, 0.38f), Mathf.Clamp01((Fbm(x, y, 8, 173) - 0.65f) * 3f)));
                }
                case Paint:
                {
                    Color c = new Color(0.62f, 0.49f, 0.26f) * (0.88f + 0.15f * Fbm(x, y, 8, 181));
                    float rust = Fbm(x, y, 8, 183);
                    return Opaque(Color.Lerp(c, new Color(0.45f, 0.24f, 0.12f), Mathf.Clamp01((rust - 0.48f) * 3.5f)));
                }
                case Glass:
                {
                    Color c = new Color(0.50f, 0.60f, 0.60f) * (0.9f + 0.12f * Fbm(x, y, 4, 191));
                    return Opaque((x + y) % 96 < 10 ? c * 1.15f : c);
                }
                case Fire:
                {
                    float f = Fbm(x, y, 8, 201);
                    return Opaque(Color.Lerp(new Color(1f, 0.42f, 0.08f), new Color(1f, 0.86f, 0.35f), f));
                }
                case Solar:
                {
                    bool grid = x % 32 < 2 || y % 32 < 2;
                    Color c = new Color(0.12f, 0.19f, 0.36f) * (0.9f + 0.2f * Fbm(x, y, 4, 211));
                    return Opaque(grid ? new Color(0.7f, 0.72f, 0.75f) : c);
                }
                case Shade:
                    return Opaque(new Color(0.22f, 0.18f, 0.14f) * (0.85f + 0.25f * Fbm(x, y, 8, 231)));
                case Rope:
                {
                    float twist = ((x + y) % 16 < 8) ? 0.9f : 1.06f;
                    return Opaque(new Color(0.45f, 0.40f, 0.28f) * twist * (0.88f + 0.2f * Fbm(x, y, 16, 241)));
                }
                case GreenPaint:
                {
                    Color c = new Color(0.25f, 0.38f, 0.25f) * (0.85f + 0.2f * Fbm(x, y, 8, 251));
                    float rust = Fbm(x, y, 8, 253);
                    return Opaque(Color.Lerp(c, new Color(0.45f, 0.28f, 0.16f), Mathf.Clamp01((rust - 0.6f) * 3f)));
                }
                default: // Water
                    return Opaque(new Color(0.16f, 0.29f, 0.31f) * (0.85f + 0.25f * Fbm(x, y, 8, 221)));
            }
        }

        private static Color Opaque(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

        private static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>Бесшовный шум: <paramref name="cells"/> ячеек на текстуру (по X), координаты зациклены.</summary>
        private static float ValueNoise(float x, float y, int cells, int seed)
        {
            float fx = x * cells / Size, fy = y * cells / Size;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int Wrap(int v) => ((v % cells) + cells) % cells;
            float h00 = Hash(Wrap(x0) * 7919 + Wrap(y0), seed), h10 = Hash(Wrap(x0 + 1) * 7919 + Wrap(y0), seed);
            float h01 = Hash(Wrap(x0) * 7919 + Wrap(y0 + 1), seed), h11 = Hash(Wrap(x0 + 1) * 7919 + Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), ty);
        }

        private static float Fbm(float x, float y, int cells, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < 3; o++)
            {
                sum += ValueNoise(x, y, cells << o, seed + o * 101) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        // ---------- Сборщик меша ----------

        private sealed class Kit
        {
            private readonly List<Vector3> verts = new();
            private readonly List<Vector3> normals = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int>[] tris = new List<int>[MatNames.Length];

            /// <summary>Поворот/сдвиг для всего, что добавляется дальше (например, крыша, повёрнутая на 90°).</summary>
            public Matrix4x4 Frame = Matrix4x4.identity;

            public Kit()
            {
                for (int i = 0; i < tris.Length; i++)
                {
                    tris[i] = new List<int>();
                }
            }

            public void Box(int mat, Vector3 center, Vector3 size) => Box(mat, center, size, Quaternion.identity);

            public void Box(int mat, Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size / 2f;
                // Сдвиг текстуры у каждой детали свой — доски не повторяются один в один
                Vector2 shift = new Vector2(Hash(Mathf.RoundToInt(center.x * 100f), Mathf.RoundToInt(center.z * 100f)),
                    Hash(Mathf.RoundToInt(center.y * 100f), 77)) * 4f;
                for (int axis = 0; axis < 3; axis++)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        // u/v — две другие оси грани
                        int ua = axis == 0 ? 2 : 0, va = axis == 1 ? 2 : 1;
                        Vector3 n = Vector3.zero;
                        n[axis] = s;
                        var corners = new Vector3[4];
                        var uv = new Vector2[4];
                        int[] su = { -1, 1, 1, -1 }, sv = { -1, -1, 1, 1 };
                        float extU = size[ua], extV = size[va];
                        bool swap = AlongLong(mat) && extU > extV;
                        for (int c = 0; c < 4; c++)
                        {
                            Vector3 local = Vector3.zero;
                            local[axis] = s * h[axis];
                            local[ua] = su[c] * h[ua];
                            local[va] = sv[c] * h[va];
                            corners[c] = center + rot * local;
                            float u = (su[c] + 1) / 2f * extU, v = (sv[c] + 1) / 2f * extV;
                            uv[c] = (swap ? new Vector2(v, u) : new Vector2(u, v)) / Tile[mat] + shift;
                        }
                        Quad(mat, corners, uv, rot * n);
                    }
                }
            }

            public void Tri(int mat, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                // Грань в плоскости YZ или XY — u по горизонтали, v по высоте
                Vector2 Uv(Vector3 p) => new Vector2(Mathf.Abs(normal.x) > 0.5f ? p.z : p.x, p.y) / Tile[mat];
                Add(mat, new[] { a, b, c }, new[] { Uv(a), Uv(b), Uv(c) }, normal, new[] { 0, 1, 2 });
            }

            /// <summary>Цилиндр стоя (бочка): <paramref name="bulge"/> — пузатость посередине.</summary>
            public void Cylinder(int mat, Vector3 bottom, float r, float h, int seg, float bulge)
            {
                const int rings = 4;
                float R(int k) => r * (1f + bulge * Mathf.Sin(Mathf.PI * k / rings));
                for (int k = 0; k < rings; k++)
                {
                    float y0 = h * k / rings, y1 = h * (k + 1) / rings;
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                        Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                        var q = new[]
                        {
                            bottom + d0 * R(k) + Vector3.up * y0, bottom + d1 * R(k) + Vector3.up * y0,
                            bottom + d1 * R(k + 1) + Vector3.up * y1, bottom + d0 * R(k + 1) + Vector3.up * y1
                        };
                        float u0 = a0 * r / Tile[mat], u1 = a1 * r / Tile[mat];
                        var uv = new[]
                        {
                            new Vector2(u0, y0 / Tile[mat]), new Vector2(u1, y0 / Tile[mat]),
                            new Vector2(u1, y1 / Tile[mat]), new Vector2(u0, y1 / Tile[mat])
                        };
                        Quad(mat, q, uv, ((d0 + d1) / 2f).normalized);
                    }
                }
                // Крышка
                Vector3 top = bottom + Vector3.up * h;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                    Vector3 p0 = top + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * R(rings);
                    Vector3 p1 = top + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * R(rings);
                    Vector2 U(Vector3 p) => new Vector2(p.x, p.z) / Tile[mat];
                    Add(mat, new[] { top, p0, p1 }, new[] { U(top), U(p0), U(p1) }, Vector3.up, new[] { 0, 1, 2 });
                }
            }

            /// <summary>Труба/бревно/конус между точками: r0 у a, r1 у b (0 — остриё).</summary>
            public void Tube(int mat, Vector3 a, Vector3 b, float r0, float r1, int seg = 8, bool caps = true)
            {
                Vector3 axis = b - a;
                float len = axis.magnitude;
                if (len < 1e-4f)
                {
                    return;
                }
                axis /= len;
                Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 w = Vector3.Cross(axis, u);
                float t = Tile[mat], rr = Mathf.Max(r0, r1);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                    Vector3 d0 = Mathf.Cos(a0) * u + Mathf.Sin(a0) * w, d1 = Mathf.Cos(a1) * u + Mathf.Sin(a1) * w;
                    var q = new[] { a + d0 * r0, a + d1 * r0, b + d1 * r1, b + d0 * r1 };
                    var uv = new[]
                    {
                        new Vector2(a0 * rr / t, 0f), new Vector2(a1 * rr / t, 0f),
                        new Vector2(a1 * rr / t, len / t), new Vector2(a0 * rr / t, len / t)
                    };
                    Quad(mat, q, uv, (d0 + d1).normalized);
                    if (!caps)
                    {
                        continue;
                    }
                    if (r0 > 0f)
                    {
                        Add(mat, new[] { a, a + d0 * r0, a + d1 * r0 },
                            new[] { Vector2.zero, new Vector2(d0.x, d0.z) * r0 / t, new Vector2(d1.x, d1.z) * r0 / t }, -axis, new[] { 0, 1, 2 });
                    }
                    if (r1 > 0f)
                    {
                        Add(mat, new[] { b, b + d0 * r1, b + d1 * r1 },
                            new[] { Vector2.zero, new Vector2(d0.x, d0.z) * r1 / t, new Vector2(d1.x, d1.z) * r1 / t }, axis, new[] { 0, 1, 2 });
                    }
                }
            }

            /// <summary>Призма: выпуклый контур в локальной плоскости XY, вытянутый по локальной Z на length.</summary>
            public void Prism(int mat, Vector3 center, Quaternion rot, Vector2[] poly, float length)
            {
                Vector2 mid = Vector2.zero;
                foreach (Vector2 p in poly)
                {
                    mid += p;
                }
                mid /= poly.Length;
                float t = Tile[mat], hl = length / 2f, run = 0f;
                Vector3 P(Vector2 p, float z) => center + rot * new Vector3(p.x, p.y, z);
                for (int i = 0; i < poly.Length; i++)
                {
                    Vector2 p0 = poly[i], p1 = poly[(i + 1) % poly.Length];
                    Vector2 e = p1 - p0;
                    Vector2 n2 = new Vector2(e.y, -e.x).normalized;
                    if (Vector2.Dot(n2, (p0 + p1) / 2f - mid) < 0f)
                    {
                        n2 = -n2;
                    }
                    float l = e.magnitude;
                    var q = new[] { P(p0, -hl), P(p1, -hl), P(p1, hl), P(p0, hl) };
                    var uv = new[]
                    {
                        new Vector2(run / t, 0f), new Vector2((run + l) / t, 0f),
                        new Vector2((run + l) / t, length / t), new Vector2(run / t, length / t)
                    };
                    run += l;
                    Quad(mat, q, uv, rot * new Vector3(n2.x, n2.y, 0f));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Add(mat, new[] { P(mid, s * hl), P(p0, s * hl), P(p1, s * hl) },
                            new[] { mid / t, p0 / t, p1 / t }, rot * new Vector3(0f, 0f, s), new[] { 0, 1, 2 });
                    }
                }
            }

            /// <summary>Кольцо (проволока, обод) в локальной плоскости XY поворота rot.</summary>
            public void Ring(int mat, Vector3 center, Quaternion rot, float radius, float thickness, int seg = 12)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                    Tube(mat, center + rot * new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * radius,
                        center + rot * new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * radius, thickness, thickness, 4, false);
                }
            }

            private void Quad(int mat, Vector3[] q, Vector2[] uv, Vector3 normal) =>
                Add(mat, q, uv, normal, new[] { 0, 1, 2, 0, 2, 3 });

            private void Add(int mat, Vector3[] p, Vector2[] uv, Vector3 normal, int[] order)
            {
                // Лицевая сторона — туда, куда смотрит normal (в Unity: Cross(b-a, c-a))
                Vector3 face = Vector3.Cross(p[order[1]] - p[order[0]], p[order[2]] - p[order[0]]);
                bool flip = Vector3.Dot(face, normal) < 0f;
                int start = verts.Count;
                Vector3 nrm = Frame.MultiplyVector(normal).normalized;
                for (int i = 0; i < p.Length; i++)
                {
                    verts.Add(Frame.MultiplyPoint3x4(p[i]));
                    normals.Add(nrm);
                    uvs.Add(uv[i]);
                }
                for (int i = 0; i < order.Length; i += 3)
                {
                    tris[mat].Add(start + order[i]);
                    tris[mat].Add(start + order[flip ? i + 2 : i + 1]);
                    tris[mat].Add(start + order[flip ? i + 1 : i + 2]);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (verts.Count > 65000)
                {
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                }
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = tris.Length;
                for (int i = 0; i < tris.Length; i++)
                {
                    mesh.SetTriangles(tris[i], i);
                }
                mesh.RecalculateBounds();
                // Касательные не нужны (карт нормалей нет) — меш в репозитории на треть меньше
                return mesh;
            }
        }
    }
}
