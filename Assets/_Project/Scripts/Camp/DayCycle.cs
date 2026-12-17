using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Игровые сутки базы: часы из реального времени (UTC) по DayCycleSettings, солнце, рассеянный свет, небо.
    /// Ночью выжившие спят (CampLife), днём работают. Только вид — производство идёт в реальном времени.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        [SerializeField] private DayCycleSettings settings;
        [Tooltip("Солнце (Directional Light сцены)")]
        [SerializeField] private Light sun;
        [Tooltip("Наклон солнца по вертикали ночью (луна), градусы")]
        [SerializeField] private float moonPitch = 55f;

        private float baseIntensity = 1f;
        private float baseYaw;
        private Material sky;
        private float baseExposure = 1.3f;
        private bool night;
        private bool started;

        /// <summary>Отладка: сдвиг часов (не сохраняется).</summary>
        public float DebugOffsetHours { get; set; }

        /// <summary>Наступила ночь (true) или утро (false).</summary>
        public event Action<bool> NightChanged;

        public DayCycleSettings Settings => settings;

        /// <summary>Игровой час 0..24.</summary>
        public float Hour => HourAt(NowTicks);

        /// <summary>Часы базы «сейчас» в тиках UTC — с отладочным сдвигом (+3 ч сдвигает и их).</summary>
        public long NowTicks => DateTime.UtcNow.Ticks + (long)(DebugOffsetHours * SecondsPerHour * TimeSpan.TicksPerSecond);

        /// <summary>Игровой час 0..24 в момент utcTicks (без отладочного сдвига — он уже в NowTicks).</summary>
        public float HourAt(long utcTicks)
        {
            if (settings == null)
            {
                return 12f;
            }
            double seconds = utcTicks / (double)TimeSpan.TicksPerSecond;
            double phase = seconds / settings.CycleSeconds;
            double hour = (phase - Math.Floor(phase)) * 24.0 + settings.hourOffset;
            hour %= 24.0;
            return (float)(hour < 0 ? hour + 24.0 : hour);
        }

        /// <summary>Первый момент не раньше afterTicks, когда на часах базы hour.</summary>
        public long NextHourTicks(float hour, long afterTicks)
        {
            float delta = Mathf.Repeat(hour - HourAt(afterTicks), 24f);
            return afterTicks + (long)(delta * SecondsPerHour * TimeSpan.TicksPerSecond);
        }

        public bool IsNight => settings != null && settings.IsNight(Hour);

        /// <summary>«14:05».</summary>
        public string ClockText
        {
            get
            {
                float hour = Hour;
                int h = Mathf.FloorToInt(hour);
                int m = Mathf.FloorToInt((hour - h) * 60f);
                return h.ToString("00") + ":" + m.ToString("00");
            }
        }

        /// <summary>Сколько реальных секунд в одном игровом часе.</summary>
        public float SecondsPerHour => settings != null ? settings.CycleSeconds / 24f : 60f;

        private void Start()
        {
            if (sun != null)
            {
                baseIntensity = sun.intensity;
                baseYaw = sun.transform.eulerAngles.y;
                RenderSettings.sun = sun;
            }
            // Небо — копия материала (общий ассет не трогаем)
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_Exposure"))
                {
                    baseExposure = sky.GetFloat("_Exposure");
                }
            }
            night = IsNight;
            started = true;
            Apply();
        }

        private void OnDestroy()
        {
            if (sky != null)
            {
                Destroy(sky);
            }
        }

        private void Update()
        {
            Apply();
            bool nowNight = IsNight;
            if (started && nowNight != night)
            {
                night = nowNight;
                NightChanged?.Invoke(night);
            }
        }

        private void Apply()
        {
            if (settings == null)
            {
                return;
            }
            float hour = Hour;
            if (sun != null)
            {
                // Днём солнце идёт по небу (восход 6 → закат 21), ночью — «луна» сверху
                float day = Mathf.InverseLerp(settings.morningHour - 0.5f, settings.nightHour + 0.5f, hour);
                bool isDay = !settings.IsNight(hour);
                float pitch = isDay ? Mathf.Lerp(12f, 168f, day) : moonPitch;
                sun.transform.rotation = Quaternion.Euler(pitch, baseYaw, 0f);
                sun.intensity = baseIntensity * Mathf.Max(0f, settings.sunIntensity.Evaluate(hour));
                sun.color = settings.sunColor.Evaluate(hour / 24f);
            }
            RenderSettings.ambientIntensity = Mathf.Max(0f, settings.ambientIntensity.Evaluate(hour));
            if (sky != null && sky.HasProperty("_Exposure"))
            {
                sky.SetFloat("_Exposure", baseExposure * Mathf.Max(0f, settings.skyExposure.Evaluate(hour)));
            }
            // Рассеянный свет от неба пересчитывается не каждый кадр (дорого)
            if (Time.unscaledTime >= nextEnvironmentUpdate)
            {
                nextEnvironmentUpdate = Time.unscaledTime + 1f;
                DynamicGI.UpdateEnvironment();
            }
        }

        private float nextEnvironmentUpdate;

#if UNITY_EDITOR
        public void SetupInEditor(DayCycleSettings cycleSettings, Light sunLight)
        {
            settings = cycleSettings;
            sun = sunLight;
        }
#endif
    }
}
