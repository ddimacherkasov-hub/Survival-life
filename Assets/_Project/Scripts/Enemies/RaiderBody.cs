using SurvivalLife.Combat;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Тело рейдера — только вид: урон, здоровье и частоту атак не меняет. Ноги (слой 0): стоит, идёт, бежит, бежит раненый,
    /// сидит за укрытием на колене. Верх тела (слой 1): оружие к плечу, выстрел (дробовик передёргивает, винтовка — затвором),
    /// перезарядка, граната левой рукой. Пока целится, ствол всегда смотрит на цель. Отсюда бой берёт дуло и гранату в руке.
    /// Аниматоры AC_Raider* собирает CreatureModels. Нет модели — ничего нет, рейдер работает на кубиках.
    /// </summary>
    public class RaiderBody : MonoBehaviour
    {
        private enum Hand { Free, Aim, Shot, Reload, Throw }

        private static readonly int HandRateId = Animator.StringToHash("HandRate");
        private static readonly int HitId = Animator.StringToHash("Hit");
        private static readonly int BodyRateId = Animator.StringToHash("BodyRate");

        private const int BodyLayer = 0;
        private const int HandLayer = 1;
        private const int HitLayer = 2;
        private const float LayerFade = 0.12f;
        private const float BodyFade = 0.18f;
        private const float DuckDelay = 0.12f;     // присел не сразу, как остановился
        private const float StepSpeed = 0.35f;     // медленнее — стоит
        private const float ThrowPeak = 1f;        // граната вылетает на 1-й секунде клипа
        private const float ThrowTime = 0.45f;     // за сколько замахивается
        private const float ThrowEnd = 1.45f;
        private const float GrenadeInHand = 0.4f;
        private const float KickTime = 0.3f;       // отдача: раньше перезарядку не начинать
        private const float FlashScale = 1.1f;

        private RaiderData data;
        private CharacterVisual visual;
        private Animator animator;
        private Transform spine;
        private Transform gun;
        private Transform muzzle;
        private Renderer grenade;
        private EffectBurst flash;
        private EffectBurst shell;
        private float shotLength = 0.33f;
        private float reloadLength = 2f;

        private string bodyState = "Idle";
        private float stillTime;
        private float speed;
        private Vector3 lastPosition;

        private Hand hand;
        private float handTime;     // секунды клипа
        private float handRate = 1f;
        private float handWeight;
        private float aimWeight;
        private float reloadEnd = -1f;
        private bool wantsThrow;
        private bool released;
        private bool flashNow;
        private bool dead;

        private Transform target;
        private bool fighting;
        private bool aiming;
        private bool hiding;
        private bool hurt;

        /// <summary>Стоит на палубе: ход катера за шаги не считает.</summary>
        public bool Riding { get; set; }

        /// <summary>Дуло модели: отсюда видно вспышку, пулю и линию прицела.</summary>
        public Vector3 Muzzle => muzzle.position;

        public static RaiderBody Attach(CharacterVisual visual, RaiderData data)
        {
            if (visual == null || visual.Animator == null || visual.Model == null || visual.Animator.layerCount <= HitLayer)
            {
                return null;
            }
            Transform spineBone = null, gunBone = null, muzzleBone = null, grenadeBone = null;
            foreach (Transform t in visual.Model.GetComponentsInChildren<Transform>())
            {
                if (t.TryGetComponent(out Renderer _)) continue; // меши зовутся так же, как их кости
                switch (t.name)
                {
                    case "Spine": spineBone = t; break;
                    case "Gun": gunBone = t; break;
                    case "Muzzle": muzzleBone = t; break;
                    case "Grenade": grenadeBone = t; break;
                }
            }
            if (spineBone == null || gunBone == null || muzzleBone == null || grenadeBone == null)
            {
                return null; // обычная модель без оружия на костях
            }
            var body = visual.gameObject.AddComponent<RaiderBody>();
            body.data = data;
            body.visual = visual;
            body.animator = visual.Animator;
            body.spine = spineBone;
            body.gun = gunBone;
            body.muzzle = muzzleBone;
            // Оружие и руки выходят за рамку позы покоя: без запаса пропадали бы у края экрана
            SkinnedMeshRenderer[] meshes = visual.Model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds frame = default;
            foreach (SkinnedMeshRenderer r in meshes)
            {
                if (r.name == "Grenade") body.grenade = r;
                if (r.localBounds.size.y > frame.size.y) frame = r.localBounds;
            }
            frame.Expand(frame.size.y * 0.9f);
            foreach (SkinnedMeshRenderer r in meshes)
            {
                r.localBounds = frame;
            }
            foreach (AnimationClip clip in body.animator.runtimeAnimatorController.animationClips)
            {
                if (clip.name.EndsWith("_Shot")) body.shotLength = clip.length;
                if (clip.name.EndsWith("_Reload")) body.reloadLength = clip.length;
            }
            Show(body.grenade, false);
            body.animator.SetLayerWeight(HandLayer, 0f);
            body.lastPosition = visual.transform.position;
            return body;
        }

        private static EffectBurst Effect(GameObject prefab)
        {
            if (prefab == null)
            {
                return null;
            }
            GameObject instance = Instantiate(prefab);
            instance.name = prefab.name + "_Raider";
            return instance.GetComponent<EffectBurst>();
        }

        private static void Show(Renderer r, bool on)
        {
            if (r != null && r.enabled != on)
            {
                r.enabled = on;
            }
        }

        private void OnDestroy()
        {
            if (flash != null) Destroy(flash.gameObject);
            if (shell != null) Destroy(shell.gameObject);
        }

        // ---------- Команды боя ----------

        /// <summary>Каждый кадр: что рейдер делает. aims — держит цель на мушке, hides — прячется, wounded — отступает раненым.</summary>
        public void Set(bool inFight, bool aims, bool hides, bool wounded, Transform at)
        {
            fighting = inFight;
            aiming = aims;
            hiding = hides;
            hurt = wounded;
            target = at;
        }

        public void Shoot()
        {
            flashNow = true;
            Go(Hand.Shot, 1f, 0.03f);
        }

        /// <summary>Попали и сдвинули с места (налёт на базу, там нет Health): вздрагивает, а сдвиг за шаг не считает.</summary>
        public void Flinch()
        {
            lastPosition = transform.position;
            animator.SetTrigger(HitId);
        }

        /// <summary>Перезарядка закончится ровно через <paramref name="seconds"/>, как в бою.</summary>
        public void Reload(float seconds) => reloadEnd = Time.time + seconds;

        /// <summary>Начать бросок. Граната вылетает, когда <see cref="TakeGrenade"/> вернёт true.</summary>
        public void Throw()
        {
            wantsThrow = true;
            released = false;
        }

        /// <summary>true один раз — когда рука разжалась.</summary>
        public bool TakeGrenade()
        {
            if (hand != Hand.Throw || released || handTime < ThrowPeak)
            {
                return false;
            }
            released = true;
            handRate = 1.5f;
            animator.SetFloat(HandRateId, handRate);
            Show(grenade, false);
            return true;
        }

        /// <summary>Надеть на летящий снаряд вид гранаты вместо шарика.</summary>
        public void Dress(GameObject thrown) => ThrownLook.Dress(thrown, grenade);

        /// <summary>Падает: от выстрела спереди чаще навзничь, со спины — лицом вниз. Оружие вылетает из рук.</summary>
        public void Die(Vector3 from)
        {
            dead = true;
            Show(grenade, false);
            bool front = Vector3.Dot(transform.forward, Flat(from - transform.position)) >= 0f;
            animator.SetLayerWeight(HandLayer, 0f);
            animator.SetLayerWeight(HitLayer, 0f);
            animator.CrossFadeInFixedTime(front == Random.value < 0.75f ? "DeathBack" : "DeathFront", 0.08f, BodyLayer, 0f);
        }

        // ---------- Руки и ноги ----------

        private void Go(Hand next, float rate, float fade, float from = 0f)
        {
            hand = next;
            handTime = from;
            handRate = rate;
            animator.SetFloat(HandRateId, rate);
            if (handWeight <= 0.01f)
            {
                animator.PlayInFixedTime(next.ToString(), HandLayer, from); // слой молчал — переливать не из чего
            }
            else
            {
                animator.CrossFadeInFixedTime(next.ToString(), fade, HandLayer, from);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dead || dt <= 0f)
            {
                return;
            }
            Vector3 step = Flat(transform.position - lastPosition);
            lastPosition = transform.position;
            float now = Riding ? 0f : step.magnitude / dt;
            speed = now > 20f ? 0f : Mathf.Lerp(speed, now, 1f - Mathf.Exp(-14f * dt)); // рывок на 20 м/с — телепорт
            UpdateLegs(dt);
            UpdateHands(dt);
        }

        private void UpdateLegs(float dt)
        {
            stillTime = speed < StepSpeed ? stillTime + dt : 0f;
            string want;
            float clipSpeed = 0f;
            if (stillTime > 0f)
            {
                want = !fighting ? "Idle" : hiding ? (stillTime > DuckDelay ? "Cover" : bodyState) : "Aim";
            }
            else if (!fighting && speed < data.walkSpeed * 1.25f)
            {
                want = "Walk";
                clipSpeed = data.walkSpeed;
            }
            else
            {
                want = hurt && hand == Hand.Free ? "HurtRun" : "Run";
                clipSpeed = data.runSpeed;
            }
            if (clipSpeed > 0f)
            {
                animator.SetFloat(BodyRateId, Mathf.Clamp(speed / Mathf.Max(0.1f, clipSpeed), 0.35f, 1.4f));
            }
            if (want != bodyState)
            {
                bodyState = want;
                animator.CrossFadeInFixedTime(want, want == "Cover" ? 0.25f : BodyFade, BodyLayer);
            }
        }

        private void UpdateHands(float dt)
        {
            handTime += dt * handRate;
            bool reloading = Time.time < reloadEnd;
            bool kicking = hand == Hand.Shot && handTime < KickTime;
            if (hand == Hand.Throw)
            {
                if (handTime >= ThrowEnd) hand = Hand.Free;
            }
            else if (wantsThrow && !kicking)
            {
                wantsThrow = false;
                Go(Hand.Throw, ThrowPeak / ThrowTime, 0.08f);
            }
            else if (hand == Hand.Reload)
            {
                if (!reloading) hand = Hand.Free;
            }
            else if (reloading && !kicking)
            {
                float left = Mathf.Max(0.1f, reloadEnd - Time.time);
                // Бросок прервал перезарядку — продолжает с того же места, а не заново
                float from = Mathf.Clamp01(1f - left / Mathf.Max(0.1f, data.reloadTime - KickTime)) * reloadLength * 0.8f;
                Go(Hand.Reload, (reloadLength - from) / left, 0.1f, from);
            }
            else if (hand == Hand.Shot && handTime >= shotLength)
            {
                hand = Hand.Free;
            }
            if (hand == Hand.Free && aiming)
            {
                Go(Hand.Aim, 1f, 0.12f);
            }
            else if (hand == Hand.Aim && !aiming)
            {
                hand = Hand.Free;
            }
            Show(grenade, hand == Hand.Throw && !released && handTime > GrenadeInHand);
            handWeight = Mathf.MoveTowards(handWeight, hand == Hand.Free ? 0f : 1f, dt / LayerFade);
            animator.SetLayerWeight(HandLayer, handWeight);
        }

        // ---------- Прицел и вспышка: после аниматора ----------

        private void LateUpdate()
        {
            if (dead)
            {
                return;
            }
            bool onTarget = target != null && (hand == Hand.Aim || (hand == Hand.Shot && (aiming || handTime < KickTime)));
            aimWeight = Mathf.MoveTowards(aimWeight, onTarget ? 1f : 0f, Time.deltaTime / 0.15f);
            if (aimWeight > 0f)
            {
                // Таз у бега и стойки повёрнут по-разному — доворачиваем верх тела стволом на цель. Ствол идёт не через
                // позвоночник, а сбоку от него, поэтому вплотную к цели добавляется поправка на этот сдвиг
                Vector3 barrel = Flat(muzzle.position - gun.position).normalized;
                Vector3 to = target != null ? Flat(target.position - spine.position) : transform.forward;
                float side = Vector3.Cross(barrel, Flat(gun.position - spine.position)).y;
                float shift = target != null ? Mathf.Asin(Mathf.Clamp(side / Mathf.Max(0.5f, to.magnitude), -0.6f, 0.6f)) * Mathf.Rad2Deg : 0f;
                float turn = Mathf.Clamp(Vector3.SignedAngle(barrel, to, Vector3.up) - shift, -95f, 95f);
                spine.rotation = Quaternion.AngleAxis(turn * aimWeight, Vector3.up) * spine.rotation;
            }
            if (flashNow)
            {
                flashNow = false;
                Flash();
            }
        }

        private void Flash()
        {
            if (flash == null) flash = Effect(data.muzzleFlash);
            if (shell == null) shell = Effect(data.shellEject);
            Vector3 along = Flat(muzzle.position - gun.position).normalized;
            if (along == Vector3.zero)
            {
                return;
            }
            if (flash != null)
            {
                flash.Fire(muzzle.position, Quaternion.LookRotation(along), FlashScale);
            }
            if (shell != null)
            {
                Vector3 port = Vector3.Lerp(gun.position, muzzle.position, 0.2f);
                port.y = muzzle.position.y;
                shell.Fire(port, Quaternion.LookRotation(transform.right + Vector3.up * 0.7f - along * 0.2f), FlashScale);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
