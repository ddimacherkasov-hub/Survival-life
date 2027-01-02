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
        private const float Shallow = 0.55f; // в подсумке видна только верхняя часть магазина

        private HeroHandsData data;
        private HeroHandsData.Gun gun;
        // Локоть левой руки в сторону: на цевье так запястье почти прямое, на рукоятке оно прямое и с опущенным локтем
        private float Elbow => leftShape == "fore" ? .7f : 2.2f;
        private SkinnedMeshRenderer body, left, right, closed, open, rightClosed, rightOpen;
        private Mesh ownBody;
        private Animator animator;
        private Transform hips;
        private SidearmPose.Arm rightArm, leftArm;
        private Turn rightTurn, leftTurn;
        private Transform magazine;
        private Transform slider;
        private MeshFilter secondFrame; // второй узи: на время перезарядки он за ремнём
        private Mesh secondBody;
        private Transform secondMag; // магазин левого узи
        private DrumSpin drum; // барабан гранатомёта, его кронштейн и донца вложенных гранат
        private Transform crane;
        private readonly Transform[] loaded = new Transform[6];
        private float drumOpen;
        private int drumDone;
        private float shotAt = -10f, slid; // когда выстрелил и насколько отведена подвижная часть (0..1)
        private Vector3 magScale = Vector3.one, magSeat;
        private Quaternion magTurn = Quaternion.identity;
        private Vector3 fallFrom;
        private Quaternion fallTurn;
        private float fallStart = -1f;
        private const float ForegripHeight = .047f; // от низа рукоятки до середины кулака
        private const float ForegripYaw = 28f, ForegripLean = -8f; // кулак на рукоятке: пальцами к стволу, верх чуть к себе
        private bool shown, wanted, fists; // видны; нужны стволу; сжаты на рукояти ближнего боя

        // Где левая кисть держит ствол и как сжата: цевьё из данных или рукоятка-обвес
        private HeroHandsData.Place leftHold;
        private string leftShape;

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
            if (data.pouchRightClosed) rightClosed = data.pouchRightClosed.Put(body, data.pouch); // справа — патроны винтовки
            if (data.pouchRightOpen) rightOpen = data.pouchRightOpen.Put(body, data.pouch);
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
            secondMag = null;
            drum = null;
            drumOpen = 0f;
            fallStart = -1f;
            shotAt = -10f;
            hiddenMagazine = false;
            if (gun == null) return false;
            FindMagazine(held);
            leftHold = gun.hold.left;
            leftShape = gun.id;
            if (slider && gun.rest > 0f)
            {
                leftHold.p.z -= gun.rest;
                Slide();
            }
            FindForegrip(held);
            Show(true);
            return true;
        }

        /// <summary>На стволе стоит обвес «рукоятка»: левая рука берётся за неё кулаком.</summary>
        private void FindForegrip(Transform held)
        {
            MeshFilter part = null;
            foreach (MeshFilter one in held.GetComponentsInChildren<MeshFilter>())
            {
                if (one.transform != held && one.sharedMesh && one.sharedMesh.name.EndsWith("Grip")) part = one;
            }
            if (!part || data.fistLeft.along == Vector3.zero) return;

            bool rides = slider && gun.cycle == HeroHandsData.Cycle.Pump; // едет вместе с цевьём
            if (rides) part.transform.position -= held.forward * gun.rest;

            // Ручка — нижняя часть детали, стоит под её серединой; вершины сетки в сборке не прочитать, хватает границ
            Bounds box = part.sharedMesh.bounds;
            Vector3 centre = Quaternion.Inverse(held.rotation) *
                (part.transform.TransformPoint(new Vector3(box.center.x, box.min.y, box.center.z)) - held.position) + Vector3.up * ForegripHeight;

            Vector3 own = data.fistLeft.along.normalized;
            Quaternion fist = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, own), own));
            Quaternion turn = Quaternion.LookRotation(Quaternion.Euler(0f, ForegripYaw, 0f) * Vector3.forward, Quaternion.Euler(ForegripLean, 0f, 0f) * Vector3.up) * fist;
            leftHold.q = turn;
            leftHold.p = centre - turn * data.fistLeft.centre;
            leftShape = "fore"; // кулак, большой палец обнимает ручку и не упирается в цевьё
            if (rides) part.transform.SetParent(slider, true);
        }

        private const float LongMagazine = 1.25f; // увеличенный магазин узи длиннее штатного

        /// <summary>Магазин, который уже лежит на стволе отдельной деталью: обвес или съёмный.</summary>
        private Transform Loose(Transform held)
        {
            Transform found = null;
            foreach (MeshFilter part in held.GetComponentsInChildren<MeshFilter>())
            {
                if (part.transform == held || !part.sharedMesh || part.name != "Magazine" && !part.sharedMesh.name.Contains("Magazine")) continue;
                found = part.transform;
                if (!gun.beltBody || !gun.magazine || !part.sharedMesh.name.EndsWith("Magazine")) continue;
                // У узи свой магазин длиннее детали обвеса: берём его же, вытянутый вниз от верхнего края
                float top = gun.magazine.bounds.max.y;
                part.sharedMesh = gun.magazine;
                part.GetComponent<MeshRenderer>().sharedMaterials = new[] { data.magazines };
                found.SetPositionAndRotation(held.TransformPoint(Vector3.up * (top * (1f - LongMagazine))), held.rotation);
                found.localScale = new Vector3(1f, LongMagazine, 1f);
            }
            return found;
        }

        private void FindMagazine(Transform held)
        {
            // Обвес «магазин» уже лежит отдельной деталью, штатный вырезан из модели заранее
            magazine = Loose(held);
            if (magazine && magazine.TryGetComponent(out MagazineSwap old)) Destroy(old); // теперь его водит рука
            bool split = false;
            if (held.TryGetComponent(out MeshFilter frame))
            {
                HeroHandsData.Variant body = System.Array.Find(gun.bodies, v => v.source == frame.sharedMesh);
                split = body != null;
                if (split) frame.sharedMesh = body.body;
            }
            if (split && gun.slider) slider = Detail(held, "Slider", gun.slider);
            if (gun.drum != null && gun.drum.back) FindDrum(held);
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

        // ---------- Барабан гранатомёта ----------

        /// <summary>Барабан откидывают и набивают руками: сам он при перезарядке не крутится.</summary>
        public bool LoadsDrum => Ready && drum;

        private void FindDrum(Transform held)
        {
            drum = held.GetComponentInChildren<DrumSpin>();
            if (!drum) return;
            HeroHandsData.Drum d = gun.drum;
            Material[] own = drum.GetComponent<MeshRenderer>().sharedMaterials;
            Transform back = Detail(held, "DrumBack", d.back);
            back.GetComponent<MeshRenderer>().sharedMaterials = own;
            back.SetParent(drum.transform, false);
            back.localPosition = Vector3.forward * d.axis;
            crane = Detail(held, "DrumCrane", d.crane);
            crane.GetComponent<MeshRenderer>().sharedMaterials = own;
            crane.gameObject.SetActive(false); // у закрытого барабана кронштейн спрятан в раме
            for (int i = 0; i < loaded.Length; i++)
            {
                loaded[i] = Detail(held, "DrumRound", d.loaded);
                loaded[i].GetComponent<MeshRenderer>().sharedMaterials = new[] { data.rounds };
                loaded[i].SetParent(drum.transform, false);
                loaded[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Откинуть барабан на долю <paramref name="open"/>; закрытый прячет донца.</summary>
        private void SwingDrum(float open)
        {
            if (!drum || open == drumOpen) return;
            drumOpen = open;
            crane.gameObject.SetActive(open > 0f);
            HeroHandsData.Drum d = gun.drum;
            drum.Swing(d.hinge, d.angle * open);
            Quaternion turn = Quaternion.Euler(0f, 0f, d.angle * open);
            crane.localRotation = turn;
            crane.localPosition = d.hinge - turn * d.hinge;
            if (open > 0f) return;
            foreach (Transform one in loaded) one.gameObject.SetActive(false);
        }

        /// <summary>Донце гранаты в гнезде, которое сейчас на <paramref name="shift"/> гнёзд дальше руки.</summary>
        private void PutRound(int index, int shift)
        {
            if (index >= loaded.Length) return;
            HeroHandsData.Drum d = gun.drum;
            float angle = (90f + 60f * (d.chamber + shift)) * Mathf.Deg2Rad;
            var place = new Vector3(-Mathf.Cos(angle) * d.ring, Mathf.Sin(angle) * d.ring, d.depth);
            loaded[index].localPosition = Quaternion.Euler(0f, 0f, -drum.Target) * place;
            loaded[index].gameObject.SetActive(true);
        }

        /// <summary>Барабан по ходу перезарядки: рука откидывает его, после каждой гранаты проворачивает и захлопывает.</summary>
        private void WorkDrum(float time, PlayerShooter.SingleLoad single)
        {
            if (!drum) return;
            float shut = (time - single.Lead - single.Step * single.Count) / single.Tail;
            float open = Ease(.02f, .24f, time / single.Lead) * (1f - Ease(.16f, .46f, shut));
            if (drumOpen <= 0f && open > 0f && shut < 0f)
            {
                drumDone = 0;
                for (int i = 0; i < single.Had; i++) PutRound(i, i + 1); // что уже было в барабане
            }
            int due = Mathf.Clamp(Mathf.FloorToInt((time - single.Lead) / single.Step + .5f), 0, single.Count);
            while (drumDone < due)
            {
                PutRound(single.Had + drumDone, 0);
                drum.Next();
                drumDone++;
            }
            SwingDrum(open);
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
            wanted = on;
            Refresh();
        }

        internal HeroHandsData.Fist Grasp(bool rightHand) => rightHand ? data.fistRight : data.fistLeft;

        /// <summary>Сжать перчатки на рукояти биты, топора или тяжёлой вещи: 0 — руки снова у ствола.</summary>
        internal void Fists(float weight, float leftWeight)
        {
            fists = weight > 0f;
            Refresh();
            if (!fists) return;
            string free = gun != null ? gun.id : "open";
            Fingers(right, free, "fist", weight);
            Fingers(left, gun != null ? leftShape : free, "fist", leftWeight);
            rightTurn.Settle(rightArm);
            leftTurn.Settle(leftArm);
        }

        /// <summary>Руку подвинули после позы: запястья догоняют кисти.</summary>
        internal void Settle()
        {
            if (!shown) return;
            rightTurn.Settle(rightArm);
            leftTurn.Settle(leftArm);
        }

        private void Refresh()
        {
            bool on = fists || wanted && gun != null;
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
            bool other = gun != null && gun.rightLoads;
            if (open) open.enabled = on && !other;
            if (closed) closed.enabled = !on || other;
            if (rightOpen) rightOpen.enabled = on && other;
            if (rightClosed) rightClosed.enabled = !on || !other;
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
            if (reload <= 0f)
            {
                SwingDrum(Mathf.MoveTowards(drumOpen, 0f, Time.deltaTime * 7f)); // перезарядку прервали
                drumDone = 0;
            }
            float into = Into(reload);
            HeroHandsData.Load load = gun.reload;
            if (load.tucked || gun.one && single.Count > 0) into = Acting(reload, single).into;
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
                PresentTucked(weapon, grip, aim, forward, side, into, reload, single);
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

        // Ствол висит на кости правой кисти: пока она отходит от рукоятки, он остаётся на месте, в левой руке
        private void FreeHand(Transform weapon, Pose hand, Vector3 pole)
        {
            Vector3 place = weapon.position;
            Quaternion turn = weapon.rotation;
            Place(rightArm, hand.position, hand.rotation, pole, rightTurn);
            weapon.SetPositionAndRotation(place, turn);
        }

        private void Slide()
        {
            if (slider) slider.localPosition = Vector3.back * (gun.rest + gun.slide * slid);
        }

        // Правая кисть между рукояткой (0) и затвором (1); затвор тянет её за собой
        private void OnBolt(Transform weapon, Pose from, string fingers, float off, Vector3 pole, Vector3 side)
        {
            Pose bolt = On(weapon, gun.bolt);
            bolt.position -= weapon.forward * (gun.slide * slid);
            Pose hand = Mix(from, bolt, off);
            hand.position += side * (.05f * Mathf.Sin(Mathf.PI * off));
            FreeHand(weapon, hand, Vector3.Lerp(pole, side * .9f - Vector3.up * .8f, off));
            if (off < .5f) Fingers(right, fingers, "open", off * 2f);
            else Fingers(right, "open", gun.id + "_bolt", off * 2f - 1f);
        }

        // ---------- Перезарядка у бока ----------

        /// <summary>Чем помогает корпус: разворот плеч, наклон, поворот и кивок головы (градусы), доля перезарядки.</summary>
        internal struct Act
        {
            public float into, square, lean, turn, nod;
        }

        internal Act Acting(float t, PlayerShooter.SingleLoad single = default)
        {
            if (t <= 0f) return default;
            float into, look, bag;
            if (gun.beltBody)
            {
                // Два узи: взгляд на подсумок, на правый узи, снова на подсумок и на левый за ремнём
                into = Ease(0f, .12f, t) * (1f - Ease(.84f, 1f, t));
                bag = Ease(.16f, .24f, t) * (1f - Ease(.30f, .36f, t)) + Ease(.50f, .57f, t) * (1f - Ease(.61f, .67f, t));
                look = Ease(.33f, .40f, t) * (1f - Ease(.48f, .54f, t));
                float down = Ease(.62f, .69f, t) * (1f - Ease(.80f, .90f, t));
                return new Act
                {
                    into = into, square = 10f * into, lean = 8f * into,
                    turn = 8f * look - 12f * bag - 3f * down, nod = 12f * look + 16f * bag + 20f * down - 4f * into,
                };
            }
            if (gun.one && single.Count > 0)
            {
                float time = t * single.Total, loaded = single.Lead + single.Step * single.Count;
                into = Ease(0f, single.Lead * .55f, time) * (1f - Ease(loaded + single.Tail * .1f, single.Total, time));
                bag = Ease(single.Lead * .1f, single.Lead * .45f, time) * (1f - Ease(single.Lead * .6f, single.Lead * .9f, time));
                look = Ease(single.Lead * .65f, single.Lead, time) * (1f - Ease(loaded, loaded + single.Tail * .6f, time));
            }
            else
            {
                into = Ease(0f, .13f, t) * (1f - Ease(.82f, 1f, t));
                look = Ease(.02f, .12f, t) * (1f - Ease(.24f, .32f, t)) + Ease(.50f, .60f, t) * (1f - Ease(.80f, .92f, t));
                bag = Ease(.26f, .36f, t) * (1f - Ease(.46f, .56f, t));
            }
            // Винтовка остаётся у плеча, заряжает правая рука из правого подсумка
            if (gun.rightLoads) return new Act { into = into, lean = 5f * into, turn = 8f * bag + 4f * look, nod = 12f * look + 16f * bag };
            return new Act
            {
                into = into, square = gun.reload.tucked ? 8f * into : 0f, lean = 9f * into,
                turn = (gun.reload.tucked ? 14f : 4f) * look - 12f * bag, nod = 22f * look + 14f * bag - 5f * into,
            };
        }

        private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float q)
        {
            float p = 1f - q;
            return a * (p * p * p) + b * (3f * p * p * q) + c * (3f * p * q * q) + d * (q * q * q);
        }

        /// <summary>Ствол уходит к правому боку, правая рука держит рукоятку, левая занята магазином или патронами.</summary>
        private void PresentTucked(Transform weapon, Vector3 grip, Quaternion aim, Vector3 forward, Vector3 side, float into, float t,
            PlayerShooter.SingleLoad single)
        {
            Vector3 up = Vector3.up;
            HeroHandsData.Load load = gun.reload;
            bool one = gun.one && single.Count > 0;
            // Ствол подаётся вниз, когда магазин тянут, и вверх от удара ладонью; патрон толкает его чуть-чуть
            float tug;
            if (one)
            {
                float s = (t * single.Total - single.Lead) / single.Step;
                s = s < 0f || s >= single.Count ? 0f : s - Mathf.Floor(s);
                tug = s > .35f && s < .6f ? .007f * Mathf.Sin(Mathf.PI * (s - .35f) / .25f) : 0f;
            }
            else
            {
                tug = t > .15f && t < .22f ? -.015f * Mathf.Sin(Mathf.PI * Ease(.15f, .22f, t))
                    : t > .70f && t < .77f ? (Top ? -.016f : .022f) * Mathf.Sin(Mathf.PI * (t - .70f) / .07f) : 0f;
            }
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
            if (one) SingleHand(weapon, side, forward, t, single);
            else MagazineHand(weapon, side, forward, t, On(weapon, leftHold));
        }

        // «Оса»: магазин лежит сверху и заходит под прицел сзади, путь — по шагам
        private bool Top => gun.reload.steps != null && gun.reload.steps.Length == 3;

        /// <summary>
        /// Левая рука сдёргивает пустой магазин, берёт полный из подсумка спереди, вставляет и подбивает ладонью.
        /// Рука идёт дугами: останавливается только у магазина и у подсумка. <paramref name="hold"/> — где она держала оружие.
        /// </summary>
        private void MagazineHand(Transform weapon, Vector3 side, Vector3 forward, float t, Pose hold)
        {
            Vector3 up = Vector3.up, outward = -side;
            Quaternion aim = weapon.rotation;
            HeroHandsData.Load load = gun.reload;
            bool top = Top;
            float bagAt = top ? .42f : .43f, liftAt = top ? .455f : .47f, underAt = top ? .59f : .645f, seatAt = top ? .72f : .70f;
            string id = gun.id, holding = id + "_mag", taking = id + "_bag";
            Pose seat = On(weapon, load.left), bag = On(hips, gun.bag.left);
            magNow = load.mag;
            Vector3 near = seat.position + aim * (top ? new Vector3(-.05f, .07f, 0f) : new Vector3(-.073f, -.029f, 0f));
            Pose pulled = new Pose(seat.position + aim * load.pull * 1.25f, seat.rotation);
            Pose under = new Pose(seat.position + aim * load.pull * 1.55f, seat.rotation);
            if (top && t >= .15f && t < seatAt)
            {
                pulled = under = Along(weapon, 0f); // заодно magNow: как магазин лежит в кисти за прицелом
            }
            Vector3 over = bag.position + up * .125f - side * .03f + forward * .03f;
            Vector3 holdPole = side * -Elbow - up, workPole = side * -.75f - up * .9f, bagPole = side * -.8f - up * .25f - forward * .55f;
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
                from = q < .5f ? leftShape : "open"; to = q < .5f ? "open" : holding;
                q = q < .5f ? q * 2f : q * 2f - 1f;
            }
            else if (t < .24f)
            {
                q = Mathf.Pow(Ease(.15f, .24f, t), 1.4f);
                Pose now = top ? Along(weapon, 1f - q) : Mix(seat, pulled, q);
                at = now.position;
                turn = now.rotation;
                pole = workPole;
                from = holding; to = null; q = 0f;
            }
            else if (t < bagAt)
            {
                q = Ease(.24f, bagAt, t);
                at = Arc(pulled.position, pulled.position + outward * .088f - up * (top ? .02f : .10f), over + up * .06f + outward * .06f,
                    bag.position, Mathf.InverseLerp(.24f, bagAt, t) * .25f + .75f * q);
                turn = Quaternion.Slerp(pulled.rotation, bag.rotation, Ease(.26f, .40f, t));
                pole = Vector3.Lerp(workPole, bagPole, q);
                from = t < .34f ? holding : "open"; to = t < .34f ? "open" : taking;
                q = t < .34f ? Ease(.24f, .29f, t) : Ease(.35f, bagAt, t);
            }
            else if (t < liftAt)
            {
                at = bag.position;
                turn = bag.rotation;
                pole = bagPole;
                from = taking; to = null; q = 0f;
            }
            else if (t < underAt)
            {
                q = Ease(liftAt, underAt, t);
                at = Arc(bag.position, over + up * .09f, under.position + outward * .10f - up * (top ? -.03f : .044f), under.position, q);
                turn = Quaternion.Slerp(bag.rotation, under.rotation, Ease(liftAt + .03f, underAt - .015f, t));
                pole = Vector3.Lerp(bagPole, workPole, q);
                from = taking; to = holding; q = Ease(liftAt + .03f, underAt - .025f, t);
            }
            else if (t < seatAt)
            {
                q = (t - underAt) / (seatAt - underAt);
                Pose now = top ? Along(weapon, q) : Mix(under, seat, q * q);
                at = now.position;
                turn = now.rotation;
                pole = workPole;
                from = holding; to = null; q = 0f;
            }
            else if (t < .79f)
            {
                float s = Mathf.Sin(Mathf.PI * (t - seatAt) / (.79f - seatAt));
                at = seat.position + aim * (top ? Vector3.up : Vector3.down) * (.05f * s * s); // отвёл ладонь и подбил магазин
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
                from = q < .5f ? holding : "open"; to = q < .5f ? "open" : leftShape;
                q = q < .5f ? q * 2f : q * 2f - 1f;
            }
            Place(leftArm, at, turn, pole, leftTurn);
            Fingers(left, from, to, q);
            Open(t > .27f && t < .60f);

            if (!magazine) return;
            if (t < .15f || t >= seatAt)
            {
                Seat();
            }
            else if (t < .24f)
            {
                fallStart = -1f;
                Put(On(leftArm.hand, magNow), 1f);
            }
            else if (t < bagAt + .01f)
            {
                Fall(magNow);
            }
            else
            {
                Put(Mix(On(leftArm.hand, gun.bag.mag), On(leftArm.hand, magNow), Ease(liftAt + .03f, underAt - .025f, t)),
                    Mathf.Lerp(Shallow, 1f, Ease(liftAt, liftAt + .07f, t)));
            }
        }

        /// <summary>Магазин в руке. <paramref name="seen"/> меньше 1 — низ ещё в подсумке, видна только верхняя часть.</summary>
        private void Put(Pose place, float seen)
        {
            if (!magazine.gameObject.activeSelf) magazine.gameObject.SetActive(true);
            Vector3 size = magScale;
            if (seen < 1f && magazine.TryGetComponent(out MeshFilter shape))
            {
                // Укорачивается вдоль самой длинной стороны, верхний край остаётся в пальцах
                Bounds box = shape.sharedMesh.bounds;
                int axis = box.size.y >= box.size.x && box.size.y >= box.size.z ? 1 : box.size.z >= box.size.x ? 2 : 0;
                Vector3 along = Vector3.zero;
                along[axis] = 1f;
                along = place.rotation * along;
                place.position += along * ((along.y >= 0f ? box.max[axis] : box.min[axis]) * magScale[axis] * (1f - seen));
                size[axis] *= seen;
            }
            magazine.localScale = size;
            magazine.SetPositionAndRotation(place.position, place.rotation);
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
            if (rightWorks)
            {
                Pose keep = On(weapon, leftHold);
                Place(leftArm, keep.position, keep.rotation, side * -Elbow - Vector3.up, leftTurn);
                Fingers(left, leftShape, null, 0f);
            }
            else
            {
                Place(rightArm, grip + aim * load.right.p, aim * load.right.q, Vector3.Lerp(side * .25f - Vector3.up, side - Vector3.up * .6f, into), rightTurn);
                Fingers(right, gun.id, null, 0f);
            }
            SingleHand(weapon, side, aim * Vector3.forward, t, single);
        }

        /// <summary>Рука с патронами: дугой в подсумок, дугой к окну, патрон за патроном и обратно на место.</summary>
        private void SingleHand(Transform weapon, Vector3 side, Vector3 forward, float t, PlayerShooter.SingleLoad single)
        {
            HeroHandsData.Load load = gun.reload;
            bool rightWorks = gun.rightLoads;
            Vector3 up = Vector3.up, outward = rightWorks ? side : -side;
            SidearmPose.Arm arm = rightWorks ? rightArm : leftArm;
            SkinnedMeshRenderer skin = rightWorks ? right : left;
            float time = t * single.Total;
            slid = 0f;
            if (rightWorks && WorkBolt(weapon, side, time, single)) return;
            WorkDrum(time, single);
            float leadAt = gun.cycle == HeroHandsData.Cycle.Bolt ? Mathf.InverseLerp(.34f, 1f, time / single.Lead) * single.Lead : time;
            Pose hold = On(weapon, rightWorks ? gun.hold.right : leftHold);
            Pose port = On(weapon, rightWorks ? load.right : load.left);
            Pose near = port;
            if (drum) near.position += weapon.rotation * load.near;
            else near.position += outward * .05f + (rightWorks ? up * .05f : up * -.07f) - weapon.forward * .05f;
            Pose bag = On(hips, gun.bag.left);
            Vector3 over = bag.position + up * .13f + outward * .05f + forward * .03f;
            bool bolted = rightWorks && gun.cycle == HeroHandsData.Cycle.Bolt;
            Pose atBolt = On(weapon, gun.bolt);
            atBolt.position -= weapon.forward * gun.slide;
            string id = gun.id, loading = id + "_mag", taking = id + "_bag", free = rightWorks ? id : leftShape;
            Vector3 holdPole = outward * (rightWorks ? .25f : Elbow) - up, workPole = outward * .75f - up * .9f,
                bagPole = outward * .8f - up * .25f - forward * .55f;

            Pose hand;
            Vector3 pole;
            bool round = false, fromBag = false;
            float taken = 0f; // граната ложится в пальцах из того, как её взяли, в то, как вставляют
            if (time < single.Lead)
            {
                float s = leadAt / single.Lead;
                float q;
                if (s < .50f)
                {
                    q = Ease(0f, .50f, s);
                    Pose start = bolted ? atBolt : hold;
                    hand.position = Arc(start.position, start.position + outward * .09f - up * .05f, over + up * .05f, bag.position, q);
                    hand.rotation = Quaternion.Slerp(start.rotation, bag.rotation, Ease(.1f, .9f, q));
                    pole = Vector3.Lerp(holdPole, bagPole, q);
                    if (q < .5f) Fingers(skin, bolted ? id + "_bolt" : free, "open", q * 2f);
                    else Fingers(skin, "open", taking, q * 2f - 1f);
                }
                else if (s < .57f)
                {
                    hand = bag;
                    pole = bagPole;
                    Fingers(skin, taking, null, 0f);
                    round = fromBag = true;
                }
                else
                {
                    q = Ease(.57f, 1f, s);
                    hand.position = Arc(bag.position, over + up * .07f, near.position + outward * .09f - up * .04f, near.position, q);
                    hand.rotation = Quaternion.Slerp(bag.rotation, near.rotation, Ease(.15f, .9f, q));
                    pole = Vector3.Lerp(bagPole, workPole, q);
                    Fingers(skin, taking, loading, q);
                    round = true;
                    fromBag = q < .5f;
                    taken = q;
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
                hand.position = Arc(port.position, near.position + outward * .02f, hold.position + outward * .07f - up * .05f, hold.position, q);
                if (drum) hand.position += outward * (.06f * Mathf.Sin(Mathf.PI * q)); // ладонь захлопывает барабан и обходит его
                hand.rotation = Quaternion.Slerp(port.rotation, hold.rotation, Ease(.1f, 1f, q));
                pole = Vector3.Lerp(workPole, holdPole, q);
                if (q < .5f) Fingers(skin, loading, "open", q * 2f);
                else Fingers(skin, "open", free, q * 2f - 1f);
            }
            if (rightWorks) FreeHand(weapon, hand, pole);
            else Place(arm, hand.position, hand.rotation, pole, leftTurn);
            Slide();
            Open(leadAt > single.Lead * .2f && leadAt < single.Lead * .85f);
            if (!magazine) return;
            magazine.gameObject.SetActive(round);
            Pose at = On(arm.hand, fromBag ? gun.bag.mag : load.mag);
            if (drum && time < single.Lead) at = Mix(On(arm.hand, gun.bag.mag), On(arm.hand, load.mag), Ease(.15f, .85f, taken));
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

        private void LeftHand(Transform weapon, Vector3 side, Vector3 forward, float t)
        {
            Pose hold = On(weapon, leftHold);
            if (gun.cycle == HeroHandsData.Cycle.Pump) hold.position -= weapon.forward * (gun.slide * slid);
            Vector3 holdPole = side * -Elbow - Vector3.up;
            string id = gun.id;
            if (t <= 0f || gun.bag == null || gun.bag.left.p == Vector3.zero)
            {
                Place(leftArm, hold.position, hold.rotation, holdPole, leftTurn);
                Fingers(left, leftShape, null, 0f);
                Open(false);
                Seat();
                return;
            }
            MagazineHand(weapon, side, forward, t, hold);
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

        /// <summary>
        /// Два узи. Оба пустых магазина падают сами, левый узи уходит за ремень, левая рука вставляет магазин в правый,
        /// берёт второй и вставляет в левый, потом выхватывает его из-за ремня.
        /// </summary>
        internal void PresentPair(Transform rightGun, Transform leftGun, Vector3 rightGrip, Quaternion rightAim,
            Vector3 leftGrip, Quaternion leftAim, Vector3 loadGrip, Quaternion loadAim, Vector3 forward, Vector3 side, float t)
        {
            const float Away = .15f, Back = .83f;
            FindSecond(leftGun);
            float into = Ease(0f, .12f, t) * (1f - Ease(.84f, 1f, t));
            HeroHandsData.Load load = gun.reload;
            loadGrip += forward * load.fw + side * load.sd + Vector3.up * load.up;
            // Ствол чуть подаётся от руки, когда в него входит магазин
            loadGrip += Vector3.up * (t > .43f && t < .50f ? .02f * Mathf.Sin(Mathf.PI * (t - .43f) / .07f) : 0f);
            RightGun(rightGun, Vector3.Lerp(rightGrip, loadGrip, into), Quaternion.Slerp(rightAim, loadAim, into), side, into);

            Pose belt = On(hips, gun.belt), free = new Pose(leftGrip, leftAim);
            bool belted = t > Away && t < Back;
            Belt(belted);
            if (belted)
            {
                leftGun.SetPositionAndRotation(belt.position, belt.rotation);
                PairHand(rightGun, leftGun, side, forward, t);
                leftGun.SetPositionAndRotation(belt.position, belt.rotation); // висит на кости кисти: рука ушла к подсумку и увела его
            }
            else
            {
                float q = t <= 0f ? 0f : t < .5f ? Ease(.01f, Away, t) : 1f - Ease(Back, 1f, t);
                Pose place = Mix(free, belt, q);
                place.position += (forward * .10f - side * .04f) * Mathf.Sin(Mathf.PI * q); // дугой, мимо живота
                Vector3 wrist = place.position + place.rotation * gun.hold.left.p;
                Place(leftArm, wrist, place.rotation * gun.hold.left.q,
                    Vector3.Lerp(side * -.5f - Vector3.up, side * -.9f - Vector3.up * .5f, q), leftTurn);
                leftGun.SetPositionAndRotation(place.position + leftArm.hand.position - wrist, place.rotation);
                Fingers(left, gun.id, null, 0f);
                Open(false);
            }
            PairMagazine(magazine, rightGun, t, .25f, .44f, .29f, .38f, 0);
            PairMagazine(secondMag, leftGun, t, .58f, .745f, .62f, .69f, 1);
        }

        private readonly Pose[] dropped = new Pose[2];
        private readonly float[] droppedAt = { -1f, -1f };

        /// <summary>
        /// Магазин одного узи: пустой падает, полный появляется в руке у подсумка в <paramref name="took"/>
        /// и встаёт на место в <paramref name="seated"/>.
        /// </summary>
        private void PairMagazine(Transform mag, Transform frame, float t, float took, float seated, float turnFrom, float turnTo, int k)
        {
            if (!mag) return;
            if (t < .05f || t >= seated)
            {
                droppedAt[k] = -1f;
                if (!mag.gameObject.activeSelf) mag.gameObject.SetActive(true);
                mag.localScale = magScale;
                mag.SetPositionAndRotation(frame.position + frame.rotation * Vector3.Scale(magSeat, frame.lossyScale), frame.rotation * magTurn);
                return;
            }
            if (t < took)
            {
                if (droppedAt[k] < 0f)
                {
                    droppedAt[k] = Time.time;
                    dropped[k] = new Pose(mag.position, mag.rotation);
                }
                float s = Time.time - droppedAt[k], down = .3f * s + 4.9f * s * s;
                mag.SetPositionAndRotation(dropped[k].position + Vector3.down * down, dropped[k].rotation * Quaternion.Euler((k == 0 ? 70f : -50f) * s, 0f, 30f * s));
                mag.gameObject.SetActive(down < 1.3f);
                return;
            }
            Transform own = magazine;
            magazine = mag; // общий показ магазина в руке
            Put(Mix(On(leftArm.hand, gun.bag.mag), On(leftArm.hand, gun.reload.mag), Ease(turnFrom, turnTo, t)),
                Mathf.Lerp(Shallow, 1f, Ease(took + .03f, took + .08f, t)));
            magazine = own;
        }

        /// <summary>Левая рука между ремнём, подсумком, правым узи и левым: везде дугами.</summary>
        private void PairHand(Transform rightGun, Transform leftGun, Vector3 side, Vector3 forward, float t)
        {
            Vector3 up = Vector3.up, outward = -side;
            HeroHandsData.Load load = gun.reload;
            string id = gun.id, holding = id + "_mag", taking = id + "_bag";
            Pose grip = On(leftGun, gun.hold.left), bag = On(hips, gun.bag.left), first = On(rightGun, load.left), second = On(leftGun, load.left);
            Pose under = new Pose(first.position + rightGun.rotation * load.pull * .7f, first.rotation);
            Pose beside = new Pose(second.position + leftGun.rotation * load.pull * .65f, second.rotation);
            Vector3 over = bag.position + up * .125f + outward * .04f;
            Vector3 bagPole = side * -.8f - up * .25f - forward * .55f, workPole = side * -.75f - up * .9f, gripPole = side * -.9f - up * .5f;
            Pose hand;
            Vector3 pole;
            float q;
            if (t < .25f)
            {
                q = Ease(.15f, .25f, t);
                hand = Sweep(grip, bag, grip.position + outward * .09f + forward * .06f, over, q);
                pole = Vector3.Lerp(gripPole, bagPole, q);
                Through(id, taking, q);
            }
            else if (t < .28f || t >= .58f && t < .61f)
            {
                hand = bag;
                pole = bagPole;
                Fingers(left, taking, null, 0f);
            }
            else if (t < .40f)
            {
                q = Ease(.28f, .40f, t);
                hand = Sweep(bag, under, over + up * .09f, under.position + outward * .10f - up * .03f, q);
                pole = Vector3.Lerp(bagPole, workPole, q);
                Fingers(left, taking, holding, q);
            }
            else if (t < .44f)
            {
                q = (t - .40f) / .04f;
                hand = Mix(under, first, q * q);
                pole = workPole;
                Fingers(left, holding, null, 0f);
            }
            else if (t < .49f)
            {
                float s = Mathf.Sin(Mathf.PI * (t - .44f) / .05f);
                hand = first;
                hand.position += rightGun.rotation * Vector3.down * (.045f * s * s); // подбил ладонью
                pole = workPole;
                Fingers(left, holding, "open", .35f * s);
            }
            else if (t < .58f)
            {
                q = Ease(.49f, .58f, t);
                hand = Sweep(first, bag, first.position + outward * .09f - up * .04f, over, q);
                pole = Vector3.Lerp(workPole, bagPole, q);
                Through(holding, taking, q);
            }
            else if (t < .70f)
            {
                q = Ease(.61f, .70f, t);
                hand = Sweep(bag, beside, over + up * .07f, beside.position + outward * .06f + up * .06f, q);
                pole = Vector3.Lerp(bagPole, gripPole, q);
                Fingers(left, taking, holding, q);
            }
            else if (t < .745f)
            {
                q = (t - .70f) / .045f;
                hand = Mix(beside, second, q * q);
                pole = gripPole;
                Fingers(left, holding, null, 0f);
            }
            else
            {
                q = Ease(.755f, .83f, t);
                hand = Sweep(second, grip, second.position + forward * .07f + outward * .03f, grip.position + forward * .07f + outward * .03f, q);
                pole = gripPole;
                Through(holding, id, q);
            }
            Place(leftArm, hand.position, hand.rotation, pole, leftTurn);
            Open(t > .20f && t < .34f || t > .53f && t < .66f);
        }

        private static Pose Sweep(Pose a, Pose b, Vector3 first, Vector3 second, float q) =>
            new Pose(Arc(a.position, first, second, b.position, q), Quaternion.Slerp(a.rotation, b.rotation, Ease(.1f, .9f, q)));

        // Пальцы разжались и сжались уже на другом
        private void Through(string from, string to, float q)
        {
            if (q < .5f) Fingers(left, from, "open", q * 2f);
            else Fingers(left, "open", to, q * 2f - 1f);
        }

        /// <summary>У левого узи магазин тоже отдельный, как у правого.</summary>
        private void FindSecond(Transform leftGun)
        {
            if (secondFrame || !leftGun.TryGetComponent(out secondFrame)) return;
            droppedAt[0] = droppedAt[1] = -1f;
            HeroHandsData.Variant split = System.Array.Find(gun.bodies, v => v.source == secondFrame.sharedMesh);
            if (split != null)
            {
                secondFrame.sharedMesh = split.body;
                secondMag = Loose(leftGun); // на левом такой же обвес, что и на правом
                if (!secondMag)
                {
                    secondMag = Detail(leftGun, "Magazine", gun.magazine);
                    secondMag.GetComponent<MeshRenderer>().sharedMaterials = new[] { data.magazines };
                }
            }
            secondBody = secondFrame.sharedMesh;
        }

        private void Belt(bool on)
        {
            if (!gun.beltBody || !secondFrame) return;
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
