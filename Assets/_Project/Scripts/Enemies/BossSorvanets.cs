using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Сорванец — главарь рейдеров (Старый карьер, этап 9.4). Убить нельзя — только ранить:
    /// здоровье падает до <see cref="woundThreshold"/> — бросает дымовую шашку и сбегает. Банда притихает
    /// (GameSession.RegisterRaiderLeaderWounded), лут и опыт — как за победу. Пока «зализывает раны»
    /// (IsRaiderLeaderRecovering) — в лагере его нет, охрана на месте.
    /// В бою: держит дистанцию 8–15 м, перебегает; очередь из автомата; вблизи — обрез веером;
    /// гранаты (красный круг); поднимает тревогу всем рейдерам лагеря; в ярости и по таймеру зовёт подкрепление.
    /// </summary>
    public class BossSorvanets : BossBase
    {
        [Header("Ранен — сбегает")]
        [Range(0.05f, 0.9f)] [SerializeField] private float woundThreshold = 0.2f;
        [SerializeField] private Vector3 escapePoint;
        [SerializeField] private float escapeSpeedMultiplier = 1.8f;
        [SerializeField] private Material smokeMaterial;

        [Header("Автомат")]
        [SerializeField] private float burstCooldown = 2.8f;
        [SerializeField] private int burstSize = 6;
        [SerializeField] private float burstRate = 9f;
        [SerializeField] private float burstDamage = 8f;
        [SerializeField] private float burstSpread = 6f;
        [SerializeField] private float burstRange = 24f;

        [Header("Обрез вблизи")]
        [SerializeField] private float shotgunRange = 7f;
        [SerializeField] private int shotgunPellets = 6;
        [SerializeField] private float shotgunDamage = 7f;
        [SerializeField] private float shotgunSpread = 22f;
        [SerializeField] private float shotgunCooldown = 1.6f;

        [Header("Гранаты")]
        [SerializeField] private ThrownProjectile grenadePrefab;
        [SerializeField] private float grenadeCooldown = 9f;
        [SerializeField] private float grenadeFuse = 1.8f;
        [SerializeField] private float grenadeRadius = 4.5f;

        [Header("Подкрепление")]
        [SerializeField] private RaiderAI[] reinforcementPrefabs = new RaiderAI[0];
        [SerializeField] private Vector3 reinforcementPoint;
        [SerializeField] private int reinforcementsOnEnrage = 3;
        [SerializeField] private int reinforcementsPerCall = 2;
        [SerializeField] private float reinforcementInterval = 30f;
        [SerializeField] private int maxReinforcementsAlive = 4;

        [Header("Стрельба")]
        [SerializeField] private Material bulletMaterial;
        [SerializeField] private float preferredMin = 8f;
        [SerializeField] private float preferredMax = 15f;

        private readonly RaycastHit[] losHits = new RaycastHit[16];
        private readonly List<RaiderAI> reinforcements = new List<RaiderAI>();
        private float nextBurst;
        private float nextShotgun;
        private float nextGrenade;
        private float nextReinforcements;
        private float nextReposition;
        private bool escaping;

        public override string DefeatedTextKey => "ui.boss.escaped";
        protected override bool MarksLocationDefeated => false;

        protected override void OnEnable()
        {
            base.OnEnable();
            Awakened += OnAwakened;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Awakened -= OnAwakened;
        }

        protected override void Start()
        {
            // Ещё зализывает раны после прошлой встречи — в лагере его нет
            if (GameSession.Instance.IsRaiderLeaderRecovering)
            {
                Debug.Log("[Sorvanets] Главарь ранен и отлёживается — в лагере его нет");
                gameObject.SetActive(false);
                return;
            }
            base.Start();
            nextGrenade = Time.time + 4f;
        }

        private void OnAwakened()
        {
            AlertCamp();
            nextReinforcements = Time.time + reinforcementInterval;
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            CallReinforcements(reinforcementsOnEnrage);
            nextReinforcements = Time.time + reinforcementInterval;
        }

        /// <summary>Убить нельзя: урон не опускает здоровье ниже порога, на пороге — сбегает.</summary>
        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            if (escaping || IsFinished)
            {
                return 0f;
            }
            float final = base.ModifyDamage(amount, type, armorPiercing, kind);
            float floor = health.Max * woundThreshold;
            if (health.Current - final <= floor)
            {
                final = Mathf.Max(0f, health.Current - floor);
                StartCoroutine(EscapeNextFrame());
            }
            return final;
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
            bool sees = HasLineOfSight(targetPos);
            FaceTowards(targetPos, 360f);

            if (Time.time >= nextReinforcements)
            {
                CallReinforcements(reinforcementsPerCall);
                nextReinforcements = Time.time + reinforcementInterval;
            }

            // Обрез вблизи
            if (distance <= shotgunRange && sees && Time.time >= nextShotgun)
            {
                FireFan(shotgunPellets, shotgunDamage, shotgunSpread, shotgunRange + 2f);
                nextShotgun = Time.time + shotgunCooldown * CooldownMultiplier;
            }

            // Граната, если герой не слишком близко
            if (grenadePrefab != null && Time.time >= nextGrenade && distance > 6f && distance < 20f)
            {
                ThrowGrenade(targetPos);
                nextGrenade = Time.time + grenadeCooldown * CooldownMultiplier;
            }

            // Очередь из автомата
            if (sees && distance <= burstRange && Time.time >= nextBurst)
            {
                StartCoroutine(Burst());
                nextBurst = Time.time + burstCooldown * CooldownMultiplier;
            }

            // Держит дистанцию, перебегает
            if (Time.time >= nextReposition || (!sees && distance < 30f))
            {
                nextReposition = Time.time + Random.Range(2f, 3.5f);
                Vector3 away = transform.position - targetPos;
                away.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, away.normalized) * (Random.value < 0.5f ? -1f : 1f);
                Vector3 point;
                if (distance < preferredMin)
                {
                    point = transform.position + away.normalized * 5f + side * 2f;
                }
                else if (distance > preferredMax || !sees)
                {
                    point = targetPos + away.normalized * preferredMax * 0.8f + side * 3f;
                }
                else
                {
                    point = transform.position + side * Random.Range(3f, 6f);
                }
                MoveTo(point);
            }
        }

        // ---------- Оружие ----------

        private IEnumerator Burst()
        {
            for (int i = 0; i < burstSize; i++)
            {
                if (target == null || escaping || IsFinished)
                {
                    yield break;
                }
                FireFan(1, burstDamage, burstSpread, burstRange);
                yield return new WaitForSeconds(1f / burstRate);
            }
        }

        private void FireFan(int pellets, float damage, float spread, float range)
        {
            if (target == null)
            {
                return;
            }
            Vector3 origin = transform.position + transform.forward * 0.8f;
            origin.y = Ballistics.BulletHeight;
            Vector3 aim = target.transform.position;
            aim.y = origin.y;
            Vector3 dir = aim - origin;
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = transform.forward;
            }
            Health player = target.Team == Team.Player ? target : null;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 shot = Quaternion.Euler(0f, Random.Range(-spread * 0.5f, spread * 0.5f), 0f) * dir;
                RaiderBullet.Fire(origin, shot, 48f, damage, range, player, bulletMaterial);
            }
            NoiseEvents.Emit(transform.position, 20f);
        }

        private void ThrowGrenade(Vector3 point)
        {
            Vector3 start = transform.position + Vector3.up * 0.5f * BodyScale + transform.forward * 0.5f;
            TelegraphMarker.Spawn(point, grenadeRadius, grenadeFuse, telegraphMaterial);
            ThrownProjectile grenade = Instantiate(grenadePrefab, start, Quaternion.identity);
            grenade.Launch(start, point + Vector3.up * 0.15f, 1f);
        }

        private bool HasLineOfSight(Vector3 targetPos)
        {
            // На высоте пуль: если между ним и героем ящик, стрелять бесполезно — перебежит
            Vector3 eye = new Vector3(transform.position.x, Ballistics.BulletHeight, transform.position.z);
            Vector3 to = new Vector3(targetPos.x, eye.y, targetPos.z) - eye;
            float distance = to.magnitude;
            if (distance < 0.1f)
            {
                return true;
            }
            int count = Physics.RaycastNonAlloc(eye, to / distance, losHits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (losHits[i].collider.GetComponentInParent<Health>() == null)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------- Банда ----------

        private void AlertCamp()
        {
            Vector3 heroPos = target != null ? target.transform.position : transform.position;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (all[i] != null && all[i].IsAlive && all[i].TryGetComponent(out RaiderAI raider))
                {
                    raider.Alert(heroPos);
                }
            }
        }

        private void CallReinforcements(int count)
        {
            if (reinforcementPrefabs == null || reinforcementPrefabs.Length == 0)
            {
                return;
            }
            reinforcements.RemoveAll(r => r == null || r.IsDead);
            int toSpawn = Mathf.Min(count, maxReinforcementsAlive - reinforcements.Count);
            Vector3 heroPos = target != null ? target.transform.position : transform.position;
            for (int i = 0; i < toSpawn; i++)
            {
                RaiderAI prefab = reinforcementPrefabs[Random.Range(0, reinforcementPrefabs.Length)];
                if (prefab == null)
                {
                    continue;
                }
                Vector2 o = Random.insideUnitCircle * 2f;
                var position = new Vector3(reinforcementPoint.x + o.x, prefab.Data != null ? prefab.Data.scale : 1f,
                    reinforcementPoint.z + o.y);
                RaiderAI raider = Instantiate(prefab, position, Quaternion.identity);
                reinforcements.Add(raider);
                StartCoroutine(AlertNextFrame(raider, heroPos));
            }
        }

        private static IEnumerator AlertNextFrame(RaiderAI raider, Vector3 heroPos)
        {
            yield return null; // дать ему встать на NavMesh
            if (raider != null)
            {
                raider.Alert(heroPos);
            }
        }

        // ---------- Ранен — сбегает ----------

        private IEnumerator EscapeNextFrame()
        {
            if (escaping)
            {
                yield break;
            }
            escaping = true;
            yield return null; // урон этого кадра уже посчитан

            SmokeCloud.Spawn(transform.position, 14, 2.5f, smokeMaterial);
            IsometricCameraFollow.ShakeMain(0.2f, 0.3f);
            FinishWithoutDeath(); // лут, опыт, boss_kills:raider_camp, полоска «РАНЕН И СБЕЖАЛ»
            GameSession.Instance.RegisterRaiderLeaderWounded();

            // Больше не цель: убираем из целей автоприцела и пуль
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            health.enabled = false;

            // Бежит к запасному выходу и исчезает в дыму
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.speed = (data != null ? data.chaseSpeed : 3.5f) * escapeSpeedMultiplier;
                agent.SetDestination(escapePoint);
            }
            float giveUp = Time.time + 12f;
            while (Time.time < giveUp)
            {
                Vector3 d = escapePoint - transform.position;
                d.y = 0f;
                if (d.magnitude < 2f || !agent.enabled)
                {
                    break;
                }
                yield return null;
            }
            SmokeCloud.Spawn(transform.position, 10, 2f, smokeMaterial);
            gameObject.SetActive(false);
        }
    }
}
