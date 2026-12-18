using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Работающая лента конвейера в полу (Мясокомбинат): всех, кто на ней стоит — героя и зомби — сносит вдоль
    /// (локальная ось +Z) со скоростью <see cref="speed"/>. В конце ленты — дробилка: кто доехал, получает урон.
    /// Остановить — рубильник (<see cref="ConveyorSwitch"/>). Полоски на ленте бегут, пока лента работает.
    /// </summary>
    public class ConveyorBelt : MonoBehaviour
    {
        [Tooltip("Длина и ширина ленты (по Z и X), метры")]
        [SerializeField] private Vector2 size = new Vector2(2.4f, 20f);
        [SerializeField] private float speed = 2.6f;
        [Tooltip("Урон в секунду в дробилке в конце ленты (0 — дробилки нет)")]
        [SerializeField] private float grinderDps = 30f;
        [SerializeField] private Transform[] slats = new Transform[0];

        private const float SlatSpacing = 2.5f;
        private const float Height = 2.2f;
        private const float GrinderDepth = 1.6f;

        private readonly Collider[] hits = new Collider[24];
        private readonly HashSet<Object> moved = new HashSet<Object>();
        private float nextGrind;

        public bool IsRunning { get; private set; } = true;

        public void Stop()
        {
            IsRunning = false;
        }

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }
            float dt = Time.deltaTime;
            Vector3 dir = transform.forward;
            Vector3 step = dir * (speed * dt);

            // Бегущие полоски
            float half = size.y * 0.5f;
            foreach (Transform slat in slats)
            {
                if (slat == null)
                {
                    continue;
                }
                Vector3 p = slat.localPosition;
                p.z += speed * dt;
                if (p.z > half)
                {
                    p.z -= size.y;
                }
                slat.localPosition = p;
            }

            // Сносит всех на ленте
            moved.Clear();
            Vector3 center = transform.position + Vector3.up * (Height * 0.5f);
            var halfExtents = new Vector3(size.x * 0.5f, Height * 0.5f, size.y * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i];
                if (c is CharacterController controller)
                {
                    if (moved.Add(controller))
                    {
                        controller.Move(step);
                    }
                    continue;
                }
                NavMeshAgent agent = c.GetComponentInParent<NavMeshAgent>();
                if (agent != null && agent.enabled && agent.isOnNavMesh && moved.Add(agent))
                {
                    agent.Move(step);
                }
            }

            if (grinderDps > 0f && Time.time >= nextGrind)
            {
                nextGrind = Time.time + 0.5f;
                Grind();
            }
        }

        /// <summary>Дробилка: кто в последних метрах ленты — получает урон.</summary>
        private void Grind()
        {
            Vector3 center = transform.position + transform.forward * (size.y * 0.5f - GrinderDepth * 0.5f) +
                             Vector3.up * (Height * 0.5f);
            var halfExtents = new Vector3(size.x * 0.5f, Height * 0.5f, GrinderDepth * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            var damaged = new HashSet<Health>();
            for (int i = 0; i < count; i++)
            {
                Health h = hits[i].GetComponentInParent<Health>();
                if (h != null && h.IsAlive && h.Team != Team.Neutral && damaged.Add(h))
                {
                    DamageCalc.Apply(h, grinderDps * 0.5f, DamageType.Physical);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsRunning ? new Color(1f, 0.6f, 0.1f, 0.6f) : Color.gray;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * (Height * 0.5f), new Vector3(size.x, Height, size.y));
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector2 beltSize, float beltSpeed, float dps, Transform[] slatList)
        {
            size = beltSize;
            speed = beltSpeed;
            grinderDps = dps;
            slats = slatList;
        }
#endif
    }
}
