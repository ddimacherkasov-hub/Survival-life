using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Кладка Матки: пока Матка проснулась и жива, раз в несколько секунд выводит личинку.
    /// Пули её почти не берут, огонь — ×3 (Молотов, зажигательные патроны). Сожгли — подкрепление отсюда прекращается.
    /// Автоприцел её не цепляет (Team Neutral) — поджигать прицельно.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class EggClutch : MonoBehaviour, IDamageModifier
    {
        [SerializeField] private BossBase mother;
        [SerializeField] private ZombieAI larvaPrefab;
        [SerializeField] private float spawnInterval = 12f;
        [SerializeField] private float enragedSpawnInterval = 8f;
        [SerializeField] private int maxAliveFromHere = 2;
        [Header("Урон по кладке")]
        [SerializeField] private float physicalMultiplier = 0.1f;
        [SerializeField] private float fireMultiplier = 3f;
        [SerializeField] private float explosiveMultiplier = 1f;
        [SerializeField] private GameObject visual;

        private Health health;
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
            if (IsDestroyed || mother == null || !mother.IsAwake || mother.IsDead || larvaPrefab == null)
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
            nextSpawn = Time.time + (mother.IsEnraged ? enragedSpawnInterval : spawnInterval);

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
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                NoiseEvents.Emit(player.transform.position, 40f);
            }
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
