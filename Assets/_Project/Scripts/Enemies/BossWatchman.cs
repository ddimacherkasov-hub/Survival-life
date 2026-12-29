using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Вахтёр — босс Промышленного района, стоит в литейном цехе. Бывший охранник завода: противогаз и раздутая правая рука в гнойниках.
    /// - Удар правой: круг перед собой, отбрасывает. В ярости бьёт второй раз туда, куда герой отскочил, и рука лопается — лужа.
    /// - Гнойники: срывает с руки и кидает по дуге (красные круги), на месте падения — ядовитая лужа. Старые лужи пропадают,
    ///   больше <see cref="maxPuddles"/> сразу не бывает: бегать всегда есть где. Жёсткий бой: сыплет их подряд.
    /// - Рывок: красная линия. Врезался в колонну или ковш (<see cref="StunPillar"/>) — оглушён, броня не держит.
    /// - Ярость: ревёт на весь цех — круг вокруг него обдаёт ядом, со сторон приходят рабочие. Потом ревёт ещё.
    /// Яд его не берёт, огонь жжёт сильнее (ZombieData.acidMultiplier, fireMultiplier).
    /// Модель только показывает атаки: моменты и урон — отсюда.
    /// </summary>
    public class BossWatchman : BossBase
    {
        private enum WatchmanAction
        {
            None,
            PunchWindup,
            ThrowWindup,
            BarrageWindup,
            ChargeWindup,
            Charging,
            Stunned,
            RoarWindup,
        }

        [Header("Удар правой")]
        [SerializeField] private float punchRange = 3.4f;
        [SerializeField] private float punchRadius = 2.7f;
        [SerializeField] private float punchWindup = 0.8f;
        [SerializeField] private float punchDamage = 32f;
        [SerializeField] private float punchKnockback = 11f;
        [SerializeField] private float punchCooldown = 1.9f;

        [Header("Гнойники")]
        [SerializeField] private float throwCooldown = 5.5f;
        [SerializeField] private float throwMinRange = 4.5f;
        [SerializeField] private float throwMaxRange = 20f;
        [SerializeField] private float throwWindup = 0.7f;
        [SerializeField] private float throwFlight = 1.15f;
        [SerializeField] private float throwDamage = 14f;
        [SerializeField] private float throwSpread = 3.6f;
        [SerializeField] private float puddleRadius = 2.3f;
        [SerializeField] private float puddleDuration = 8f;
        [SerializeField] private float puddleDps = 7f;
        [Range(0.05f, 1f)] [SerializeField] private float puddleSlow = 0.65f;
        [Tooltip("Больше луж сразу не бывает: самая старая высыхает")]
        [SerializeField] private int maxPuddles = 7;
        [SerializeField] private Material blobMaterial;
        [SerializeField] private Material hazardMaterial;

        [Header("Рывок")]
        [SerializeField] private float chargeCooldown = 9f;
        [SerializeField] private float chargeMinRange = 6f;
        [SerializeField] private float chargeMaxLength = 20f;
        [SerializeField] private float chargeWindup = 1f;
        [SerializeField] private float chargeSpeed = 17f;
        [SerializeField] private float chargeDamage = 34f;
        [SerializeField] private float chargeKnockback = 15f;
        [SerializeField] private float stunDuration = 2.6f;
        [SerializeField] private GameObject stunIndicator;
        [Tooltip("Props/boss_chain.fbx: звезда оглушения")]
        [SerializeField] private GameObject starParts;

        [Header("Рёв в ярости")]
        [SerializeField] private float roarWindup = 1.3f;
        [SerializeField] private float roarRadius = 6f;
        [SerializeField] private float roarDamage = 20f;
        [SerializeField] private float roarKnockback = 13f;
        [SerializeField] private float roarInterval = 24f;
        [SerializeField] private ZombieAI minionPrefab;
        [Tooltip("Откуда приходят рабочие (точки у ворот цеха); пусто — рядом с ним")]
        [SerializeField] private Vector3[] minionPoints = new Vector3[0];
        [SerializeField] private int minionsPerRoar = 2;
        [SerializeField] private int maxMinionsAlive = 5;

        private const float HeroBody = 0.4f;
        private const float BlobSize = 0.65f;

        private readonly List<ZombieAI> minions = new List<ZombieAI>();
        private readonly List<GameObject> puddles = new List<GameObject>();
        private readonly Collider[] around = new Collider[16];
        private WatchmanAction current = WatchmanAction.None;
        private float actionEndTime;
        private Vector3 actionDirection;
        private Vector3 aimPoint;
        private bool secondPunch;
        private float chargeTravelled;
        private float chargeLength;
        private bool chargeHitPlayer;
        private bool roarDue;
        private float nextPunch;
        private float nextThrow;
        private float nextCharge;
        private float nextRoar;
        private int minionTurn;

        public override bool IsStunned => current == WatchmanAction.Stunned;

        private float ChargeReach => 0.75f * BodyScale + 0.6f; // задевает героя на таком расстоянии; полоса — столько же без тела героя

        protected override void Start()
        {
            base.Start();
            StunStars.Attach(stunIndicator, starParts);
            ShowStun(false);
        }

        /// <summary>В оглушении броня не держит: обычные пули бьют как бронебойные.</summary>
        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind) =>
            base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind);

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true; // заревёт, как только закончит начатое
        }

        protected override void OnBossDied()
        {
            Visual?.SetFlag("Charge", false);
            ShowStun(false);
            foreach (GameObject puddle in puddles)
            {
                if (puddle != null)
                {
                    Destroy(puddle); // бой окончен: за добычей идут по сухому
                }
            }
        }

        protected override void TickAwake()
        {
            if (current == WatchmanAction.Charging)
            {
                TickCharge();
                return;
            }
            if (current != WatchmanAction.None)
            {
                StopMoving();
                if (current == WatchmanAction.ThrowWindup || current == WatchmanAction.BarrageWindup)
                {
                    FaceTowards(aimPoint);
                }
                else if (current == WatchmanAction.ChargeWindup || current == WatchmanAction.PunchWindup)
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

            Vector3 hero = target.transform.position;
            float distance = FlatDistance(hero);
            FaceTowards(hero);

            if (roarDue || IsEnraged && Time.time >= nextRoar)
            {
                StartRoar();
            }
            else if (distance <= punchRange && Time.time >= nextPunch)
            {
                StartPunch(punchWindup * (IsEnraged ? 0.85f : 1f));
            }
            else if (BarrageDue(throwMaxRange))
            {
                StartThrow(hero, WatchmanAction.BarrageWindup);
            }
            else if (distance >= chargeMinRange && Time.time >= nextCharge && ClearRun(hero))
            {
                StartCharge(hero);
            }
            else if (distance >= throwMinRange && distance <= throwMaxRange && Time.time >= nextThrow)
            {
                StartThrow(hero, WatchmanAction.ThrowWindup);
            }
            else if (distance > punchRange * 0.8f)
            {
                MoveTo(hero);
            }
            else
            {
                StopMoving();
            }
        }

        private void Begin(WatchmanAction action, float seconds)
        {
            current = action;
            actionEndTime = Time.time + seconds;
        }

        private void FinishAction()
        {
            WatchmanAction finished = current;
            current = WatchmanAction.None;
            switch (finished)
            {
                case WatchmanAction.PunchWindup:
                    DoPunch();
                    break;
                case WatchmanAction.ThrowWindup:
                    ThrowBlobs();
                    nextThrow = Time.time + throwCooldown * CooldownMultiplier;
                    break;
                case WatchmanAction.BarrageWindup:
                    StartBarrage();
                    nextThrow = Mathf.Max(nextThrow, Time.time + 3f);
                    break;
                case WatchmanAction.ChargeWindup:
                    current = WatchmanAction.Charging;
                    Visual?.SetFlag("Charge", true);
                    chargeTravelled = 0f;
                    chargeHitPlayer = false;
                    break;
                case WatchmanAction.Stunned:
                    ShowStun(false);
                    nextCharge = Time.time + chargeCooldown * CooldownMultiplier;
                    nextPunch = Time.time + 0.5f;
                    break;
                case WatchmanAction.RoarWindup:
                    DoRoar();
                    break;
            }
        }

        // ---------- Удар правой ----------

        private void StartPunch(float windup)
        {
            actionDirection = Flat(target.transform.position - transform.position);
            aimPoint = transform.position + actionDirection * (punchRadius * 0.75f);
            Begin(WatchmanAction.PunchWindup, windup);
            TelegraphMarker.Spawn(aimPoint, punchRadius, windup, telegraphMaterial);
            Visual?.Action("Punch", windup); // кулак доходит до земли к концу круга
        }

        private void DoPunch()
        {
            Strike(aimPoint, punchRadius, Damage(punchDamage), punchKnockback, DamageType.Physical);
            EffectPool.Stomp(aimPoint, punchRadius * 0.6f);
            NoiseEvents.Emit(aimPoint, 14f);
            IsometricCameraFollow.ShakeMain(0.3f, 0.25f);
            if (Combos && !secondPunch && target != null && target.IsAlive && FlatDistance(target.transform.position) <= punchRange * 1.6f)
            {
                secondPunch = true;
                StartPunch(Hard.comboWindup); // шагнул следом и бьёт ещё раз
                return;
            }
            if (IsEnraged)
            {
                SpawnPuddle(aimPoint, puddleRadius * 0.8f, puddleDuration * 0.6f); // рука лопнула об пол
            }
            secondPunch = false;
            nextPunch = Time.time + punchCooldown * CooldownMultiplier;
        }

        private void Strike(Vector3 center, float radius, float damage, float knockback, DamageType type)
        {
            if (target == null || !target.IsAlive)
            {
                return;
            }
            Vector3 d = target.transform.position - center;
            d.y = 0f;
            if (d.magnitude > radius)
            {
                return;
            }
            DamageCalc.Apply(target, damage, type);
            if (target.TryGetComponent(out PlayerMovement movement))
            {
                movement.AddImpulse(Flat(target.transform.position - transform.position) * knockback);
            }
        }

        // ---------- Гнойники ----------

        private void StartThrow(Vector3 hero, WatchmanAction action)
        {
            aimPoint = hero;
            Begin(action, throwWindup);
            Visual?.Action("Throw", throwWindup);
        }

        /// <summary>Откуда летит: правая ладонь модели, без модели — от плеча.</summary>
        private Vector3 ThrowHand
        {
            get
            {
                Animator animator = Visual != null ? Visual.Animator : null;
                Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
                return hand != null ? hand.position : transform.position + Vector3.up * (0.5f * BodyScale);
            }
        }

        private void ThrowBlobs()
        {
            Vector3 origin = ThrowHand;
            EffectPool.AcidSplash(origin, 0.6f);
            Vector3 side = Vector3.Cross(Vector3.up, Flat(aimPoint - transform.position)) * throwSpread;
            Lob(origin, aimPoint);
            if (IsEnraged)
            {
                Lob(origin, aimPoint + side);
                Lob(origin, aimPoint - side);
            }
            for (int i = 0; i < ExtraShots && target != null; i++)
            {
                Vector3 ahead = LeadPoint(throwFlight * (1f + 0.4f * i));
                if ((ahead - aimPoint).sqrMagnitude > 2f)
                {
                    Lob(origin, ahead); // туда, куда герой бежит; стоит — хватит и первого
                }
            }
        }

        private void Lob(Vector3 origin, Vector3 point)
        {
            TelegraphMarker.Spawn(point, puddleRadius, throwFlight, telegraphMaterial);
            BossDebris.Launch(origin, point, throwFlight, puddleRadius, Damage(throwDamage), blobMaterial, BlobSize,
                landed => SpawnPuddle(landed, puddleRadius, puddleDuration), Resources.Load<GameObject>(EffectPool.AcidGlobPath));
        }

        /// <summary>Гнойник из серии: лужа после него маленькая и ненадолго.</summary>
        protected override void BarrageShot(Vector3 point) =>
            BarrageDebris(ThrowHand, point, blobMaterial, Resources.Load<GameObject>(EffectPool.AcidGlobPath), BlobSize,
                landed => SpawnPuddle(landed, puddleRadius * 0.65f, 3f));

        private static float FlatBetween(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private void SpawnPuddle(Vector3 position, float radius, float duration)
        {
            if (IsDead)
            {
                return; // последний гнойник упал уже после боя
            }
            // Упал туда же — лужа обновилась: две на одном месте вдвое сильнее не жгут
            GameObject same = puddles.Find(p => p != null && FlatBetween(p.transform.position, position) < radius * 0.7f);
            if (same != null)
            {
                Destroy(same);
                puddles.Remove(same);
            }
            puddles.RemoveAll(p => p == null);
            if (puddles.Count >= maxPuddles)
            {
                Destroy(puddles[0]);
                puddles.RemoveAt(0);
            }
            var zone = new GameObject("WatchmanPuddle");
            zone.transform.position = new Vector3(position.x, 0f, position.z);
            zone.AddComponent<HazardZone>().Setup(radius, duration, Damage(puddleDps), puddleSlow, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), DamageType.Acid);
            puddles.Add(zone);
        }

        // ---------- Рывок ----------

        private bool ClearRun(Vector3 point)
        {
            float distance = Mathf.Min(FlatDistance(point), chargeMaxLength);
            Vector3 way = Flat(point - transform.position);
            return !Leaning(way) && DistanceToObstacle(way, distance, out _) >= distance - 1.5f;
        }

        /// <summary>Уже упёрся во что-то с этой стороны (стоит вплотную к конвейеру): разбежаться не выйдет.</summary>
        private bool Leaning(Vector3 way)
        {
            float radius = 0.5f * BodyScale;
            Vector3 front = new Vector3(transform.position.x, radius + 0.5f, transform.position.z) + way * (radius * 0.9f);
            int count = Physics.OverlapSphereNonAlloc(front, radius, around, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (around[i].GetComponentInParent<Health>() == null)
                {
                    return true;
                }
            }
            return false;
        }

        private void StartCharge(Vector3 hero)
        {
            actionDirection = Flat(hero - transform.position);
            chargeLength = Mathf.Max(2f, DistanceToObstacle(actionDirection, chargeMaxLength, out _));
            float windup = chargeWindup * (IsEnraged ? 0.85f : 1f);
            Begin(WatchmanAction.ChargeWindup, windup);
            TelegraphMarker.SpawnLine(transform.position, actionDirection, chargeLength + 1f, (ChargeReach - HeroBody) * 2f, windup, telegraphMaterial);
            Visual?.Action("ChargeWindup", windup);
        }

        private void TickCharge()
        {
            float step = chargeSpeed * Time.deltaTime;
            float free = DistanceToObstacle(actionDirection, step + 0.2f, out Collider wall);
            if (!chargeHitPlayer && target != null && target.IsAlive && FlatDistance(target.transform.position) <= ChargeReach)
            {
                chargeHitPlayer = true;
                target.TakeDamage(Damage(chargeDamage));
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    // Сбивает вбок, а не тащит перед собой
                    Vector3 side = Vector3.Cross(Vector3.up, actionDirection);
                    side *= Vector3.Dot(target.transform.position - transform.position, side) < 0f ? -1f : 1f;
                    movement.AddImpulse((side + actionDirection).normalized * chargeKnockback);
                }
                IsometricCameraFollow.ShakeMain(0.35f, 0.3f);
            }
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(actionDirection * (wall != null ? Mathf.Max(0f, free - 0.05f) : step));
            }
            chargeTravelled += step;
            if (wall != null && wall.GetComponentInParent<StunPillar>() != null)
            {
                BecomeStunned();
            }
            else if (wall != null || chargeTravelled >= chargeLength)
            {
                current = WatchmanAction.None;
                Visual?.SetFlag("Charge", false);
                nextCharge = Time.time + chargeCooldown * CooldownMultiplier;
                nextPunch = Time.time + 0.4f;
            }
        }

        private void BecomeStunned()
        {
            Begin(WatchmanAction.Stunned, stunDuration * (IsEnraged ? 0.8f : 1f));
            Visual?.SetFlag("Charge", false);
            ShowStun(true);
            NoiseEvents.Emit(transform.position, 20f);
            IsometricCameraFollow.ShakeMain(0.5f, 0.5f);
        }

        private void ShowStun(bool on)
        {
            Visual?.SetFlag("Stunned", on);
            if (stunIndicator != null)
            {
                stunIndicator.SetActive(on);
            }
        }

        // ---------- Рёв ----------

        private void StartRoar()
        {
            roarDue = false;
            nextRoar = Time.time + roarInterval;
            Begin(WatchmanAction.RoarWindup, roarWindup);
            TelegraphMarker.Spawn(transform.position, roarRadius, roarWindup, telegraphMaterial, transform);
            Visual?.Action("Roar", roarWindup);
        }

        private void DoRoar()
        {
            Strike(transform.position, roarRadius, Damage(roarDamage), roarKnockback, DamageType.Acid);
            const int splashes = 12;
            for (int i = 0; i < splashes; i++) // брызги с руки кольцом до края круга
            {
                Vector3 way = Quaternion.Euler(0f, 360f / splashes * i, 0f) * transform.forward;
                Vector3 point = transform.position + way * (roarRadius * (i % 2 == 0 ? 0.85f : 0.55f));
                EffectPool.AcidSplash(new Vector3(point.x, 0.15f, point.z), 1.1f);
            }
            IsometricCameraFollow.ShakeMain(0.4f, 0.5f);
            NoiseEvents.Emit(transform.position, 25f);
            CallWorkers(minionsPerRoar + ExtraMinions);
            nextPunch = Time.time + 0.5f;
        }

        private void CallWorkers(int count)
        {
            if (minionPrefab == null)
            {
                return;
            }
            minions.RemoveAll(m => m == null || m.IsDead);
            count = Mathf.Min(count, maxMinionsAlive - minions.Count);
            for (int i = 0; i < count; i++)
            {
                Vector3 position = minionPoints.Length > 0
                    ? minionPoints[minionTurn++ % minionPoints.Length]
                    : transform.position + Quaternion.Euler(0f, 360f / count * i, 0f) * Vector3.forward * 4f;
                position.y = 0f;
                minions.Add(Instantiate(minionPrefab, position, Quaternion.identity));
            }
            if (target != null)
            {
                NoiseEvents.Emit(target.transform.position, 40f); // идут к герою
            }
        }
    }
}
