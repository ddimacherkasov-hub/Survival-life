using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Осанка Паромщика и весло в его руках. Ноги и шаг — из клипов, а спину, плечи и руки ставит этот код: чужие клипы сняты с
    /// коренастых боссов, в них он складывался пополам и заламывал руки. Идёт — несёт весло как посох, лопастью вверх. Бьёт —
    /// двумя руками по ключам <see cref="SweepKeys"/> и <see cref="SlamKeys"/>. Зовёт утопленников — стучит концом о настил.
    /// Пал — весло ложится рядом. Модель весла: конец древка в нуле, лопасть к +Y, плоскость лопасти — YZ.
    /// </summary>
    public sealed partial class OarHold : MonoBehaviour
    {
        /// <summary>
        /// Кулак Паромщика в осях кисти (Y — к пальцам): ряд пальцев от мизинца к указательному, куда смотрит ладонь и где в
        /// кулаке середина древка. По этим же числам кулаки лепит FerryFists (Editor). Левая — зеркало по X.
        /// </summary>
        public static readonly Vector3 Row = new Vector3(-0.316f, 0f, -0.949f), Palm = new Vector3(-0.949f, 0f, 0.316f);
        public const float Knuckles = 0.15f, ShaftDepth = 0.05f, RowMiddle = -0.062f;

        private const float StrikeAt = 0.75f, Gap = 0.45f;  // в ударе: нижняя рука от конца древка и между кулаками, м
        private const float Length = 3.7f;
        private const float FallTime = 0.55f;

        public enum Blow { None, Sweep, Slam }

        /// <summary>Поза удара. at — время, 1 — сам удар; hand — правый кулак от середины плеч (вправо, вверх, вперёд), м;
        /// axis — куда смотрит лопасть; twist — плечи вправо, lean — наклон вперёд, градусы.</summary>
        private readonly struct Key
        {
            public readonly float at, twist, lean;
            public readonly Vector3 hand, axis;

            public Key(float at, Vector3 hand, Vector3 axis, float twist, float lean)
            {
                this.at = at;
                this.hand = hand;
                this.axis = axis.normalized;
                this.twist = twist;
                this.lean = lean;
            }
        }

        [NoAutoStaticsCleanup] private static readonly Key[] SweepKeys =
        {
            new Key(0f, new Vector3(0.6f, -0.2f, 0.55f), new Vector3(0.6f, 0.75f, 0.2f), 10f, 12f),
            new Key(0.5f, new Vector3(0.72f, -0.18f, 0.42f), new Vector3(0.9f, 0.3f, -0.3f), 42f, 10f),
            new Key(0.8f, new Vector3(0.75f, -0.2f, 0.35f), new Vector3(0.88f, 0.22f, -0.42f), 50f, 12f),
            new Key(1f, new Vector3(0.15f, -0.35f, 0.9f), new Vector3(0.05f, -0.36f, 0.93f), 2f, 20f),
            new Key(1.16f, new Vector3(-0.25f, -0.3f, 0.9f), new Vector3(-0.65f, -0.15f, 0.72f), -48f, 16f),
            new Key(1.42f, new Vector3(-0.15f, -0.25f, 0.85f), new Vector3(-0.5f, 0.3f, 0.75f), -36f, 12f),
        };

        [NoAutoStaticsCleanup] private static readonly Key[] SlamKeys =
        {
            new Key(0f, new Vector3(0.5f, -0.1f, 0.6f), new Vector3(0.3f, 0.9f, 0.2f), 6f, 12f),
            new Key(0.5f, new Vector3(0.25f, 0.8f, 0.3f), new Vector3(0.12f, 0.86f, -0.5f), 8f, 0f),
            new Key(0.8f, new Vector3(0.2f, 0.85f, 0.25f), new Vector3(0.08f, 0.66f, -0.74f), 8f, -4f),
            new Key(0.91f, new Vector3(0.12f, 0.45f, 0.85f), new Vector3(0.03f, 0.85f, 0.52f), 4f, 12f),
            new Key(1f, new Vector3(0.05f, -0.6f, 0.78f), new Vector3(0f, -0.74f, 0.67f), 0f, 30f),
            new Key(1.3f, new Vector3(0.05f, -0.58f, 0.78f), new Vector3(0f, -0.72f, 0.69f), 0f, 28f),
            new Key(1.8f, new Vector3(0.4f, -0.2f, 0.7f), new Vector3(0.25f, 0.6f, 0.6f), 6f, 16f),
        };

        private const float SweepPeak = 0.703f, SlamPeak = 0.545f; // какая доля клипа — сам удар: BossModels.cs, Recorded

        private Animator animator;
        private Transform oar;
        private HandleGrip grip;
        private Renderer body;
        private readonly Quaternion[] solved = new Quaternion[6];
        private Transform[] spine;               // от поясницы вверх
        private Transform neck, head, gaze;      // gaze — кость перед лицом
        private Transform rightCollar, leftCollar;
        private Quaternion[] rest;               // T-поза: ключицы, плечи, предплечья, кисти
        private Blow blow;
        private float blowTime, lean, twist;
        private float strike, fallen = -1f;
        private Vector3 face, fallFrom, fallAxis;
        private bool started;

        public static Vector3 Centre => Row * RowMiddle + Vector3.up * Knuckles + Palm * ShaftDepth;

        /// <summary>Взять в руки весло, которое скин повесил на правую кисть. null — модели нет.</summary>
        public static OarHold Take(GameObject boss)
        {
            var animator = boss.GetComponentInChildren<Animator>();
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform oar = hand != null ? hand.Find("FerryOar(Clone)") : null;
            if (oar == null)
            {
                return null;
            }
            var hold = animator.gameObject.AddComponent<OarHold>();
            hold.animator = animator;
            hold.oar = oar;
            hold.grip = new HandleGrip(animator, Centre, Row);
            hold.body = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            oar.SetParent(animator.transform, true);
            hold.FindBody();
            return hold;
        }

        private void FindBody()
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            gaze = head.Find("headfront");
            var chain = new List<Transform>();
            for (Transform bone = neck.parent; bone != null && bone != hips; bone = bone.parent)
            {
                chain.Insert(0, bone);
            }
            spine = chain.ToArray();
            rightCollar = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            leftCollar = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            var bones = new[] { rightCollar, leftCollar, grip.right.upper, grip.right.lower, grip.right.hand, grip.left.upper, grip.left.lower, grip.left.hand };
            rest = new Quaternion[bones.Length];
            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            for (int i = 0; i < bones.Length; i++)
            {
                string find = bones[i].name;
                int at = System.Array.FindIndex(skeleton, b => b.name == find);
                rest[i] = at >= 0 ? skeleton[at].rotation : bones[i].localRotation;
            }
        }

        /// <summary>Пал: весло выпадает из рук.</summary>
        public void Drop()
        {
            if (fallen < 0f)
            {
                fallen = 0f;
                fallFrom = oar.position;
                fallAxis = oar.up;
            }
        }

        private void LateUpdate()
        {
            if (fallen >= 0f)
            {
                Fall(Time.deltaTime);
                return;
            }
            if (!body.isVisible || !Moved())
            {
                return; // аниматор не обновлял руки: пауза или босса не видно
            }
            float sweep = State("Sweep", out float sweepShare), slam = State("Slam", out float slamShare), call = State("Roar", out float roar);
            Pose(sweep >= slam ? Blow.Sweep : Blow.Slam, sweep >= slam ? sweepShare : slamShare, Mathf.Max(sweep, slam),
                call * Knock(roar), Mathf.Lerp(10f, 30f, Mathf.Max(call, State("Stunned", out _))), Time.deltaTime);
        }

        /// <summary>Насколько аниматор сейчас в этом состоянии (0..1) и какая доля клипа прошла.</summary>
        private float State(string state, out float share)
        {
            AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
            bool here = now.IsName(state);
            share = now.normalizedTime;
            if (!animator.IsInTransition(0))
            {
                return here ? 1f : 0f;
            }
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            bool there = next.IsName(state);
            float part = animator.GetAnimatorTransitionInfo(0).normalizedTime;
            share = there ? next.normalizedTime : share;
            return (here ? 1f - part : 0f) + (there ? part : 0f);
        }

        /// <summary>Рёв: весло вверх и стук о настил, дважды.</summary>
        public static float Knock(float share)
        {
            float t = Mathf.Repeat(Mathf.Clamp(share, 0f, 0.9f) / 0.45f, 1f);
            return share >= 0.9f ? 0f : t < 0.65f ? Mathf.SmoothStep(0f, 1f, t / 0.65f) : 1f - Mathf.Pow((t - 0.65f) / 0.35f, 2f);
        }

        /// <summary>
        /// Поставить спину, руки и весло. share — доля клипа удара, weight — насколько в ударе, raise — насколько весло поднято для
        /// стука, stoop — насколько можно согнуться вне удара, градусы.
        /// </summary>
        public void Pose(Blow now, float share, float weight, float raise, float stoop, float delta)
        {
            if (weight > 0f)
            {
                blow = now;
                blowTime = share / (now == Blow.Sweep ? SweepPeak : SlamPeak);
            }
            strike = started ? Mathf.MoveTowards(strike, weight, delta * 8f) : weight;
            float w = Mathf.SmoothStep(0f, 1f, strike);
            Transform root = animator.transform;
            Vector3 forward = root.forward, side = root.right;
            Key key = At(blow == Blow.Slam ? SlamKeys : SweepKeys, blowTime);

            // Шаг качает посох: насколько рука в клипе впереди плеча
            float swing = Mathf.Clamp(Vector3.Dot(grip.right.hand.position - grip.right.upper.position, forward), -0.7f, 0.7f);
            float free = Mathf.Clamp(Vector3.Dot(grip.left.hand.position - grip.left.upper.position, forward), -0.7f, 0.7f);
            Stand(forward, stoop, key, w, delta);

            // Посох
            float high = Mathf.Clamp(grip.right.upper.position.y - root.position.y - 0.75f, 1.5f, 2.5f);
            Vector3 held = root.position + side * 0.92f + forward * (0.5f + 0.2f * swing) + Vector3.up * (high + 0.45f * raise);
            Vector3 foot = root.position + side * 0.8f + forward * (0.42f - 0.15f * swing) + Vector3.up * (0.05f + 0.45f * raise);
            Vector3 axis = (held - foot).normalized;
            float at = high;
            if (w > 0f)
            {
                Vector3 hand = (grip.right.upper.position + grip.left.upper.position) * 0.5f + side * key.hand.x + Vector3.up * key.hand.y + forward * key.hand.z;
                Vector3 tip = side * key.axis.x + Vector3.up * key.axis.y + forward * key.axis.z;
                held = Vector3.Lerp(held, hand, w);
                axis = Vector3.Slerp(axis, tip, w).normalized;
                at = Mathf.Lerp(high, StrikeAt + Gap, w);
            }
            Vector3 toLeft = axis * -Gap;
            held = w > 0.5f ? grip.WithinReach(held, toLeft) : grip.RightReach(held);
            if (w > 0f)
            {
                // Лопасть бьёт о настил, а не уходит под него
                float least = Mathf.Clamp((root.position.y + 0.1f - held.y) / (Length - at), -0.95f, 0.95f);
                if (axis.y < least)
                {
                    axis = Vector3.ProjectOnPlane(axis, Vector3.up).normalized * Mathf.Sqrt(1f - least * least) + Vector3.up * least;
                    toLeft = axis * -Gap;
                }
            }

            // Руки — от T-позы: плечо не перекручено, локти вниз и в стороны
            Vector3 across = Vector3.ProjectOnPlane(grip.right.upper.position - grip.left.upper.position, Vector3.up).normalized;
            Straighten(grip.right, 2);
            grip.Hold(true, held, axis, across * 0.7f + Vector3.down * 0.8f - forward * 0.15f);
            Hang(grip.left, across, forward, free, raise);
            if (w > 0f)
            {
                SidearmPose.Arm arm = grip.left;
                Quaternion upper = arm.upper.localRotation, lower = arm.lower.localRotation, hand = arm.hand.localRotation;
                Straighten(arm, 5);
                grip.Hold(false, held + toLeft, axis, across * -0.7f + Vector3.down * 0.8f - forward * 0.15f);
                arm.upper.localRotation = Quaternion.Slerp(upper, arm.upper.localRotation, w);
                arm.lower.localRotation = Quaternion.Slerp(lower, arm.lower.localRotation, w);
                arm.hand.localRotation = Quaternion.Slerp(hand, arm.hand.localRotation, w);
            }
            grip.Close(1f, Mathf.Lerp(0.3f, 1f, w));

            // Лопасть плашмя к удару: в боковом стоит стоймя, в остальном смотрит плоскостью вперёд
            held = grip.Handle(true);
            Vector3 flat = Vector3.Cross(w > 0.3f && blow == Blow.Sweep ? Vector3.up : side, axis).normalized;
            flat = started && Vector3.Dot(flat, face) < 0f ? -flat : flat; // с двух сторон она одинаковая
            face = started ? Vector3.Slerp(face, flat, 1f - Mathf.Exp(-14f * delta)) : flat;
            face = Vector3.ProjectOnPlane(face, axis).normalized;
            oar.SetPositionAndRotation(held - axis * at, Quaternion.LookRotation(Vector3.Cross(face, axis), axis));
            started = true;
            Remember();
        }

        /// <summary>Поза удара между ключами.</summary>
        private static Key At(Key[] keys, float time)
        {
            int i = 1;
            while (i < keys.Length - 1 && keys[i].at < time)
            {
                i++;
            }
            Key a = keys[i - 1], b = keys[i];
            float part = Mathf.InverseLerp(a.at, b.at, time);
            bool blowing = b.at > 0.85f && b.at <= 1f; // к удару разгоняется, остальное плавно
            part = blowing ? part : Mathf.SmoothStep(0f, 1f, part);
            return new Key(time, Vector3.Lerp(a.hand, b.hand, part), Vector3.Slerp(a.axis, b.axis, part),
                Mathf.Lerp(a.twist, b.twist, part), Mathf.Lerp(a.lean, b.lean, part));
        }

        /// <summary>Спина: наклон и поворот плеч делят позвонки, ключицы на месте, лицо вперёд.</summary>
        private void Stand(Vector3 forward, float stoop, Key key, float w, float delta)
        {
            Vector3 up = Vector3.up, side = Vector3.Cross(up, forward);
            Vector3 back = neck.position - spine[0].position;
            float leanNow = Mathf.Atan2(Vector3.Dot(back, forward), back.y) * Mathf.Rad2Deg;
            float rollNow = Mathf.Atan2(Vector3.Dot(back, side), back.y) * Mathf.Rad2Deg;
            Vector3 shoulders = Vector3.ProjectOnPlane(grip.right.upper.position - grip.left.upper.position, up);
            float twistNow = Vector3.SignedAngle(side, shoulders, up);
            float leanTo = Mathf.Lerp(Mathf.Clamp(leanNow, 4f, stoop), key.lean, w);
            float twistTo = Mathf.Lerp(Mathf.Clamp(twistNow, -14f, 14f), key.twist, w);
            lean = started ? Mathf.MoveTowards(lean, leanTo, delta * 240f) : leanTo;
            twist = started ? Mathf.MoveTowards(twist, twistTo, delta * 700f) : twistTo;

            // Точно с двух проходов: повороты позвонков складываются не линейно
            for (int pass = 0; pass < 2; pass++)
            {
                float turn = Mathf.DeltaAngle(twistNow, twist) / spine.Length;
                float bend = (lean - leanNow) / spine.Length, roll = Mathf.Clamp(-rollNow, -30f, 30f) * 0.7f / spine.Length;
                foreach (Transform bone in spine)
                {
                    bone.rotation = Quaternion.AngleAxis(turn, up) * Quaternion.AngleAxis(bend * 1.4f, side)
                                    * Quaternion.AngleAxis(-roll, forward) * bone.rotation;
                }
                back = neck.position - spine[0].position;
                leanNow = Mathf.Atan2(Vector3.Dot(back, forward), back.y) * Mathf.Rad2Deg;
                rollNow = Mathf.Atan2(Vector3.Dot(back, side), back.y) * Mathf.Rad2Deg;
                shoulders = Vector3.ProjectOnPlane(grip.right.upper.position - grip.left.upper.position, up);
                twistNow = Vector3.SignedAngle(side, shoulders, up);
            }
            rightCollar.localRotation = rest[0];
            leftCollar.localRotation = rest[1];
            if (gaze != null)
            {
                Vector3 look = (forward - up * 0.08f).normalized; // голова поднята, иначе сверху виден один горб
                Quaternion turnTo = Quaternion.FromToRotation((gaze.position - head.position).normalized, look);
                neck.rotation = Quaternion.Slerp(Quaternion.identity, turnTo, 0.4f) * neck.rotation;
                turnTo = Quaternion.FromToRotation((gaze.position - head.position).normalized, look);
                head.rotation = Quaternion.Slerp(Quaternion.identity, turnTo, 0.85f) * head.rotation;
            }
        }

        /// <summary>Свободная рука: висит вдоль тела и качается в шаг, на рёве отходит в сторону. swing — как далеко кисть впереди, м.</summary>
        private void Hang(SidearmPose.Arm arm, Vector3 across, Vector3 forward, float swing, float raise)
        {
            Straighten(arm, 5);
            Vector3 way = Vector3.down - across * (0.26f + 0.6f * raise) + forward * (0.02f + 0.38f * swing);
            arm.upper.rotation = Quaternion.FromToRotation(arm.lower.position - arm.upper.position, way) * arm.upper.rotation;
            float bend = 16f + 12f * Mathf.Max(0f, swing) + 20f * raise;
            arm.lower.rotation = Quaternion.AngleAxis(-bend, across) * arm.lower.rotation;
        }

        private void Straighten(SidearmPose.Arm arm, int from)
        {
            arm.upper.localRotation = rest[from];
            arm.lower.localRotation = rest[from + 1];
            arm.hand.localRotation = rest[from + 2];
        }

        private void Fall(float delta)
        {
            if (fallen >= 1f)
            {
                return;
            }
            fallen = Mathf.Min(1f, fallen + delta / FallTime);
            Transform root = animator.transform;
            float part = fallen * fallen;
            Vector3 lie = (root.forward + root.right * 0.25f).normalized;
            Vector3 place = root.position + root.right * 1.25f - lie * 1.2f + Vector3.up * 0.1f;
            Vector3 axis = Vector3.Slerp(fallAxis, lie, part);
            oar.SetPositionAndRotation(Vector3.Lerp(fallFrom, place, part), Quaternion.FromToRotation(oar.up, axis) * oar.rotation);
            if (fallen >= 1f)
            {
                oar.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, lie), lie); // лопасть плашмя
            }
        }

        private Transform Bone(int i) => i switch
        {
            0 => grip.right.upper, 1 => grip.right.lower, 2 => grip.right.hand,
            3 => grip.left.upper, 4 => grip.left.lower, _ => grip.left.hand,
        };

        private void Remember()
        {
            for (int i = 0; i < solved.Length; i++)
            {
                solved[i] = Bone(i).localRotation;
            }
        }

        private bool Moved()
        {
            for (int i = 0; started && i < solved.Length; i++)
            {
                if (Bone(i).localRotation != solved[i])
                {
                    return true;
                }
            }
            return !started;
        }
    }
}
