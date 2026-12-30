using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Укол длинным древком («Острога»): отвёл назад у бедра → выпад с шагом левой → вернул. Правая рука сзади толкает, левая
    /// впереди только направляет: на выпаде древко едет сквозь неё. На ходу ноги остаются за аниматором.
    /// Модель: хват правой руки в нуле, остриё вдоль +Y, лезвие шириной вдоль Z. Зовётся после позы оружия.
    /// </summary>
    internal sealed class ThrustSwing : IMeleeSwing
    {
        private const float BlendIn = 0.08f;
        private const float BlendOut = 0.2f;

        /// <summary>Поза в один момент. Метры и градусы от направления удара: x — вправо, y — вверх, z — вперёд.</summary>
        private struct Key
        {
            public float at;          // 0 — начало, 1 — попадание, 2 — конец
            public Vector3 hand;      // правая рука от середины плеч
            public float gap;         // насколько левая впереди правой
            public Vector2 tip;       // куда смотрит остриё: вправо и вверх
            public float twist, lean; // плечи вправо, корпус вперёд
            public Vector2 hips;      // таз: вниз, вперёд
        }

        private static readonly Key[] Keys =
        {
            new Key { at = 0f, hand = new Vector3(0.24f, -0.36f, 0.04f), gap = 0.44f, tip = new Vector2(-6f, 8f), twist = 28f, lean = 4f, hips = new Vector2(0.02f, 0f) },
            new Key { at = 0.4f, hand = new Vector3(0.27f, -0.28f, -0.16f), gap = 0.52f, tip = new Vector2(-5f, 4f), twist = 48f, lean = -4f, hips = new Vector2(0.05f, -0.07f) },
            new Key { at = 0.66f, hand = new Vector3(0.27f, -0.26f, -0.2f), gap = 0.54f, tip = new Vector2(-4f, 2f), twist = 52f, lean = -5f, hips = new Vector2(0.06f, -0.08f) },
            new Key { at = 1f, hand = new Vector3(0.12f, -0.2f, 0.42f), gap = 0.13f, tip = new Vector2(0f, -3f), twist = -24f, lean = 22f, hips = new Vector2(0.1f, 0.17f) },
            new Key { at = 1.22f, hand = new Vector3(0.11f, -0.21f, 0.43f), gap = 0.12f, tip = new Vector2(0f, -4f), twist = -26f, lean = 23f, hips = new Vector2(0.1f, 0.18f) },
            new Key { at = 1.6f, hand = new Vector3(0.2f, -0.32f, 0.12f), gap = 0.36f, tip = new Vector2(-4f, 4f), twist = 14f, lean = 8f, hips = new Vector2(0.04f, 0.05f) },
            new Key { at = 2f, hand = new Vector3(0.24f, -0.36f, 0.04f), gap = 0.44f, tip = new Vector2(-6f, 10f), twist = 26f, lean = 4f, hips = new Vector2(0.02f, 0f) },
        };

        // Стойка: левая впереди, правая сзади и развёрнута наружу. Вправо, вперёд, разворот
        private static readonly Vector3 LeftFoot = new Vector3(-0.12f, 0.46f, 2f);
        private static readonly Vector3 RightFoot = new Vector3(0.16f, -0.34f, 46f);

        private readonly Transform root;
        private readonly Transform weapon;
        private readonly Transform hips;
        private readonly HandleGrip grip;
        private readonly MeleeTorso torso;
        private readonly BodySwing.Leg left, right;
        private Vector3 lastRoot;
        private float still = 1f;

        public ThrustSwing(Animator animator, Transform weapon, HandleGrip grip)
        {
            root = animator.transform;
            this.weapon = weapon;
            this.grip = grip;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            torso = new MeleeTorso(animator, grip);
            left = new BodySwing.Leg(animator, false);
            right = new BodySwing.Leg(animator, true);
            lastRoot = root.position;
        }

        public float Apply(Vector3 forward, float time, float hitTime, float swingTime)
        {
            // Стоит — работают и ноги, идёт — только корпус
            Vector3 moved = Vector3.ProjectOnPlane(root.position - lastRoot, Vector3.up);
            lastRoot = root.position;
            bool walking = Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.4f && moved.magnitude < 1f;
            still = Mathf.MoveTowards(still, walking ? 0f : 1f, Time.deltaTime * 6f);
            return Pose(forward, time, hitTime, swingTime, still);
        }

        internal float Pose(Vector3 forward, float time, float hitTime, float swingTime, float legsShare)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / BlendIn, (swingTime - time) / BlendOut));
            if (weight <= 0f)
            {
                return 0f;
            }
            float at = time < hitTime ? time / hitTime : 1f + (time - hitTime) / Mathf.Max(0.05f, swingTime - hitTime);
            Key key = Sample(at);
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            Quaternion facing = Quaternion.LookRotation(forward, up);

            // Ноги: на выпаде шаг левой, в конце обе возвращаются под героя
            left.Remember();
            right.Remember();
            hips.position += (forward * key.hips.y - up * key.hips.x) * (legsShare * weight);
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.45f, 2f, at));
            left.Stand(root.position, facing, LeftFoot, Mathf.InverseLerp(0.55f, 1f, at), back, legsShare);
            right.Stand(root.position, facing, RightFoot, Mathf.InverseLerp(0f, 0.45f, at), back, legsShare);

            torso.Turn(forward, key.twist, key.lean);
            Vector3 tip = facing * (Quaternion.Euler(-key.tip.y, key.tip.x, 0f) * Vector3.forward);
            Vector3 toLeft = tip * key.gap;
            Vector3 hand = grip.WithinReach(torso.Shoulders + facing * key.hand, toLeft);
            grip.Hold(true, hand, tip, side * 0.5f - up * 0.7f - forward * 0.4f);
            grip.Hold(false, hand + toLeft, tip, side * -0.5f - up);

            // Лезвие лежит плашмя: сверху видно его ширину
            Quaternion held = Quaternion.Inverse(grip.right.hand.rotation) * Quaternion.LookRotation(side, tip);
            torso.Blend(weight);
            left.Finish(weight);
            right.Finish(weight);
            grip.Close(weight);
            weapon.SetPositionAndRotation(grip.RightHandle, grip.right.hand.rotation * held);
            return weight;
        }

        private static Key Sample(float at)
        {
            int i = 0;
            while (i < Keys.Length - 2 && at >= Keys[i + 1].at)
            {
                i++;
            }
            ref readonly Key a = ref Keys[i];
            ref readonly Key b = ref Keys[i + 1];
            float t = Mathf.InverseLerp(a.at, b.at, at);
            t = b.at == 1f ? t * t * (2f - t) : Mathf.SmoothStep(0f, 1f, t); // к удару разгоняется
            return new Key
            {
                hand = Vector3.Lerp(a.hand, b.hand, t),
                gap = Mathf.Lerp(a.gap, b.gap, t),
                tip = Vector2.Lerp(a.tip, b.tip, t),
                twist = Mathf.Lerp(a.twist, b.twist, t),
                lean = Mathf.Lerp(a.lean, b.lean, t),
                hips = Vector2.Lerp(a.hips, b.hips, t),
            };
        }
    }
}
