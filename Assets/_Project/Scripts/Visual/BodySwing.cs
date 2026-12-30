using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Удар всем телом. Корпус, таз и путь рук сняты с записи живого человека, который рубит дрова: CMU Graphics Lab Motion
    /// Capture Database (mocap.cs.cmu.edu), запись 79_01, кадры 262–372. Направление топора и шаг левой ногой добавлены.
    /// Топор уходит вниз за правый бок, обходит плечо, поднимается за голову; верхняя рука съезжает по рукояти к нижней.
    /// На ходу ноги остаются за аниматором. Модель: рукоять вдоль +Y, лезвие к +Z. Зовётся после позы оружия.
    /// </summary>
    internal sealed class BodySwing : IMeleeSwing
    {
        private const float BlendIn = 0.09f;
        private const float BlendOut = 0.2f;

        /// <summary>Поза в один момент. Метры и градусы от направления удара: x — вправо, y — вверх, z — вперёд.</summary>
        private struct Key
        {
            public float at;          // 0 — начало, 1 — попадание, 2 — конец
            public Vector3 low;       // нижняя (левая) рука от середины плеч
            public Vector2 tip;       // куда смотрит голова топора: вправо и вверх
            public float slide;       // насколько верхняя рука выше нижней, сверх ширины кулака
            public float twist, lean; // плечи вправо, корпус вперёд
            public float hipsTurn;    // таз вправо
            public float side;        // корпус вправо
            public Vector3 hips;      // таз: вправо, вниз, вперёд
        }

        private static readonly Key[] Chop =
        {
            new Key { at = 0f, low = new Vector3(0.11f, -0.26f, 0.28f), tip = new Vector2(95f, 50f), slide = 0.16f, twist = 26f, lean = 12f, side = 16f, hipsTurn = 12f, hips = new Vector3(-0.00f, 0.03f, -0.01f) },
            new Key { at = 0.2f, low = new Vector3(0.12f, -0.30f, 0.24f), tip = new Vector2(140f, 12f), slide = 0.22f, twist = 41f, lean = 4f, side = 29f, hipsTurn = 17f, hips = new Vector3(-0.02f, 0.04f, 0.01f) },
            new Key { at = 0.34f, low = new Vector3(0.20f, -0.23f, 0.17f), tip = new Vector2(165f, -12f), slide = 0.28f, twist = 49f, lean = -6f, side = 28f, hipsTurn = 22f, hips = new Vector3(-0.03f, 0.06f, 0.04f) },
            new Key { at = 0.45f, low = new Vector3(0.25f, -0.07f, 0.14f), tip = new Vector2(175f, -22f), slide = 0.32f, twist = 43f, lean = -13f, side = 21f, hipsTurn = 21f, hips = new Vector3(-0.04f, 0.08f, 0.06f) },
            new Key { at = 0.55f, low = new Vector3(0.27f, 0.17f, 0.2f), tip = new Vector2(172f, -10f), slide = 0.34f, twist = 34f, lean = -17f, side = 11f, hipsTurn = 18f, hips = new Vector3(-0.03f, 0.08f, 0.08f) },
            new Key { at = 0.65f, low = new Vector3(0.2f, 0.36f, 0.22f), tip = new Vector2(168f, 4f), slide = 0.34f, twist = 26f, lean = -17f, side = 1f, hipsTurn = 16f, hips = new Vector3(0.01f, 0.06f, 0.10f) },
            new Key { at = 0.75f, low = new Vector3(0.05f, 0.47f, 0.2f), tip = new Vector2(170f, 20f), slide = 0.3f, twist = 19f, lean = -10f, side = -5f, hipsTurn = 12f, hips = new Vector3(0.03f, 0.04f, 0.10f) },
            new Key { at = 0.84f, low = new Vector3(-0.01f, 0.44f, 0.28f), tip = new Vector2(168f, 48f), slide = 0.22f, twist = 11f, lean = 3f, side = -7f, hipsTurn = 7f, hips = new Vector3(0.04f, 0.03f, 0.08f) },
            new Key { at = 0.92f, low = new Vector3(-0.03f, 0.27f, 0.42f), tip = new Vector2(14f, 74f), slide = 0.1f, twist = 2f, lean = 13f, side = -8f, hipsTurn = 1f, hips = new Vector3(0.04f, 0.03f, 0.06f) },
            new Key { at = 1f, low = new Vector3(-0.02f, -0.02f, 0.57f), tip = new Vector2(0f, 2f), slide = 0.01f, twist = -7f, lean = 22f, side = -10f, hipsTurn = -4f, hips = new Vector3(0.04f, 0.02f, 0.07f) },
            new Key { at = 1.1f, low = new Vector3(0.00f, -0.32f, 0.44f), tip = new Vector2(-4f, -34f), slide = 0f, twist = -11f, lean = 29f, side = -10f, hipsTurn = -7f, hips = new Vector3(0.04f, 0.02f, 0.08f) },
            new Key { at = 1.22f, low = new Vector3(-0.00f, -0.36f, 0.26f), tip = new Vector2(-6f, -50f), slide = 0f, twist = -13f, lean = 37f, side = -11f, hipsTurn = -8f, hips = new Vector3(0.03f, 0.02f, 0.07f) },
            new Key { at = 1.42f, low = new Vector3(-0.02f, -0.35f, 0.27f), tip = new Vector2(-6f, -48f), slide = 0f, twist = -12f, lean = 41f, side = -10f, hipsTurn = -6f, hips = new Vector3(0.02f, 0.02f, 0.05f) },
            new Key { at = 1.68f, low = new Vector3(-0.01f, -0.34f, 0.26f), tip = new Vector2(-4f, -40f), slide = 0.02f, twist = -10f, lean = 36f, side = -8f, hipsTurn = -5f, hips = new Vector3(0.02f, 0.02f, 0.05f) },
            new Key { at = 2f, low = new Vector3(0.05f, -0.3f, 0.28f), tip = new Vector2(40f, 30f), slide = 0.14f, twist = 12f, lean = 8f, side = 0f, hipsTurn = 6f, hips = new Vector3(0f, 0.03f, 0f) },
        };

        private const float FistGap = 0.1f;

        // Стойка: левая впереди, правая сзади и развёрнута наружу. Вправо, вперёд, разворот
        private static readonly Vector3 LeftFoot = new Vector3(-0.15f, 0.3f, 4f);
        private static readonly Vector3 RightFoot = new Vector3(0.19f, -0.24f, 42f);

        private readonly Transform root;
        private readonly Transform weapon;
        private readonly Transform hips, spine, chest, head;
        private readonly HandleGrip grip;
        private readonly float lowHand;
        private readonly Leg left, right;
        private readonly Transform[] bones;
        private readonly Quaternion[] before;
        private Vector3 lastRoot;
        private float still = 1f;

        public BodySwing(Animator animator, Transform weapon, MeleeWeaponData data, HandleGrip grip)
        {
            lowHand = data.lowHand;
            root = animator.transform;
            this.weapon = weapon;
            this.grip = grip;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? spine;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            left = new Leg(animator, false);
            right = new Leg(animator, true);
            bones = new[]
            {
                hips, spine, chest, head, left.bones.upper, left.bones.lower, left.bones.hand, right.bones.upper, right.bones.lower, right.bones.hand,
                grip.right.upper, grip.right.lower, grip.right.hand, grip.left.upper, grip.left.lower, grip.left.hand,
            };
            before = new Quaternion[bones.Length];
            lastRoot = root.position;
        }

        public float Apply(Vector3 forward, float time, float hitTime, float swingTime)
        {
            // Стоит — работают и ноги, идёт — только корпус
            Vector3 moved = Vector3.ProjectOnPlane(root.position - lastRoot, Vector3.up);
            lastRoot = root.position;
            bool walking = Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.4f && moved.magnitude < 1f;
            still = Mathf.MoveTowards(still, walking ? 0f : 1f, Time.deltaTime * 6f);

            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / BlendIn, (swingTime - time) / BlendOut));
            if (weight <= 0f)
            {
                return 0f;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                before[i] = bones[i].localRotation;
            }
            float at = time < hitTime ? time / hitTime : 1f + (time - hitTime) / Mathf.Max(0.05f, swingTime - hitTime);
            Key key = Sample(at);
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            Quaternion facing = Quaternion.LookRotation(forward, up);

            // Ноги: шаг левой на замахе, правая подворачивается; в конце обе возвращаются под героя
            float legs = still * weight;
            left.Remember();
            right.Remember();
            Quaternion gaze = head.rotation;
            Quaternion hipsWas = hips.rotation;
            hips.position += (side * key.hips.x - up * key.hips.y + forward * key.hips.z) * legs;
            Vector3 hipsSide = Vector3.ProjectOnPlane(left.bones.upper.position - right.bones.upper.position, up);
            float hipsNow = Vector3.SignedAngle(side, -hipsSide, up);
            hips.rotation = Quaternion.AngleAxis(key.lean * 0.3f * still, side) *
                            Quaternion.AngleAxis((key.hipsTurn - hipsNow) * still, up) * hips.rotation;
            hips.rotation = Quaternion.Slerp(hipsWas, hips.rotation, weight);
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2f, at));
            left.Stand(root.position, facing, LeftFoot, Mathf.InverseLerp(0.1f, 0.7f, at), back, still);
            right.Stand(root.position, facing, RightFoot, Mathf.InverseLerp(0f, 0.4f, at), back, still);

            // Корпус
            Vector3 shoulders = Vector3.ProjectOnPlane(grip.right.upper.position - grip.left.upper.position, up);
            float turn = Mathf.Clamp(Vector3.SignedAngle(shoulders, side, up) + key.twist, -100f, 100f);
            float lean = key.lean * Mathf.Lerp(0.8f, 0.7f, still);
            Quaternion bend = Quaternion.AngleAxis(-key.side * 0.5f, forward) * Quaternion.AngleAxis(lean * 0.5f, side);
            spine.rotation = bend * Quaternion.AngleAxis(turn * 0.45f, up) * spine.rotation;
            chest.rotation = bend * Quaternion.AngleAxis(turn * 0.55f, up) * chest.rotation;
            head.rotation = Quaternion.Slerp(head.rotation, gaze, 0.75f);

            // Руки
            Vector3 tip = Direction(key.tip, facing);
            Vector3 middle = (grip.right.upper.position + grip.left.upper.position) * 0.5f;
            Vector3 high = tip * (FistGap + key.slide);
            Vector3 low = grip.WithinReach(middle + facing * key.low + high, -high) - high;
            grip.Hold(true, low + high, tip, side - up * 0.55f);
            grip.Hold(false, low, tip, -side - up * 0.7f);

            Quaternion turnOfWeapon = Quaternion.LookRotation(Edge(at, tip, facing), tip);
            Vector3 place = low - tip * lowHand;
            Transform hand = grip.right.hand;
            Quaternion heldTurn = Quaternion.Inverse(hand.rotation) * turnOfWeapon;
            Vector3 heldAt = Quaternion.Inverse(hand.rotation) * (place - hand.position);
            for (int i = 0; i < bones.Length; i++)
            {
                if (i > 0 && (i < 4 || i > 9)) // таз и ноги уже смешаны
                {
                    bones[i].localRotation = Quaternion.Slerp(before[i], bones[i].localRotation, weight);
                }
            }
            left.Finish(weight);
            right.Finish(weight);
            grip.Close(weight);
            weapon.SetPositionAndRotation(hand.position + hand.rotation * heldAt, hand.rotation * heldTurn);
            return weight;
        }

        private static Vector3 Direction(Vector2 tip, Quaternion facing) =>
            facing * (Quaternion.Euler(-tip.y, tip.x, 0f) * Vector3.forward);

        /// <summary>Лезвием туда, куда идёт топор.</summary>
        private Vector3 Edge(float at, Vector3 tip, Quaternion facing)
        {
            at = Mathf.Clamp(at, 0.7f, 1.2f); // до замаха и после удара топор уже не режет: лезвие не крутится
            Vector3 way = Direction(Sample(at + 0.04f).tip, facing) - Direction(Sample(at - 0.04f).tip, facing);
            return Vector3.ProjectOnPlane(way, tip);
        }

        private static Key Sample(float at)
        {
            Key[] keys = Chop;
            int i = 0;
            while (i < keys.Length - 2 && at >= keys[i + 1].at)
            {
                i++;
            }
            ref readonly Key a = ref keys[Mathf.Max(0, i - 1)];
            ref readonly Key b = ref keys[i];
            ref readonly Key c = ref keys[i + 1];
            ref readonly Key d = ref keys[Mathf.Min(keys.Length - 1, i + 2)];
            var curve = new Curve(a.at, b.at, c.at, d.at, Mathf.Clamp(at, 0f, 2f));
            Vector3 tip = curve.Get(Unit(a.tip), Unit(b.tip), Unit(c.tip), Unit(d.tip)).normalized;
            return new Key
            {
                low = curve.Get(a.low, b.low, c.low, d.low),
                tip = new Vector2(Mathf.Atan2(tip.x, tip.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(tip.y, -1f, 1f)) * Mathf.Rad2Deg),
                slide = Mathf.Max(0f, curve.Get(a.slide, b.slide, c.slide, d.slide)),
                twist = curve.Get(a.twist, b.twist, c.twist, d.twist),
                lean = curve.Get(a.lean, b.lean, c.lean, d.lean),
                hipsTurn = curve.Get(a.hipsTurn, b.hipsTurn, c.hipsTurn, d.hipsTurn),
                side = curve.Get(a.side, b.side, c.side, d.side),
                hips = curve.Get(a.hips, b.hips, c.hips, d.hips),
            };
        }

        private static Vector3 Unit(Vector2 tip) => Quaternion.Euler(-tip.y, tip.x, 0f) * Vector3.forward;

        /// <summary>Гладкая кривая через ключи с разным шагом по времени.</summary>
        private readonly struct Curve
        {
            private readonly float wa, wb, wc, wd;

            public Curve(float ta, float tb, float tc, float td, float at)
            {
                float h = Mathf.Max(0.0001f, tc - tb);
                float s = Mathf.Clamp01((at - tb) / h);
                float s2 = s * s, s3 = s2 * s;
                float h10 = (s3 - 2f * s2 + s) * h, h11 = (s3 - s2) * h;
                float inB = 1f / Mathf.Max(0.0001f, tc - ta), inC = 1f / Mathf.Max(0.0001f, td - tb);
                wa = -h10 * inB;
                wb = 2f * s3 - 3f * s2 + 1f - h11 * inC;
                wc = -2f * s3 + 3f * s2 + h10 * inB;
                wd = h11 * inC;
            }

            public float Get(float a, float b, float c, float d) => a * wa + b * wb + c * wc + d * wd;
            public Vector3 Get(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => a * wa + b * wb + c * wc + d * wd;
        }

        /// <summary>Нога стоит на земле, пока таз и корпус двигаются над ней.</summary>
        internal sealed class Leg
        {
            public readonly SidearmPose.Arm bones;
            private readonly Transform toe;
            private readonly Quaternion[] was = new Quaternion[3];
            private Vector3 foot;
            private Quaternion sole;
            private Vector3 knee;

            public Leg(Animator animator, bool rightSide)
            {
                bones = rightSide
                    ? new SidearmPose.Arm(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot)
                    : new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                toe = animator.GetBoneTransform(rightSide ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            }

            /// <summary>Где нога сейчас по клипу аниматора.</summary>
            public void Remember()
            {
                foot = bones.hand.position;
                sole = bones.hand.rotation;
                was[0] = bones.upper.localRotation;
                was[1] = bones.lower.localRotation;
                was[2] = bones.hand.localRotation;
            }

            public void Stand(Vector3 ground, Quaternion facing, Vector3 place, float step, float back, float still)
            {
                float there = Mathf.SmoothStep(0f, 1f, step) * (1f - back) * still;
                float moving = Mathf.Max(Mathf.Sin(Mathf.PI * Mathf.Clamp01(step)), Mathf.Sin(Mathf.PI * back)) * still;
                Vector3 target = ground + facing * new Vector3(place.x, 0f, place.y);
                target.y = foot.y;
                Vector3 toes = toe != null ? Vector3.ProjectOnPlane(toe.position - bones.hand.position, Vector3.up) : facing * Vector3.forward;
                Vector3 aim = facing * (Quaternion.Euler(0f, place.z, 0f) * Vector3.forward);
                float turn = Vector3.SignedAngle(toes, aim, Vector3.up);
                sole = Quaternion.AngleAxis(turn * there, Vector3.up) * sole;
                foot = Vector3.Lerp(foot, target, there) + Vector3.up * (0.07f * moving);
                knee = Vector3.Slerp(facing * Vector3.forward, aim, 0.6f);
                if (still > 0.01f)
                {
                    bones.Solve(foot, knee);
                    bones.hand.rotation = sole;
                }
            }

            public void Finish(float weight)
            {
                bones.upper.localRotation = Quaternion.Slerp(was[0], bones.upper.localRotation, weight);
                bones.lower.localRotation = Quaternion.Slerp(was[1], bones.lower.localRotation, weight);
                bones.hand.localRotation = Quaternion.Slerp(was[2], bones.hand.localRotation, weight);
            }
        }
    }
}
