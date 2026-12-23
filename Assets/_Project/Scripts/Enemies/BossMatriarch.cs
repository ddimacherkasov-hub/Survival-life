using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Матка — босс Очистных. Огромная, почти не ходит: сидит в центральном резервуаре.
    /// - Веер плевков: 3 (в ярости 5) кислотных плевка веером в сторону героя.
    /// - Кислотные лужи: кидает сгустки по дуге (красные круги), на месте падения — лужа, которая жжёт и замедляет.
    /// - Выброс вблизи: подошёл вплотную — круг вокруг неё, потом удар кислотой и отталкивание.
    /// - Кладки вокруг (<see cref="EggClutch"/>) выводят личинок, пока их не сожгут.
    /// Огонь ×2 (ZombieData.fireMultiplier 2), кислота не берёт (acidMultiplier 0).
    /// </summary>
    public class BossMatriarch : BossBase
    {
        private enum MatriarchAction
        {
            None,
            SpitWindup,
            LobWindup,
            BurstWindup,
        }

        [Header("Веер плевков")]
        [SerializeField] private SpitProjectile spitPrefab;
        [SerializeField] private float spitCooldown = 3f;
        [SerializeField] private float spitWindup = 0.4f;
        [SerializeField] private int spitCount = 3;
        [SerializeField] private int enragedSpitCount = 5;
        [SerializeField] private float spitSpreadAngle = 36f;
        [SerializeField] private float spitSpeed = 13f;
        [SerializeField] private float spitDamage = 10f;
        [SerializeField] private float spitMaxRange = 26f;

        [Header("Кислотные лужи")]
        [SerializeField] private float lobCooldown = 7f;
        [SerializeField] private float lobWindup = 0.5f;
        [SerializeField] private float lobFlightTime = 1.2f;
        [SerializeField] private int lobCount = 2;
        [SerializeField] private int enragedLobCount = 3;
        [SerializeField] private float lobSpread = 4f;
        [SerializeField] private float puddleRadius = 2.6f;
        [SerializeField] private float puddleDuration = 9f;
        [SerializeField] private float puddleDps = 7f;
        [Range(0.05f, 1f)] [SerializeField] private float puddleSlow = 0.6f;
        [SerializeField] private Material blobMaterial;
        [SerializeField] private Material hazardMaterial;

        [Header("Выброс вблизи")]
        [SerializeField] private float burstTriggerRange = 5f;
        [SerializeField] private float burstRadius = 6f;
        [SerializeField] private float burstWindup = 0.9f;
        [SerializeField] private float burstDamage = 22f;
        [SerializeField] private float burstKnockback = 14f;
        [SerializeField] private float burstCooldown = 4f;

        [Header("Перемещение")]
        [Tooltip("Ползает в пределах этого радиуса от места, где сидит")]
        [SerializeField] private float homeRadius = 5f;
        [SerializeField] private float repositionInterval = 6f;

        private MatriarchAction current = MatriarchAction.None;
        private float actionEndTime;
        private Vector3 aimPoint;
        private Vector3 home;
        private float nextSpit;
        private float nextLob;
        private float nextBurst;
        private float nextReposition;

        protected override void Start()
        {
            base.Start();
            home = transform.position;
            nextSpit = Time.time + 1.5f;
            nextLob = Time.time + 4f;
        }

        protected override void TickAwake()
        {
            if (current != MatriarchAction.None)
            {
                StopMoving();
                if (current != MatriarchAction.BurstWindup)
                {
                    FaceTowards(aimPoint, 300f);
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
            FaceTowards(targetPos, 150f);

            if (distance <= burstTriggerRange && Time.time >= nextBurst)
            {
                current = MatriarchAction.BurstWindup;
                float windup = burstWindup * (IsEnraged ? 0.8f : 1f);
                actionEndTime = Time.time + windup;
                TelegraphMarker.Spawn(transform.position, burstRadius, windup, telegraphMaterial, transform);
                Visual?.Scream(windup); // сжимается и дрожит, выброс — ровно в конце замаха
                return;
            }

            if (distance <= spitMaxRange && Time.time >= nextLob)
            {
                current = MatriarchAction.LobWindup;
                actionEndTime = Time.time + lobWindup;
                aimPoint = targetPos;
                Visual?.Throw(); // встаёт на дыбы и швыряет сгустки вверх (клип рассчитан на замах 0.5 с)
                return;
            }

            if (distance <= spitMaxRange && Time.time >= nextSpit)
            {
                current = MatriarchAction.SpitWindup;
                actionEndTime = Time.time + spitWindup;
                aimPoint = targetPos;
                Visual?.Attack(); // откидывается и плюёт (клип рассчитан на замах 0.4 с)
                return;
            }

            // Ползает у своего места, к герою не идёт
            if (Time.time >= nextReposition)
            {
                nextReposition = Time.time + repositionInterval;
                Vector2 offset = Random.insideUnitCircle * homeRadius;
                MoveTo(home + new Vector3(offset.x, 0f, offset.y));
            }
        }

        private void FinishAction()
        {
            MatriarchAction finished = current;
            current = MatriarchAction.None;
            switch (finished)
            {
                case MatriarchAction.SpitWindup:
                    SpitFan();
                    nextSpit = Time.time + spitCooldown * CooldownMultiplier;
                    break;
                case MatriarchAction.LobWindup:
                    LobPuddles();
                    nextLob = Time.time + lobCooldown * CooldownMultiplier;
                    nextSpit = Mathf.Max(nextSpit, Time.time + 0.8f);
                    break;
                case MatriarchAction.BurstWindup:
                    Burst();
                    nextBurst = Time.time + burstCooldown * CooldownMultiplier;
                    break;
            }
        }

        private void SpitFan()
        {
            if (spitPrefab == null || target == null)
            {
                return;
            }
            int count = IsEnraged ? enragedSpitCount : spitCount;
            Vector3 origin = transform.position + Vector3.up * 0.6f * BodyScale + transform.forward * (0.8f * BodyScale);
            Vector3 aim = target.transform.position;
            aim.y = origin.y;
            Vector3 baseDir = aim - origin;
            if (baseDir.sqrMagnitude < 0.01f)
            {
                return;
            }
            float step = count > 1 ? spitSpreadAngle / (count - 1) : 0f;
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? -spitSpreadAngle * 0.5f + step * i : 0f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;
                SpitProjectile spit = Instantiate(spitPrefab, origin, Quaternion.identity);
                spit.Launch(origin, dir, spitSpeed, spitDamage, target);
            }
            NoiseEvents.Emit(transform.position, 15f);
        }

        private void LobPuddles()
        {
            int count = IsEnraged ? enragedLobCount : lobCount;
            Vector3 origin = transform.position + Vector3.up * 1.8f * BodyScale;
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * lobSpread;
                Vector3 point = aimPoint + new Vector3(offset.x, 0f, offset.y);
                TelegraphMarker.Spawn(point, puddleRadius, lobFlightTime, telegraphMaterial);
                BossDebris.Launch(origin, point, lobFlightTime, puddleRadius * 0.6f, 6f, blobMaterial, 0.7f,
                    landed => SpawnPuddle(landed), Resources.Load<GameObject>(EffectPool.AcidGlobPath));
            }
        }

        private void SpawnPuddle(Vector3 position)
        {
            var zone = new GameObject("AcidPuddle");
            zone.transform.position = new Vector3(position.x, 0f, position.z);
            zone.AddComponent<HazardZone>().Setup(puddleRadius, puddleDuration, puddleDps, puddleSlow, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), DamageType.Acid);
        }

        private void Burst()
        {
            if (target != null && target.IsAlive && FlatDistance(target.transform.position) <= burstRadius)
            {
                DamageCalc.Apply(target, burstDamage, DamageType.Acid);
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 away = target.transform.position - transform.position;
                    away.y = 0f;
                    movement.AddImpulse((away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * burstKnockback);
                }
            }
            SpawnPuddle(transform.position + transform.forward * 2f);
            IsometricCameraFollow.ShakeMain(0.3f, 0.35f);
        }
    }
}
