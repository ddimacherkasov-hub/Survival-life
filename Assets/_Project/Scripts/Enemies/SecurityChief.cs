using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Начальник охраны «Карьера-4»: особый враг, не босс. Ходит и бьёт обычный <see cref="ZombieAI"/>, спереди его держит
    /// <see cref="RiotShield"/>. Сверх этого — таран щитом по прямой (промахнулся или упёрся в стену — щит опущен, бей) и один раз за бой
    /// «Тревога!»: стучит дубинкой по щиту и поднимает двух охранников. Пока не разбужен, стоит на посту в шлюзе.
    /// Данные и префаб — Survival Life → Science → Build Security Chief.
    /// </summary>
    [RequireComponent(typeof(ZombieAI))]
    public class SecurityChief : MonoBehaviour
    {
        private enum Act { Post, Free, Windup, Charge, Open, Alarm }

        [Header("Пост")]
        [SerializeField] private float noticeDistance = 14f;
        [Tooltip("Столько секунд после выхода идёт к герою, даже если не видит его")]
        [SerializeField] private float huntSeconds = 40f;

        [Header("Щит")]
        [SerializeField] private float shieldStrength = 900f;
        [SerializeField] private float shieldScale = 1.3f;
        [Tooltip("Удар вблизи отводит щит на столько секунд")]
        [SerializeField] private float openByMelee = 1.4f;
        [Tooltip("Одним ударом сняли столько здоровья (взрыв) — щит в сторону")]
        [SerializeField] private float heavyHit = 60f;

        [Header("Таран")]
        [SerializeField] private float chargeMin = 4.5f;
        [SerializeField] private float chargeMax = 13f;
        [SerializeField] private float chargeWindup = 0.95f;
        [SerializeField] private float chargeSpeed = 12.5f;
        [SerializeField] private float chargeCooldown = 7f;
        [Tooltip("Урон тарана — во столько раз больше обычного удара")]
        [SerializeField] private float chargeDamage = 1.25f;
        [SerializeField] private float knockback = 14f;
        [SerializeField] private float missOpen = 1.5f, wallOpen = 2.4f;
        [SerializeField] private Material telegraphMaterial;

        [Header("Тревога")]
        [Range(0f, 1f)] [SerializeField] private float alarmAt = 0.6f;
        [SerializeField] private float alarmSeconds = 1.9f;
        [SerializeField] private ZombieAI guard;
        [SerializeField] private Transform[] guardSpots = new Transform[0];

        private ZombieAI zombie;
        private Health health;
        private NavMeshAgent agent;
        private CharacterVisual visual;
        private RiotShield shield;
        private ShieldArms arms;
        private Health hero;
        private const float BangEvery = 0.42f;
        private static readonly Vector3 ShieldHandle = new Vector3(0.135f, 0.01f, -0.1f); // ручка на модели RiotShield
        private static readonly Vector3 FistCentre = new Vector3(-0.034f, 0.152f, 0f); // рукоять в кулаке, как в ChiefFists

        private Act act = Act.Post;
        private float until, nextCharge, noticeAt = -1f, nextBang;
        private float way, travelled;
        private bool hitHero, wall, alarmed, called;
        private Vector3 direction;

        public Health Health => health;
        public RiotShield Shield => shield;
        public bool OnPost => act == Act.Post;
        public bool IsCharging => act == Act.Charge;
        public bool IsOpen => act == Act.Open;
        public bool Alarmed => alarmed;

        private float Scale => zombie.Data.scale;
        private float Reach => 0.75f * Scale + 0.6f; // на таком расстоянии задевает героя

        private void Awake()
        {
            zombie = GetComponent<ZombieAI>();
            health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>();
            zombie.Root(true); // до побудки стоит на посту
        }

        private void OnEnable()
        {
            zombie.Shoved += OnShoved;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            zombie.Shoved -= OnShoved;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void Start()
        {
            TryGetComponent(out visual);
            if (visual != null)
            {
                visual.ActionRate("Attack", Mathf.Max(0.2f, zombie.Data.attackWindup));
            }
            shield = RiotShield.Attach(gameObject, visual != null ? visual.Model : null, shieldStrength * RaidDanger.EnemyHealth, shieldScale);
            if (shield != null && visual != null && visual.Animator != null)
            {
                shield.Follow(visual.Animator.GetBoneTransform(HumanBodyBones.Chest), visual.Animator.GetBoneTransform(HumanBodyBones.Head));
                arms = ShieldArms.Take(gameObject, visual.Animator, shield.Look, ShieldHandle, FistCentre, Vector3.back);
            }
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.GetComponent<Health>() : null;
        }

        /// <summary>Сошёл с поста. <paramref name="shown"/> — его как раз показывает камера у двери, подсказка подождёт конца показа.</summary>
        public void Wake(bool shown = false)
        {
            if (act != Act.Post || !health.IsAlive)
            {
                return;
            }
            act = Act.Free;
            nextCharge = Time.time + (shown ? 4.5f : 1.5f);
            noticeAt = Time.time + (shown ? 4.5f : 0f);
            zombie.Root(false);
            zombie.HuntPlayer(huntSeconds);
            SoundPlayer.PlayFirstAt(transform.position, "roadman_roar", "zombie_alert");
            EliteHealthBar.Show(health, zombie.Data.nameKey);
        }

        private void Update()
        {
            if (!health.IsAlive || hero == null)
            {
                return;
            }
            if (arms != null && shield.Broken)
            {
                arms.LetGo(); // щит разбили пулями
                arms = null;
            }
            if (noticeAt > 0f && Time.time >= noticeAt)
            {
                noticeAt = -1f;
                RaidNotice.Show(Loc.Get("ui.raid.chief_out"), 6f);
            }
            Vector3 to = hero.transform.position - transform.position;
            to.y = 0f;
            switch (act)
            {
                case Act.Post:
                    if (hero.IsAlive && to.magnitude < noticeDistance)
                    {
                        Wake();
                    }
                    break;
                case Act.Free:
                    if (!alarmed && health.Current < health.Max * alarmAt)
                    {
                        StartAlarm();
                    }
                    else if (Time.time >= nextCharge && zombie.CurrentState == ZombieAI.State.Chase && !zombie.IsSlowed &&
                             to.magnitude > chargeMin && to.magnitude < chargeMax && Clear(to))
                    {
                        StartCharge(to);
                    }
                    break;
                case Act.Windup:
                    Face(direction, 500f);
                    if (Time.time >= until)
                    {
                        act = Act.Charge;
                        travelled = 0f;
                        hitHero = false;
                        visual?.SetFlag("Charge", true);
                        SoundPlayer.PlayAt("stomp", transform.position, 0.9f, 1.1f);
                    }
                    break;
                case Act.Charge:
                    TickCharge(to);
                    break;
                case Act.Alarm:
                    TickAlarm(to);
                    break;
                case Act.Open:
                    if (Time.time >= until)
                    {
                        visual?.SetFlag("Stunned", false);
                        Release();
                    }
                    break;
            }
        }

        private void Release()
        {
            act = Act.Free;
            zombie.Root(false);
        }

        // ---------- Таран ----------

        /// <summary>По прямой до героя можно пройти, ничего не обходя.</summary>
        private bool Clear(Vector3 to) => agent.enabled && agent.isOnNavMesh && !agent.Raycast(transform.position + to, out _);

        private void StartCharge(Vector3 to)
        {
            act = Act.Windup;
            until = Time.time + chargeWindup;
            direction = to.normalized;
            // Пробегает героя насквозь на пару метров; упёрся в стену раньше — оглушён
            float full = Mathf.Min(chargeMax, to.magnitude + 3.5f);
            wall = agent.Raycast(transform.position + direction * full, out NavMeshHit edge);
            way = wall ? edge.distance : full;
            zombie.Root(true);
            shield?.Raise();
            TelegraphMarker.SpawnLine(transform.position, direction, way + 1f, (Reach - 0.5f) * 2f, chargeWindup, telegraphMaterial);
            visual?.Action("ChargeWindup", chargeWindup);
            SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.6f);
        }

        private void TickCharge(Vector3 to)
        {
            Face(direction, 900f);
            float step = Mathf.Min(chargeSpeed * Time.deltaTime, way - travelled);
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(direction * step);
            }
            travelled += step;
            if (!hitHero && hero.IsAlive && to.magnitude <= Reach)
            {
                hitHero = true;
                hero.TakeDamage(zombie.AttackDamage * chargeDamage);
                if (hero.TryGetComponent(out PlayerMovement movement))
                {
                    // Сбивает вбок, а не тащит перед собой
                    Vector3 side = Vector3.Cross(Vector3.up, direction);
                    side *= Vector3.Dot(to, side) < 0f ? -1f : 1f;
                    movement.AddImpulse((side + direction).normalized * knockback);
                }
                SoundPlayer.PlayAt("bat_hit", hero.transform.position, 1f, 0.7f);
                IsometricCameraFollow.ShakeMain(0.35f, 0.3f);
            }
            if (travelled < way - 0.01f)
            {
                return;
            }
            visual?.SetFlag("Charge", false);
            nextCharge = Time.time + chargeCooldown;
            if (hitHero)
            {
                Release();
                return;
            }
            // Промахнулся: щит опущен, это время стрелять
            act = Act.Open;
            float rest = wall ? wallOpen : missOpen;
            until = Time.time + rest;
            shield?.Open(rest);
            if (wall)
            {
                visual?.SetFlag("Stunned", true);
                SoundPlayer.PlayAt("gate_metal", transform.position, 1f, 0.9f);
                IsometricCameraFollow.ShakeMain(0.3f, 0.3f);
            }
            RaidNotice.ShowOnce("chief_open", Loc.Get("ui.raid.chief_open"), 6f);
        }

        // ---------- Тревога ----------

        private void StartAlarm()
        {
            alarmed = true;
            act = Act.Alarm;
            until = Time.time + alarmSeconds;
            nextBang = Time.time + 0.4f;
            zombie.Root(true);
            arms?.Raise(0.4f);
            SoundPlayer.PlayFirstAt(transform.position, "roadman_roar", "zombie_alert");
            RaidNotice.Show(Loc.Get("ui.raid.chief_alarm"), 5f);
        }

        private void TickAlarm(Vector3 to)
        {
            Face(to, 160f);
            if (Time.time >= nextBang)
            {
                nextBang = Time.time + BangEvery;
                arms?.Bang(BangEvery);
                SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.7f);
                shield?.Knock();
            }
            if (!called && Time.time >= until - alarmSeconds * 0.5f)
            {
                called = true;
                CallGuards();
            }
            if (Time.time >= until)
            {
                nextCharge = Mathf.Max(nextCharge, Time.time + 1.5f);
                Release();
            }
        }

        private void CallGuards()
        {
            if (guard == null)
            {
                return;
            }
            foreach (Transform spot in guardSpots)
            {
                if (NavMesh.SamplePosition(spot.position, out NavMeshHit at, 3f, NavMesh.AllAreas))
                {
                    ZombieAI one = Instantiate(guard, at.position + Vector3.up, spot.rotation);
                    one.name = guard.name + "_Alarm";
                    one.gameObject.AddComponent<HuntOnStart>().Seconds = huntSeconds;
                }
            }
        }

        // ---------- Мелочи ----------

        private void Face(Vector3 way, float degrees)
        {
            way.y = 0f;
            if (way.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), degrees * Time.deltaTime);
            }
        }

        private void OnShoved() => shield?.Open(openByMelee);

        private void OnDamaged(float amount)
        {
            if (act == Act.Post)
            {
                Wake();
            }
            if (amount >= heavyHit)
            {
                shield?.Open(openByMelee * 1.4f);
            }
        }

        private void OnDied()
        {
            visual?.SetFlag("Charge", false);
            visual?.SetFlag("Stunned", false);
            arms?.LetGo();
            if (shield != null && !shield.Broken)
            {
                shield.Break(transform.forward);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Material line, ZombieAI helper, Transform[] from)
        {
            telegraphMaterial = line;
            guard = helper;
            guardSpots = from;
        }
#endif
    }
}
