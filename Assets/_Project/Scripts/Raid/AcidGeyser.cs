using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Кислотный гейзер (аэротенки Очистных): раз в несколько секунд красный круг, через секунду — выброс кислоты
    /// (короткая лужа, жжёт и замедляет). По ритму можно проскочить или заманить туда толпу.
    /// Работает, только когда герой рядом.
    /// </summary>
    public class AcidGeyser : MonoBehaviour
    {
        [SerializeField] private float radius = 2.2f;
        [SerializeField] private Vector2 interval = new Vector2(4f, 7f);
        [SerializeField] private float warning = 1f;
        [SerializeField] private float burstDuration = 2.5f;
        [SerializeField] private float dps = 18f;
        [SerializeField] private float activeDistance = 40f;
        [SerializeField] private Material telegraphMaterial;
        [SerializeField] private Material hazardMaterial;

        private Transform player;
        private float nextBurst;
        private float burstAt = -1f;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            nextBurst = Time.time + Random.Range(interval.x, interval.y);
        }

        private void Update()
        {
            if (burstAt > 0f)
            {
                if (Time.time >= burstAt)
                {
                    burstAt = -1f;
                    Burst();
                }
                return;
            }
            if (Time.time < nextBurst)
            {
                return;
            }
            nextBurst = Time.time + Random.Range(interval.x, interval.y);
            if (player == null || (player.position - transform.position).sqrMagnitude > activeDistance * activeDistance)
            {
                return;
            }
            TelegraphMarker.Spawn(transform.position, radius, warning, telegraphMaterial);
            burstAt = Time.time + warning;
        }

        private void Burst()
        {
            var zone = new GameObject("GeyserAcid");
            zone.transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
            zone.AddComponent<HazardZone>().Setup(radius, burstDuration, dps, 0.6f, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.70f, 1f, 0.30f), DamageType.Acid);
            EffectPool.AcidSplash(transform.position, radius);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Material telegraph, Material hazard)
        {
            telegraphMaterial = telegraph;
            hazardMaterial = hazard;
        }
#endif
    }
}
