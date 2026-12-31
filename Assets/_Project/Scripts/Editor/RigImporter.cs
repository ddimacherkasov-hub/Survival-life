using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модель со своим скелетом, который собран не в FBX (Восьмой: 25 костей Meshy и ещё 17 наших — щупальца, челюсть,
    /// живот, горб). Файл .slrig: вершины, веса и кости в осях Unity, повороты костей в покое нулевые.
    /// Материал берёт из Data/Skins/Materials/M_&lt;имя файла&gt;.mat.
    /// </summary>
    [ScriptedImporter(1, "slrig")]
    public class RigImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var file = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (Encoding.ASCII.GetString(file.ReadBytes(4)) != "SLRG" || file.ReadInt32() != 1)
            {
                ctx.LogImportError("Не похоже на .slrig");
                return;
            }
            int vertices = file.ReadInt32(), triangles = file.ReadInt32(), count = file.ReadInt32();
            string id = Path.GetFileNameWithoutExtension(ctx.assetPath);
            var root = new GameObject(id);
            var bones = new Transform[count];
            var bind = new Matrix4x4[count];
            var place = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var bone = new GameObject(Encoding.UTF8.GetString(file.ReadBytes(file.ReadByte()))).transform;
                int parent = file.ReadInt32();
                place[i] = Read3(file);
                bone.SetParent(parent < 0 ? root.transform : bones[parent], false);
                bone.localPosition = parent < 0 ? place[i] : place[i] - place[parent];
                bones[i] = bone;
                bind[i] = Matrix4x4.Translate(-place[i]);
            }
            var points = new Vector3[vertices];
            var normals = new Vector3[vertices];
            var uv = new Vector2[vertices];
            var weights = new BoneWeight[vertices];
            for (int i = 0; i < vertices; i++) points[i] = Read3(file);
            for (int i = 0; i < vertices; i++) normals[i] = Read3(file);
            for (int i = 0; i < vertices; i++) uv[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            for (int i = 0; i < vertices; i++)
            {
                weights[i].boneIndex0 = file.ReadByte();
                weights[i].boneIndex1 = file.ReadByte();
                weights[i].boneIndex2 = file.ReadByte();
                weights[i].boneIndex3 = file.ReadByte();
            }
            for (int i = 0; i < vertices; i++)
            {
                weights[i].weight0 = file.ReadSingle();
                weights[i].weight1 = file.ReadSingle();
                weights[i].weight2 = file.ReadSingle();
                weights[i].weight3 = file.ReadSingle();
            }
            var indices = new int[triangles * 3];
            for (int i = 0; i < indices.Length; i++) indices[i] = file.ReadInt32();

            var mesh = new Mesh { name = id, vertices = points, normals = normals, uv = uv, boneWeights = weights, triangles = indices, bindposes = bind };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var skin = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones[0];
            // Руки и щупальца уходят далеко от позы покоя: запас, чтобы модель не пропадала у края экрана
            Bounds bounds = mesh.bounds;
            bounds.center -= place[0];
            bounds.Expand(1.6f);
            skin.localBounds = bounds;
            string material = "Assets/_Project/Data/Skins/Materials/M_" + id + ".mat";
            ctx.DependsOnSourceAsset(material);
            skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(material);
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.AddObjectToAsset("root", root);
            ctx.SetMainObject(root);
        }

        private static Vector3 Read3(BinaryReader file) => new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
    }
}
