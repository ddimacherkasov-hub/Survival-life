using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Пуля рейдера: летит, бьёт героя (проверка по расстоянию — герой на слое Ignore Raycast), зомби, бочки.
    /// Своих (рейдеров) пролетает. Стены останавливают.
    /// Задано дуло (muzzle) — видимая пуля вылетает из него и за первые метры ложится на настоящую линию полёта;
    /// попадания от этого не меняются.
    /// </summary>
    public class RaiderBullet : MonoBehaviour
    {
        private const float PlayerRadius = 0.55f;
        private const float TrailLength = 1.6f, TrailWidth = 0.07f;
        private const float SettleDistance = 5f; // за сколько метров видимая пуля сходит от дула на линию полёта

        private readonly RaycastHit[] hits = new RaycastHit[12];
        private Vector3 direction;
        private float speed;
        private float damage;
        private float maxDistance;
        private float traveled;
        private Health player;
        private Transform shell;      // видимая пуля, если вылетает из дула
        private Vector3 shellOffset;

        /// <param name="shooter">Ось стрелка: зомби, который прижался к нему вплотную, тоже получит пулю
        /// (точка вылета уже внутри него, а луч не видит коллайдер, в котором начался).</param>
        public static void Fire(Vector3 origin, Vector3 dir, float speed, float damage, float range, Health player,
            Material material, Vector3? muzzle = null, Vector3? shooter = null)
        {
            if (shooter.HasValue && HitPointBlank(shooter.Value, origin, dir.normalized, damage))
            {
                return;
            }
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            GameObject go = muzzle.HasValue ? new GameObject() : cube;
            go.name = "RaiderBullet";
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(dir);
            if (muzzle.HasValue)
            {
                cube.name = "Shell";
                cube.transform.SetParent(go.transform, false);
            }
            cube.transform.localScale = new Vector3(0.035f, 0.035f, 0.35f);
            var rend = cube.GetComponent<Renderer>();
            if (material != null)
            {
                rend.sharedMaterial = material;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var bullet = go.AddComponent<RaiderBullet>();
            bullet.direction = dir.normalized;
            bullet.speed = speed;
            bullet.damage = damage;
            bullet.maxDistance = range;
            bullet.player = player;
            if (muzzle.HasValue)
            {
                bullet.shell = cube.transform;
                bullet.shellOffset = muzzle.Value - origin;
                bullet.PlaceShell();
            }

            // Тонкий светящийся след, как у пуль героя. Вешаем, когда пуля уже у дула: оттуда он и начинается
            var trail = cube.AddComponent<TrailRenderer>();
            trail.sharedMaterial = rend.sharedMaterial;
            trail.time = TrailLength / Mathf.Max(1f, speed);
            trail.minVertexDistance = 0.1f;
            trail.widthCurve = AnimationCurve.Linear(0f, TrailWidth, 1f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Зомби между осью стрелка и точкой вылета. Стена на этом пути — как раньше: пуля летит от дула.</summary>
        private static bool HitPointBlank(Vector3 axis, Vector3 origin, Vector3 dir, float damage)
        {
            axis.y = origin.y;
            Health victim = null;
            foreach (Collider touching in Physics.OverlapSphere(axis, 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Health near = Zombie(touching);
                if (near != null && Vector3.Dot(near.transform.position - axis, dir) > 0f)
                {
                    victim = near;
                    break;
                }
            }
            Vector3 path = origin - axis;
            float nearest = float.MaxValue;
            if (victim == null && path.sqrMagnitude > 0.0001f)
            {
                foreach (RaycastHit hit in Physics.RaycastAll(axis, path.normalized, path.magnitude,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.distance < nearest && hit.collider.GetComponentInParent<RaiderAI>() == null &&
                        hit.collider.GetComponentInParent<BossBase>() == null)
                    {
                        nearest = hit.distance;
                        victim = Zombie(hit.collider);
                    }
                }
            }
            if (victim == null)
            {
                return false;
            }
            DamageCalc.Apply(victim, damage, DamageType.Physical);
            return true;
        }

        private static Health Zombie(Collider c)
        {
            ZombieAI zombie = c.GetComponentInParent<ZombieAI>();
            return zombie != null && !zombie.IsDead ? zombie.GetComponent<Health>() : null;
        }

        private void PlaceShell()
        {
            Vector3 now = ShellAt(traveled);
            shell.SetPositionAndRotation(transform.position + now,
                Quaternion.LookRotation(direction * 0.2f + ShellAt(traveled + 0.2f) - now));
        }

        private Vector3 ShellAt(float distance) =>
            shellOffset * (1f - Mathf.SmoothStep(0f, 1f, distance / SettleDistance));

        private void Update()
        {
            float step = speed * Time.deltaTime;
            Vector3 from = transform.position;

            // Ближайшее препятствие / цель на отрезке (кроме рейдеров)
            float hitDistance = float.MaxValue;
            Health hitHealth = null;
            RaycastHit nearest = default;
            int count = Physics.RaycastNonAlloc(from, direction, hits, step, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c.GetComponentInParent<RaiderAI>() != null)
                {
                    continue;
                }
                if (hits[i].distance < hitDistance)
                {
                    nearest = hits[i];
                    hitDistance = hits[i].distance;
                    hitHealth = c.GetComponentInParent<Health>();
                }
            }

            // Герой (Ignore Raycast) — по расстоянию до отрезка
            if (player != null && player.IsAlive)
            {
                Vector3 center = player.transform.position;
                center.y = from.y;
                Vector3 toPlayer = center - from;
                float along = Vector3.Dot(toPlayer, direction);
                if (along >= 0f && along <= step && along < hitDistance)
                {
                    float across = (toPlayer - direction * along).magnitude;
                    if (across <= PlayerRadius)
                    {
                        player.TakeDamage(damage);
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            if (hitDistance < float.MaxValue)
            {
                if (hitHealth != null)
                {
                    DamageCalc.Apply(hitHealth, damage, DamageType.Physical);
                }
                if (hitHealth == null || !hitHealth.TryGetComponent(out HitEffect _))
                {
                    EffectPool.Impact(nearest.point, nearest.normal, nearest.collider);
                }
                Destroy(gameObject);
                return;
            }

            transform.position = from + direction * step;
            traveled += step;
            if (shell != null)
            {
                PlaceShell();
            }
            if (traveled >= maxDistance)
            {
                Destroy(gameObject);
            }
        }
    }
}
