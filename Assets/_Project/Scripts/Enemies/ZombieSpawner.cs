using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Держит на уровне заданное количество зомби: на старте спавнит, погибших заменяет через паузу.
    /// Спавнит в точке подальше от героя.
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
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
            if (zombiePrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                return;
            }

            Transform point = PickSpawnPoint();
            ZombieAI zombie = Instantiate(zombiePrefab, point.position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            zombie.name = zombiePrefab.name + "_" + Time.frameCount + "_" + alive.Count;
            alive.Add(zombie);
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
