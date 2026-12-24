using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Раздаёт голос врагам (<see cref="CreatureSounds"/>), как только они появились. Префабы и генераторы сцен
    /// из-за звука трогать не нужно.
    /// </summary>
    public class CreatureSoundSpawner : MonoBehaviour
    {
        private const float Interval = 0.2f;

        private float next;

        private void Update()
        {
            if (Time.time < next)
            {
                return;
            }
            next = Time.time + Interval;
            var living = Health.All;
            for (int i = 0; i < living.Count; i++)
            {
                Health health = living[i];
                if (health != null && health.IsAlive && !health.TryGetComponent(out CreatureSounds _) &&
                    CreatureSounds.Fits(health))
                {
                    health.gameObject.AddComponent<CreatureSounds>();
                }
            }
        }
    }
}
