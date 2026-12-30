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
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Паромщик — босс Затопленного города, бой на паромной пристани. В руке обломок весла, на груди зелёный фонарь.
    /// - Весло: круг перед собой, отбрасывает.
    /// - Волна: красная полоса, по ней бежит гребень (<see cref="FerryWave"/>). За ящиком не достанет.
    /// - Нырок: уходит в полынью, под настилом его не достать, видно только зелёный свет. Всплывает под героем и ломает доски
    ///   до конца боя (<see cref="FerryHole"/>).
    /// - Вентили пристани (<see cref="FerryPier"/>): спустил воду, пока он внизу, — лежит на дне, броня не держит, урон в полтора раза.
    /// - Капитан (<see cref="BossCaptain"/>): выходит, когда у Паромщика осталось <see cref="mateAt"/> здоровья. Победа — когда пали оба.
    /// - Ярость: зовёт утопленников и ныряет чаще.
    /// </summary>
    public class BossFerryman : BossBase, IArcSensitive
    {
        private enum FerryAction
        {
            None,
            SweepWindup,
            WaveWindup,
            RoarWindup,
            GoToWater,
            Jump,      // летит в полынью
            Under,     // под настилом
            Emerging,  // круг на досках, сейчас вынырнет
            Rising,
            Beached,   // воду спустили: лежит на дне
            Climb,     // выбирается обратно на настил
        }

        [Header("Весло")]
        [SerializeField] private float sweepRange = 4.4f;
        [SerializeField] private float sweepRadius = 3.1f;
        [SerializeField] private float sweepWindup = 0.9f;
        [SerializeField] private float sweepDamage = 30f;
        [SerializeField] private float sweepPush = 13f;
        [SerializeField] private float sweepCooldown = 2.2f;

        [Header("Волна")]
        [SerializeField] private float waveCooldown = 8f;
        [SerializeField] private float waveMinRange = 5f;
        [SerializeField] private float waveLength = 20f;
        [SerializeField] private float waveWidth = 4f;
        [SerializeField] private float waveWindup = 1.1f;
        [SerializeField] private float waveSpeed = 19f;
        [SerializeField] private float waveDamage = 24f;
        [SerializeField] private FerryWave wavePrefab;

        [Header("Нырок")]
        [Tooltip("Полыньи пристани: x, z")]
        [SerializeField] private Rect[] pools = new Rect[0];
        [SerializeField] private float firstDive = 7f;
        [SerializeField] private float diveCooldown = 14f;
        [SerializeField] private float diveReach = 22f;
        [SerializeField] private float underSpeed = 5.6f;
        [Tooltip("Не всплывёт раньше: время добежать до вентиля")]
        [SerializeField] private float underLeast = 3.4f;
        [SerializeField] private float underMost = 7f;
        [SerializeField] private float emergeWindup = 1.15f;
        [SerializeField] private float emergeRadius = 3f;
        [SerializeField] private float emergeDamage = 36f;
        [SerializeField] private float emergePush = 12f;
        [SerializeField] private ParticleSystem trail;
        [SerializeField] private Transform glow;
        [SerializeField] private ParticleSystem splash;

        [Header("На дне")]
        [SerializeField] private float beachSeconds = 8f;
        [Tooltip("Во сколько раз больнее, пока лежит на дне")]
        [SerializeField] private float beachedMultiplier = 1.5f;
        [Tooltip("То же, пока по мокрому плащу бежит ток «Разряда»")]
        [SerializeField] private float arcMultiplier = 1.3f;

        [Header("Капитан")]
        [Tooltip("При какой доле здоровья Паромщика выходит Капитан")]
        [Range(0f, 1f)] [SerializeField] private float mateAt = 0.65f;

        [Header("Ярость")]
        [SerializeField] private float roarWindup = 1.3f;
        [SerializeField] private ZombieAI drownedPrefab;
        [SerializeField] private int callCount = 3;
        [SerializeField] private float callCooldown = 24f;

        private const float SinkDepth = 5.2f; // с веслом над головой: целиком уходит под землю

        private readonly List<ZombieAI> called = new List<ZombieAI>();
        private FerryAction current = FerryAction.None;
        private float actionStart, actionEnd;
        private float nextSweep, nextWave, nextDive, nextCall, arcUntil, wakeCalled;
        private Vector3 aimPoint, direction, from, to;
        private float lineLength;
        private bool roarDue, hidden;
        private Collider[] solids;
        private Renderer[] looks;
        private TelegraphMarker mark;
        private OarHold oar;

        /// <summary>Воду у пристани увели вентилем: нырять некуда. Ставит <see cref="FerryPier"/>.</summary>
        public Func<bool> WaterGone { get; set; }
        /// <summary>Под водой: ни прицелиться, ни попасть. Самое время крутить вентиль.</summary>
        public bool Submerged => current == FerryAction.Under || current == FerryAction.Emerging || current == FerryAction.Jump && hidden;
        public override bool IsStunned => current == FerryAction.Beached;
        /// <summary>Для проверок: что делает сейчас.</summary>
        public string Doing => current.ToString();
        /// <summary>Пристань: вентили, проломы и выход Капитана. Ставит она сама.</summary>
        public FerryPier Pier { get; set; }

        protected override void Start()
        {
            base.Start();
            solids = GetComponentsInChildren<Collider>();
            oar = OarHold.Take(gameObject);
            foreach (Transform loose in new[] { trail != null ? trail.transform : null, glow, splash != null ? splash.transform : null })
            {
                if (loose != null)
                {
                    loose.SetParent(null, true); // живут на поверхности, а он уходит вниз
                }
            }
            looks = GetComponentsInChildren<Renderer>(); // после отцепления: свет фонаря и брызги видны, когда его самого не видно
            Glow(false);
        }

        private void OnDestroy()
        {
            foreach (Component loose in new Component[] { trail, glow, splash })
            {
                if (loose != null)
                {
                    Destroy(loose.gameObject);
                }
            }
        }

        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            if (hidden)
            {
                return 0f; // под водой его не берёт ничего, даже огонь, подхваченный наверху
            }
            float more = IsStunned ? beachedMultiplier : 1f;
            more *= Time.time < arcUntil ? arcMultiplier : 1f;
            return base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind) * more;
        }

        public void OnArc(bool full) => arcUntil = Mathf.Max(arcUntil, Time.time + (full ? 3f : 1.3f));

        // ---------- Ход боя ----------

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true;
            nextDive = Mathf.Min(nextDive, Time.time + 5f);
        }

        protected override void OnBossDied()
        {
            Visual?.SetFlag("Stunned", false);
            if (oar != null)
            {
                oar.Drop();
            }
            ClearMark();
            Glow(false);
            Pier?.CallCaptain(); // убили раньше, чем тот вышел: всё равно выйдет
        }

        protected override void OnPartnerDied() => RaidNotice.Show(Loc.Get("ui.raid.ferry_alone"), 5f);

        protected override Vector3 LootPlace(Vector3 at) => FerryPier.Dry(at);

        private bool MyTurn() => Pier == null || Pier.TakeTurn();

        protected override void TickAwake()
        {
            if (health.Current <= health.Max * mateAt)
            {
                Pier?.CallCaptain();
            }
            if (nextDive <= 0f)
            {
                nextDive = Time.time + firstDive;
                nextWave = Time.time + 2.5f;
            }
            if (wakeCalled > 0f && Time.time >= wakeCalled)
            {
                wakeCalled = 0f;
                foreach (ZombieAI one in called)
                {
                    if (one != null && !one.IsDead && target != null)
                    {
                        one.WakeAndInvestigate(target.transform.position);
                    }
                }
            }
            if (current != FerryAction.None)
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
            if (roarDue || IsEnraged && Time.time >= nextCall && Alive(called) < 2)
            {
                roarDue = false;
                nextCall = Time.time + callCooldown;
                Begin(FerryAction.RoarWindup, roarWindup);
                Visual?.Action("Roar", roarWindup);
                NoiseEvents.Emit(transform.position, 30f);
            }
            else if (Time.time >= nextDive && CanDive && NearestEdge(transform.position, out from, out to) && FlatDistance(from) <= diveReach)
            {
                Begin(FerryAction.GoToWater, 6f);
                agent.stoppingDistance = 0.4f;
            }
            else if (distance <= sweepRange && Time.time >= nextSweep && MyTurn())
            {
                StartSweep();
            }
            else if (distance >= waveMinRange && distance <= waveLength - 2f && Time.time >= nextWave && MyTurn())
            {
                StartWave();
            }
            else if (distance > sweepRange * 0.75f)
            {
                MoveTo(hero);
            }
            else
            {
                StopMoving();
            }
        }

        private bool CanDive => WaterGone == null || !WaterGone();

        private void Begin(FerryAction action, float seconds)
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
                case FerryAction.SweepWindup:
                    StopMoving();
                    FaceTowards(transform.position + direction, 420f);
                    if (over)
                    {
                        DoSweep();
                    }
                    break;
                case FerryAction.WaveWindup:
                    StopMoving();
                    FaceTowards(transform.position + direction, 420f);
                    if (over)
                    {
                        DoWave();
                    }
                    break;
                case FerryAction.RoarWindup:
                    StopMoving();
                    if (over)
                    {
                        CallDrowned();
                        current = FerryAction.None;
                    }
                    break;
                case FerryAction.GoToWater:
                    TickGoToWater(over);
                    break;
                case FerryAction.Jump:
                    TickJump(over);
                    break;
                case FerryAction.Under:
                    TickUnder(over);
                    break;
                case FerryAction.Emerging:
                    TickEmerging(over);
                    break;
                case FerryAction.Rising:
                    agent.baseOffset = Height(-SinkDepth * (1f - Mathf.SmoothStep(0f, 1f, Share * 1.6f)));
                    if (over)
                    {
                        agent.baseOffset = Height(0f);
                        current = FerryAction.None;
                        nextSweep = Time.time + 0.7f;
                    }
                    break;
                case FerryAction.Beached:
                    if (over)
                    {
                        StartClimb();
                    }
                    break;
                case FerryAction.Climb:
                    transform.position = Arc(from, to, Share, 1.6f);
                    FaceTowards(to, 500f);
                    if (over)
                    {
                        Land(to);
                        current = FerryAction.None;
                        nextSweep = Time.time + 0.6f;
                    }
                    break;
            }
        }

        // ---------- Весло ----------

        private void StartSweep()
        {
            direction = Flat(target.transform.position - transform.position);
            aimPoint = transform.position + direction * (sweepRadius * 0.75f);
            float windup = sweepWindup * (IsEnraged ? 0.86f : 1f);
            Begin(FerryAction.SweepWindup, windup);
            TelegraphMarker.Spawn(aimPoint, sweepRadius, windup, telegraphMaterial);
            Visual?.Action("Sweep", windup);
        }

        private void DoSweep()
        {
            current = FerryAction.None;
            nextSweep = Time.time + sweepCooldown * CooldownMultiplier;
            if (Hurt(aimPoint, sweepRadius, Damage(sweepDamage)))
            {
                Push(Flat(target.transform.position - transform.position) * sweepPush);
            }
            EffectPool.Stomp(aimPoint, sweepRadius * 0.5f);
            NoiseEvents.Emit(aimPoint, 14f);
            IsometricCameraFollow.ShakeMain(0.28f, 0.25f);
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

        // ---------- Волна ----------

        private void StartWave()
        {
            direction = Flat(LeadPoint(waveWindup * 0.7f) - transform.position);
            lineLength = ClearWay(direction, waveLength);
            float windup = waveWindup * (IsEnraged ? 0.88f : 1f);
            Begin(FerryAction.WaveWindup, windup);
            TelegraphMarker.SpawnLine(transform.position, direction, lineLength, waveWidth, windup, telegraphMaterial);
            Visual?.Action("Slam", windup);
        }

        private void DoWave()
        {
            current = FerryAction.None;
            nextWave = Time.time + waveCooldown * CooldownMultiplier;
            nextSweep = Mathf.Max(nextSweep, Time.time + 0.6f);
            IsometricCameraFollow.ShakeMain(0.3f, 0.35f);
            NoiseEvents.Emit(transform.position, 16f);
            SoundPlayer.PlayAt("step_water", transform.position, 1f, 0.45f);
            if (wavePrefab == null || target == null)
            {
                return;
            }
            Vector3 way = direction;
            Instantiate(wavePrefab).Run(transform.position, way, lineLength, waveWidth, waveSpeed, target.transform, () =>
            {
                if (target != null && target.IsAlive)
                {
                    target.TakeDamage(Damage(waveDamage));
                    Push(way * 14f);
                    IsometricCameraFollow.ShakeMain(0.3f, 0.3f);
                }
            });
        }

        // ---------- Нырок ----------

        /// <summary>Ближайший край полыньи: где встать на настиле и куда прыгать.</summary>
        private bool NearestEdge(Vector3 near, out Vector3 stand, out Vector3 water)
        {
            stand = water = near;
            float best = float.MaxValue;
            foreach (Rect pool in pools)
            {
                Vector3 edge = new Vector3(Mathf.Clamp(near.x, pool.xMin + 3f, pool.xMax - 3f), 0f, Mathf.Clamp(near.z, pool.yMin + 3f, pool.yMax - 3f));
                Vector3 inside = edge;
                // С какой стороны ближе, та и сторона
                float w = Mathf.Abs(near.x - pool.xMin), e = Mathf.Abs(near.x - pool.xMax), s = Mathf.Abs(near.z - pool.yMin), n = Mathf.Abs(near.z - pool.yMax);
                float least = Mathf.Min(Mathf.Min(w, e), Mathf.Min(s, n));
                if (near.x < pool.xMin || near.x <= pool.xMax && least == w) { edge.x = pool.xMin - 1.2f; inside.x = pool.xMin + 3f; }
                else if (near.x > pool.xMax || least == e) { edge.x = pool.xMax + 1.2f; inside.x = pool.xMax - 3f; }
                else if (near.z < pool.yMin || least == s) { edge.z = pool.yMin - 1.2f; inside.z = pool.yMin + 3f; }
                else { edge.z = pool.yMax + 1.2f; inside.z = pool.yMax - 3f; }
                if (!NavMesh.SamplePosition(edge, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    continue;
                }
                float away = (new Vector2(near.x, near.z) - new Vector2(hit.position.x, hit.position.z)).sqrMagnitude;
                if (away < best)
                {
                    best = away;
                    stand = hit.position;
                    water = inside;
                }
            }
            return best < float.MaxValue;
        }

        private float Height(float shift) => BodyScale + shift;

        private Vector3 Arc(Vector3 a, Vector3 b, float share, float up, float sink = 0f)
        {
            Vector3 at = Vector3.Lerp(a, b, share);
            at.y = Height(Mathf.Sin(share * Mathf.PI) * up - sink);
            return at;
        }

        private void TickGoToWater(bool over)
        {
            if (over || !CanDive)
            {
                agent.stoppingDistance = data.attackRange * 0.7f;
                nextDive = Time.time + 5f;
                current = FerryAction.None;
                return;
            }
            agent.speed = Mathf.Max(agent.speed, 5f);
            if (FlatDistance(from) > 0.9f)
            {
                MoveTo(from);
                return;
            }
            StopMoving();
            agent.stoppingDistance = data.attackRange * 0.7f;
            agent.enabled = false;
            from = transform.position;
            Begin(FerryAction.Jump, 0.75f);
        }

        private void TickJump(bool over)
        {
            float share = Share;
            FaceTowards(to, 700f);
            transform.position = Arc(from, to, Mathf.Clamp01(share * 1.35f), 1.8f, SinkDepth * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, share)));
            if (share > 0.6f && !hidden)
            {
                Hide(true);
                Splash(to);
            }
            if (!over)
            {
                return;
            }
            Show(false);
            if (NavMesh.SamplePosition(from, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                Land(hit.position);
                agent.baseOffset = Height(-SinkDepth);
            }
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.stoppingDistance = 0.2f;
            Glow(true);
            Begin(FerryAction.Under, underMost);
            RaidNotice.ShowOnce("ferry_dive", Loc.Get("ui.raid.ferry_dive"), 6f);
        }

        private void TickUnder(bool over)
        {
            MoveGlow();
            if (target == null)
            {
                return;
            }
            agent.speed = underSpeed * (IsEnraged ? 1.15f : 1f) * RaidDanger.EnemySpeed;
            MoveTo(target.transform.position);
            if (!over && (Time.time < actionStart + underLeast || FlatDistance(target.transform.position) > 1.6f))
            {
                return;
            }
            aimPoint = LeadPoint(emergeWindup * 0.55f);
            if (NavMesh.SamplePosition(aimPoint, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                aimPoint = hit.position;
            }
            StopMoving();
            agent.Warp(aimPoint);
            MoveGlow();
            float windup = emergeWindup * (IsEnraged ? 0.88f : 1f);
            Begin(FerryAction.Emerging, windup);
            mark = TelegraphMarker.Spawn(aimPoint, emergeRadius, windup, telegraphMaterial, null, true);
            SoundPlayer.PlayAt("step_water", aimPoint, 1f, 0.5f);
            IsometricCameraFollow.ShakeMain(0.12f, windup);
        }

        private void TickEmerging(bool over)
        {
            StopMoving();
            if (!over)
            {
                return;
            }
            Glow(false);
            Show(true);
            Hide(false);
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.stoppingDistance = data.attackRange * 0.7f;
            if (target != null)
            {
                transform.rotation = Quaternion.LookRotation(Flat(target.transform.position - aimPoint));
            }
            if (Hurt(aimPoint, emergeRadius, Damage(emergeDamage)))
            {
                Push(Flat(target.transform.position - aimPoint) * emergePush);
            }
            Pier?.Break(aimPoint);
            Splash(aimPoint);
            EffectPool.Stomp(aimPoint, emergeRadius * 0.7f);
            NoiseEvents.Emit(aimPoint, 22f);
            IsometricCameraFollow.ShakeMain(0.4f, 0.4f);
            Begin(FerryAction.Rising, 0.55f);
            nextDive = Time.time + diveCooldown * CooldownMultiplier;
            nextWave = Mathf.Max(nextWave, Time.time + 1.8f);
        }

        /// <summary>
        /// Воду увели. Был внизу — остаётся на дне полыньи у того края, где герой. false — он на настиле, вентиль потрачен зря.
        /// </summary>
        public bool Beach()
        {
            if (IsDead || !IsAwake || !Submerged || pools.Length == 0)
            {
                return false;
            }
            ClearMark();
            Glow(false);
            Vector3 hero = target != null ? target.transform.position : transform.position, place = hero;
            float best = float.MaxValue;
            foreach (Rect pool in pools)
            {
                var inside = new Vector3(Mathf.Clamp(hero.x, pool.xMin + 2.2f, pool.xMax - 2.2f), 0f, Mathf.Clamp(hero.z, pool.yMin + 2.2f, pool.yMax - 2.2f));
                float away = (inside - new Vector3(hero.x, 0f, hero.z)).sqrMagnitude;
                if (away < best)
                {
                    best = away;
                    place = inside;
                }
            }
            agent.enabled = false;
            transform.SetPositionAndRotation(new Vector3(place.x, Height(0f), place.z), Quaternion.LookRotation(Flat(hero - place)));
            Show(true);
            Hide(false);
            Splash(place);
            Begin(FerryAction.Beached, beachSeconds * (IsEnraged ? 0.85f : 1f));
            Visual?.SetFlag("Stunned", true);
            NoiseEvents.Emit(place, 25f);
            IsometricCameraFollow.ShakeMain(0.4f, 0.5f);
            return true;
        }

        private void StartClimb()
        {
            Visual?.SetFlag("Stunned", false);
            Vector3 hero = target != null ? target.transform.position : transform.position;
            from = transform.position;
            if (!NearestEdge(transform.position, out to, out _))
            {
                to = hero;
            }
            Splash(from);
            Begin(FerryAction.Climb, 0.8f);
            nextDive = Time.time + diveCooldown * CooldownMultiplier;
        }

        /// <summary>Снова стоит на настиле и ходит сам.</summary>
        private void Land(Vector3 at)
        {
            agent.baseOffset = Height(0f);
            transform.position = new Vector3(at.x, Height(0f), at.z);
            agent.enabled = true;
            agent.Warp(at);
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.stoppingDistance = data.attackRange * 0.7f;
        }

        /// <summary>Под водой его не взять: ни пулей, ни взрывом, ни автоприцелом.</summary>
        private void Hide(bool under)
        {
            hidden = under;
            health.enabled = !under;
            foreach (Collider solid in solids)
            {
                if (solid != null)
                {
                    solid.enabled = !under;
                }
            }
        }

        private void Show(bool on)
        {
            foreach (Renderer look in looks)
            {
                if (look != null)
                {
                    look.forceRenderingOff = !on;
                }
            }
        }

        private void Glow(bool on)
        {
            if (glow != null)
            {
                glow.gameObject.SetActive(on);
            }
            if (trail != null)
            {
                if (on) trail.Play();
                else trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void MoveGlow()
        {
            var at = new Vector3(transform.position.x, 0f, transform.position.z);
            if (glow != null)
            {
                glow.position = at + Vector3.up * 0.05f;
                glow.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 7f));
            }
            if (trail != null)
            {
                trail.transform.position = at + Vector3.up * 0.1f;
            }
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

        private void ClearMark()
        {
            if (mark != null)
            {
                Destroy(mark.gameObject);
                mark = null;
            }
        }

        // ---------- Утопленники ----------

        private static int Alive(List<ZombieAI> men)
        {
            men.RemoveAll(m => m == null || m.IsDead);
            return men.Count;
        }

        private void CallDrowned()
        {
            IsometricCameraFollow.ShakeMain(0.3f, 0.5f);
            if (drownedPrefab == null || target == null)
            {
                return;
            }
            RaidNotice.ShowOnce("ferry_call", Loc.Get("ui.raid.ferry_call"), 5f);
            int wanted = callCount + ExtraMinions - Alive(called);
            float half = drownedPrefab.Data != null ? drownedPrefab.Data.scale : 1f;
            Vector3 hero = target.transform.position;
            for (int i = 0; i < wanted; i++)
            {
                // Из ближних полыней, с разных сторон от героя
                Vector3 near = hero + Quaternion.Euler(0f, 360f / Mathf.Max(1, wanted) * i + UnityEngine.Random.Range(-30f, 30f), 0f) * Vector3.forward * 12f;
                if (!NearestEdge(near, out Vector3 stand, out Vector3 water))
                {
                    continue;
                }
                ZombieAI one = Instantiate(drownedPrefab, stand + Vector3.up * half, Quaternion.LookRotation(Flat(hero - stand)));
                called.Add(one);
                Splash(Vector3.Lerp(stand, water, 0.6f));
            }
            wakeCalled = Time.time + 0.25f; // первый кадр уходит на то, чтобы встать на дорогу
        }
    }
}
