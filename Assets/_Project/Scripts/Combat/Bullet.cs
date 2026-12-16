using System;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Пуля из пула. Летит по прямой, попадание проверяется лучом каждый кадр
    /// (чтобы быстрые пули не пролетали сквозь стены).
    /// Попадание по врагу: хедшот / по ногам — по шансам оружия или по зоне <see cref="Hitbox"/>.
    /// </summary>
    public class Bullet : MonoBehaviour
    {
        [Header("Попадание по ногам")]
        [SerializeField] private float legDamageMultiplier = 0.8f;
        [Tooltip("Скорость цели после попадания по ногам (0.6 = 60%)")]
        [SerializeField] private float legSlowMultiplier = 0.6f;
        [SerializeField] private float legSlowDuration = 1.2f;

        private Vector3 direction;
        private float speed;
        private float damage;
        private float headshotChance;
        private float headshotMultiplier = 2f;
        private float legshotChance;
        private float maxDistance;
        private float traveled;
        private bool flying;
        private Action<Bullet> release;
        private TrailRenderer trail;

        private void Awake()
        {
            trail = GetComponent<TrailRenderer>();
        }

        public void Launch(Vector3 position, Vector3 dir, WeaponData weapon, Action<Bullet> onRelease)
        {
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir, Vector3.up));
            direction = dir.normalized;
            speed = weapon.bulletSpeed;
            damage = weapon.damage;
            headshotChance = weapon.headshotChance;
            headshotMultiplier = weapon.headshotMultiplier;
            legshotChance = weapon.legshotChance;
            maxDistance = weapon.range;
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
                ApplyHit(hit.collider);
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

        private void ApplyHit(Collider target)
        {
            Hitbox hitbox = target.GetComponent<Hitbox>();
            Health health = hitbox != null ? hitbox.Owner : target.GetComponentInParent<Health>();
            if (health == null)
            {
                return;
            }

            float amount = damage * (hitbox != null ? hitbox.DamageMultiplier : 1f);
            HitboxZone zone = hitbox != null ? hitbox.Zone : HitboxZone.Body;

            HitKind kind = HitKind.Normal;
            if (health.Team == Team.Enemy)
            {
                if (zone == HitboxZone.Head || (zone == HitboxZone.Body && UnityEngine.Random.value < headshotChance))
                {
                    kind = HitKind.Headshot;
                }
                else if (zone == HitboxZone.Legs || (zone == HitboxZone.Body && UnityEngine.Random.value < legshotChance))
                {
                    kind = HitKind.Legshot;
                }
            }

            switch (kind)
            {
                case HitKind.Headshot:
                    amount *= headshotMultiplier;
                    break;
                case HitKind.Legshot:
                    amount *= legDamageMultiplier;
                    if (health.TryGetComponent(out ISlowable slowable))
                    {
                        slowable.ApplySlow(legSlowMultiplier, legSlowDuration);
                    }
                    break;
            }

            health.TakeDamage(amount, kind);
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
