using SurvivalLife.Camp;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>Свет в комнате (лампа, камин): днём слабее, ночью ярче; огонь ещё и мерцает.</summary>
    [RequireComponent(typeof(Light))]
    public class RoomLight : MonoBehaviour
    {
        [SerializeField] private float day = 0.6f;
        [SerializeField] private float night = 3f;
        [Tooltip("Мерцание огня: доля яркости (0 — ровный свет)")]
        [Range(0f, 1f)] [SerializeField] private float flicker;

        private Light lamp;
        private DayCycle dayCycle;
        private float level = -1f;

        private void Awake()
        {
            lamp = GetComponent<Light>();
            dayCycle = FindAnyObjectByType<DayCycle>();
        }

        private void Update()
        {
            float target = dayCycle != null && dayCycle.IsNight ? night : day;
            level = level < 0f ? target : Mathf.MoveTowards(level, target, Time.deltaTime);
            float wave = flicker > 0f ? Mathf.PerlinNoise(Time.time * 5f, transform.position.x) * 2f - 1f : 0f;
            lamp.intensity = level * (1f + wave * flicker);
        }

#if UNITY_EDITOR
        public void SetupInEditor(float byDay, float byNight, float fire)
        {
            day = byDay;
            night = byNight;
            flicker = fire;
        }
#endif
    }
}
