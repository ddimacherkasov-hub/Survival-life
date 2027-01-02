using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Новые кисти героя на длинном стволе: пальцы лежат на рукоятке и цевье, при перезарядке левая рука вынимает
    /// пустой магазин, берёт полный из подсумка и ставит на место. Числа — <see cref="HeroHandsData"/>.
    /// Зовёт <see cref="SidearmPose"/> вместо старого хвата; сам ставится из <see cref="CharacterVisual"/>.
    /// </summary>
    public sealed class HeroHands : MonoBehaviour
    {
        // Ход перезарядки, доли её времени
        private const float GripAt = 0.13f, PullAt = 0.19f, OutAt = 0.27f, BagAt = 0.44f, TakeAt = 0.50f, LiftAt = 0.56f,
            UnderAt = 0.72f, SeatAt = 0.79f, LeaveAt = 0.83f, HomeAt = 0.95f;
        private const float Dip = 0.988f; // наклон ствола на примерке
        private const float Shallow = 0.55f; // в подсумке видна только верхняя часть магазина

        private HeroHandsData data;
        private HeroHandsData.Gun gun;
        private SkinnedMeshRenderer body, left, right, closed, open;
        private Mesh ownBody;
        private Animator animator;
        private Transform hips;
        private SidearmPose.Arm rightArm, leftArm;
        private Turn rightTurn, leftTurn;
        private Transform magazine;
        private MeshFilter frame;
        private Vector3 magScale = Vector3.one, magSeat;
        private Quaternion magTurn = Quaternion.identity;
        private Vector3 fallFrom;
        private Quaternion fallTurn;
        private float fallStart = -1f;
        private bool shown;

        public bool Ready => gun != null && shown;

        /// <summary>Поставить на героя. null — данных нет или это не герой рейда.</summary>
        public static HeroHands On(Animator animator, CharacterSkin skin)
        {
            HeroHandsData data = HeroHandsData.Get();
            if (!data || !skin || !skin.pistolGripMesh || !animator) return null;
            if (animator.TryGetComponent(out HeroHands known)) return known;
            var body = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!body || !data.bareBody || body.bones.Length != data.bareBody.bindposeCount) return null;
            var hands = animator.gameObject.AddComponent<HeroHands>();
            hands.Build(data, animator, body);
            return hands;
        }

        private void Build(HeroHandsData source, Animator hero3D, SkinnedMeshRenderer hero)
        {
            data = source;
            animator = hero3D;
            body = hero;
            left = data.left.Put(body, data.glove);
            right = data.right.Put(body, data.glove);
            closed = data.pouchClosed.Put(body, data.pouch);
            open = data.pouchOpen.Put(body, data.pouch);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            rightArm = new SidearmPose.Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            leftArm = new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            rightTurn = new Turn(data.right.mesh);
            leftTurn = new Turn(data.left.mesh);
            Open(false);
            Show(false);
            var flash = GetComponentInParent<HitFlash>();
            if (flash) flash.Refresh(); // мигать при попадании должны и перчатки
        }

        /// <summary>Взяли другой ствол. false — для него новых рук ещё нет, работает старый хват.</summary>
        public bool Take(Transform held, WeaponData weapon)
        {
            Show(false);
            gun = held && weapon ? data.Of(weapon.Family) : null;
            magazine = null;
            fallStart = -1f;
            if (gun == null) return false;
            FindMagazine(held);
            Show(true);
            return true;
        }

        private void FindMagazine(Transform held)
        {
            // Обвес «магазин» уже лежит отдельной деталью, штатный вырезан из модели заранее
            foreach (MeshFilter part in held.GetComponentsInChildren<MeshFilter>())
            {
                if (part.transform != held && part.sharedMesh && part.sharedMesh.name.Contains("Magazine")) magazine = part.transform;
            }
            if (!magazine && gun.body && gun.magazine && held.TryGetComponent(out frame))
            {
                frame.sharedMesh = gun.body;
                var part = new GameObject("Magazine");
                part.layer = held.gameObject.layer;
                part.transform.SetParent(held, false);
                part.AddComponent<MeshFilter>().sharedMesh = gun.magazine;
                part.AddComponent<MeshRenderer>().sharedMaterials = held.GetComponent<MeshRenderer>().sharedMaterials;
                magazine = part.transform;
            }
            if (!magazine) return;
            magSeat = magazine.localPosition;
            magTurn = magazine.localRotation;
            magScale = magazine.localScale;
        }

        /// <summary>Старые кисти (удар битой, груз в руках) или новые.</summary>
        public void Show(bool on)
        {
            on &= gun != null;
            if (on && !shown)
            {
                ownBody = body.sharedMesh;
                body.sharedMesh = data.bareBody;
            }
            else if (!on && shown && body && ownBody)
            {
                body.sharedMesh = ownBody;
            }
            shown = on;
            if (left) left.enabled = on;
            if (right) right.enabled = on;
        }

        private void Open(bool on)
        {
            if (open) open.enabled = on;
            if (closed) closed.enabled = !on;
        }

        // ---------- Поза ----------

        /// <summary>
        /// Поставить ствол и обе руки. Корпус уже повёрнут. <paramref name="lowered"/>: 1 — ствол опущен на бегу.
        /// </summary>
        internal void Present(Transform weapon, Transform stock, Transform support, Vector3 forward, Vector3 side,
            float lowered, float kick, float reload)
        {
            Vector3 up = Vector3.up;
            float into = reload > 0f ? Ease(0f, 0.11f, reload) * (1f - Ease(0.86f, 1f, reload)) : 0f;
            float dip = Dip * into;
            lowered *= 1f - into;
            HeroHandsData.Load load = gun.reload;
            Quaternion aim = Quaternion.LookRotation(forward) *
                Quaternion.Euler(21f * lowered - 4f * kick - 12f * dip, -18f * lowered, -25f * dip);
            Vector3 shoulderPoint = rightArm.upper.position - side * .074f + forward * (.09f - .027f * kick)
                + up * (.066f - .12f * lowered - .18f * dip);
            Vector3 grip = shoulderPoint - aim * stock.localPosition;
            Vector3 reach = grip + aim * support.localPosition - leftArm.upper.position;
            grip += Vector3.ClampMagnitude(reach, leftArm.Length - .012f) - reach;
            grip += forward * Mathf.Lerp(gun.hold.fw, load.fw, into) + (side * load.sd + up * load.up) * into;
            aim = Quaternion.AngleAxis(load.yaw * into, up) * Quaternion.AngleAxis(load.roll * into, forward) * aim;

            // Правая рука: ствол идёт за кистью, чтобы пальцы не отходили от рукоятки
            Place(rightArm, grip + aim * Vector3.Lerp(gun.hold.right.p, load.right.p, into), aim * Quaternion.Slerp(gun.hold.right.q, load.right.q, into),
                Vector3.Lerp(side * .25f - up, side - up * .6f, into), rightTurn);
            Vector3 missed = rightArm.hand.position - (grip + aim * Vector3.Lerp(gun.hold.right.p, load.right.p, into));
            weapon.SetPositionAndRotation(grip + missed, aim);
            Fingers(right, gun.id, load.right.p == gun.hold.right.p ? null : gun.id + "_r", into);
            LeftHand(weapon, side, forward, reload);
        }

        private void LeftHand(Transform weapon, Vector3 side, Vector3 forward, float t)
        {
            HeroHandsData.Load load = gun.reload;
            Pose hold = On(weapon, gun.hold.left);
            Vector3 holdPole = side * -.6f - Vector3.up;
            string id = gun.id;
            if (t <= 0f || gun.bag == null || gun.bag.left.p == Vector3.zero)
            {
                Place(leftArm, hold.position, hold.rotation, holdPole, leftTurn);
                Fingers(left, id, null, 0f);
                Open(false);
                Seat();
                return;
            }
            Vector3 workPole = side * -.7f - Vector3.up, bagPole = side * -.9f - Vector3.up * .5f;
            Pose seated = On(weapon, load.left);
            Pose near = seated;
            near.position += weapon.rotation * new Vector3(-.07f, -.02f, .03f);
            Pose pulled = seated;
            pulled.position += weapon.rotation * load.pull;
            Pose bag = On(hips, gun.bag.left);
            Pose over = bag;
            over.position += Vector3.up * .13f + side * -.03f;
            Pose under = seated;
            under.position += weapon.rotation * (load.pull * 1.9f);

            Pose hand;
            Vector3 pole;
            string from, to;
            float q;
            if (t < GripAt)
            {
                q = Ease(0.02f, GripAt, t);
                hand = q < .7f ? Mix(hold, near, Mathf.SmoothStep(0f, 1f, q / .7f)) : Mix(near, seated, (q - .7f) / .3f);
                pole = Vector3.Lerp(holdPole, workPole, q);
                from = id; to = id + "_mag";
                if (q < .6f) { to = "open"; q /= .6f; } else { from = "open"; q = (q - .6f) / .4f; }
            }
            else if (t < OutAt)
            {
                hand = Mix(seated, pulled, Ease(PullAt, OutAt, t));
                pole = workPole;
                from = to = id + "_mag"; q = 0f;
            }
            else if (t < BagAt)
            {
                q = Ease(OutAt, BagAt, t);
                hand = Mix(pulled, over, q);
                hand.position += (side * -.10f) * Mathf.Sin(Mathf.PI * q);
                pole = Vector3.Lerp(workPole, bagPole, q);
                from = q < .35f ? id + "_mag" : "open"; to = q < .35f ? "open" : id + "_bag";
                q = q < .35f ? q / .35f : Mathf.Clamp01((q - .75f) / .25f) * .4f;
            }
            else if (t < TakeAt)
            {
                q = Ease(BagAt, TakeAt, t);
                hand = Mix(over, bag, q);
                pole = bagPole;
                from = "open"; to = id + "_bag"; q = .4f + .6f * q;
            }
            else if (t < LiftAt)
            {
                hand = Mix(bag, over, Ease(TakeAt, LiftAt, t));
                pole = bagPole;
                from = to = id + "_bag"; q = 0f;
            }
            else if (t < UnderAt)
            {
                q = Ease(LiftAt, UnderAt, t);
                hand = Mix(over, under, q);
                hand.position += (side * -.08f) * Mathf.Sin(Mathf.PI * q);
                pole = Vector3.Lerp(bagPole, workPole, q);
                from = id + "_bag"; to = id + "_mag";
            }
            else if (t < LeaveAt)
            {
                float s = Mathf.Clamp01((t - UnderAt) / (SeatAt - UnderAt));
                hand = Mix(under, seated, s * s);
                pole = workPole;
                from = to = id + "_mag"; q = 0f;
            }
            else
            {
                q = Ease(LeaveAt, HomeAt, t);
                hand = q < .3f ? Mix(seated, near, q / .3f) : Mix(near, hold, Mathf.SmoothStep(0f, 1f, (q - .3f) / .7f));
                pole = Vector3.Lerp(workPole, holdPole, q);
                from = q < .5f ? id + "_mag" : "open"; to = q < .5f ? "open" : id;
                q = q < .5f ? q * 2f : q * 2f - 1f;
            }
            Place(leftArm, hand.position, hand.rotation, pole, leftTurn);
            Fingers(left, from, to, q);
            Open(t > OutAt + .05f && t < UnderAt - .04f);
            MoveMagazine(weapon, t);
        }

        private void MoveMagazine(Transform weapon, float t)
        {
            if (!magazine) return;
            if (t < PullAt || t >= SeatAt)
            {
                Seat();
                return;
            }
            bool seen = true;
            float size = 1f;
            Pose place;
            if (t < OutAt)
            {
                place = On(leftArm.hand, gun.reload.mag);
                fallStart = -1f;
            }
            else if (t < TakeAt)
            {
                // Пустой выпал из руки
                if (fallStart < 0f)
                {
                    fallStart = Time.time;
                    Pose last = On(leftArm.hand, gun.reload.mag);
                    fallFrom = last.position;
                    fallTurn = last.rotation;
                }
                float s = Time.time - fallStart;
                place = new Pose(fallFrom + Vector3.down * (.3f * s + 4.9f * s * s), fallTurn * Quaternion.Euler(90f * s, 0f, 40f * s));
                seen = .3f * s + 4.9f * s * s < 1.5f;
            }
            else
            {
                float q = Ease(LiftAt, UnderAt - .03f, t);
                Pose a = On(leftArm.hand, gun.bag.mag), b = On(leftArm.hand, gun.reload.mag);
                place = Mix(a, b, q);
                size = Mathf.Lerp(Shallow, 1f, Ease(TakeAt, LiftAt, t));
            }
            magazine.gameObject.SetActive(seen);
            magazine.SetPositionAndRotation(place.position, place.rotation);
            magazine.localScale = Vector3.Scale(magScale, new Vector3(1f, 1f, 1f) * size);
        }

        private void Seat()
        {
            fallStart = -1f;
            if (!magazine) return;
            if (!magazine.gameObject.activeSelf) magazine.gameObject.SetActive(true);
            magazine.localPosition = magSeat;
            magazine.localRotation = magTurn;
            magazine.localScale = magScale;
        }

        // ---------- Мелочи ----------

        private static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        private static Pose On(Transform parent, HeroHandsData.Place place) =>
            new Pose(parent.position + parent.rotation * place.p, parent.rotation * place.q);

        private static Pose Mix(Pose a, Pose b, float q) =>
            new Pose(Vector3.Lerp(a.position, b.position, q), Quaternion.Slerp(a.rotation, b.rotation, q));

        private static void Fingers(SkinnedMeshRenderer hand, string from, string to, float q)
        {
            Mesh mesh = hand.sharedMesh;
            int a = mesh.GetBlendShapeIndex(from), b = string.IsNullOrEmpty(to) ? -1 : mesh.GetBlendShapeIndex(to);
            if (b < 0) q = 0f;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                float weight = (i == a ? 1f - q : 0f) + (i == b ? q : 0f);
                hand.SetBlendShapeWeight(i, weight * 100f);
            }
        }

        private static void Place(SidearmPose.Arm arm, Vector3 wrist, Quaternion turn, Vector3 pole, Turn forearm)
        {
            arm.Solve(wrist, pole);
            arm.hand.rotation = turn;
            forearm.Share(arm);
        }

        /// <summary>Половину поворота кисти вокруг предплечья берёт на себя предплечье: запястье не перекручивается.</summary>
        private readonly struct Turn
        {
            private readonly Quaternion hand, lower;
            private readonly Vector3 axis;

            /// <summary>Сетка перчатки: первая кость — кисть, вторая — предплечье.</summary>
            public Turn(Mesh glove)
            {
                Matrix4x4[] bind = glove.bindposes;
                Matrix4x4 h = bind[0].inverse, l = bind[1].inverse;
                hand = h.rotation;
                lower = l.rotation;
                axis = ((Vector3)h.GetColumn(3) - (Vector3)l.GetColumn(3)).normalized;
            }

            public void Share(SidearmPose.Arm arm)
            {
                Quaternion turn = arm.hand.rotation;
                Quaternion low = arm.lower.rotation * Quaternion.Inverse(lower);
                Quaternion rel = Quaternion.Inverse(low) * turn * Quaternion.Inverse(hand);
                float angle = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), axis), rel.w) * Mathf.Rad2Deg;
                angle = Mathf.DeltaAngle(0f, angle);
                arm.lower.rotation = Quaternion.AngleAxis(angle * .5f, low * axis) * arm.lower.rotation;
                arm.hand.rotation = turn;
            }
        }

        private void OnDestroy() => Show(false);
    }
}
