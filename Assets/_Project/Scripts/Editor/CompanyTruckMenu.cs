using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Models → Build Company Truck: то, что на заводе движется. Грузовик роты — та же модель, что в автопарке Военского
    /// сектора, но колёса отдельно и крутятся; так же собран броневик Дойла (его зовут в рейде, Raid/Events/ApcCall.cs); главные ворота — створки отдельно. Режет готовые модели на куски по островкам сетки.
    /// </summary>
    public static class CompanyTruckMenu
    {
        private const string Props = "Assets/_Project/Art/Models/Props/";
        private const string TruckSource = Props + "MilTruck/TacTruck.prefab", GateSource = Props + "Works/WkMainGate.prefab";
        public const string TruckPath = Props + "MilTruck/CompanyTruck.prefab", GatePath = Props + "Works/WkMainGateOpen.prefab", ApcPath = Props + "MilApc/CompanyApc.prefab";
        private const int WheelFaces = 528;
        private const float Hinge = 4.03f, LeafTop = 3f; // створки: до столба и ниже перекладины

        [MenuItem("Survival Life/Models/Build Company Truck")]
        public static void Build()
        {
            BuildTruck();
            BuildApc();
            BuildGate();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Грузовик роты и ворота завода собраны.");
        }

        private static void BuildTruck()
        {
            GameObject root = Wheeled("CompanyTruck", TruckSource, 1.4f, 6, 2, Props + "MilTruck/CompanyTruck_");
            Solid(root, new Vector3(0f, 1.05f, 0f), new Vector3(2.9f, 1.5f, 7.2f));
            Solid(root, new Vector3(0f, 2.6f, -1.5f), new Vector3(2.8f, 1.7f, 4.3f));
            Solid(root, new Vector3(0f, 2.3f, 2.2f), new Vector3(2.6f, 1.2f, 1.9f));
            Finish(root, new Vector3(3f, 2.4f, 7.3f), TruckPath);
        }

        /// <summary>Броневик из автопарка сектора: восемь колёс, рулят первые две оси.</summary>
        internal static void BuildApc()
        {
            GameObject root = Wheeled("CompanyApc", Props + "MilApc/Apc.prefab", 1.4f, 8, 4, Props + "MilApc/CompanyApc_");
            Solid(root, new Vector3(0f, 1.25f, 0f), new Vector3(3.2f, 2.1f, 7.4f));
            root.GetComponent<WorksTruck>().SetupBodyInEditor(-1.6f, new Vector3(1.65f, 1.7f, 3.75f));
            Finish(root, new Vector3(3.3f, 2.4f, 7.5f), ApcPath);
        }

        private static void Finish(GameObject root, Vector3 size, string path)
        {
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var hole = root.AddComponent<NavMeshObstacle>();
            hole.center = new Vector3(0f, 1.2f, 0f);
            hole.size = size;
            hole.carving = true;
            hole.carveOnlyStationary = true;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        /// <summary>Та же модель, но колёса отдельно: первые steering рулят.</summary>
        private static GameObject Wheeled(string name, string model, float below, int count, int steering, string meshes)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            LOD[] old = source.GetComponent<LODGroup>().GetLODs();
            var close = (MeshRenderer)old[0].renderers[0];
            var far = (MeshRenderer)old[old.Length - 1].renderers[0];
            List<Piece> pieces = Split(close);
            List<Piece> round = pieces.Where(p => p.Faces.Count == WheelFaces * 3 && p.Box.max.y < below)
                .OrderByDescending(p => p.Box.center.z).ThenBy(p => p.Box.center.x).ToList(); // первые два — передние, они рулят
            if (round.Count != count)
            {
                throw new System.InvalidOperationException("Колёс нашлось " + round.Count + ", а нужно " + count + ": модель поменялась (" + name + ")");
            }

            var root = new GameObject(name);
            var near = new List<Renderer> { View(root.transform, "Body", close, pieces.Except(round), Vector3.zero, meshes + "Body.asset") };
            var wheels = new Transform[round.Count];
            for (int i = 0; i < wheels.Length; i++)
            {
                MeshRenderer wheel = View(root.transform, "Wheel_" + i, close, new[] { round[i] }, round[i].Box.center, meshes + "Wheel" + i + ".asset");
                wheels[i] = wheel.transform;
                near.Add(wheel);
            }
            var away = new GameObject("Far", typeof(MeshFilter), typeof(MeshRenderer));
            away.transform.SetParent(root.transform, false);
            away.transform.SetPositionAndRotation(far.transform.position, far.transform.rotation);
            away.transform.localScale = far.transform.lossyScale;
            away.GetComponent<MeshFilter>().sharedMesh = far.GetComponent<MeshFilter>().sharedMesh;
            away.GetComponent<MeshRenderer>().sharedMaterials = far.sharedMaterials;
            var lods = root.AddComponent<LODGroup>();
            lods.SetLODs(new[] { new LOD(old[0].screenRelativeTransitionHeight, near.ToArray()), new LOD(old[old.Length - 1].screenRelativeTransitionHeight, new Renderer[] { away.GetComponent<MeshRenderer>() }) });
            lods.RecalculateBounds();

            root.AddComponent<WorksTruck>().SetupWheelsInEditor(wheels, round[0].Box.size.z * 0.5f, steering);
            Object.DestroyImmediate(source);
            return root;
        }

        private static void Solid(GameObject root, Vector3 centre, Vector3 size)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        private static void BuildGate()
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GateSource));
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var view = (MeshRenderer)source.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            List<Piece> pieces = Split(view);
            bool Leaf(Piece p) => p.Box.min.x > -Hinge - 0.05f && p.Box.max.x < Hinge + 0.05f && p.Box.max.y < LeafTop;
            var root = new GameObject("WkMainGateOpen");
            View(root.transform, "Frame", view, pieces.Where(p => !Leaf(p)), Vector3.zero, Props + "Works/WkMainGateOpen_Frame.asset");
            MeshRenderer left = View(root.transform, "Left", view, pieces.Where(p => Leaf(p) && p.Box.center.x < 0f), Vector3.left * Hinge, Props + "Works/WkMainGateOpen_Left.asset"),
                right = View(root.transform, "Right", view, pieces.Where(p => Leaf(p) && p.Box.center.x > 0f), Vector3.right * Hinge, Props + "Works/WkMainGateOpen_Right.asset");
            var stop = root.AddComponent<BoxCollider>();
            stop.center = new Vector3(0f, 1.5f, 0f);
            stop.size = new Vector3(9.8f, 3f, 0.7f);
            root.AddComponent<WorksGate>().SetupInEditor(left.transform, right.transform, stop);
            PrefabUtility.SaveAsPrefabAsset(root, GatePath);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(source);
        }

        // ---------- Сетка по островкам ----------

        private class Piece
        {
            public readonly List<int> Faces = new List<int>(); // по три вершины
            public Bounds Box;
        }

        /// <summary>Куски, которые не касаются друг друга. Коробки — в осях модели целиком.</summary>
        private static List<Piece> Split(MeshRenderer view)
        {
            Mesh mesh = view.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 to = view.transform.localToWorldMatrix;
            Vector3[] points = mesh.vertices;
            int[] faces = mesh.triangles, parent = new int[points.Length];
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = to.MultiplyPoint3x4(points[i]);
                Vector3Int key = Vector3Int.RoundToInt(points[i] * 1000f); // на швах вершины двоятся
                if (!same.TryGetValue(key, out parent[i]))
                {
                    same[key] = parent[i] = i;
                }
            }
            int Root(int i)
            {
                while (parent[i] != i)
                {
                    i = parent[i] = parent[parent[i]];
                }
                return i;
            }
            for (int i = 0; i < faces.Length; i += 3)
            {
                parent[Root(faces[i + 1])] = Root(faces[i]);
                parent[Root(faces[i + 2])] = Root(faces[i]);
            }
            var result = new Dictionary<int, Piece>();
            for (int i = 0; i < faces.Length; i++)
            {
                int root = Root(faces[i]);
                if (!result.TryGetValue(root, out Piece piece))
                {
                    result[root] = piece = new Piece { Box = new Bounds(points[faces[i]], Vector3.zero) };
                }
                piece.Faces.Add(faces[i]);
                piece.Box.Encapsulate(points[faces[i]]);
            }
            return result.Values.ToList();
        }

        /// <summary>Отдельная деталь из кусков; pivot — вокруг чего она крутится.</summary>
        private static MeshRenderer View(Transform root, string name, MeshRenderer source, IEnumerable<Piece> pieces, Vector3 pivot, string path)
        {
            Mesh old = source.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 to = Matrix4x4.Translate(-pivot) * source.transform.localToWorldMatrix;
            Vector3[] points = old.vertices, normals = old.normals;
            Vector4[] tangents = old.tangents;
            Vector2[] uvs = old.uv;
            Color[] colors = old.colors;
            var map = new Dictionary<int, int>();
            var order = new List<int>();
            var faces = new List<int>();
            foreach (int i in pieces.SelectMany(p => p.Faces))
            {
                if (!map.TryGetValue(i, out int at))
                {
                    map[i] = at = order.Count;
                    order.Add(i);
                }
                faces.Add(at);
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            mesh = created ? new Mesh() : mesh;
            mesh.Clear();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            mesh.SetVertices(order.Select(i => to.MultiplyPoint3x4(points[i])).ToArray());
            mesh.SetNormals(order.Select(i => to.MultiplyVector(normals[i]).normalized).ToArray());
            mesh.SetUVs(0, order.Select(i => uvs[i]).ToArray());
            if (tangents.Length == points.Length)
            {
                mesh.SetTangents(order.Select(i =>
                {
                    Vector3 t = to.MultiplyVector(tangents[i]).normalized;
                    return new Vector4(t.x, t.y, t.z, tangents[i].w);
                }).ToArray());
            }
            if (colors.Length == points.Length)
            {
                mesh.SetColors(order.Select(i => colors[i]).ToArray());
            }
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            EditorUtility.SetDirty(mesh);

            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, false);
            part.transform.localPosition = pivot;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = part.GetComponent<MeshRenderer>();
            view.sharedMaterials = source.sharedMaterials;
            view.shadowCastingMode = source.shadowCastingMode;
            return view;
        }
    }
}
