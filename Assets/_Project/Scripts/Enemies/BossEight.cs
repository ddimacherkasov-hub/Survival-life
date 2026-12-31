using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Восьмой — последний босс, Научный комплекс (Docs/05_Roadmap/Science_Complex_Plan.md). Ползёт, туша поворачивается
    /// медленно, движение — <see cref="CrawlBody"/>. Пока умеет два удара, головы и колбы — следующий шаг плана:
    /// - Хлыст: щупальца дугой перед мордой. Спасает шаг назад или за спину.
    /// - Рывок: поджался и замолчал, потом бросок на животе по красной полосе. Врезался в колонну
    ///   (<see cref="StunPillar"/>) — оглушён, броня не держит, урон в полтора раза.
    /// </summary>
    public class BossEight : BossBase
    {
        private enum EightAction { None, WhipWindup, WhipRest, LungeWindup, Lunging, LungeRest, RoarWindup, Stunned }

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

        [Header("Оглушение")]
        [SerializeField] private float stunSeconds = 3f;
        [SerializeField] private float stunnedMultiplier = 1.5f;

        [Header("Рёв")]
        [SerializeField] private float roarWindup = 1f;

        private const float HeroBody = 0.35f;
        /// <summary>Морда выступает вперёд настолько: у колонны тормозит она, а не середина туши.</summary>
        private const float Muzzle = 1.2f;
        private const float LungeRoom = 3f;

        private CrawlBody body;
        private EightAction current;
        private float actionEnd, nextWhip, nextLunge, travelled, whipFrom = 1f;
        private Vector3 direction, aimPoint;
        private bool hitHero, roarDue;

        public override bool IsStunned => current == EightAction.Stunned;
        /// <summary>Для проверок: что делает сейчас.</summary>
        public string Doing => current.ToString();
        public CrawlBody Body => body;

        protected override void Awake()
        {
            base.Awake();
            body = CrawlBody.Take(gameObject);
        }

        protected override void Start()
        {
            base.Start();
            agent.updateRotation = false; // поворачиваем сами: туша не вертится на месте
            nextLunge = Time.time + 4f;
            Awakened += () => Begin(EightAction.RoarWindup, roarWindup, CrawlBody.Move.Roar);
        }

        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind) =>
            base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind) * (IsStunned ? stunnedMultiplier : 1f);

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true;
        }

        protected override void OnBossDied() => body?.Act(CrawlBody.Move.Dead, 1f);

        private void Begin(EightAction action, float seconds, CrawlBody.Move? move = null, float from = 1f)
        {
            current = action;
            actionEnd = Time.time + seconds;
            if (move.HasValue && body != null)
            {
                body.Act(move.Value, seconds, from);
            }
        }

        protected override void TickAwake()
        {
            body?.LookAt(target != null && !IsStunned ? target.transform.position : (Vector3?)null);
            if (current == EightAction.Lunging)
            {
                TickLunge();
                return;
            }
            if (current != EightAction.None)
            {
                StopMoving();
                if (current == EightAction.LungeWindup)
                {
                    FaceTowards(transform.position + direction, 260f);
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
            if (roarDue)
            {
                roarDue = false;
                IsometricCameraFollow.ShakeMain(0.35f, 0.7f);
                NoiseEvents.Emit(transform.position, 30f);
                Begin(EightAction.RoarWindup, roarWindup, CrawlBody.Move.Roar);
            }
            else if (distance <= whipRange && off < 50f && Time.time >= nextWhip)
            {
                StartWhip(hero);
            }
            else if (distance >= lungeMinRange && off < 25f && Time.time >= nextLunge && TryLunge())
            {
            }
            else
            {
                FaceTowards(hero, turn);
                // Пока смотрит в сторону, почти не ползёт: сначала развернуть тушу
                if (distance > whipRange * 0.7f && off < 70f)
                {
                    agent.speed *= Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(20f, 70f, off));
                    MoveTo(hero);
                }
                else
                {
                    StopMoving();
                }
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
                    NoiseEvents.Emit(transform.position, 18f);
                    return;
                case EightAction.Stunned:
                    nextWhip = Time.time + 0.8f;
                    body?.Act(CrawlBody.Move.Crawl, 1f);
                    break;
            }
            current = EightAction.None;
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

        // ---------- Рывок ----------

        /// <summary>Сколько метров можно пролететь, пока морда не упрётся.</summary>
        private float FreeWay(float distance, out Collider wall) => Mathf.Max(0f, DistanceToObstacle(direction, distance + Muzzle, out wall) - Muzzle);

        private bool TryLunge()
        {
            direction = Flat(LeadPoint(lungeWindup * 0.6f) - transform.position);
            float length = FreeWay(lungeLength, out _);
            if (length < LungeRoom)
            {
                nextLunge = Time.time + 1f; // у самой стены не бросается
                return false;
            }
            float windup = lungeWindup * (IsEnraged ? 0.85f : 1f);
            TelegraphMarker.SpawnLine(transform.position, direction, length + 1.5f, (lungeReach - HeroBody) * 2f, windup, telegraphMaterial);
            Begin(EightAction.LungeWindup, windup, CrawlBody.Move.Tuck);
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
            if (wall != null && wall.GetComponentInParent<StunPillar>() != null)
            {
                IsometricCameraFollow.ShakeMain(0.5f, 0.4f);
                NoiseEvents.Emit(transform.position, 25f);
                nextLunge = Time.time + lungeCooldown * CooldownMultiplier;
                Begin(EightAction.Stunned, stunSeconds, CrawlBody.Move.Stunned);
            }
            else if (wall != null || travelled >= lungeLength || Time.time >= actionEnd)
            {
                nextLunge = Time.time + lungeCooldown * CooldownMultiplier;
                Begin(EightAction.LungeRest, lungeRest, CrawlBody.Move.Crawl);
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
            if (target.TryGetComponent(out PlayerMovement movement))
            {
                movement.AddImpulse(Flat(way) * power);
            }
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
