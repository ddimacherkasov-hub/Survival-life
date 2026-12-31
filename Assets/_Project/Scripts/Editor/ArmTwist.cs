using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Убирает «щелчки» рук в клипах при импорте. В файле кручение кисти перескакивает через 180°, и предплечье за один кадр
    /// проворачивается на полоборота, хотя кисть стоит на месте. Короткий перескок продолжаем в ту же сторону, длинный —
    /// растягиваем на <see cref="Spread"/> кадров с каждой стороны. Кисть и то, что в ней, остаются на месте.
    /// Работает только для файлов с пометкой <see cref="Tag"/> в .meta (userData), её ставит меню Models → Smooth Arm Twist.
    /// </summary>
    public class ArmTwist : AssetPostprocessor
    {
        private const string Tag = "arm-twist-1"; // поменял расчёт — подними номер и запусти меню: файлы переимпортируются у всех
        private const float Snap = 55f;           // градусов за кадр: так рука не двигается
        private const int Spread = 3;             // кадров до и после щелчка (клипы 30 кадров в секунду)
        private const float MaxTwist = 215f;      // дальше плечо с кистью перекручены, как фантик
        private const float MuscleHalf = 2f;      // полоборота предплечья в мышцах Humanoid (1 = 90°)
        private const float HalfTurn = 1.95f;     // столько ещё не щёлкает
        private const float Calm = 0.6f;          // рука повёрнута естественно

        [MenuItem("Survival Life/Models/Smooth Arm Twist")]
        public static void Mark()
        {
            foreach (string id in new[] { "grandpa", "raider_brawler", "raider_shooter", "raider_sniper", "boss_sorvanets", "boss_ringmaster", "boss_butcher", "boss_seven" })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(ModelImportRules.CharactersFolder + "/" + id + ".fbx");
                if (importer != null && importer.userData != Tag)
                {
                    importer.userData = Tag;
                    importer.SaveAndReimport();
                }
            }
        }

        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (assetImporter.userData != Tag)
            {
                return;
            }
            foreach (string side in new[] { "Left", "Right" })
            {
                if (((ModelImporter)assetImporter).animationType == ModelImporterAnimationType.Human)
                {
                    SmoothMuscles(clip, side);
                }
                else
                {
                    SmoothBones(root.transform, clip, side + "Arm", side + "ForeArm", side + "Hand");
                    SmoothBones(root.transform, clip, side + "UpLeg", side + "Leg", side + "Foot");
                }
            }
        }

        // ---------- скелет Generic: повороты костей ----------

        private static void SmoothBones(Transform root, AnimationClip clip, string shoulder, string elbow, string wrist)
        {
            Bone arm = Bone.Read(root, clip, shoulder), fore = Bone.Read(root, clip, elbow), hand = Bone.Read(root, clip, wrist);
            if (arm == null || fore == null || hand == null)
            {
                return;
            }
            int last = fore.Keys.Length - 1;
            Vector3 axis = hand.Body.localPosition.normalized; // вдоль предплечья: кручение не двигает кисть
            var swing = new Quaternion[last + 1];
            var twist = new float[last + 1];
            var total = new float[last + 1];  // кручение предплечья вместе с кистью, без перескоков
            var held = new Quaternion[last + 1]; // кисть относительно груди
            var snaps = new List<int>();
            for (int k = 0; k <= last; k++)
            {
                Quaternion turn = Quaternion.Inverse(fore.Body.localRotation) * fore.Keys[k];
                twist[k] = Twist(turn, axis);
                swing[k] = turn * Quaternion.AngleAxis(-twist[k], axis);
                held[k] = arm.Keys[k] * fore.Keys[k] * hand.Keys[k];
                float sum = twist[k] + Twist(Quaternion.Inverse(hand.Body.localRotation) * hand.Keys[k], axis);
                total[k] = k == 0 ? sum : total[k - 1] + Mathf.DeltaAngle(total[k - 1], sum);
                if (k > 0 && Mathf.Max(Quaternion.Angle(fore.Keys[k - 1], fore.Keys[k]), Quaternion.Angle(arm.Keys[k - 1], arm.Keys[k])) > Snap)
                {
                    snaps.Add(k);
                }
            }
            if (snaps.Count == 0)
            {
                return;
            }
            // Туда и скоро обратно: предплечье просто крутится дальше, щелчка нет вовсе
            for (int i = 0; i + 1 < snaps.Count; i++)
            {
                int from = snaps[i], to = snaps[i + 1];
                float share = twist[from - 1] / Mathf.Max(1f, Mathf.Abs(total[from - 1])) * Mathf.Sign(total[from - 1]);
                bool fits = Mathf.Abs(total[from - 1]) > 90f;
                for (int k = from; k < to; k++)
                {
                    fits &= Mathf.Abs(total[k]) < MaxTwist && Mathf.Abs(Mathf.DeltaAngle(total[k] - total[k - 1], 0f)) < Snap;
                }
                if (!fits)
                {
                    continue;
                }
                for (int k = from; k < to; k++)
                {
                    twist[k] = total[k] * share;
                }
                snaps.RemoveRange(i, 2);
                i--;
            }
            foreach ((int from, int to) in Windows(snaps, last))
            {
                Quaternion armFrom = arm.Keys[from], armTo = arm.Keys[to], swingFrom = swing[from], swingTo = swing[to], heldFrom = held[from], heldTo = held[to];
                bool armJumps = false, handJumps = false;
                for (int k = from + 1; k <= to; k++)
                {
                    armJumps |= Quaternion.Angle(arm.Keys[k - 1], arm.Keys[k]) > Snap;
                    handJumps |= Quaternion.Angle(held[k - 1], held[k]) > Snap;
                }
                float twistFrom = twist[from], twistTo = twist[to];
                for (int k = from + 1; k < to; k++)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (k - from) / (float)(to - from));
                    twist[k] = Mathf.Lerp(twistFrom, twistTo, t);
                    if (armJumps)
                    {
                        arm.Keys[k] = Quaternion.Slerp(armFrom, armTo, t); // локоть перескочил на другую сторону
                        swing[k] = Quaternion.Slerp(swingFrom, swingTo, t);
                    }
                    if (handJumps)
                    {
                        held[k] = Quaternion.Slerp(heldFrom, heldTo, t);
                    }
                }
            }
            for (int k = 0; k <= last; k++)
            {
                fore.Keys[k] = fore.Body.localRotation * swing[k] * Quaternion.AngleAxis(twist[k], axis);
                hand.Keys[k] = Quaternion.Inverse(arm.Keys[k] * fore.Keys[k]) * held[k];
            }
            arm.Write(clip);
            fore.Write(clip);
            hand.Write(clip);
        }

        /// <summary>Отрезки вокруг щелчков; соседние слиты в один.</summary>
        private static List<(int from, int to)> Windows(List<int> snaps, int last)
        {
            var found = new List<(int from, int to)>();
            foreach (int snap in snaps)
            {
                int from = Mathf.Max(0, snap - 1 - Spread), to = Mathf.Min(last, snap + Spread);
                if (found.Count > 0 && from <= found[found.Count - 1].to)
                {
                    from = found[found.Count - 1].from;
                    found.RemoveAt(found.Count - 1);
                }
                found.Add((from, to));
            }
            return found;
        }

        private static float Twist(Quaternion q, Vector3 axis) =>
            Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg);

        private sealed class Bone
        {
            private static string[] Parts => new[] { "x", "y", "z", "w" };
            public Transform Body;
            public Quaternion[] Keys;
            private string path;

            public static Bone Read(Transform root, AnimationClip clip, string name)
            {
                foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.propertyName != "m_LocalRotation.x" || !(binding.path == name || binding.path.EndsWith("/" + name)))
                    {
                        continue;
                    }
                    var bone = new Bone { path = binding.path, Body = root.Find(binding.path) };
                    if (bone.Body == null)
                    {
                        return null;
                    }
                    var curves = new AnimationCurve[4];
                    for (int i = 0; i < 4; i++)
                    {
                        curves[i] = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(binding.path, typeof(Transform), "m_LocalRotation." + Parts[i]));
                    }
                    bone.Keys = new Quaternion[Mathf.RoundToInt(clip.length * clip.frameRate) + 1];
                    for (int k = 0; k < bone.Keys.Length; k++)
                    {
                        float t = Mathf.Min(clip.length, k / clip.frameRate);
                        bone.Keys[k] = new Quaternion(curves[0].Evaluate(t), curves[1].Evaluate(t), curves[2].Evaluate(t), curves[3].Evaluate(t)).normalized;
                    }
                    return bone;
                }
                return null;
            }

            public void Write(AnimationClip clip)
            {
                for (int k = 1; k < Keys.Length; k++)
                {
                    if (Quaternion.Dot(Keys[k - 1], Keys[k]) < 0f)
                    {
                        Keys[k] = new Quaternion(-Keys[k].x, -Keys[k].y, -Keys[k].z, -Keys[k].w);
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    var values = new float[Keys.Length];
                    for (int k = 0; k < values.Length; k++)
                    {
                        values[k] = Keys[k][i];
                    }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + Parts[i]), Curve(values, clip));
                }
            }
        }

        private static AnimationCurve Curve(float[] values, AnimationClip clip)
        {
            var keys = new Keyframe[values.Length];
            for (int k = 0; k < keys.Length; k++)
            {
                int before = Mathf.Max(0, k - 1), after = Mathf.Min(values.Length - 1, k + 1);
                float slope = after > before ? (values[after] - values[before]) * clip.frameRate / (after - before) : 0f;
                keys[k] = new Keyframe(Mathf.Min(clip.length, k / clip.frameRate), values[k], slope, slope);
            }
            return new AnimationCurve(keys);
        }

        // ---------- скелет Humanoid: мышцы ----------

        /// <summary>
        /// Кривая здесь гладкая, но дальше полуоборота Unity считает её в другую сторону, и предплечье щёлкает. Немного за край —
        /// прижимаем; намотан целый оборот — убираем его и ведём руку коротким путём.
        /// </summary>
        private static void SmoothMuscles(AnimationClip clip, string side)
        {
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", typeof(Animator), side + " Forearm Twist In-Out");
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null)
            {
                return;
            }
            int last = Mathf.RoundToInt(clip.length * clip.frameRate);
            var twist = new float[last + 1];
            float most = 0f;
            for (int k = 0; k <= last; k++)
            {
                twist[k] = curve.Evaluate(Mathf.Min(clip.length, k / clip.frameRate));
                most = Mathf.Max(most, Mathf.Abs(twist[k]));
            }
            if (most < HalfTurn)
            {
                return;
            }
            for (int k = 0; k <= last; k++)
            {
                twist[k] = most < HalfTurn * 1.2f ? Mathf.Clamp(twist[k], -HalfTurn, HalfTurn) : twist[k] - 2f * MuscleHalf * Mathf.Round(twist[k] / (2f * MuscleHalf));
            }
            for (int k = 1; k <= last && most >= HalfTurn * 1.2f; k++)
            {
                if (Mathf.Abs(twist[k]) < Calm)
                {
                    continue;
                }
                int from = k - 1, to = k;
                while (to < last && Mathf.Abs(twist[to]) >= Calm)
                {
                    to++;
                }
                for (int j = from + 1; j < to; j++)
                {
                    twist[j] = Mathf.Lerp(twist[from], twist[to], Mathf.SmoothStep(0f, 1f, (j - from) / (float)(to - from)));
                }
                k = to;
            }
            AnimationUtility.SetEditorCurve(clip, binding, Curve(twist, clip));
        }
    }
}
