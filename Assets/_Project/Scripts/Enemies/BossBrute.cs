using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Бугай — босс Автосвалки. Огромный и медленный.
    /// - Бросок обломков по дуге: красный круг на месте падения, урон по площади. В ярости — 3 обломка веером.
    /// - Топот, если герой рядом: замах (круг вокруг босса), потом урон + отбрасывание.
    /// - Удар рукой вплотную.
    /// - Слабость: попадания по ногам — повышенный урон (ZombieData.legshotBonus) и накопительное замедление.
    /// Ярость (50% HP): быстрее ходит и чаще атакует.
    /// </summary>
    public class BossBrute : BossBase
    {
        private enum BruteAction
        {
            None,
            StompWindup,
            ThrowWindup,
        }

        [Header("Бросок обломков")]
        [SerializeField] private float throwCooldown = 4.5f;
        [SerializeField] private float throwMinRange = 6f;
        [SerializeField] private float throwMaxRange = 22f;
        [SerializeField] private float throwWindup = 0.6f;
        [SerializeField] private float throwFlightTime = 1.1f;
        [SerializeField] private float throwRadius = 2.2f;
        [SerializeField] private float throwDamage = 28f;
        [SerializeField] private Material debrisMaterial;

        [Header("Топот")]
        [SerializeField] private float stompCooldown = 5f;
        [SerializeField] private float stompTriggerRange = 4.5f;
        [SerializeField] private float stompWindup = 1.1f;
        [SerializeField] private float stompRadius = 5f;
        [SerializeField] private float stompDamage = 30f;
        [SerializeField] private float stompKnockback = 14f;

        [Header("Слабые ноги")]
        [Tooltip("Каждое попадание по ногам умножает скорость на это значение")]
        [SerializeField] private float legshotSlowPerHit = 0.85f;
        [SerializeField] private float legshotSlowMin = 0.4f;
        [SerializeField] private float legshotSlowDuration = 2.5f;

        private BruteAction current = BruteAction.None;
        private float actionEndTime;
        private Vector3 throwTarget;
        private float nextThrow;
        private float nextStomp;
        private float nextMelee;

        protected override void Start()
        {
            base.Start();
            nextThrow = Time.time + 1.5f;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            health.DamagedDetailed += OnDamagedDetailed;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            health.DamagedDetailed -= OnDamagedDetailed;
        }

        private void OnDamagedDetailed(float amount, HitKind kind)
        {
            if (kind == HitKind.Legshot)
            {
                StackSlow(legshotSlowPerHit, legshotSlowMin, legshotSlowDuration);
            }
        }

        protected override void TickAwake()
        {
            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 targetPos = target.transform.position;
            float distance = FlatDistance(targetPos);

            // Идёт замах — стоим и ждём удара
            if (current != BruteAction.None)
            {
                StopMoving();
                if (current == BruteAction.ThrowWindup)
                {
                    FaceTowards(throwTarget);
                }
                if (Time.time >= actionEndTime)
                {
                    FinishAction();
                }
                return;
            }

            FaceTowards(targetPos);

            if (distance <= stompTriggerRange && Time.time >= nextStomp)
            {
                StartStomp();
                return;
            }

            if (distance >= throwMinRange && distance <= throwMaxRange && Time.time >= nextThrow)
            {
                StartThrow(targetPos);
                return;
            }

            float meleeRange = data != null ? data.attackRange : 2.5f;
            if (distance <= meleeRange)
            {
                StopMoving();
                if (Time.time >= nextMelee)
                {
                    target.TakeDamage(data != null ? data.attackDamage : 25f);
                    nextMelee = Time.time + (data != null ? data.attackCooldown : 1.6f) * CooldownMultiplier;
                }
                return;
            }

            MoveTo(targetPos);
        }

        private void StartStomp()
        {
            current = BruteAction.StompWindup;
            float windup = stompWindup * (IsEnraged ? 0.8f : 1f);
            actionEndTime = Time.time + windup;
            TelegraphMarker.Spawn(transform.position, stompRadius, windup, telegraphMaterial, transform);
        }

        private void StartThrow(Vector3 targetPos)
        {
            current = BruteAction.ThrowWindup;
            actionEndTime = Time.time + throwWindup;
            throwTarget = targetPos;
        }

        private void FinishAction()
        {
            BruteAction finished = current;
            current = BruteAction.None;

            if (finished == BruteAction.StompWindup)
            {
                DoStomp();
                nextStomp = Time.time + stompCooldown * CooldownMultiplier;
                nextMelee = Time.time + 0.6f;
            }
            else if (finished == BruteAction.ThrowWindup)
            {
                DoThrow();
                nextThrow = Time.time + throwCooldown * CooldownMultiplier;
            }
        }

        private void DoStomp()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Player)
                {
                    continue;
                }
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > stompRadius)
                {
                    continue;
                }

                h.TakeDamage(stompDamage);
                if (h.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 dir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                    movement.AddImpulse(dir * stompKnockback);
                }
            }

            NoiseEvents.Emit(transform.position, 18f);
            IsometricCameraFollow.ShakeMain(0.45f, 0.45f);
        }

        private void DoThrow()
        {
            Vector3 origin = transform.position + Vector3.up * 2.2f * BodyScale;
            int count = IsEnraged ? 3 : 1;
            Vector3 dir = throwTarget - transform.position;
            dir.y = 0f;
            float flight = throwFlightTime;

            for (int i = 0; i < count; i++)
            {
                Vector3 point = throwTarget;
                if (i > 0)
                {
                    // Веер: по бокам от героя
                    Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (i == 1 ? 3.2f : -3.2f);
                    point += side;
                }
                TelegraphMarker.Spawn(point, throwRadius, flight, telegraphMaterial);
                BossDebris.Launch(origin, point, flight, throwRadius, throwDamage, debrisMaterial, 0.9f);
            }
        }
    }
}
