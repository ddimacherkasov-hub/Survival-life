using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Кулаки на рукояти ближнего боя: пальцы сжаты вокруг неё (формы RightFist и LeftFist в Art/Sidearm/HeroPistolGrip.asset),
    /// кисть повёрнута так, чтобы продолжать предплечье, а не ломаться в запястье.
    /// </summary>
    internal sealed class HandleGrip
    {
        // Рукоять в сжатом кулаке, оси кисти: середина и направление к большому пальцу. По ним слеплены формы кулаков
        private static readonly Vector3 RightCentre = new Vector3(-0.034f, 0.096f, 0f);
        private static readonly Vector3 LeftCentre = new Vector3(0.03f, 0.104f, 0f);
        private static readonly Vector3 Along = new Vector3(0f, 0.2419f, -0.9703f);

        private const float MaxBend = 42f;   // запястье не сгибается сильнее, градусов
        private const float MaxSlant = 24f;  // насколько рукоять может лечь в кулаке наискось
        private const float MaxRoll = 70f;   // насколько кисть проворачивается вокруг рукояти, если запись удара ломает запястье

        public readonly SidearmPose.Arm right;
        public readonly SidearmPose.Arm left;
        private readonly SkinnedMeshRenderer body;
        private readonly Vector3 rightCentre = RightCentre, leftCentre = LeftCentre, rightAlong = Along, leftAlong = Along;
        private Mesh mesh;
        private int rightFist = -1, leftFist = -1, rightGrip = -1, leftGrip = -1;
        private bool closed;
        private readonly HeroHands hands; // новые кисти героя: сжимаются они, а не старые кулаки тела

        public HandleGrip(Animator animator)
        {
            right = new SidearmPose.Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            body = animator.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        /// <summary>Герой рейда: рукоять лежит в новых перчатках. <paramref name="gloves"/> нет — старые кулаки.</summary>
        public HandleGrip(Animator animator, HeroHands gloves) : this(animator)
        {
            if (!gloves || gloves.Grasp(true).along == Vector3.zero)
            {
                return;
            }
            hands = gloves;
            float size = right.hand.lossyScale.x;
            rightCentre = gloves.Grasp(true).centre / size;
            leftCentre = gloves.Grasp(false).centre / size;
            rightAlong = gloves.Grasp(true).along.normalized;
            leftAlong = gloves.Grasp(false).along.normalized;
        }

        /// <summary>
        /// Кисть взята из записи удара: довернуть её, чтобы рукоять легла в перчатку так же, как в старый кулак. Если запястье
        /// от этого переломилось, кисть проворачивается вокруг рукояти: оружие смотрит туда же, рука прямее.
        /// </summary>
        public void Fit()
        {
            if (!hands)
            {
                return;
            }
            Transform hand = right.hand;
            hand.rotation *= Quaternion.FromToRotation(rightAlong, Along);
            Vector3 forearm = hand.position - right.lower.position;
            float bend = Vector3.Angle(hand.up, forearm);
            if (bend <= MaxBend)
            {
                return;
            }
            Vector3 along = hand.rotation * rightAlong;
            Vector3 now = Vector3.ProjectOnPlane(hand.up, along), straight = Vector3.ProjectOnPlane(forearm, along);
            if (now.sqrMagnitude > 0.0001f && straight.sqrMagnitude > 0.0001f)
            {
                float turn = Mathf.Clamp(Vector3.SignedAngle(now, straight, along), -MaxRoll, MaxRoll);
                hand.rotation = Quaternion.AngleAxis(turn * Mathf.InverseLerp(MaxBend, MaxBend + 30f, bend), along) * hand.rotation;
            }
            bend = Vector3.Angle(hand.up, forearm);
            if (bend > MaxBend)
            {
                hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hand.up, forearm),
                    Mathf.Min(bend - MaxBend, MaxSlant) / bend) * hand.rotation;
            }
        }

        /// <summary>Правый кулак тянется к рукояти, которая ещё летит из-за спины: <paramref name="share"/> 1 — держит её.</summary>
        public void Reach(Vector3 handle, float share, Vector3 elbow)
        {
            Vector3 target = Vector3.Lerp(RightHandle, handle, share);
            Vector3 pole = Vector3.ProjectOnPlane(right.lower.position - right.upper.position, target - right.upper.position).normalized;
            pole = Vector3.Lerp(pole, elbow, share * 0.6f);
            for (int i = 0; i < 2; i++)
            {
                right.Solve(right.hand.position + target - RightHandle, pole);
            }
            if (hands)
            {
                hands.Settle();
            }
        }

        /// <summary>То же, но кулак берётся за рукоять как следует: <paramref name="along"/> — вдоль неё, в сторону большого пальца.</summary>
        public void Take(Vector3 handle, Vector3 along, float share, Vector3 elbow)
        {
            Quaternion upper = right.upper.rotation, lower = right.lower.rotation, hand = right.hand.rotation;
            Hold(true, handle, along, elbow);
            Quaternion toUpper = right.upper.rotation, toLower = right.lower.rotation, toHand = right.hand.rotation;
            right.upper.rotation = Quaternion.Slerp(upper, toUpper, share);
            right.lower.rotation = Quaternion.Slerp(lower, toLower, share);
            right.hand.rotation = Quaternion.Slerp(hand, toHand, share);
            if (hands)
            {
                hands.Settle();
            }
        }

        /// <summary>Чужая кисть, не героя: где в правом кулаке рукоять и куда смотрит. Левая — зеркало.</summary>
        public HandleGrip(Animator animator, Vector3 centre, Vector3 along) : this(animator)
        {
            rightCentre = centre;
            rightAlong = along.normalized;
            leftCentre = new Vector3(-centre.x, centre.y, centre.z);
            leftAlong = new Vector3(-rightAlong.x, rightAlong.y, rightAlong.z);
        }

        /// <summary>Сдвинуть рукоять туда, куда достанет правая рука.</summary>
        public Vector3 RightReach(Vector3 grip) => Near(grip, right);

        /// <summary>Сдвинуть рукоять так, чтобы до неё достали обе руки.</summary>
        public Vector3 WithinReach(Vector3 grip, Vector3 toLeft)
        {
            for (int i = 0; i < 3; i++)
            {
                grip = Near(grip, right);
                grip = Near(grip + toLeft, left) - toLeft;
            }
            return grip;
        }

        private static Vector3 Near(Vector3 point, SidearmPose.Arm arm) =>
            arm.upper.position + Vector3.ClampMagnitude(point - arm.upper.position, arm.Length * 0.97f);

        /// <summary>Взяться за рукоять в точке grip. along — вдоль рукояти, в сторону большого пальца.</summary>
        public void Hold(bool rightHand, Vector3 grip, Vector3 along, Vector3 pole)
        {
            SidearmPose.Arm arm = rightHand ? right : left;
            Vector3 centre = Centre(rightHand, arm);
            Vector3 own = rightHand ? rightAlong : leftAlong;
            Quaternion fist = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, own), own));
            Quaternion hand = arm.hand.rotation;
            Vector3 forearm = grip - (arm.upper.position + pole.normalized * (arm.Length * 0.4f));
            for (int i = 0; i < 5; i++)
            {
                Vector3 fingers = Vector3.ProjectOnPlane(forearm, along);
                if (fingers.sqrMagnitude < 0.0001f)
                {
                    fingers = Vector3.ProjectOnPlane(Vector3.down, along);
                }
                hand = Quaternion.LookRotation(fingers, along) * fist;
                float bend = Vector3.Angle(hand * Vector3.up, forearm);
                if (bend > MaxBend)
                {
                    Quaternion straight = Quaternion.FromToRotation(hand * Vector3.up, forearm);
                    hand = Quaternion.Slerp(Quaternion.identity, straight, Mathf.Min(bend - MaxBend, MaxSlant) / bend) * hand;
                }
                arm.Solve(grip - hand * centre, pole);
                forearm = arm.hand.position - arm.lower.position;
            }
            arm.hand.rotation = hand;
            ShareTwist(arm);
        }

        /// <summary>Половину поворота кисти вокруг своей оси берёт предплечье: рукав не перекручивается у запястья.</summary>
        private static void ShareTwist(SidearmPose.Arm arm)
        {
            Vector3 axis = arm.hand.localPosition.normalized;
            Quaternion local = arm.hand.localRotation;
            float dot = Vector3.Dot(new Vector3(local.x, local.y, local.z), axis);
            float angle = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(dot, local.w) * Mathf.Rad2Deg);
            Quaternion half = Quaternion.AngleAxis(angle * 0.5f, axis);
            arm.lower.localRotation *= half;
            arm.hand.localRotation = Quaternion.Inverse(half) * local;
        }

        private Vector3 Centre(bool rightHand, SidearmPose.Arm arm) =>
            (rightHand ? rightCentre : leftCentre) * arm.hand.lossyScale.x;

        /// <summary>Середина рукояти в правом кулаке, как он сейчас стоит.</summary>
        public Vector3 RightHandle => Handle(true);

        public Vector3 Handle(bool rightHand)
        {
            SidearmPose.Arm arm = rightHand ? right : left;
            return arm.hand.position + arm.hand.rotation * Centre(rightHand, arm);
        }

        /// <summary>Куда смотрит рукоять в кулаке: в сторону большого пальца.</summary>
        public Vector3 HandleAxis(bool rightHand) => (rightHand ? right : left).hand.rotation * (rightHand ? rightAlong : leftAlong);

        /// <summary>Сжать кулаки: 0 — руки как для ствола, 1 — на рукояти.</summary>
        public void Close(float weight) => Close(weight, weight);

        public void Close(float weight, float leftWeight)
        {
            if (body == null || (weight <= 0f && !closed))
            {
                return;
            }
            closed = weight > 0f;
            if (hands)
            {
                hands.Fists(weight, leftWeight);
                return;
            }
            if (mesh != body.sharedMesh)
            {
                mesh = body.sharedMesh;
                rightFist = mesh.GetBlendShapeIndex("RightFist");
                leftFist = mesh.GetBlendShapeIndex("LeftFist");
                rightGrip = mesh.GetBlendShapeIndex("RightGrip");
                leftGrip = mesh.GetBlendShapeIndex("LeftGrip");
            }
            if (rightFist < 0 || leftFist < 0)
            {
                return;
            }
            body.SetBlendShapeWeight(rightFist, 100f * weight);
            body.SetBlendShapeWeight(leftFist, 100f * leftWeight);
            if (rightGrip < 0 || leftGrip < 0)
            {
                return; // хвата для ствола у этой модели нет
            }
            body.SetBlendShapeWeight(rightGrip, 100f * (1f - weight));
            body.SetBlendShapeWeight(leftGrip, 100f * (1f - leftWeight));
        }
    }

    /// <summary>Взмах оружием в руках. Возвращает, насколько поза включена (0..1).</summary>
    internal interface IMeleeSwing
    {
        float Apply(Vector3 forward, float time, float hitTime, float swingTime);
    }

    /// <summary>Корпус при ударе: поворот и наклон делят поясница и грудь, лицо остаётся повёрнутым к цели.</summary>
    internal sealed class MeleeTorso
    {
        private readonly Transform spine;
        private readonly Transform chest;
        private readonly Transform head;
        private readonly HandleGrip grip;
        private readonly Transform[] bones;
        private readonly Quaternion[] before;

        public Vector3 Shoulders => (grip.right.upper.position + grip.left.upper.position) * 0.5f;

        public MeleeTorso(Animator animator, HandleGrip grip)
        {
            this.grip = grip;
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? spine;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            bones = new[]
            {
                spine, chest, head, grip.right.upper, grip.right.lower, grip.right.hand,
                grip.left.upper, grip.left.lower, grip.left.hand,
            };
            before = new Quaternion[bones.Length];
        }

        /// <summary>twist — плечи вправо от направления удара, lean — наклон вперёд, градусы.</summary>
        public void Turn(Vector3 forward, float twist, float lean)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                before[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            }
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            Quaternion gaze = head != null ? head.rotation : Quaternion.identity;
            Vector3 shoulders = Vector3.ProjectOnPlane(grip.right.upper.position - grip.left.upper.position, up);
            float turn = Mathf.Clamp(Vector3.SignedAngle(shoulders, side, up) + twist, -100f, 100f);
            float share = spine != chest ? 0.45f : 0f;
            if (share > 0f)
            {
                spine.rotation = Quaternion.AngleAxis(lean * share, side) * Quaternion.AngleAxis(turn * share, up) * spine.rotation;
            }
            chest.rotation = Quaternion.AngleAxis(lean * (1f - share), side) * Quaternion.AngleAxis(turn * (1f - share), up) * chest.rotation;
            if (head != null)
            {
                head.rotation = Quaternion.Slerp(head.rotation, gaze, 0.8f);
            }
        }

        /// <summary>Смешать собранную позу с той, что была до неё.</summary>
        public void Blend(float weight)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    bones[i].localRotation = Quaternion.Slerp(before[i], bones[i].localRotation, weight);
                }
            }
        }
    }
}
