using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Длинные цепи на руках Седьмого. Обычно волочатся за ним по полу (простая верёвка из точек), на раскрутке вытягиваются
    /// по кругу, а левая ещё летит в героя и подтягивает его. Только вид: урон считает <see cref="BossSeven"/>.
    /// Отрезок цепи — Military/SevenChain (полметра вперёд), на конце кольцо с куском стены — Military/SevenRing.
    /// </summary>
    public class SevenChains : MonoBehaviour
    {
        private const float SegmentLength = 0.5f;
        private const float FlyPart = 0.3f;
        private const float FloorY = 0.07f;
        private const float HeroRadius = 0.45f;
        private const float MinSpan = 1.75f; // два отрезка подряд: чем больше, тем плавнее изгиб
        private const float FaceUp = 18f;    // выше голову не запрокидывает: иначе спереди её не видно

        /// <summary>Куда смотрит решётка маски в осях кости головы (кости модели из Meshy повёрнуты по-своему).</summary>
        private static Vector3 Face => new Vector3(0f, 0.94f, -0.33f);

        private sealed class Chain
        {
            public Transform Hand;
            public Transform[] Links;
            public Transform Ring;
            public Vector3[] Now, Was;
        }

        private Chain left, right;
        private float step;      // длина отрезка в мире
        private int dragged;     // сколько отрезков волочится
        private float spin;      // 0 — волочатся, 1 — вытянуты по кругу
        private bool spinning;
        private float reach;     // докуда достают на раскрутке, от середины тела
        private float throwStart = -10f, throwTime;
        private Vector3 throwEnd;
        private Transform caught;
        private Transform neck, head, hero;
        private float weightLength = 0.8f, weightRadius = 0.4f; // кусок бетона на конце, метры
        private Material linkMaterial;
        private Health health;

        public static SevenChains Attach(GameObject boss, Animator animator, GameObject link, GameObject ring, float bodyScale, float spinReach, float throwReach)
        {
            if (animator == null || !animator.isHuman || link == null || ring == null)
            {
                return null;
            }
            var chains = boss.AddComponent<SevenChains>();
            float thick = bodyScale * 0.72f;
            chains.step = SegmentLength * thick;
            chains.reach = spinReach;
            chains.dragged = Mathf.RoundToInt(3.4f / chains.step);
            chains.left = chains.Make(animator.GetBoneTransform(HumanBodyBones.LeftHand), link, ring, thick, throwReach);
            chains.right = chains.Make(animator.GetBoneTransform(HumanBodyBones.RightHand), link, ring, thick, spinReach);
            chains.health = boss.GetComponent<Health>();
            chains.head = animator.GetBoneTransform(HumanBodyBones.Head);
            chains.neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            return chains;
        }

        /// <summary>В рёве и под током клип закидывает голову за спину, и спереди он казался безголовым.</summary>
        private void KeepHead()
        {
            if (head == null || health == null || !health.IsAlive)
            {
                return;
            }
            Vector3 look = head.rotation * Face;
            float up = Mathf.Atan2(look.y, Vector3.Dot(look, transform.forward)) * Mathf.Rad2Deg;
            if (up <= FaceUp)
            {
                return;
            }
            Transform first = neck != null ? neck : head;
            first.rotation = Quaternion.AngleAxis((up - FaceUp) * 0.6f, transform.right) * first.rotation;
            head.rotation = Quaternion.AngleAxis((up - FaceUp) * 0.4f, transform.right) * head.rotation;
        }

        private Chain Make(Transform hand, GameObject link, GameObject ring, float thick, float longest)
        {
            int count = Mathf.CeilToInt(longest / step) + 1;
            var chain = new Chain { Hand = hand, Links = new Transform[count], Now = new Vector3[count + 1], Was = new Vector3[count + 1] };
            for (int i = 0; i < count; i++)
            {
                chain.Links[i] = Part(link, thick);
                chain.Links[i].gameObject.SetActive(false);
            }
            chain.Ring = Part(ring, thick);
            foreach (Renderer r in chain.Ring.GetComponentsInChildren<Renderer>())
            {
                Vector3 top = chain.Ring.InverseTransformPoint(r.bounds.max) * thick;
                weightLength = Mathf.Max(0.2f, top.z);
                weightRadius = r.bounds.extents.x;
                break;
            }
            for (int i = 0; i <= count; i++)
            {
                chain.Now[i] = chain.Was[i] = new Vector3(hand.position.x, FloorY, hand.position.z) - transform.forward * (step * i);
            }
            return chain;
        }

        /// <summary>
        /// Звенья лежат на полу вплотную к герою: синий силуэт «герой за препятствием» красил бы ему ботинки. Поэтому у звеньев
        /// свой материал, поверх которого силуэт не рисуется.
        /// </summary>
        private Material Plain(Material source)
        {
            if (linkMaterial == null && source != null && source.HasProperty("_HeroMask"))
            {
                linkMaterial = new Material(source) { name = "SevenChain" };
                linkMaterial.SetFloat("_HeroMask", 1f);
            }
            return linkMaterial != null ? linkMaterial : source;
        }

        private Transform Part(GameObject prefab, float thick)
        {
            Transform part = Instantiate(prefab).transform;
            part.name = "SevenChainPart";
            part.localScale = Vector3.one * thick;
            foreach (Collider c in part.GetComponentsInChildren<Collider>())
            {
                Destroy(c);
            }
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = Plain(r.sharedMaterial);
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            return part;
        }

        public void Spin(bool on) => spinning = on;

        /// <summary>Левая цепь летит в точку. target — кого поймала (null — промах, возвращается одна).</summary>
        public void Throw(Vector3 to, float seconds, Transform target)
        {
            throwEnd = to;
            throwTime = seconds;
            caught = target;
            throwStart = Time.time;
        }

        /// <summary>Точка на цепи: по ней бьют молнии. share — 0 у руки, 1 у кольца.</summary>
        public Vector3 PointOn(bool rightHand, float share)
        {
            Chain chain = rightHand ? right : left;
            return chain.Now[Mathf.Clamp(Mathf.RoundToInt(share * dragged), 0, dragged)];
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0f)
            {
                return;
            }
            KeepHead();
            spin = Mathf.MoveTowards(spin, spinning ? 1f : 0f, dt * (spinning ? 5f : 2.5f));
            bool thrown = Time.time - throwStart < throwTime;
            Tick(left, dt, thrown); // в клипе броска замах левой
            Tick(right, dt, false);
        }

        private void Tick(Chain chain, float dt, bool thrown)
        {
            Vector3 hand = chain.Hand.position;
            if (thrown)
            {
                Fly(chain, hand);
                return;
            }
            Fall(chain, hand, dt);
            int count = dragged;
            if (spin > 0f)
            {
                // По кругу: чем дальше от руки, тем сильнее отстаёт. Длины хватает ровно до края красного круга
                Vector3 centre = transform.position;
                Vector3 way = hand - centre;
                way.y = 0f;
                float near = way.magnitude, turn = Mathf.Atan2(way.x, way.z);
                float outer = Mathf.Lerp(near + dragged * step, reach - 0.5f, spin);
                count = Mathf.Clamp(Mathf.CeilToInt((outer - near) / step), dragged, chain.Links.Length);
                for (int i = 1; i <= count; i++)
                {
                    float share = i / (float)count;
                    float angle = turn - 0.55f * share * share;
                    float r = Mathf.Lerp(near, outer, share);
                    var at = new Vector3(centre.x + Mathf.Sin(angle) * r, Mathf.Lerp(hand.y, 0.9f, share) + Mathf.Sin(share * 9f + Time.time * 21f) * 0.12f, centre.z + Mathf.Cos(angle) * r);
                    Vector3 from = i <= dragged ? chain.Now[i] : at;
                    chain.Now[i] = Vector3.Lerp(from, at, spin);
                    chain.Was[i] = chain.Now[i];
                }
            }
            Show(chain, count);
        }

        /// <summary>Верёвка: падает, трётся об пол, тянется за рукой.</summary>
        private void Fall(Chain chain, Vector3 hand, float dt)
        {
            Vector3[] now = chain.Now, was = chain.Was;
            if ((now[0] - hand).sqrMagnitude > 25f) // перенесли (карта, проверка) — не хлестать через весь зал
            {
                for (int i = 0; i < now.Length; i++)
                {
                    now[i] = was[i] = new Vector3(hand.x, FloorY, hand.z) - transform.forward * (step * i);
                }
            }
            // Мелкими шагами: на слабом телефоне цепь падает так же, как на компьютере
            int parts = Mathf.CeilToInt(dt / 0.017f);
            Vector3 from = now[0];
            for (int part = 1; part <= parts; part++)
            {
                Settle(chain, Vector3.Lerp(from, hand, part / (float)parts), dt / parts);
            }
        }

        private void Settle(Chain chain, Vector3 hand, float dt)
        {
            Vector3[] now = chain.Now, was = chain.Was;
            float keep = Mathf.Pow(0.93f, dt * 60f), rub = Mathf.Pow(0.72f, dt * 60f);
            for (int i = 1; i <= dragged; i++)
            {
                Vector3 speed = (now[i] - was[i]) * keep;
                if (now[i].y <= FloorY + 0.02f)
                {
                    speed.x *= rub;
                    speed.z *= rub;
                }
                was[i] = now[i];
                now[i] += speed + Vector3.down * (18f * dt * dt);
            }
            now[0] = hand;
            for (int pass = 0; pass < 4; pass++)
            {
                for (int i = 1; i <= dragged; i++)
                {
                    Vector3 d = now[i] - now[i - 1];
                    float length = Mathf.Max(0.001f, d.magnitude);
                    Vector3 fix = d * ((length - step) / length);
                    if (i == 1)
                    {
                        now[i] -= fix;
                    }
                    else
                    {
                        now[i - 1] += fix * 0.4f; // голова тянет хвост сильнее, чем хвост голову
                        now[i] -= fix * 0.6f;
                    }
                    now[i].y = Mathf.Max(now[i].y, FloorY);
                }
                for (int i = 2; i <= dragged; i++) // железо не складывается пополам
                {
                    Vector3 d = now[i] - now[i - 2];
                    float length = d.magnitude, least = step * MinSpan;
                    if (length < least)
                    {
                        Vector3 way = length > step * 0.2f ? d / length : (now[i - 1] - now[i - 2]).normalized;
                        now[i] += way * ((least - length) * 0.6f);
                    }
                }
            }
            StepAside(now);
            Hang(now);
        }

        /// <summary>Бетон на конце цепи не проезжает сквозь героя: упирается и съезжает вбок.</summary>
        private void StepAside(Vector3[] now)
        {
            if (hero == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null)
                {
                    return;
                }
                hero = player.transform;
            }
            Vector3 along = now[dragged] - now[dragged - 1];
            along.y = 0f;
            Vector3 away = now[dragged] + along.normalized * (weightLength * 0.6f) - hero.position;
            away.y = 0f;
            float gap = away.magnitude, least = weightRadius + HeroRadius;
            if (gap < least)
            {
                Vector3 side = gap > 0.05f ? away / gap : Vector3.Cross(Vector3.up, along).normalized;
                now[dragged] += side * (least - gap);
                now[dragged - 1] += side * ((least - gap) * 0.5f);
            }
        }

        /// <summary>
        /// Цепь тяжёлая: от кандала сразу идёт вниз и у пола плавно ложится, каждый отрезок ниже прошлого.
        /// Вбок смотрит туда, где лежит её продолжение, поэтому не ломается углом и не мечется.
        /// </summary>
        private void Hang(Vector3[] now)
        {
            float turn = transform.eulerAngles.y + 180f;
            for (int i = 1; i <= dragged; i++)
            {
                float above = now[i - 1].y - FloorY;
                Vector3 d = now[i] - now[i - 1], far = now[Mathf.Min(dragged, above > 0.25f ? i + 2 : i)] - now[i - 1];
                if (new Vector2(far.x, far.z).sqrMagnitude > step * step * 0.04f)
                {
                    turn = Mathf.Atan2(far.x, far.z) * Mathf.Rad2Deg;
                }
                float drop = Mathf.Max(-d.y, Mathf.Min(step * 0.88f, above * 0.45f));
                drop = Mathf.Clamp(drop, 0f, Mathf.Min(step * 0.995f, above));
                now[i] = now[i - 1] + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * Mathf.Sqrt(step * step - drop * drop) + Vector3.down * drop;
            }
        }

        private void Fly(Chain chain, Vector3 hand)
        {
            float t = (Time.time - throwStart) / throwTime;
            Vector3 tip;
            if (t < FlyPart)
            {
                tip = Vector3.Lerp(hand, throwEnd, t / FlyPart);
            }
            else if (caught != null)
            {
                tip = caught.position + Vector3.up * 0.2f; // герой летит к нему — кольцо держит
            }
            else
            {
                float back = (t - FlyPart) / (1f - FlyPart);
                tip = Vector3.Lerp(throwEnd, hand - transform.forward, back * back);
            }
            float length = Vector3.Distance(hand, tip);
            int count = Mathf.Clamp(Mathf.RoundToInt(length / step), 1, chain.Links.Length);
            for (int i = 0; i < chain.Now.Length; i++)
            {
                float share = Mathf.Min(1f, i / (float)count);
                chain.Now[i] = Vector3.Lerp(hand, tip, share) + Vector3.down * (Mathf.Sin(share * Mathf.PI) * length * 0.03f * (t > FlyPart ? 2f : 1f));
                chain.Was[i] = chain.Now[i];
            }
            Show(chain, count);
        }

        private void Show(Chain chain, int count)
        {
            for (int i = 0; i < chain.Links.Length; i++)
            {
                bool used = i < count;
                Transform link = chain.Links[i];
                if (link.gameObject.activeSelf != used)
                {
                    link.gameObject.SetActive(used);
                }
                if (!used)
                {
                    continue;
                }
                Vector3 d = chain.Now[i + 1] - chain.Now[i];
                float length = Mathf.Max(0.01f, d.magnitude);
                link.SetPositionAndRotation(chain.Now[i], Quaternion.LookRotation(d / length, i % 2 == 0 ? Vector3.up : Vector3.up + transform.right * 0.3f));
                Vector3 size = link.localScale;
                size.z = length / SegmentLength;
                link.localScale = size;
            }
            Vector3 along = chain.Now[count] - chain.Now[count - 1];
            along = along.sqrMagnitude > 0.0001f ? along.normalized : transform.forward;
            // Висит — смотрит вниз, коснулся пола — ложится, а не уходит в бетон
            float low = -Mathf.Clamp01((chain.Now[count].y - FloorY) / weightLength);
            if (along.y < low)
            {
                var flat = new Vector3(along.x, 0f, along.z);
                flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : -transform.forward;
                along = flat * Mathf.Sqrt(1f - low * low) + Vector3.up * low;
            }
            chain.Ring.SetPositionAndRotation(chain.Now[count], Quaternion.LookRotation(along));
        }

        private void OnDestroy()
        {
            if (linkMaterial != null)
            {
                Destroy(linkMaterial);
            }
            foreach (Chain chain in new[] { left, right })
            {
                if (chain == null)
                {
                    continue;
                }
                foreach (Transform link in chain.Links)
                {
                    if (link != null)
                    {
                        Destroy(link.gameObject);
                    }
                }
                if (chain.Ring != null)
                {
                    Destroy(chain.Ring.gameObject);
                }
            }
        }
    }
}
