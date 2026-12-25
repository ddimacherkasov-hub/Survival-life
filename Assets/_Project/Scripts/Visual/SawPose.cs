using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Работа бензопилой поверх ходьбы: держит двумя руками у пояса, шиной вперёд, и водит ею из стороны в сторону.
    /// Модель: задняя рукоять в нуле, шина вдоль +Z, точки TriggerHand и Support — запястья. Зовётся после позы оружия.
    /// </summary>
    public sealed class SawPose
    {
        private const float BlendSpeed = 7f; // в секунду

        private readonly Transform saw;
        private readonly Transform chest;
        private readonly Transform trigger;
        private readonly Transform support;
        private readonly SidearmPose.Arm right;
        private readonly SidearmPose.Arm left;
        private readonly Transform[] bones;
        private readonly Quaternion[] before;
        private float weight;

        public SawPose(Animator animator, Transform saw)
        {
            this.saw = saw;
            trigger = saw.Find("TriggerHand");
            support = saw.Find("Support");
            chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            right = new SidearmPose.Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            bones = new[] { chest, right.upper, right.lower, right.hand, left.upper, left.lower, left.hand };
            before = new Quaternion[bones.Length];
        }

        /// <summary>Поставить руки и пилу. Возвращает, насколько поза включена (0..1).</summary>
        public float Apply(Vector3 forward, bool working, bool cutting)
        {
            weight = Mathf.MoveTowards(weight, working ? 1f : 0f, Time.deltaTime * BlendSpeed);
            if (chest == null || trigger == null || support == null || weight <= 0f)
            {
                return 0f;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                before[i] = bones[i].localRotation;
            }

            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            float swing = Mathf.Sin(Time.time * (cutting ? 7f : 3f));
            Vector3 shoulders = Vector3.ProjectOnPlane(right.upper.position - left.upper.position, up);
            float twist = Vector3.SignedAngle(shoulders, side, up) + 20f + swing * 6f;
            chest.rotation = Quaternion.AngleAxis(Mathf.Clamp(twist, -90f, 90f), up) * chest.rotation;

            // Мотор трясёт всю пилу
            float shake = cutting ? 0.006f : 0.003f;
            Vector3 jitter = new Vector3(Mathf.Sin(Time.time * 91f), Mathf.Sin(Time.time * 113f), Mathf.Sin(Time.time * 79f)) * shake;
            Quaternion aim = Quaternion.LookRotation(forward, up) * Quaternion.Euler(cutting ? -4f : 2f, -8f + swing * (cutting ? 9f : 4f), -12f);
            Vector3 middle = (right.upper.position + left.upper.position) * 0.5f;
            Vector3 grip = middle + side * 0.12f + forward * (cutting ? 0.2f : 0.15f) - up * 0.3f + jitter;
            // Руки не длиннее, чем есть: пила ближе к телу, а не кисти мимо рукоятей
            Vector3 reach = grip + aim * support.localPosition - left.upper.position;
            grip += Vector3.ClampMagnitude(reach, left.Length - 0.012f) - reach;

            right.Solve(grip + aim * trigger.localPosition, side * 0.6f - up - forward * 0.4f);
            right.hand.rotation = aim * trigger.localRotation;
            left.Solve(grip + aim * support.localPosition, -side * 0.7f - up);
            left.hand.rotation = aim * support.localRotation;
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localRotation = Quaternion.Slerp(before[i], bones[i].localRotation, blend);
            }
            aim = right.hand.rotation * Quaternion.Inverse(trigger.localRotation);
            saw.SetPositionAndRotation(right.hand.position - aim * trigger.localPosition, aim);
            return blend;
        }
    }
}
