using System;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Пуля из пула. Летит по прямой, попадание проверяется лучом каждый кадр
    /// (чтобы быстрые пули не пролетали сквозь стены).
    /// Попадание по врагу: хедшот / по ногам — по шансам оружия или по зоне <see cref="Hitbox"/>.
    /// Сама пуля летит на <see cref="Ballistics.BulletHeight"/> (укрытия), а видимые шарик и след — отдельный объект
    /// <see cref="view"/>: он вылетает из дула и приходит в ту же цель (у врага в рост человека — в грудь, там же и кровь).
    /// На попадания вид не влияет.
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
        [Tooltip("Видимая пуля: шарик и след")]
        [SerializeField] private Transform view;
        private TrailRenderer trail;
        private Renderer ball;
        private Vector3 muzzleOffset; // от точки вылета настоящей пули до дула
        private float meetDistance;   // где видимая пуля долетает до цели
        private float meetLift;       // насколько выше настоящей она туда приходит
        private const float ChestLevel = .75f; // доля роста врага
        private float fadeLeft;       // пуля уже попала, след догорает

        private void Awake()
        {
            trail = view.GetComponent<TrailRenderer>();
            ball = view.GetComponent<MeshRenderer>();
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
            muzzleOffset = Vector3.zero;
            meetDistance = 0f;
            meetLift = 0f;
            view.localPosition = Vector3.zero;
            ball.enabled = true;
            trail.emitting = true;
            trail.Clear(); // иначе у пули из пула тянется хвост с прошлого места
        }

        /// <summary>
        /// Показать пулю вылетающей из дула. Вызывать в кадре выстрела, когда руки уже встали в стойку:
        /// пуля к этому времени могла пролететь первый шаг или даже попасть (выстрел в упор).
        /// </summary>
        public void ShowFrom(Vector3 muzzle)
        {
            Vector3 start = transform.position - direction * traveled;
            if (flying)
            {
                meetDistance = maxDistance;
                if (Physics.SphereCast(transform.position, hitRadius, direction, out RaycastHit hit, maxDistance - traveled,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    meetDistance = traveled + hit.distance;
                    meetLift = ShownHit(hit, HealthOf(hit.collider, out _)).y - hit.point.y;
                }
            }
            else
            {
                meetDistance = Vector3.Dot(view.position - start, direction);
            }
            muzzleOffset = muzzle - start;

            trail.Clear();
            if (Vector3.Dot(muzzleOffset, direction) >= meetDistance)
            {
                // Дуло уже за целью или вплотную к ней — летящей пули не видно, только вспышка
                ball.enabled = false;
                trail.emitting = false;
                return;
            }
            trail.AddPosition(muzzle);
            if (flying)
            {
                view.position = ViewAt(traveled);
            }
        }

        /// <summary>Прямая от дула до цели, дальше (пробила её) — вдоль настоящей линии полёта.</summary>
        private Vector3 ViewAt(float distance) => transform.position + direction * (distance - traveled)
            + Vector3.Lerp(muzzleOffset, Vector3.up * meetLift, meetDistance > 0f ? distance / meetDistance : 1f);

        /// <summary>
        /// Где показать попадание: у врага в рост человека — на груди, а не на поясе, где летит настоящая пуля.
        /// Низкие цели (личинка), бочки и стены — ровно в точке попадания.
        /// </summary>
        private static Vector3 ShownHit(RaycastHit hit, Health health)
        {
            Vector3 point = hit.point;
            if (health != null && health.Team == Team.Enemy && health.TryGetComponent(out HitEffect _) &&
                health.TryGetComponent(out Collider body))
            {
                // Центр врага — середина тела. Верх коллайдера не годится: у мелких он выше модели, чтобы легче попасть
                float ground = body.bounds.min.y;
                point.y = Mathf.Max(point.y, ground + (health.transform.position.y - ground) * 2f * ChestLevel);
            }
            return point;
        }

        private void Update()
        {
            if (!flying)
            {
                fadeLeft -= Time.deltaTime;
                if (fadeLeft <= 0f)
                {
                    release?.Invoke(this);
                }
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
                    Despawn(hit.point); // стена, ящик
                    return;
                }

                Vector3 shown = ShownHit(hit, health); // до урона: у убитого коллайдер уже выключен
                HitKind hitKind = ApplyHit(health, hitbox);
                lastHit = health;
                if (health.TryGetComponent(out HitEffect effect))
                {
                    effect.Play(shown, direction, hitKind); // кровь и т. п. — по ходу пули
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

                Despawn(shown);
                return;
            }

            float moved = speed * Time.deltaTime;
            transform.position += direction * moved;
            traveled += moved;
            view.position = ViewAt(traveled);

            if (traveled >= maxDistance)
            {
                Despawn(view.position);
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

        /// <summary>Пуля своё отлетела: шарик пропадает сразу, след дотягивается до точки попадания и гаснет.</summary>
        private void Despawn(Vector3 at)
        {
            if (!flying)
            {
                return;
            }
            flying = false;
            view.position = at;
            ball.enabled = false;
            fadeLeft = trail.time;
        }
    }
}
