using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Пироман — босс Нефтебазы. Обугленный гигант, огню не поддаётся (ZombieData.fireMultiplier 0),
    /// кислота бьёт ×2 (acidMultiplier 2) — прострелить цистерну с кислотой и заманить в лужу.
    /// - Огненный след: где прошёл, остаётся горящая полоса.
    /// - Огненная волна: красный круг вокруг, потом кольцо огня до края круга — уйти за край.
    /// - Горящие обломки по дуге: на месте падения горит.
    /// - Удар вблизи поджигает.
    /// Ярость (50% HP): след горит дольше, волны чаще, обломки по два.
    /// Модель (клипы Wave, Throw, Slam) и огонь на ней (<see cref="PyroFire"/>) только показывают атаки: урон и время — отсюда.
    /// </summary>
    public class BossPyro : BossBase
    {
        private enum PyroAction
        {
            None,
            WaveWindup,
            ThrowWindup,
        }

        [Header("Огненный след")]
        [SerializeField] private float trailInterval = 0.5f;
        [SerializeField] private float trailRadius = 1.3f;
        [SerializeField] private float trailDuration = 7f;
        [SerializeField] private float enragedTrailDuration = 11f;
        [SerializeField] private float trailDps = 9f;
        [SerializeField] private Material hazardMaterial;

        [Header("Огненная волна")]
        [SerializeField] private float waveCooldown = 8f;
        [SerializeField] private float waveTriggerRange = 7f;
        [SerializeField] private float waveRadius = 10f;
        [SerializeField] private float waveWindup = 1.2f;
        [SerializeField] private float waveDuration = 0.9f;
        [SerializeField] private float waveDamage = 25f;
        [SerializeField] private float waveBurnDps = 6f;
        [SerializeField] private float waveBurnDuration = 3f;
        [SerializeField] private Material flameMaterial;

        [Header("Горящие обломки")]
        [SerializeField] private float throwCooldown = 5.5f;
        [SerializeField] private float throwMinRange = 8f;
        [SerializeField] private float throwMaxRange = 24f;
        [SerializeField] private float throwWindup = 0.5f;
        [SerializeField] private float throwFlightTime = 1.1f;
        [SerializeField] private float throwRadius = 2f;
        [SerializeField] private float throwDamage = 20f;
        [SerializeField] private float throwFireRadius = 2.2f;
        [SerializeField] private float throwFireDuration = 6f;
        [SerializeField] private Material debrisMaterial;
        [Tooltip("Горящий уголь (только вид, без коллайдеров); пусто — кубик")]
        [SerializeField] private GameObject debrisModel;

        [Header("Удар вблизи")]
        [SerializeField] private float meleeBurnDps = 6f;
        [SerializeField] private float meleeBurnDuration = 3f;

        private PyroAction current = PyroAction.None;
        private float actionEndTime;
        private Vector3 throwTarget;
        private float nextTrail;
        private float nextWave;
        private float nextThrow;
        private float nextMelee;
        private Vector3 lastTrailPoint;

        // Только вид: огонь на модели, замах рукой, уголь в руке перед броском
        private const float DebrisSize = 0.8f;
        private const float GrabAt = 0.36f; // доля замаха броска, когда рука в топке
        private readonly MeleeSwing swing = new MeleeSwing("Slam", 0.45f);
        private PyroFire fire;
        private Transform heldDebris;

        protected override void Awake()
        {
            base.Awake();
            fire = PyroFire.Attach(Visual);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            DropHeldDebris();
        }

        protected override void Start()
        {
            base.Start();
            nextWave = Time.time + 3f;
            nextThrow = Time.time + 1.5f;
            lastTrailPoint = transform.position;
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            if (fire != null)
            {
                fire.Enraged = true;
            }
        }

        protected override void OnBossDied()
        {
            DropHeldDebris();
            if (fire != null)
            {
                fire.Die();
            }
        }

        protected override void TickAwake()
        {
            TickTrail();
            if (fire != null)
            {
                fire.Awakened = true;
            }
            if (target != null)
            {
                swing.Track(FlatDistance(target.transform.position));
            }

            if (current != PyroAction.None)
            {
                StopMoving();
                if (current == PyroAction.ThrowWindup)
                {
                    FaceTowards(throwTarget);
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
            FaceTowards(targetPos);

            if (distance <= waveTriggerRange && Time.time >= nextWave)
            {
                StartWave();
                return;
            }

            if (distance >= throwMinRange && distance <= throwMaxRange && Time.time >= nextThrow)
            {
                current = PyroAction.ThrowWindup;
                actionEndTime = Time.time + throwWindup;
                throwTarget = targetPos;
                Visual?.Action("Throw", throwWindup); // выхватывает уголь из топки, отпускает к концу замаха
                return;
            }

            float meleeRange = data != null ? data.attackRange : 3f;
            swing.Show(Visual, distance, meleeRange, nextMelee, nextWave);
            if (distance <= meleeRange)
            {
                StopMoving();
                if (Time.time >= nextMelee)
                {
                    swing.Landed(Visual);
                    target.TakeDamage(data != null ? data.attackDamage : 25f);
                    BurnEffect.Apply(target, meleeBurnDps, meleeBurnDuration);
                    nextMelee = Time.time + (data != null ? data.attackCooldown : 1.6f) * CooldownMultiplier;
                }
                return;
            }

            MoveTo(targetPos);
        }

        /// <summary>Где прошёл — горит (по точкам, не чаще trailInterval и не ближе 1 м друг к другу).</summary>
        private void TickTrail()
        {
            if (Time.time < nextTrail)
            {
                return;
            }
            Vector3 here = transform.position;
            Vector3 moved = here - lastTrailPoint;
            moved.y = 0f;
            if (moved.sqrMagnitude < 1f)
            {
                return;
            }
            nextTrail = Time.time + trailInterval;
            lastTrailPoint = here;
            SpawnFire(here, trailRadius, IsEnraged ? enragedTrailDuration : trailDuration, trailDps);
        }

        private void SpawnFire(Vector3 position, float radius, float duration, float dps)
        {
            var zone = new GameObject("PyroFire");
            zone.transform.position = new Vector3(position.x, 0f, position.z);
            zone.AddComponent<HazardZone>().Setup(radius, duration, dps, 1f, hazardMaterial,
                new Color(1f, 0.4f, 0.08f), new Color(1f, 0.75f, 0.2f), DamageType.Fire, 3f, 2f);
        }

        private void StartWave()
        {
            current = PyroAction.WaveWindup;
            float windup = waveWindup * (IsEnraged ? 0.85f : 1f);
            actionEndTime = Time.time + windup;
            TelegraphMarker.Spawn(transform.position, waveRadius, windup, telegraphMaterial, transform);
            Visual?.Action("Wave", windup); // раскрывает топку, когда круг заполнился
            if (fire != null)
            {
                fire.Charge(windup);
            }
        }

        private void FinishAction()
        {
            PyroAction finished = current;
            current = PyroAction.None;

            if (finished == PyroAction.WaveWindup)
            {
                FireWave.Spawn(transform.position, waveRadius, waveDuration, waveDamage, waveBurnDps,
                    waveBurnDuration, flameMaterial);
                if (fire != null)
                {
                    fire.Blast();
                }
                IsometricCameraFollow.ShakeMain(0.35f, 0.4f);
                NoiseEvents.Emit(transform.position, 20f);
                nextWave = Time.time + waveCooldown * CooldownMultiplier;
                nextMelee = Time.time + 0.5f;
            }
            else if (finished == PyroAction.ThrowWindup)
            {
                ThrowDebris();
                nextThrow = Time.time + throwCooldown * CooldownMultiplier;
            }
        }

        private void ThrowDebris()
        {
            // С моделью уголь летит из руки, с кубиками — от макушки. Точка и время падения те же
            Vector3 origin = heldDebris != null ? heldDebris.position : transform.position + Vector3.up * 2.2f * BodyScale;
            Quaternion? held = heldDebris != null ? heldDebris.rotation : null;
            DropHeldDebris();
            int count = IsEnraged ? 2 : 1;
            Vector3 dir = throwTarget - transform.position;
            dir.y = 0f;
            Vector3 side = dir.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, dir.normalized) : Vector3.right;

            for (int i = 0; i < count; i++)
            {
                Vector3 point = throwTarget + (count > 1 ? side * (i == 0 ? -2.5f : 2.5f) : Vector3.zero);
                TelegraphMarker.Spawn(point, throwRadius, throwFlightTime, telegraphMaterial);
                BossDebris.Launch(origin, point, throwFlightTime, throwRadius, throwDamage, debrisMaterial, DebrisSize,
                    landed => SpawnFire(landed, throwFireRadius, throwFireDuration, trailDps + 2f), debrisModel, held);
            }
        }

        // ---------- Вид атак (3D-модель) ----------

        /// <summary>Уголь в большой руке: появляется, когда рука в топке, и едет с ладонью до броска.</summary>
        private void LateUpdate()
        {
            if (current != PyroAction.ThrowWindup || fire == null || IsDead)
            {
                DropHeldDebris();
                return;
            }
            if (Time.time < actionEndTime - throwWindup * (1f - GrabAt))
            {
                return;
            }
            if (heldDebris == null)
            {
                heldDebris = BossDebris.CreateChunk(fire.PalmPosition, debrisMaterial, DebrisSize, debrisModel).transform;
                fire.Grab();
            }
            heldDebris.SetPositionAndRotation(fire.PalmPosition, fire.PalmRotation);
        }

        private void DropHeldDebris()
        {
            if (heldDebris != null)
            {
                Destroy(heldDebris.gameObject);
                heldDebris = null;
            }
        }
    }
}
