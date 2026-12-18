using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Лужа масла (Масляное болото на Свалке): зомби в ней вязнут (замедление). Огонь или взрыв рядом —
    /// лужа вспыхивает на <see cref="burnSeconds"/> и поджигает соседние лужи (цепочкой). Потом выгорает.
    /// </summary>
    public class OilPuddle : MonoBehaviour
    {
        [SerializeField] private float radius = 3f;
        [Tooltip("Замедление зомби в луже (1 — нет)")]
        [Range(0.1f, 1f)] [SerializeField] private float slow = 0.5f;
        [SerializeField] private float burnSeconds = 14f;
        [SerializeField] private float burnDps = 18f;
        [SerializeField] private Material hazardMaterial;

        private GameObject slowZone;
        private bool burning;

        /// <summary>Поджечь лужи в радиусе (огненная зона, взрыв гранаты или бочки).</summary>
        public static void IgniteAround(Vector3 center, float range)
        {
            foreach (Collider c in Physics.OverlapSphere(center, range + 0.5f, ~0, QueryTriggerInteraction.Collide))
            {
                if (c.TryGetComponent(out OilPuddle puddle))
                {
                    puddle.Ignite();
                }
            }
        }

        private void Start()
        {
            slowZone = new GameObject("OilSlow");
            slowZone.transform.SetParent(transform, false);
            slowZone.AddComponent<HazardZone>().Setup(radius, 1e6f, 0f, slow, hazardMaterial,
                new Color(0.10f, 0.09f, 0.07f), new Color(0.20f, 0.17f, 0.12f), DamageType.Physical, 0f, 0f);

            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = radius;
            gameObject.layer = 2; // Ignore Raycast: не ловит пули и лучи видимости
        }

        public void Ignite()
        {
            if (burning)
            {
                return;
            }
            burning = true;
            if (slowZone != null)
            {
                Destroy(slowZone);
            }
            var fire = new GameObject("OilFire");
            fire.transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
            fire.AddComponent<HazardZone>().Setup(radius, burnSeconds, burnDps, 1f, hazardMaterial,
                new Color(1f, 0.42f, 0.08f), new Color(1f, 0.78f, 0.22f), DamageType.Fire, 6f, 2f);
            Destroy(gameObject);
        }

#if UNITY_EDITOR
        public void SetupInEditor(float puddleRadius, Material material)
        {
            radius = puddleRadius;
            hazardMaterial = material;
        }
#endif
    }
}
