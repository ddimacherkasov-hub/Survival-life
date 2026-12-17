using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Опасная зона на всё время рейда: вечно горящий участок (Нефтебаза) или отстойник с кислотой (Очистные).
    /// </summary>
    public class PermanentFire : MonoBehaviour
    {
        [SerializeField] private float radius = 2.5f;
        [SerializeField] private float dps = 12f;
        [SerializeField] private DamageType damageType = DamageType.Fire;
        [Tooltip("Замедление в зоне (1 — нет)")]
        [Range(0.05f, 1f)] [SerializeField] private float slow = 1f;
        [SerializeField] private Material hazardMaterial;

        private void Start()
        {
            bool acid = damageType == DamageType.Acid;
            gameObject.AddComponent<HazardZone>().Setup(radius, 1e6f, dps, slow, hazardMaterial,
                acid ? new Color(0.45f, 0.95f, 0.15f) : new Color(1f, 0.4f, 0.08f),
                acid ? new Color(0.70f, 1f, 0.30f) : new Color(1f, 0.75f, 0.2f),
                damageType, acid ? 0f : 4f, acid ? 0f : 2f);
        }
    }
}
