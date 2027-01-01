using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Восьмой — последний босс, Научный комплекс (Docs/05_Roadmap/Science_Complex_Plan.md). Ползёт, туша поворачивается
    /// медленно, движение — <see cref="CrawlBody"/>. Головы, прицел по ним и питьё из колб — в BossEight.Heads.cs и BossEight.Serum.cs.
    /// - Хлыст: щупальца дугой перед мордой. Спасает шаг назад или за спину.
    /// - Хватка (передняя голова): щупальце летит по узкой полосе и тащит к пасти. Расстреляй переднюю голову — отпустит.
    /// - Плевок (левая): едкие лужи под ноги и туда, куда бежишь.
    /// - Хор (правая, со второй части): кричит, и из створок зала выходят лаборанты. Успел её заткнуть — никто не выйдет.
    /// - Топот (со второй части): герой прилип сбоку или сзади — бьёт всем телом вокруг себя. Спасает отбежать.
    /// - Залп (со второй части): левая голова плюёт раз за разом, пока туша дерётся дальше. Выбил её — залп оборвался.
    /// - Рывок (со второй части, в третьей — несколько подряд): поджался и замолчал, потом бросок по красной полосе. Врезался в колонну
    ///   (<see cref="StunPillar"/>) — оглушён, броня не держит, урон в полтора раза. Влетел в колбу — она лопнула прямо на него.
    /// </summary>
    public partial class BossEight : BossBase
    {
        private enum EightAction
        {
            None, WhipWindup, WhipRest, LungeWindup, Lunging, LungeRest, RoarWindup, Stunned,
            GrabWindup, Dragging, GrabRest, SpitWindup, SpitRest, ChorusWindup, ChorusRest, Drinking, Flinch, QuakeWindup, QuakeRest,
        }

        [Header("Туша")]
        [Tooltip("Градусов в секунду: зайти сбоку можно")]
        [SerializeField] private float turnSpeed = 95f;

        [Header("Хлыст")]
        [SerializeField] private float whipRange = 5f;
        [SerializeField] private float whipWindup = 0.95f;
        [SerializeField] private float whipRadius = 2.7f;
        [Tooltip("Середина удара — столько метров перед ним")]
        [SerializeField] private float whipAhead = 3f;
        [SerializeField] private float whipDamage = 28f;
        [SerializeField] private float whipKnockback = 9f;
        [SerializeField] private float whipCooldown = 2.2f;

        [Header("Топот")]
        [SerializeField] private float quakeRadius = 5.6f;
        [SerializeField] private float quakeWindup = 1.05f;
        [SerializeField] private float quakeDamage = 26f;
        [SerializeField] private float quakeKnockback = 11f;
        [SerializeField] private float quakeCooldown = 7f;

        [Header("Рывок")]
        [SerializeField] private float lungeCooldown = 8f;
        [SerializeField] private float lungeMinRange = 5.5f;
        [SerializeField] private float lungeLength = 9f;
        [SerializeField] private float lungeWindup = 1.05f;
        [SerializeField] private float lungeSpeed = 17f;
        [SerializeField] private float lungeReach = 2f;
        [SerializeField] private float lungeDamage = 45f;
        [SerializeField] private float lungeKnockback = 15f;
        [Tooltip("Отдых после рывка без колонны")]
        [SerializeField] private float lungeRest = 0.7f;
        [Tooltip("Замах второго рывка подряд — доля обычного")]
        [SerializeField] private float secondLunge = 0.75f;

        [Header("Хватка: передняя голова")]
        [SerializeField] private float grabCooldown = 10f;
        [SerializeField] private float grabMinRange = 4.5f;
        [SerializeField] private float grabLength = 10f;
        [SerializeField] private float grabWidth = 1.5f;
        [SerializeField] private float grabWindup = 1f;
        [Tooltip("Тащит, м/с")]
        [SerializeField] private float dragSpeed = 2.6f;
        [SerializeField] private float dragSeconds = 4f;
        [SerializeField] private float biteReach = 2.7f;
        [SerializeField] private float biteDamage = 34f;
        [Tooltip("Столько урона по передней голове, доля её здоровья, — и отпустит")]
        [Range(0.05f, 1f)] [SerializeField] private float letGoShare = 0.4f;

        [Header("Плевок: левая голова")]
        [SerializeField] private float spitCooldown = 6f;
        [SerializeField] private float spitMinRange = 4f;
        [SerializeField] private float spitMaxRange = 19f;
        [SerializeField] private float spitWindup = 0.85f;
        [SerializeField] private float spitFlight = 1.1f;
        [SerializeField] private float spitDamage = 14f;
        [SerializeField] private float puddleRadius = 2.2f;
        [SerializeField] private float puddleSeconds = 7f;
        [SerializeField] private float puddleDps = 8f;
        [SerializeField] private int maxPuddles = 7;
        [SerializeField] private Material hazardMaterial;

        [Header("Хор: правая голова")]
        [SerializeField] private float chorusCooldown = 20f;
        [Tooltip("Столько времени есть, чтобы её заткнуть")]
        [SerializeField] private float chorusWindup = 2.6f;
        [SerializeField] private int choir = 3;
        [SerializeField] private int maxChoirAlive = 4;
        [SerializeField] private ZombieAI minionPrefab;

        [Header("Оглушение")]
        [SerializeField] private float stunSeconds = 3f;
        [SerializeField] private float stunnedMultiplier = 1.5f;

        [Header("Рёв")]
        [SerializeField] private float roarWindup = 1f;
        [Tooltip("Рёв между частями боя: кто ближе — отлетает, без урона")]
        [SerializeField] private float roarWave = 8f;

        private const float HeroBody = 0.35f;
        /// <summary>Морда выступает вперёд настолько: у колонны тормозит она, а не середина туши.</summary>
        private const float Muzzle = 1.2f;
        private const float LungeRoom = 3f, FlaskSmash = 2.9f, SpeechEvery = 14f;

        private CrawlBody body;
        private EightAction current;
        private float actionEnd, nextWhip, nextLunge, nextGrab, nextSpit, nextChorus, nextQuake, nextSpeech, travelled, whipFrom = 1f, dragged;
        private Vector3 direction, aimPoint;
        private bool hitHero, roarDue;
        private int lungesLeft; // ещё бросков подряд
        private int speech;
        private PlayerMovement held;
        private readonly List<GameObject> puddles = new List<GameObject>();
        private readonly List<ZombieAI> minions = new List<ZombieAI>();

        public override bool IsStunned => current == EightAction.Stunned;
        /// <summary>Для проверок: что делает сейчас.</summary>
        public string Doing => current.ToString();
        public CrawlBody Body => body;
        /// <summary>При какой доле здоровья начинаются вторая и третья части.</summary>
        public float SecondPartAt => EnrageThreshold;
        public float ThirdPartAt => Hard != null ? Hard.frenzyAt : 0f;

        protected override void Awake()
        {
            base.Awake();
            body = CrawlBody.Take(gameObject);
        }

        protected override void Start()
        {
            base.Start();
            agent.updateRotation = false; // поворачиваем сами: туша не вертится на месте
            SetupHeads();
            SetupSerum();
            Awakened += OnAwakened;
            Frenzied += OnFrenzy;
        }

        private void OnAwakened()
        {
            nextLunge = nextGrab = Time.time + 6f;
            nextSpit = Time.time + 3.5f;
            Begin(EightAction.RoarWindup, roarWindup, CrawlBody.Move.Roar);
        }

        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            lastType = type;
            return base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind) * (IsStunned ? stunnedMultiplier : 1f);
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true;
            nextLunge = Time.time + 3f;
            nextChorus = Time.time + 6f;
        }

        /// <summary>Третья часть: бросает всё, встаёт и ревёт тремя головами. Герою — вдох перед концом боя.</summary>
        private void OnFrenzy()
        {
            roarDue = true;
            lungesLeft = 0;
            if (current != EightAction.Lunging && current != EightAction.Stunned && current != EightAction.Dragging && current != EightAction.Drinking)
            {
                volleyDue = false;
                current = EightAction.None; // замах срывается: рёв — сразу
                ShowActing(null);
            }
            nextSpeech = Time.time + roarWindup + 0.6f; // голос Хейла — сразу после рёва
            for (int i = 0; i < 3; i++)
            {
                EffectPool.Death(HeadPoint((EightHead)i), 1.2f, SerumRed);
            }
        }

        private static readonly Color SerumRed = new Color(0.85f, 0.05f, 0.07f);

        /// <summary>Рёв: волна пыли по залу, кто близко — отлетает. Без урона.</summary>
        private void DoRoar()
        {
            EffectPool.Stomp(transform.position, roarWave);
            SoundPlayer.PlayAt("stomp", transform.position, 1f, 0.6f);
            IsometricCameraFollow.ShakeMain(0.45f, 0.6f);
            if (target != null && target.IsAlive && FlatDistance(target.transform.position) <= roarWave)
            {
                Push(target.transform.position - transform.position, 8f);
            }
        }

        protected override void OnBossDied()
        {
            LetGo();
            ClearHeads();
            Shut("chorus");
            Shut("drink");
            Shut("voice");
            foreach (GameObject puddle in puddles)
            {
                if (puddle != null)
                {
                    Destroy(puddle); // бой окончен: за добычей идут по сухому
                }
            }
            body?.Act(CrawlBody.Move.Dead, 1f);
        }

        protected override void OnDisable()
        {
            LetGo();
            base.OnDisable();
        }

        private void Begin(EightAction action, float seconds, CrawlBody.Move? move = null, float from = 1f)
        {
            current = action;
            actionEnd = Time.time + seconds;
            if (move.HasValue && body != null)
            {
                body.Act(move.Value, seconds, from);
            }
            ShowActing(HeadOf(action));
        }

        protected override void TickAwake()
        {
            TickHeads();
            body?.LookAt(target != null && !IsStunned ? target.transform.position : (Vector3?)null);
            switch (current)
            {
                case EightAction.Lunging:
                    TickLunge();
                    return;
                case EightAction.Dragging:
                    TickDrag();
                    return;
                case EightAction.Drinking:
                    TickDrink();
                    return;
            }
            if (current != EightAction.None)
            {
                StopMoving();
                if (current == EightAction.LungeWindup || current == EightAction.GrabWindup)
                {
                    FaceTowards(transform.position + direction, 260f);
                }
                else if (current == EightAction.SpitWindup && target != null)
                {
                    FaceTowards(target.transform.position, turnSpeed);
                }
                if (Time.time >= actionEnd)
                {
                    Finish();
                }
                return;
            }
            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 hero = target.transform.position;
            float distance = FlatDistance(hero);
            float off = Vector3.Angle(Flat(transform.forward), Flat(hero - transform.position));
            float turn = turnSpeed * (IsEnraged ? 1.25f : 1f);
            Speak();
            if (roarDue)
            {
                roarDue = false;
                IsometricCameraFollow.ShakeMain(0.35f, 0.7f);
                NoiseEvents.Emit(transform.position, 30f);
                Begin(EightAction.RoarWindup, roarWindup, CrawlBody.Move.Roar);
            }
            else if (lungesLeft > 0)
            {
                lungesLeft--; // следующий бросок сразу, без передышки
                if (!TryLunge(secondLunge))
                {
                    lungesLeft = 0;
                    nextLunge = Time.time + lungeCooldown * CooldownMultiplier;
                }
            }
            else if (GoDrink(turn))
            {
            }
            else if (distance <= whipRange && off < 50f && Time.time >= nextWhip)
            {
                StartWhip(hero);
            }
            else if (IsEnraged && distance < quakeRadius - 0.6f && off >= 50f && Time.time >= nextQuake)
            {
                TelegraphMarker.Spawn(transform.position, quakeRadius, quakeWindup, telegraphMaterial);
                Begin(EightAction.QuakeWindup, quakeWindup, CrawlBody.Move.Roar);
            }
            else if (IsEnraged && CanUse(EightHead.Right) && Time.time >= nextChorus && ChoirRoom > 0)
            {
                nextChorus = Time.time + chorusCooldown * CooldownMultiplier;
                Begin(EightAction.ChorusWindup, chorusWindup, CrawlBody.Move.Chorus);
                Shut("voice");
                SoundPlayer.Hush(Voice + "voice", chorusWindup + 1f); // остальные головы молчат, пока правая зовёт
                Say("chorus", EightHead.Right);
                NoiseEvents.Emit(transform.position, 30f);
                RaidNotice.ShowOnce("eight_chorus", Loc.Get("ui.raid.eight_chorus"), 4f);
            }
            else if (IsEnraged && distance >= lungeMinRange && off < 25f && Time.time >= nextLunge && TryLunge(1f))
            {
                lungesLeft = IsFrenzied ? 1 + (Hard != null ? Hard.comboRepeats : 0) : 0;
            }
            else if (CanUse(EightHead.Front) && distance >= grabMinRange && off < 30f && Time.time >= nextGrab && TryGrab(hero, distance))
            {
            }
            else if (IsEnraged && CanUse(EightHead.Left) && off < 75f && BarrageDue(spitMaxRange))
            {
                volleyDue = true;
                nextSpit = Time.time + spitCooldown * CooldownMultiplier;
                Begin(EightAction.SpitWindup, spitWindup, CrawlBody.Move.Spit);
                Say("spit", EightHead.Left, spitWindup - SpitBurst);
            }
            else if (CanUse(EightHead.Left) && distance >= spitMinRange && distance <= spitMaxRange && off < 75f && Time.time >= nextSpit)
            {
                volleyDue = false; // голову сбили на замахе залпа — это уже обычный плевок
                nextSpit = Time.time + spitCooldown * CooldownMultiplier;
                Begin(EightAction.SpitWindup, spitWindup, CrawlBody.Move.Spit);
                Say("spit", EightHead.Left, spitWindup - SpitBurst);
            }
            else
            {
                FaceTowards(hero, turn);
                Crawl(hero, distance, off, whipRange * 0.7f);
            }
        }

        /// <summary>Ползти к точке. Пока смотрит в сторону, почти не ползёт: сначала развернуть тушу.</summary>
        private void Crawl(Vector3 to, float distance, float off, float near)
        {
            if (distance > near && off < 70f)
            {
                agent.speed *= Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(20f, 70f, off));
                MoveTo(to);
            }
            else
            {
                StopMoving();
            }
        }

        private void Finish()
        {
            switch (current)
            {
                case EightAction.WhipWindup:
                    DoWhip();
                    Begin(EightAction.WhipRest, whipWindup * 0.55f);
                    return;
                case EightAction.LungeWindup:
                    travelled = 0f;
                    hitHero = false;
                    Begin(EightAction.Lunging, lungeLength / lungeSpeed + 0.5f, CrawlBody.Move.Slide);
                    Say("lunge", EightHead.Front);
                    NoiseEvents.Emit(transform.position, 18f);
                    return;
                case EightAction.GrabWindup:
                    DoGrab();
                    return;
                case EightAction.RoarWindup:
                    if (IsEnraged)
                    {
                        DoRoar();
                    }
                    body?.Act(CrawlBody.Move.Crawl, 1f);
                    break;
                case EightAction.QuakeWindup:
                    DoQuake();
                    Begin(EightAction.QuakeRest, 0.7f, CrawlBody.Move.Crawl);
                    return;
                case EightAction.SpitWindup:
                    if (volleyDue)
                    {
                        StartBarrage();
                    }
                    else
                    {
                        DoSpit();
                    }
                    volleyDue = false;
                    Begin(EightAction.SpitRest, 0.45f);
                    return;
                case EightAction.ChorusWindup:
                    DoChorus();
                    Begin(EightAction.ChorusRest, 0.8f);
                    return;
                case EightAction.Stunned:
                    nextWhip = Time.time + 0.8f;
                    body?.Act(CrawlBody.Move.Crawl, 1f);
                    break;
                case EightAction.GrabRest:
                case EightAction.Flinch:
                    body?.Act(CrawlBody.Move.Crawl, 1f);
                    break;
            }
            current = EightAction.None;
            ShowActing(null);
        }

        // ---------- Хлыст ----------

        private void StartWhip(Vector3 hero)
        {
            direction = Flat(transform.forward);
            aimPoint = transform.position + direction * whipAhead;
            whipFrom = Vector3.Dot(transform.right, hero - transform.position) > 0f ? 1f : -1f; // бьёт с той стороны, где герой
            float windup = whipWindup * (IsEnraged ? 0.85f : 1f);
            TelegraphMarker.Spawn(aimPoint, whipRadius, windup, telegraphMaterial);
            Begin(EightAction.WhipWindup, windup, CrawlBody.Move.Whip, whipFrom);
            SoundPlayer.PlayAt(Voice + "whip", aimPoint, 1f, 1f, windup - WhipSwish);
        }

        private void DoWhip()
        {
            nextWhip = Time.time + whipCooldown * CooldownMultiplier;
            NoiseEvents.Emit(aimPoint, 14f);
            IsometricCameraFollow.ShakeMain(0.25f, 0.2f);
            EffectPool.Stomp(aimPoint, whipRadius * 0.4f);
            if (target == null || !target.IsAlive || Flatten(target.transform.position - aimPoint).magnitude > whipRadius)
            {
                return;
            }
            target.TakeDamage(Damage(whipDamage));
            Push(Flat(target.transform.position - transform.position) - transform.right * (0.6f * whipFrom), whipKnockback);
        }

        // ---------- Топот ----------

        private void DoQuake()
        {
            nextQuake = Time.time + quakeCooldown * CooldownMultiplier;
            NoiseEvents.Emit(transform.position, 20f);
            IsometricCameraFollow.ShakeMain(0.4f, 0.35f);
            EffectPool.Stomp(transform.position, quakeRadius * 0.45f);
            SoundPlayer.PlayAt("stomp", transform.position, 1f, 0.75f);
            if (target != null && target.IsAlive && FlatDistance(target.transform.position) <= quakeRadius)
            {
                target.TakeDamage(Damage(quakeDamage));
                Push(target.transform.position - transform.position, quakeKnockback);
            }
        }

        // ---------- Хватка ----------

        private bool TryGrab(Vector3 hero, float distance)
        {
            if (distance > grabLength || !target.TryGetComponent(out PlayerMovement movement) || movement.IsHeld)
            {
                return false;
            }
            direction = Flat(LeadPoint(grabWindup * 0.4f) - transform.position);
            float length = ClearWay(direction, grabLength);
            if (length < distance)
            {
                nextGrab = Time.time + 1f; // герой за колонной
                return false;
            }
            nextGrab = Time.time + grabCooldown * CooldownMultiplier;
            aimPoint = transform.position + direction * length;
            TelegraphMarker.SpawnLine(transform.position, direction, length, grabWidth, grabWindup, telegraphMaterial);
            Begin(EightAction.GrabWindup, grabWindup, CrawlBody.Move.Grab);
            return true;
        }

        private void DoGrab()
        {
            Vector3 to = target != null ? target.transform.position : aimPoint;
            Say("grab", EightHead.Front);
            NoiseEvents.Emit(transform.position, 14f);
            if (target == null || !target.IsAlive || !InLine(to, transform.position, direction, grabLength, grabWidth + HeroBody) ||
                !target.TryGetComponent(out PlayerMovement movement))
            {
                body?.Hold(aimPoint); // хлестнул мимо и подбирает щупальце
                Begin(EightAction.GrabRest, 0.55f);
                Invoke(nameof(Unhold), 0.22f);
                return;
            }
            held = movement;
            dragged = FlatDistance(to);
            grabbedAt = heads[(int)EightHead.Front].Health;
            IsometricCameraFollow.ShakeMain(0.25f, 0.25f);
            RaidNotice.ShowOnce("eight_grab", Loc.Get("ui.raid.eight_grab"), 4f);
            Begin(EightAction.Dragging, dragSeconds, null);
        }

        private float grabbedAt;

        private void Unhold() => body?.Hold(null);

        private void TickDrag()
        {
            StopMoving();
            if (held == null || target == null || !target.IsAlive)
            {
                EndGrab(0.4f);
                return;
            }
            Head front = heads[(int)EightHead.Front];
            if (front.IsOut || grabbedAt - front.Health >= front.Max * letGoShare)
            {
                nextWhip = Time.time + 1.2f; // отпустил и отдёрнулся: есть секунда отбежать
                Vector3 away = Flat(target.transform.position - transform.position);
                EndGrab(1f);
                body?.Act(CrawlBody.Move.Roar, 0.35f);
                Push(away, 7f);
                return;
            }
            FaceTowards(target.transform.position, turnSpeed);
            dragged = Mathf.MoveTowards(dragged, biteReach * 0.8f, dragSpeed * Time.deltaTime);
            Vector3 way = Flat(target.transform.position - transform.position);
            held.Hold(transform.position + way * dragged, 0.2f);
            body?.Hold(target.transform.position + Vector3.up * 0.15f);
            if (FlatDistance(target.transform.position) <= biteReach)
            {
                target.TakeDamage(Damage(biteDamage));
                Say("bite", EightHead.Front);
                IsometricCameraFollow.ShakeMain(0.4f, 0.3f);
                nextWhip = Time.time + 1.5f;
                EndGrab(0.6f);
                body?.Act(CrawlBody.Move.Roar, 0.2f);
                Push(way, 14f);
            }
            else if (Time.time >= actionEnd)
            {
                EndGrab(0.5f);
            }
        }

        private void EndGrab(float rest)
        {
            LetGo();
            Begin(EightAction.GrabRest, rest);
        }

        private void LetGo()
        {
            if (held != null)
            {
                held.Release();
                held = null;
            }
            body?.Hold(null);
        }

        // ---------- Плевок ----------

        private void DoSpit()
        {
            if (target == null)
            {
                return;
            }
            Vector3 mouth = body != null ? body.LeftMouth : transform.position + Vector3.up;
            EffectPool.AcidSplash(mouth, 0.6f);
            Vector3 hero = target.transform.position, side = Vector3.Cross(Vector3.up, Flat(hero - transform.position));
            Lob(mouth, hero);
            Lob(mouth, LeadPoint(spitFlight));
            if (IsEnraged)
            {
                Lob(mouth, hero + side * (UnityEngine.Random.value < 0.5f ? 3.4f : -3.4f));
            }
            if (IsFrenzied)
            {
                Lob(mouth, LeadPoint(spitFlight * 1.8f));
            }
        }

        private bool volleyDue; // этот замах — перед залпом

        /// <summary>Один плевок залпа. Левую голову выбили — остальные пропадают.</summary>
        protected override void BarrageShot(Vector3 point)
        {
            if (!CanUse(EightHead.Left))
            {
                return;
            }
            Vector3 mouth = body != null ? body.LeftMouth : transform.position + Vector3.up;
            EffectPool.AcidSplash(mouth, 0.5f);
            TelegraphMarker.Spawn(point, Hard.barrageRadius, Hard.barrageFlight, telegraphMaterial);
            BossDebris.Launch(mouth, point, Hard.barrageFlight, Hard.barrageRadius, Hard.barrageDamage * RaidDanger.BossDamage, null, 0.6f, Spill,
                Resources.Load<GameObject>(EffectPool.AcidGlobPath));
        }

        private void Lob(Vector3 from, Vector3 point)
        {
            TelegraphMarker.Spawn(point, puddleRadius, spitFlight, telegraphMaterial);
            BossDebris.Launch(from, point, spitFlight, puddleRadius, Damage(spitDamage), null, 0.6f, Spill, Resources.Load<GameObject>(EffectPool.AcidGlobPath));
        }

        private void Spill(Vector3 at)
        {
            if (this == null || IsDead)
            {
                return;
            }
            puddles.RemoveAll(p => p == null);
            // Упал туда же — лужа обновилась: две на одном месте вдвое сильнее не жгут
            GameObject same = puddles.Find(p => Flatten(p.transform.position - at).magnitude < puddleRadius * 0.7f);
            if (same != null || puddles.Count >= maxPuddles)
            {
                same = same != null ? same : puddles[0];
                puddles.Remove(same);
                Destroy(same);
            }
            var zone = new GameObject("EightPuddle");
            zone.transform.position = new Vector3(at.x, 0f, at.z);
            zone.AddComponent<HazardZone>().Setup(puddleRadius, puddleSeconds, Damage(puddleDps), 0.7f, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), DamageType.Acid);
            puddles.Add(zone);
        }

        // ---------- Хор ----------

        private int ChoirRoom
        {
            get
            {
                minions.RemoveAll(m => m == null || m.IsDead);
                return minionPrefab == null ? 0 : maxChoirAlive + ExtraMinions - minions.Count;
            }
        }

        private void DoChorus()
        {
            int count = Mathf.Min(choir + ExtraMinions, ChoirRoom);
            IsometricCameraFollow.ShakeMain(0.3f, 0.5f);
            if (hall != null)
            {
                hall.CallChoir(minionPrefab, count, minions.Add);
            }
        }

        // ---------- Звук ----------

        private const string Voice = "boss_eight_";
        /// <summary>В записи столько секунд до удара: хлыст свистит, плевок клокочет. Удар должен попасть в кадр.</summary>
        private const float WhipSwish = 0.2f, SpitBurst = 0.76f;

        private void Say(string what, EightHead head, float delay = 0f) => SoundPlayer.PlayAt(Voice + what, HeadPoint(head), 1f, 1f, Mathf.Max(0f, delay));

        private static void Shut(string what) => SoundPlayer.Cut(Voice + what);

        // ---------- Голос Хейла ----------

        /// <summary>Третья часть: седая голова говорит.</summary>
        private void Speak()
        {
            if (!IsFrenzied || Time.time < nextSpeech)
            {
                return;
            }
            nextSpeech = Time.time + SpeechEvery;
            Say("hale", EightHead.Front);
            RaidNotice.Show(Loc.Get("ui.raid.eight_hale_" + (speech++ % 3 + 1)), 4.5f);
        }

        // ---------- Рывок ----------

        /// <summary>Сколько метров можно пролететь, пока морда не упрётся.</summary>
        private float FreeWay(float distance, out Collider wall) => Mathf.Max(0f, DistanceToObstacle(direction, distance + Muzzle, out wall) - Muzzle);

        private bool TryLunge(float quick)
        {
            float windup = lungeWindup * (IsEnraged ? 0.85f : 1f) * quick;
            direction = Flat(LeadPoint(windup * 0.6f) - transform.position);
            float length = FreeWay(lungeLength, out _);
            if (length < LungeRoom)
            {
                nextLunge = Time.time + 1f; // у самой стены не бросается
                return false;
            }
            TelegraphMarker.SpawnLine(transform.position, direction, length + 1.5f, (lungeReach - HeroBody) * 2f, windup, telegraphMaterial);
            Begin(EightAction.LungeWindup, windup, CrawlBody.Move.Tuck);
            Shut("voice"); // по этой тишине и узнают рывок
            SoundPlayer.Hush(Voice + "voice", windup + 0.5f);
            return true;
        }

        private void TickLunge()
        {
            float step = lungeSpeed * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(0.7f, 1f, travelled / lungeLength)) * Time.deltaTime;
            float free = FreeWay(step + 0.1f, out Collider wall);
            float moved = wall != null ? free : step;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(direction * moved); // transform сдвинется только в следующем кадре
            }
            travelled += step;
            // Меряем от всего пройденного за кадр отрезка: на просадке кадров не перепрыгнет героя
            if (!hitHero && target != null && target.IsAlive && FromPath(direction * moved, target.transform.position) <= lungeReach)
            {
                hitHero = true;
                target.TakeDamage(Damage(lungeDamage));
                Vector3 aside = Vector3.Cross(Vector3.up, direction);
                aside *= Vector3.Dot(aside, target.transform.position - transform.position) >= 0f ? 1f : -1f;
                Push(aside + direction, lungeKnockback);
            }
            SmashFlasks(FlaskSmash);
            if (wall != null && wall.GetComponentInParent<StunPillar>() != null)
            {
                IsometricCameraFollow.ShakeMain(0.5f, 0.4f);
                NoiseEvents.Emit(transform.position, 25f);
                nextLunge = Time.time + lungeCooldown * CooldownMultiplier;
                lungesLeft = 0;
                Begin(EightAction.Stunned, stunSeconds, CrawlBody.Move.Stunned);
                Shut("lunge");
                Say("stun", EightHead.Front);
            }
            else if (wall != null || travelled >= lungeLength || Time.time >= actionEnd)
            {
                nextLunge = Time.time + lungeCooldown * CooldownMultiplier;
                Begin(EightAction.LungeRest, lungesLeft > 0 ? 0.15f : lungeRest, CrawlBody.Move.Crawl);
            }
        }

        /// <summary>Как близко к точке пройдёт середина туши за этот сдвиг.</summary>
        private float FromPath(Vector3 path, Vector3 point)
        {
            Vector3 to = Flatten(point - transform.position);
            float along = path.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(to, path) / path.sqrMagnitude) : 0f;
            return (to - path * along).magnitude;
        }

        private void Push(Vector3 way, float power)
        {
            if (target != null && target.TryGetComponent(out PlayerMovement movement))
            {
                movement.AddImpulse(Flat(way) * power);
            }
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
