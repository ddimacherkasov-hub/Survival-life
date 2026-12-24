using System;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using SurvivalLife.Visual;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Общий каркас босса:
    /// - спит на арене, просыпается, когда герой подошёл (wakeRadius) или босса ранили;
    /// - <see cref="ZombieData"/> задаёт здоровье, скорость, броню и слабости (как у обычных зомби);
    /// - ярость на <see cref="enrageThreshold"/> здоровья (событие Enraged, множители скорости/перезарядки атак);
    /// - лут при смерти: таблица (гарантированно) + деталь для радио с шансом, если её ещё нет у игрока.
    /// Конкретные атаки — в наследниках (BossBrute...) в <see cref="TickAwake"/>.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class BossBase : MonoBehaviour, IDamageModifier, ISlowable
    {
        [SerializeField] protected ZombieData data;
        [Tooltip("Ключ имени босса для полоски здоровья")]
        [SerializeField] private string nameKey = "enemy.boss.name";
        [Tooltip("id локации (LocationData.id) — после убийства босс отмечается побеждённым (вылазки выживших)")]
        [SerializeField] private string locationId;

        [Header("Пробуждение")]
        [SerializeField] private float wakeRadius = 16f;

        [Header("Ярость")]
        [Range(0f, 1f)] [SerializeField] private float enrageThreshold = 0.5f;
        [SerializeField] private float enragedSpeedMultiplier = 1.35f;
        [Tooltip("Множитель перезарядки атак в ярости (0.7 = атакует на 30% чаще)")]
        [SerializeField] private float enragedCooldownMultiplier = 0.7f;

        [Header("Лут")]
        [SerializeField] private LootTable lootTable;
        [SerializeField] private ItemPickup pickupPrefab;
        [Tooltip("Деталь для радио (сюжет)")]
        [SerializeField] private ItemData radioPart;
        [Range(0f, 1f)] [SerializeField] private float radioPartChance = 0.5f;

        [Header("Предупреждения")]
        [SerializeField] protected Material telegraphMaterial;

        protected NavMeshAgent agent;
        protected Health health;
        protected Health target;
        private float slowFactor = 1f;
        private float slowUntil;

        public string NameKey => nameKey;
        public string LocationId => locationId;
        public Health Health => health;
        public bool IsAwake { get; private set; }
        public bool IsEnraged { get; private set; }
        public bool IsDead => health != null && !health.IsAlive;

        /// <summary>Бой окончен без смерти (главарь рейдеров ранен и сбежал).</summary>
        public bool IsFinished { get; private set; }

        /// <summary>Ключ подписи после боя на полоске здоровья («ПОВЕРЖЕН» / «РАНЕН И СБЕЖАЛ»).</summary>
        public virtual string DefeatedTextKey => "ui.boss.defeated";

        /// <summary>Отмечать ли локацию «босс побеждён» (MarkBossDefeated). Главаря рейдеров — нет: он возвращается.</summary>
        protected virtual bool MarksLocationDefeated => true;

        public event Action Awakened;
        public event Action Enraged;
        public event Action Defeated;

        protected float SpeedMultiplier => (IsEnraged ? enragedSpeedMultiplier : 1f) * slowFactor;
        protected float CooldownMultiplier => IsEnraged ? enragedCooldownMultiplier : 1f;
        protected float BodyScale => data != null ? data.scale : 1f;

        /// <summary>3D-модель (null — кубики). Наследники могут звать Visual.Attack() на своих атаках.</summary>
        protected CharacterVisual Visual { get; private set; }

        protected virtual void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (data != null)
            {
                health.Configure(data.maxHealth, data.aimPriority);
                if (TryGetComponent(out HitEffect hitEffect))
                {
                    hitEffect.SetTint(data.BloodTint); // зелёная у Матки, тёмная у Пиромана
                }
                Visual = CharacterVisual.Attach(gameObject, data.skin, BodyScale); // 3D-модель, если есть
            }
        }

        protected virtual void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        protected virtual void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        protected virtual void Start()
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
                agent.isStopped = true;
            }
            else
            {
                Debug.LogWarning("[Boss] Нет NavMesh рядом с " + name, this);
            }
        }

        private void Update()
        {
            if (IsDead || IsFinished)
            {
                return;
            }

            if (target == null || !target.IsAlive)
            {
                target = FindPlayer();
            }

            if (slowFactor < 1f && Time.time >= slowUntil)
            {
                slowFactor = 1f;
            }

            if (!IsAwake)
            {
                if (target != null && FlatDistance(target.transform.position) <= wakeRadius)
                {
                    Wake();
                }
                return;
            }

            if (!IsEnraged && health.Current <= health.Max * enrageThreshold)
            {
                IsEnraged = true;
                OnEnraged();
                Enraged?.Invoke();
            }

            if (agent.enabled && agent.isOnNavMesh && data != null)
            {
                agent.speed = data.chaseSpeed * SpeedMultiplier;
            }

            TickAwake();
        }

        /// <summary>Логика боя каждый кадр (после пробуждения).</summary>
        protected abstract void TickAwake();

        protected virtual void OnEnraged()
        {
            IsometricCameraFollow.ShakeMain(0.3f, 0.5f);
        }

        public void Wake()
        {
            if (IsAwake || IsDead)
            {
                return;
            }
            IsAwake = true;
            NoiseEvents.Emit(transform.position, 25f); // рёв на всю округу
            IsometricCameraFollow.ShakeMain(0.25f, 0.4f);
            Awakened?.Invoke();
        }

        private void OnDamaged(float amount)
        {
            Wake();
        }

        // ---------- Броня, слабости, замедление ----------

        public virtual float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            return ZombieAI.ApplyResistances(data, amount, type, armorPiercing, kind) * BossHunterMultiplier();
        }

        private SurvivalLife.Player.PlayerSkills playerSkills;
        private bool playerSkillsSearched;

        /// <summary>Навык героя «Охотник на боссов».</summary>
        private float BossHunterMultiplier()
        {
            if (!playerSkillsSearched)
            {
                playerSkillsSearched = true;
                playerSkills = FindAnyObjectByType<SurvivalLife.Player.PlayerSkills>();
            }
            return playerSkills != null ? playerSkills.BossDamageMultiplier : 1f;
        }

        public virtual void ApplySlow(float multiplier, float duration)
        {
            slowFactor = Mathf.Min(slowFactor, Mathf.Clamp(multiplier, 0.05f, 1f));
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }

        /// <summary>Для наследников: «накопительное» замедление (каждое попадание добавляет).</summary>
        protected void StackSlow(float perHit, float minFactor, float duration)
        {
            slowFactor = Mathf.Max(minFactor, slowFactor * perHit);
            slowUntil = Time.time + duration;
        }

        // ---------- Смерть и лут ----------

        private void OnDied()
        {
            if (IsFinished)
            {
                return; // уже «ранен и сбежал» — второй раз не награждаем
            }
            if (agent.enabled)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }
                agent.enabled = false;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            DropLoot();
            SurvivalLife.Player.RaidXp.ReportKill(data);
            SurvivalLife.Raid.RaidStats.RecordKill(data, true, locationId);
            if (!string.IsNullOrEmpty(locationId) && MarksLocationDefeated)
            {
                GameSession.Instance.MarkBossDefeated(locationId);
            }
            IsometricCameraFollow.ShakeMain(0.4f, 0.6f);

            if (Visual == null || !Visual.PlayDeath())
            {
                transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
                transform.position = new Vector3(transform.position.x, 0.5f * BodyScale, transform.position.z);
            }
            EffectPool.Death(transform.position, BodyScale * 1.3f, data != null ? data.BloodTint : null);
            OnBossDied();
            Defeated?.Invoke();
            Destroy(gameObject, 8f);
        }

        protected virtual void OnBossDied()
        {
        }

        /// <summary>
        /// Конец боя без смерти (убить нельзя — только ранить): лут, опыт, счётчики (boss_kills:&lt;локация&gt;),
        /// событие Defeated. Сам босс дальше ведёт себя как хочет (убегает и т. п.) — его логика.
        /// </summary>
        protected void FinishWithoutDeath()
        {
            if (IsFinished || IsDead)
            {
                return;
            }
            IsFinished = true;
            DropLoot();
            if (data != null)
            {
                SurvivalLife.Player.RaidXp.ReportXp(data.xpReward);
            }
            SurvivalLife.Raid.RaidStats.RecordKill(data, true, locationId);
            Defeated?.Invoke();
        }

        protected void DropLoot()
        {
            if (pickupPrefab == null)
            {
                return;
            }

            if (lootTable != null)
            {
                foreach (ItemStack stack in lootTable.Roll())
                {
                    SpawnPickup(stack.item, stack.count, 2.5f);
                }
            }

            if (radioPart != null && !PlayerHasRadioPart() && Random.value < radioPartChance)
            {
                SpawnPickup(radioPart, 1, 1.2f);
                Debug.Log("[Boss] Выпала деталь для радио: " + radioPart.devName);
            }
        }

        /// <summary>Деталь уже есть (в рейде, в рюкзаке героя, на складе или стоит в радиовышке) — второй раз не выпадает.</summary>
        private bool PlayerHasRadioPart()
        {
            if (target != null && target.TryGetComponent(out Inventory inventory) && inventory.Count(radioPart) > 0)
            {
                return true;
            }

            GameSession session = GameSession.Instance;
            if (session.IsRadioPartInstalled(radioPart) || session.CountInStash(radioPart) > 0)
            {
                return true;
            }
            foreach (ItemStack stack in session.Carried)
            {
                if (stack != null && stack.item == radioPart && stack.count > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void SpawnPickup(ItemData item, int count, float spread)
        {
            Vector2 offset = Random.insideUnitCircle * spread;
            var position = new Vector3(transform.position.x + offset.x, 0.35f, transform.position.z + offset.y);
            ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
            pickup.Setup(item, count);
        }

        // ---------- Помощники для атак ----------

        protected Health FindPlayer()
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Team == Team.Player && all[i].IsAlive)
                {
                    return all[i];
                }
            }
            return null;
        }

        protected float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        protected void FaceTowards(Vector3 point, float degreesPerSecond = 240f)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(d), degreesPerSecond * Time.deltaTime);
            }
        }

        protected void MoveTo(Vector3 point)
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(point);
            }
        }

        protected void StopMoving()
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
        }
    }
}
