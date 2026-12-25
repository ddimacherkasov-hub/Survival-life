using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Мясник — босс Мясокомбината. Тяжёлая броня (ZombieData.armor ~0.6): обычные пули почти не берут,
    /// бронебойные и взрывы — да.
    /// - Рывок: красная линия, потом несётся по ней. Врезался в колонну (<see cref="StunPillar"/>) — оглушён,
    ///   броня в оглушении не держит. Об стену — просто останавливается. Задел героя — урон и отбрасывание.
    ///   Жёстче (<see cref="BossDifficulty"/>): промахнулся — сразу рвётся ещё раз (в ярости и в бешенстве ещё по разу), линия видна каждый раз.
    /// - Крюк на цепи: линия, потом бросок; попал — подтягивает героя к себе. Кидает туда, куда герой бежит.
    /// - Тесак: удар по кругу перед собой.
    /// - Ярость (50% HP): зовёт Бегунов, потом подзывает ещё.
    /// </summary>
    public class BossButcher : BossBase
    {
        private enum ButcherAction
        {
            None,
            ChargeWindup,
            Charging,
            Stunned,
            HookWindup,
            CleaverWindup,
        }

        [Header("Рывок")]
        [SerializeField] private float chargeCooldown = 6f;
        [SerializeField] private float chargeMinRange = 6f;
        [SerializeField] private float chargeMaxLength = 22f;
        [SerializeField] private float chargeWindup = 0.9f;
        [SerializeField] private float chargeSpeed = 20f;
        [SerializeField] private float chargeDamage = 40f;
        [SerializeField] private float chargeKnockback = 16f;
        [SerializeField] private float stunDuration = 2f;
        [SerializeField] private GameObject stunIndicator;

        [Header("Крюк")]
        [SerializeField] private float hookCooldown = 8f;
        [SerializeField] private float hookMinRange = 5f;
        [SerializeField] private float hookMaxRange = 15f;
        [SerializeField] private float hookWindup = 0.7f;
        [SerializeField] private float hookWidth = 1.2f;
        [SerializeField] private float hookDamage = 12f;
        [SerializeField] private Material chainMaterial;
        [Tooltip("Props/boss_chain.fbx: цепь, крюк и звезда оглушения")]
        [SerializeField] private GameObject chainParts;

        [Header("Тесак")]
        [SerializeField] private float cleaverRange = 3.6f;
        [SerializeField] private float cleaverRadius = 2.8f;
        [SerializeField] private float cleaverWindup = 0.75f;
        [SerializeField] private float cleaverDamage = 35f;
        [SerializeField] private float cleaverCooldown = 1.8f;

        [Header("Ярость: Бегуны")]
        [SerializeField] private ZombieAI minionPrefab;
        [SerializeField] private int minionsOnEnrage = 4;
        [SerializeField] private int minionsPerCall = 2;
        [SerializeField] private float minionCallInterval = 25f;
        [SerializeField] private int maxMinionsAlive = 6;

        private readonly RaycastHit[] castHits = new RaycastHit[16];
        private readonly List<ZombieAI> minions = new List<ZombieAI>();

        private ButcherAction current = ButcherAction.None;
        private float actionEndTime;
        private Vector3 actionDirection;
        private Vector3 cleaverCenter;
        private float chargeTravelled;
        private float chargeLength;
        private bool chargeHitPlayer;
        private int chargesLeft;      // сколько рывков подряд ещё осталось
        private bool calledEarly;
        private float nextCharge;
        private float nextHook;
        private float nextCleaver;
        private float nextMinionCall;

        public bool IsStunned => current == ButcherAction.Stunned;

        protected override void Start()
        {
            base.Start();
            nextCharge = Time.time + 2f;
            nextHook = Time.time + 4f;
            DressStars();
            if (stunIndicator != null)
            {
                stunIndicator.SetActive(false);
            }
        }

        /// <summary>В оглушении броня не держит: обычные пули бьют как бронебойные.</summary>
        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            return base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind);
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            Visual?.Action("Roar", 1f); // рёв: руки и корпус, ноги идут дальше
            CallMinions(minionsOnEnrage + ExtraMinions);
            nextMinionCall = Time.time + minionCallInterval;
        }

        protected override void OnBossDied()
        {
            Visual?.SetFlag("Charge", false);
            Visual?.SetFlag("Stunned", false);
            if (stunIndicator != null)
            {
                stunIndicator.SetActive(false);
            }
        }

        protected override void TickAwake()
        {
            if (IsEnraged && Time.time >= nextMinionCall)
            {
                CallMinions(minionsPerCall + ExtraMinions);
                nextMinionCall = Time.time + minionCallInterval;
            }

            if (!calledEarly && ExtraMinions > 0 && health.Current <= health.Max * EarlyCallAt)
            {
                calledEarly = true;
                CallMinions(ExtraMinions + 1); // первые Бегуны — ещё до ярости
            }

            if (current == ButcherAction.Charging)
            {
                TickCharge();
                return;
            }

            if (current != ButcherAction.None)
            {
                StopMoving();
                if (current == ButcherAction.HookWindup || current == ButcherAction.ChargeWindup)
                {
                    FaceTowards(transform.position + actionDirection, 400f);
                }
                if (Time.time >= actionEndTime)
                {
                    FinishAction();
                }
                return;
            }

            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 targetPos = target.transform.position;
            float distance = FlatDistance(targetPos);
            FaceTowards(targetPos);

            if (distance <= cleaverRange && Time.time >= nextCleaver)
            {
                StartCleaver();
                return;
            }

            if (distance >= chargeMinRange && Time.time >= nextCharge && HasClearShot(targetPos, 3f))
            {
                chargesLeft = Hard != null && Hard.comboRepeats > 0 ? Hard.comboRepeats + (IsEnraged ? 1 : 0) + (IsFrenzied ? 1 : 0) : 0;
                StartCharge(targetPos, chargeWindup * (IsEnraged ? 0.8f : 1f));
                return;
            }

            if (distance >= hookMinRange && distance <= hookMaxRange && Time.time >= nextHook
                && HasClearShot(targetPos, distance))
            {
                Vector3 aim = LeadPoint(hookWindup);
                StartHook(aim, FlatDistance(aim));
                return;
            }

            if (distance > cleaverRange * 0.8f)
            {
                MoveTo(targetPos);
            }
            else
            {
                StopMoving();
            }
        }

        // ---------- Рывок ----------

        private const float EarlyCallAt = 0.8f;
        private const float HeroBody = 0.4f;
        private float ChargeReach => 0.75f * BodyScale + 0.6f; // задевает героя на таком расстоянии; полоса — столько же без тела героя

        private void StartCharge(Vector3 targetPos, float windup)
        {
            actionDirection = Flat(targetPos - transform.position);
            float obstacle = DistanceToObstacle(actionDirection, chargeMaxLength, out _);
            chargeLength = Mathf.Max(2f, obstacle);
            current = ButcherAction.ChargeWindup;
            actionEndTime = Time.time + windup;
            TelegraphMarker.SpawnLine(transform.position, actionDirection, chargeLength + 1f, (ChargeReach - HeroBody) * 2f,
                windup, telegraphMaterial);
            Visual?.Action("ChargeWindup", windup); // роет землю и пригибается — срывается ровно к концу линии
        }

        private void TickCharge()
        {
            float step = chargeSpeed * Time.deltaTime;
            float obstacle = DistanceToObstacle(actionDirection, step + 0.2f, out Collider hitCollider);

            // Задел героя — урон и отбрасывание вбок (один раз за рывок)
            if (!chargeHitPlayer && target != null && FlatDistance(target.transform.position) <= ChargeReach)
            {
                chargeHitPlayer = true;
                target.TakeDamage(Damage(chargeDamage));
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 away = Flat(target.transform.position - transform.position);
                    Vector3 side = Vector3.Cross(Vector3.up, actionDirection) * Mathf.Sign(Vector3.Dot(away,
                        Vector3.Cross(Vector3.up, actionDirection)) + 0.001f);
                    movement.AddImpulse((side + actionDirection).normalized * chargeKnockback);
                }
                IsometricCameraFollow.ShakeMain(0.35f, 0.3f);
            }

            if (hitCollider != null)
            {
                if (agent.enabled && agent.isOnNavMesh)
                {
                    agent.Move(actionDirection * Mathf.Max(0f, obstacle - 0.05f));
                }
                if (hitCollider.GetComponentInParent<StunPillar>() != null)
                {
                    BecomeStunned();
                }
                else
                {
                    EndCharge();
                }
                return;
            }

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(actionDirection * step);
            }
            chargeTravelled += step;
            if (chargeTravelled >= chargeLength)
            {
                EndCharge();
            }
        }

        private void EndCharge()
        {
            current = ButcherAction.None;
            Visual?.SetFlag("Charge", false);
            if (chargesLeft > 0 && !chargeHitPlayer && target != null && target.IsAlive
                && FlatDistance(target.transform.position) >= RepeatMinRange && HasClearShot(target.transform.position, 3f))
            {
                chargesLeft--;
                StartCharge(target.transform.position, Hard.comboWindup);
                return;
            }
            chargesLeft = 0;
            nextCharge = Time.time + chargeCooldown * CooldownMultiplier;
            nextCleaver = Time.time + 0.4f;
        }

        private const float RepeatMinRange = 4f;

        private void BecomeStunned()
        {
            chargesLeft = 0; // колонна прерывает серию
            current = ButcherAction.Stunned;
            actionEndTime = Time.time + stunDuration * (IsEnraged ? 0.75f : 1f);
            Visual?.SetFlag("Charge", false);
            Visual?.SetFlag("Stunned", true);
            if (stunIndicator != null)
            {
                stunIndicator.SetActive(true);
            }
            NoiseEvents.Emit(transform.position, 20f);
            IsometricCameraFollow.ShakeMain(0.5f, 0.5f);
        }

        // ---------- Крюк ----------

        private void StartHook(Vector3 targetPos, float distance)
        {
            actionDirection = Flat(targetPos - transform.position);
            chargeLength = Mathf.Min(hookMaxRange + 1f, distance + 2f);
            current = ButcherAction.HookWindup;
            actionEndTime = Time.time + hookWindup;
            TelegraphMarker.SpawnLine(transform.position, actionDirection, chargeLength, hookWidth, hookWindup,
                telegraphMaterial);
            Visual?.Action("Hook", hookWindup); // раскручивает цепь — бросок к концу линии
        }

        private void DoHook()
        {
            Vector3 origin = transform.position;
            float length = chargeLength;
            float obstacle = DistanceToObstacle(actionDirection, length, out _);
            length = Mathf.Min(length, obstacle);

            bool hit = false;
            if (target != null && target.IsAlive)
            {
                Vector3 toTarget = target.transform.position - origin;
                toTarget.y = 0f;
                float along = Vector3.Dot(toTarget, actionDirection);
                float across = (toTarget - actionDirection * along).magnitude;
                if (along > 0f && along <= length && across <= hookWidth * 0.5f + 0.45f)
                {
                    hit = true;
                    target.TakeDamage(Damage(hookDamage));
                    if (target.TryGetComponent(out PlayerMovement movement))
                    {
                        // Скорость, чтобы при затухании (25 м/с²) долететь почти до Мясника
                        float pullDistance = Mathf.Max(0f, along - 2.5f);
                        movement.AddImpulse(-actionDirection * Mathf.Sqrt(2f * 25f * pullDistance));
                    }
                    length = along;
                    nextCleaver = Time.time; // подтянул — сразу тесаком
                }
            }

            ShowChain(origin, actionDirection, length, hit);
            if (hit)
            {
                IsometricCameraFollow.ShakeMain(0.25f, 0.25f);
            }
        }

        private void ShowChain(Vector3 origin, Vector3 direction, float length, bool caught)
        {
            if (hookChain == null)
            {
                hookChain = HookChain.Create(chainParts, chainMaterial, hookMaxRange + 1f);
                if (hookChain == null)
                {
                    return;
                }
            }
            // С моделью цепь летит из руки, с кубиками — от пояса
            Transform hand = Visual != null && Visual.Animator != null && Visual.Animator.isHuman
                ? Visual.Animator.GetBoneTransform(HumanBodyBones.LeftHand)
                : null;
            Vector3 start = origin + Vector3.up * (0.6f * BodyScale);
            Vector3 end = origin + direction * length;
            end.y = target != null ? target.transform.position.y + 0.25f : start.y;
            hookChain.Throw(hand, start, end, caught && target != null ? target.transform : null);
        }

        private HookChain hookChain;

        private void OnDestroy()
        {
            if (hookChain != null)
            {
                Destroy(hookChain.gameObject);
            }
        }

        // ---------- Звёзды над оглушённым ----------

        /// <summary>Шарики над головой становятся звёздами.</summary>
        private void DressStars()
        {
            MeshFilter star = HookChain.FindPart(chainParts, "Star");
            if (star == null || stunIndicator == null)
            {
                return;
            }
            foreach (MeshFilter ball in stunIndicator.GetComponentsInChildren<MeshFilter>(true))
            {
                ball.sharedMesh = star.sharedMesh;
                starTurnInFile = star.transform.localRotation;
                ball.transform.localScale *= StarScale;
            }
        }

        private Quaternion starTurnInFile = Quaternion.identity; // модель в файле повёрнута
        private const float StarScale = 1.7f;
        private const float StarTurn = 200f; // градусов в секунду

        private void LateUpdate()
        {
            if (stunIndicator != null && stunIndicator.activeSelf)
            {
                Transform circle = stunIndicator.transform;
                circle.Rotate(0f, StarTurn * Time.deltaTime, 0f, Space.World);
                foreach (Transform star in circle)
                {
                    // Звезда кружит, но лицом всегда к камере и покачивается
                    star.rotation = Quaternion.LookRotation(IsometricForward()) *
                                    Quaternion.Euler(0f, 0f, 14f * Mathf.Sin(Time.time * 7f + star.GetSiblingIndex() * 2f)) * starTurnInFile;
                }
            }
        }

        private static Vector3 IsometricForward() => Camera.main != null ? Camera.main.transform.forward : Vector3.forward;

        // ---------- Тесак ----------

        private void StartCleaver()
        {
            current = ButcherAction.CleaverWindup;
            float windup = cleaverWindup * (IsEnraged ? 0.8f : 1f);
            actionEndTime = Time.time + windup;
            cleaverCenter = transform.position + transform.forward * (cleaverRadius * 0.7f);
            TelegraphMarker.Spawn(cleaverCenter, cleaverRadius, windup, telegraphMaterial);
            Visual?.Action("Cleaver", windup); // замах над плечом — тесак опускается к концу круга
        }

        private void DoCleaver()
        {
            if (target != null && target.IsAlive)
            {
                Vector3 d = Flat(target.transform.position - transform.position);
                Vector3 delta = target.transform.position - cleaverCenter;
                delta.y = 0f;
                if (delta.magnitude <= cleaverRadius)
                {
                    target.TakeDamage(Damage(cleaverDamage));
                    if (target.TryGetComponent(out PlayerMovement movement) && d.sqrMagnitude > 0.01f)
                    {
                        movement.AddImpulse(d * 7f);
                    }
                }
            }
            IsometricCameraFollow.ShakeMain(0.2f, 0.2f);
        }

        // ---------- Общее ----------

        private void FinishAction()
        {
            ButcherAction finished = current;
            current = ButcherAction.None;

            switch (finished)
            {
                case ButcherAction.ChargeWindup:
                    current = ButcherAction.Charging;
                    Visual?.SetFlag("Charge", true);
                    chargeTravelled = 0f;
                    chargeHitPlayer = false;
                    break;
                case ButcherAction.Stunned:
                    Visual?.SetFlag("Stunned", false);
                    if (stunIndicator != null)
                    {
                        stunIndicator.SetActive(false);
                    }
                    nextCharge = Time.time + chargeCooldown * CooldownMultiplier;
                    nextCleaver = Time.time + 0.5f;
                    break;
                case ButcherAction.HookWindup:
                    DoHook();
                    nextHook = Time.time + hookCooldown * CooldownMultiplier;
                    break;
                case ButcherAction.CleaverWindup:
                    DoCleaver();
                    nextCleaver = Time.time + cleaverCooldown * CooldownMultiplier;
                    break;
            }
        }

        private void CallMinions(int count)
        {
            if (minionPrefab == null)
            {
                return;
            }
            minions.RemoveAll(m => m == null || m.IsDead);
            int toSpawn = Mathf.Min(count, maxMinionsAlive + ExtraMinions - minions.Count);
            for (int i = 0; i < toSpawn; i++)
            {
                float angle = (360f / Mathf.Max(1, toSpawn)) * i + Random.Range(-20f, 20f);
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 4f;
                Vector3 position = transform.position + offset;
                position.y = 0f;
                ZombieAI minion = Instantiate(minionPrefab, position, Quaternion.identity);
                minions.Add(minion);
            }
            if (target != null)
            {
                NoiseEvents.Emit(target.transform.position, 40f); // бегут к герою
            }
            NoiseEvents.Emit(transform.position, 25f);
        }

        /// <summary>Нет ли стены/колонны между нами и точкой (на высоте корпуса).</summary>
        private bool HasClearShot(Vector3 point, float minFree)
        {
            Vector3 direction = Flat(point - transform.position);
            float distance = Mathf.Min(FlatDistance(point), chargeMaxLength);
            return DistanceToObstacle(direction, distance, out _) >= Mathf.Min(distance, minFree) - 0.01f;
        }

        /// <summary>
        /// Расстояние до препятствия по направлению (сфера размером с Мясника). Зомби, свои коллайдеры
        /// и герой (слой Ignore Raycast) не считаются.
        /// </summary>
        private float DistanceToObstacle(Vector3 direction, float maxDistance, out Collider hitCollider)
        {
            hitCollider = null;
            float radius = 0.55f * BodyScale;
            Vector3 origin = new Vector3(transform.position.x, radius + 0.45f, transform.position.z);
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, castHits, maxDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = maxDistance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = castHits[i];
                if (hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }
                Health h = hit.collider.GetComponentInParent<Health>();
                if (h != null)
                {
                    continue; // зомби/манекены не мешают
                }
                if (hit.distance <= 0f)
                {
                    continue; // уже внутри (стартовое пересечение) — не считаем
                }
                if (hit.distance < best)
                {
                    best = hit.distance;
                    hitCollider = hit.collider;
                }
            }
            return best;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
