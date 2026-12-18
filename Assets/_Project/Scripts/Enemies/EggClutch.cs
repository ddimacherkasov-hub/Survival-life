using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Кладка: раз в несколько секунд выводит личинку — у Матки, пока она проснулась и жива; кладки по карте
    /// (без Матки) — пока герой ближе <see cref="wakeDistance"/>. Огонь — ×3 (лучше всего), взрыв — ×2,
    /// пули — слабо (<see cref="physicalMultiplier"/>), но тоже берут. Уничтожили — подкрепление отсюда прекращается.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class EggClutch : MonoBehaviour, IDamageModifier
    {
        [SerializeField] private BossBase mother;
        [SerializeField] private ZombieAI larvaPrefab;
        [SerializeField] private float spawnInterval = 12f;
        [SerializeField] private float enragedSpawnInterval = 8f;
        [SerializeField] private int maxAliveFromHere = 2;
        [Tooltip("Кладка без Матки (по карте): выводит личинок, только когда герой ближе")]
        [SerializeField] private float wakeDistance = 28f;
        [Tooltip("Шум в точке героя при рождении личинки (зовёт её к герою)")]
        [SerializeField] private float callNoise = 40f;
        [Header("Урон по кладке")]
        [SerializeField] private float physicalMultiplier = 0.35f;
        [SerializeField] private float fireMultiplier = 3f;
        [SerializeField] private float explosiveMultiplier = 2f;
        [SerializeField] private GameObject visual;

        private Health health;
        private Transform player;
        private float nextSpawn;
        private readonly System.Collections.Generic.List<ZombieAI> spawned = new System.Collections.Generic.List<ZombieAI>();

        public bool IsDestroyed => health != null && !health.IsAlive;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += OnDied;
        private void OnDisable() => health.Died -= OnDied;

        public float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            switch (type)
            {
                case DamageType.Fire: return amount * fireMultiplier;
                case DamageType.Explosive: return amount * explosiveMultiplier;
                case DamageType.Acid: return 0f;
                default: return amount * physicalMultiplier;
            }
        }

        private void Update()
        {
            if (IsDestroyed || larvaPrefab == null || !Active())
            {
                return;
            }
            if (nextSpawn <= 0f)
            {
                nextSpawn = Time.time + 3f; // первая личинка вскоре после пробуждения
                return;
            }
            if (Time.time < nextSpawn)
            {
                return;
            }
            nextSpawn = Time.time + (mother != null && mother.IsEnraged ? enragedSpawnInterval : spawnInterval);

            spawned.RemoveAll(z => z == null || z.IsDead);
            if (spawned.Count >= maxAliveFromHere)
            {
                return;
            }
            Vector2 offset = Random.insideUnitCircle.normalized * 1.5f;
            var position = new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.y);
            ZombieAI larva = Instantiate(larvaPrefab, position, Quaternion.identity);
            spawned.Add(larva);
            // Личинка бежит к герою: шум в точке героя
            if (player != null)
            {
                NoiseEvents.Emit(player.position, callNoise);
            }
        }

        /// <summary>У Матки — пока она проснулась; кладка по карте — пока герой рядом.</summary>
        private bool Active()
        {
            if (player == null)
            {
                GameObject go = GameObject.FindWithTag("Player");
                player = go != null ? go.transform : null;
            }
            if (mother != null)
            {
                return mother.IsAwake && !mother.IsDead;
            }
            if (player == null)
            {
                return false;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= wakeDistance * wakeDistance;
        }

        private void OnDied()
        {
            if (visual != null)
            {
                visual.transform.localScale *= 0.4f;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            IsometricCameraFollow.ShakeMain(0.15f, 0.2f);
        }
    }
}
