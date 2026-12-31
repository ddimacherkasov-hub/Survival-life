using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Утопленник на дне. Лежит под водой тёмным пятном, над ним пузыри: заметил — обойди или подними шумом издалека. Подошёл близко
    /// или рядом выстрелил — встаёт. Ушла вода (шлюз) — половина встаёт, как только герой рядом, остальные лежат на сухом дне, как мёртвые. Каждый рейд заняты не все места
    /// (<see cref="chance"/>), пустое не видно вовсе. Ставит генератор (<c>FloodCityEnemies.cs</c>).
    /// </summary>
    public class DrownedSpot : MonoBehaviour
    {
        private const float Shown = 34f;      // дальше от героя пузырей не видно
        private const float ExposedAt = 0.4f; // с этой доли подъёма его берут пули

        [SerializeField] private ZombieAI prefab;
        [SerializeField] private ParticleSystem bubbles;
        [SerializeField] private ParticleSystem splash;
        [Range(0f, 1f)] [SerializeField] private float chance = 0.7f;
        [SerializeField] private float riseDistance = 3.4f;
        [Tooltip("Столько секунд встаёт: успеть отскочить")]
        [SerializeField] private float riseTime = 1.1f;
        [Tooltip("Доля радиуса шума, на которой его слышно под водой")]
        [SerializeField] private float hearing = 0.4f;
        [Tooltip("Мельче этого лежать негде, м")]
        [SerializeField] private float leastDepth = 0.2f;
        [Tooltip("На сколько вдавлен в дно, м")]
        [SerializeField] private float sunk = 0.1f;

        private static readonly int DeathState = Animator.StringToHash("Death");

        private ZombieAI zombie;
        private Health health;
        private CharacterVisual visual;
        private Transform player;
        private int rest;
        private float nextLook;
        private bool ready, stopped, restless;

        /// <summary>Кто здесь лежит. null — место пустое.</summary>
        public ZombieAI Lying => ready && !Risen ? zombie : null;
        public ZombieAI Zombie => zombie;
        public bool Risen { get; private set; }

        private void OnEnable() => NoiseEvents.NoiseMade += OnNoise;

        private void OnDisable()
        {
            NoiseEvents.NoiseMade -= OnNoise;
            if (health != null)
            {
                health.Died -= OnShotRising;
            }
        }

        private IEnumerator Start()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            if (hero == null || prefab == null || Random.value > chance * Mathf.Min(1.3f, RaidDanger.Zombies))
            {
                enabled = false;
                yield break;
            }
            player = hero.transform;
            float half = prefab.Data != null ? prefab.Data.scale : 1f;
            zombie = Instantiate(prefab, transform.position + Vector3.up * half, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            zombie.name = prefab.name + "_" + name;
            zombie.enabled = false;               // думать начнёт, когда встанет
            health = zombie.GetComponent<Health>();
            health.enabled = false;               // под водой он не цель для автоприцела
            SetColliders(false);
            yield return null;
            zombie.TryGetComponent(out visual);
            if (visual != null && visual.Animator != null && visual.Animator.HasState(0, DeathState))
            {
                rest = visual.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
                AnimatorCullingMode usual = visual.Animator.cullingMode;
                visual.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // за кадром поза иначе не ставится: стоял бы столбом
                visual.Animator.speed = 0f;
                Pose(1f);
                visual.Animator.Update(0f);
                Transform hips = visual.Animator.GetBoneTransform(HumanBodyBones.Hips);
                if (bubbles != null && hips != null) // упал вперёд: пузыри — над телом, а не над ногами
                {
                    bubbles.transform.position = new Vector3(hips.position.x, bubbles.transform.position.y, hips.position.z);
                }
                yield return null;
                visual.Animator.enabled = false; // лежит — и не считается
                visual.Animator.cullingMode = usual;
            }
            else
            {
                visual = null;
            }
            restless = Random.value < 0.5f;
            ready = true;
        }

        private void Pose(float down)
        {
            if (visual == null)
            {
                return;
            }
            visual.Animator.Play(DeathState, 0, Mathf.Clamp(down, 0f, 0.999f));
            float half = zombie.Data != null ? zombie.Data.scale : 1f;
            zombie.transform.position = transform.position + Vector3.up * (half - sunk * down);
        }

        private void Update()
        {
            if (!ready || Risen || Time.time < nextLook)
            {
                return;
            }
            nextLook = Time.time + 0.15f;
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            float distance = d.magnitude;
            float depth = FloodWater.DepthAt(transform.position);
            bool near = distance < Shown && depth > leastDepth;
            if (bubbles != null && near != bubbles.isPlaying)
            {
                if (near) bubbles.Play();
                else bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (distance < 13f && depth > leastDepth)
            {
                RaidNotice.ShowOnce("drowned", Loc.Get("ui.raid.drowned"), 8f);
            }
            if ((distance <= riseDistance || restless && depth < leastDepth && distance < Shown) && CanStand())
            {
                StartCoroutine(Rise());
            }
        }

        /// <summary>Пока вода уходит, дно ещё закрыто для ходьбы: ждём, чтобы вставший не остался стоять столбом.</summary>
        private bool CanStand() => NavMesh.SamplePosition(transform.position, out NavMeshHit _, 1f, NavMesh.AllAreas);

        private void OnNoise(Vector3 position, float radius)
        {
            if (ready && !Risen && (position - transform.position).sqrMagnitude <= Mathf.Pow(radius * hearing * RaidConditions.EnemyHearing, 2f) && CanStand())
            {
                StartCoroutine(Rise());
            }
        }

        private IEnumerator Rise()
        {
            Risen = true;
            if (bubbles != null)
            {
                bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (splash != null)
            {
                splash.Play();
            }
            SoundPlayer.PlayAt("step_water", transform.position, 1f, 0.7f);
            SoundPlayer.PlayAt("zombie_alert", transform.position, 1f, 0.8f, 0.2f);
            if (visual != null)
            {
                visual.Animator.enabled = true;
            }
            health.Died += OnShotRising;
            Quaternion from = zombie.transform.rotation;
            for (float t = 0f; t < riseTime && !stopped; t += Time.deltaTime)
            {
                float share = t / riseTime;
                Pose(1f - Mathf.SmoothStep(0f, 1f, share));
                Vector3 look = player.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    zombie.transform.rotation = Quaternion.Slerp(from, Quaternion.LookRotation(look), Mathf.InverseLerp(0.35f, 1f, share));
                }
                if (share >= ExposedAt && !health.enabled)
                {
                    health.enabled = true;
                    SetColliders(true);
                }
                yield return null;
            }
            if (stopped)
            {
                yield break;
            }
            health.Died -= OnShotRising; // дальше о своей смерти знает сам
            Pose(0f);
            if (visual != null)
            {
                visual.Animator.speed = 1f;
                visual.Animator.CrossFadeInFixedTime(rest, 0.25f, 0);
            }
            health.enabled = true;
            SetColliders(true);
            zombie.enabled = true;
            yield return null; // встал на дорогу (ZombieAI.Start)
            if (zombie != null && !zombie.IsDead)
            {
                Vector3 d = player.position - transform.position;
                if (d.sqrMagnitude < Shown * Shown)
                {
                    zombie.WakeAndInvestigate(player.position);
                }
            }
            enabled = false;
        }

        /// <summary>Подстрелили, пока вставал: падает обратно в воду.</summary>
        private void OnShotRising()
        {
            stopped = true;
            health.Died -= OnShotRising;
            if (visual != null)
            {
                visual.Animator.speed = 1f;
            }
            zombie.DieBeforeAwake(); // опыт, счётчики, падение
            enabled = false;
        }

        private void SetColliders(bool on)
        {
            foreach (Collider body in zombie.GetComponentsInChildren<Collider>())
            {
                body.enabled = on;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(ZombieAI who, ParticleSystem air, ParticleSystem burst, float live)
        {
            prefab = who;
            bubbles = air;
            splash = burst;
            chance = live;
        }
#endif
    }
}
