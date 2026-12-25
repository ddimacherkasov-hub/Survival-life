using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Взмах битой двумя руками справа налево поверх ходьбы (аниматор ведёт ноги): отвёл за плечо → ударил → довёл → вернул.
    /// Бита: хват правой руки в нуле, конец вдоль +Y. Зовётся после позы оружия (<see cref="SidearmPose"/>).
    /// </summary>
    public sealed class BatPose
    {
        private const float BlendIn = 0.07f;
        private const float BlendOut = 0.14f;
        private const float LeftHandDrop = 0.1f; // левая ниже правой на рукояти

        // Углы вокруг героя (0 — вперёд, плюс — вправо) в моменты: старт, замах, удар, доводка
        private static readonly float[] HandYaw = { 45f, 62f, 6f, -48f };
        private static readonly float[] BatYaw = { 95f, 150f, 8f, -118f };
        private static readonly float[] BatPitch = { 50f, 42f, -6f, 16f };
        private static readonly float[] HandHeight = { -0.12f, -0.04f, -0.16f, -0.08f };

        private readonly Transform bat;
        private readonly Transform chest;
        private readonly SidearmPose.Arm right;
        private readonly SidearmPose.Arm left;
        private readonly Transform[] bones;
        private readonly Quaternion[] before;

        public BatPose(Animator animator, Transform bat)
        {
            this.bat = bat;
            chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            right = new SidearmPose.Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            bones = new[]
            {
                chest,
                right.upper, animator.GetBoneTransform(HumanBodyBones.RightLowerArm), right.hand,
                left.upper, animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), left.hand,
            };
            before = new Quaternion[bones.Length];
        }

        /// <summary>Поставить руки и биту. Возвращает, насколько поза включена (0..1).</summary>
        public float Apply(Vector3 forward, float time, float hitTime, float swingTime)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / BlendIn, (swingTime - time) / BlendOut));
            if (chest == null || weight <= 0f)
            {
                return 0f;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                before[i] = bones[i].localRotation;
            }

            // Замах — треть времени до удара держим за плечом, потом бита разгоняется
            float windup = hitTime * 0.55f;
            float key = time < windup ? Mathf.SmoothStep(0f, 1f, time / windup)
                : time < hitTime ? 1f + Mathf.Pow((time - windup) / (hitTime - windup), 1.6f)
                : 2f + Mathf.Sqrt(Mathf.Clamp01((time - hitTime) / (swingTime - BlendOut * 0.6f - hitTime)));

            // Плечи доворачиваются вместе с руками
            Vector3 shoulders = right.upper.position - left.upper.position;
            shoulders.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            float handYaw = Sample(HandYaw, key);
            float twist = Vector3.SignedAngle(shoulders, Quaternion.AngleAxis(handYaw * 0.75f, Vector3.up) * side, Vector3.up);
            chest.rotation = Quaternion.AngleAxis(Mathf.Clamp(twist, -100f, 100f), Vector3.up) * chest.rotation;

            Vector3 middle = (right.upper.position + left.upper.position) * 0.5f;
            Vector3 outward = Quaternion.AngleAxis(handYaw, Vector3.up) * forward;
            float reach = right.Length * Mathf.Lerp(0.62f, 0.86f, 1f - Mathf.Abs(key - 2f));
            Vector3 grip = middle + outward * reach + Vector3.up * Sample(HandHeight, key);
            Vector3 along = Quaternion.AngleAxis(Sample(BatYaw, key), Vector3.up) *
                            Quaternion.AngleAxis(-Sample(BatPitch, key), side) * forward;

            Grab(right, grip, along, side * 0.6f - Vector3.up, 1f);
            Grab(left, grip - along * LeftHandDrop, along, -side * 0.6f - Vector3.up, -1f);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localRotation = Quaternion.Slerp(before[i], bones[i].localRotation, weight);
            }
            // Бита держится за правую кисть: пока поза включается, рукоять не отрывается от руки
            Vector3 held = right.hand.position + right.hand.rotation * PalmOffset(1f);
            bat.SetPositionAndRotation(held, Blade(along));
            return weight;
        }

        /// <summary>Лезвием (+Z) туда, куда идёт взмах: у топора это видно, бите всё равно.</summary>
        private static Quaternion Blade(Vector3 along) =>
            Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), along);

        /// <summary>Кисть на рукоять: пальцы продолжают руку, большой палец — к концу биты.</summary>
        private static void Grab(SidearmPose.Arm arm, Vector3 grip, Vector3 along, Vector3 pole, float sign)
        {
            Vector3 fingers = Vector3.ProjectOnPlane(grip - arm.upper.position, along);
            if (fingers.sqrMagnitude < 0.0001f)
            {
                fingers = Vector3.ProjectOnPlane(arm.hand.position - arm.upper.position, along);
            }
            Quaternion hand = Quaternion.LookRotation(fingers.normalized, along) * Quaternion.Euler(90f, 0f, 0f);
            arm.Solve(grip - hand * PalmOffset(sign), pole);
            arm.hand.rotation = hand;
        }

        /// <summary>От запястья до середины кулака в осях кисти (как в хвате пистолета).</summary>
        private static Vector3 PalmOffset(float sign) => new Vector3(-0.045f * sign, 0.115f, 0f);

        private static float Sample(float[] keys, float at)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(at), 0, keys.Length - 2);
            return Mathf.Lerp(keys[i], keys[i + 1], at - i);
        }
    }
}
