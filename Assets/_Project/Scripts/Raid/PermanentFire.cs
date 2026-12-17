using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Участок, который горит всегда (Нефтебаза). Огненная зона на всё время рейда.</summary>
    public class PermanentFire : MonoBehaviour
    {
        [SerializeField] private float radius = 2.5f;
        [SerializeField] private float dps = 12f;
        [SerializeField] private Material hazardMaterial;

        private void Start()
        {
            gameObject.AddComponent<HazardZone>().Setup(radius, 1e6f, dps, 1f, hazardMaterial,
                new Color(1f, 0.4f, 0.08f), new Color(1f, 0.75f, 0.2f), DamageType.Fire, 4f, 2f);
        }
    }
}
