using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кулаки Начальника охраны. У скелета Meshy нет костей пальцев, а дубинка и щит в руках у него всегда, поэтому пальцы сжаты
    /// прямо в модели: каждый обёрнут вокруг рукояти, большой лёг поверх. Делает <see cref="ModelImportRules"/> при импорте
    /// security_chief.fbx. Числа сняты с кисти этой модели, другой не подойдут.
    /// </summary>
    internal static partial class ChiefFists
    {
        internal const string Model = "/security_chief.fbx";

        /// <summary>Рукоять в правом кулаке, оси и размер кисти: середина и куда смотрит большой палец. Левая — зеркало по X.</summary>
        internal static readonly Vector3 Centre = new Vector3(-AxisDepth, AxisUp, 0f), Along = Vector3.back;
        /// <summary>Толщина рукояти, под которую сжаты пальцы.</summary>
        internal const float Handle = 0.035f;

        private const float AxisDepth = 0.034f, AxisUp = 0.152f, Ring = Handle + 0.017f; // Ring — от середины рукояти до середины пальца

        /// <summary>Пальцы от указательного к мизинцу: где стоит (ряд), насколько отклонён наружу и где костяшка.</summary>
        [NoAutoStaticsCleanup] private static readonly Vector3[] Fingers =
        {
            new Vector3(0.077f, -0.26f, 0.152f), new Vector3(0.044f, -0.42f, 0.158f), new Vector3(0.003f, -0.50f, 0.152f), new Vector3(-0.054f, -0.55f, 0.135f),
        };

        internal static void Close(GameObject root)
        {
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                int right = Array.FindIndex(skin.bones, b => b.name == "RightHand"), left = Array.FindIndex(skin.bones, b => b.name == "LeftHand");
                if (mesh == null || right < 0 || left < 0)
                {
                    continue;
                }
                Vector3[] points = mesh.vertices, normals = mesh.normals;
                var moved = new bool[points.Length];
                Fist(mesh, points, moved, right, 1f, 0f, 0f);
                Fist(mesh, points, moved, left, -1f, 0.012f, 0.010f); // левая кисть чуть длиннее
                mesh.vertices = points;
                Mesh copy = UnityEngine.Object.Instantiate(mesh);
                copy.RecalculateNormals();
                Vector3[] turned = copy.normals;
                for (int i = 0; i < points.Length; i++)
                {
                    normals[i] = moved[i] ? turned[i] : normals[i];
                }
                UnityEngine.Object.DestroyImmediate(copy);
                mesh.normals = normals;
            }
        }

        private static void Fist(Mesh mesh, Vector3[] points, bool[] moved, int bone, float mirror, float longer, float aside)
        {
            Matrix4x4 toHand = mesh.bindposes[bone], back = toHand.inverse;
            BoneWeight[] weights = mesh.boneWeights;
            for (int i = 0; i < points.Length; i++)
            {
                BoneWeight w = weights[i];
                float part = (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
                             + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);
                if (part < 0.02f)
                {
                    continue;
                }
                Vector3 p = toHand.MultiplyPoint3x4(points[i]);
                // row — к указательному пальцу, y — к кончикам, depth — от тыла к ладони
                Vector3 q = Curl(-p.z + aside, p.y - longer, -p.x * mirror);
                var to = new Vector3(-q.z * mirror, q.y + longer, -(q.x - aside));
                if ((to - p).sqrMagnitude > 1e-8f)
                {
                    points[i] = back.MultiplyPoint3x4(to);
                    moved[i] = true;
                }
            }
        }

        private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        /// <summary>Точка открытой кисти (ряд, высота, глубина) → сжатой.</summary>
        private static Vector3 Curl(float row, float y, float depth)
        {
            var result = new Vector3(row, y, depth);
            int k = 0;
            for (int i = 1; i < Fingers.Length; i++)
            {
                if (Mathf.Abs(row - Line(i, y)) < Mathf.Abs(row - Line(k, y)))
                {
                    k = i;
                }
            }
            float knuckle = Fingers[k].z, far = (y - knuckle) * 1.38f;
            if (far > 0f)
            {
                // Палец уже слегка согнут: сначала выпрямить по его середине, потом обернуть вокруг рукояти
                float middle = -0.03f + 0.6f * (y - 0.15f), wide = row - Line(k, y), thick = depth - middle;
                float angle = far / Ring, close = Smooth(0f, 0.05f, far);
                float reach = Ring - thick * (1f - 0.12f * close);
                float axisDepth = Mathf.Lerp(-0.03f + 0.6f * (knuckle - 0.15f) + Ring, AxisDepth, close), axisUp = Mathf.Lerp(knuckle, AxisUp, close);
                result = new Vector3(Mathf.Lerp(Fingers[k].x, 0.066f - 0.044f * k, close) + wide * (1f - 0.1f * close),
                    axisUp + reach * Mathf.Sin(angle), axisDepth - reach * Mathf.Cos(angle));
            }
            float edge = Mathf.Max(0f, y - 0.16f) * 0.35f;
            float thumb = Smooth(0.052f + edge, 0.066f + edge, depth) * Smooth(0.045f, 0.085f, y) * Smooth(-0.03f, 0f, row);
            if (thumb > 0f)
            {
                const float baseUp = 0.085f, baseRow = 0.038f;
                float bend = Smooth(0f, 0.07f, y - baseUp), turn = 1.15f * bend, up = y - baseUp, side = row - baseRow;
                var to = new Vector3(baseRow - up * Mathf.Sin(turn) + side * Mathf.Cos(turn), baseUp + up * Mathf.Cos(turn) + side * Mathf.Sin(turn), depth + 0.012f * bend);
                result = Vector3.Lerp(result, to, thumb);
            }
            return result;
        }

        private static float Line(int finger, float y) => Fingers[finger].x + Fingers[finger].y * (y - 0.15f);
    }
}
