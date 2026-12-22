using System;
using SurvivalLife.Items;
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
        private float critChance;
        [Tooltip("Радиус пули для попадания, м: задела краем — засчитано")]
        [SerializeField] private float hitRadius = 0.15f;
        private float legshotChance;
        private float maxDistance;
        private float traveled;
        private bool flying;
        private bool armorPiercing;
        private int piercesLeft;
        private float burnDps;
        private float burnDuration;
        private Health lastHit;
        private Action<Bullet> release;
        private TrailRenderer trail;

        private void Awake()
        {
            trail = GetComponent<TrailRenderer>();
        }

        /// <param name="ammo">Чем заряжено (обычные/бронебойные/зажигательные). Может быть null.</param>
        public void Launch(Vector3 position, Vector3 dir, WeaponData weapon, ItemData ammo, Action<Bullet> onRelease,
            float critChance = 0f)
        {
            this.critChance = critChance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir, Vector3.up));
            direction = dir.normalized;
            speed = weapon.bulletSpeed;
            damage = weapon.damage * (ammo != null ? ammo.ammoDamageMultiplier : 1f);
            headshotChance = weapon.headshotChance;
            headshotMultiplier = weapon.headshotMultiplier;
            legshotChance = weapon.legshotChance;
            maxDistance = weapon.range;
            armorPiercing = ammo != null && ammo.IsArmorPiercing;
            piercesLeft = ammo != null ? ammo.ammoPierce : 0;
            burnDps = ammo != null ? ammo.ammoBurnDps : 0f;
            burnDuration = ammo != null ? ammo.ammoBurnDuration : 0f;
            lastHit = null;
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

            float remaining = speed * Time.deltaTime;
            Vector3 origin = transform.position;

            // Несколько проверок за кадр — бронебойная пуля может пробить цель и лететь дальше
            for (int guard = 0; guard < 6 && remaining > 0.0001f; guard++)
            {
                // «Толстая» пуля: задела цель краем (hitRadius) — попадание. Так легче по мелким (личинки, бочки)
                if (!Physics.SphereCast(origin, hitRadius, direction, out RaycastHit hit, remaining,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    break;
                }

                Health health = HealthOf(hit.collider, out Hitbox hitbox);
                float advance = hit.distance + 0.02f;

                if (health != null && health == lastHit)
                {
                    // Та же цель (например, рука, потом тело) — пролетаем дальше
                    origin = hit.point + direction * 0.02f;
                    remaining -= advance;
                    continue;
                }

                if (health == null)
                {
                    EffectPool.Impact(hit.point, hit.normal, hit.collider); // искры и пыль
                    hit.collider.GetComponentInParent<IBulletReaction>()?.OnBulletHit(); // сигнализация
                    Despawn(); // стена, ящик
                    return;
                }

                HitKind hitKind = ApplyHit(health, hitbox);
                lastHit = health;
                if (health.TryGetComponent(out HitEffect effect))
                {
                    effect.Play(hit.point, direction, hitKind); // кровь и т. п. — от точки попадания по ходу пули
                }
                else
                {
                    EffectPool.Impact(hit.point, hit.normal, hit.collider); // бочка, кладка, громкоговоритель — искры
                }

                if (piercesLeft > 0 && health.Team == Team.Enemy)
                {
                    piercesLeft--;
                    origin = hit.point + direction * 0.02f;
                    remaining -= advance;
                    continue;
                }

                Despawn();
                return;
            }

            float moved = speed * Time.deltaTime;
            transform.position += direction * moved;
            traveled += moved;

            if (traveled >= maxDistance)
            {
                Despawn();
            }
        }

        private static Health HealthOf(Collider target, out Hitbox hitbox)
        {
            hitbox = target.GetComponent<Hitbox>();
            return hitbox != null ? hitbox.Owner : target.GetComponentInParent<Health>();
        }

        private HitKind ApplyHit(Health health, Hitbox hitbox)
        {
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

            if (kind == HitKind.Normal && critChance > 0f && UnityEngine.Random.value < critChance)
            {
                kind = HitKind.Critical;
            }

            switch (kind)
            {
                case HitKind.Critical:
                    amount *= 2f;
                    break;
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

            DamageCalc.Apply(health, amount, DamageType.Physical, kind, armorPiercing);

            if (burnDps > 0f)
            {
                BurnEffect.Apply(health, burnDps, burnDuration);
            }
            return kind;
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
