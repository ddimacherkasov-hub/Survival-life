using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ставит модель «руки в стороны, ладони вниз» в описании скелета (как кнопка Enforce T-Pose в Unity). Нужна моделям,
    /// у которых в файле руки согнуты: иначе в чужих клипах локти и плечи гнутся лишний раз и рука выглядит сломанной.
    /// </summary>
    internal static class TPose
    {
        /// <summary>true — позу пришлось исправить, модель надо переимпортировать.</summary>
        internal static bool Enforce(ModelImporter importer)
        {
            HumanDescription about = importer.humanDescription;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            if (model == null || about.human == null || about.human.Length == 0 || about.skeleton == null || about.skeleton.Length == 0)
            {
                return false;
            }
            GameObject body = Object.Instantiate(model);
            try
            {
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var bones = new Dictionary<string, Transform>();
                foreach (Transform t in body.GetComponentsInChildren<Transform>())
                {
                    bones[t.name] = t;
                }
                foreach (SkeletonBone s in about.skeleton)
                {
                    if (bones.TryGetValue(s.name, out Transform t) && t != body.transform)
                    {
                        t.localPosition = s.position;
                        t.localRotation = s.rotation;
                    }
                }
                var human = new Dictionary<string, Transform>();
                foreach (HumanBone h in about.human)
                {
                    if (bones.TryGetValue(h.boneName, out Transform t))
                    {
                        human[h.humanName] = t;
                    }
                }
                float worst = Mathf.Max(Arm(human, "Left", Vector3.left), Arm(human, "Right", Vector3.right));
                worst = Mathf.Max(worst, Mathf.Max(Leg(human, "Left"), Leg(human, "Right")));
                if (worst < 4f)
                {
                    return false;
                }
                for (int i = 0; i < about.skeleton.Length; i++)
                {
                    if (bones.TryGetValue(about.skeleton[i].name, out Transform t) && t != body.transform)
                    {
                        about.skeleton[i].rotation = t.localRotation;
                    }
                }
                importer.humanDescription = about;
                Debug.Log($"[Models] {System.IO.Path.GetFileName(importer.assetPath)}: поза «руки в стороны» исправлена, было отклонение {worst:0}°");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        private static float Arm(Dictionary<string, Transform> human, string side, Vector3 way)
        {
            Transform upper = human[side + "UpperArm"], lower = human[side + "LowerArm"], hand = human[side + "Hand"];
            Vector3 first = lower.position - upper.position, second = hand.position - lower.position;
            float worst = Mathf.Max(Vector3.Angle(first, way), Vector3.Angle(second, way));
            // Локоть гнётся вперёд: плоскость сгиба видно по тому, как рука согнута в файле
            Vector3 bend = Vector3.Cross(first, second), up = Vector3.Cross(way, Vector3.forward);
            upper.rotation = (Vector3.Angle(first, second) > 6f
                ? Quaternion.LookRotation(way, up) * Quaternion.Inverse(Quaternion.LookRotation(first, bend))
                : Quaternion.FromToRotation(first, way)) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, way) * lower.rotation;
            if (human.TryGetValue(side + " Middle Proximal", out Transform middle) && human.TryGetValue(side + " Index Proximal", out Transform index) &&
                human.TryGetValue(side + " Little Proximal", out Transform little))
            {
                Quaternion now = Quaternion.LookRotation(middle.position - hand.position, index.position - little.position);
                Quaternion flat = Quaternion.LookRotation(way, Vector3.forward);
                worst = Mathf.Max(worst, Quaternion.Angle(now, flat));
                hand.rotation = flat * Quaternion.Inverse(now) * hand.rotation;
            }
            return worst;
        }

        private static float Leg(Dictionary<string, Transform> human, string side)
        {
            Transform upper = human[side + "UpperLeg"], lower = human[side + "LowerLeg"], foot = human[side + "Foot"];
            Quaternion flat = foot.rotation;
            float worst = Mathf.Max(Vector3.Angle(lower.position - upper.position, Vector3.down), Vector3.Angle(foot.position - lower.position, Vector3.down));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, Vector3.down) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, Vector3.down) * lower.rotation;
            foot.rotation = flat;
            return worst * 0.2f; // ноги чуть расставлены почти у всех, из-за них одних не трогаем
        }
    }
}
