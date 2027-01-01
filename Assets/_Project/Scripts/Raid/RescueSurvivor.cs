using System;
using SurvivalLife.Camp;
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
    /// (GameSession.RegisterRescuedSurvivor): туда придёт этот же человек, <see cref="Person"/>.
    /// Вид — модель жителя базы (<see cref="ResidentFigure"/>). Создаётся кодом — см. <see cref="RescueSpawner"/>.
    /// </summary>
    public class RescueSurvivor : MonoBehaviour
    {
        private enum State { Captive, Following, Dead, Rescued }

        private const float FreeRadius = 2.2f;
        private const float FollowDistance = 2.4f;
        private const float CatchUpDistance = 3.2f; // остановился — снова идёт, когда герой отошёл дальше: не дёргается на месте
        private const float SlowSpeed = 2.2f;       // рядом с героем идёт шагом, отстал — бежит
        private const float RunDistance = 4.4f;
        private const float RiseTime = 1.35f;       // встаёт с земли (клип Rise)
        private const float WaitDistance = 28f;   // герой убежал далеко — ждёт на месте
        private const float CallRadius = 22f;     // ближе — «Помогите!»
        private const float FreeNoise = 12f;
        private const float LostDistance = 24f, LostSeconds = 1.5f, BackDistance = 17f; // Нора: догоняет, если отстала

        private const float DownShare = 0.15f, RiseShare = 0.6f; // раненый садится и с чем встаёт

        private float freeTime = 3f;
        private float maxHealth = 80f;
        private float speed = 5.2f;
        private State state = State.Captive;
        private float elapsed;
        private Transform player;
        private Health playerHealth;
        private Health health;
        private NavMeshAgent agent;
        private ResidentFigure figure;
        private float risenAt;
        private bool resting;
        private float lostFor;
        private Transform marker;
        private float markerBaseY;
        private bool down, clings;

        /// <summary>Кто это: имя, статы, внешность. Он же придёт на базу.</summary>
        public SurvivorState Person { get; private set; }

        public event Action Freed;
        /// <summary>Ранили так, что сел (<see cref="Hardy"/>): ждёт, пока герой поднимет.</summary>
        public event Action Fell;
        public event Action Died;

        public bool IsCaptive => state == State.Captive;
        public bool IsFollowing => state == State.Following;
        public bool IsDead => state == State.Dead;
        public float FreeProgress => freeTime > 0f ? Mathf.Clamp01(elapsed / freeTime) : 1f;
        public Health Health => health;

        /// <summary>Нора: враги её не трогают, погибнуть и потеряться она не может.</summary>
        public bool Safe { get; set; }

        /// <summary>Погибнуть не может: тяжело ранен — садится, и враги его не трогают; герой постоял рядом — встал (Марта).</summary>
        public bool Hardy { get; set; }

        /// <summary>Бежит со всех ног (Дойл под сирену): в людях не застревает, а отстал так, что его не видно, — догоняет сам.</summary>
        public bool Clings
        {
            get => clings;
            set
            {
                clings = value;
                if (agent != null)
                {
                    agent.obstacleAvoidanceType = value ? ObstacleAvoidanceType.NoObstacleAvoidance : ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                }
            }
        }

        /// <summary>Сидит раненый и ждёт героя.</summary>
        public bool IsDown => state == State.Captive && down;

        /// <summary>Заперта: сама не освободится, сколько рядом ни стой. Поворачивается к герою.</summary>
        public bool Locked { get; set; }

        /// <summary>Занят своим делом (грузит бочки): к герою не оборачивается.</summary>
        public bool Busy { get; set; }

        /// <summary>Пока молчит (урок на ферме: до него ещё не дошло дело).</summary>
        public bool Quiet { get; set; }

        /// <summary>Доля здоровья, ниже которой не опускается (урок на ферме: погибнуть нельзя).</summary>
        public float LowestHealth { set => health.Lowest = health.Max * value; }

        /// <summary>Герой рядом с пленником (для подсказки «Кто-то зовёт на помощь»).</summary>
        public bool PlayerInCallRange => !Quiet && player != null && FlatDistanceToPlayer() <= CallRadius;

        public bool PlayerFreeing => state == State.Captive && elapsed > 0f;

        /// <summary>Отстал: герой ушёл дальше, чем он идёт следом.</summary>
        public bool IsWaiting => state == State.Following && !Safe && !clings && FlatDistanceToPlayer() > WaitDistance;

        public void Init(Transform playerTransform, SurvivorState person, ResidentFigure look, Transform markerRoot,
            float hp, float freeSeconds, float moveSpeed)
        {
            player = playerTransform;
            playerHealth = player != null ? player.GetComponent<Health>() : null;
            Person = person;
            figure = look;
            marker = markerRoot;
            markerBaseY = marker != null ? marker.localPosition.y : 0f;
            maxHealth = hp;
            freeTime = freeSeconds;
            speed = moveSpeed;

            health = gameObject.AddComponent<Health>();
            health.SetTeam(Team.Player);
            health.Configure(maxHealth, 0.1f);
            health.Died += OnDied;
            health.Damaged += OnDamaged;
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
                health.Damaged -= OnDamaged;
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
            if (figure != null)
            {
                figure.Show(false, false, false, WorkPose.None); // модель стоит на земле под своей точкой
            }
        }

        private void TickCaptive()
        {
            if (Busy)
            {
                return;
            }
            if (Locked)
            {
                if (player != null && FlatDistanceToPlayer() <= CallRadius)
                {
                    TurnTo(player.position);
                }
                return;
            }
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

        private void OnDamaged(float amount)
        {
            if (!Hardy || state != State.Following || health.Current > health.Max * DownShare)
            {
                return;
            }
            state = State.Captive;
            down = true;
            elapsed = 0f;
            health.enabled = false;
            agent.enabled = false;
            if (figure != null)
            {
                figure.Sit();
            }
            if (marker != null)
            {
                marker.gameObject.SetActive(true);
            }
            Fell?.Invoke();
        }

        /// <summary>Дверь открыта: идёт за героем. Верёвок на ней нет, вставать не нужно.</summary>
        public void Follow()
        {
            Locked = Busy = false;
            Free();
        }

        private void Free()
        {
            state = State.Following;
            elapsed = freeTime;
            health.enabled = !Safe;
            if (down)
            {
                health.Heal(health.Max * RiseShare);
            }
            bool sat = !Safe && (down || !Hardy); // Марту встречают на ногах
            down = false;
            risenAt = sat ? Time.time + RiseTime : 0f;
            if (figure != null && sat)
            {
                figure.Untie();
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
            if (!Safe && !Hardy)
            {
                NoiseEvents.Emit(transform.position, FreeNoise);
            }
            Freed?.Invoke();
        }

        private void TickFollow()
        {
            if (player == null || Time.time < risenAt)
            {
                return; // ещё встаёт
            }
            float distance = FlatDistanceToPlayer();
            Vector3 heroPos = player.position;
            if ((Safe || clings) && CatchUp(distance))
            {
                return;
            }
            resting = distance > WaitDistance && !Safe && !clings || distance <= (resting ? CatchUpDistance : FollowDistance);
            float pace = Mathf.Lerp(Mathf.Min(SlowSpeed, speed), speed, Mathf.InverseLerp(FollowDistance, RunDistance, distance));

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = pace;
                if (resting)
                {
                    agent.isStopped = true;
                }
                else
                {
                    agent.isStopped = false;
                    agent.SetDestination(heroPos);
                }
            }
            else if (!resting)
            {
                // Запасной вариант без NavMesh — просто идёт к герою
                Vector3 dir = heroPos - transform.position;
                dir.y = 0f;
                transform.position += dir.normalized * pace * Time.deltaTime;
            }

            if (resting && distance <= WaitDistance)
            {
                TurnTo(heroPos);
            }
        }

        private void TurnTo(Vector3 target)
        {
            Vector3 look = target - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 540f * Time.deltaTime);
            }
        }

        /// <summary>Отстала так, что её не видно (дверь, толпа): догоняет сразу, выходит из-за края экрана.</summary>
        private bool CatchUp(float distance)
        {
            lostFor = distance > LostDistance ? lostFor + Time.deltaTime : 0f;
            if (lostFor < LostSeconds || !agent.enabled)
            {
                return false;
            }
            lostFor = 0f;
            Vector3 back = (transform.position - player.position).normalized * BackDistance;
            back.y = 0f;
            return NavMesh.SamplePosition(player.position + back - Vector3.up, out NavMeshHit hit, 6f, NavMesh.AllAreas) && agent.Warp(hit.position);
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
            if (figure != null)
            {
                figure.Fall();
            }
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
