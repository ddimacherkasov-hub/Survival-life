using UnityEngine;

namespace SurvivalLife.Visual
{
    // Runs after locomotion. The animated lower body stays in control of the stride.
    // Пока герой бежит и не стреляет, пистолет и узи просто в руках: руки машут и корпус качается, как в самом клипе бега.
    // Прицел, выстрел и перезарядка плавно возвращают боевую стойку (ready). Длинное оружие всегда в двух руках, качается корпус.
    public sealed class SidearmPose
    {
        private readonly Transform gun, spine, chest, head, face;
        private readonly Arm right, left;
        private readonly Transform root, hips;
        private readonly Arm rightLeg, leftLeg;
        private float standing = -1f; // 1 — стоит, 0 — идёт или бежит
        private Vector3 lastRoot;
        private const float CalmHips = 17f; // поворот таза в спокойной части клипа Idle, градусы
        private readonly SkinnedMeshRenderer body;
        private readonly Mesh relaxedMesh;
        private readonly int supportKey;
        public Transform Muzzle { get; }
        private readonly HeroHands hands;
        private readonly Transform secondGun, leftMuzzle, supportPoint, stock, triggerPoint;
        private readonly float handSpacing;
        private float kick, leftKick;
        private float shoulderWeight = -1f;
        private float ready = -1f, lift;
        private Vector3 facing;
        private readonly Transform[] posed;
        private readonly Quaternion[] clip;
        private static readonly Quaternion GripTurn = Quaternion.Euler(90, 0, 0);
        private const float RaiseSpeed = 8f, LowerSpeed = 4.5f, FacingSpeed = 900f; // в секунду; поворот — градусы
        private const float RunSway = .55f; // какая доля качания корпуса остаётся на бегу с длинным оружием

        public Transform ShotMuzzle(bool leftShot) => leftShot && leftMuzzle ? leftMuzzle : Muzzle;

