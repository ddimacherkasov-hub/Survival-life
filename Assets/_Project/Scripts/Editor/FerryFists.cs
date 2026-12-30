using System;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кулаки Паромщика. У скелета Meshy нет костей пальцев, поэтому сжатая кисть — формы RightFist и LeftFist в самой модели:
    /// пальцы обёрнуты вокруг древка, большой навстречу. Добавляет <see cref="ModelImportRules"/> при импорте boss_ferryman.fbx.
    /// </summary>
    internal static class FerryFists
    {
        internal const string Model = "/boss_ferryman.fbx";

        internal static void Add(GameObject root)
        {
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                int right = Array.FindIndex(skin.bones, b => b.name == "RightHand"), left = Array.FindIndex(skin.bones, b => b.name == "LeftHand");
                if (mesh == null || right < 0 || left < 0 || mesh.GetBlendShapeIndex("RightFist") >= 0)
                {
                    continue;
                }
                Vector3[] still = mesh.vertices;
                Fist(mesh, still, right, "RightFist", 1f);
                Fist(mesh, still, left, "LeftFist", -1f);
            }
        }

        private static void Fist(Mesh mesh, Vector3[] still, int bone, string name, float mirror)
        {
            Matrix4x4 toHand = mesh.bindposes[bone], back = toHand.inverse;
            BoneWeight[] weights = mesh.boneWeights;
            var closed = (Vector3[])still.Clone();
            for (int i = 0; i < still.Length; i++)
            {
                BoneWeight w = weights[i];
                float part = (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
                             + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);
                if (part < 0.3f)
                {
                    continue;
                }
                Vector3 p = toHand.MultiplyPoint3x4(still[i]);
                p.x *= mirror;
                p = Curl(p);
                p.x *= mirror;
                closed[i] = back.MultiplyPoint3x4(p);
            }
            var moves = new Vector3[still.Length];
            Vector3[] normals = mesh.normals;
            Mesh copy = UnityEngine.Object.Instantiate(mesh);
            copy.vertices = closed;
            copy.RecalculateNormals();
            Vector3[] turned = copy.normals;
            var turns = new Vector3[still.Length];
            for (int i = 0; i < still.Length; i++)
            {
                moves[i] = closed[i] - still[i];
                turns[i] = moves[i].sqrMagnitude > 1e-8f ? turned[i] - normals[i] : Vector3.zero;
            }
            UnityEngine.Object.DestroyImmediate(copy);
            mesh.AddBlendShapeFrame(name, 100f, moves, turns, null);
        }

        /// <summary>Точка открытой правой кисти → сжатой. row — к указательному пальцу, y — к кончикам, depth — от тыла к ладони.</summary>
        private static Vector3 Curl(Vector3 p)
        {
            float row = Vector3.Dot(p, OarHold.Row), depth = Vector3.Dot(p, OarHold.Palm), y = p.y;
            const float ring = OarHold.ShaftDepth;
            float knuckle = OarHold.Knuckles + (row - OarHold.RowMiddle) * 0.25f; // у мизинца костяшка ближе к запястью
            float thumb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.055f, depth)) * Mathf.InverseLerp(0.02f, 0.06f, y);
            if (thumb > 0f)
            {
                // Большой палец обходит древко с другой стороны, поверх пальцев
                var from = new Vector2(0.05f, 0.03f); // основание: y, depth
                Vector2 along = new Vector2(0.86f, 0.51f), off = new Vector2(y, depth) - from;
                float far = Mathf.Max(0f, Vector2.Dot(off, along)), wide = off.y * along.x - off.x * along.y;
                float angle = 1.0f + Mathf.Min(far / (ring + 0.012f), 2.3f), reach = ring + 0.012f + wide * 0.8f;
                var to = new Vector3(row + 0.035f * Mathf.Clamp01(far / 0.1f), knuckle - reach * Mathf.Sin(angle), ring - reach * Mathf.Cos(angle));
                row = Mathf.Lerp(row, to.x, thumb);
                y = Mathf.Lerp(y, to.y, thumb);
                depth = Mathf.Lerp(depth, to.z, thumb);
            }
            else if (y > knuckle)
            {
                float far = y - knuckle, angle = Mathf.Min(far / ring, 3.5f), reach = ring - depth;
                row = OarHold.RowMiddle + (row - OarHold.RowMiddle) * Mathf.Lerp(1f, 0.72f, far / 0.12f); // веер пальцев сходится
                y = knuckle + reach * Mathf.Sin(angle);
                depth = ring - reach * Mathf.Cos(angle);
            }
            return OarHold.Row * row + OarHold.Palm * depth + Vector3.up * y;
        }
    }
}
