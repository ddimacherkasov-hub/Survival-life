using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Держит на уровне заданное количество зомби: на старте спавнит, погибших заменяет через паузу.
    /// Спавнит в точке подальше от героя. Тип зомби выбирается случайно по весам из <see cref="variants"/>.
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
        [Serializable]
        public class Variant
        {
            public ZombieAI prefab;
            [Min(0f)] public float weight = 1f;
        }

        [Tooltip("Типы зомби и как часто каждый появляется")]
        [SerializeField] private List<Variant> variants = new List<Variant>();
        [Tooltip("Запасной вариант, если список пуст")]
        [SerializeField] private ZombieAI zombiePrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private int maxAlive = 4;
        [SerializeField] private float respawnDelay = 5f;
        [SerializeField] private float minDistanceFromPlayer = 12f;

        private readonly List<ZombieAI> alive = new List<ZombieAI>();
        private float missingSince = -1f;
        private Transform player;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;

            for (int i = 0; i < maxAlive; i++)
            {
                Spawn();
            }
        }

        private void Update()
        {
            alive.RemoveAll(z => z == null || z.IsDead);

            if (alive.Count >= maxAlive)
            {
                missingSince = -1f;
                return;
            }

            if (missingSince < 0f)
            {
                missingSince = Time.time;
            }
            else if (Time.time - missingSince >= respawnDelay)
            {
                Spawn();
                missingSince = -1f;
            }
        }

        private void Spawn()
        {
            ZombieAI prefab = PickPrefab();
            if (prefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                return;
            }

            Transform point = PickSpawnPoint();
            ZombieAI zombie = Instantiate(prefab, point.position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            zombie.name = prefab.name + "_" + Time.frameCount + "_" + alive.Count;
            alive.Add(zombie);
        }

        /// <summary>Зомби сверх обычного числа — пришёл на шум события. Погибнет — замены не будет.</summary>
        public ZombieAI SpawnGuest(Vector3 position)
        {
            ZombieAI prefab = PickPrefab();
            return prefab != null ? Instantiate(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)) : null;
        }

        private ZombieAI PickPrefab()
        {
            float total = 0f;
            foreach (Variant v in variants)
            {
                if (v != null && v.prefab != null)
                {
                    total += v.weight;
                }
            }
            if (total <= 0f)
            {
                return zombiePrefab;
            }

            float roll = Random.value * total;
            foreach (Variant v in variants)
            {
                if (v == null || v.prefab == null)
                {
                    continue;
                }
                roll -= v.weight;
                if (roll <= 0f)
                {
                    return v.prefab;
                }
            }
            return zombiePrefab;
        }

        private Transform PickSpawnPoint()
        {
            // Пробуем несколько раз найти точку подальше от героя
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Transform candidate = spawnPoints[Random.Range(0, spawnPoints.Length)];
                if (player == null ||
                    Vector3.Distance(candidate.position, player.position) >= minDistanceFromPlayer)
                {
                    return candidate;
                }
            }

            // Все близко — берём самую дальнюю
            Transform best = spawnPoints[0];
            float bestDistance = -1f;
            foreach (Transform p in spawnPoints)
            {
                float d = player != null ? Vector3.Distance(p.position, player.position) : 0f;
                if (d > bestDistance)
                {
                    best = p;
                    bestDistance = d;
                }
            }
            return best;
        }

        private void OnDrawGizmos()
        {
            if (spawnPoints == null)
            {
                return;
            }
            Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.8f);
            foreach (Transform p in spawnPoints)
            {
                if (p != null)
                {
                    Gizmos.DrawWireSphere(p.position, 0.6f);
                }
            }
        }
    }
}
