using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Капитан парома, напарник Паромщика: второй в той же схватке (<see cref="BossBase.Partner"/>). До выхода выключен,
    /// зовёт его <see cref="FerryPier.CallCaptain"/>. Не ныряет: тяжело идёт по настилу.
    /// - Кулак: большая левая рука сверху, круг перед собой, отбрасывает. Остался один — кулак ещё и ломает доски.
    /// - Спасательный круг: попал — герой еле идёт, пока не постоит две секунды (<see cref="FerryRing"/>).
    /// - Броня толстая. Подошёл к пролому (<see cref="FerryHole"/>) — доски под ним не держат: застревает по пояс,
    ///   броня не считается, урон в полтора раза.
    /// </summary>
    public class BossCaptain : BossBase, IArcSensitive
    {
        private enum CaptainAction
        {
            None,
            Rising,       // лезет из-под досок
            SmashWindup,
            RingWindup,
            RoarWindup,
            Falling,      // доски не выдержали
            Stuck,        // застрял в проломе
            Climb,
        }

        [Header("Выход")]
        [SerializeField] private float burstRadius = 3.2f;
        [SerializeField] private float burstDamage = 30f;

        [Header("Кулак")]
        [SerializeField] private float smashRange = 5.2f;
        [SerializeField] private float smashReach = 2.9f;
        [SerializeField] private float smashRadius = 3.5f;
        [SerializeField] private float smashWindup = 1.2f;
        [SerializeField] private float smashDamage = 38f;
        [SerializeField] private float smashPush = 15f;
        [SerializeField] private float smashCooldown = 2.8f;

        [Header("Спасательный круг")]
        [SerializeField] private float ringCooldown = 11f;
        [SerializeField] private float ringMinRange = 5.5f;
        [SerializeField] private float ringMaxRange = 18f;
        [SerializeField] private float ringWindup = 1f;
        [SerializeField] private float ringFlight = 0.9f;
        [SerializeField] private float ringRadius = 1.7f;
        [SerializeField] private float ringDamage = 6f;
        [SerializeField] private float ringSeconds = 2f;
        [SerializeField] private GameObject ringModel;

        [Header("Пролом")]
        [Tooltip("Насколько близко к краю пролома доски под ним ещё держат, м")]
        [SerializeField] private float edgeGives = 1.3f;
        [SerializeField] private float stuckSeconds = 7f;
        [Tooltip("Во сколько раз больнее, пока застрял")]
        [SerializeField] private float stuckMultiplier = 1.5f;
        [SerializeField] private float arcMultiplier = 1.3f;
        [Tooltip("Выбрался: столько секунд держится от проломов подальше")]
        [SerializeField] private float trapPause = 9f;
        [SerializeField] private float holeRest = 25f;

        [SerializeField] private float roarWindup = 1.3f;
        [SerializeField] private ParticleSystem splash;

        private const float StuckDepth = 1.9f, HiddenDepth = 4.8f;

        private CaptainAction current = CaptainAction.Rising;
        private float actionStart, actionEnd, nextSmash, nextRing, nextTrap, arcUntil;
        private Vector3 aimPoint, direction, from, to;
        private bool roarDue, burst;
        private FerryPier pier;

        public override bool IsStunned => current == CaptainAction.Stuck;
        /// <summary>Для проверок: что делает сейчас.</summary>
        public string Doing => current.ToString();

        protected override void Start()
        {
            base.Start();
            pier = FindAnyObjectByType<FerryPier>();
            if (splash != null)
            {
                splash.transform.SetParent(null, true); // остаётся на досках, когда он проваливается
            }
            agent.baseOffset = BodyScale - HiddenDepth;
            Begin(CaptainAction.Rising, 0.75f);
            nextRing = Time.time + 5f;
        }

        private void OnDestroy()
        {
            if (splash != null)
            {
                Destroy(splash.gameObject);
            }
        }

        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            float more = (IsStunned ? stuckMultiplier : 1f) * (Time.time < arcUntil ? arcMultiplier : 1f);
            return base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind) * more;
        }

        public void OnArc(bool full) => arcUntil = Mathf.Max(arcUntil, Time.time + (full ? 3f : 1.3f));

        protected override Vector3 LootPlace(Vector3 at) => FerryPier.Dry(at);

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true;
        }

        protected override void OnPartnerDied() => RaidNotice.Show(Loc.Get("ui.raid.captain_alone"), 5f);

        protected override void OnBossDied() => Visual?.SetFlag("Stunned", false);

        // ---------- Ход боя ----------

        protected override void TickAwake()
        {
            if (!burst && target != null)
            {
                burst = true;
                transform.rotation = Quaternion.LookRotation(Flat(target.transform.position - transform.position));
                if (Hurt(transform.position, burstRadius, Damage(burstDamage)))
                {
                    Push(Flat(target.transform.position - transform.position) * 12f);
                }
                Splash(transform.position);
            }
            if (current != CaptainAction.None)
            {
                TickAction();
                return;
            }
            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 hero = target.transform.position;
            float distance = FlatDistance(hero);
            FaceTowards(hero);
            FerryHole hole = Time.time >= nextTrap && pier != null ? pier.WeakPlanks(transform.position, edgeGives) : null;
            if (hole != null)
            {
                StartFall(hole);
            }
            else if (roarDue)
            {
                roarDue = false;
                Begin(CaptainAction.RoarWindup, roarWindup);
                Visual?.Action("Roar", roarWindup);
                NoiseEvents.Emit(transform.position, 30f);
            }
            else if (distance <= smashRange && Time.time >= nextSmash && MyTurn())
            {
                StartSmash();
            }
            else if (distance >= ringMinRange && distance <= ringMaxRange && Time.time >= nextRing && target.GetComponent<FerryRing>() == null && MyTurn())
            {
                Begin(CaptainAction.RingWindup, ringWindup);
                Visual?.Action("Throw", ringWindup);
            }
            else if (distance > smashRange * 0.7f)
            {
                MoveTo(hero);
            }
            else
            {
                StopMoving();
            }
        }

        private bool MyTurn() => pier == null || pier.TakeTurn();

        private void Begin(CaptainAction action, float seconds)
        {
            current = action;
            actionStart = Time.time;
            actionEnd = Time.time + seconds;
        }

        private float Share => Mathf.Clamp01((Time.time - actionStart) / Mathf.Max(0.01f, actionEnd - actionStart));

        private void TickAction()
        {
            bool over = Time.time >= actionEnd;
            switch (current)
            {
                case CaptainAction.Rising:
                    agent.baseOffset = BodyScale - HiddenDepth * (1f - Mathf.SmoothStep(0f, 1f, Share * 1.4f));
                    if (over)
                    {
                        agent.baseOffset = BodyScale;
                        current = CaptainAction.None;
                        nextSmash = Time.time + 0.8f;
                        nextTrap = Time.time + 4f; // сам только что вылез: не проваливаться сразу обратно
                    }
                    break;
                case CaptainAction.SmashWindup:
                    StopMoving();
                    FaceTowards(transform.position + direction, 420f);
                    if (over)
                    {
                        DoSmash();
                    }
                    break;
                case CaptainAction.RingWindup:
                    StopMoving();
                    if (target != null)
                    {
                        FaceTowards(target.transform.position, 420f);
                    }
                    if (over)
                    {
                        DoRing();
                    }
                    break;
                case CaptainAction.RoarWindup:
                    StopMoving();
                    if (over)
                    {
                        current = CaptainAction.None;
                    }
                    break;
                case CaptainAction.Falling:
                    Move(0.5f, 0f, StuckDepth);
                    if (over)
                    {
                        Begin(CaptainAction.Stuck, stuckSeconds * (IsEnraged ? 0.85f : 1f));
                        Visual?.SetFlag("Stunned", true);
                        Splash(transform.position);
                        SoundPlayer.PlayAt("fence_break", transform.position, 1f, 0.6f);
                        IsometricCameraFollow.ShakeMain(0.35f, 0.4f);
                        NoiseEvents.Emit(transform.position, 20f);
                    }
                    break;
                case CaptainAction.Stuck:
                    if (over)
                    {
                        StartClimb();
                    }
                    break;
                case CaptainAction.Climb:
                    Move(1.2f, StuckDepth, 0f);
                    FaceTowards(to, 500f);
                    if (over)
                    {
                        agent.baseOffset = BodyScale;
                        transform.position = new Vector3(to.x, BodyScale, to.z);
                        agent.enabled = true;
                        agent.Warp(new Vector3(to.x, 0f, to.z));
                        current = CaptainAction.None;
                        nextTrap = Time.time + trapPause;
                        nextSmash = Time.time + 0.7f;
                    }
                    break;
            }
        }

        // ---------- Кулак ----------

        private void StartSmash()
        {
            direction = Flat(target.transform.position - transform.position);
            aimPoint = transform.position + direction * smashReach;
            float windup = smashWindup * (IsEnraged ? 0.86f : 1f);
            Begin(CaptainAction.SmashWindup, windup);
            TelegraphMarker.Spawn(aimPoint, smashRadius, windup, telegraphMaterial);
            Visual?.Action("Punch", windup);
        }

        private void DoSmash()
        {
            current = CaptainAction.None;
            nextSmash = Time.time + smashCooldown * CooldownMultiplier;
            if (Hurt(aimPoint, smashRadius, Damage(smashDamage)))
            {
                Push(Flat(target.transform.position - transform.position) * smashPush);
            }
            if (Partner != null && Partner.IsDead && pier != null)
            {
                pier.Break(aimPoint);
                nextTrap = Mathf.Max(nextTrap, Time.time + 2.5f); // не в свою же дыру сразу
            }
            EffectPool.Stomp(aimPoint, smashRadius * 0.6f);
            NoiseEvents.Emit(aimPoint, 18f);
            IsometricCameraFollow.ShakeMain(0.4f, 0.35f);
        }

        private bool Hurt(Vector3 center, float radius, float damage)
        {
            if (target == null || !target.IsAlive)
            {
                return false;
            }
            Vector3 d = target.transform.position - center;
            d.y = 0f;
            if (d.magnitude > radius)
            {
                return false;
            }
            target.TakeDamage(damage);
            return true;
        }

        private void Push(Vector3 impulse)
        {
            if (target != null && target.TryGetComponent(out PlayerMovement movement))
            {
                movement.AddImpulse(impulse);
            }
        }

        // ---------- Спасательный круг ----------

        private void DoRing()
        {
            current = CaptainAction.None;
            nextRing = Time.time + ringCooldown * CooldownMultiplier;
            nextSmash = Mathf.Max(nextSmash, Time.time + 1.2f);
            if (target == null)
            {
                return;
            }
            Vector3 point = LeadPoint(ringFlight * 0.8f);
            Transform hand = Visual != null && Visual.Animator != null && Visual.Animator.isHuman ? Visual.Animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Vector3 origin = hand != null ? hand.position : transform.position + Vector3.up * BodyScale;
            TelegraphMarker.Spawn(point, ringRadius, ringFlight, telegraphMaterial);
            BossDebris.Launch(origin, point, ringFlight, ringRadius, Damage(ringDamage), null, 1f, landed =>
            {
                if (target == null || !target.IsAlive)
                {
                    return;
                }
                Vector3 d = target.transform.position - landed;
                d.y = 0f;
                if (d.magnitude <= ringRadius && target.TryGetComponent(out PlayerMovement movement))
                {
                    FerryRing.Catch(movement, ringModel, ringSeconds);
                }
            }, ringModel);
        }

        // ---------- Пролом ----------

        private void StartFall(FerryHole hole)
        {
            hole.TrapReadyAt = Time.time + holeRest;
            StopMoving();
            agent.enabled = false;
            from = transform.position;
            to = hole.transform.position;
            Begin(CaptainAction.Falling, 0.45f);
            SoundPlayer.PlayAt("fence_break", to, 1f, 0.5f);
        }

        private void StartClimb()
        {
            Visual?.SetFlag("Stunned", false);
            from = transform.position;
            Vector3 way = target != null ? Flat(target.transform.position - from) : transform.forward;
            to = FerryPier.Dry(from + way * 3.6f);
            Splash(from);
            Begin(CaptainAction.Climb, 0.9f);
        }

        /// <summary>Сам переставляет тело: в проломе ходить не по чему.</summary>
        private void Move(float up, float sinkFrom, float sinkTo)
        {
            float share = Share;
            Vector3 at = Vector3.Lerp(from, to, share);
            at.y = BodyScale + Mathf.Sin(share * Mathf.PI) * up - Mathf.Lerp(sinkFrom, sinkTo, share);
            transform.position = at;
        }

        private void Splash(Vector3 at)
        {
            if (splash != null)
            {
                splash.transform.position = new Vector3(at.x, 0.3f, at.z);
                splash.Play();
            }
            SoundPlayer.PlayAt("step_water", at, 1f, 0.4f);
        }
    }
}
