using UnityEngine;

namespace SurvivalLife.Visual
{
    // Applied between locomotion and the two-handed weapon pose, in world space.
    internal sealed class CombatStride
    {
        private readonly Transform root, hips, spine;
        private readonly Leg left, right;
        private float weight, backward, rate = 1f, turn, meanHeight;
        private const float AimFlexReduction = .27f;
        private const float RunFlexReduction = .15f;
        // С оружием наготове шаг короче и чаще, спиной вперёд — ещё короче: так не бегут спринтом.
        private const float AimBlend = .74f;
        private const float BackwardBlend = .66f;

        // С какой скоростью ступня уходит назад по земле в клипах HeroMotion (м/с) при параметре Speed.
        // Клип бега — спринт 7.4 м/с, герой бежит 5: без этой таблицы ноги проскальзывают.
        // Поменяли клипы ходьбы или бега — измерить заново.
        private static readonly float[] Blends = { 0f, .2f, .35f, .5f, .6f, .7f, .8f, .9f, 1f };
        private static readonly float[] Paces = { 0f, .31f, .85f, 2.06f, 2.67f, 3.64f, 4.72f, 5.9f, 7.4f };

        public CombatStride(Animator a)
        {
            root = a.transform;
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
            spine = a.GetBoneTransform(HumanBodyBones.Spine);
            left = new Leg(a, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            right = new Leg(a, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        }

        /// <summary>
        /// Подбирает смесь ходьбы и бега (blend) и темп шага (возвращает; меньше нуля — задом наперёд), чтобы ступни стояли на земле.
        /// pace — скорость героя, м/с; local — она же относительно разворота тела.
        /// </summary>
        public float Cadence(bool aiming, float pace, Vector3 local, float dt, out float blend)
        {
            bool moving = local.sqrMagnitude > .04f;
            bool back = moving && local.z < -.1f;
            weight = Mathf.MoveTowards(weight, aiming ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 4f, pace)) : 0, dt * 6);
            backward = Mathf.MoveTowards(backward, back ? 1 : 0, dt * 8);

            blend = Lookup(Paces, Blends, pace);
            float limit = Mathf.Lerp(AimBlend, BackwardBlend, backward);
            blend = Mathf.Lerp(blend, Mathf.Min(blend, limit), Mathf.Max(weight, backward));
            float clip = Lookup(Blends, Paces, blend);
            float target = pace > .5f ? Mathf.Clamp(pace / Mathf.Max(.1f, clip), .8f, 1.9f) : 1f;
            rate = Mathf.MoveTowards(rate, back ? -target : target, dt * 14);

            // Вбок: тело повёрнуто к цели, а шаг идёт туда, куда герой движется.
            float side = 0f;
            if (moving && aiming)
            {
                Vector3 step = back ? -local : local;
                side = Mathf.Clamp(Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg, -75f, 75f);
            }
            turn = Mathf.MoveTowards(turn, side, dt * 500);
            return rate;
        }

        private static float Lookup(float[] from, float[] to, float value)
        {
            for (int i = 1; i < from.Length; i++)
            {
                if (value <= from[i])
                {
                    return Mathf.Lerp(to[i - 1], to[i], Mathf.InverseLerp(from[i - 1], from[i], value));
                }
            }
            return to[to.Length - 1];
        }

        public void Apply()
        {
            float height = hips.position.y - root.position.y;
            if (meanHeight <= 0 || weight <= 0) meanHeight = height;
            meanHeight = Mathf.Lerp(meanHeight, height, 1 - Mathf.Exp(-7 * Time.deltaTime));
            // Прицел держится ровнее: таз меньше ходит вверх-вниз и чуть ниже.
            Vector3 shift = Vector3.up * (Mathf.Min(0, .7f * (meanHeight - height) - .04f * height) * weight);
            hips.position += shift;
            float flex = Mathf.Lerp(RunFlexReduction, AimFlexReduction, weight);
            left.Place(root.forward, shift, weight, flex, turn);
            right.Place(root.forward, shift, weight, flex, turn);
            if (weight > 0) spine.rotation = Quaternion.AngleAxis(5f * weight, root.right) * spine.rotation;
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

            public void Place(Vector3 forward, Vector3 shift, float weight, float reduction, float turn)
            {
                Vector3 start = thigh.position;
                Vector3 upper = knee.position - start, lower = foot.position - knee.position;
                float a = upper.magnitude, b = lower.magnitude;
                Vector3 offset = foot.position - shift - start;
                Quaternion sideways = Quaternion.AngleAxis(turn, Vector3.up);
                offset = sideways * offset;

                // Lower the swinging boot, keeping its forward travel.
                float flex = Vector3.Angle(upper, lower);
                float swing = Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Lerp(75,55,weight),105,flex));
                if (weight <= 0 && swing <= 0 && Mathf.Abs(turn) < .1f) return;
                float angle = flex * (1 - reduction * swing) * Mathf.Deg2Rad;
                float reachSq = a*a + b*b + 2*a*b*Mathf.Cos(angle);
                float flatSq = offset.x*offset.x + offset.z*offset.z;
                float limit = (a+b)*.78f;
                float desired = Mathf.Min(limit, Mathf.Sqrt(Mathf.Max(0,reachSq-flatSq)));
                offset.y = Mathf.Lerp(offset.y, Mathf.Min(offset.y, -desired), swing);
                float d = Mathf.Clamp(offset.magnitude, Mathf.Abs(a-b)+.001f, a+b-.001f);
                Vector3 axis = offset.normalized;
                Vector3 pole = Vector3.ProjectOnPlane(upper, (upper+lower).normalized);
                if (pole.sqrMagnitude < .0001f) pole = forward;
                pole = Quaternion.AngleAxis(turn * .6f, Vector3.up) * pole;
                pole = Vector3.ProjectOnPlane(pole,axis).normalized;
                float x = (a*a + d*d - b*b)/(2*d);
                Vector3 bend = axis*x + pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Quaternion rotation = Quaternion.AngleAxis(turn * .6f, Vector3.up) * foot.rotation;
                thigh.rotation = Quaternion.FromToRotation(upper,bend) * thigh.rotation;
                knee.rotation = Quaternion.FromToRotation(foot.position-knee.position,axis*d-bend) * knee.rotation;
                foot.rotation = rotation;
            }
        }
    }
}