        public SidearmPose(Animator a, Transform gun, Transform muzzle, Mesh grip = null,
            Transform secondGun = null, float handSpacing = 0f, HeroHands hands = null, bool moving = false)
        {
            this.gun = gun;
            Muzzle = muzzle;
            this.secondGun = secondGun;
            this.handSpacing = handSpacing;
            this.hands = hands;
            leftMuzzle = secondGun ? secondGun.Find("Muzzle") : null;
            supportPoint = gun.Find("Support");
            stock = gun.Find("Stock");
            triggerPoint = gun.Find("TriggerHand");
            chest = a.GetBoneTransform(HumanBodyBones.Chest) ?? a.GetBoneTransform(HumanBodyBones.Spine);
            spine = chest != a.GetBoneTransform(HumanBodyBones.Spine) ? a.GetBoneTransform(HumanBodyBones.Spine) : null;
            head = a.GetBoneTransform(HumanBodyBones.Head);
            face = head ? head.Find("headfront") : null;
            right = new Arm(a, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = new Arm(a, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            root = a.transform;
            lastRoot = root.position;
            if (moving) standing = 0f; // ствол сменили на бегу: таз не трогаем
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
            rightLeg = new Arm(a, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            leftLeg = new Arm(a, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            // От корпуса к кистям: в этом порядке поза смешивается с клипом
            posed = new[] { spine, chest, head, right.upper, right.lower, right.hand, left.upper, left.lower, left.hand };
            clip = new Quaternion[posed.Length];
            if (!grip) return;
            int triggerKey = grip.GetBlendShapeIndex("RightGrip");
            supportKey = grip.GetBlendShapeIndex("LeftGrip");
            var renderer = a.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!renderer || !renderer.sharedMesh || triggerKey < 0 || supportKey < 0 ||
                renderer.sharedMesh.vertexCount != grip.vertexCount || renderer.bones.Length != grip.bindposeCount) return;
            body = renderer;
            relaxedMesh = body.sharedMesh;
            body.sharedMesh = grip;
            body.SetBlendShapeWeight(triggerKey, 100);
            body.SetBlendShapeWeight(supportKey, 100);
        }

        public void ReleaseGrip()
        {
            if (!body) return;
            if (body.sharedMesh == relaxedMesh) // под бронёй сетка одна и та же: просто разжать кулаки
            {
                for (int i = 0; i < relaxedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0f);
            }
            body.sharedMesh = relaxedMesh;
        }

        /// <summary>Повернуть грудь вместе с руками и стволом (после <see cref="Present"/>), взгляд остаётся.</summary>
        public void Turn(Quaternion turn)
        {
            if (!chest) return;
            Quaternion look = head ? head.rotation : Quaternion.identity;
            chest.rotation = turn * chest.rotation;
            if (head) head.rotation = look;
        }

        public void Present(Vector3 forward, bool raised, bool fired, float reload, bool leftShot = false,
            Combat.PlayerShooter.SingleLoad load = default)
        {
            if (!gun || !chest || forward.sqrMagnitude < .001f) return;
            forward.Normalize();
            bool longGun = supportPoint && stock && triggerPoint;
            HeroHands.Act act = hands && hands.Ready ? hands.Acting(reload, load) : default;
            bool snap = fired || ready < 0f || !Application.isPlaying; // выстрел — сразу: вспышка и пуля идут от ствола
            float need = longGun || raised || reload > 0f ? 1f : 0f;
            ready = snap ? need : Mathf.MoveTowards(ready, need, Time.deltaTime * (need > ready ? RaiseSpeed : LowerSpeed));
            lift = snap ? (raised ? 1f : 0f) : Mathf.MoveTowards(lift, raised ? 1f : 0f, Time.deltaTime * RaiseSpeed);
            facing = snap || facing == Vector3.zero ? forward
                : Vector3.RotateTowards(facing, forward, FacingSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
            forward = facing;
            if (hands && hands.Ready) SteadyHips();
            for (int i = 0; i < posed.Length; i++)
            {
                if (posed[i]) clip[i] = posed[i].localRotation;
            }

            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            Vector3 shoulders = Vector3.ProjectOnPlane(right.upper.position - left.upper.position, up);
            float twist = Vector3.SignedAngle(shoulders, side, up);
            if (longGun)
            {
                float target = raised ? 1f : 0f;
                shoulderWeight = shoulderWeight < 0f || fired || !Application.isPlaying
                    ? target : Mathf.MoveTowards(shoulderWeight, target, Time.deltaTime * 7f);
                // На бегу плечи и ствол качаются вместе с шагом
                float sway = Mathf.Clamp(-twist, -30f, 30f) * RunSway * (1f - shoulderWeight) * (reload > 0f ? .3f : 1f);
                forward = Quaternion.AngleAxis(sway, up) * forward;
                side = Vector3.Cross(up, forward);
                twist += sway + 38f - act.square;
            }
            twist = Mathf.Clamp(twist, -95, 95);
            if (spine)
            {
                // Поворот делят поясница и грудь — куртка не скручивается в одном месте
                spine.rotation = Quaternion.AngleAxis(twist * .4f, up) * spine.rotation;
                twist *= .6f;
            }
            chest.rotation = Quaternion.AngleAxis(twist, up) * chest.rotation;
            if (act.lean > 0f)
            {
                // На перезарядке корпус чуть наклоняется к магазину
                if (spine) spine.rotation = Quaternion.AngleAxis(act.lean * .45f, side) * spine.rotation;
                chest.rotation = Quaternion.AngleAxis(act.lean * (spine ? .55f : 1f), side) * chest.rotation;
            }
            if (face)
            {
                Vector3 gaze = Vector3.ProjectOnPlane(face.position-head.position,up);
                head.rotation = Quaternion.FromToRotation(gaze, facing) * head.rotation;
                if (longGun)
                    head.rotation = Quaternion.AngleAxis(act.turn, up) * Quaternion.AngleAxis(act.nod, side)
                        * Quaternion.AngleAxis(-7 * shoulderWeight * (1f - act.into), forward)
                        * Quaternion.AngleAxis(5 * shoulderWeight * (1f - act.into), side) * head.rotation;
                else if (act.into > 0f)
                    head.rotation = Quaternion.AngleAxis(act.turn, up) * Quaternion.AngleAxis(act.nod, side) * head.rotation;
            }

            float reach = right.Length;
            bool gloves = hands && hands.Ready;
            float dip = gloves && !longGun ? hands.Dip(reload) : Mathf.Sin(Mathf.PI * reload);
            kick = fired && !leftShot ? 1 : Mathf.MoveTowards(kick,0,Time.deltaTime * 8);
            if (secondGun)
            {
                leftKick = fired && leftShot ? 1 : Mathf.MoveTowards(leftKick,0,Time.deltaTime * 8);
                float up2 = Mathf.SmoothStep(0f, 1f, lift);
                if (gloves)
                {
                    PairPlace(right, forward, side, up2, 0f, kick, 1, out Vector3 rightGrip, out Quaternion rightAim);
                    PairPlace(left, forward, side, up2, 0f, leftKick, -1, out Vector3 leftGrip, out Quaternion leftAim);
                    SinglePlace(forward, side, up2, dip, out Vector3 loadGrip, out Quaternion loadAim);
                    hands.PresentPair(gun, secondGun, rightGrip, rightAim, leftGrip, leftAim, loadGrip, loadAim, forward, side, reload);
                    if (Relax()) hands.Follow(gun, secondGun, 1f);
                    return;
                }
                PresentSingle(right, gun, forward, side, up2, dip, kick, 1);
                PresentSingle(left, secondGun, forward, side, up2, dip, leftKick, -1);
                if (Relax())
                {
                    Hold(right, gun, RightOffset);
                    Hold(left, secondGun, LeftOffset);
                }
                return;
            }
            if (longGun && gloves)
            {
                hands.Present(gun, stock, supportPoint, forward, side, 1 - Mathf.SmoothStep(0, 1, shoulderWeight), kick, reload, load);
                return;
            }
            if (longGun)
            {
                PresentLongGun(forward, side, dip);
                return;
            }
            SinglePlace(forward, side, Mathf.SmoothStep(0f, 1f, lift), dip, out Vector3 grip, out Quaternion aim);
            if (gloves)
            {
                hands.PresentPistol(gun, grip, aim, forward, side, reload);
                if (Relax()) hands.Follow(gun, null, Mathf.SmoothStep(0f, 1f, ready));
                return;
            }
            var wrist = grip + aim * (body ? RightOffset : new Vector3(.061f,-.016f,-.123f));
            right.Solve(wrist, side*.52f-up);
            right.hand.rotation = aim * (body ? Quaternion.Euler(90,0,0) : Quaternion.LookRotation(Vector3.down, new Vector3(-.74f,-.07f,1)));
            gun.SetPositionAndRotation(right.hand.position + (grip-wrist),aim);
            var support = gun.position + aim * (body ? new Vector3(-.07f,-.016f,-.105f) : new Vector3(-.096f,-.058f,-.097f));
            left.Solve(support - reach*dip*(up*.35f+side*.1f),-side*.52f-up);
            left.hand.rotation = aim * (body ? Quaternion.Euler(90,0,0) : Quaternion.LookRotation(Vector3.down, new Vector3(.85f,-.06f,1)));
            bool relaxed = Relax();
            if (relaxed && body) Hold(right, gun, RightOffset);
            if (body) body.SetBlendShapeWeight(supportKey, 100f * (1 - dip) * Mathf.SmoothStep(0f, 1f, ready));
        }

        /// <summary>
        /// В клипе Idle герой оглядывается, и таз ходит от −38 до +55 градусов. С оружием в руках это выглядит как
        /// лишний разворот, поэтому стоя таз держится ровно, а ступни остаются там, куда их поставил клип.
        /// </summary>
        private void SteadyHips()
        {
            float moved = Vector3.ProjectOnPlane(root.position - lastRoot, Vector3.up).magnitude;
            lastRoot = root.position;
            bool still = moved < .3f * Time.deltaTime || standing < 0f;
            standing = standing < 0f ? 1f : Mathf.MoveTowards(standing, still ? 1f : 0f, Time.deltaTime * 5f);
            if (standing <= 0f || !hips || !rightLeg.hand || !leftLeg.hand) return;
            Vector3 across = Vector3.ProjectOnPlane(rightLeg.upper.position - leftLeg.upper.position, Vector3.up);
            float turn = (CalmHips - Vector3.SignedAngle(root.right, across, Vector3.up)) * Mathf.SmoothStep(0f, 1f, standing);
            Plant right = new Plant(rightLeg, turn), left = new Plant(leftLeg, turn);
            hips.rotation = Quaternion.AngleAxis(turn, Vector3.up) * hips.rotation;
            right.Set(rightLeg);
            left.Set(leftLeg);
        }

        // Где стояла ступня и куда смотрело колено до поворота таза
        private readonly struct Plant
        {
            private readonly Vector3 foot, knee;
            private readonly Quaternion sole;

            public Plant(Arm leg, float turn)
            {
                foot = leg.hand.position;
                sole = leg.hand.rotation;
                Vector3 bend = Vector3.ProjectOnPlane(leg.lower.position - leg.upper.position, foot - leg.upper.position);
                knee = Quaternion.AngleAxis(turn * .5f, Vector3.up) * bend;
            }

            public void Set(Arm leg)
            {
                leg.Solve(foot, knee);
                leg.hand.rotation = sole;
            }
        }

        // Пистолет в двух руках
        private void SinglePlace(Vector3 forward, Vector3 side, float high, float dip, out Vector3 grip, out Quaternion aim)
        {
            Vector3 middle = (left.upper.position + right.upper.position) * .5f;
            grip = middle + right.Length * (forward * (Mathf.Lerp(.67f, .87f, high) - .34f * dip - .08f * kick)
                + Vector3.up * (Mathf.Lerp(-.29f, .03f, high) - .17f * dip + .045f * kick) + side * .035f);
            aim = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(24 * (1 - high) - 9 * kick - 20 * dip, 0, -25 * dip);
        }

        // Кисть относительно рукоятки в сжатой руке
        private static readonly Vector3 RightOffset = new Vector3(.045f, 0, -.125f);
        private static readonly Vector3 LeftOffset = new Vector3(-.063f, -.016f, -.105f);

        /// <summary>Возвращает корпусу и рукам часть клипа бега. false — стойка боевая целиком.</summary>
        private bool Relax()
        {
            if (ready >= 1f) return false;
            float weight = Mathf.SmoothStep(0f, 1f, ready);
            for (int i = 0; i < posed.Length; i++)
            {
                if (posed[i]) posed[i].localRotation = Quaternion.Slerp(clip[i], posed[i].localRotation, weight);
            }
            return true;
        }

        private static void Hold(Arm arm, Transform weapon, Vector3 offset)
        {
            Quaternion aim = arm.hand.rotation * Quaternion.Inverse(GripTurn);
            weapon.SetPositionAndRotation(arm.hand.position - aim * offset, aim);
        }

        private void PresentSingle(Arm arm, Transform weapon, Vector3 forward, Vector3 side,
            float high, float dip, float recoil, int sign)
        {
            PairPlace(arm, forward, side, high, dip, recoil, sign, out Vector3 grip, out Quaternion aim);
            var offset = aim * (sign > 0 ? RightOffset : LeftOffset);
            arm.Solve(grip + offset, side * (sign * .5f) - Vector3.up);
            arm.hand.rotation = aim * Quaternion.Euler(90,0,0);
            weapon.SetPositionAndRotation(arm.hand.position - offset, aim);
        }

        // Один из двух узи
        private void PairPlace(Arm arm, Vector3 forward, Vector3 side, float high, float dip, float recoil, int sign,
            out Vector3 grip, out Quaternion aim)
        {
            Vector3 center = (right.upper.position + left.upper.position) * .5f;
            Vector3 outwards = side * sign;
            grip = center + outwards * (handSpacing + .055f * dip)
                + arm.Length * (forward * (Mathf.Lerp(.63f,.9f,high) - .26f*dip - .065f*recoil)
                + Vector3.up * (Mathf.Lerp(-.38f,.015f,high) - .19f*dip + .04f*recoil));
            aim = Quaternion.LookRotation(forward) *
                Quaternion.Euler(30*(1-high) - 7*recoil - 23*dip, 0, sign*(5 + 24*dip));
        }

        // The prefab stores wrist targets for the closed hands and a shoulder contact point.
        private void PresentLongGun(Vector3 forward, Vector3 side, float dip)
        {
            float lowered = 1 - Mathf.SmoothStep(0, 1, shoulderWeight);
            var aim = Quaternion.LookRotation(forward) *
                Quaternion.Euler(21*lowered - 4*kick - 12*dip, -18*lowered, -25*dip);
            Vector3 shoulder = right.upper.position - side*.074f + forward*(.09f - .027f*kick)
                + Vector3.up*(.066f - .12f*lowered - .18f*dip);
            Vector3 grip = shoulder - aim * stock.localPosition;
            // Move the whole weapon if the front wrist would exceed the arm span.
            // Clamping only the wrist pulls the fingers back through the fore-end.
            Vector3 reach = grip + aim * supportPoint.localPosition - left.upper.position;
            grip += Vector3.ClampMagnitude(reach, left.Length - .012f) - reach;
            Vector3 offset = aim * triggerPoint.localPosition;
            right.Solve(grip + offset, side*.55f - Vector3.up - forward*.25f);
            right.hand.rotation = aim * triggerPoint.localRotation;
            gun.SetPositionAndRotation(right.hand.position - offset, aim);
            // Clear the fore-end before reaching back past the magazine.
            float slide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .77f, dip));
            float release = Mathf.Sin(Mathf.PI * Mathf.Clamp01(dip / .52f));
            float pull = dip * dip * dip * dip;
            Vector3 support = supportPoint.position + aim * new Vector3(
                .015f * release - .134f * slide, -.20f * dip + .045f * pull, -.21f * pull * dip);
            left.Solve(support, -side*.16f - Vector3.up);
            left.hand.rotation = supportPoint.rotation;
            if (body) body.SetBlendShapeWeight(supportKey, 100f - 34f * dip);
        }

        internal sealed class Arm
        {
            public readonly Transform upper, lower, hand;
            public float Length => Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,hand.position);

            public Arm(Animator a, HumanBodyBones shoulder, HumanBodyBones elbow, HumanBodyBones wrist)
            {
                upper = a.GetBoneTransform(shoulder);
                lower = a.GetBoneTransform(elbow);
                hand = a.GetBoneTransform(wrist);
            }

            public void Solve(Vector3 target, Vector3 pole)
            {
                Vector3 origin = upper.position;
                float a = Vector3.Distance(origin,lower.position);
                float b = Vector3.Distance(lower.position,hand.position);
                Vector3 axis = (target-origin).normalized;
                float d = Mathf.Clamp(Vector3.Distance(origin,target), Mathf.Abs(a-b)+.001f, a+b-.001f);
                float x = (a*a + d*d - b*b)/(2*d);
                float y = Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Vector3 elbow = origin + axis*x + Vector3.ProjectOnPlane(pole,axis).normalized*y;
                upper.rotation = Quaternion.FromToRotation(lower.position-origin,elbow-origin)*upper.rotation;
                lower.rotation = Quaternion.FromToRotation(hand.position-lower.position,origin+axis*d-lower.position)*lower.rotation;
            }
        }
    }
}
