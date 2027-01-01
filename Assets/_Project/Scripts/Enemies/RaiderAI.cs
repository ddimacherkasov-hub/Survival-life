using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.AI;
using SurvivalLife.Visual;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Рейдер — человек с оружием (этап 9.3). Умнее зомби:
    /// - стоит на посту, слышит шум (как зомби), идёт проверить; заметив врага — зовёт своих рядом;
    /// - стрелок/снайпер: укрытие → высунулся (точка, откуда видно цель) → очередь → обратно в укрытие, там перезарядка;
    /// - штурмовик: бежит вплотную и бьёт из дробовика;
    /// - снайпер перед выстрелом целится — видна красная линия;
    /// - раненый отступает в дальнее укрытие; спрятался герой — может кинуть гранату;
    /// - враждует с зомби: стреляет в тех, кто рядом, а его выстрелы шумят и стягивают мертвецов.
    /// Укрытия ищет сам: точки вокруг, откуда линия на врага упирается в препятствие (стену, машину, трубу).
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(NavMeshAgent))]
    public partial class RaiderAI : MonoBehaviour, IDamageModifier, ISlowable, IShovable
    {
        private enum State
        {
            Guard,
            Investigate,
            Combat,
            Dead,
        }

        private enum CombatPhase
        {
            Hide,
            MoveToFire,
            Aim,
            Fire,
        }

        [SerializeField] private RaiderData data;
        [SerializeField] private ThrownProjectile grenadePrefab;
        [SerializeField] private Material bulletMaterial;
        [Tooltip("Линия прицела снайпера")]
        [SerializeField] private LineRenderer aimLine;
        [Tooltip("Откуда вылетают пули (дуло)")]
        [SerializeField] private Transform muzzle;

        private readonly RaycastHit[] losHits = new RaycastHit[16];

        private NavMeshAgent agent;
        private Health health;
        private Health player;
        private Health target;
        private State state = State.Guard;
        private CombatPhase phase = CombatPhase.Hide;
        private Vector3 home;
        private Vector3 investigatePoint;
        private Vector3 lastSeenPosition;
        private float lastSeenTime = -999f;
        private float phaseEndTime;
        private int ammo;
        private bool reloading;
        private float reloadEnd;
        private int shotsLeftInBurst;
        private float nextShot;
        private Vector3 shove;
        private float nextRetarget;
        private float nextGrenade;
        private bool retreated;
        private float lastHurt = -999f;
        private bool bitten; // цель — зомби, который грызёт: отбивается в упор, без пряток
        private float slowFactor = 1f;
        private float slowUntil;
        private float nextGuardMove;

        public RaiderData Data => data;
        public bool IsDead => state == State.Dead;

        /// <summary>В бою (заметил героя или подняли тревогу) — для сирены лагеря.</summary>
        public bool InCombat => state == State.Combat;

        /// <summary>Видит героя прямо сейчас (а не дерётся с зомби).</summary>
        public bool SeesHero { get; private set; }

        /// <summary>Темно, а в луч его фонаря герой не попал (обход, <see cref="Raid.TorchPatrol"/>): героя не видит, за зомби не гоняется, если не грызут, и своих не зовёт.</summary>
        public bool Blind { get; set; }

        private float Scale => data != null ? data.scale : 1f;
        /// <summary>Корень рейдера — в центре тела (как у зомби: baseOffset = scale), глаза чуть выше.</summary>
        private float EyeHeight => 0.6f * Scale;
        private CharacterVisual visual;
        private RaiderBody body;            // модель с оружием в руках; null — кубики
        private Vector3 grenadeTarget;

        // ---------- Жизненный цикл ----------

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (data != null)
            {
                health.Configure(data.maxHealth * RaidDanger.EnemyHealth, data.aimPriority);
                ammo = data.magazineSize;
                visual = CharacterVisual.Attach(gameObject, data.skin, Scale); // 3D-модель, если есть
                body = RaiderBody.Attach(visual, data);
                if (visual != null && body == null)
                {
                    visual.SetWeapon(data.heldWeapon);
                }
                SetupTrick();
            }
            if (aimLine != null)
            {
                aimLine.enabled = false;
            }
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            NoiseEvents.NoiseMade += OnNoise;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            NoiseEvents.NoiseMade -= OnNoise;
        }

        private void Start()
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            else
            {
                Debug.LogWarning("[RaiderAI] Нет NavMesh рядом с " + name, this);
            }
            home = transform.position;
            GameObject p = GameObject.FindWithTag("Player");
            player = p != null ? p.GetComponent<Health>() : null;
        }

        private void Update()
        {
            if (state == State.Dead || data == null || !agent.enabled || !agent.isOnNavMesh)
            {
                return;
            }
            if (GaveUp)
            {
                TickLeaving();
                return;
            }

            if (shove.sqrMagnitude > 0.0001f)
            {
                Vector3 step = shove * Mathf.Min(1f, Time.deltaTime * 14f);
                shove -= step;
                agent.Move(step);
            }
            if (slowFactor < 1f && Time.time >= slowUntil)
            {
                slowFactor = 1f;
            }

            if (reloading && Time.time >= reloadEnd)
            {
                reloading = false;
                ammo = data.magazineSize;
            }

            if (Time.time >= nextRetarget || (bitten && (target == null || !target.IsAlive)))
            {
                nextRetarget = Time.time + 0.5f;
                PickTarget();
            }

            TickOrders();
            bool sees = target != null && target.IsAlive && CanSee(target);
            SeesHero = sees && target == player;
            if (sees)
            {
                if (state != State.Combat)
                {
                    EnterCombat();
                }
                lastSeenTime = Time.time;
                lastSeenPosition = target.transform.position;
            }

            switch (state)
            {
                case State.Guard:
                    TickGuard();
                    break;
                case State.Investigate:
                    SetSpeed(data.runSpeed * 0.8f);
                    if (!agent.pathPending && agent.remainingDistance < 1.5f)
                    {
                        home = transform.position;
                        state = State.Guard;
                    }
                    break;
                case State.Combat:
                    TickCombat(sees);
                    break;
            }
            UpdateBody(sees);
        }

        /// <summary>Модель показывает то, что решил ИИ; на сам бой не влияет.</summary>
        private void UpdateBody(bool sees)
        {
            if (body == null)
            {
                return;
            }
            bool fights = state == State.Combat;
            bool hides = fights && phase == CombatPhase.Hide;
            bool aims = fights && target != null && (phase == CombatPhase.Aim || phase == CombatPhase.Fire) &&
                        (data.role != RaiderRole.Brawler || (sees && FlatDistance(target.transform.position) <= data.range));
            body.Set(fights, aims, hides, hides && retreated, target != null ? target.transform : null);
            if (hides && (agent.isStopped || (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)))
            {
                Face(lastSeenPosition); // сидит лицом к врагу, а не к кустам за спиной
            }
            if (body.TakeGrenade())
            {
                body.Dress(LaunchGrenade());
            }
        }

        // ---------- Пост и шум ----------

        private void TickGuard()
        {
            SetSpeed(data.walkSpeed);
            if (watch != null)
            {
                TickWatch();
                return;
            }
            if (Time.time >= nextGuardMove)
            {
                nextGuardMove = Time.time + Random.Range(3f, 7f);
                Vector2 offset = Random.insideUnitCircle * 4f;
                if (NavMesh.SamplePosition(home + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    agent.isStopped = false;
                    agent.SetDestination(hit.position);
                }
            }
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (state == State.Dead || state == State.Combat || data == null || GaveUp)
            {
                return;
            }
            if (Vector3.Distance(transform.position, position) > radius * data.hearingMultiplier * RaidDanger.EnemySenses * RaidConditions.EnemyHearing)
            {
                return;
            }
            investigatePoint = position;
            state = State.Investigate;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(SnapToNavMesh(position));
            }
        }

        /// <summary>Свои подняли тревогу: враг там-то.</summary>
        public void Alert(Vector3 enemyPosition)
        {
            if (state == State.Dead || state == State.Combat || GaveUp)
            {
                return;
            }
            lastSeenPosition = enemyPosition;
            lastSeenTime = Time.time;
            EnterCombat();
        }

        private void EnterCombat()
        {
            bool wasCalm = state != State.Combat;
            state = State.Combat;
            phase = CombatPhase.Hide;
            phaseEndTime = Time.time + Random.Range(0.2f, 0.8f); // секунда на реакцию
            agent.isStopped = false;
            if (wasCalm && !Blind)
            {
                AlertAllies();
            }
        }

        private void AlertAllies()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || h == health || !h.IsAlive || !h.TryGetComponent(out RaiderAI other))
                {
                    continue;
                }
                if (Vector3.Distance(other.transform.position, transform.position) < 22f)
                {
                    other.Alert(lastSeenPosition);
                }
            }
        }

        private void OnDamaged(float amount)
        {
            lastHurt = Time.time;
            if (state != State.Combat && state != State.Dead)
            {
                lastSeenPosition = player != null && !Blind ? player.transform.position : transform.position;
                lastSeenTime = Time.time;
                EnterCombat();
            }
        }

        // ---------- Выбор цели ----------

        private const float BiteReach = 2.8f;      // зомби так близко и рейдеру только что досталось — значит, грызёт он
        private const float BiteMemory = 2.5f;     // сколько секунд помнит укус
        private const float BiterLetGo = 4.5f;     // взялся за зомби — не бросает его, пока тот не отстал на столько

        /// <summary>Кто грызёт — тот и цель; иначе герой, если видно; иначе ближайший видимый зомби рядом (враждуют).</summary>
        private void PickTarget()
        {
            Health biter = FindBiter();
            bitten = biter != null;
            if (bitten)
            {
                bool turned = target != biter;
                target = biter;
                if (turned && state == State.Combat && phase != CombatPhase.MoveToFire)
                {
                    StopAim();
                    phase = CombatPhase.MoveToFire; // не досиживает в укрытии и не доцеливается в героя
                    phaseEndTime = Time.time + 1f;
                }
                return;
            }

            if (player != null && player.IsAlive && CanSee(player))
            {
                target = player;
                return;
            }

            Health best = null;
            float bestDistance = 14f;
            var all = Health.All;
            for (int i = 0; i < all.Count && !Blind; i++)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Enemy || h.GetComponent<RaiderAI>() != null)
                {
                    continue;
                }
                if (!h.TryGetComponent(out ZombieAI _) && (!h.TryGetComponent(out BossBase boss) || boss is BossSorvanets))
                {
                    continue; // манекены, кладки и т. п. — не цели, свой главарь — тоже
                }
                float d = FlatDistance(h.transform.position);
                if (d < bestDistance && CanSee(h))
                {
                    bestDistance = d;
                    best = h;
                }
            }
            target = best != null ? best : (player != null && player.IsAlive ? player : null);
        }

        /// <summary>Зомби, который грызёт рейдера (null — никто). Начал отбиваться — добивает его.</summary>
        private Health FindBiter()
        {
            if (target != null && target.IsAlive && target != player && Time.time - lastHurt < BiteMemory * 2f &&
                target.TryGetComponent(out ZombieAI _) && FlatDistance(target.transform.position) <= BiterLetGo * Scale && CanSee(target))
            {
                return target;
            }
            if (Time.time - lastHurt > BiteMemory)
            {
                return null;
            }
            Health best = null;
            float bestDistance = BiteReach * Scale;
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Enemy || !h.TryGetComponent(out ZombieAI _))
                {
                    continue;
                }
                float d = FlatDistance(h.transform.position);
                if (d < bestDistance && CanSee(h))
                {
                    bestDistance = d;
                    best = h;
                }
            }
            return best;
        }

        // ---------- Бой ----------

        private void TickCombat(bool sees)
        {
            if (target == null || !target.IsAlive)
            {
                StopAim();
                state = State.Guard;
                home = transform.position;
                return;
            }

            // Давно не видел — идёт проверять последнюю точку
            if (!sees && Time.time - lastSeenTime > 10f)
            {
                StopAim();
                investigatePoint = lastSeenPosition;
                state = State.Investigate;
                agent.isStopped = false;
                agent.SetDestination(SnapToNavMesh(lastSeenPosition));
                return;
            }

            // Раненый — один раз отходит в дальнее укрытие
            if (!retreated && health.Current <= health.Max * data.retreatHealthFraction)
            {
                retreated = true;
                StopAim();
                if (TryFindCover(lastSeenPosition, true, out Vector3 retreatPoint))
                {
                    MoveTo(retreatPoint, data.runSpeed);
                    phase = CombatPhase.Hide;
                    phaseEndTime = Time.time + 3f;
                    return;
                }
            }

            TryThrowGrenade(sees);

            if (TickTrick(sees))
            {
                return;
            }
            agent.updateRotation = true;

            if (data.role == RaiderRole.Brawler)
            {
                TickBrawler(sees);
                return;
            }

            switch (phase)
            {
                case CombatPhase.Hide:
                    if (Time.time < phaseEndTime || reloading)
                    {
                        return;
                    }
                    phase = CombatPhase.MoveToFire;
                    phaseEndTime = Time.time + 4f;
                    if (!sees || !InPreferredRange(target.transform.position))
                    {
                        if (TryFindFirePoint(target.transform.position, out Vector3 firePoint))
                        {
                            MoveTo(firePoint, data.runSpeed);
                        }
                        else
                        {
                            MoveTo(target.transform.position, data.runSpeed);
                        }
                    }
                    break;

                case CombatPhase.MoveToFire:
                    if (sees && (bitten || InPreferredRange(target.transform.position) || ArrivedOrStuck()))
                    {
                        agent.isStopped = true;
                        StartFiring();
                    }
                    else if (Time.time >= phaseEndTime || ArrivedOrStuck())
                    {
                        MoveTo(sees ? transform.position : lastSeenPosition, data.runSpeed);
                        phaseEndTime = Time.time + 3f;
                    }
                    break;

                case CombatPhase.Aim:
                    agent.isStopped = true;
                    Face(target.transform.position);
                    UpdateAimLine();
                    if (!sees)
                    {
                        StopAim();
                        GoHide();
                    }
                    else if (Time.time >= phaseEndTime)
                    {
                        StopAim();
                        phase = CombatPhase.Fire;
                        shotsLeftInBurst = 1;
                        nextShot = Time.time;
                    }
                    break;

                case CombatPhase.Fire:
                    agent.isStopped = true;
                    Face(target.transform.position);
                    if (!sees)
                    {
                        GoHide();
                        break;
                    }
                    if (Time.time >= nextShot && shotsLeftInBurst > 0 && ammo > 0)
                    {
                        Shoot();
                        shotsLeftInBurst--;
                        nextShot = Time.time + 1f / data.fireRate;
                    }
                    if (shotsLeftInBurst <= 0 || ammo <= 0)
                    {
                        GoHide();
                    }
                    break;
            }
        }

        private void TickBrawler(bool sees)
        {
            Vector3 targetPos = target.transform.position;
            float distance = FlatDistance(targetPos);
            if (reloading)
            {
                // Перезарядка — отходит за ближайшее укрытие, если рядом
                if (phase != CombatPhase.Hide && TryFindCover(targetPos, false, out Vector3 cover))
                {
                    MoveTo(cover, data.runSpeed);
                }
                phase = CombatPhase.Hide;
                return;
            }
            phase = CombatPhase.Fire;

            if (!sees || distance > data.range * 0.8f)
            {
                MoveTo(sees ? targetPos : lastSeenPosition, data.runSpeed);
                return;
            }

            if (distance > 3f)
            {
                MoveTo(targetPos, data.runSpeed);
            }
            else
            {
                agent.isStopped = true;
            }
            Face(targetPos);
            if (Time.time >= nextShot && ammo > 0)
            {
                Shoot();
                nextShot = Time.time + 1f / data.fireRate;
            }
            if (ammo <= 0)
            {
                StartReload();
            }
        }

        private void StartFiring()
        {
            if (data.aimTime > 0f)
            {
                phase = CombatPhase.Aim;
                phaseEndTime = Time.time + data.aimTime;
                if (aimLine != null)
                {
                    aimLine.enabled = true;
                }
                return;
            }
            phase = CombatPhase.Fire;
            shotsLeftInBurst = data.burstSize;
            nextShot = Time.time + 0.15f;
        }

        private void GoHide()
        {
            if (bitten && ammo > 0 && !reloading && target != null && target.IsAlive)
            {
                phase = CombatPhase.MoveToFire; // зомби вплотную — прятаться поздно, следующая очередь сразу
                phaseEndTime = Time.time + 1f;
                return;
            }
            phase = CombatPhase.Hide;
            phaseEndTime = Time.time + Random.Range(1f, 2.5f);
            if (ammo < Mathf.Max(1, data.magazineSize / 3))
            {
                StartReload();
            }
            if (TryFindCover(target != null ? target.transform.position : lastSeenPosition, false, out Vector3 cover))
            {
                MoveTo(cover, data.runSpeed);
            }
            else
            {
                agent.isStopped = true;
            }
        }

        private void StartReload()
        {
            if (reloading)
            {
                return;
            }
            reloading = true;
            reloadEnd = Time.time + data.reloadTime;
            if (body != null)
            {
                body.Reload(data.reloadTime);
            }
            else if (visual != null)
            {
                visual.Reload();
            }
        }

        private void Shoot()
        {
            ammo--;
            if (body != null)
            {
                body.Shoot();
            }
            else if (visual != null)
            {
                visual.Shoot();
            }
            Vector3 origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 0.2f * Scale + transform.forward * 0.6f;
            origin.y = Ballistics.BulletHeight; // как у героя: укрытия держат пули с обеих сторон
            Vector3 aim = target.transform.position;
            aim.y = origin.y;
            Vector3 dir = aim - origin;
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = transform.forward;
            }
            float half = data.spreadAngle * 0.5f * SpreadFactor;
            for (int i = 0; i < Mathf.Max(1, data.pellets); i++)
            {
                Vector3 shot = Quaternion.Euler(0f, Random.Range(-half, half), 0f) * dir;
                RaiderBullet.Fire(origin, shot, data.bulletSpeed, data.damage * RaidDanger.EnemyDamage, data.range, player, bulletMaterial,
                    body != null ? body.Muzzle : (Vector3?)null, transform.position);
            }
            NoiseEvents.Emit(transform.position, data.shotNoiseRadius); // стрельба стягивает зомби
            if (ammo <= 0)
            {
                StartReload();
            }
        }

        private void TryThrowGrenade(bool sees)
        {
            bool inSight = SapperThrows(sees);
            if (grenadePrefab == null || (sees && !inSight) || Time.time < nextGrenade || target != player)
            {
                return;
            }
            float hiddenFor = Time.time - lastSeenTime;
            if (!inSight && (hiddenFor < 2.5f || hiddenFor > 8f || FlatDistance(lastSeenPosition) > 16f || FlatDistance(lastSeenPosition) < 5f))
            {
                return;
            }
            nextGrenade = Time.time + data.grenadeCooldown;
            if (Random.value > data.grenadeChance)
            {
                return;
            }
            grenadeTarget = lastSeenPosition + Vector3.up * 0.15f;
            if (body != null)
            {
                body.Throw(); // граната вылетит из руки, когда закончится замах (UpdateBody)
                return;
            }
            if (visual != null)
            {
                visual.Throw();
            }
            LaunchGrenade();
        }

        /// <summary>Вылетает с высоты груди, даже если модель на колене: из руки ниже, и граната цепляла бы своё же укрытие.</summary>
        private GameObject LaunchGrenade()
        {
            Vector3 start = transform.position + Vector3.up * 0.5f * Scale + transform.forward * 0.4f;
            ThrownProjectile grenade = Instantiate(grenadePrefab, start, Quaternion.identity);
            grenade.DamageMultiplier *= RaidDanger.EnemyDamage;
            grenade.Launch(start, grenadeTarget, 1f);
            return grenade.gameObject;
        }

        // ---------- Укрытия и видимость ----------

        /// <summary>
        /// Укрытие: точка рядом, откуда линия на угрозу упирается в препятствие в 0.5–3 м.
        /// far — для отступления (подальше от угрозы).
        /// </summary>
        private bool TryFindCover(Vector3 threat, bool far, out Vector3 best)
        {
            best = Vector3.zero;
            float bestScore = float.MaxValue;
            Vector3 me = transform.position;
            float threatDistance = FlatDistance(threat);
            for (int i = 0; i < 20; i++)
            {
                float angle = i * 18f + Random.Range(-6f, 6f);
                float radius = far ? Random.Range(8f, 16f) : Random.Range(2.5f, 10f);
                Vector3 candidate = me + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    continue;
                }
                Vector3 p = hit.position;
                Vector3 toThreat = threat - p;
                toThreat.y = 0f;
                float candidateThreatDistance = toThreat.magnitude;
                if (candidateThreatDistance < 4f)
                {
                    continue;
                }
                if (far && candidateThreatDistance < threatDistance)
                {
                    continue;
                }
                if (!IsCovered(p, threat))
                {
                    continue;
                }
                float travel = (p - me).magnitude;
                float score = far ? -candidateThreatDistance + travel * 0.3f : travel;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return bestScore < float.MaxValue;
        }

        private bool IsCovered(Vector3 point, Vector3 threat)
        {
            Vector3 eye = point + Vector3.up * 1.1f; // point — на земле (NavMesh)
            Vector3 dir = new Vector3(threat.x, eye.y, threat.z) - eye;
            float distance = dir.magnitude;
            if (distance < 0.1f)
            {
                return false;
            }
            float blockAt = FirstObstacle(eye, dir / distance, Mathf.Min(3f, distance));
            return blockAt >= 0.4f && blockAt <= 3f;
        }

        /// <summary>Точка, откуда цель видно и дистанция подходящая.</summary>
        private bool TryFindFirePoint(Vector3 targetPos, out Vector3 best)
        {
            best = Vector3.zero;
            float bestTravel = float.MaxValue;
            Vector3 me = transform.position;
            for (int i = 0; i < 14; i++)
            {
                float angle = i * 25.7f + Random.Range(-8f, 8f);
                Vector3 candidate = me + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Random.Range(1.5f, 7f);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    continue;
                }
                Vector3 p = hit.position;
                Vector3 eyeAt = new Vector3(p.x, Ballistics.BulletHeight, p.z); // откуда полетят пули
                if (!InPreferredRange(targetPos, p) || !HasLineOfSight(eyeAt, new Vector3(targetPos.x, Ballistics.BulletHeight, targetPos.z)))
                {
                    continue;
                }
                float travel = (p - me).magnitude;
                if (travel < bestTravel)
                {
                    bestTravel = travel;
                    best = p;
                }
            }
            return bestTravel < float.MaxValue;
        }

        private bool CanSee(Health other)
        {
            if (other == null || data == null || Blind && other == player)
            {
                return false;
            }
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            Vector3 targetPoint = other.transform.position + Vector3.up * 0.3f;
            Vector3 to = targetPoint - eye;
            float distance = to.magnitude;
            if (distance > data.sightDistance * RaidDanger.EnemySenses * RaidConditions.EnemySight)
            {
                return false;
            }
            // В бою видит во все стороны (вертит головой), на посту — в секторе
            if (state != State.Combat)
            {
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > data.sightAngle * 0.5f && distance > 4f)
                {
                    return false;
                }
            }
            return HasLineOfSight(eye, targetPoint);
        }

        private bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float distance = dir.magnitude;
            if (distance < 0.1f)
            {
                return true;
            }
            return FirstObstacle(from, dir / distance, distance) < 0f;
        }

        /// <summary>Расстояние до первого «глухого» препятствия (стены, машины), или -1. Существа не мешают.</summary>
        private float FirstObstacle(Vector3 from, Vector3 dir, float maxDistance)
        {
            int count = Physics.RaycastNonAlloc(from, dir, losHits, maxDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = -1f;
            for (int i = 0; i < count; i++)
            {
                Collider c = losHits[i].collider;
                if (c.GetComponentInParent<Health>() != null)
                {
                    continue;
                }
                if (best < 0f || losHits[i].distance < best)
                {
                    best = losHits[i].distance;
                }
            }
            return best;
        }

        private bool InPreferredRange(Vector3 targetPos) => InPreferredRange(targetPos, transform.position);

        private bool InPreferredRange(Vector3 targetPos, Vector3 from)
        {
            Vector3 d = targetPos - from;
            d.y = 0f;
            float distance = d.magnitude;
            return distance >= data.preferredMinRange && distance <= data.preferredMaxRange && distance <= data.range;
        }

        // ---------- Движение ----------

        private void MoveTo(Vector3 point, float speed)
        {
            if (!agent.enabled || !agent.isOnNavMesh)
            {
                return;
            }
            SetSpeed(speed);
            agent.isStopped = false;
            agent.SetDestination(SnapToNavMesh(point));
        }

        private bool ArrivedOrStuck()
        {
            return !agent.pathPending && agent.remainingDistance < 0.8f;
        }

        /// <summary>Удар битой: отшатнуться и сбить прицел.</summary>
        public void Shove(Vector3 direction, float distance)
        {
            shove = direction * distance;
            nextShot = Mathf.Max(nextShot, Time.time + 0.45f);
            if (shield != null)
            {
                shield.Open(1.4f);
            }
        }

        private void SetSpeed(float speed)
        {
            agent.speed = speed * slowFactor * Raid.FloodWater.SpeedAt(transform.position);
        }

        private void Face(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), TurnSpeed * Time.deltaTime);
            }
        }

        private float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private static Vector3 SnapToNavMesh(Vector3 point)
        {
            return NavMesh.SamplePosition(point, out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : point;
        }

        private void UpdateAimLine()
        {
            if (aimLine == null || target == null)
            {
                return;
            }
            Vector3 from = body != null ? body.Muzzle
                : muzzle != null ? muzzle.position : transform.position + Vector3.up * 0.2f * Scale;
            Vector3 to = target.transform.position;
            aimLine.SetPosition(0, from);
            aimLine.SetPosition(1, to);
        }

        private void StopAim()
        {
            if (aimLine != null)
            {
                aimLine.enabled = false;
            }
        }

        // ---------- Урон, замедление, смерть ----------

        public float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            if (data == null || type != DamageType.Physical || armorPiercing)
            {
                return amount;
            }
            return amount * (1f - data.armor);
        }

        public void ApplySlow(float multiplier, float duration)
        {
            slowFactor = Mathf.Min(slowFactor, Mathf.Clamp(multiplier, 0.05f, 1f));
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }

        private void OnDied()
        {
            DropTrick();
            state = State.Dead;
            StopAim();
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

            if (data != null)
            {
                SurvivalLife.Player.RaidXp.ReportXp(data.xpReward);
                RaidStats.RecordRaiderKill(data.id);
            }
            // Угроза банды падает (база учтёт по возвращении). Чужая группировка банде не указ
            if (data == null || !data.ownArmy)
            {
                SurvivalLife.Save.GameSession.Instance?.RegisterRaiderKill();
            }

            bool falls = visual != null && visual.PlayDeath();
            if (body != null)
            {
                body.Die(target != null ? target.transform.position : lastSeenPosition);
                falls = true;
            }
            if (!falls)
            {
                transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
                transform.position = new Vector3(transform.position.x, 0.4f * Scale, transform.position.z);
            }
            EffectPool.Death(transform.position, Scale);
            Destroy(gameObject, 8f);
        }
    }
}
