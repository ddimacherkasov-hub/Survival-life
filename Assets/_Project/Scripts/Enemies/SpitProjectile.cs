using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Плевок Плевуна: летит по прямой, бьёт героя при касании, исчезает о стену.
    /// Летит медленно — от него можно увернуться.
    /// (Герой на слое Ignore Raycast, поэтому попадание по нему — проверкой расстояния.)
    /// </summary>
    public class SpitProjectile : MonoBehaviour
    {
        [SerializeField] private float hitRadius = 0.75f;
        [SerializeField] private float maxDistance = 16f;

        private Vector3 direction;
        private float speed;
        private float damage;
        private float traveled;
        private Health target;

        public void Launch(Vector3 position, Vector3 dir, float projectileSpeed, float projectileDamage, Health targetHealth)
        {
            transform.position = position;
            direction = dir.normalized;
            speed = projectileSpeed;
            damage = projectileDamage;
            target = targetHealth;
            traveled = 0f;
        }

        private void Update()
        {
            float step = speed * Time.deltaTime;

            if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<ZombieAI>() == null)
            {
                Destroy(gameObject); // стена/ящик
                return;
            }

            transform.position += direction * step;
            traveled += step;

            if (target != null && target.IsAlive)
            {
                Vector3 offset = target.transform.position - transform.position;
                offset.y *= 0.5f; // капсула героя высокая — по вертикали прощаем больше
                if (offset.sqrMagnitude <= hitRadius * hitRadius)
                {
                    DamageCalc.Apply(target, damage, DamageType.Acid);
                    Destroy(gameObject);
                    return;
                }
            }

            if (traveled >= maxDistance)
            {
                Destroy(gameObject);
            }
        }
    }
}
