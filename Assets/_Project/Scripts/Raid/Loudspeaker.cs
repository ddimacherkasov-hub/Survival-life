using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Громкоговоритель Луна-парка: по команде Конферансье играет марш — рядом появляются «зрители»
    /// (зомби) и все в округе бегут на музыку. Прострелил (Health Neutral) — отсюда волн больше нет.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Loudspeaker : MonoBehaviour
    {
        [SerializeField] private ZombieAI[] spectatorPrefabs = new ZombieAI[0];
        [SerializeField] private int spectatorsPerMarch = 2;
        [SerializeField] private float spawnRadius = 3f;
        [SerializeField] private float marchNoiseRadius = 35f;
        [SerializeField] private GameObject cone;
        [SerializeField] private Material confettiMaterial;
        [Header("Сам по себе (по парку, без Конферансье)")]
        [Tooltip("Раз в столько секунд играет марш сам, если герой рядом (0 — только по команде босса)")]
        [SerializeField] private float autoInterval;
        [SerializeField] private float autoRange = 45f;

        private Transform player;
        private float nextAuto;

        private Health health;
        private float pulseUntil;
        private Vector3 coneScale;

        public bool IsBroken => health != null && !health.IsAlive;

        private void Awake()
        {
            health = GetComponent<Health>();
            if (cone != null)
            {
                coneScale = cone.transform.localScale;
            }
        }

        private void OnEnable() => health.Died += OnBroken;
        private void OnDisable() => health.Died -= OnBroken;

        /// <summary>Марш: зрители появляются у громкоговорителя и бегут к герою (шум у героя).</summary>
        public void PlayMarch(int extra = 0)
        {
            if (IsBroken)
            {
                return;
            }
            pulseUntil = Time.time + 2f;
            int count = spectatorsPerMarch + extra;
            for (int i = 0; i < count && spectatorPrefabs.Length > 0; i++)
            {
                ZombieAI prefab = spectatorPrefabs[Random.Range(0, spectatorPrefabs.Length)];
                if (prefab == null)
                {
                    continue;
                }
                Vector2 offset = Random.insideUnitCircle.normalized * spawnRadius;
                var position = new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.y);
                Instantiate(prefab, position, Quaternion.identity);
            }
            NoiseEvents.Emit(transform.position, marchNoiseRadius);
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                NoiseEvents.Emit(player.transform.position, marchNoiseRadius);
            }
        }

        private void Update()
        {
            if (autoInterval > 0f && !IsBroken)
            {
                AutoMarch();
            }
            if (cone == null || IsBroken)
            {
                return;
            }
            // Пока играет — «дышит»
            float k = Time.time < pulseUntil ? 1f + Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.25f : 1f;
            cone.transform.localScale = coneScale * k;
        }

        /// <summary>Громкоговоритель в парке: играет сам, пока герой в округе (собирает «зрителей»).</summary>
        private void AutoMarch()
        {
            if (player == null)
            {
                GameObject go = GameObject.FindWithTag("Player");
                player = go != null ? go.transform : null;
                nextAuto = Time.time + Random.Range(4f, autoInterval);
                return;
            }
            if (Time.time < nextAuto)
            {
                return;
            }
            nextAuto = Time.time + autoInterval;
            if ((player.position - transform.position).sqrMagnitude <= autoRange * autoRange)
            {
                PlayMarch();
            }
        }

        private void OnBroken()
        {
            if (cone != null)
            {
                cone.transform.localScale = coneScale;
                cone.transform.localRotation *= Quaternion.Euler(50f, 0f, 20f); // покосился
            }
            ConfettiBurst.Spawn(transform.position, 12, confettiMaterial, 4f);
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
        }
    }
}
