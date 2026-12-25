using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Бугай — босс Автосвалки. Огромный и медленный.
    /// - Бросок обломков по дуге: красный круг на месте падения, урон по площади. В ярости — 3 обломка веером.
    ///   Жёстче (<see cref="BossDifficulty"/>): ещё один обломок летит туда, куда герой бежит.
    /// - Топот, если герой рядом: замах (круг вокруг босса), потом урон + отбрасывание. В ярости топает второй раз, шире.
    ///   Ещё жёстче: второй топот с начала боя, а раз в несколько секунд подбрасывает груду лома — сыплется кусок за куском.
    /// - Удар рукой вплотную.
    /// - Слабость: попадания по ногам — повышенный урон (ZombieData.legshotBonus) и накопительное замедление.
    /// Ярость (50% HP): быстрее ходит и чаще атакует.
    /// Модель (клипы Punch, Stomp, Throw) только показывает атаки: моменты урона и сам урон от неё не зависят.
    /// </summary>
    public class BossBrute : BossBase
    {
        private enum BruteAction
        {
            None,
            StompWindup,
            ThrowWindup,
            BarrageWindup,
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
        [Tooltip("Модель обломка (только вид, без коллайдеров); пусто — кубик")]
        [SerializeField] private GameObject debrisModel;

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
        private float stompNow;      // радиус этого топота
        private bool secondStomp;
        private Vector3 throwTarget;
        private float nextThrow;
        private float nextStomp;
        private float nextMelee;

        // Только вид: замах рукой, обломок в руках перед броском
        private const float PunchWindup = 0.45f;     // за сколько до удара начинать замах
        private const float MinPunchWindup = 0.12f;  // герой сам влетел в руку — замах почти без времени
        private const float PunchRecovery = 0.5f;    // промахнулся — новый замах не раньше
        private const float DebrisSize = 0.9f;
        private const float GrabAt = 0.36f;          // доля замаха броска, когда руки у земли
        private float punchHitTime = -10f;
        private float lastDistance;
        private float closingSpeed;
        private Transform heldDebris;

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
            DropHeldDebris();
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
            TrackClosing(distance);

            // Идёт замах — стоим и ждём удара
            if (current != BruteAction.None)
            {
                StopMoving();
                if (current != BruteAction.StompWindup)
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

            if (BarrageDue(throwMaxRange))
            {
                StartThrow(targetPos);
                current = BruteAction.BarrageWindup; // замах тот же, но летит целая груда
                return;
            }

            if (distance >= throwMinRange && distance <= throwMaxRange && Time.time >= nextThrow)
            {
                StartThrow(targetPos);
                return;
            }

            float meleeRange = data != null ? data.attackRange : 2.5f;
            ShowPunch(distance, meleeRange);
            if (distance <= meleeRange)
            {
                StopMoving();
                if (Time.time >= nextMelee)
                {
                    if (Time.time > punchHitTime + 0.1f)
                    {
                        StartPunch(MinPunchWindup); // замах не угадали — бьёт сразу
                    }
                    Visual?.ActionRate("Punch", PunchWindup);
                    target.TakeDamage(Damage(data != null ? data.attackDamage : 25f));
                    nextMelee = Time.time + (data != null ? data.attackCooldown : 1.6f) * CooldownMultiplier;
                }
                return;
            }

            MoveTo(targetPos);
        }

        private void StartStomp() => StartStomp(stompRadius, stompWindup * (IsEnraged ? 0.8f : 1f));

        private void StartStomp(float radius, float windup)
        {
            current = BruteAction.StompWindup;
            stompNow = radius;
            actionEndTime = Time.time + windup;
            TelegraphMarker.Spawn(transform.position, radius, windup, telegraphMaterial, transform, cracks: true);
            Visual?.Action("Stomp", windup); // ступня бьёт в землю, когда круг заполнился
        }

        private void StartThrow(Vector3 targetPos)
        {
            current = BruteAction.ThrowWindup;
            actionEndTime = Time.time + throwWindup;
            throwTarget = targetPos;
            Visual?.Action("Throw", throwWindup); // хватает с земли, поднимает над головой — отпускает к концу замаха
        }

        private void FinishAction()
        {
            BruteAction finished = current;
            current = BruteAction.None;

            if (finished == BruteAction.StompWindup)
            {
                DoStomp();
                if (Combos && !secondStomp && Hard.comboRadius > 0f)
                {
                    secondStomp = true;
                    StartStomp(stompRadius * Hard.comboRadius, Hard.comboWindup); // круг шире: отбежал чуть-чуть — не хватит
                    return;
                }
                secondStomp = false;
                nextStomp = Time.time + stompCooldown * CooldownMultiplier;
                nextMelee = Time.time + 0.6f;
            }
            else if (finished == BruteAction.ThrowWindup)
            {
                DoThrow();
                nextThrow = Time.time + throwCooldown * CooldownMultiplier;
            }
            else if (finished == BruteAction.BarrageWindup)
            {
                DropHeldDebris();
                StartBarrage();
                nextThrow = Mathf.Max(nextThrow, Time.time + 2f);
            }
        }

        /// <summary>Кусок лома из подброшенной груды.</summary>
        protected override void BarrageShot(Vector3 point) =>
            BarrageDebris(transform.position + Vector3.up * 2.6f * BodyScale, point, debrisMaterial, debrisModel, DebrisSize * 0.8f);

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
                if (d.magnitude > stompNow)
                {
                    continue;
                }

                h.TakeDamage(Damage(stompDamage));
                if (h.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 dir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                    movement.AddImpulse(dir * stompKnockback);
                }
            }

            TelegraphMarker.SpawnCracks(transform.position, stompNow, 2.2f, telegraphMaterial);
            EffectPool.Stomp(transform.position, stompNow);
            NoiseEvents.Emit(transform.position, 18f);
            IsometricCameraFollow.ShakeMain(0.45f, 0.45f);
        }

        private void DoThrow()
        {
            // С моделью обломок летит из рук, с кубиками — от макушки. Точка и время падения те же
            Vector3 origin = heldDebris != null
                ? heldDebris.position
                : transform.position + Vector3.up * 2.2f * BodyScale;
            Quaternion? held = heldDebris != null ? heldDebris.rotation : null;
            DropHeldDebris();
            int count = IsEnraged ? 3 : 1;
            Vector3 dir = throwTarget - transform.position;
            dir.y = 0f;
            float flight = throwFlightTime;

            int extra = target != null ? ExtraShots : 0;
            for (int i = 0; i < count + extra; i++)
            {
                Vector3 point = throwTarget;
                if (i >= count)
                {
                    // На опережение: бежишь прямо — попадёт, свернул — мимо
                    point = LeadPoint(flight * (1f + 0.5f * (i - count)));
                    if ((point - throwTarget).sqrMagnitude < 1f)
                    {
                        continue; // герой стоит — второй в ту же точку не нужен
                    }
                }
                else if (i > 0)
                {
                    // Веер: по бокам от героя
                    Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (i == 1 ? 3.2f : -3.2f);
                    point += side;
                }
                TelegraphMarker.Spawn(point, throwRadius, flight, telegraphMaterial);
                BossDebris.Launch(origin, point, flight, throwRadius, Damage(throwDamage), debrisMaterial, DebrisSize,
                    model: debrisModel, rotation: held);
            }
        }

        // ---------- Вид атак (3D-модель) ----------

        private void TrackClosing(float distance)
        {
            if (Time.deltaTime > 0f)
            {
                float now = (lastDistance - distance) / Time.deltaTime;
                closingSpeed = Mathf.Lerp(closingSpeed, Mathf.Clamp(now, -10f, 10f), 0.3f);
            }
            lastDistance = distance;
        }

        /// <summary>
        /// Удар рукой в игре без предупреждения. Чтобы рука долетала к самому урону, замах начинаем заранее: когда до
        /// удара (перезарядка и сближение) осталось меньше <see cref="PunchWindup"/>. Герой отошёл — рука бьёт мимо.
        /// </summary>
        private void ShowPunch(float distance, float meleeRange)
        {
            if (Visual == null || Time.time < punchHitTime)
            {
                return;
            }
            float gap = distance - meleeRange;
            float reach = gap <= 0f ? 0f : closingSpeed > 0.1f ? gap / closingSpeed : float.MaxValue;
            float hitIn = Mathf.Max(reach, nextMelee - Time.time);
            if (hitIn > PunchWindup || Time.time + hitIn >= nextStomp || Time.time < punchHitTime + PunchRecovery)
            {
                return; // рано, или раньше удара начнётся топот, или рука ещё не вернулась
            }
            StartPunch(Mathf.Max(hitIn, MinPunchWindup));
        }

        private void StartPunch(float windup)
        {
            punchHitTime = Time.time + windup;
            Visual?.Action("Punch", windup);
        }

        /// <summary>Обломок в руках: появляется, когда руки у земли, и едет с кистями до броска.</summary>
        private void LateUpdate()
        {
            if ((current != BruteAction.ThrowWindup && current != BruteAction.BarrageWindup) || Visual == null || IsDead)
            {
                DropHeldDebris();
                return;
            }
            Animator animator = Visual.Animator;
            if (animator == null || !animator.isHuman || Time.time < actionEndTime - throwWindup * (1f - GrabAt))
            {
                return;
            }
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (left == null || right == null)
            {
                return;
            }
            // Обломок зажат между ладонями: середина ладоней дальше запястий, бока обломка (ось Z) — к ладоням
            Vector3 palms = ((left.position - left.parent.position).normalized +
                             (right.position - right.parent.position).normalized) * (0.075f * BodyScale);
            Vector3 position = (left.position + right.position) * 0.5f + palms;
            if (heldDebris == null)
            {
                heldDebris = BossDebris.CreateChunk(position, debrisMaterial, DebrisSize, debrisModel).transform;
            }
            heldDebris.SetPositionAndRotation(position, Quaternion.LookRotation(right.position - left.position, palms));
        }

        private void DropHeldDebris()
        {
            if (heldDebris != null)
            {
                Destroy(heldDebris.gameObject);
                heldDebris = null;
            }
        }
    }
}
