using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Raid → Build Seven Names: папка в штабе, караул по тревоге, вещи для минного поля и список имён (<see cref="SevenNames"/>).
    /// Места — по плану сектора (MilitaryLocation.cs): стол в кабинете штаба и южное минное поле. Сцену пересоздавать не нужно.
    /// Картинки вещей — Art/UI/Names/thing_N.png, по порядку людей.
    /// </summary>
    public static partial class SevenNamesMenu
    {
        private const string Props = "Assets/_Project/Art/Models/Props/", Folder = Props + "Sector/", Pictures = "Assets/_Project/Art/UI/Names/thing_",
            Prefab = "Assets/_Project/Resources/SevenNames.prefab", List = "Assets/_Project/Resources/" + NamesList.ResourcePath + ".asset";
        private static Vector3 Desk => new Vector3(94f, 0f, -72f);

        [MenuItem("Survival Life/Raid/Build Seven Names")]
        public static void Build()
        {
            PrototypeSceneBuilder.BuildLastingGifts();
            foreach (string icon in new[] { "suitcase", "gunman" })
            {
                PrototypeSceneBuilder.EventIcon("Assets/_Project/Resources/UI/MapIcons/" + icon + ".png");
            }
            BuildList();

            var root = new GameObject("SevenNames");
            var names = root.AddComponent<SevenNames>();
            HoldSpot desk = Child(root.transform, "Desk", Desk).gameObject.AddComponent<HoldSpot>().SetupInEditor(2f, 2.7f, 3.4f, 0f, false, 2.3f, "ui.raid.names_folder_start", "");
            GameObject papers = BuildFolder(desk.transform);
            RaiderAI Guard(string id) => AssetDatabase.LoadAssetAtPath<RaiderAI>("Assets/_Project/Prefabs/P_Raider_" + id + ".prefab");
            BuriedThing[] things = BuildThings(root.transform);
            Transform mark = Child(root.transform, "FieldMark", new Vector3(115f, 0f, -193f));
            names.SetupInEditor(papers, desk, new[] { Guard("CompanyShooter"), Guard("CompanyBrawler"), Guard("CompanyShield"), Guard("CompanyShooter") },
                new[] { new Vector3(94f, 0f, -124f), new Vector3(46f, 0f, -82f), new Vector3(142f, 0f, -82f), new Vector3(74f, 0f, -42f), new Vector3(114f, 0f, -42f) },
                new Rect(84f, -221f, 62f, 43f), things, mark);
            BuildDoyle(root.transform, names);
            BuildCall(root.transform, names);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Sector] «Семь имён» собраны");
        }

        private static void BuildList()
        {
            var list = AssetDatabase.LoadAssetAtPath<NamesList>(List);
            if (list == null)
            {
                AssetDatabase.CreateAsset(list = ScriptableObject.CreateInstance<NamesList>(), List);
            }
            list.people = Enumerable.Range(1, 6).Select(i =>
            {
                PrototypeSceneBuilder.EventIcon(Pictures + i + ".png");
                return new NamesList.Person { icon = AssetDatabase.LoadAssetAtPath<Sprite>(Pictures + i + ".png") };
            }).ToArray();
            list.shown = new[] { 3, 5, 0, 4, 2, 1 }; // не в том порядке, что приметы
            EditorUtility.SetDirty(list);
        }

        /// <summary>Раскрытая папка на столе: картон, лист с чёрными полосами вместо имён и карандаш.</summary>
        private static GameObject BuildFolder(Transform desk)
        {
            const float top = 0.98f;
            Transform folder = Child(desk, "Folder", desk.position);
            Material card = PrototypeSceneBuilder.GetOrCreateMaterial("NamesCard", new Color(0.72f, 0.52f, 0.28f)), paper = PrototypeSceneBuilder.GetOrCreateMaterial("NamesPaper", new Color(0.94f, 0.91f, 0.80f)),
                ink = PrototypeSceneBuilder.GetOrCreateMaterial("NamesInk", new Color(0.07f, 0.07f, 0.08f)), red = PrototypeSceneBuilder.GetOrCreateMaterial("NamesRed", new Color(0.75f, 0.16f, 0.12f));
            Box(folder, "Cover", new Vector3(0f, top, -0.1f), new Vector3(1.24f, 0.03f, 0.82f), card);
            foreach (float side in new[] { -0.3f, 0.3f })
            {
                Box(folder, "Sheet", new Vector3(side, top + 0.025f, -0.1f), new Vector3(0.54f, 0.02f, 0.72f), paper);
            }
            for (int i = 0; i < 7; i++)
            {
                Box(folder, "Name", new Vector3(-0.38f, top + 0.038f, 0.18f - i * 0.09f), new Vector3(0.26f, 0.008f, 0.055f), ink);
                Box(folder, "Line", new Vector3(0.3f, top + 0.038f, 0.18f - i * 0.09f), new Vector3(0.42f, 0.008f, 0.014f), ink);
            }
            Box(folder, "Stamp", new Vector3(-0.12f, top + 0.038f, -0.33f), new Vector3(0.13f, 0.008f, 0.1f), red);
            folder.localRotation = Quaternion.Euler(0f, 12f, 0f);
            Transform halo = Child(folder, "Shine", desk.position + Vector3.up * (top + 0.34f));
            GroundItemsMenu.AddHalo(halo);
            return folder.gameObject;
        }

        private static BuriedThing[] BuildThings(Transform root)
        {
            Mesh soil = Mound();
            Material paint = Paint();
            // Чемоданы из приёмной комплекса: у всех беженцев одинаковая жизнь, а бирка своя
            string[] cases = { "Case_A", "Case_B", "Case_C", "Case_A", "Case_C", "Case_B" };
            var things = new List<BuriedThing>();
            for (int i = 0; i < cases.Length; i++)
            {
                Transform thing = Child(root, "Thing_" + (i + 1), new Vector3(0f, -30f, 0f));
                Transform mound = View(thing, "Mound", soil, paint);
                Transform lid = View(thing, "Case", AssetDatabase.LoadAssetAtPath<Mesh>(Props + "ScienceFloors/" + cases[i] + ".asset"), paint);
                lid.localPosition = new Vector3(0f, 0.16f, 0f);
                lid.localRotation = Quaternion.Euler(-16f, i * 9f - 20f, i % 2 == 0 ? 7f : -7f);
                lid.localScale = Vector3.one * 1.25f;
                things.Add(thing.gameObject.AddComponent<BuriedThing>());
                things[i].SetupInEditor(thing.gameObject.AddComponent<HoldSpot>().SetupInEditor(1.8f, 1.5f, 2.1f, 6f, false, 1.9f, "", ""), mound, lid);
            }
            return things.ToArray();
        }

        /// <summary>Краска по вершинам, как в комплексе, но рисуется после силуэта героя: иначе ноги на холмике светятся синим.</summary>
        private static Material Paint()
        {
            const string path = Folder + "M_NamesPaint.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint == null)
            {
                paint = new Material(AssetDatabase.LoadAssetAtPath<Material>(Props + "Science/M_LabPaint.mat")) { renderQueue = 2501 };
                AssetDatabase.CreateAsset(paint, path);
            }
            return paint;
        }

        /// <summary>Кучка рыхлой земли: низкий бугор с комьями, свой для всех шести.</summary>
        private static Mesh Mound()
        {
            const string path = Folder + "Mound.asset";
            const int rings = 5, sides = 16;
            var random = new System.Random(7);
            float Jitter(float by) => (float)(random.NextDouble() * 2.0 - 1.0) * by;
            var grid = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float share = r / (float)rings, a = (s + (r % 2) * 0.5f) * Mathf.PI * 2f / sides, radius = share * (0.86f + (r > 0 ? Jitter(0.07f) : 0f));
                    float height = r == rings ? -0.03f : 0.34f * Mathf.Cos(share * Mathf.PI * 0.5f) + (r > 0 ? Jitter(0.06f) : 0f);
                    grid[r, s] = new Vector3(Mathf.Cos(a) * radius * 1.15f, height, Mathf.Sin(a) * radius * 0.9f);
                }
            }
            var points = new List<Vector3>();
            var colors = new List<Color>();
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                points.AddRange(new[] { a, b, c });
                Color earth = new Color(0.36f, 0.25f, 0.16f).linear * (1f + Jitter(0.3f)); // цвет вершины шейдер берёт как есть
                earth.a = 1f;
                colors.AddRange(new[] { earth, earth, earth });
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = grid[r, s], b = grid[r, (s + 1) % sides], c = grid[r + 1, s], d = grid[r + 1, (s + 1) % sides];
                    if (r > 0)
                    {
                        Face(a, b, c);
                    }
                    Face(b, d, c);
                }
            }
            for (int i = 0; i < 22; i++) // комья вокруг
            {
                float a = i * 2.4f, far = 0.5f + 0.5f * (float)random.NextDouble(), size = 0.07f + 0.07f * (float)random.NextDouble();
                var at = new Vector3(Mathf.Cos(a) * far * 1.2f, 0.34f * Mathf.Cos(Mathf.Min(far / 0.8f, 1f) * Mathf.PI * 0.5f) + size * 0.2f, Mathf.Sin(a) * far * 0.95f);
                Vector3 top = at + new Vector3(Jitter(0.03f), size, Jitter(0.03f));
                var foot = new Vector3[4];
                for (int k = 0; k < 4; k++)
                {
                    float turn = a + k * Mathf.PI * 0.5f;
                    foot[k] = at + new Vector3(Mathf.Cos(turn) * size, -size * 0.6f, Mathf.Sin(turn) * size);
                }
                for (int k = 0; k < 4; k++)
                {
                    Face(top, foot[(k + 1) % 4], foot[k]);
                }
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                {
                    AssetDatabase.CreateFolder(Props.TrimEnd('/'), "Sector");
                }
                AssetDatabase.CreateAsset(mesh = new Mesh(), path);
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
            mesh.RecalculateNormals(); // углы у каждой грани свои: комья, а не гладкий блин
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Transform Child(Transform root, string name, Vector3 at)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(root, false);
            child.position = at;
            return child;
        }

        private static Transform View(Transform root, string name, Mesh mesh, Material material)
        {
            Transform view = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            view.SetParent(root, false);
            view.GetComponent<MeshFilter>().sharedMesh = mesh;
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
            return view;
        }

        private static void Box(Transform root, string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(root, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
