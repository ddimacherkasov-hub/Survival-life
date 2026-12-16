using System;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Пуля из пула. Летит по прямой, попадание проверяется лучом каждый кадр
    /// (чтобы быстрые пули не пролетали сквозь стены).
    /// </summary>
    public class Bullet : MonoBehaviour
    {
        private Vector3 direction;
        private float speed;
        private float damage;
        private float maxDistance;
        private float traveled;
        private bool flying;
        private Action<Bullet> release;
        private TrailRenderer trail;

        private void Awake()
        {
            trail = GetComponent<TrailRenderer>();
        }

        public void Launch(Vector3 position, Vector3 dir, float bulletSpeed, float bulletDamage,
            float range, Action<Bullet> onRelease)
        {
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir, Vector3.up));
            direction = dir.normalized;
            speed = bulletSpeed;
            damage = bulletDamage;
            maxDistance = range;
            traveled = 0f;
            release = onRelease;
            flying = true;
            if (trail != null)
            {
                trail.Clear(); // иначе у пули из пула тянется хвост с прошлого места
            }
        }

        private void Update()
        {
            if (!flying)
            {
                return;
            }

            float step = speed * Time.deltaTime;

            if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Health health = hit.collider.GetComponentInParent<Health>();
                if (health != null)
                {
                    health.TakeDamage(damage);
                }
                Despawn();
                return;
            }

            transform.position += direction * step;
            traveled += step;

            if (traveled >= maxDistance)
            {
                Despawn();
            }
        }

        private void Despawn()
        {
            if (!flying)
            {
                return;
            }
            flying = false;
            release?.Invoke(this);
        }
    }
}
