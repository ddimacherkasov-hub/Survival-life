using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Тело Восьмого: ползёт на руках, волоча тушу. Клипов у него нет, всё ставит этот код. Ладони и ступни стоят на полу
    /// на месте, пока туша проходит мимо, и переступают по одной, поэтому он не скользит ни прямо, ни на повороте.
    /// Три щупальца впереди щупают пол и бьют, передняя голова смотрит на героя, две на спине — куда хотят.
    /// Приёмы боя — <see cref="Act"/>, время считается так, что 1 — сам удар. Размеры в коде — в метрах модели (рост 1,9).
    /// </summary>
    public sealed class CrawlBody : MonoBehaviour
    {
        public enum Move { Crawl, Whip, Tuck, Slide, Roar, Stunned, Dead, Grab, Spit, Chorus, Drink }

        private const float ArmScale = 1.4f, MaxStretch = 1.2f;
        /// <summary>Сетка пути лежит чуть выше пола, а он на полу весь: опускаем на столько метров модели.</summary>
        private const float Sink = 0.045f;

        /// <summary>Рука или нога: где стоит и куда шагает.</summary>
        private sealed class Limb
        {
            public Transform root, upper, lower, end;
            public Transform[] below;                 // кости ниже локтя: их раздвигает растяжение
            public Vector3[] belowRest;
            public Vector3 upperWay, lowerWay;        // направления костей в покое
            public float upperLength, lowerLength;
            public Vector3 home, pole;
            public float range, lift, height;
            public Limb pair;
            public bool hand;

            public Vector3 planted, from;
            public Quaternion turn;
            public float swing = -1f, swingTime, still;
            public Vector3 freeAt;
            public float free;

            public bool Planted => swing < 0f;
        }

        private sealed class Tentacle
        {
            public Transform[] bones;
            public Vector3[] ways;                    // куда смотрит каждое звено в покое
            public Vector3[] rest;                    // где стоит каждое звено: дотянувшись, щупальце растягивается
            public float side, phase;
        }

        /// <summary>Поза туши. Углы — градусы, сдвиги — метры модели.</summary>
        private struct Shape
        {
            public float lean, roll, twist, rise, back, tip, jaw, faceUp, breath, loll;
        }

        private Transform pelvis, face, jaw, skulls, headBig, headSmall, belly, hump, neck;
        private Transform[] spine;
        private Vector3 pelvisRest, bellyRest;
        private readonly Limb[] limbs = new Limb[4];  // руки, потом ноги; чётные — правые
        private readonly Tentacle[] tentacles = new Tentacle[3];
        private readonly Vector3[] stretched = new Vector3[6];

        private Shape now;
        private Move move;
        private float moveTime, windup = 1f, side = 1f;
        private Vector3 lastPlace, velocity;
        private float lastYaw, yawRate, faceYaw, facePitch, clock, surge, surgeSpeed, sag, sagSpeed, whip;
        private Vector3? aim;
        private Vector3 holdAt;
        private bool holding;
        private float reach, spit, chorus;            // насколько щупальце дотянулось; работают левая и правая головы
        private readonly bool[] knocked = new bool[3];
        private readonly float[] limp = new float[3]; // голова повисла: передняя, левая, правая
        private bool ready;

        public Move Current => move;
        /// <summary>Сколько прошло от замаха: 1 — сам удар.</summary>
        public float Share => moveTime / windup;
        /// <summary>Насколько уехала по полу опорная ладонь за кадр, м: для проверок.</summary>
        public float Slip { get; private set; }

        public static CrawlBody Take(GameObject boss)
        {
            Transform found = Find(boss.transform, "Pelvis");
            if (found == null)
            {
                return null;
            }
            GameObject model = found.parent.gameObject;
            return model.TryGetComponent(out CrawlBody body) ? body : model.AddComponent<CrawlBody>();
        }

        /// <summary>Начать приём; сам удар — через seconds. from — с какой стороны хлещет: 1 справа, -1 слева.</summary>
        public void Act(Move next, float seconds, float from = 1f)
        {
            move = next;
            moveTime = 0f;
            windup = Mathf.Max(0.05f, seconds);
            side = from;
        }

        /// <summary>Куда смотрит передняя голова; null — прямо.</summary>
        public void LookAt(Vector3? point) => aim = point;

        /// <summary>Дотянуться щупальцем до точки (герой, колба) и держать; null — отпустить.</summary>
        public void Hold(Vector3? point)
        {
            holding = point.HasValue;
            holdAt = point ?? holdAt;
        }

        /// <summary>Голова выбита (повисла) или очнулась: 0 — передняя, 1 — левая, 2 — правая.</summary>
        public void Knock(int head, bool isOut) => knocked[head] = isOut;

        /// <summary>Где сейчас голова: 0 — передняя, 1 — левая, 2 — правая.</summary>
        public Vector3 HeadPlace(int head) => head == 0 ? face.TransformPoint(new Vector3(0.02f, 0.12f, 0.2f))
            : head == 1 ? headBig.TransformPoint(new Vector3(-0.06f, 0.13f, 0.1f)) : headSmall.TransformPoint(new Vector3(0.08f, 0.1f, 0.12f));

        public Vector3 LeftMouth => headBig.TransformPoint(new Vector3(-0.04f, 0.08f, 0.24f));

        private void Awake() => Setup();

        private static Transform Find(Transform from, string bone)
        {
            foreach (Transform t in from.GetComponentsInChildren<Transform>())
            {
                if (t.name == bone)
                {
                    return t;
                }
            }
            return null;
        }

        public void Setup()
        {
            if (ready)
            {
                return;
            }
            Transform Bone(string id) => Find(transform, id);
            pelvis = Bone("Pelvis");
            pelvisRest = pelvis.localPosition;
            spine = new[] { Bone("Spine1"), Bone("Spine2"), Bone("Chest") };
            face = Bone("Face");
            jaw = Bone("Jaw");
            neck = Bone("Neck");
            skulls = Bone("Skulls");
            headBig = Bone("HeadBig");
            headSmall = Bone("HeadSmall");
            belly = Bone("Belly");
            bellyRest = belly.localPosition;
            hump = Bone("Hump");
            for (int i = 0; i < 4; i++)
            {
                string s = i % 2 == 0 ? "R" : "L";
                float x = i % 2 == 0 ? 1f : -1f;
                bool hand = i < 2;
                limbs[i] = hand
                    ? Arm(Bone("Clavicle" + s), Bone("UpperArm" + s), Bone("ForeArm" + s), Bone("Wrist" + s), Bone("Hand" + s))
                    : Leg(pelvis, Bone("Thigh" + s), Bone("Shin" + s), Bone("Foot" + s));
                if (hand)
                {
                    limbs[i].height = (i == 0 ? 0.3f : 0.24f) - Sink; // кость ладони над полом: правая кисть у модели крупнее
                }
                limbs[i].home = hand ? new Vector3(0.92f * x, limbs[i].height, -0.2f) : new Vector3(0.7f * x, limbs[i].height, 0.12f);
                limbs[i].pole = hand ? new Vector3(x, 0.25f, -0.75f) : new Vector3(0.55f * x, 0.9f, 0.6f);
            }
            for (int i = 0; i < 4; i++)
            {
                limbs[i].pair = limbs[i ^ 1];
            }
            for (int i = 0; i < 3; i++)
            {
                string id = i == 0 ? "TentacleR" : i == 1 ? "TentacleM" : "TentacleL";
                int count = i == 2 ? 6 : 4;
                var t = new Tentacle { bones = new Transform[count], ways = new Vector3[count], rest = new Vector3[count], side = i == 0 ? 1f : i == 1 ? 0.35f : -1f, phase = i * 2.1f };
                for (int k = 0; k < count; k++)
                {
                    t.bones[k] = Bone(id + k);
                    t.rest[k] = t.bones[k].localPosition;
                }
                for (int k = 0; k < count; k++)
                {
                    t.ways[k] = k < count - 1 ? t.bones[k + 1].localPosition.normalized : t.ways[k - 1];
                }
                tentacles[i] = t;
            }
            ready = true;
            Settle();
        }

        private static Limb Arm(Transform root, Transform upper, Transform lower, Transform wrist, Transform hand)
        {
            upper.localScale = Vector3.one * ArmScale; // в позе покоя ладони не достают до пола на полметра
            return Fill(new Limb
            {
                root = root, upper = upper, lower = lower, end = hand, below = new[] { lower, wrist, hand },
                range = 0.95f, lift = 0.3f, hand = true,
            }, ArmScale);
        }

        private static Limb Leg(Transform root, Transform upper, Transform lower, Transform foot)
        {
            Limb leg = Fill(new Limb { root = root, upper = upper, lower = lower, end = foot, below = new[] { lower, foot }, range = 0.55f, lift = 0.12f }, 1f);
            leg.height = (root.localPosition + upper.localPosition + lower.localPosition + foot.localPosition).y - Sink;
            return leg;
        }

        private static Limb Fill(Limb limb, float scale)
        {
            limb.belowRest = new Vector3[limb.below.Length];
            Vector3 toEnd = Vector3.zero;
            for (int i = 0; i < limb.below.Length; i++)
            {
                limb.belowRest[i] = limb.below[i].localPosition;
                toEnd += i > 0 ? limb.belowRest[i] : Vector3.zero;
            }
            limb.upperWay = limb.belowRest[0].normalized;
            limb.lowerWay = toEnd.normalized;
            limb.upperLength = limb.belowRest[0].magnitude * scale;
            limb.lowerLength = toEnd.magnitude * scale;
            return limb;
        }

        /// <summary>Встать на пол там, где модель сейчас (после переноса).</summary>
        public void Settle()
        {
            lastPlace = transform.position;
            lastYaw = transform.eulerAngles.y;
            velocity = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                // Ладони сразу вразнобой: одна впереди, другая сзади
                limbs[i].planted = transform.TransformPoint(limbs[i].home + Vector3.forward * (limbs[i].range * (i % 3 == 0 ? 0.25f : -0.25f)));
                limbs[i].turn = transform.rotation;
                limbs[i].swing = -1f;
            }
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0f)
            {
                Tick(Time.deltaTime);
            }
        }

        public void Tick(float delta)
        {
            clock += delta;
            moveTime += delta;
            float size = transform.lossyScale.x;
            Vector3 step = (transform.position - lastPlace) / size;
            step.y = 0f;
            if (step.magnitude > 2.5f)
            {
                Settle();
                step = Vector3.zero;
            }
            lastPlace = transform.position;
            float yaw = transform.eulerAngles.y;
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / delta, 1f - Mathf.Exp(-10f * delta));
            lastYaw = yaw;
            velocity = Vector3.Lerp(velocity, step / delta, 1f - Mathf.Exp(-14f * delta));

            Shape want = Want(out float quick);
            Blend(want, 1f - Mathf.Exp(-quick * delta));
            Walk(delta);
            Torso(delta);
            Heads(delta);
            foreach (Limb limb in limbs)
            {
                Reach(limb);
            }
            Feelers(delta);
        }

        // ---------- Поза туши ----------

        private static float Ease(float from, float to, float at) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at));

        private Shape Want(out float quick)
        {
            float share = Share;
            float crawl = 6f + 7f * Mathf.Clamp01(velocity.magnitude); // на ходу наваливается вперёд
            var s = new Shape { lean = crawl, jaw = 4f + 5f * Mathf.Max(0f, Mathf.Sin(clock * 1.7f)), breath = 1f };
            quick = 7f;
            whip = spit = chorus = 0f;
            float free = 0f;
            Vector3 hands = Vector3.zero;
            switch (move)
            {
                case Move.Whip:
                    // Отклонился в сторону замаха, на ударе бросает плечи вперёд
                    float raise = Ease(0f, 0.7f, share), hit = Ease(0.82f, 1.02f, share), rest = Ease(1.25f, 1.75f, share);
                    whip = raise * (1f - rest);
                    s.lean = Mathf.Lerp(Mathf.Lerp(6f, -11f, raise), 17f, hit) * (1f - rest) + 6f * rest;
                    s.twist = side * Mathf.Lerp(26f * raise, -24f, hit) * (1f - rest);
                    s.roll = side * Mathf.Lerp(7f * raise, -6f, hit) * (1f - rest);
                    s.rise = 0.1f * raise * (1f - hit);
                    s.jaw = 10f + 22f * hit * (1f - rest);
                    s.faceUp = -10f * raise * (1f - hit);
                    quick = 16f;
                    if (share > 1.8f)
                    {
                        move = Move.Crawl;
                    }
                    break;
                case Move.Tuck:
                    // Поджался и замер: головы молчат, живот к полу
                    float tuck = Ease(0f, 0.55f, share);
                    s.back = -0.34f * tuck;
                    s.rise = -0.07f * tuck;
                    s.lean = Mathf.Lerp(6f, 16f, tuck);
                    s.tip = 5f * tuck;
                    s.jaw = 0f;
                    s.breath = 1f - tuck;
                    s.faceUp = 6f * tuck;
                    free = 0.85f * tuck;
                    hands = new Vector3(0.95f, 0.28f, 0.32f);
                    quick = 9f;
                    break;
                case Move.Slide:
                    s.back = 0.22f;
                    s.lean = 24f;
                    s.tip = -4f;
                    s.jaw = 30f;
                    s.faceUp = -14f;
                    s.breath = 0f;
                    free = 1f;
                    hands = new Vector3(1.05f, 0.3f, -0.95f);
                    quick = 18f;
                    break;
                case Move.Roar:
                    float up = Ease(0f, 0.75f, share) * (1f - Ease(1.6f, 2.2f, share));
                    s.lean = Mathf.Lerp(6f, -13f, up);
                    s.rise = 0.12f * up;
                    s.jaw = 34f * up + 5f * up * Mathf.Sin(clock * 46f);
                    s.faceUp = -24f * up;
                    s.roll = 2f * up * Mathf.Sin(clock * 31f);
                    free = up;
                    hands = new Vector3(1.25f, 1.15f, 0.15f);
                    quick = 9f;
                    if (share > 2.3f)
                    {
                        move = Move.Crawl;
                    }
                    break;
                case Move.Grab:
                    // Отклонился, щупальце занесено; хлестнул — упёрся ладонями и тянет на себя рывками
                    float back = Ease(0f, 0.75f, share), thrown = Ease(0.9f, 1.05f, share);
                    whip = back * (1f - thrown);
                    s.lean = Mathf.Lerp(Mathf.Lerp(6f, -10f, back), 12f + 6f * Mathf.Sin(clock * 5.5f), thrown);
                    s.back = Mathf.Lerp(-0.1f * back, -0.12f + 0.05f * Mathf.Sin(clock * 5.5f), thrown);
                    s.twist = Mathf.Lerp(-14f * back, 6f, thrown);
                    s.jaw = 12f * back + 24f * thrown;
                    s.faceUp = -12f * back;
                    quick = 12f;
                    break;
                case Move.Spit:
                    // Левая голова отходит назад, набирает и выбрасывается вперёд
                    float fill = Ease(0f, 0.75f, share), out1 = Ease(0.88f, 1.02f, share), done = Ease(1.2f, 1.7f, share);
                    spit = Mathf.Lerp(fill, -1.1f, out1) * (1f - done);
                    s.lean = Mathf.Lerp(-7f * fill, 14f, out1) * (1f - done) + 6f * done;
                    s.twist = Mathf.Lerp(-9f * fill, 8f, out1) * (1f - done);
                    s.rise = 0.07f * fill * (1f - out1);
                    quick = 13f;
                    if (share > 1.75f)
                    {
                        move = Move.Crawl;
                    }
                    break;
                case Move.Chorus:
                    // Правая голова запрокинулась и кричит, туша привстала и дрожит
                    chorus = Ease(0f, 0.16f, share) * (1f - Ease(1.05f, 1.25f, share));
                    s.lean = Mathf.Lerp(6f, -9f, chorus);
                    s.rise = 0.1f * chorus;
                    s.roll = chorus * (-5f + 1.6f * Mathf.Sin(clock * 34f));
                    s.jaw = 8f + 6f * chorus;
                    s.faceUp = 8f * chorus;
                    quick = 9f;
                    if (share > 1.3f)
                    {
                        move = Move.Crawl;
                    }
                    break;
                case Move.Drink:
                    // Навис над колбой и глотает
                    float at = Ease(0f, 0.2f, share), gulp = Mathf.Sin(clock * 7f);
                    s.lean = Mathf.Lerp(6f, -4f + 2.5f * gulp, at);
                    s.rise = 0.08f * at;
                    s.back = 0.08f * at + 0.025f * gulp * at;
                    s.jaw = 20f * at + 9f * at * gulp;
                    s.faceUp = -16f * at;
                    s.breath = 1.6f;
                    quick = 9f;
                    break;
                case Move.Stunned:
                    s.lean = 30f;
                    s.rise = -0.1f;
                    s.roll = 9f * Mathf.Sin(clock * 2.1f);
                    s.twist = 7f * Mathf.Sin(clock * 1.6f + 1f);
                    s.jaw = 17f;
                    s.faceUp = 11f;
                    s.loll = 1f;
                    quick = 10f;
                    break;
                case Move.Dead:
                    float fall = Ease(0f, 0.8f, moveTime / 1.5f);
                    // Заваливается набок, на левое плечо
                    s.lean = Mathf.Lerp(-10f, 34f, fall);
                    s.rise = -0.1f * fall;
                    s.roll = 74f * fall;
                    s.twist = -16f * fall;
                    s.jaw = 24f;
                    s.faceUp = 12f * fall;
                    s.loll = fall;
                    s.breath = 1f - fall;
                    free = fall;
                    quick = 9f;
                    limbs[0].freeAt = new Vector3(0.15f, 0.34f, 0.75f);
                    limbs[1].freeAt = new Vector3(-1.75f, 0.22f, 0.35f);
                    break;
            }
            for (int i = 0; i < 2; i++)
            {
                limbs[i].free = free;
                if (move != Move.Dead)
                {
                    limbs[i].freeAt = new Vector3(hands.x * (i == 0 ? 1f : -1f), hands.y, hands.z);
                }
            }
            return s;
        }

        private void Blend(Shape want, float part)
        {
            now.lean = Mathf.Lerp(now.lean, want.lean, part);
            now.roll = Mathf.Lerp(now.roll, want.roll, part);
            now.twist = Mathf.Lerp(now.twist, want.twist, part);
            now.rise = Mathf.Lerp(now.rise, want.rise, part);
            now.back = Mathf.Lerp(now.back, want.back, part);
            now.tip = Mathf.Lerp(now.tip, want.tip, part);
            now.jaw = Mathf.Lerp(now.jaw, want.jaw, part);
            now.faceUp = Mathf.Lerp(now.faceUp, want.faceUp, part);
            now.breath = Mathf.Lerp(now.breath, want.breath, part);
            now.loll = Mathf.Lerp(now.loll, want.loll, part);
        }

        private void Torso(float delta)
        {
            // Плечи идут за ладонями: какая впереди, то плечо и подалось
            Vector3 right = transform.InverseTransformPoint(limbs[0].planted), left = transform.InverseTransformPoint(limbs[1].planted);
            float grip = 1f - limbs[0].free;
            float yaw = Mathf.Clamp((right.z - left.z) * -13f, -14f, 14f) * grip;
            float raised = (Lifted(limbs[0]) - Lifted(limbs[1])) * grip;
            float turn = Mathf.Clamp(yawRate * 0.12f, -13f, 13f);

            // Рывок туши: вцепился — подтянул, и живот догоняет
            float pull = Mathf.Clamp(velocity.magnitude, 0f, 2.2f) * 0.055f * (Pull(limbs[0]) + Pull(limbs[1])) * grip;
            Spring(ref surge, ref surgeSpeed, pull, 130f, 15f, delta);
            float breath = Mathf.Sin(clock * 1.9f) * now.breath;
            pelvis.localPosition = pelvisRest + new Vector3(0f, now.rise - Sink + 0.012f * breath + 0.05f * Mathf.Abs(raised), now.back + surge);
            pelvis.localRotation = Quaternion.Euler(now.tip, turn * -0.3f, now.roll * 0.35f + raised * 2.5f);
            float lean = now.lean + 26f * surge + 1.6f * breath;
            foreach (Transform bone in spine)
            {
                bone.localRotation = Quaternion.Euler(lean / 3f, (now.twist + yaw + turn) / 3f, (now.roll * 0.65f + raised * 5f) / 3f);
            }
            hump.localScale = Vector3.one * (1f + 0.035f * breath);
            Spring(ref sag, ref sagSpeed, -surgeSpeed * 0.05f, 90f, 7f, delta);
            belly.localPosition = bellyRest + new Vector3(0f, Mathf.Clamp(sag, -0.05f, 0.09f), Mathf.Clamp(-surge * 0.5f, -0.08f, 0.08f));
            belly.localScale = Vector3.one * (1f + 0.025f * Mathf.Sin(clock * 1.9f - 0.8f) * now.breath);
        }

        private static float Lifted(Limb limb) => limb.Planted ? 0f : Mathf.Sin(limb.swing * Mathf.PI);

        /// <summary>Насколько сильно тянет эта рука: больше всего сразу после того, как вцепилась.</summary>
        private float Pull(Limb limb)
        {
            if (!limb.Planted)
            {
                return -0.4f;
            }
            float ahead = (transform.InverseTransformPoint(limb.planted).z - limb.home.z) / limb.range;
            return Mathf.Clamp01(ahead + 0.5f);
        }

        private static void Spring(ref float value, ref float speed, float to, float force, float damping, float delta)
        {
            // Мелкими шагами: на просадке кадров пружина не разлетается
            for (float left = Mathf.Min(delta, 0.1f); left > 0f; left -= 0.012f)
            {
                float dt = Mathf.Min(left, 0.012f);
                speed += ((to - value) * force - speed * damping) * dt;
                value += speed * dt;
            }
        }

        private void Heads(float delta)
        {
            float yaw = 0f, pitch = 0f;
            if (aim.HasValue && now.loll < 0.5f)
            {
                Vector3 to = transform.InverseTransformPoint(aim.Value) - pelvisRest;
                yaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -42f, 42f);
                pitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -12f, 12f);
            }
            float part = 1f - Mathf.Exp(-9f * delta);
            for (int i = 0; i < 3; i++)
            {
                limp[i] = Mathf.Lerp(limp[i], knocked[i] ? 1f : 0f, 1f - Mathf.Exp(-(knocked[i] ? 11f : 3f) * delta)); // падает сразу, поднимается медленно
            }
            faceYaw = Mathf.Lerp(faceYaw, yaw, part);
            facePitch = Mathf.Lerp(facePitch, pitch, part);
            float up = 1f - limp[0], swing = Mathf.Sin(clock * 1.5f);
            face.localRotation = Quaternion.Euler((facePitch * 0.6f + now.faceUp + 2f * Mathf.Sin(clock * 2.3f) * now.breath) * up + 26f * limp[0], faceYaw * up + 6f * swing * limp[0],
                5f * Mathf.Sin(clock * 0.9f) * now.breath + 14f * now.loll + 20f * limp[0]);
            jaw.localRotation = Quaternion.Euler(Mathf.Lerp(Mathf.Max(0f, now.jaw), 20f, limp[0]), 0f, 0f);

            // Задние головы живут сами по себе, иногда дёргаются
            float wild = 1f - now.loll;
            float A(float seed, float speed) => (Mathf.PerlinNoise(seed, clock * speed) - 0.5f) * 2f;
            float twitch = Mathf.Pow(Mathf.PerlinNoise(3.3f, clock * 1.3f), 6f) * Mathf.Sin(clock * 40f) * 16f * now.breath;
            neck.localRotation = Quaternion.Euler(-now.lean * 0.35f, faceYaw * 0.15f, 0f);
            skulls.localRotation = Quaternion.Euler(5f * A(1f, 0.5f) * wild + 10f * now.loll, 9f * A(2f, 0.4f) * wild, 0f);
            float big = wild * (1f - limp[1]) * (1f - Mathf.Abs(spit)), small = wild * (1f - limp[2]) * (1f - chorus), shake = Mathf.Sin(clock * 52f) * chorus;
            // Плевок: левая голова назад и вперёд. Хор: правая запрокинута и дрожит. Выбитая висит и качается
            headBig.localRotation = Quaternion.Euler(14f * A(5f, 0.7f) * big + 20f * now.loll - 34f * spit + 52f * limp[1], faceYaw * 0.4f * (1f - limp[1]) + 26f * A(6f, 0.6f) * big + 7f * swing * limp[1],
                twitch * (1f - limp[1]) + 16f * now.loll + 34f * limp[1]);
            headSmall.localRotation = Quaternion.Euler(16f * A(8f, 0.9f) * small + 18f * now.loll - 38f * chorus + 3f * shake + 50f * limp[2], faceYaw * 0.3f * (1f - limp[2]) - 28f * A(9f, 0.7f) * small - 7f * swing * limp[2],
                -twitch * 0.7f * (1f - limp[2]) - 14f * now.loll + 4f * shake - 34f * limp[2]);
        }

        // ---------- Руки и ноги ----------

        private void Walk(float delta)
        {
            Slip = 0f;
            Vector3 local = Quaternion.Inverse(transform.rotation) * velocity;
            float speed = local.magnitude;
            Vector3 way = speed > 0.05f ? local / speed : Vector3.zero;
            foreach (Limb limb in limbs)
            {
                Vector3 home = limb.home;
                if (limb.free > 0.5f)
                {
                    limb.swing = -1f;
                    Vector3 under = transform.TransformPoint(limb.freeAt);
                    under.y = transform.position.y + limb.height * transform.lossyScale.y;
                    limb.planted = under; // отпустит позу — встанет там, где рука сейчас
                    limb.turn = transform.rotation;
                    continue;
                }
                float lead = Mathf.Clamp01(speed / 0.5f) * limb.range * 0.5f;
                float time = Mathf.Clamp(0.42f * limb.range / Mathf.Max(0.1f, speed + Mathf.Abs(yawRate) * 0.012f), limb.hand ? 0.17f : 0.13f, limb.hand ? 0.42f : 0.34f);
                if (limb.Planted)
                {
                    limb.planted.y = transform.position.y + limb.height * transform.lossyScale.y; // после переноса пол мог оказаться на другой высоте
                    Vector3 off = transform.InverseTransformPoint(limb.planted) - home;
                    off.y = 0f;
                    float behind = -Vector3.Dot(off, way);
                    limb.still = speed < 0.15f && Mathf.Abs(yawRate) < 12f ? limb.still + delta : 0f;
                    bool late = behind > limb.range * 0.5f || off.magnitude > limb.range * 0.72f || limb.still > 0.5f && off.magnitude > 0.3f;
                    bool must = off.magnitude > limb.range * 1.05f; // пара ещё в воздухе, но дальше рука не тянется
                    if (late && (limb.pair.Planted || limb.pair.swing > 0.75f) || must)
                    {
                        limb.swing = 0f;
                        limb.from = limb.planted;
                        limb.swingTime = time;
                        limb.still = 0f;
                    }
                }
                if (!limb.Planted)
                {
                    limb.swing += delta / Mathf.Min(limb.swingTime, time * 1.3f);
                    Vector3 to = transform.TransformPoint(home + way * lead);
                    float part = Mathf.Clamp01(limb.swing);
                    limb.planted = Vector3.Lerp(limb.from, to, Mathf.SmoothStep(0f, 1f, part))
                                   + Vector3.up * (Mathf.Sin(part * Mathf.PI) * limb.lift * transform.lossyScale.y);
                    limb.turn = Quaternion.Slerp(limb.turn, transform.rotation, part);
                    if (limb.swing >= 1f)
                    {
                        limb.swing = -1f;
                        limb.planted = to;
                    }
                }
            }
        }

        private void Reach(Limb limb)
        {
            Quaternion body = limb.root.rotation;
            float size = transform.lossyScale.x, w = Mathf.SmoothStep(0f, 1f, limb.free);
            Vector3 goal = Vector3.Lerp(limb.planted, transform.TransformPoint(limb.freeAt), w);
            Vector3 start = limb.upper.position, to = goal - start;
            float upper = limb.upperLength * size, lower = limb.lowerLength * size, far = to.magnitude;
            float stretch = Mathf.Clamp(far / (0.985f * (upper + lower)), 1f, MaxStretch);
            for (int i = 0; i < limb.below.Length; i++)
            {
                limb.below[i].localPosition = limb.belowRest[i] * stretch;
            }
            upper *= stretch;
            lower *= stretch;
            float reachable = Mathf.Clamp(far, Mathf.Abs(upper - lower) * 1.02f, (upper + lower) * 0.999f);
            Vector3 way = to / Mathf.Max(0.001f, far);
            float along = (upper * upper - lower * lower + reachable * reachable) / (2f * reachable);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Vector3 pole = Vector3.ProjectOnPlane(transform.rotation * limb.pole, way).normalized;
            Vector3 elbow = start + way * along + pole * bend, end = start + way * reachable;

            limb.upper.rotation = Quaternion.FromToRotation(body * limb.upperWay, elbow - start) * body;
            limb.lower.rotation = Quaternion.FromToRotation(limb.upper.rotation * limb.lowerWay, end - elbow) * limb.upper.rotation;
            if (limb.hand)
            {
                // Ладонь ложится на пол пальцами вперёд, в воздухе свисает
                float flat = (1f - w) * (limb.Planted ? 1f : 1f - Mathf.Sin(Mathf.Clamp01(limb.swing) * Mathf.PI));
                limb.end.rotation = Quaternion.Slerp(limb.lower.rotation, limb.turn * Quaternion.Euler(-58f, 0f, 0f), 0.2f + 0.7f * flat);
            }
            else
            {
                limb.end.rotation = limb.turn;
            }
            if (limb.Planted && w <= 0f)
            {
                Slip = Mathf.Max(Slip, Vector3.Distance(limb.end.position, limb.planted));
            }
        }

        // ---------- Щупальца ----------

        private void Feelers(float delta)
        {
            float share = Share;
            float speed = 1f + Mathf.Clamp(velocity.magnitude, 0f, 3f) * 0.5f;
            foreach (Tentacle t in tentacles)
            {
                int count = t.bones.Length;
                t.phase += delta * 1.5f * speed;
                float grab = Mathf.Max(0f, Mathf.Sin(t.phase)) * now.breath;  // приподнял, вытянул, положил
                float still = Mathf.Max(now.loll, move == Move.Tuck ? 0.7f : 0f);
                t.bones[0].localScale = Vector3.one * Mathf.Lerp(1f, 1.85f, whip * Ease(0.1f, 0.8f, share));
                for (int k = 0; k < count; k++)
                {
                    float wave = Mathf.Sin(t.phase * 1.3f - k * 0.9f) * (1f - still);
                    float up = k == 0 ? -15f * grab : k == count - 1 ? -12f * grab : 7f * grab;
                    t.bones[k].localRotation = Quaternion.Euler(up, (6f + 4f * k) * wave * 0.75f, 0f);
                }
                if (whip > 0f || move == Move.Slide)
                {
                    Lash(t, share);
                }
                Stretch(t);
            }
            reach = Mathf.MoveTowards(reach, holding ? 1f : 0f, delta * (holding ? 7f : 3f));
        }

        /// <summary>Дотянуться до <see cref="holdAt"/>: звенья расходятся по дуге к цели. К герою летит одно щупальце, самое длинное, к колбе — все три.</summary>
        private void Stretch(Tentacle t)
        {
            int count = t.bones.Length;
            for (int k = 1; k < count; k++)
            {
                t.bones[k].localPosition = t.rest[k];
            }
            if (reach <= 0f || count < 6 && move != Move.Drink)
            {
                return;
            }
            t.bones[0].localScale = Vector3.one * Mathf.Lerp(t.bones[0].localScale.x, move == Move.Drink ? 1.35f + 0.12f * Mathf.Sin(clock * 9f + t.phase) : 1.7f, reach);
            float size = transform.lossyScale.x, part = Mathf.SmoothStep(0f, 1f, reach);
            Vector3 from = t.bones[0].position, to = holdAt + (count < 6 ? transform.right * (t.side * 0.25f) - Vector3.up * 0.5f : Vector3.zero);
            Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized);
            float slack = Mathf.Min(0.5f, Vector3.Distance(from, to) * 0.1f);
            for (int k = 0; k < count; k++)
            {
                stretched[k] = t.bones[k].position;
            }
            for (int k = 1; k < count; k++)
            {
                float along = k / (float)(count - 1), arc = Mathf.Sin(along * Mathf.PI);
                Vector3 line = Vector3.Lerp(from, to, along) + (Vector3.up * (slack * 0.8f) + side * (slack * 0.6f * Mathf.Sin(clock * 11f - k * 1.2f))) * arc;
                line.y = Mathf.Max(line.y, transform.position.y + 0.06f * size);
                stretched[k] = Vector3.Lerp(stretched[k], line, part);
            }
            for (int k = 0; k < count; k++)
            {
                if (k > 0)
                {
                    t.bones[k].position = stretched[k];
                }
                Vector3 way = k < count - 1 ? stretched[k + 1] - stretched[k] : stretched[k] - stretched[k - 1];
                Quaternion parent = t.bones[k].parent.rotation;
                t.bones[k].rotation = Quaternion.Slerp(t.bones[k].rotation, Quaternion.FromToRotation(parent * t.ways[k], way) * parent, part);
            }
        }

        /// <summary>Хлыст: щупальца отведены вбок и вверх, потом все три летят дугой перед мордой, кончики отстают.</summary>
        private void Lash(Tentacle t, float share)
        {
            Quaternion root = transform.rotation;
            int count = t.bones.Length;
            for (int k = 0; k < count; k++)
            {
                float lag = 0.05f * k + 0.03f * (1f - t.side * side);
                float yaw, pitch, w;
                if (move == Move.Slide)
                {
                    yaw = t.side * 16f + 7f * Mathf.Sin(clock * 22f + k);
                    pitch = -8f + 5f * Mathf.Sin(clock * 19f + k * 1.3f);
                    w = 0.9f;
                }
                else
                {
                    float hit = Mathf.InverseLerp(0.84f, 1.2f, share - lag);
                    yaw = side * Mathf.Lerp(66f + 5f * k, -84f, hit) + t.side * 13f;
                    pitch = Mathf.Lerp(-58f + 11f * k + 5f * Mathf.Sin(clock * 9f + k), k == 0 ? 5f : 1f, Mathf.SmoothStep(0f, 1f, hit * 2.2f));
                    w = whip;
                }
                Vector3 want = root * (Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
                Quaternion parent = t.bones[k].parent.rotation;
                Quaternion straight = Quaternion.FromToRotation(parent * t.ways[k], want) * parent;
                t.bones[k].rotation = Quaternion.Slerp(t.bones[k].rotation, straight, w);
            }
        }
    }
}
