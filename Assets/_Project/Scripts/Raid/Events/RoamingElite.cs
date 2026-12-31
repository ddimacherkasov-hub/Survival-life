using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Редкий сильный зомби поверх обычного <see cref="ZombieAI"/>: обходит карту, а не топчется на месте; заметив героя,
    /// ревёт, созывает зомби рядом и бросается вперёд. Рывок повторяет, пока идёт погоня. Сверху экрана — его здоровье.
    /// </summary>
    [RequireComponent(typeof(ZombieAI))]
    public class RoamingElite : MonoBehaviour
    {
        [Header("Обход карты")]
        [SerializeField] private Vector2 pause = new Vector2(2f, 5f);
        [SerializeField] private Vector2 walk = new Vector2(18f, 45f);
        [Tooltip("Как часто идёт в сторону героя, а не куда глаза глядят")]
        [Range(0f, 1f)] [SerializeField] private float towardsHero = 0.5f;

        [Header("Рёв и рывок")]
        [Tooltip("Рёв: секунды от замаха до рывка — успеть отбежать")]
        [SerializeField] private float roarWindup = 0.9f;
        [SerializeField] private float callRadius = 20f;
        [SerializeField] private float callSeconds = 8f;
        [SerializeField] private float rushSpeed = 1.55f;
        [SerializeField] private float rushSeconds = 2.8f;
        [SerializeField] private float cooldown = 13f;

        private RaidEvents raid;
        private RoamingEnemyEvent data;
        private ZombieAI zombie;
        private Health health;
        private NavMeshAgent agent;
        private Animator animator;
        private readonly Quaternion[] animated = new Quaternion[4];
        private readonly Quaternion[] bent = new Quaternion[4];
        private float nextWalk;
        private float nextRoar;
        private float rushAt = -1f;

        public string NameKey => zombie.Data.nameKey;
        public Health Health => health;

        public void Setup(RaidEvents events, RoamingEnemyEvent settings)
        {
            raid = events;
            data = settings;
            health.SetMaxHealth(health.Max * (1f + settings.healthPerLocation * Mathf.Max(0, events.LocationOrder - 1)));
            health.ResetHealth();
        }

        private void Awake()
        {
            zombie = GetComponent<ZombieAI>();
            health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>();
        }

        private void OnEnable()
        {
            zombie.StateChanged += OnState;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            zombie.StateChanged -= OnState;
            health.Died -= OnDied;
        }

        private void OnState(ZombieAI.State state)
        {
            if (state == ZombieAI.State.Chase)
            {
                EliteHealthBar.Show(health, NameKey);
            }
            else if (state == ZombieAI.State.Wander)
            {
                nextWalk = Time.time + Random.Range(pause.x, pause.y);
            }
        }

        private void Update()
        {
            if (zombie.IsDead || raid == null)
            {
                return;
            }
            if (rushAt > 0f && Time.time >= rushAt)
            {
                Rush();
            }
            else if (zombie.CurrentState == ZombieAI.State.Chase && rushAt < 0f && Time.time >= nextRoar)
            {
                Roar();
            }
            else if (zombie.CurrentState == ZombieAI.State.Wander && Time.time >= nextWalk)
            {
                nextWalk = Time.time + 1.5f;
                bool hunting = Random.value < towardsHero;
                if (raid.TryFindPlace(hunting ? raid.Hero.position : transform.position, hunting ? 4f : walk.x, hunting ? 16f : walk.y,
                        0.8f, false, out Vector3 next))
                {
                    zombie.WakeAndInvestigate(next);
                }
            }
        }

        private void Roar()
        {
            nextRoar = Time.time + cooldown;
            rushAt = Time.time + roarWindup;
            Stand(true);
            SoundPlayer.PlayAt("roadman_roar", transform.position);
            foreach (ZombieAI other in FindObjectsByType<ZombieAI>())
            {
                if (other != zombie && !other.IsDead && RaidEvents.Flat(other.transform.position - transform.position) < callRadius)
                {
                    other.HuntPlayer(callSeconds);
                }
            }
        }

        private void Rush()
        {
            rushAt = -1f;
            Stand(false);
            zombie.ApplyHaste(rushSpeed, rushSeconds);
        }

        /// <summary>Ревёт стоя. В атаке ZombieAI держит агента сам.</summary>
        private void Stand(bool still)
        {
            if (agent.enabled && agent.isOnNavMesh && zombie.CurrentState != ZombieAI.State.Attack)
            {
                agent.isStopped = still;
            }
        }

        /// <summary>Поза рёва поверх анимации: выгибается назад и разводит руки.</summary>
        private void LateUpdate()
        {
            if (rushAt < 0f || zombie.IsDead)
            {
                return;
            }
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
                if (animator == null || !animator.isHuman)
                {
                    return;
                }
            }
            float left = Mathf.Clamp01((rushAt - Time.time) / roarWindup);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min((1f - left) * 4f, left * 4f));
            Bend(0, HumanBodyBones.Spine, transform.right, -24f * k);
            Bend(1, HumanBodyBones.Head, transform.right, -32f * k);
            Bend(2, HumanBodyBones.LeftUpperArm, transform.forward, -70f * k);
            Bend(3, HumanBodyBones.RightUpperArm, transform.forward, 70f * k);
        }

        /// <summary>Если аниматор в этом кадре кости не писал (пауза), гнём от его прошлой позы, а не от уже согнутой.</summary>
        private void Bend(int slot, HumanBodyBones bone, Vector3 axis, float degrees)
        {
            Transform part = animator.GetBoneTransform(bone);
            if (part == null)
            {
                return;
            }
            if (part.localRotation == bent[slot])
            {
                part.localRotation = animated[slot];
            }
            animated[slot] = part.localRotation;
            part.rotation = Quaternion.AngleAxis(degrees, axis) * part.rotation;
            bent[slot] = part.localRotation;
        }

        private void OnDied()
        {
            if (raid != null)
            {
                raid.Unmark(transform);
                RaidNotice.Show(Loc.Get(data.deadKey), 4f);
            }
        }
    }
}
