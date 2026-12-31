using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Голос и удары одного врага: зомби, рейдера, босса или кладки личинок. Вешается сам
    /// (<see cref="CreatureSoundSpawner"/>), только слушает события врага и ничего в нём не меняет.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class CreatureSounds : MonoBehaviour
    {
        private const float SamePoint = 0.05f;

        private static readonly List<CreatureSounds> all = new List<CreatureSounds>();

        private Health health;
        private ZombieAI zombie;
        private RaiderAI raider;
        private BossBase boss;

        private string idleCue = "zombie_idle";
        private string alertCue = "zombie_alert";
        private string attackCue = "zombie_attack";
        private string hurtCue = "zombie_hurt";
        private string deathCue = "zombie_death";
        private string hitCue = "hit_flesh";
        private string bossPrefix;
        private string bossStep = "step_boss";
        private float pitch = 1f;
        private float attackPause = 1.2f;

        private float nextIdle;
        private float nextAlert;
        private float nextAttack;
        private float nextHurt;
        private bool bossAwake;
        private Vector3 lastStep;
        private bool dead;

        /// <summary>Все, у кого сейчас есть голос.</summary>
        internal static IReadOnlyList<CreatureSounds> All => all;

        /// <summary>Ноги: у кого слышны шаги (<see cref="EnemySteps"/>), у личинки — хлюпанье. null — у босса свои шаги.</summary>
        internal EnemyFeet Feet { get; private set; }

        /// <summary>Знает ли звук такое существо (бочки, замки и громкоговорители — не существа).</summary>
        public static bool Fits(Health target) =>
            target.TryGetComponent(out ZombieAI _) || target.TryGetComponent(out RaiderAI _) ||
            target.TryGetComponent(out BossBase _) || target.TryGetComponent(out EggClutch _);

        /// <summary>Сколько врагов сейчас дерётся с героем не дальше distance метров.</summary>
        public static int CountFighting(float distance)
        {
            Vector3 ears = SoundPlayer.EarPosition;
            int count = 0;
            foreach (CreatureSounds creature in all)
            {
                if (creature.IsFighting && Flat(creature.transform.position - ears).sqrMagnitude <= distance * distance)
                {
                    count++;
                }
            }
            return count;
        }

        private bool IsFighting => !dead && (raider != null ? raider.InCombat
            : zombie != null && !zombie.IsDormant &&
              (zombie.CurrentState == ZombieAI.State.Chase || zombie.CurrentState == ZombieAI.State.Attack));

        private void Awake()
        {
            health = GetComponent<Health>();
            TryGetComponent(out zombie);
            TryGetComponent(out raider);
            TryGetComponent(out boss);
            lastStep = transform.position;

            if (boss != null)
            {
                SetupBoss();
            }
            else if (raider != null)
            {
                idleCue = alertCue = attackCue = null;
                hurtCue = "raider_hurt";
                deathCue = "raider_death";
            }
            else if (zombie != null)
            {
                SetupZombie(zombie.Data);
            }
            else
            {
                idleCue = alertCue = attackCue = hurtCue = null; // кладка личинок
                deathCue = "bag_burst";
            }
            if (boss == null && (raider != null || zombie != null))
            {
                bool larva = zombie != null && zombie.Data != null && zombie.Data.id == "larva";
                Feet = new EnemyFeet(transform, raider != null ? StepKind.Raider : larva ? StepKind.Larva : StepKind.Zombie, pitch);
            }
            nextIdle = Time.time + Random.Range(1f, 9f);
        }

        private void SetupZombie(ZombieData data)
        {
            if (data == null)
            {
                return;
            }
            attackPause = Mathf.Max(0.4f, data.attackCooldown);
            pitch = Mathf.Clamp(1f / Mathf.Sqrt(Mathf.Max(0.3f, data.scale)), 0.75f, 1.3f); // крупный — басовитее
            switch (data.id)
            {
                case "larva":
                    idleCue = "larva_idle";
                    alertCue = "larva_alert";
                    attackCue = "larva_alert";
                    hurtCue = null;
                    deathCue = "larva_death";
                    pitch = 1f;
                    break;
                case "brute":
                    idleCue = "brute_idle";
                    break;
                case "roadman":
                    idleCue = "roadman_idle";
                    pitch = 0.9f;
                    break;
                case "worker":
                    pitch = 0.88f; // голос глухой, из-под респиратора
                    break;
                case "drowned":
                    pitch = 0.82f; // булькает низко
                    break;
                case "diver":
                    pitch = 0.62f; // голос гудит в медном шлеме
                    hitCue = "hit_metal";
                    break;
                case "security_chief":
                    idleCue = "brute_idle"; // хрипит под шлемом
                    hitCue = "hit_metal";
                    pitch = 0.78f;
                    break;
                case "ram":
                    idleCue = "roadman_idle";
                    hitCue = "hit_metal";
                    pitch = 0.8f;
                    break;
                case "spitter":
                    attackCue = "spit";
                    break;
                case "armored":
                case "police":
                    hitCue = "hit_metal";
                    break;
            }
        }

        private void SetupBoss()
        {
            // BossButcher → boss_butcher: по этому имени лежат его голос, рёв и смерть
            bossPrefix = "boss_" + boss.GetType().Name.Replace("Boss", string.Empty).ToLowerInvariant();
            idleCue = bossPrefix + "_voice";
            deathCue = bossPrefix + "_death";
            alertCue = attackCue = hurtCue = null;
            bossStep = boss is BossEight ? bossPrefix + "_crawl" : bossStep; // ног нет: туша волочится
            bossAwake = boss.IsAwake && boss.Partner == null; // напарник входит в бой уже проснувшимся, рёв за ним
        }

        private void OnEnable()
        {
            all.Add(this);
            health.DamagedDetailed += OnDamaged;
            health.Died += OnDied;
            if (zombie != null)
            {
                zombie.StateChanged += OnZombieState;
            }
            if (boss != null)
            {
                boss.Enraged += OnBossEnraged;
                boss.Frenzied += OnBossEnraged;
                boss.Defeated += OnDied;
            }
            if (boss != null || raider != null)
            {
                NoiseEvents.NoiseMade += OnNoise;
            }
        }

        private void OnDisable()
        {
            all.Remove(this);
            health.DamagedDetailed -= OnDamaged;
            health.Died -= OnDied;
            if (zombie != null)
            {
                zombie.StateChanged -= OnZombieState;
            }
            if (boss != null)
            {
                boss.Enraged -= OnBossEnraged;
                boss.Frenzied -= OnBossEnraged;
                boss.Defeated -= OnDied;
            }
            NoiseEvents.NoiseMade -= OnNoise;
        }

        private void Update()
        {
            if (dead)
            {
                return;
            }
            if (boss != null)
            {
                UpdateBoss();
                return;
            }
            if (zombie == null || zombie.IsDormant || zombie.IsDead)
            {
                return;
            }
            if (zombie.CurrentState == ZombieAI.State.Attack && Time.time >= nextAttack)
            {
                nextAttack = Time.time + attackPause * Random.Range(0.95f, 1.3f);
                SoundPlayer.PlayAt(attackCue, transform.position, 1f, pitch);
            }
            if (Time.time >= nextIdle)
            {
                nextIdle = Time.time + (zombie.IsBusy ? Random.Range(3f, 7f) : Random.Range(6f, 16f));
                SoundPlayer.PlayAt(idleCue, transform.position, 1f, pitch);
            }
        }

        private void UpdateBoss()
        {
            if (!boss.IsAwake || boss.IsFinished)
            {
                return;
            }
            WakeBoss();
            if (Time.time >= nextIdle)
            {
                nextIdle = Time.time + Random.Range(5f, 10f) * (boss.IsEnraged ? 0.7f : 1f);
                SoundPlayer.PlayAt(idleCue, transform.position);
            }
            float step = SoundPlayer.Library != null ? SoundPlayer.Library.bossStepLength : 1.7f;
            if (Flat(transform.position - lastStep).sqrMagnitude >= step * step)
            {
                lastStep = transform.position;
                SoundPlayer.PlayAt(bossStep, transform.position);
            }
        }

        /// <summary>Рёв при пробуждении — один раз.</summary>
        private bool WakeBoss()
        {
            if (bossAwake)
            {
                return false;
            }
            bossAwake = true;
            nextIdle = Time.time + Random.Range(5f, 8f);
            SoundPlayer.PlayAt(bossPrefix + "_awake", transform.position);
            return true;
        }

        private void OnZombieState(ZombieAI.State state)
        {
            if (state != ZombieAI.State.Chase || Time.time < nextAlert)
            {
                return;
            }
            nextAlert = Time.time + 6f;
            nextIdle = Time.time + Random.Range(3f, 6f);
            SoundPlayer.PlayAt(alertCue, transform.position, 1f, pitch);
        }

        private void OnBossEnraged() => SoundPlayer.PlayAt(bossPrefix + "_rage", transform.position);

        /// <summary>Шум из точки самого врага — это он выстрелил (рейдер) или применил приём (босс).</summary>
        private void OnNoise(Vector3 position, float radius)
        {
            if (dead || (position - transform.position).sqrMagnitude > SamePoint * SamePoint)
            {
                return;
            }
            if (raider != null)
            {
                SoundPlayer.PlayAt(RaiderShot(), transform.position);
            }
            else if (boss != null && !WakeBoss())
            {
                SoundPlayer.PlayAt(boss is BossSorvanets ? "shot_assault" : bossPrefix + "_special", transform.position);
            }
        }

        private string RaiderShot()
        {
            RaiderData data = raider.Data;
            if (data == null || SoundPlayer.Library == null)
            {
                return "shot_assault";
            }
            switch (data.role)
            {
                case RaiderRole.Sniper:
                    return "shot_sks";
                default:
                    return data.heldWeapon != null ? SoundPlayer.Library.ForWeapon(data.heldWeapon).shot
                        : data.pellets > 1 ? "shot_shotgun" : "shot_assault";
            }
        }

        private void OnDamaged(float amount, HitKind kind)
        {
            if (SoundPlayer.Library == null || amount < SoundPlayer.Library.quietDamage)
            {
                return;
            }
            // Кровотечение капает молча: иначе каждая капля хлюпает, как новый удар
            if (kind != HitKind.Bleed)
            {
                SoundPlayer.PlayAt(kind == HitKind.Headshot ? "hit_head" : hitCue, transform.position);
            }
            if (hurtCue != null && health.IsAlive && Time.time >= nextHurt)
            {
                nextHurt = Time.time + Random.Range(0.7f, 1.4f);
                SoundPlayer.PlayAt(hurtCue, transform.position, 1f, pitch);
            }
        }

        private void OnDied()
        {
            if (dead)
            {
                return;
            }
            dead = true;
            Feet?.Mute();
            Feet = null;
            SoundPlayer.PlayAt(deathCue, transform.position, 1f, pitch);
            if (zombie != null || raider != null)
            {
                SoundPlayer.PlayAt("body_fall", transform.position, 1f, pitch, 0.45f);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
