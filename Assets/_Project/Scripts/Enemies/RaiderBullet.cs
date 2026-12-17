using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Пуля рейдера: летит, бьёт героя (проверка по расстоянию — герой на слое Ignore Raycast), зомби, бочки.
    /// Своих (рейдеров) пролетает. Стены останавливают.
    /// </summary>
    public class RaiderBullet : MonoBehaviour
    {
        private const float PlayerRadius = 0.55f;

        private readonly RaycastHit[] hits = new RaycastHit[12];
        private Vector3 direction;
        private float speed;
        private float damage;
        private float maxDistance;
        private float traveled;
        private Health player;

        public static void Fire(Vector3 origin, Vector3 dir, float speed, float damage, float range, Health player,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "RaiderBullet";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(dir);
            go.transform.localScale = new Vector3(0.06f, 0.06f, 0.7f);
            var rend = go.GetComponent<Renderer>();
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
        }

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
            if (traveled >= maxDistance)
            {
                Destroy(gameObject);
            }
        }
    }
}
