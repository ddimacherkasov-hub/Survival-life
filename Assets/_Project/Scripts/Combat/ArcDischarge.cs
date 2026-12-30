using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Электрический дробовик «Разряд»: дробь бьёт как обычно, а с первого, в кого попала, молния перескакивает на соседей.
    /// Каждый четвёртый выстрел — полный разряд: цепь длиннее, и все в ней на секунду встают. Числа — <see cref="WeaponData.ArcSettings"/>.
    /// Сам ставится на героя, когда такой ствол стреляет впервые; вид молнии — <see cref="ArcBolts"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerShooter))]
    public class ArcDischarge : MonoBehaviour
    {
        private const float WaitForHit = 1f;  // дробь столько точно не летит: дальше выстрел считается промахом
        private const float ChestHeight = 1.25f;
        private const float BossSlow = 0.6f;

        private readonly HashSet<Health> struck = new HashSet<Health>();
        private PlayerShooter shooter;
        private ArcBolts bolts;
        private WeaponData gun;
        private float damage;
        private float armedUntil;
        private bool full;
        private Health again;   // первая цель: следом долетает дробь по ногам и сбивает замедление, поэтому током бьёт дважды
        private float againAt;
        private int shots;

        /// <summary>Накопленный заряд, 0–1. Единица — следующий выстрел будет полным разрядом. По нему светится колба на стволе.</summary>
        public float Charge { get; private set; }
        /// <summary>Когда был последний выстрел: колба вспыхивает.</summary>
        public float LastShot { get; private set; } = float.NegativeInfinity;
        /// <summary>Сколько соседей задела последняя цепь. Для проверок.</summary>
        public int LastChain { get; private set; }

        private void Awake()
        {
            shooter = GetComponent<PlayerShooter>();
            shooter.EnemyHit += OnEnemyHit;
            bolts = new GameObject("ArcBolts").AddComponent<ArcBolts>();
        }

        private void OnDestroy()
        {
            shooter.EnemyHit -= OnEnemyHit;
            if (bolts != null)
            {
                Destroy(bolts.gameObject);
            }
        }

        /// <summary>Звать до вылета дроби: в упор она попадает сразу.</summary>
        public void BeginShot(WeaponData weapon, float shotDamage)
        {
            gun = weapon;
            damage = shotDamage * weapon.arc.share;
            armedUntil = Time.time + WaitForHit;
            full = ++shots >= weapon.arc.chargeShots;
            if (full)
            {
                shots = 0;
            }
            Charge = weapon.arc.chargeShots > 1 ? shots / (weapon.arc.chargeShots - 1f) : 1f;
            LastShot = Time.time;
        }

        /// <summary>Искры с вилки на дуле.</summary>
        public void ShowMuzzle(Transform muzzle, Vector3 origin, Vector3 direction)
        {
            bolts.Flash(origin, full ? 2.2f : 1.2f);
            for (int i = 0; i < (full ? 5 : 3); i++)
            {
                Vector3 way = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(-26f, 26f), 0f) * direction;
                way *= Random.Range(0.8f, full ? 2.6f : 1.6f);
                if (muzzle != null)
                {
                    bolts.StrikeFrom(bolts.Tip(muzzle), way, full ? 0.9f : 0.6f);
                }
                else
                {
                    bolts.Strike(origin, origin + way, full ? 0.9f : 0.6f);
                }
            }
        }

        private void OnEnemyHit(Health first)
        {
            if (Time.time > armedUntil)
            {
                return;
            }
            armedUntil = 0f; // остальная дробь этого выстрела новую цепь не начинает
            WeaponData.ArcSettings arc = gun.arc;
            struck.Clear();
            struck.Add(first);
            Shock(first, arc);
            again = first;
            againAt = Time.time + 0.12f;
            Vector3 from = Chest(first);
            LastChain = 0;
            for (int i = 0; i < (full ? arc.fullTargets : arc.targets); i++)
            {
                Health next = Nearest(from, arc.radius);
                if (next == null)
                {
                    break;
                }
                struck.Add(next);
                Vector3 to = Chest(next);
                bolts.Strike(from, to, full ? 1.25f : 0.9f);
                next.TakeDamage(damage);
                Shock(next, arc);
                from = to;
                LastChain++;
            }
            if (LastChain > 0 || full)
            {
                bolts.Flash(from, full ? 2f : 1f);
                SoundPlayer.PlayAt(full ? "arc_full" : "arc_jump", Chest(first));
            }
        }

        private void Update()
        {
            if (again != null && Time.time >= againAt)
            {
                Shock(again, gun.arc);
                again = null;
            }
        }

        private void Shock(Health health, WeaponData.ArcSettings arc)
        {
            if (health.TryGetComponent(out IArcSensitive wired))
            {
                wired.OnArc(full);
            }
            if (!health.IsAlive || !health.TryGetComponent(out ISlowable slowable))
            {
                return;
            }
            bool boss = health.TryGetComponent(out BossBase _);
            slowable.ApplySlow(boss ? BossSlow : full ? 0.05f : arc.slow, full ? arc.fullStun : arc.slowTime);
        }

        private Health Nearest(Vector3 from, float radius)
        {
            Health best = null;
            float near = radius;
            foreach (Health health in Health.All)
            {
                if (health.Team != Team.Enemy || !health.IsAlive || struck.Contains(health))
                {
                    continue;
                }
                float away = Vector3.Distance(from, Chest(health));
                if (away < near && Open(from, Chest(health)))
                {
                    near = away;
                    best = health;
                }
            }
            return best;
        }

        /// <summary>Сквозь стену молния не идёт, сквозь живых — да.</summary>
        private static bool Open(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            hit.collider.GetComponentInParent<Health>() != null;

        private static Vector3 Chest(Health health)
        {
            Vector3 at = health.transform.position;
            if (health.TryGetComponent(out Collider body) && body.enabled)
            {
                at.y = body.bounds.min.y + Mathf.Min(ChestHeight, body.bounds.size.y * 0.7f);
            }
            return at;
        }
    }
}
