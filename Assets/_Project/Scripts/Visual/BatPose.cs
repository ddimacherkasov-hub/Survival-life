using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Взмах двумя руками поверх ходьбы (аниматор ведёт ноги): отвёл → ударил → довёл → вернул ствол. Как именно бьёт,
    /// задаёт <see cref="MeleeSwing"/>. Модель: хват правой руки в нуле, конец вдоль +Y, лезвие к +Z.
    /// Зовётся после позы оружия (<see cref="SidearmPose"/>).
    /// </summary>
    internal sealed class BatPose : IMeleeSwing
    {
        private const float BlendIn = 0.07f;
        private const float BlendOut = 0.14f;

        /// <summary>Поза в один момент удара. Углы в градусах от направления удара, плюс — вправо и вверх.</summary>
        private readonly struct Key
        {
            public readonly float handYaw, handReach, handHeight; // где правая кисть от середины плеч, метров
            public readonly float yaw, pitch;                     // куда смотрит конец биты
            public readonly float twist, lean;                    // плечи вправо, корпус вперёд

            public Key(float handYaw, float handReach, float handHeight, float yaw, float pitch, float twist, float lean)
            {
                this.handYaw = handYaw;
                this.handReach = handReach;
                this.handHeight = handHeight;
                this.yaw = yaw;
                this.pitch = pitch;
                this.twist = twist;
                this.lean = lean;
            }

            /// <summary>Всё, кроме направления биты: оно идёт по дуге.</summary>
            public static Key Lerp(in Key a, in Key b, float t) => new Key(
                Mathf.Lerp(a.handYaw, b.handYaw, t), Mathf.Lerp(a.handReach, b.handReach, t),
                Mathf.Lerp(a.handHeight, b.handHeight, t), b.yaw, b.pitch,
                Mathf.Lerp(a.twist, b.twist, t), Mathf.Lerp(a.lean, b.lean, t));

            public Vector3 Tip(Vector3 forward) => Quaternion.AngleAxis(yaw, Vector3.up) *
                (Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, forward)) * forward);
        }

        // Старт, замах, попадание, доводка
        private static readonly Key[] Side =
        {
            new Key(35f, 0.3f, -0.22f, 60f, 60f, 20f, 0f),
            new Key(52f, 0.36f, -0.07f, 150f, 50f, 48f, -4f),
            new Key(10f, 0.36f, -0.24f, 0f, -6f, -10f, 10f),
            new Key(-48f, 0.33f, -0.14f, -125f, 25f, -52f, 6f),
        };
        private static readonly Key[] Chop =
        {
            new Key(32f, 0.32f, -0.18f, 90f, 72f, 20f, 0f),
            new Key(36f, 0.3f, 0.12f, 158f, 42f, 36f, -9f),
            new Key(6f, 0.38f, -0.24f, -4f, -10f, -6f, 20f),
            new Key(-16f, 0.34f, -0.4f, -28f, -48f, -24f, 26f),
        };
        private static readonly Key[] Slash =
        {
            new Key(35f, 0.32f, -0.16f, 90f, 62f, 20f, 0f),
            new Key(48f, 0.32f, 0.06f, 132f, 42f, 40f, -5f),
            new Key(6f, 0.38f, -0.2f, -6f, 0f, -10f, 10f),
            new Key(-42f, 0.35f, -0.32f, -86f, -30f, -44f, 12f),
        };

        private readonly Transform bat;
        private readonly Key[] keys;
        private readonly float handGap;
        private readonly HandleGrip grip;
        private readonly MeleeTorso torso;

        public BatPose(Animator animator, Transform bat, MeleeWeaponData weapon, HandleGrip grip)
        {
            this.bat = bat;
            this.grip = grip;
            keys = weapon.swing == MeleeSwing.Chop ? Chop : weapon.swing == MeleeSwing.Slash ? Slash : Side;
            handGap = weapon.handGap;
            torso = new MeleeTorso(animator, grip);
        }

        /// <summary>Поставить руки и биту. Возвращает, насколько поза включена (0..1).</summary>
        public float Apply(Vector3 forward, float time, float hitTime, float swingTime)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / BlendIn, (swingTime - time) / BlendOut));
            if (weight <= 0f)
            {
                return 0f;
            }

            // Замах — половина времени до удара, потом бита разгоняется и гаснет на доводке
            float windup = hitTime * 0.55f;
            float at = time < windup ? Mathf.SmoothStep(0f, 1f, time / windup)
                : time < hitTime ? 1f + Mathf.Pow((time - windup) / (hitTime - windup), 1.6f)
                : 2f + Mathf.Sqrt(Mathf.Clamp01((time - hitTime) / (swingTime - BlendOut * 0.6f - hitTime)));
            int from = Segment(at);
            Key key = Key.Lerp(keys[from], keys[from + 1], at - from);
            torso.Turn(forward, key.twist, key.lean);

            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 tip = Tip(at, forward);
            Vector3 hands = torso.Shoulders + Quaternion.AngleAxis(key.handYaw, Vector3.up) * forward * key.handReach +
                            Vector3.up * key.handHeight;
            hands = grip.WithinReach(hands, -tip * handGap);
            grip.Hold(true, hands, tip, side * 0.7f - Vector3.up);
            grip.Hold(false, hands - tip * handGap, tip, -side * 0.7f - Vector3.up);

            // Бита держится за правую кисть: пока поза включается, рукоять не отрывается от руки
            Quaternion held = Quaternion.Inverse(grip.right.hand.rotation) * Quaternion.LookRotation(Edge(at, tip, forward), tip);
            torso.Blend(weight);
            grip.Close(weight);
            bat.SetPositionAndRotation(grip.RightHandle, grip.right.hand.rotation * held);
            return weight;
        }

        /// <summary>Лезвием туда, куда идёт взмах: у топора и катаны это видно, бите всё равно.</summary>
        private Vector3 Edge(float at, Vector3 tip, Vector3 forward)
        {
            at = Mathf.Clamp(at, 1.05f, 2.95f);
            Vector3 way = Tip(at + 0.05f, forward) - Tip(at - 0.05f, forward);
            return Vector3.ProjectOnPlane(way, tip);
        }

        /// <summary>Куда смотрит конец: от позы к позе кратчайшей дугой.</summary>
        private Vector3 Tip(float at, Vector3 forward)
        {
            int i = Segment(at);
            return Vector3.Slerp(keys[i].Tip(forward), keys[i + 1].Tip(forward), at - i).normalized;
        }

        private int Segment(float at) => Mathf.Clamp(Mathf.FloorToInt(at), 0, keys.Length - 2);
    }
}
