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
    /// Жёстче (<see cref="BossDifficulty"/>): очередь длиннее, гранаты по две — одна туда, куда герой бежит, подкрепления больше.
    /// Ещё жёстче: раз в несколько секунд — связка гранат, одна за другой под ноги и на опережение.
    /// Модель и <see cref="SorvanetsBody"/> только показывают: пули видно из дула, гранату — из руки. Урон, разброс и
    /// частота те же, что на кубиках; если рука ещё занята, выстрел чуть ждёт, а перезарядка считается от срока.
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

        [Header("Вид выстрелов (EffectBurst)")]
        [SerializeField] private GameObject rifleFlash;
        [SerializeField] private GameObject rifleShell;
        [SerializeField] private GameObject sawedFlash;
        [SerializeField] private GameObject sawedShell;

        private const float SawedOutAt = 2.5f;     // за сколько метров до дистанции обреза достаёт его
        private const float SawedAwayAt = 4.5f;    // и с какого запаса убирает
        private const float HandPatience = 0.9f;   // дольше этого занятую руку не ждёт
        private const float ThrowRoom = 1f;        // вблизи кидает, если до следующего выстрела обреза есть столько секунд
        private const float MinShotGap = 0.75f;    // доля перезарядки обреза, раньше которой второй раз не стреляет
        private const float SmokeWindup = 0.5f;
        private const float SmokeRise = 0.2f;      // разгибается после удара шашкой

        private readonly RaycastHit[] losHits = new RaycastHit[16];
        private readonly List<RaiderAI> reinforcements = new List<RaiderAI>();
        private float nextBurst;
        private float nextShotgun;
        private float nextGrenade;
        private float nextReinforcements;
        private float nextReposition;
        private bool escaping;
        private SorvanetsBody body;
        private bool sawedOut;
        private float shotDue = -1f;    // когда обрез должен был выстрелить (ждём руку)
        private float grenadeDue = -1f;
        private bool volley; // этот бросок — связка гранат

        public override string DefeatedTextKey => "ui.boss.escaped";
        protected override bool MarksLocationDefeated => false;

        protected override void Awake()
        {
            base.Awake();
            body = SorvanetsBody.Attach(Visual, rifleFlash, rifleShell, sawedFlash, sawedShell);
        }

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
            agent.updateRotation = false; // поворот — только FaceTowards: иначе на бегу агент разворачивал его боком к герою
            if (body != null)
            {
                body.Wake();
                body.Whistle();
            }
            AlertCamp();
            nextReinforcements = Time.time + reinforcementInterval;
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            CallReinforcements(reinforcementsOnEnrage + ExtraMinions);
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
            if (body != null)
            {
                sawedOut = distance <= shotgunRange + (sawedOut ? SawedAwayAt : SawedOutAt);
                body.Aim(target.transform, sawedOut);
            }

            if (Time.time >= nextReinforcements)
            {
                CallReinforcements(reinforcementsPerCall + ExtraMinions);
                nextReinforcements = Time.time + reinforcementInterval;
            }

            // Обрез вблизи
            if (shotDue < 0f && distance <= shotgunRange && sees && Time.time >= nextShotgun)
            {
                shotDue = Time.time;
            }
            if (shotDue >= 0f && (body == null || body.SawedReady || Time.time >= shotDue + HandPatience))
            {
                FireFan(shotgunPellets, Damage(shotgunDamage), shotgunSpread, shotgunRange + 2f,
                    body != null && body.SawedReady ? body.SawedMuzzle : (Vector3?)null);
                if (body != null)
                {
                    body.ShootSawed();
                }
                // Перезарядка — от срока, но два выстрела подряд не сливаются в один двойной
                float cooldown = shotgunCooldown * CooldownMultiplier;
                nextShotgun = Mathf.Max(shotDue + cooldown, Time.time + cooldown * MinShotGap);
                shotDue = -1f;
            }

            // Связка гранат: замах один, летят по очереди
            if (grenadePrefab != null && grenadeDue < 0f && distance > 4f && BarrageDue(VolleyRange))
            {
                nextGrenade = Mathf.Max(nextGrenade, Time.time + 4f);
                if (body == null)
                {
                    StartBarrage();
                }
                else if (!body.Throwing)
                {
                    volley = true;
                    grenadeDue = Time.time;
                }
            }

            // Граната, если герой не слишком близко
            if (grenadePrefab != null && Time.time >= nextGrenade && distance > 6f && distance < 20f)
            {
                nextGrenade = Time.time + grenadeCooldown * CooldownMultiplier;
                if (body == null)
                {
                    ThrowGrenades(targetPos);
                }
                else
                {
                    grenadeDue = Time.time;
                }
            }
            // Замах — до броска, чтобы между красным кругом и взрывом оставалось столько же времени, сколько всегда
            if (grenadeDue >= 0f && !body.Throwing && (distance > shotgunRange ||
                (shotDue < 0f && nextShotgun - Time.time >= ThrowRoom) || Time.time >= grenadeDue + HandPatience))
            {
                grenadeDue = -1f;
                body.Throw();
            }
            if (body != null && body.TakeGrenade())
            {
                if (volley)
                {
                    volley = false;
                    StartBarrage();
                }
                else
                {
                    ThrowGrenades(targetPos);
                }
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
            if (body != null)
            {
                body.Burst();
            }
            for (int i = 0; i < burstSize + (Hard != null ? Hard.comboRepeats : 0); i++)
            {
                if (target == null || escaping || IsFinished)
                {
                    yield break;
                }
                FireFan(1, Damage(burstDamage), burstSpread, burstRange, body != null ? body.RifleMuzzle : (Vector3?)null);
                if (body != null)
                {
                    body.FlashRifle();
                }
                yield return new WaitForSeconds(1f / burstRate);
            }
        }

        private void FireFan(int pellets, float damage, float spread, float range, Vector3? muzzle = null)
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
                RaiderBullet.Fire(origin, shot, 48f, damage, range, player, bulletMaterial, muzzle, transform.position);
            }
            NoiseEvents.Emit(transform.position, 20f);
        }

        /// <summary>Одна в героя, лишние — туда, куда он бежит. Стоит на месте — лишних нет.</summary>
        private void ThrowGrenades(Vector3 point)
        {
            ThrowGrenade(point);
            for (int i = 0; i < ExtraShots; i++)
            {
                Vector3 ahead = LeadPoint(1f + 0.5f * i);
                if ((ahead - point).sqrMagnitude > 4f)
                {
                    ThrowGrenade(ahead);
                }
            }
        }

        private const float VolleyRange = 22f;

        /// <summary>Гранаты в связке слабее одиночных: их сразу несколько (barrageDamage — урон в центре, 0 — полный).</summary>
        protected override void BarrageShot(Vector3 point) => ThrowGrenade(point, Hard.barrageDamage * RaidDanger.BossDamage);

        private void ThrowGrenade(Vector3 point, float fullDamage = 0f)
        {
            Vector3 start = transform.position + Vector3.up * 0.5f * BodyScale + transform.forward * 0.5f;
            if (body != null && HandIsClear(start, body.HandPoint))
            {
                start = body.HandPoint;
            }
            Vector3 aim = point + Vector3.up * 0.15f;
            Vector3 lands = ThrownProjectile.LandingPoint(start, aim, 1f); // могло поймать укрытие — круг там, где рванёт
            lands.y = point.y;
            TelegraphMarker.Spawn(lands, grenadeRadius, grenadeFuse, telegraphMaterial);
            ThrownProjectile grenade = Instantiate(grenadePrefab, start, Quaternion.identity);
            if (body != null)
            {
                body.Dress(grenade.gameObject);
            }
            grenade.DamageMultiplier = fullDamage > 0f && grenade is Grenade explosive && explosive.FullDamage > 0f
                ? fullDamage / explosive.FullDamage
                : Damage(1f);
            grenade.Launch(start, aim, 1f);
        }

        /// <summary>Рука не торчит сквозь стену: иначе граната полетела бы с той стороны.</summary>
        private bool HandIsClear(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, losHits, way.magnitude + 0.2f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!losHits[i].collider.transform.IsChildOf(transform))
                {
                    return false;
                }
            }
            return true;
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
            float radius = Hard != null && Hard.alertRadius > 0f ? Hard.alertRadius : float.PositiveInfinity;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (all[i] != null && all[i].IsAlive && FlatDistance(all[i].transform.position) <= radius &&
                    all[i].TryGetComponent(out RaiderAI raider))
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
            if (body != null)
            {
                body.Whistle();
            }
            reinforcements.RemoveAll(r => r == null || r.IsDead);
            int limit = maxReinforcementsAlive + ExtraMinions;
            if (Hard != null && Hard.guardedReinforcements > 0 && GuardsFighting())
            {
                limit = Mathf.Min(limit, Hard.guardedReinforcements);
            }
            int toSpawn = Mathf.Min(count, limit - reinforcements.Count);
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

        /// <summary>С героем дерётся кто-то из охраны лагеря (своё подкрепление не в счёт).</summary>
        private bool GuardsFighting()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (all[i] != null && all[i].IsAlive && all[i].TryGetComponent(out RaiderAI raider) && raider.InCombat &&
                    !reinforcements.Contains(raider))
                {
                    return true;
                }
            }
            return false;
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

            FinishWithoutDeath(); // лут, опыт, boss_kills:raider_camp, полоска «РАНЕН И СБЕЖАЛ»
            GameSession.Instance.RegisterRaiderLeaderWounded();

            // Больше не цель: убираем из целей автоприцела и пуль
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            health.enabled = false;

            // Хватает с пояса шашку и бьёт ею оземь — дым
            if (body != null)
            {
                StopMoving();
                body.SlamSmoke(SmokeWindup);
                yield return new WaitForSeconds(SmokeWindup);
            }
            Vector3 can = body != null ? Vector3.Lerp(transform.position, body.HandPoint, 0.4f) : transform.position; // и сам в дыму
            SmokeCloud.Spawn(new Vector3(can.x, transform.position.y, can.z), 14, 2.5f, smokeMaterial);
            IsometricCameraFollow.ShakeMain(0.2f, 0.3f);
            if (body != null)
            {
                yield return new WaitForSeconds(SmokeRise);
                body.Flee();
            }

            // Бежит к запасному выходу и исчезает в дыму
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.updateRotation = true; // теперь бежит, куда глаза глядят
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
