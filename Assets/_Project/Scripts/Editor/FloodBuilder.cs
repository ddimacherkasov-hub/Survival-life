using System.Collections.Generic;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вода Затопленного города: по функции глубины собирает сетку поверхности, карту глубины и преграды для глубоких мест
    /// (<see cref="FloodWater"/>). Один вызов — один район со своим шлюзом.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FloodFolder = PropsFolder + "Flood/";
        private const int FloodCoarse = 8;
        private const int FloodPiece = 40; // метров в одном куске сетки: чего нет в кадре, то не рисуется

        private static Material FloodMaterial()
        {
            if (!AssetDatabase.IsValidFolder(FloodFolder.TrimEnd('/')))
                AssetDatabase.CreateFolder(PropsFolder.TrimEnd('/'), "Flood");
            Material water = ShaderMaterial(FloodFolder + "M_FloodWater.mat", "Assets/_Project/Art/Shaders/FloodWater.shader");
            water.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
            EditorUtility.SetDirty(water);
            return water;
        }

        /// <param name="depth">Сколько метров воды в точке (x, z) при полном разливе; меньше нуля — суша</param>
        /// <param name="drop">На сколько метров шлюз опускает воду</param>
        private static FloodWater BuildFloodWater(Transform parent, string name, Rect area, System.Func<float, float, float> depth, float drop, string meshes, Rect? blocked = null)
        {
            Material material = FloodMaterial();
            Transform root = JunkDistrict(parent, name);
            int width = Mathf.RoundToInt(area.width), height = Mathf.RoundToInt(area.height);
            var map = new float[(width + 1) * (height + 1)];
            var packed = new byte[map.Length];
            for (int j = 0; j <= height; j++)
                for (int i = 0; i <= width; i++)
                    map[j * (width + 1) + i] = FloodWater.Unpack(packed[j * (width + 1) + i] = FloodWater.Pack(depth(area.xMin + i, area.yMin + j)));
            float At(int i, int j) => map[j * (width + 1) + i];

            AssetDatabase.DeleteAsset(meshes);
            bool saved = false;
            var surfaces = new List<Renderer>();
            for (int z0 = 0; z0 < height; z0 += FloodPiece)
                for (int x0 = 0; x0 < width; x0 += FloodPiece)
                {
                    var index = new Dictionary<int, int>();
                    var points = new List<Vector3>();
                    var bed = new List<Vector2>();
                    var triangles = new List<int>();
                    int Node(int i, int j)
                    {
                        int key = j * (width + 1) + i;
                        if (!index.TryGetValue(key, out int at))
                        {
                            index[key] = at = points.Count;
                            points.Add(new Vector3(area.xMin + i, 0f, area.yMin + j));
                            bed.Add(new Vector2(map[key], 0f));
                        }
                        return at;
                    }
                    // Где глубоко и до, и после шлюза, поверхность ровная: хватает одной большой клетки
                    for (int cz = z0; cz < Mathf.Min(z0 + FloodPiece, height); cz += FloodCoarse)
                        for (int cx = x0; cx < Mathf.Min(x0 + FloodPiece, width); cx += FloodCoarse)
                        {
                            int i1 = Mathf.Min(cx + FloodCoarse, width), j1 = Mathf.Min(cz + FloodCoarse, height), step = 1;
                            float least = float.MaxValue;
                            for (int j = cz; j <= j1; j++)
                                for (int i = cx; i <= i1; i++)
                                    least = Mathf.Min(least, At(i, j));
                            if (least > Mathf.Max(1.25f, drop + 1f) && i1 - cx == FloodCoarse && j1 - cz == FloodCoarse)
                                step = FloodCoarse;
                            for (int j = cz; j < j1; j += step)
                                for (int i = cx; i < i1; i += step)
                                {
                                    if (Mathf.Max(Mathf.Max(At(i, j), At(i + step, j)), Mathf.Max(At(i, j + step), At(i + step, j + step))) < -0.35f)
                                        continue; // суша
                                    int a = Node(i, j), b = Node(i, j + step), c = Node(i + step, j + step), d = Node(i + step, j);
                                    triangles.AddRange(new[] { a, b, c, a, c, d });
                                }
                        }
                    if (triangles.Count == 0)
                        continue;
                    var mesh = new Mesh { name = $"{name}_{x0}_{z0}" };
                    mesh.SetVertices(points);
                    mesh.SetUVs(0, bed);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateBounds();
                    mesh.bounds = new Bounds(mesh.bounds.center + Vector3.up * 0.3f, mesh.bounds.size + Vector3.up * 0.8f); // шейдер приподнимает
                    if (saved) AssetDatabase.AddObjectToAsset(mesh, meshes);
                    else AssetDatabase.CreateAsset(mesh, meshes);
                    saved = true;
                    var piece = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                    piece.transform.SetParent(root, false);
                    piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = piece.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    surfaces.Add(renderer);
                }

            // За краем карты преграды ни к чему
            bool Inside(int i, int j) => blocked == null || blocked.Value.Contains(new Vector2(area.xMin + i + 0.5f, area.yMin + j + 0.5f));
            float Cell(int i, int j) => (At(i, j) + At(i + 1, j) + At(i, j + 1) + At(i + 1, j + 1)) * 0.25f;
            GameObject always = DeepBlocks(root, "DeepAlways", area, width, height, (i, j) => Inside(i, j) && Cell(i, j) - drop > FloodWater.Deep, false);
            GameObject full = drop > 0f ? DeepBlocks(root, "DeepFull", area, width, height, (i, j) => Inside(i, j) && Cell(i, j) > FloodWater.Deep && Cell(i, j) - drop <= FloodWater.Deep, true) : null;
            var flood = root.gameObject.AddComponent<FloodWater>();
            flood.SetupInEditor(area, new Vector2Int(width + 1, height + 1), packed, surfaces.ToArray(), full, drop);
            Debug.Log($"[Survival Life] Вода «{name}»: кусков {surfaces.Count}, преград {always.transform.childCount} вечных и {(full ? full.transform.childCount : 0)} до спуска.");
            return flood;
        }

        /// <summary>
        /// Невидимые коробки поверх глубокой воды. Слой Ignore Raycast: пули, взгляд и фонарь проходят, а герой упирается.
        /// Для врагов вечная глубина вырезана из дороги при сборке карты, а та, что уйдёт, — NavMeshObstacle: вернёт дорогу сама.
        /// </summary>
        private static GameObject DeepBlocks(Transform root, string name, Rect area, int width, int height, System.Func<int, int, bool> deep, bool leaves)
        {
            var group = new GameObject(name);
            group.transform.SetParent(root, false);
            var used = new bool[width, height];
            bool Take(int i, int j) => !used[i, j] && deep(i, j);
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    if (!Take(i, j))
                        continue;
                    int w = 1, h = 1;
                    while (i + w < width && Take(i + w, j))
                        w++;
                    bool Row(int row)
                    {
                        for (int k = 0; k < w; k++)
                            if (!Take(i + k, row))
                                return false;
                        return true;
                    }
                    while (j + h < height && Row(j + h))
                        h++;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            used[i + x, j + y] = true;
                    var block = new GameObject("Deep") { layer = 2 };
                    block.transform.SetParent(group.transform, false);
                    block.transform.position = new Vector3(area.xMin + i + w * 0.5f, 1.25f, area.yMin + j + h * 0.5f);
                    var size = new Vector3(w, 2.5f, h);
                    block.AddComponent<BoxCollider>().size = size;
                    if (!leaves)
                    {
                        block.isStatic = true;
                        block.AddComponent<NavMeshNoWalk>();
                        continue;
                    }
                    var hole = block.AddComponent<NavMeshObstacle>();
                    hole.shape = NavMeshObstacleShape.Box;
                    hole.center = Vector3.zero;
                    hole.size = size;
                    hole.carving = true;
                    hole.carveOnlyStationary = true;
                }
            return group;
        }

        /// <summary>Шлюз со штурвалом: постоял рядом — вода района уходит.</summary>
        private static void BuildSluice(WorksSite s, float x, float z, FloodWater water, string done = "", string stat = "")
        {
            var sluice = new GameObject("FloodSluice");
            sluice.transform.SetParent(s.Environment, false);
            sluice.transform.position = new Vector3(x, 0f, z);
            s.Put(Tp + "Sluice", x, z);
            GameObject wheel = Oil(s.Root, Tp + "SluiceWheel", new Vector3(x, 1.9f, z - 0.45f), Vector3.back);
            foreach (Transform part in wheel.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0); // крутится
            sluice.AddComponent<HoldSpot>().SetupInEditor(3f, 2.8f, 4f, 16f, false, 3f);
            sluice.AddComponent<FloodSluice>().SetupInEditor(water, wheel.transform, done, stat);
        }
    }
}
