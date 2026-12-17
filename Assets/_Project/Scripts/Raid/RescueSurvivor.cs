using System;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Выживший в рейде (этап 4, «шанс найти выжившего»). Сначала связан и сидит: герой стоит рядом
    /// <see cref="freeTime"/> секунд — развязал (шум). Дальше идёт за героем; зомби видят его и нападают
    /// (Team.Player), свои пули сквозь него пролетают (слой Ignore Raycast, как у героя).
    /// Дошёл живым до выхода вместе с героем — <see cref="RescueSpawner"/> отдаёт его базе
    /// (GameSession.RegisterRescuedSurvivor). Создаётся кодом — см. <see cref="RescueSpawner"/>.
    /// </summary>
    public class RescueSurvivor : MonoBehaviour
    {
        private enum State { Captive, Following, Dead, Rescued }

        private const float FreeRadius = 2.2f;
        private const float FollowDistance = 2.4f;
        private const float WaitDistance = 28f;   // герой убежал далеко — ждёт на месте
        private const float CallRadius = 22f;     // ближе — «Помогите!»
        private const float FreeNoise = 12f;

        private float freeTime = 3f;
        private float maxHealth = 80f;
        private float speed = 5.2f;
        private State state = State.Captive;
        private float elapsed;
        private Transform player;
        private Health playerHealth;
        private Health health;
        private NavMeshAgent agent;
        private Transform body;
        private Transform ropes;
        private Transform marker;
        private float markerBaseY;

        public event Action Freed;
        public event Action Died;

        public bool IsCaptive => state == State.Captive;
        public bool IsFollowing => state == State.Following;
        public bool IsDead => state == State.Dead;
        public float FreeProgress => freeTime > 0f ? Mathf.Clamp01(elapsed / freeTime) : 1f;
        public Health Health => health;

        /// <summary>Герой рядом с пленником (для подсказки «Кто-то зовёт на помощь»).</summary>
        public bool PlayerInCallRange => player != null && FlatDistanceToPlayer() <= CallRadius;

        public bool PlayerFreeing => state == State.Captive && elapsed > 0f;

        /// <summary>Отстал: герой ушёл дальше, чем он идёт следом.</summary>
        public bool IsWaiting => state == State.Following && FlatDistanceToPlayer() > WaitDistance;

        public void Init(Transform playerTransform, Transform bodyRoot, Transform ropesRoot, Transform markerRoot,
            float hp, float freeSeconds, float moveSpeed)
        {
            player = playerTransform;
            playerHealth = player != null ? player.GetComponent<Health>() : null;
            body = bodyRoot;
            ropes = ropesRoot;
            marker = markerRoot;
            markerBaseY = marker != null ? marker.localPosition.y : 0f;
            maxHealth = hp;
            freeTime = freeSeconds;
            speed = moveSpeed;

            health = gameObject.AddComponent<Health>();
            health.SetTeam(Team.Player);
            health.Configure(maxHealth, 0.1f);
            health.Died += OnDied;
            health.enabled = false; // пока связан — зомби его не трогают

            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.baseOffset = 1f;
            agent.height = 2f;
            agent.radius = 0.35f;
            agent.speed = speed;
            agent.acceleration = 20f;
            agent.angularSpeed = 720f;
            agent.stoppingDistance = FollowDistance * 0.8f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Died -= OnDied;
            }
        }

        private void Update()
        {
            AnimateMarker();
            switch (state)
            {
                case State.Captive:
                    TickCaptive();
                    break;
                case State.Following:
                    TickFollow();
                    break;
            }
        }

        private void TickCaptive()
        {
            bool heroAlive = playerHealth == null || playerHealth.IsAlive;
            if (player != null && heroAlive && FlatDistanceToPlayer() <= FreeRadius)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= freeTime)
                {
                    Free();
                }
            }
            else
            {
                elapsed = Mathf.Max(0f, elapsed - Time.deltaTime * 2f);
            }
        }

        private void Free()
        {
            state = State.Following;
            elapsed = freeTime;
            health.enabled = true;
            if (body != null)
            {
                body.localScale = Vector3.one; // встал
                body.localPosition = Vector3.zero;
            }
            if (ropes != null)
            {
                ropes.gameObject.SetActive(false);
            }
            if (marker != null)
            {
                marker.gameObject.SetActive(false);
            }
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            else
            {
                Debug.LogWarning("[Rescue] Нет NavMesh рядом с выжившим — пойдёт без него", this);
            }
            NoiseEvents.Emit(transform.position, FreeNoise);
            Freed?.Invoke();
        }

        private void TickFollow()
        {
            if (player == null)
            {
                return;
            }
            float distance = FlatDistanceToPlayer();
            Vector3 heroPos = player.position;

            if (agent.enabled && agent.isOnNavMesh)
            {
                if (distance > WaitDistance || distance <= FollowDistance)
                {
                    agent.isStopped = true;
                }
                else
                {
                    agent.isStopped = false;
                    agent.SetDestination(heroPos);
                }
            }
            else if (distance > FollowDistance && distance <= WaitDistance)
            {
                // Запасной вариант без NavMesh — просто идёт к герою
                Vector3 dir = heroPos - transform.position;
                dir.y = 0f;
                transform.position += dir.normalized * speed * Time.deltaTime;
            }

            Vector3 look = heroPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f && distance <= FollowDistance * 1.5f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 540f * Time.deltaTime);
            }
        }

        private void OnDied()
        {
            state = State.Dead;
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
            transform.position = new Vector3(transform.position.x, 0.35f, transform.position.z);
            Died?.Invoke();
        }

        /// <summary>Идёт за героем, жив и рядом с ним — можно выводить.</summary>
        public bool CanLeaveWith(Vector3 heroPosition, float radius)
        {
            if (state != State.Following || health == null || !health.IsAlive)
            {
                return false;
            }
            Vector3 d = transform.position - heroPosition;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        public void MarkRescued() => state = State.Rescued;

        private float FlatDistanceToPlayer()
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void AnimateMarker()
        {
            if (marker == null || !marker.gameObject.activeSelf)
            {
                return;
            }
            Vector3 p = marker.localPosition;
            p.y = markerBaseY + Mathf.Sin(Time.time * 3f) * 0.15f;
            marker.localPosition = p;
            marker.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        }
    }
}
