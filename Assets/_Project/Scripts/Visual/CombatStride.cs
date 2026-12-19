using UnityEngine;

namespace SurvivalLife.Visual
{
    // Applied between locomotion and the two-handed weapon pose, in world space.
    internal sealed class CombatStride
    {
        private readonly Transform root, hips, spine;
        private readonly Leg left, right;
        private float weight, runWeight, meanHeight;
        private const float StepScale = .83f;
        private const float RunFlexReduction = .15f;
        private const float AimFlexReduction = .27f;

        public CombatStride(Animator a)
        {
            root = a.transform;
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
            spine = a.GetBoneTransform(HumanBodyBones.Spine);
            left = new Leg(a, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            right = new Leg(a, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        }

        public float Cadence(bool aiming, float speed, float dt)
        {
            float target = aiming ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f,.9f,speed)) : 0;
            weight = Mathf.MoveTowards(weight, target, dt * 6);
            runWeight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .95f, speed));
            return 1f / Mathf.Lerp(1, StepScale, weight);
        }

        public void Apply()
        {
            float height = hips.position.y - root.position.y;
            if (weight <= 0)
            {
                meanHeight = height;
                if (runWeight > 0)
                {
                    left.Place(root.forward, Vector3.zero, 0, runWeight);
                    right.Place(root.forward, Vector3.zero, 0, runWeight);
                }
                return;
            }
            if (meanHeight <= 0) meanHeight = height;
            meanHeight = Mathf.Lerp(meanHeight, height, 1 - Mathf.Exp(-7 * Time.deltaTime));
            Vector3 shift = Vector3.up * (Mathf.Min(0, .7f * (meanHeight - height) - .04f * height) * weight);
            // Lower the full running pose slightly so the supporting boot meets the floor.
            float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1f, weight));
            hips.position += shift - Vector3.up * (.031f * meanHeight * settle);
            left.Place(root.forward, shift, weight, runWeight);
            right.Place(root.forward, shift, weight, runWeight);
            spine.rotation = Quaternion.AngleAxis(5f * weight, root.right) * spine.rotation;
        }

        private sealed class Leg
        {
            private readonly Transform thigh, knee, foot;

            public Leg(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
            {
                thigh = animator.GetBoneTransform(upper);
                knee = animator.GetBoneTransform(lower);
                foot = animator.GetBoneTransform(end);
            }

            public void Place(Vector3 forward, Vector3 shift, float weight, float run)
            {
                Vector3 start = thigh.position;
                Vector3 upper = knee.position - start, lower = foot.position - knee.position;
                float a = upper.magnitude, b = lower.magnitude;
                Vector3 offset = foot.position - shift - start;
                offset -= forward * (Vector3.Dot(offset,forward) * (1-StepScale) * weight);

                // In a free run only lower the swinging boot, keeping its forward travel.
                float flex = Vector3.Angle(upper, lower);
                float swing = Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Lerp(75,55,weight),105,flex));
                if (weight <= 0 && swing <= 0) return;
                float reduction = Mathf.Lerp(RunFlexReduction * run, AimFlexReduction, weight);
                float angle = flex * (1 - reduction * swing) * Mathf.Deg2Rad;
                float reachSq = a*a + b*b + 2*a*b*Mathf.Cos(angle);
                float flatSq = offset.x*offset.x + offset.z*offset.z;
                float limit = (a+b)*.78f;
                float desired = Mathf.Min(limit, Mathf.Sqrt(Mathf.Max(0,reachSq-flatSq)));
                offset.y = Mathf.Lerp(offset.y, Mathf.Min(offset.y, -desired), swing * Mathf.Max(run, weight));
                float d = Mathf.Clamp(offset.magnitude, Mathf.Abs(a-b)+.001f, a+b-.001f);
                Vector3 axis = offset.normalized;
                Vector3 pole = Vector3.ProjectOnPlane(upper, (upper+lower).normalized);
                if (pole.sqrMagnitude < .0001f) pole = forward;
                pole = Vector3.ProjectOnPlane(pole,axis).normalized;
                float x = (a*a + d*d - b*b)/(2*d);
                Vector3 bend = axis*x + pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Quaternion rotation = foot.rotation;
                thigh.rotation = Quaternion.FromToRotation(upper,bend) * thigh.rotation;
                knee.rotation = Quaternion.FromToRotation(foot.position-knee.position,axis*d-bend) * knee.rotation;
                foot.rotation = rotation;
            }
        }
    }
}
