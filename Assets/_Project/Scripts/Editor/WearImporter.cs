using System.IO;
using System.Text;
using SurvivalLife.Visual;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вещи героя, собранные не в FBX: перчатки с позами пальцев, подсумок, броня. Файл .slwear: сетка уже в осях
    /// сетки героя, имена костей с их исходными матрицами и позы (blend shapes).
    /// </summary>
    [ScriptedImporter(1, "slwear")]
    public class WearImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var file = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (Encoding.ASCII.GetString(file.ReadBytes(4)) != "SLWR" || file.ReadInt32() != 1)
            {
                ctx.LogImportError("Не похоже на .slwear");
                return;
            }
            int vertices = file.ReadInt32(), triangles = file.ReadInt32(), bones = file.ReadInt32(), shapes = file.ReadInt32();
            var wear = ScriptableObject.CreateInstance<WearMesh>();
            wear.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            wear.bones = new string[bones];
            var bind = new Matrix4x4[bones];
            for (int i = 0; i < bones; i++)
            {
                wear.bones[i] = ReadName(file);
                for (int row = 0; row < 4; row++)
                {
                    for (int column = 0; column < 4; column++) bind[i][row, column] = file.ReadSingle();
                }
            }
            Vector3[] points = Read3(file, vertices), normals = Read3(file, vertices);
            var uv = new Vector2[vertices];
            for (int i = 0; i < vertices; i++) uv[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            byte[] index = file.ReadBytes(vertices * 4);
            var weights = new BoneWeight[vertices];
            for (int i = 0; i < vertices; i++)
            {
                weights[i] = new BoneWeight
                {
                    boneIndex0 = index[i * 4], boneIndex1 = index[i * 4 + 1], boneIndex2 = index[i * 4 + 2], boneIndex3 = index[i * 4 + 3],
                    weight0 = file.ReadSingle(), weight1 = file.ReadSingle(), weight2 = file.ReadSingle(), weight3 = file.ReadSingle(),
                };
            }
            var indices = new int[triangles * 3];
            for (int i = 0; i < indices.Length; i++) indices[i] = file.ReadInt32();

            var mesh = new Mesh { name = wear.name, indexFormat = vertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = uv;
            if (bones > 0)
            {
                mesh.boneWeights = weights;
                mesh.bindposes = bind;
            }
            mesh.triangles = indices;
            for (int i = 0; i < shapes; i++)
            {
                string shape = ReadName(file);
                mesh.AddBlendShapeFrame(shape, 100f, Read3(file, vertices), Read3(file, vertices), null);
            }
            mesh.RecalculateBounds();
            if (triangles > 0) mesh.UploadMeshData(false);
            wear.mesh = mesh;
            ctx.AddObjectToAsset("wear", wear);
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.SetMainObject(wear);
        }

        private static string ReadName(BinaryReader file) => Encoding.UTF8.GetString(file.ReadBytes(file.ReadByte()));

        private static Vector3[] Read3(BinaryReader file, int count)
        {
            var list = new Vector3[count];
            for (int i = 0; i < count; i++) list[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            return list;
        }
    }
}
