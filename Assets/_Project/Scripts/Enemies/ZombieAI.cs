using System;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using SurvivalLife.Visual;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// ИИ зомби. Параметры берутся из <see cref="ZombieData"/> (Ходок, Бегун, Толстяк, Плевун...).
    /// Бродит → слышит шум (выстрел) и идёт проверить → видит героя и бежит за ним →
    /// бьёт вблизи (Melee) или плюётся издалека (Ranged).
    /// Потерял из виду на <see cref="loseTargetTime"/> секунд — идёт к месту, где видел в последний раз.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class ZombieAI : MonoBehaviour, ISlowable, IDamageModifier, IShovable
    {
        public enum State
        {
            Wander,
            Investigate,
            Chase,
            Attack,
            Dead,
        }

        [Tooltip("Тип зомби. Если задан — все параметры ниже берутся из него при появлении")]
        [SerializeField] private ZombieData data;
        [Tooltip("Снаряд для дальней атаки (Плевун)")]
        [SerializeField] private SpitProjectile spitPrefab;

        [Header("Скорость")]
        [SerializeField] private float wanderSpeed = 1.2f;
        [SerializeField] private float investigateSpeed = 2.2f;
        [SerializeField] private float chaseSpeed = 3.6f;

        [Header("Блуждание")]
        [SerializeField] private float wanderRadius = 8f;
        [SerializeField] private Vector2 wanderPause = new Vector2(1.5f, 4f);

        [Header("Зрение")]
        [SerializeField] private float sightDistance = 12f;
        [Tooltip("Полный угол обзора в градусах")]
        [SerializeField] private float sightAngle = 120f;
        [Tooltip("Ближе этого замечает героя в любом направлении")]
        [SerializeField] private float closeSenseDistance = 2.5f;
        [Tooltip("Высота глаз относительно центра зомби")]
        [SerializeField] private float eyeOffset = 0.6f;

        [Header("Слух")]
        [Tooltip("Множитель радиуса шума (1 = слышит ровно в радиусе выстрела)")]
        [SerializeField] private float hearingMultiplier = 1f;

        [Header("Погоня")]
        [SerializeField] private float loseTargetTime = 4f;
        [Tooltip("Столько секунд в погоне чует героя и за спиной (стены закрывают): обежать его вокруг мало, надо спрятаться")]
        [SerializeField] private float senseBehindTime = 3f;
        [Tooltip("Потерял героя и дошёл до места, где видел его, — оглядывается, градусов в секунду")]
        [SerializeField] private float lookAroundSpeed = 150f;

        [Header("Атака")]
        [SerializeField] private ZombieAttackKind attackKind = ZombieAttackKind.Melee;
        [SerializeField] private float attackRange = 1.6f;
        [SerializeField] private float attackDamage = 15f;
        [SerializeField] private float attackCooldown = 1.2f;
        [SerializeField] private float projectileSpeed = 12f;

        [Header("Смерть")]
        [SerializeField] private float corpseLifetime = 4f;

        private NavMeshAgent agent;
        private Health health;
        private Health target;
        private Vector3 home;
        private Vector3 investigatePoint;
        private Vector3 lastSeenPosition;
        private float lastSeenTime = float.NegativeInfinity;
        private float lastInViewTime = float.NegativeInfinity; // когда цель была перед глазами, а не за спиной
        private float nextWanderTime;
        private float nextAttackTime;
        private float bodyScale = 1f;
        private CharacterVisual visual;
        private readonly RaycastHit[] sightHits = new RaycastHit[8];
        private float stateSpeed;
        private float wade = 1f; // доля скорости в воде Затопленного города
        private float wetUntil;
        private float turnSpeed = 540f;
        private float slowMultiplier = 1f;
        private float slowUntil;
        private float hasteMultiplier = 1f;
        private float hasteUntil;
        private float huntUntil;
        private float nextHuntPath;
        private Vector3 shove;
        private bool dormant;
        private bool started;
        private bool led;

        public State CurrentState { get; private set; } = State.Wander;

        /// <summary>
        /// «Спит» вдали от героя (большие карты, <see cref="ZombieZoneSpawner"/>): не думает и не ходит — экономит телефон.
        /// Будится сама от урона; шум будит спавнер зон.
        /// </summary>
        public bool IsDormant => dormant;

        /// <summary>Занята делом (погоня, атака, проверка шума) — такую не усыпляют.</summary>
        public bool IsBusy => CurrentState == State.Chase || CurrentState == State.Attack || CurrentState == State.Investigate;

        public bool IsDead => CurrentState == State.Dead;
        public ZombieData Data => data;

        /// <summary>
        /// За оградой базы ходить не по чему (сетка есть только во дворе), поэтому ночную орду до пролома ведёт
        /// <see cref="SurvivalLife.Camp.NightBattleView"/>. Здоровье, броня, смерть и модель при этом обычные.
        /// </summary>
        public bool IsLed => led;

        /// <summary>Скорость и замах, пока ведут за руку.</summary>
        public float LedSpeed => wanderSpeed * LedSlow;
        public float LedRunSpeed => chaseSpeed * LedSlow;
        public float AttackDamage => attackDamage;
        public float AttackCooldown => attackCooldown / LedSlow;

        private float LedSlow => (Time.time < slowUntil ? slowMultiplier : 1f) * (Time.time < hasteUntil ? hasteMultiplier : 1f);

        /// <summary>Стоит и не бьёт (ревёт): держит <see cref="SurvivalLife.Camp.StandBoss"/>.</summary>
        public bool Rooted { get; private set; }

        public void Root(bool still)
        {
            Rooted = still;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = still || CurrentState == State.Attack;
            }
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.4f);
        }

        /// <summary>Вызывать сразу после создания, до Start.</summary>
        public void LeadByHand() => led = true;

        /// <summary>Слабый и медленный — для урока на ферме (доли от обычного). Вызывать сразу после создания.</summary>
        public void Weaken(float healthShare, float speedShare, float damageShare)
        {
            health.Configure(health.Max * healthShare, health.AimPriority);
            wanderSpeed *= speedShare;
            investigateSpeed *= speedShare;
            chaseSpeed *= speedShare;
            attackDamage *= damageShare;
        }

        /// <summary>Пролез во двор: дальше думает и ходит сам. false — рядом нет сетки.</summary>
        public bool LetGo()
        {
            if (!led || IsDead)
            {
                return false;
            }
            led = false;
            Settle();
            return started;
        }

        /// <summary>Замах без цели: бьёт по ограде.</summary>
        public void Swing()
        {
            if (visual != null)
            {
                visual.Attack();
            }
        }

        /// <summary>Замедлен ли сейчас (кислота и т.п.).</summary>
        public bool IsSlowed => slowMultiplier < 1f;
        private bool IsRanged => attackKind == ZombieAttackKind.Ranged;

        /// <summary>Ударили вблизи и толкнули (Начальник охраны отводит щит).</summary>
        public event Action Shoved;

        /// <summary>Сменилось состояние (для анимаций и звуков позже).</summary>
        public event Action<State> StateChanged;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.avoidancePriority = Random.Range(30, 71); // встречные уступают друг другу, а не упираются лбами на углу
            health = GetComponent<Health>();
            ApplyData();
        }

        private void ApplyData()
        {
            if (data == null)
            {
                return;
            }

            wanderSpeed = data.wanderSpeed;
            investigateSpeed = data.investigateSpeed * RaidDanger.EnemySpeed;
            chaseSpeed = data.chaseSpeed * RaidDanger.EnemySpeed;
            sightDistance = data.sightDistance * RaidDanger.EnemySenses;
            sightAngle = data.sightAngle;
            hearingMultiplier = data.hearingMultiplier * RaidDanger.EnemySenses;
            attackKind = data.attackKind;
            attackRange = data.attackRange;
            attackDamage = data.attackDamage * RaidDanger.EnemyDamage;
            attackCooldown = data.attackCooldown;
            projectileSpeed = data.projectileSpeed;
            bodyScale = data.scale;
            eyeOffset = 0.6f * bodyScale;
            if (TryGetComponent(out HitEffect hitEffect))
            {
                hitEffect.SetTint(data.BloodTint); // зелёная/тёмная кровь у особых типов
            }
            // 3D-модель (случайный вид), если есть; на локации со своими моделями — из них (медсёстры в Больнице)
            string locationId = data.locationSkins != null && data.locationSkins.Length > 0
                ? SurvivalLife.Raid.RaidStats.CurrentLocationId()
                : null;
            visual = CharacterVisual.Attach(gameObject, data.PickSkin(locationId), bodyScale);
            if (visual != null)
            {
                ZombieHelmet.Attach(this, data, visual.Model);
            }
            DiverSuit.Attach(this, data);
            if (data.turnSpeed > 0f)
            {
                turnSpeed = agent.angularSpeed = data.turnSpeed;
            }

            health.Configure(data.maxHealth * RaidDanger.EnemyHealth, data.aimPriority);
        }

        private void OnEnable()
        {
            health.Died += OnDied;
            health.Damaged += OnDamagedWake;
            NoiseEvents.NoiseMade += OnNoise;
            NoiseEvents.AlarmRaised += OnAlarm;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
            health.Damaged -= OnDamagedWake;
            NoiseEvents.NoiseMade -= OnNoise;
            NoiseEvents.AlarmRaised -= OnAlarm;
        }

        /// <summary>Уснуть/проснуться (решает спавнер зон по расстоянию до героя).</summary>
        public void SetDormant(bool value)
        {
            if (dormant == value || IsDead)
            {
                return;
            }
            dormant = value;
            if (!started)
            {
                return; // Start сам учтёт
            }
            if (value)
            {
                if (agent.enabled && agent.isOnNavMesh)
                {
                    agent.ResetPath();
                }
                agent.enabled = false; // спящий агент не ищет путь и не толкается
            }
            else
            {
                agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
                agent.speed = stateSpeed * SpeedFactor;
            }
        }

        /// <summary>Проснуться и пойти проверить место (шум издалека — зовёт спавнер зон).</summary>
        public void WakeAndInvestigate(Vector3 position)
        {
            SetDormant(false);
            if (IsDead || !started || !agent.enabled || !agent.isOnNavMesh ||
                (CurrentState != State.Wander && CurrentState != State.Investigate))
            {
                return;
            }
            investigatePoint = position;
            SetState(State.Investigate);
        }

        /// <summary>
        /// Бежать к герою seconds секунд, где бы он ни был (воет сигнализация). Идёт за ним, даже если не видит;
        /// когда время вышло — добегает до места, где герой был в последний момент.
        /// </summary>
        public void HuntPlayer(float seconds)
        {
            SetDormant(false);
            if (IsDead || !started)
            {
                return;
            }
            huntUntil = Mathf.Max(huntUntil, Time.time + seconds);
            if (CurrentState == State.Wander || (CurrentState == State.Investigate && agent.speed < chaseSpeed * SpeedFactor))
            {
                StartHunt();
            }
        }

        private bool Hunting => Time.time < huntUntil;

        private void StartHunt()
        {
            Health player = FindPlayer();
            if (player == null || !agent.enabled || !agent.isOnNavMesh)
            {
                return;
            }
            investigatePoint = player.transform.position;
            nextHuntPath = Time.time + 0.6f;
            SetState(State.Investigate);
        }

        /// <summary>Герой отошёл — обновляем, куда бежать.</summary>
        private void FollowHunted()
        {
            if (Time.time < nextHuntPath)
            {
                return;
            }
            nextHuntPath = Time.time + 0.6f;
            Health player = FindPlayer();
            if (player != null)
            {
                investigatePoint = player.transform.position;
                agent.SetDestination(SnapToNavMesh(investigatePoint));
            }
        }

        private void OnDamagedWake(float amount)
        {
            if (!dormant || IsDead)
            {
                return;
            }
            // Ранили издалека — просыпается и идёт туда, где стрелок
            Health shooter = FindTarget();
            WakeAndInvestigate(shooter != null ? shooter.transform.position : transform.position);
        }

        private void Start()
        {
            if (!led)
            {
                Settle();
            }
        }

        /// <summary>Встать на сетку и начать жить самому.</summary>
        private void Settle()
        {
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                Debug.LogWarning("[ZombieAI] Нет NavMesh рядом с " + name + " — зомби стоит на месте.", this);
                enabled = false;
                return;
            }

            agent.enabled = true;
            agent.Warp(hit.position);
            home = hit.position;
            nextWanderTime = Time.time + Random.Range(0f, wanderPause.y);
            SetState(State.Wander);
            started = true;
            if (dormant)
            {
                agent.enabled = false; // родился спящим (далеко от героя)
                transform.position = hit.position + Vector3.up * agent.baseOffset; // без агента высоту ставим сами, иначе по пояс в земле
            }
        }

        private void Update()
        {
            if (IsDead || !agent.enabled || !agent.isOnNavMesh)
            {
                return;
            }

            if (shove.sqrMagnitude > 0.0001f)
            {
                // Отлетает быстро, к концу тормозит; через стены и ящики NavMesh не пустит
                Vector3 step = shove * Mathf.Min(1f, Time.deltaTime * 14f);
                shove -= step;
                agent.Move(step);
            }
            float ground = WaterFactor();
            if (Mathf.Abs(ground - wade) > 0.02f)
            {
                wade = ground;
                agent.speed = stateSpeed * SpeedFactor;
            }
            if (slowMultiplier < 1f && Time.time >= slowUntil)
            {
                slowMultiplier = 1f;
                agent.speed = stateSpeed * SpeedFactor;
            }
            if (hasteMultiplier > 1f && Time.time >= hasteUntil)
            {
                hasteMultiplier = 1f;
                agent.speed = stateSpeed * SpeedFactor;
            }

            if (target == null || !target.IsAlive || Time.time >= nextRetarget)
            {
                nextRetarget = Time.time + 0.75f;
                Health found = FindTarget();
                if (found != target)
                {
                    lastInViewTime = float.NegativeInfinity; // нового врага за спиной ещё не заметил
                    target = found;
                }
            }

            bool seesTarget = target != null && target.IsAlive && CanSee(target);
            if (seesTarget)
            {
                lastSeenTime = Time.time;
                lastSeenPosition = target.transform.position;
                if (InView(target))
                {
                    lastInViewTime = Time.time;
                }
            }

            if (strikeAt > 0f && Time.time >= strikeAt)
            {
                strikeAt = -1f;
                if (target != null && target.IsAlive && FlatDistanceTo(target.transform.position) <= attackRange * 1.15f)
                {
                    Strike(); // не успел отойти
                }
            }
            if (Rooted)
            {
                return;
            }

            switch (CurrentState)
            {
                case State.Wander:
                    if (seesTarget)
                    {
                        SetState(State.Chase);
                    }
                    else if (Hunting)
                    {
                        StartHunt();
                    }
                    else if (ReachedDestination() && Time.time >= nextWanderTime)
                    {
                        PickWanderPoint();
                    }
                    break;

                case State.Investigate:
                    if (seesTarget)
                    {
                        SetState(State.Chase);
                    }
                    else if (Hunting)
                    {
                        FollowHunted();
                    }
                    else if (ReachedDestination())
                    {
                        nextWanderTime = Time.time + Random.Range(wanderPause.x, wanderPause.y);
                        home = transform.position;
                        SetState(State.Wander);
                    }
                    break;

                case State.Chase:
                    if (target == null || !target.IsAlive)
                    {
                        SetState(State.Wander);
                    }
                    else if (Hunting && Time.time - lastSeenTime > loseTargetTime)
                    {
                        StartHunt(); // сигнализация ещё воет: потерял из виду, но бежит к герою
                    }
                    else if (Time.time - lastSeenTime > loseTargetTime)
                    {
                        investigatePoint = lastSeenPosition;
                        SetState(State.Investigate);
                    }
                    else if (FlatDistanceTo(target.transform.position) <= attackRange && (!IsRanged || seesTarget))
                    {
                        SetState(State.Attack);
                    }
                    else
                    {
                        agent.SetDestination(seesTarget ? target.transform.position : lastSeenPosition);
                        if (!seesTarget && ReachedDestination())
                        {
                            transform.Rotate(0f, lookAroundSpeed * slowMultiplier * Time.deltaTime, 0f);
                        }
                    }
                    break;

                case State.Attack:
                    if (target == null || !target.IsAlive)
                    {
                        SetState(State.Wander);
                    }
                    else if (FlatDistanceTo(target.transform.position) > attackRange * 1.25f ||
                             (IsRanged && !seesTarget))
                    {
                        SetState(State.Chase);
                    }
                    else
                    {
                        FaceTowards(target.transform.position);
                        if (Time.time >= nextAttackTime)
                        {
                            // Замедленный зомби и бьёт медленнее
                            nextAttackTime = Time.time + attackCooldown / Mathf.Max(slowMultiplier, 0.3f); // встал от тока на секунду — не на полминуты
                            if (visual != null)
                            {
                                visual.Attack();
                            }
                            if (IsRanged)
                            {
                                Spit();
                            }
                            else if (data != null && data.attackWindup > 0f)
                            {
                                strikeAt = Time.time + data.attackWindup;
                            }
                            else
                            {
                                Strike();
                            }
                        }
                    }
                    break;
            }
        }

        private float strikeAt = -1f;

        private void Strike()
        {
            target.TakeDamage(attackDamage);
            if (data != null && data.burnOnHitDps > 0f)
            {
                BurnEffect.Apply(target, data.burnOnHitDps, data.burnOnHitDuration);
            }
        }

        private void SetState(State newState)
        {
            if (CurrentState == State.Dead)
            {
                return;
            }

            CurrentState = newState;

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = Rooted || newState == State.Attack || newState == State.Dead;

                switch (newState)
                {
                    case State.Wander:
                        SetSpeed(wanderSpeed);
                        break;
                    case State.Investigate:
                        SetSpeed(Hunting ? chaseSpeed : investigateSpeed);
                        agent.SetDestination(SnapToNavMesh(investigatePoint));
                        break;
                    case State.Chase:
                        SetSpeed(chaseSpeed);
                        break;
                    case State.Attack:
                        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + attackCooldown * 0.5f);
                        break;
                }
            }

            StateChanged?.Invoke(newState);
        }

        /// <summary>Броня и сопротивления из ZombieData.</summary>
        public float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            if (type == DamageType.Fire && data != null && data.wetFire < 1f &&
                (Time.time < wetUntil || Raid.FloodWater.IsWet(transform.position)))
            {
                amount *= data.wetFire;
            }
            return ApplyResistances(data, amount, type, armorPiercing, kind);
        }

        /// <summary>Вода тормозит всех, а утопленника разгоняет (<see cref="ZombieData.waterSpeed"/>).</summary>
        private float WaterFactor()
        {
            if (data == null || data.waterSpeed <= 0f)
            {
                return Raid.FloodWater.SpeedAt(transform.position);
            }
            float wet = Raid.FloodWater.WetnessAt(transform.position);
            if (wet > 0f)
            {
                wetUntil = Time.time + data.dryTime;
            }
            return Mathf.Lerp(1f, data.waterSpeed, wet);
        }

        /// <summary>Общая формула брони/сопротивлений по ZombieData (используют и боссы).</summary>
        public static float ApplyResistances(ZombieData data, float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            if (data == null)
            {
                return amount;
            }

            if (kind == HitKind.Headshot)
            {
                amount *= data.headshotBonus;
            }
            else if (kind == HitKind.Legshot)
            {
                amount *= data.legshotBonus;
            }

            switch (type)
            {
                case DamageType.Physical:
                    return armorPiercing ? amount : amount * (1f - data.armor);
                case DamageType.Explosive:
                    return amount * data.explosiveMultiplier * (1f - data.armor * 0.5f);
                case DamageType.Fire:
                    return amount * data.fireMultiplier;
                case DamageType.Acid:
                    return amount * data.acidMultiplier;
                default:
                    return amount;
            }
        }

        private void SetSpeed(float speed)
        {
            stateSpeed = speed;
            agent.speed = speed * SpeedFactor;
        }

        private float SpeedFactor => slowMultiplier * hasteMultiplier * wade;

        /// <summary>Ускорение (крик Крикуна): multiplier > 1 — во сколько раз быстрее, duration — секунд.</summary>
        public void ApplyHaste(float multiplier, float duration)
        {
            if (IsDead)
            {
                return;
            }
            hasteMultiplier = Mathf.Max(hasteMultiplier, Mathf.Clamp(multiplier, 1f, 3f));
            hasteUntil = Mathf.Max(hasteUntil, Time.time + duration);
            if (agent.enabled)
            {
                agent.speed = stateSpeed * SpeedFactor;
            }
        }

        /// <summary>Удар битой: отлететь и сбиться с атаки. Крупных и бронированных сдвигает слабее.</summary>
        public void Shove(Vector3 direction, float distance)
        {
            if (IsDead || !agent.enabled)
            {
                return;
            }
            float weight = bodyScale * bodyScale * (1f + (data != null ? data.armor : 0f));
            float given = 1f / Mathf.Max(1f, weight);
            shove = direction * (distance * given);
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.55f * given);
            Shoved?.Invoke();
        }

        /// <summary>Замедление (кислота): multiplier — доля скорости, duration — секунд.</summary>
        public void ApplySlow(float multiplier, float duration)
        {
            if (IsDead)
            {
                return;
            }

            slowMultiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
            if (agent.enabled)
            {
                agent.speed = stateSpeed * SpeedFactor;
            }
        }

        private void Spit()
        {
            if (spitPrefab == null || target == null)
            {
                return;
            }

            Vector3 origin = transform.position + Vector3.up * eyeOffset + transform.forward * (0.6f * bodyScale);
            Vector3 aim = target.transform.position;
            aim.y = origin.y;
            Vector3 direction = aim - origin;
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            SpitProjectile spit = Instantiate(spitPrefab, origin, Quaternion.identity);
            spit.Launch(origin, direction, projectileSpeed, attackDamage, target);
        }

        private void PickWanderPoint()
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = home + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
            nextWanderTime = Time.time + Random.Range(wanderPause.x, wanderPause.y);
        }

        private void OnAlarm(Vector3 position, float radius, float seconds)
        {
            if (!IsDead && agent.enabled &&
                Vector3.Distance(transform.position, position) <= radius * hearingMultiplier * StealthFactor())
            {
                HuntPlayer(seconds); // спящих будит спавнер зон
            }
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (IsDead || !agent.enabled || Hunting)
            {
                return;
            }

            if (CurrentState == State.Attack || (CurrentState == State.Chase && Time.time - lastSeenTime < 0.1f))
            {
                return; // враг перед ним — на шум не отвлекается
            }

            if (Vector3.Distance(transform.position, position) > radius * hearingMultiplier * StealthFactor() * RaidConditions.EnemyHearing)
            {
                return;
            }
            if (CurrentState == State.Chase)
            {
                // Потерял в погоне и услышал выстрел — бежит туда
                lastSeenPosition = SnapToNavMesh(position);
                lastSeenTime = Time.time;
                return;
            }
            investigatePoint = position;
            SetState(State.Investigate);
        }

        /// <summary>Перед глазами или совсем рядом (стены не проверяет).</summary>
        private bool InView(Health candidate)
        {
            Vector3 flat = candidate.transform.position - transform.position;
            flat.y = 0f;
            return flat.magnitude <= closeSenseDistance || Vector3.Angle(transform.forward, flat) <= sightAngle * 0.5f;
        }

        /// <summary>Уже гонится за ним и только что видел: чует и за спиной.</summary>
        private bool SensesBehind(Health candidate) =>
            candidate == target && (CurrentState == State.Chase || CurrentState == State.Attack) &&
            Time.time - lastInViewTime <= senseBehindTime;

        private bool CanSee(Health candidate)
        {
            Vector3 eye = transform.position + Vector3.up * eyeOffset;
            Vector3 toTarget = candidate.transform.position - eye;
            float distance = toTarget.magnitude;

            if (distance > sightDistance * StealthFactor() * RaidConditions.EnemySight || distance < 0.01f)
            {
                return false;
            }

            if (distance > closeSenseDistance && !SensesBehind(candidate))
            {
                Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
                if (Vector3.Angle(transform.forward, flat) > sightAngle * 0.5f)
                {
                    return false;
                }
            }

            // Луч может задеть собственные руки (они тоже коллайдеры) — свои части пропускаем
            int count = Physics.RaycastNonAlloc(eye, toTarget / distance, sightHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Collider blocker = null;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = sightHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
                {
                    continue;
                }
                nearest = hit.distance;
                blocker = hit.collider;
            }

            if (blocker != null && blocker.GetComponentInParent<Health>() != candidate)
            {
                return false;
            }
            // Сквозь карантинную плёнку не видно (кроме совсем близко)
            return !SurvivalLife.Raid.QuarantineCurtain.Blocks(eye, eye + toTarget);
        }

        /// <summary>Убит раньше, чем начал думать (вылезал из машины): сам он на Health.Died ещё не подписан.</summary>
        public void DieBeforeAwake()
        {
            if (!enabled)
            {
                OnDied();
            }
        }

        private void OnDied()
        {
            SurvivalLife.Player.RaidXp.ReportKill(data);
            SurvivalLife.Raid.RaidStats.RecordKill(data, false);
            SetState(State.Dead);
            CurrentState = State.Dead;

            if (agent.enabled)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }
                agent.enabled = false;
            }

            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            // Падает: анимацией модели, а без неё — кубики на спину
            if (visual == null || !visual.PlayDeath())
            {
                transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
                transform.position = new Vector3(transform.position.x, 0.5f * bodyScale, transform.position.z);
            }
            EffectPool.Death(transform.position, bodyScale, data != null ? data.BloodTint : null); // фонтан крови и лужа

            Destroy(gameObject, corpseLifetime);
        }

        private SurvivalLife.Player.PlayerSkills playerSkills;
        private bool playerSkillsSearched;

        /// <summary>Скрытность героя: во сколько раз хуже зомби видят и слышат (1 — без навыка).</summary>
        private float StealthFactor()
        {
            if (!playerSkillsSearched)
            {
                playerSkillsSearched = true;
                playerSkills = FindAnyObjectByType<SurvivalLife.Player.PlayerSkills>();
            }
            return playerSkills != null ? playerSkills.StealthMultiplier : 1f;
        }

        private float nextRetarget;

        /// <summary>
        /// Цель: ближайший видимый из героя и рейдеров (зомби и рейдеры враждуют).
        /// Никого не видно — герой (чтобы идти на шум и т. п.).
        /// </summary>
        private Health FindTarget()
        {
            Health playerHealth = FindPlayer();
            Health best = null;
            float bestDistance = float.MaxValue;
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive)
                {
                    continue;
                }
                bool candidate = h.Team == Team.Player || (h.Team == Team.Enemy && h.TryGetComponent(out RaiderAI _));
                if (!candidate)
                {
                    continue;
                }
                float d = FlatDistanceTo(h.transform.position);
                if (d < bestDistance && CanSee(h))
                {
                    bestDistance = d;
                    best = h;
                }
            }
            return best != null ? best : playerHealth;
        }

        private Health FindPlayer()
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Team == Team.Player && all[i].IsAlive)
                {
                    return all[i];
                }
            }
            return null;
        }

        private bool ReachedDestination()
        {
            return !agent.pathPending &&
                   (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.2f);
        }

        private float FlatDistanceTo(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
            }
        }

        private static Vector3 SnapToNavMesh(Vector3 point)
        {
            return NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : point;
        }
    }
}
