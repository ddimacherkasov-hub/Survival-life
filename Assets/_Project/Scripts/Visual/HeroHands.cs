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
        private Transform slider;
        private MeshFilter secondFrame; // второй узи: на время перезарядки он за ремнём
        private Mesh secondBody;
        private float shotAt = -10f, slid; // когда выстрелил и насколько отведена подвижная часть (0..1)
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
            Transform leftWrist = Wrist(HumanBodyBones.LeftLowerArm, "LeftWrist"), rightWrist = Wrist(HumanBodyBones.RightLowerArm, "RightWrist");
            left = data.left.Put(body, data.glove, leftWrist);
            right = data.right.Put(body, data.glove, rightWrist);
            closed = data.pouchClosed.Put(body, data.pouch);
            open = data.pouchOpen.Put(body, data.pouch);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            rightArm = new SidearmPose.Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            leftArm = new SidearmPose.Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            rightTurn = new Turn(data.right.mesh, rightWrist);
            leftTurn = new Turn(data.left.mesh, leftWrist);
            Open(false);
            Show(false);
            var flash = GetComponentInParent<HitFlash>();
            if (flash) flash.Refresh(); // мигать при попадании должны и перчатки
        }

        // Вспомогательная кость запястья: стоит на полпути между предплечьем и кистью, с ней манжета гнётся без складок
        private Transform Wrist(HumanBodyBones forearm, string name)
        {
            Transform wrist = new GameObject(name).transform;
            wrist.SetParent(animator.GetBoneTransform(forearm), false);
            return wrist;
        }

        /// <summary>Взяли другой ствол. false — для него новых рук ещё нет, работает старый хват.</summary>
        public bool Take(Transform held, WeaponData weapon)
        {
            Show(false);
            gun = held && weapon ? data.Of(weapon.Family) : null;
            magazine = slider = null;
            secondFrame = null;
            fallStart = -1f;
            shotAt = -10f;
            hiddenMagazine = false;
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
                if (part.transform != held && part.sharedMesh && (part.name == "Magazine" || part.sharedMesh.name.Contains("Magazine"))) magazine = part.transform;
            }
            if (magazine && magazine.TryGetComponent(out MagazineSwap old)) Destroy(old); // теперь его водит рука
            bool split = false;
            if (held.TryGetComponent(out MeshFilter frame))
            {
                HeroHandsData.Variant body = System.Array.Find(gun.bodies, v => v.source == frame.sharedMesh);
                split = body != null;
                if (split) frame.sharedMesh = body.body;
            }
            if (split && gun.slider) slider = Detail(held, "Slider", gun.slider);
            if (gun.one)
            {
                magazine = null;
                if (!gun.magazine) return;
                magazine = new GameObject("Round").transform; // патрон в пальцах, виден только при зарядке
                magazine.gameObject.layer = held.gameObject.layer;
                magazine.SetParent(held, false);
                magazine.gameObject.AddComponent<MeshFilter>().sharedMesh = gun.magazine;
                magazine.gameObject.AddComponent<MeshRenderer>().sharedMaterial = data.rounds;
                magazine.gameObject.SetActive(false);
                return;
            }
            if (!magazine && (split || gun.ownMagazine) && gun.magazine)
            {
                magazine = Detail(held, "Magazine", gun.magazine);
                if (gun.ownMagazine) magazine.GetComponent<MeshRenderer>().sharedMaterials = new[] { data.magazines };
                hiddenMagazine = gun.magazineInside;
            }
            if (!magazine) return;
            magSeat = magazine.localPosition;
            magTurn = magazine.localRotation;
            magScale = magazine.localScale;
        }

        private static Transform Detail(Transform held, string name, Mesh mesh)
        {
            var part = new GameObject(name) { layer = held.gameObject.layer };
            part.transform.SetParent(held, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = held.GetComponent<MeshRenderer>().sharedMaterials;
            return part.transform;
        }

        /// <summary>Старые кисти (удар битой, груз в руках) или новые.</summary>
        public void Show(bool on)
        {
            on &= gun != null;
            if (on && !shown)
            {
                ownBody = body.sharedMesh;
                body.sharedMesh = animator.TryGetComponent(out HeroWear wear) ? wear.NoHands : data.bareBody;
            }
            else if (!on && shown && body && ownBody)
            {
                body.sharedMesh = ownBody;
                foreach (string shape in new[] { "RightGrip", "LeftGrip" })
                {
                    int i = ownBody.GetBlendShapeIndex(shape);
                    if (i >= 0) body.SetBlendShapeWeight(i, 100f); // у сетки без кистей поз нет, вес сбросился
                }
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
            float lowered, float kick, float reload, PlayerShooter.SingleLoad single)
        {
            Vector3 up = Vector3.up;
            if (kick >= 1f) shotAt = Time.time;
            float into = Into(reload);
            HeroHandsData.Load load = gun.reload;
            if (load.tucked) into = Acting(reload).into;
            float dip = load.tucked ? 0f : load.dip * into;
            lowered *= 1f - into;
            Quaternion aim = Quaternion.LookRotation(forward) *
                Quaternion.Euler(21f * lowered - 4f * kick - 12f * dip, -18f * lowered, -25f * dip);
            Vector3 shoulderPoint = rightArm.upper.position - side * .074f + forward * (.09f - .027f * kick)
                + up * (.066f - .12f * lowered - .18f * dip);
            Vector3 grip = shoulderPoint - aim * stock.localPosition;
            Vector3 reach = grip + aim * support.localPosition - leftArm.upper.position;
            grip += Vector3.ClampMagnitude(reach, leftArm.Length - .012f) - reach;
            grip += forward * (load.tucked ? gun.hold.fw : Mathf.Lerp(gun.hold.fw, load.fw, into));
            if (!load.tucked) grip += (side * load.sd + up * load.up) * into;
            if (!load.tucked) aim = Quaternion.AngleAxis(load.yaw * into, up) * Quaternion.AngleAxis(load.roll * into, forward) * aim;

            if (load.tucked && reload > 0f)
            {
                PresentTucked(weapon, grip, aim, forward, side, into, reload);
                return;
            }
            if (gun.one && single.Count > 0 && reload > 0f)
            {
                PresentSingle(weapon, grip, aim, side, into, reload, single);
                return;
            }

            // После выстрела: цевьё ведёт левая рука, затвор — правая, в это время ствол лежит на левой
            float since = Time.time - shotAt, off = 0f;
            slid = 0f;
            if (gun.cycle == HeroHandsData.Cycle.Pump)
            {
                slid = Ease(.10f, .22f, since) - Ease(.26f, .40f, since);
            }
            else if (gun.cycle == HeroHandsData.Cycle.Bolt)
            {
                off = Ease(.06f, .18f, since) - Ease(.48f, .64f, since);
                slid = Ease(.20f, .31f, since) - Ease(.36f, .47f, since);
            }

            // Правая рука: ствол идёт за кистью, чтобы пальцы не отходили от рукоятки
            Vector3 wrist = grip + aim * Vector3.Lerp(gun.hold.right.p, load.right.p, into);
            Place(rightArm, wrist, aim * Quaternion.Slerp(gun.hold.right.q, load.right.q, into),
                Vector3.Lerp(side * .25f - up, side - up * .6f, into), rightTurn);
            weapon.SetPositionAndRotation(grip + rightArm.hand.position - wrist, aim);
            Fingers(right, gun.id, load.right.p == gun.hold.right.p ? null : gun.id + "_r", into);
            if (off > 0f) OnBolt(weapon, On(weapon, gun.hold.right), gun.id, off, side * .25f - up, side);
            Slide();
            LeftHand(weapon, side, forward, reload);
        }

        private void Slide()
        {
            if (slider) slider.localPosition = Vector3.back * (gun.slide * slid);
        }

        // Правая кисть между рукояткой (0) и затвором (1); затвор тянет её за собой
        private void OnBolt(Transform weapon, Pose from, string fingers, float off, Vector3 pole, Vector3 side)
        {
            Pose bolt = On(weapon, gun.bolt);
            bolt.position -= weapon.forward * (gun.slide * slid);
            Pose hand = Mix(from, bolt, off);
            hand.position += side * (.05f * Mathf.Sin(Mathf.PI * off));
            Place(rightArm, hand.position, hand.rotation, Vector3.Lerp(pole, side * .9f - Vector3.up * .8f, off), rightTurn);
            if (off < .5f) Fingers(right, fingers, "open", off * 2f);
            else Fingers(right, "open", gun.id + "_bolt", off * 2f - 1f);
        }

        // ---------- Перезарядка у бока ----------

        /// <summary>Чем помогает корпус: разворот плеч, наклон, поворот и кивок головы (градусы), доля перезарядки.</summary>
        internal struct Act
        {
            public float into, square, lean, turn, nod;
        }

        internal Act Acting(float t)
        {
            if (t <= 0f || !gun.reload.tucked) return default;
            float into = Ease(0f, .13f, t) * (1f - Ease(.82f, 1f, t));
            float look = Ease(.02f, .12f, t) * (1f - Ease(.24f, .32f, t)) + Ease(.50f, .60f, t) * (1f - Ease(.80f, .92f, t));
            float bag = Ease(.26f, .36f, t) * (1f - Ease(.46f, .56f, t));
            return new Act { into = into, square = 8f * into, lean = 9f * into, turn = 14f * look - 12f * bag, nod = 22f * look + 14f * bag - 5f * into };
        }

        private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float q)
        {
            float p = 1f - q;
            return a * (p * p * p) + b * (3f * p * p * q) + c * (3f * p * q * q) + d * (q * q * q);
        }

        /// <summary>
        /// Ствол уходит к правому боку, левая рука сдёргивает пустой магазин, берёт полный из подсумка спереди,
        /// вставляет и подбивает ладонью. Рука идёт дугами: останавливается только у магазина и у подсумка.
        /// </summary>
        private void PresentTucked(Transform weapon, Vector3 grip, Quaternion aim, Vector3 forward, Vector3 side, float into, float t)
        {
            Vector3 up = Vector3.up, outward = -side;
            HeroHandsData.Load load = gun.reload;
            // Ствол подаётся вниз, когда магазин тянут, и вверх от удара ладонью
            float tug = t > .15f && t < .22f ? -.015f * Mathf.Sin(Mathf.PI * Ease(.15f, .22f, t))
                : t > .70f && t < .77f ? .022f * Mathf.Sin(Mathf.PI * (t - .70f) / .07f) : 0f;
            Vector3 middle = (rightArm.upper.position + leftArm.upper.position) * .5f;
            Vector3 work = middle + side * load.work.x + up * (load.work.y + tug) + forward * load.work.z;
            Quaternion tucked = Quaternion.AngleAxis(load.tilt.y, up) * Quaternion.AngleAxis(load.tilt.z, forward) *
                Quaternion.AngleAxis(load.tilt.x, side) * Quaternion.LookRotation(forward);
            grip = Vector3.Lerp(grip, work, into);
            aim = Quaternion.Slerp(aim, tucked, into);
            Vector3 wrist = grip + aim * gun.hold.right.p;
            Place(rightArm, wrist, aim * gun.hold.right.q, Vector3.Lerp(side * .25f - up, side - forward * .2f - up * .5f, into), rightTurn);
            weapon.SetPositionAndRotation(grip + rightArm.hand.position - wrist, aim);
            Fingers(right, gun.id, null, 0f);

            string id = gun.id, holding = id + "_mag", taking = id + "_bag";
            Pose hold = On(weapon, gun.hold.left), seat = On(weapon, load.left), bag = On(hips, gun.bag.left);
            Vector3 near = seat.position + aim * new Vector3(-.073f, -.029f, 0f);
            Vector3 pulled = seat.position + aim * load.pull * 1.25f, under = seat.position + aim * load.pull * 1.55f;
            Vector3 over = bag.position + up * .125f - side * .03f + forward * .03f;
            Vector3 holdPole = side * -.6f - up, workPole = side * -.75f - up * .9f, bagPole = side * -.8f - up * .25f - forward * .55f;
            Vector3 at, pole;
            Quaternion turn;
            string from, to;
            float q;
            if (t < .13f)
            {
                q = Ease(0f, .13f, t);
                at = Arc(hold.position, hold.position + outward * .073f - up * .044f, near, seat.position, q);
                turn = Quaternion.Slerp(hold.rotation, seat.rotation, Ease(0f, .9f, q));
                pole = Vector3.Lerp(holdPole, workPole, q);
                from = q < .5f ? id : "open"; to = q < .5f ? "open" : holding;
                q = q < .5f ? q * 2f : q * 2f - 1f;
            }
            else if (t < .24f)
            {
                at = Vector3.Lerp(seat.position, pulled, Mathf.Pow(Ease(.15f, .24f, t), 1.4f));
                turn = seat.rotation;
                pole = workPole;
                from = holding; to = null; q = 0f;
            }
            else if (t < .43f)
            {
                q = Ease(.24f, .43f, t);
                at = Arc(pulled, pulled + outward * .088f - up * .10f, over + up * .06f + outward * .06f, bag.position, (t - .24f) / .19f * .25f + .75f * q);
                turn = Quaternion.Slerp(seat.rotation, bag.rotation, Ease(.26f, .40f, t));
                pole = Vector3.Lerp(workPole, bagPole, q);
                from = t < .34f ? holding : "open"; to = t < .34f ? "open" : taking;
                q = t < .34f ? Ease(.24f, .29f, t) : Ease(.35f, .43f, t);
            }
            else if (t < .47f)
            {
                at = bag.position;
                turn = bag.rotation;
                pole = bagPole;
                from = taking; to = null; q = 0f;
            }
            else if (t < .645f)
            {
                q = Ease(.47f, .645f, t);
                at = Arc(bag.position, over + up * .09f, under + outward * .10f - up * .044f, under, q);
                turn = Quaternion.Slerp(bag.rotation, seat.rotation, Ease(.50f, .63f, t));
                pole = Vector3.Lerp(bagPole, workPole, q);
                from = taking; to = holding; q = Ease(.50f, .62f, t);
            }
            else if (t < .70f)
            {
                q = (t - .645f) / .055f;
                at = Vector3.Lerp(under, seat.position, q * q);
                turn = seat.rotation;
                pole = workPole;
                from = holding; to = null; q = 0f;
            }
            else if (t < .79f)
            {
                float s = Mathf.Sin(Mathf.PI * (t - .70f) / .09f);
                at = seat.position + aim * Vector3.down * (.05f * s * s); // отвёл ладонь и подбил магазин снизу
                turn = seat.rotation;
                pole = workPole;
                from = holding; to = "open"; q = .35f * s;
            }
            else
            {
                q = Ease(.79f, .95f, t);
                at = Arc(seat.position, near + outward * .03f - up * .03f, hold.position + outward * .073f - up * .06f, hold.position, q);
                turn = Quaternion.Slerp(seat.rotation, hold.rotation, Ease(.1f, 1f, q));
                pole = Vector3.Lerp(workPole, holdPole, q);
                from = q < .5f ? holding : "open"; to = q < .5f ? "open" : id;
                q = q < .5f ? q * 2f : q * 2f - 1f;
            }
            Place(leftArm, at, turn, pole, leftTurn);
            Fingers(left, from, to, q);
            Open(t > .27f && t < .60f);

            if (!magazine) return;
            if (t < .15f || t >= .70f)
            {
                Seat();
                return;
            }
            if (t < .24f)
            {
                fallStart = -1f;
                Put(On(leftArm.hand, load.mag), 1f);
            }
            else if (t < .44f)
            {
                Fall(load.mag);
            }
            else
            {
                Put(Mix(On(leftArm.hand, gun.bag.mag), On(leftArm.hand, load.mag), Ease(.50f, .62f, t)), Mathf.Lerp(Shallow, 1f, Ease(.47f, .54f, t)));
            }
        }

        /// <summary>Магазин в руке. <paramref name="seen"/> меньше 1 — низ ещё в подсумке, видна только верхняя часть.</summary>
        private void Put(Pose place, float seen)
        {
            if (!magazine.gameObject.activeSelf) magazine.gameObject.SetActive(true);
            Bounds box = magazine.GetComponent<MeshFilter>().sharedMesh.bounds;
            magazine.localScale = Vector3.Scale(magScale, new Vector3(1f, seen, 1f));
            magazine.SetPositionAndRotation(place.position + place.rotation * Vector3.up * (box.max.y * (1f - seen)), place.rotation);
        }

        /// <summary>Пустой магазин падает из руки на пол.</summary>
        private void Fall(HeroHandsData.Place held)
        {
            if (fallStart < 0f)
            {
                fallStart = Time.time;
                Pose last = On(leftArm.hand, held);
                fallFrom = last.position;
                fallTurn = last.rotation;
                magazine.localScale = magScale;
            }
            float s = Time.time - fallStart, down = .3f * s + 4.9f * s * s;
            magazine.SetPositionAndRotation(fallFrom + Vector3.down * down, fallTurn * Quaternion.Euler(90f * s, 0f, 40f * s));
            magazine.gameObject.SetActive(down < 1.5f);
        }

        // ---------- По одному патрону ----------

        /// <summary>
        /// Одна рука держит ствол, вторая берёт горсть из подсумка и вставляет патрон за патроном.
        /// У винтовки заряжает правая, у остальных левая.
        /// </summary>
        private void PresentSingle(Transform weapon, Vector3 grip, Quaternion aim, Vector3 side, float into, float t, PlayerShooter.SingleLoad single)
        {
            HeroHandsData.Load load = gun.reload;
            bool rightWorks = gun.rightLoads;
            weapon.SetPositionAndRotation(grip, aim);
            SidearmPose.Arm arm = rightWorks ? rightArm : leftArm, other = rightWorks ? leftArm : rightArm;
            SkinnedMeshRenderer skin = rightWorks ? right : left;
            Vector3 outward = rightWorks ? side : -side;
            if (rightWorks)
            {
                Pose keep = On(weapon, gun.hold.left);
                Place(other, keep.position, keep.rotation, side * -.6f - Vector3.up, leftTurn);
                Fingers(left, gun.id, null, 0f);
            }
            else
            {
                Place(other, grip + aim * load.right.p, aim * load.right.q, Vector3.Lerp(side * .25f - Vector3.up, side - Vector3.up * .6f, into), rightTurn);
                Fingers(right, gun.id, null, 0f);
            }

            float time = t * single.Total;
            slid = 0f;
            if (rightWorks && WorkBolt(weapon, side, time, single)) return;
            float leadAt = gun.cycle == HeroHandsData.Cycle.Bolt ? Mathf.InverseLerp(.34f, 1f, time / single.Lead) * single.Lead : time;
            Pose hold = On(weapon, rightWorks ? gun.hold.right : gun.hold.left);
            Pose port = On(weapon, rightWorks ? load.right : load.left);
            Pose near = port;
            near.position += outward * .05f + (rightWorks ? Vector3.up * .05f : Vector3.down * .07f) - weapon.forward * .05f;
            Pose bag = On(hips, gun.bag.left);
            Pose over = bag;
            over.position += Vector3.up * .12f + outward * .03f;
            bool bolted = rightWorks && gun.cycle == HeroHandsData.Cycle.Bolt;
            Pose atBolt = On(weapon, gun.bolt);
            atBolt.position -= weapon.forward * gun.slide;
            string id = gun.id, loading = id + "_mag", taking = id + "_bag";
            Vector3 holdPole = outward * (rightWorks ? .25f : .6f) - Vector3.up, workPole = outward * .8f - Vector3.up * .8f, bagPole = outward * .9f - Vector3.up * .5f;

            Pose hand;
            Vector3 pole;
            bool round = false, fromBag = false;
            if (time < single.Lead)
            {
                float s = leadAt / single.Lead;
                float q;
                if (s < .42f)
                {
                    q = Ease(0f, .42f, s);
                    hand = Mix(bolted ? atBolt : hold, over, q);
                    hand.position += outward * (.1f * Mathf.Sin(Mathf.PI * q));
                    pole = Vector3.Lerp(holdPole, bagPole, q);
                    if (q < .5f) Fingers(skin, bolted ? id + "_bolt" : id, "open", q * 2f);
                    else Fingers(skin, "open", taking, (q - .5f) * .8f);
                }
                else if (s < .68f)
                {
                    q = s < .55f ? Ease(.42f, .55f, s) : 1f - Ease(.55f, .68f, s);
                    hand = Mix(over, bag, q);
                    pole = bagPole;
                    Fingers(skin, "open", taking, s < .55f ? .4f + .6f * q : 1f);
                    round = fromBag = s >= .55f;
                }
                else
                {
                    q = Ease(.68f, 1f, s);
                    hand = Mix(over, near, q);
                    hand.position += outward * (.08f * Mathf.Sin(Mathf.PI * q));
                    pole = Vector3.Lerp(bagPole, workPole, q);
                    Fingers(skin, taking, loading, q);
                    round = true;
                    fromBag = q < .5f;
                }
            }
            else if (time < single.Lead + single.Step * single.Count)
            {
                float s = (time - single.Lead) / single.Step;
                bool last = s >= single.Count - 1;
                s -= Mathf.Floor(s);
                // Дошёл до окна, вставил, отвёл за следующим: он уже в горсти
                float q = s < .45f ? Ease(0f, .45f, s) : last ? 1f : 1f - Ease(.6f, 1f, s);
                hand = Mix(near, port, q);
                pole = workPole;
                Fingers(skin, loading, null, 0f);
                round = s < .55f || (!last && s > .82f);
            }
            else
            {
                float q = Ease(0f, 1f, (time - single.Lead - single.Step * single.Count) / single.Tail);
                hand = q < .35f ? Mix(port, near, q / .35f) : Mix(near, hold, Mathf.SmoothStep(0f, 1f, (q - .35f) / .65f));
                pole = Vector3.Lerp(workPole, holdPole, q);
                if (q < .5f) Fingers(skin, loading, "open", q * 2f);
                else Fingers(skin, "open", id, q * 2f - 1f);
            }
            Place(arm, hand.position, hand.rotation, pole, rightWorks ? rightTurn : leftTurn);
            Slide();
            Open(leadAt > single.Lead * .2f && leadAt < single.Lead * .85f);
            if (!magazine) return;
            magazine.gameObject.SetActive(round);
            Pose at = On(arm.hand, fromBag ? gun.bag.mag : load.mag);
            magazine.SetPositionAndRotation(at.position, at.rotation);
        }

        /// <summary>Скользящий затвор: открыть до зарядки и закрыть после неё. true — рука сейчас занята им.</summary>
        private bool WorkBolt(Transform weapon, Vector3 side, float time, PlayerShooter.SingleLoad single)
        {
            if (gun.cycle != HeroHandsData.Cycle.Bolt) return false;
            float open = time / (single.Lead * .34f), shut = (time - single.Lead - single.Step * single.Count) / single.Tail;
            slid = Ease(.5f, .95f, open) - Ease(.35f, .6f, shut);
            if (open >= 1f && shut < 0f) return false;
            bool closing = shut >= 0f;
            Pose from = On(weapon, closing && shut < .5f ? gun.reload.right : gun.hold.right);
            float off = closing ? shut < .5f ? Ease(0f, .32f, shut) : 1f - Ease(.65f, 1f, shut) : Ease(0f, .45f, open);
            OnBolt(weapon, from, closing && shut < .5f ? gun.id + "_mag" : gun.id, off, side * .25f - Vector3.up, side);
            Slide();
            Open(false);
            if (magazine) magazine.gameObject.SetActive(false);
            return true;
        }

        private void LeftHand(Transform weapon, Vector3 side, Vector3 forward, float t, Pose? home = null)
        {
            HeroHandsData.Load load = gun.reload;
            Pose hold = home ?? On(weapon, gun.hold.left);
            if (gun.cycle == HeroHandsData.Cycle.Pump) hold.position -= weapon.forward * (gun.slide * slid);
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
            // «Оса»: магазин лежит сверху и заходит под прицел сзади, путь — по шагам
            bool top = load.steps != null && load.steps.Length == 3;
            float underAt = top ? .66f : UnderAt, dropAt = top ? .37f : OutAt;
            near.position += weapon.rotation * (top ? new Vector3(-.04f, .07f, 0f) : new Vector3(-.07f, -.02f, .03f));
            Pose pulled = seated;
            pulled.position += weapon.rotation * load.pull;
            magNow = load.mag;
            Pose bag = On(hips, gun.bag.left);
            Pose over = bag;
            over.position += Vector3.up * .15f + side * -.08f; // магазин проходит мимо полы куртки
            Pose under = seated;
            under.position += weapon.rotation * (load.pull * 1.9f);
            if (top) pulled = under = Along(weapon, 0f);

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
                hand = top ? Along(weapon, t < PullAt ? 1f : 1f - Ease(PullAt, OutAt, t)) : Mix(seated, pulled, Ease(PullAt, OutAt, t));
                pole = workPole;
                from = to = id + "_mag"; q = 0f;
            }
            else if (t < BagAt)
            {
                q = Ease(OutAt, BagAt, t);
                hand = Mix(pulled, over, q);
                hand.position += (side * -.10f) * Mathf.Sin(Mathf.PI * q);
                pole = Vector3.Lerp(workPole, bagPole, q);
                float drop = Ease(OutAt, BagAt, dropAt);
                from = q < drop + .3f ? id + "_mag" : "open"; to = q < drop + .3f ? "open" : id + "_bag";
                q = q < drop + .3f ? Mathf.Clamp01((q - drop) / .3f) : Mathf.Clamp01((q - .9f) / .1f) * .4f;
                if (top && t < dropAt) magNow = load.steps[0].mag;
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
            else if (t < underAt)
            {
                q = Ease(LiftAt, underAt, t);
                hand = Mix(over, under, q);
                if (top) magNow = load.steps[0].mag;
                hand.position += (side * -.08f) * Mathf.Sin(Mathf.PI * q);
                pole = Vector3.Lerp(bagPole, workPole, q);
                from = id + "_bag"; to = id + "_mag";
            }
            else if (t < LeaveAt)
            {
                float s = Mathf.Clamp01((t - underAt) / (SeatAt - underAt));
                hand = top ? Along(weapon, s) : Mix(under, seated, s * s);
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
            MoveMagazine(t, dropAt, underAt);
        }

        // ---------- Пистолет и узи ----------

        private bool hiddenMagazine;

        private static float Into(float reload) => reload > 0f ? Ease(0f, 0.11f, reload) * (1f - Ease(0.86f, 1f, reload)) : 0f;

        /// <summary>Насколько пистолет опущен к груди: как в середине старой перезарядки, только держится всё время.</summary>
        internal float Dip(float reload) => gun.reload.dip * Into(reload);

        /// <summary>Пистолет в двух руках.</summary>
        internal void PresentPistol(Transform weapon, Vector3 grip, Quaternion aim, Vector3 forward, Vector3 side, float reload)
        {
            float into = Into(reload);
            HeroHandsData.Load load = gun.reload;
            grip += (forward * load.fw + side * load.sd + Vector3.up * load.up) * into;
            RightGun(weapon, grip, aim, side, into);
            LeftHand(weapon, side, forward, reload);
        }

        private void RightGun(Transform weapon, Vector3 grip, Quaternion aim, Vector3 side, float into)
        {
            Vector3 wrist = grip + aim * Vector3.Lerp(gun.hold.right.p, gun.reload.right.p, into);
            Place(rightArm, wrist, aim * Quaternion.Slerp(gun.hold.right.q, gun.reload.right.q, into), side * .5f - Vector3.up, rightTurn);
            weapon.SetPositionAndRotation(grip + rightArm.hand.position - wrist, aim);
            Fingers(right, gun.id, gun.id + "_r", into);
        }

        /// <summary>Два узи. На перезарядку левый уходит за ремень, правый заряжает левая рука.</summary>
        internal void PresentPair(Transform rightGun, Transform leftGun, Vector3 rightGrip, Quaternion rightAim,
            Vector3 leftGrip, Quaternion leftAim, Vector3 loadGrip, Quaternion loadAim, Vector3 forward, Vector3 side, float t)
        {
            const float Away = .15f, Back = .85f;
            float into = Into(t);
            HeroHandsData.Load load = gun.reload;
            loadGrip += forward * load.fw + side * load.sd + Vector3.up * load.up;
            RightGun(rightGun, Vector3.Lerp(rightGrip, loadGrip, into), Quaternion.Slerp(rightAim, loadAim, into), side, into);

            Pose belt = On(hips, gun.belt), free = new Pose(leftGrip, leftAim);
            bool belted = t > Away && t < Back;
            Belt(leftGun, belted);
            if (belted)
            {
                leftGun.SetPositionAndRotation(belt.position, belt.rotation);
                Pose home = new Pose(belt.position + belt.rotation * gun.hold.left.p, belt.rotation * gun.hold.left.q);
                LeftHand(rightGun, side, forward, Mathf.Clamp(Mathf.InverseLerp(Away, Back, t), .001f, 1f), home);
                return;
            }
            float q = t <= 0f ? 0f : t < .5f ? Ease(0f, Away, t) : 1f - Ease(Back, 1f, t);
            Pose place = Mix(free, belt, q);
            place.position += (forward * .10f - side * .06f) * Mathf.Sin(Mathf.PI * q); // дугой, мимо живота
            Vector3 wrist = place.position + place.rotation * gun.hold.left.p;
            Place(leftArm, wrist, place.rotation * gun.hold.left.q, Vector3.Lerp(side * -.5f - Vector3.up, side * -.9f - Vector3.up * .5f, q), leftTurn);
            leftGun.SetPositionAndRotation(place.position + leftArm.hand.position - wrist, place.rotation);
            Fingers(left, gun.id, null, 0f);
            Open(false);
            Seat();
        }

        private void Belt(Transform leftGun, bool on)
        {
            if (!gun.beltBody) return;
            if (!secondFrame)
            {
                if (!on || !leftGun.TryGetComponent(out secondFrame)) return;
                secondBody = secondFrame.sharedMesh;
            }
            Mesh look = on ? gun.beltBody : secondBody;
            if (secondFrame.sharedMesh != look) secondFrame.sharedMesh = look;
        }

        /// <summary>Клип бега забрал часть позы: стволы идут за кистями. <paramref name="hold"/>: 0 — левая рука пистолет не держит.</summary>
        internal void Follow(Transform rightGun, Transform leftGun, float hold)
        {
            rightTurn.Settle(rightArm);
            leftTurn.Settle(leftArm);
            Stick(rightArm.hand, rightGun, gun.hold.right);
            if (leftGun) Stick(leftArm.hand, leftGun, gun.hold.left);
            else if (hold < 1f) Fingers(left, "open", gun.id, hold);
        }

        private static void Stick(Transform hand, Transform weapon, HeroHandsData.Place place)
        {
            Quaternion aim = hand.rotation * Quaternion.Inverse(place.q);
            weapon.SetPositionAndRotation(hand.position - aim * place.p, aim);
        }

        private HeroHandsData.Place magNow; // как магазин сейчас лежит в кисти

        /// <summary>Путь магазина «Осы»: 0 — за прицелом, 1 — на месте. Заодно запоминает, как он лежит в кисти.</summary>
        private Pose Along(Transform weapon, float s)
        {
            HeroHandsData.Step[] steps = gun.reload.steps;
            Pose start = On(weapon, steps[0].hand);
            if (s < .4f)
            {
                magNow = steps[0].mag;
                start.position += weapon.rotation * (new Vector3(-.02f, .06f, -.10f) * (1f - s / .4f));
                return start;
            }
            int k = s < .8f ? 0 : 1;
            float q = k == 0 ? (s - .4f) / .4f : (s - .8f) / .2f;
            magNow.p = Vector3.Lerp(steps[k].mag.p, steps[k + 1].mag.p, q);
            magNow.q = Quaternion.Slerp(steps[k].mag.q, steps[k + 1].mag.q, q);
            return Mix(On(weapon, steps[k].hand), On(weapon, steps[k + 1].hand), q);
        }

        private void MoveMagazine(float t, float dropAt, float underAt)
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
            if (t < dropAt)
            {
                place = On(leftArm.hand, magNow);
                fallStart = -1f;
            }
            else if (t < TakeAt)
            {
                // Пустой выпал из руки
                if (fallStart < 0f)
                {
                    fallStart = Time.time;
                    Pose last = On(leftArm.hand, magNow);
                    fallFrom = last.position;
                    fallTurn = last.rotation;
                }
                float s = Time.time - fallStart;
                place = new Pose(fallFrom + Vector3.down * (.3f * s + 4.9f * s * s), fallTurn * Quaternion.Euler(90f * s, 0f, 40f * s));
                seen = .3f * s + 4.9f * s * s < 1.5f;
            }
            else
            {
                float q = Ease(LiftAt, underAt - .03f, t);
                Pose a = On(leftArm.hand, gun.bag.mag), b = On(leftArm.hand, magNow);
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
            if (gun.one)
            {
                magazine.gameObject.SetActive(false);
                return;
            }
            if (magazine.gameObject.activeSelf == hiddenMagazine) magazine.gameObject.SetActive(!hiddenMagazine);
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
            private readonly Transform wrist;

            /// <summary>Сетка перчатки: первая кость — кисть, вторая — предплечье, третья — запястье.</summary>
            public Turn(Mesh glove, Transform wristBone)
            {
                wrist = wristBone;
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
                Settle(arm);
            }

            /// <summary>Вспомогательная кость запястья — на полпути между предплечьем и кистью.</summary>
            public void Settle(SidearmPose.Arm arm)
            {
                Quaternion turn = arm.hand.rotation;
                Quaternion straight = arm.lower.rotation * Quaternion.Inverse(lower) * hand;
                wrist.SetPositionAndRotation(arm.hand.position, Quaternion.Slerp(straight, turn, .5f));
                wrist.localScale = arm.hand.localScale;
            }
        }

        private void OnDestroy() => Show(false);
    }
}
