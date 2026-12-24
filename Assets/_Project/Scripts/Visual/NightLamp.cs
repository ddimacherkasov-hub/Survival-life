using SurvivalLife.Camp;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>Фонарь на базе: свет горит только ночью.</summary>
    [RequireComponent(typeof(Light))]
    public class NightLamp : MonoBehaviour
    {
        private Light lamp;
        private DayCycle dayCycle;

        private void Awake()
        {
            lamp = GetComponent<Light>();
            dayCycle = FindAnyObjectByType<DayCycle>();
        }

        private void Update()
        {
            bool on = dayCycle != null && dayCycle.IsNight;
            if (lamp.enabled != on)
            {
                lamp.enabled = on;
            }
        }
    }
}
