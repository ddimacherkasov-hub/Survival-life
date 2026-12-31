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
        [Tooltip("Босс этажа, а не хозяин локации: победа идёт только в его счётчик (boss_kills:<id>), локация пройденной не становится")]
        [SerializeField] private bool guardsFloor;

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
        [Tooltip("Деталь для радио (сюжет). Шансы — Resources/RaidDanger.asset")]
        [SerializeField] private ItemData radioPart;

        [Header("Вдвоём")]
        [Tooltip("Второй босс той же схватки: победа и добыча одни на двоих. Кто выходит позже, в сцене выключен")]
        [SerializeField] private BossBase partner;

        [Header("Предупреждения")]
        [SerializeField] protected Material telegraphMaterial;

        protected NavMeshAgent agent;
        protected Health health;
        protected Health target;
        private float slowFactor = 1f;
        private float slowUntil;

        public string NameKey => nameKey;
        public string LocationId => locationId;
        public ZombieData Data => data;
        public Health Health => health;
        public bool IsAwake { get; private set; }
        public bool IsEnraged { get; private set; }
        public bool IsFrenzied { get; private set; }
        /// <summary>Оглушён: врезался в колонну (Мясник, Вахтёр).</summary>
        public virtual bool IsStunned => false;
        public bool IsDead => health != null && !health.IsAlive;

        /// <summary>Бой окончен без смерти (главарь рейдеров ранен и сбежал).</summary>
        public bool IsFinished { get; private set; }

        /// <summary>Ключ подписи после боя на полоске здоровья («ПОВЕРЖЕН» / «РАНЕН И СБЕЖАЛ»).</summary>
        public virtual string DefeatedTextKey => "ui.boss.defeated";

        /// <summary>Отмечать ли локацию «босс побеждён» (MarkBossDefeated). Главаря рейдеров — нет: он возвращается.</summary>
        protected virtual bool MarksLocationDefeated => !guardsFloor;

        public event Action Awakened;
        public event Action Enraged;
        /// <summary>Третья фаза: здоровья почти не осталось, бьёт ещё чаще.</summary>
        public event Action Frenzied;
        public event Action Defeated;
        /// <summary>В бой вышел второй босс (<see cref="Partner"/>).</summary>
        public event Action<BossBase> Joined;

        public BossBase Partner => partner;
        /// <summary>Схватка окончена: босс повержен, а если их двое — то оба.</summary>
        public bool FightOver => IsFinished || IsDead && !PartnerFights;
        private bool PartnerFights => partner != null && !partner.IsDead; // ещё не вышел — тоже считается

        /// <summary>Жёсткость босса из Data/Bosses; null — дерётся как задано в сцене.</summary>
        protected BossDifficulty Hard { get; private set; }

        protected float SpeedMultiplier => (IsEnraged ? enragedSpeedMultiplier : 1f) * slowFactor * RaidDanger.EnemySpeed * (Hard != null ? Hard.speed : 1f);
        protected float CooldownMultiplier => (IsEnraged ? enragedCooldownMultiplier : 1f) * RaidDanger.BossCooldown *
                                              (Hard != null ? Hard.cooldown * (IsFrenzied ? Hard.frenzyCooldown : 1f) : 1f);
        /// <summary>Пора ли бить двойными ударами (второй топот, волна, веер).</summary>
        protected bool Combos => Hard != null && (IsEnraged || Hard.comboFromStart);
        protected int ExtraShots => Hard != null ? Hard.extraShots : 0;
        protected int ExtraMinions => Hard != null ? Hard.extraMinions : 0;
        protected float EnrageThreshold => Hard != null && Hard.enrageAt > 0f ? Hard.enrageAt : enrageThreshold;
        protected float BodyScale => data != null ? data.scale : 1f;

        /// <summary>3D-модель (null — кубики). Наследники могут звать Visual.Attack() на своих атаках.</summary>
        protected CharacterVisual Visual { get; private set; }

        protected virtual void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (data != null)
            {
                Hard = data.bossDifficulty != null && data.bossDifficulty.enabled ? data.bossDifficulty : null;
                health.Configure(data.maxHealth * (Hard != null ? Hard.health : 1f) * RaidDanger.BossHealth, data.aimPriority);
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
            TrackTarget();

            if (!IsAwake)
            {
                if (target != null && FlatDistance(target.transform.position) <= wakeRadius)
                {
                    Wake();
                }
                return;
            }

            if (!IsEnraged && health.Current <= health.Max * EnrageThreshold)
            {
                Enrage();
            }

            if (!IsFrenzied && Hard != null && health.Current <= health.Max * Hard.frenzyAt)
            {
                Frenzy();
            }
            TickAmmoDrops();
            TickBarrage();

            if (agent.enabled && agent.isOnNavMesh && data != null)
            {
                agent.speed = data.chaseSpeed * SpeedMultiplier;
            }

            TickAwake();
        }

        private void Enrage()
        {
            IsEnraged = true;
            OnEnraged();
            Enraged?.Invoke();
        }

        private void Frenzy()
        {
            IsFrenzied = true;
            nextBarrage = Mathf.Min(nextBarrage, Time.time + 1f); // начинается сразу с серии
            IsometricCameraFollow.ShakeMain(0.35f, 0.6f);
            Frenzied?.Invoke();
        }

        // ---------- Двое ----------

        /// <summary>Вывести второго босса в бой: включает его в этой точке и будит.</summary>
        public void CallPartner(Vector3 at)
        {
            if (partner == null || partner.gameObject.activeSelf)
            {
                return;
            }
            partner.transform.position = at + Vector3.up * partner.BodyScale;
            partner.gameObject.SetActive(true);
            partner.Wake();
            Joined?.Invoke(partner);
            if (IsDead)
            {
                partner.LoseMate();
            }
        }

        /// <summary>Напарник пал: ярость сразу, а кто уже в ярости — бешенство.</summary>
        private void LoseMate()
        {
            OnPartnerDied();
            if (!IsEnraged)
            {
                Enrage();
            }
            else if (!IsFrenzied && Hard != null)
            {
                Frenzy();
            }
        }

        /// <summary>Напарник пал, бой продолжается в одиночку.</summary>
        protected virtual void OnPartnerDied()
        {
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
            nextBarrage = Time.time + FirstBarrage;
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

            bool mateFights = PartnerFights; // победа и добыча — когда пали оба
            if (!mateFights)
            {
                DropLoot();
            }
            SurvivalLife.Player.RaidXp.ReportKill(data);
            SurvivalLife.Raid.RaidStats.RecordKill(data, !mateFights, locationId);
            if (!mateFights && !string.IsNullOrEmpty(locationId) && MarksLocationDefeated)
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
            if (mateFights)
            {
                if (partner.gameObject.activeSelf)
                {
                    partner.LoseMate();
                }
                return; // тело лежит до конца боя
            }
            Defeated?.Invoke();
            Destroy(gameObject, 8f);
            if (partner != null)
            {
                partner.Defeated?.Invoke();
                Destroy(partner.gameObject, 8f);
            }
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

            DropRadioPart();
        }

        /// <summary>Вызывать до <see cref="SurvivalLife.Raid.RaidStats.RecordKill"/>: эта победа в прошлые ещё не входит.</summary>
        private void DropRadioPart()
        {
            if (radioPart == null || PlayerHasRadioPart())
            {
                return;
            }
            GameSession session = GameSession.Instance;
            float chance = session.RadioPartChance(radioPart, locationId);
            if (chance >= 1f || Random.value < chance)
            {
                // Не за стеной и не в машине: до детали герой должен дойти
                Vector2 offset = Random.insideUnitCircle * 1.2f;
                Vector3 point = transform.position + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit from, 3f, NavMesh.AllAreas))
                {
                    point = NavMesh.Raycast(from.position, from.position + new Vector3(offset.x, 0f, offset.y), out NavMeshHit wall, NavMesh.AllAreas)
                        ? wall.position : from.position + new Vector3(offset.x, 0f, offset.y);
                }
                Instantiate(pickupPrefab, new Vector3(point.x, 0.35f, point.z), Quaternion.identity).Setup(radioPart, 1);
                UI.PickupFeed.Tell(radioPart.icon, Localization.Loc.Get("ui.raid.part_dropped"));
                return;
            }
            float next = session.DangerSettings.RadioPartChance(session.WinsAt(locationId) + 1);
            UI.PickupFeed.Tell(radioPart.icon, next < 1f
                ? Localization.Loc.Format("ui.raid.part_missed", Mathf.RoundToInt(next * 100f))
                : Localization.Loc.Get("ui.raid.part_next"));
        }

        /// <summary>Деталь уже есть (в рейде, в рюкзаке героя, на складе или стоит в радиовышке) — второй раз не выпадает.</summary>
        private bool PlayerHasRadioPart()
        {
            if (target != null && target.TryGetComponent(out Inventory inventory) && inventory.Count(radioPart) > 0)
            {
                return true;
            }

            return GameSession.Instance.HasRadioPart(radioPart);
        }

        private void SpawnPickup(ItemData item, int count, float spread)
        {
            Vector2 offset = Random.insideUnitCircle * spread;
            Vector3 position = LootPlace(new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.y));
            position.y = 0.35f;
            ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
            pickup.Setup(item, count);
        }

        /// <summary>Куда упадёт вещь. Паромщик и Капитан гибнут и в воде: оттуда добычу не достать, она ложится на настил.</summary>
        protected virtual Vector3 LootPlace(Vector3 at) => at;

        // ---------- Патроны в бою ----------

        private const float AmmoMiss = 0.75f;    // доля пуль в цель, под которую считается горсть
        private const float AmmoReach = 7f;      // не дальше от героя: за ними надо сбегать, но не через весь зал
        private float nextAmmoCheck;
        private float nextAmmoDrop;
        private int ammoTurn;
        private ItemPickup lastAmmo;             // прошлая горсть; пока лежит — новой нет

        /// <summary>
        /// У героя кончаются патроны ко всем стволам с собой — из босса выпадает горсть, чтобы бой можно было продолжить.
        /// Патронов хватает — не падает ничего.
        /// </summary>
        private void TickAmmoDrops()
        {
            if (Hard == null || Hard.ammoShare <= 0f || pickupPrefab == null || target == null || lastAmmo != null ||
                Time.time < nextAmmoDrop || Time.time < nextAmmoCheck)
            {
                return;
            }
            nextAmmoCheck = Time.time + 0.5f;
            if (!target.TryGetComponent(out PlayerShooter shooter) || shooter.DamageLeft() > Hard.ammoLow)
            {
                return;
            }

            // Горсть — к одному стволу, в следующий раз к другому. К пистолету — если ничего лучше нет. К гранатомёту — никогда:
            // снаряды только делают в Мастерской, иначе он слишком силён. Энергоячейки — тоже: их делает одна Нора
            var guns = new System.Collections.Generic.List<WeaponData>();
            foreach (WeaponData gun in shooter.Weapons)
            {
                if (gun != null && gun.ammoItem != null && gun.projectile == null && !gun.UsesCells && gun != shooter.StarterWeapon)
                {
                    guns.Add(gun);
                }
            }
            if (guns.Count == 0 && shooter.StarterWeapon != null && shooter.StarterWeapon.ammoItem != null &&
                System.Linq.Enumerable.Contains(shooter.Weapons, shooter.StarterWeapon))
            {
                guns.Add(shooter.StarterWeapon);
            }
            if (guns.Count == 0)
            {
                return;
            }
            WeaponData lucky = guns[ammoTurn++ % guns.Count];
            float perShot = shooter.StatsOf(lucky).ShotDamage * AmmoMiss * (1f - (data != null ? data.armor : 0f));
            SpawnAmmo(lucky.ammoItem, Mathf.CeilToInt(health.Max * Hard.ammoShare / Mathf.Max(1f, perShot)));
            nextAmmoDrop = Time.time + Hard.ammoPause;
        }

        /// <summary>Падают между боссом и героем — туда, куда герой точно может дойти.</summary>
        private void SpawnAmmo(ItemData ammo, int count)
        {
            Vector3 hero = target.transform.position;
            Vector3 way = transform.position - hero;
            way.y = 0f;
            way = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * Vector3.ClampMagnitude(way * 0.6f, AmmoReach);
            if (!NavMesh.SamplePosition(hero, out NavMeshHit from, 2f, NavMesh.AllAreas))
            {
                from.position = hero;
            }
            Vector3 point = from.position + way;
            if (NavMesh.Raycast(from.position, point, out NavMeshHit wall, NavMesh.AllAreas))
            {
                point = wall.position;
            }
            lastAmmo = Instantiate(pickupPrefab, new Vector3(point.x, 0.35f, point.z), Quaternion.identity);
            lastAmmo.Setup(ammo, count);
        }

        // ---------- Серия ударов ----------

        private const float FirstBarrage = 6f;
        private float nextBarrage;
        private float nextBarrageShot;
        private int barrageLeft;
        private int barrageShot;

        /// <summary>Пора начинать серию (замах показывает наследник, потом зовёт <see cref="StartBarrage"/>).</summary>
        protected bool BarrageDue(float range) => Hard != null && Hard.barrageCooldown > 0f && Hard.barrageShots > 0 && barrageLeft <= 0 &&
                                                  Time.time >= nextBarrage && target != null && FlatDistance(target.transform.position) <= range;

        /// <summary>Удары посыпались. Босс при этом свободен: идёт и бьёт дальше.</summary>
        protected void StartBarrage()
        {
            barrageLeft = Hard.barrageShots + RaidDanger.BossExtraBarrage + (IsFrenzied ? 2 : 0);
            barrageShot = 0;
            nextBarrageShot = Time.time;
            nextBarrage = Time.time + barrageLeft * Hard.barrageInterval + Hard.barrageCooldown * CooldownMultiplier;
        }

        private void TickBarrage()
        {
            if (barrageLeft <= 0 || Time.time < nextBarrageShot)
            {
                return;
            }
            if (target == null)
            {
                barrageLeft = 0;
                return;
            }
            barrageLeft--;
            nextBarrageShot = Time.time + Hard.barrageInterval;
            // По очереди: под ноги и на опережение. Стоишь — попадает всё, бежишь по прямой — половина
            BarrageShot(barrageShot++ % 2 == 0 ? target.transform.position : LeadPoint(Hard.barrageFlight));
        }

        /// <summary>Один удар серии: чем и откуда — у каждого босса своё.</summary>
        protected virtual void BarrageShot(Vector3 point)
        {
        }

        /// <summary>Снаряд серии по дуге: красный круг ровно там и на столько, где и когда ударит.</summary>
        protected void BarrageDebris(Vector3 from, Vector3 point, Material material, GameObject model, float size, Action<Vector3> landed = null)
        {
            TelegraphMarker.Spawn(point, Hard.barrageRadius, Hard.barrageFlight, telegraphMaterial);
            BossDebris.Launch(from, point, Hard.barrageFlight, Hard.barrageRadius, Hard.barrageDamage * RaidDanger.BossDamage, material, size, landed, model);
        }

        // ---------- Помощники для атак ----------

        /// <summary>Урон удара с учётом жёсткости босса и уровня опасности.</summary>
        protected float Damage(float amount) => amount * (Hard != null ? Hard.damage : 1f) * RaidDanger.BossDamage;

        /// <summary>Урон удара по линии: на жёсткость не умножается, на уровень опасности — да.</summary>
        protected float LineDamage => Hard != null ? Hard.lineDamage * RaidDanger.BossDamage : 0f;

        private Health trackedTarget;
        private Vector3 trackedPosition;
        private Vector3 targetVelocity;

        /// <summary>Куда и как быстро бежит герой. Отброс и рывки не считаем: быстрее бега герой сам не бывает.</summary>
        private void TrackTarget()
        {
            if (target == null || Time.deltaTime <= 0f)
            {
                return;
            }
            Vector3 now = target.transform.position;
            if (trackedTarget == target)
            {
                Vector3 velocity = (now - trackedPosition) / Time.deltaTime;
                velocity.y = 0f;
                targetVelocity = Vector3.Lerp(targetVelocity, Vector3.ClampMagnitude(velocity, 6.5f), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            trackedTarget = target;
            trackedPosition = now;
        }

        /// <summary>Где герой окажется через <paramref name="seconds"/>, если не свернёт (не дальше стены).</summary>
        protected Vector3 LeadPoint(float seconds)
        {
            Vector3 here = target.transform.position;
            if (Hard == null || Hard.lead <= 0f)
            {
                return here;
            }
            Vector3 there = here + targetVelocity * (seconds * Hard.lead);
            return NavMesh.Raycast(here, there, out NavMeshHit wall, NavMesh.AllAreas) && wall.hit
                ? new Vector3(wall.position.x, here.y, wall.position.z)
                : there;
        }

        /// <summary>Попадает ли точка в полосу удара.</summary>
        protected static bool InLine(Vector3 point, Vector3 start, Vector3 direction, float length, float width)
        {
            Vector3 d = point - start;
            d.y = 0f;
            float along = Vector3.Dot(d, direction);
            return along >= 0f && along <= length && (d - direction * along).magnitude <= width * 0.5f;
        }

        private readonly RaycastHit[] wayHits = new RaycastHit[16];

        /// <summary>Сколько метров по прямой до стены (зомби и герой не мешают).</summary>
        protected float ClearWay(Vector3 direction, float length)
        {
            Vector3 from = new Vector3(transform.position.x, 1.2f, transform.position.z);
            int count = Physics.RaycastNonAlloc(from, direction, wayHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (wayHits[i].distance < length && wayHits[i].collider.GetComponentInParent<Health>() == null)
                {
                    length = wayHits[i].distance;
                }
            }
            return length;
        }

        private readonly RaycastHit[] castHits = new RaycastHit[16];

        /// <summary>
        /// Расстояние до препятствия по направлению (сфера размером с босса). Зомби, свои коллайдеры
        /// и герой (слой Ignore Raycast) не считаются.
        /// </summary>
        protected float DistanceToObstacle(Vector3 direction, float maxDistance, out Collider hitCollider)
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

        protected static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        /// <summary>
        /// Начать удар по линии в сторону героя: красная полоса на земле. false — герой слишком близко, далеко или за стеной.
        /// </summary>
        protected bool TryAimLine(float minRange, float windup, out Vector3 direction, out float length)
        {
            direction = target.transform.position - transform.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            length = 0f;
            if (Hard == null || Hard.lineCooldown <= 0f || distance < minRange || distance > Hard.lineLength)
            {
                return false;
            }
            direction /= distance;
            length = ClearWay(direction, Hard.lineLength);
            if (length < distance)
            {
                return false;
            }
            TelegraphMarker.SpawnLine(transform.position, direction, length, Hard.lineWidth, windup, telegraphMaterial);
            return true;
        }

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
