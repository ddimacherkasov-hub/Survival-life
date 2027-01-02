using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Raid;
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
        private bool rail; // «Гвоздь»: весь путь за один кадр, сквозь всех, луч рисует RailCharge
        private readonly HashSet<Health> nailed = new HashSet<Health>();
        private readonly Collider[] touching = new Collider[8];
        private Action<Bullet> release;
        private Action<Health> hitEnemy;
        [Tooltip("Видимая пуля: шарик и след")]
        [SerializeField] private Transform view;
        private TrailRenderer trail;
        private Vector3 ballSize;
        private float trailTime;     // как в префабе: у дробин след тоньше и короче, а пули общие
        private const float PelletWidth = .3f, PelletTime = .5f, PelletBall = .4f;
        private Renderer ball;
        private Vector3 muzzleOffset; // от точки вылета настоящей пули до дула
        private float meetDistance;   // где видимая пуля долетает до цели
        private float meetLift;       // насколько выше настоящей она туда приходит
        private const float ChestLevel = .75f; // доля роста врага
        private const float NeckLevel = .88f;  // выше не показываем: иначе любое попадание выглядит хедшотом
        private const float Steepest = .2f;    // уклон видимой пули: по близкой цели она приходит выше груди, а не ныряет
        private float shownLevel = ChestLevel;
        private bool seen;            // видна: уже ушла от дула (на самом дуле — только вспышка)
        private float fadeLeft;       // пуля уже попала, след догорает

        private void Awake()
        {
            trail = view.GetComponent<TrailRenderer>();
            ball = view.GetComponent<MeshRenderer>();
            trailTime = trail.time;
            ballSize = view.localScale;
        }

        /// <param name="stats">Итоговые числа ствола, с обвесами.</param>
        /// <param name="ammo">Чем заряжено (обычные/бронебойные/зажигательные). Может быть null.</param>
        /// <param name="shooter">Ось стрелка на высоте пули: по пути от неё до точки вылета тоже можно попасть (враг или стена вплотную).</param>
        public void Launch(Vector3 position, Vector3 dir, WeaponData weapon, in WeaponStats stats, ItemData ammo, Action<Bullet> onRelease,
            float critChance = 0f, Vector3? shooter = null, Action<Health> onHitEnemy = null)
        {
            hitEnemy = onHitEnemy;
            this.critChance = critChance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir, Vector3.up));
            direction = dir.normalized;
            speed = weapon.bulletSpeed;
            damage = stats.Damage * (ammo != null ? ammo.ammoDamageMultiplier : 1f);
            headshotChance = weapon.headshotChance;
            headshotMultiplier = weapon.headshotMultiplier;
            legshotChance = weapon.legshotChance;
            maxDistance = stats.Range;
            rail = weapon.HasRail;
            nailed.Clear();
            armorPiercing = rail || ammo != null && ammo.IsArmorPiercing;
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
            view.localRotation = Quaternion.identity;
            ball.enabled = false;
            bool pellet = stats.Pellets > 1; // веер дроби читается отдельными линиями, а не клином
            trail.widthMultiplier = pellet ? PelletWidth : 1f;
            trail.time = pellet ? trailTime * PelletTime : trailTime;
            view.localScale = pellet ? Vector3.Scale(ballSize, new Vector3(PelletBall, PelletBall, 1f)) : ballSize;
            shownLevel = ChestLevel;
            seen = true;
            trail.emitting = true;
            trail.Clear(); // иначе у пули из пула тянется хвост с прошлого места
            if (shooter.HasValue)
            {
                HitPointBlank(shooter.Value, position);
            }
            if (rail)
            {
                seen = false;
                trail.emitting = false;
                if (flying && !Sweep(position, direction, maxDistance))
                {
                    Despawn(position + direction * maxDistance);
                }
            }
        }

        /// <summary>Где пуля остановилась. Для «Гвоздя» известно сразу после выстрела.</summary>
        public Vector3 End => view.position;

        /// <summary>В этого пуля уже попала: рука, потом тело — один и тот же враг.</summary>
        private bool Already(Health health) => health == lastHit || rail && nailed.Contains(health);

        /// <summary>
        /// Выстрел в упор: точка вылета уже внутри врага или за тонкой стеной, а луч не видит коллайдер, в котором начался.
        /// </summary>
        private void HitPointBlank(Vector3 from, Vector3 to)
        {
            // Враг прижался вплотную к оси стрелка. Стены так не ищем: ближе своего радиуса герой к ним не подходит
            int count = Physics.OverlapSphereNonAlloc(from, hitRadius, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && flying; i++)
            {
                Health health = HealthOf(touching[i], out Hitbox hitbox);
                if (health != null && !Already(health) && Vector3.Dot(health.transform.position - from, direction) > 0f)
                {
                    HitTarget(touching[i], health, hitbox, from, -direction);
                }
            }
            if (flying)
            {
                Sweep(from, (to - from).normalized, Vector3.Distance(from, to), false);
            }
        }

        /// <summary>
        /// Показать пулю вылетающей из дула. Вызывать в кадре выстрела, когда руки уже встали в стойку:
        /// пуля к этому времени могла пролететь первый шаг или даже попасть (выстрел в упор).
        /// </summary>
        public void ShowFrom(Vector3 muzzle)
        {
            if (rail)
            {
                return;
            }
            Vector3 start = transform.position - direction * traveled;
            if (flying)
            {
                meetDistance = maxDistance;
                if (Physics.SphereCast(transform.position, hitRadius, direction, out RaycastHit hit, maxDistance - traveled,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    meetDistance = traveled + hit.distance;
                    Health target = HealthOf(hit.collider, out _);
                    shownLevel = ChestLevel;
                    float chest = ShownHit(hit.point, target).y;
                    shownLevel = NeckLevel;
                    float neck = ShownHit(hit.point, target).y;
                    float way = Mathf.Max(0f, meetDistance - Vector3.Dot(muzzle - start, direction));
                    float shown = Mathf.Clamp(muzzle.y - way * Steepest, chest, neck);
                    shownLevel = neck > chest ? Mathf.Lerp(ChestLevel, NeckLevel, (shown - chest) / (neck - chest)) : ChestLevel;
                    meetLift = shown - hit.point.y;
                }
            }
            else
            {
                meetDistance = Vector3.Dot(view.position - start, direction);
            }
            muzzleOffset = muzzle - start;
            seen = trail.emitting = true;

            trail.Clear();
            if (Vector3.Dot(muzzleOffset, direction) >= meetDistance)
            {
                // Дуло уже за целью или вплотную к ней — летящей пули не видно, только вспышка
                ball.enabled = seen = false;
                trail.emitting = false;
                return;
            }
            trail.AddPosition(muzzle);
            if (flying)
            {
                view.position = ViewAt(traveled);
                Vector3 course = ViewAt(meetDistance) - ViewAt(0f);
                if (course.sqrMagnitude > .01f) view.rotation = Quaternion.LookRotation(course);
            }
        }

        /// <summary>Куда летит видимая пуля, если смотреть от дула. false — её не видно (луч «Гвоздя» или выстрел в упор).</summary>
        public bool TryAim(Vector3 muzzle, out Vector3 point)
        {
            ShowFrom(muzzle);
            point = flying ? ViewAt(meetDistance) : view.position;
            return !rail && seen;
        }

        /// <summary>Первые кадры полёта начало следа держится на кончике ствола: на бегу он иначе остаётся позади.</summary>
        public void HoldTrail(Vector3 muzzle)
        {
            int last = trail.positionCount - 1;
            if (!seen || !flying || last < 1) return;
            Vector3 shift = muzzle - trail.GetPosition(0);
            for (int i = 0; i < last; i++) // у пули сдвиг нулевой: след остаётся прямым, без излома
            {
                trail.SetPosition(i, trail.GetPosition(i) + shift * (1f - (float)i / last));
            }
        }

        /// <summary>Прямая от дула до цели, дальше (пробила её) — вдоль настоящей линии полёта.</summary>
        private Vector3 ViewAt(float distance) => transform.position + direction * (distance - traveled)
            + Vector3.Lerp(muzzleOffset, Vector3.up * meetLift, meetDistance > 0f ? distance / meetDistance : 1f);

        /// <summary>
        /// Где показать попадание: у врага в рост человека — на груди, а не на поясе, где летит настоящая пуля.
        /// Низкие цели (личинка), бочки и стены — ровно в точке попадания.
        /// </summary>
        private Vector3 ShownHit(Vector3 point, Health health)
        {
            if (health != null && health.Team == Team.Enemy && health.TryGetComponent(out HitEffect _) &&
                health.TryGetComponent(out Collider body))
            {
                // Центр врага — середина тела. Верх коллайдера не годится: у мелких он выше модели, чтобы легче попасть
                float ground = body.bounds.min.y;
                point.y = Mathf.Max(point.y, ground + (health.transform.position.y - ground) * 2f * shownLevel);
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

            float moved = Mathf.Min(speed * Time.deltaTime, maxDistance - traveled); // последний шаг — не дальше дальности ствола
            if (Sweep(transform.position, direction, moved))
            {
                return;
            }

            transform.position += direction * moved;
            traveled += moved;
            view.position = ViewAt(traveled);
            ball.enabled = seen;

            if (traveled >= maxDistance)
            {
                Despawn(view.position);
            }
        }

        /// <summary>Пройти отрезок и попасть во всё, что на нём. true — пуля на нём и осталась.</summary>
        /// <param name="checkStart">Искать врага и в самом начале отрезка. У стрелка — нет: там может быть враг за спиной.</param>
        private bool Sweep(Vector3 origin, Vector3 along, float remaining, bool checkStart = true)
        {
            // Несколько проверок за раз — бронебойная пуля может пробить цель и лететь дальше
            for (int guard = 0; guard < (rail ? 60 : 6) && remaining > 0.0001f; guard++)
            {
                // Враг сам набежал на пулю между кадрами: она уже внутри него, а луч не видит коллайдер, в котором начался
                if ((checkStart || guard > 0) && HitInside(origin, along))
                {
                    return true;
                }

                // «Толстая» пуля: задела цель краем (hitRadius) — попадание. Так легче по мелким (личинки, бочки)
                if (!Physics.SphereCast(origin, hitRadius, along, out RaycastHit hit, remaining,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }

                Health health = HealthOf(hit.collider, out Hitbox hitbox);
                // Та же цель (например, рука, потом тело) — пролетаем дальше
                if ((health == null || !Already(health)) && HitTarget(hit.collider, health, hitbox, hit.point, hit.normal))
                {
                    return true;
                }
                // Дальше от середины пули, а не от точки касания: иначе после пробития она уходит вбок
                origin += along * (hit.distance + 0.02f);
                remaining -= hit.distance + 0.02f;
            }
            return false;
        }

        /// <summary>Пуля уже внутри живого врага. Стены так не ищем: в них она упирается лучом. true — пуля в нём и осталась.</summary>
        private bool HitInside(Vector3 at, Vector3 along)
        {
            int count = Physics.OverlapSphereNonAlloc(at, hitRadius, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health health = HealthOf(touching[i], out Hitbox hitbox);
                if (health != null && health.Team == Team.Enemy && health.IsAlive && !Already(health) &&
                    HitTarget(touching[i], health, hitbox, at, -along))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Попадание. true — пуля остановилась, false — пробила врага и летит дальше.</summary>
        private bool HitTarget(Collider target, Health health, Hitbox hitbox, Vector3 point, Vector3 normal)
        {
            if (health == null)
            {
                EffectPool.Impact(point, normal, target); // искры и пыль
                target.GetComponentInParent<IBulletReaction>()?.OnBulletHit(); // сигнализация
                Despawn(point); // стена, ящик
                return true;
            }

            Vector3 shown = ShownHit(point, health); // до урона: у убитого коллайдер уже выключен
            if (!ApplyHit(health, hitbox, shown, out HitKind hitKind))
            {
                Despawn(shown); // щит
                return true;
            }
            lastHit = health;
            nailed.Add(health);
            if (health.Team == Team.Enemy)
            {
                hitEnemy?.Invoke(health);
            }
            if (health.TryGetComponent(out HitEffect effect))
            {
                effect.Play(shown, direction, hitKind); // кровь и т. п. — по ходу пули
            }
            else
            {
                EffectPool.Impact(point, normal, target); // бочка, кладка, громкоговоритель — искры
            }

            if (rail && health.Team != Team.Player)
            {
                return false;
            }
            if (piercesLeft > 0 && health.Team == Team.Enemy)
            {
                piercesLeft--;
                return false;
            }
            Despawn(shown);
            return true;
        }

        private static Health HealthOf(Collider target, out Hitbox hitbox)
        {
            hitbox = target.GetComponent<Hitbox>();
            return hitbox != null ? hitbox.Owner : target.GetComponentInParent<Health>();
        }

        /// <summary>false — пулю остановил щит, до тела не дошло.</summary>
        private bool ApplyHit(Health health, Hitbox hitbox, Vector3 shown, out HitKind kind)
        {
            float amount = damage * (hitbox != null ? hitbox.DamageMultiplier : 1f);
            HitboxZone zone = hitbox != null ? hitbox.Zone : HitboxZone.Body;

            kind = HitKind.Normal;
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
                    break;
            }
            // Каска или щит встречают пулю раньше тела
            if (health.TryGetComponent(out IHitGuard guard))
            {
                if (rail)
                {
                    guard.Smash(direction);
                }
                else if (guard.Guard(ref kind, ref amount, direction, armorPiercing, shown))
                {
                    return false;
                }
            }
            if (kind == HitKind.Legshot && health.TryGetComponent(out ISlowable slowable))
            {
                slowable.ApplySlow(legSlowMultiplier, legSlowDuration);
            }

            int killsBefore = RaidStats.KillCount;
            DamageCalc.Apply(health, amount, DamageType.Physical, kind, armorPiercing);
            if (kind == HitKind.Headshot)
            {
                RaidStats.RecordHow(RaidStats.HeadKills, killsBefore);
            }

            if (burnDps > 0f)
            {
                BurnEffect.Apply(health, burnDps, burnDuration);
            }
            return true;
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
