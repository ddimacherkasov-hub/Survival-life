using System;
using SurvivalLife.Items;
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
        [Tooltip("Сезоны (этап 6.5): календарь, длина ночи, множители")]
        [SerializeField] private SeasonSettings seasons;
        [Tooltip("Солнце (Directional Light сцены)")]
        [SerializeField] private Light sun;
        [Tooltip("Наклон солнца по вертикали ночью (луна), градусы")]
        [SerializeField] private float moonPitch = 55f;
        [Tooltip("Солнце идёт низко со стороны камеры: стены, которые видит игрок, освещены весь день. Выключено — через зенит, как раньше")]
        [SerializeField] private bool lowSun;
        [Tooltip("Прибавка к силе лунного света при низком солнце: ночью видно зомби у забора. 0 — как раньше")]
        [SerializeField] private float moonlight = 0.3f;
        [Tooltip("Оттенок солнца поверх цвета по часам")]
        [SerializeField] private Color sunWarmth = Color.white;
        [Tooltip("Только часы: свет сцены не трогать (бункер под землёй)")]
        [SerializeField] private bool clockOnly;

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
        public long NowTicks => DateTime.UtcNow.Ticks + DebugOffsetTicks;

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

        public bool IsNight => settings != null && (BattleNight || IsNightHour(Hour, MorningHour, NightHour));

        /// <summary>
        /// Идёт бой с ордой: на базе глухая ночь, даже если Вилли вернулся днём и орда ждала его. Только свет и сон
        /// жителей: часы, сезон и производство идут как шли.
        /// </summary>
        public bool BattleNight { get; set; }

        private const float BattleHour = 1.5f;

        /// <summary>Утро и вечер текущего сезона (без сезонов — из DayCycleSettings).</summary>
        public float MorningHour => CurrentSeasonData?.morningHour ?? (settings != null ? settings.morningHour : 6f);
        public float NightHour => CurrentSeasonData?.nightHour ?? (settings != null ? settings.nightHour : 21f);

        private static bool IsNightHour(float hour, float morning, float night)
        {
            return night > morning ? hour >= night || hour < morning : hour >= night && hour < morning;
        }

        // ---------- Сезоны и календарь (6.5) ----------

        public SeasonSettings Seasons => seasons;

        /// <summary>Отладочный сдвиг часов в тиках.</summary>
        public long DebugOffsetTicks => (long)(DebugOffsetHours * SecondsPerHour * TimeSpan.TicksPerSecond);

        private int DaysPerSeason => seasons != null ? Mathf.Max(1, seasons.daysPerSeason) : 7;

        /// <summary>Сколько суток базы прошло к моменту (дробное; полночь — целое).</summary>
        private double CyclesAt(long baseTicks) => CyclesAt(settings, baseTicks);

        private static double CyclesAt(DayCycleSettings settings, long baseTicks)
        {
            double cycle = settings != null ? settings.CycleSeconds : 1440.0;
            double offset = settings != null ? settings.hourOffset / 24.0 : 0.0;
            return baseTicks / (double)TimeSpan.TicksPerSecond / cycle + offset;
        }

        /// <summary>Начало календаря: день 1 весны. Новая игра (или старое сохранение) — с сегодняшнего дня.</summary>
        private long CalendarStart
        {
            get
            {
                var session = Save.GameSession.Instance;
                if (session == null)
                {
                    return 0;
                }
                if (session.Camp.calendarStartUtcTicks == 0)
                {
                    session.Camp.calendarStartUtcTicks = NowTicks;
                }
                return session.Camp.calendarStartUtcTicks;
            }
        }

        /// <summary>Номер суток с начала календаря (0 — первые) в момент часов базы.</summary>
        public int DayIndexAt(long baseTicks) => DayIndex(settings, CalendarStart, baseTicks);

        /// <summary>То же без сцены базы (главное меню): <paramref name="start"/> — начало календаря из сохранения.</summary>
        public static int DayIndex(DayCycleSettings settings, long start, long baseTicks) =>
            Mathf.Max(0, (int)(Math.Floor(CyclesAt(settings, baseTicks)) - Math.Floor(CyclesAt(settings, start))));

        public Season SeasonAt(long baseTicks) => (Season)(DayIndexAt(baseTicks) / DaysPerSeason % 4);

        public Season CurrentSeason => SeasonAt(NowTicks);
        public SeasonData CurrentSeasonData => SeasonDataAt(NowTicks);
        public SeasonData SeasonDataAt(long baseTicks) => seasons != null ? seasons.Get(SeasonAt(baseTicks)) : null;

        /// <summary>Сезон в момент реального времени (тики UTC) — для таймеров производства и еды.</summary>
        public SeasonData SeasonDataAtReal(long utcTicks) => SeasonDataAt(utcTicks + DebugOffsetTicks);

        /// <summary>День сезона 1..daysPerSeason.</summary>
        public int DayOfSeason => DayIndexAt(NowTicks) % DaysPerSeason + 1;
        public int DaysInSeason => DaysPerSeason;
        public int Year => DayIndexAt(NowTicks) / (DaysPerSeason * 4) + 1;

        /// <summary>Первая полночь следующего сезона (часы базы).</summary>
        public long NextSeasonStartTicks(long baseTicks)
        {
            long start = CalendarStart;
            double startDay = Math.Floor(CyclesAt(start));
            int nextDay = (DayIndexAt(baseTicks) / DaysPerSeason + 1) * DaysPerSeason;
            double cycle = settings != null ? settings.CycleSeconds : 1440.0;
            double offset = settings != null ? settings.hourOffset / 24.0 : 0.0;
            double seconds = (startDay + nextDay - offset) * cycle;
            long ticks = (long)(seconds * TimeSpan.TicksPerSecond);
            return Math.Max(ticks, baseTicks + 1);
        }

        /// <summary>То же в реальном времени (для производства по кускам).</summary>
        public long NextSeasonChangeReal(long utcTicks) => NextSeasonStartTicks(utcTicks + DebugOffsetTicks) - DebugOffsetTicks;

        public Season NextSeason => (Season)(((int)CurrentSeason + 1) % 4);

        /// <summary>Сколько реальных секунд до смены сезона.</summary>
        public float SecondsToNextSeason =>
            Mathf.Max(0f, (float)((NextSeasonStartTicks(NowTicks) - NowTicks) / (double)TimeSpan.TicksPerSecond));

        /// <summary>Скоро смена сезона (за warnHours игровых часов).</summary>
        public bool SeasonChangeSoon => seasons != null && SecondsToNextSeason <= seasons.warnHours * SecondsPerHour;

        // ---------- Вид сезона (6.5б): плавный переход за blendHours от начала сезона ----------

        /// <summary>Прошлый и текущий сезон и доля перехода 0..1 (1 — вид целиком нового сезона).</summary>
        public float SeasonBlend(out SeasonData previous, out SeasonData current)
        {
            current = CurrentSeasonData;
            previous = current;
            if (current == null || seasons == null)
            {
                return 1f;
            }
            previous = seasons.Get((Season)(((int)current.season + 3) % 4));
            int dayIndex = DayIndexAt(NowTicks);
            if (dayIndex < DaysPerSeason || seasons.blendHours <= 0f)
            {
                return 1f; // самый первый сезон игры — без перехода
            }
            float hoursIn = (dayIndex % DaysPerSeason) * 24f + Hour;
            return Mathf.Clamp01(hoursIn / seasons.blendHours);
        }

        public Color SeasonSunTint => BlendSeason(s => s.sunTint, Color.white);
        public float SeasonSunIntensity => BlendSeason(s => s.sunIntensity, 1f);
        public float SeasonAmbient => BlendSeason(s => s.ambientIntensity, 1f);

        /// <summary>Цвет земли сезона и сколько он перекрывает обычный.</summary>
        public Color SeasonGround(Color baseColor)
        {
            float t = SeasonBlend(out SeasonData previous, out SeasonData current);
            if (current == null)
            {
                return baseColor;
            }
            Color from = Color.Lerp(baseColor, previous.groundColor, previous.groundAmount);
            Color to = Color.Lerp(baseColor, current.groundColor, current.groundAmount);
            return Color.Lerp(from, to, t);
        }

        /// <summary>Сила погоды 0..1 (снег, листопад) с учётом перехода.</summary>
        public float WeatherAmount(SeasonWeather weather)
        {
            float t = SeasonBlend(out SeasonData previous, out SeasonData current);
            if (current == null)
            {
                return 0f;
            }
            return (current.weather == weather ? t : 0f) + (previous.weather == weather ? 1f - t : 0f);
        }

        private float BlendSeason(Func<SeasonData, float> get, float fallback)
        {
            float t = SeasonBlend(out SeasonData previous, out SeasonData current);
            return current == null ? fallback : Mathf.Lerp(get(previous), get(current), t);
        }

        private Color BlendSeason(Func<SeasonData, Color> get, Color fallback)
        {
            float t = SeasonBlend(out SeasonData previous, out SeasonData current);
            return current == null ? fallback : Color.Lerp(get(previous), get(current), t);
        }

        /// <summary>
        /// Час для кривых света: сезонные утро и вечер растягиваются на обычные (6 и 21), чтобы рассвет и закат
        /// приходились на сезонные часы (зимой темнеет в 19, летом — в 22).
        /// </summary>
        private float LightHour(float hour)
        {
            float m = MorningHour, n = NightHour;
            float m0 = settings.morningHour, n0 = settings.nightHour;
            if (n <= m || n0 <= m0)
            {
                return hour;
            }
            if (hour >= m && hour < n)
            {
                return m0 + (hour - m) / (n - m) * (n0 - m0);
            }
            float nightLength = 24f - (n - m);
            float into = Mathf.Repeat(hour - n, 24f);
            return Mathf.Repeat(n0 + into / nightLength * (24f - (n0 - m0)), 24f);
        }

        /// <summary>Множитель производства предмета сейчас.</summary>
        public float ProductionFactor(ItemData item) => CurrentSeasonData?.ProductionFactor(item) ?? 1f;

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
            if (RenderSettings.skybox != null && !clockOnly)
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
            if (settings == null || clockOnly)
            {
                return;
            }
            float hour = BattleNight ? BattleHour : Hour;
            float lightHour = LightHour(hour); // кривые света — по сезонным рассвету и закату
            if (sun != null)
            {
                // Днём солнце идёт по небу (восход 6 → закат 21), ночью — «луна» сверху. Не ниже 24° над горизонтом:
                // иначе тени от построек ложатся через полбазы
                float day = Mathf.InverseLerp(MorningHour - 0.5f, NightHour + 0.5f, hour);
                bool isDay = !IsNightHour(hour, MorningHour, NightHour);
                float pitch = isDay ? Mathf.Lerp(24f, 156f, day) : moonPitch;
                float yaw = baseYaw;
                if (lowSun)
                {
                    // утром с востока, вечером с запада, всегда немного с юга — оттуда смотрит камера
                    pitch = isDay ? 27f + 16f * Mathf.Sin(day * Mathf.PI) : moonPitch;
                    yaw = isDay ? Mathf.Lerp(-60f, 60f, day) : -30f;
                }
                sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                sun.intensity = baseIntensity * Mathf.Max(0f, settings.sunIntensity.Evaluate(lightHour)) * SeasonSunIntensity;
                if (lowSun && !isDay)
                {
                    // луна разгорается за первый час ночи и гаснет за последний
                    float sinceDusk = Mathf.Repeat(hour - NightHour, 24f), untilDawn = Mathf.Repeat(MorningHour - hour, 24f);
                    sun.intensity += moonlight * Mathf.Clamp01(Mathf.Min(sinceDusk, untilDawn));
                }
                sun.color = settings.sunColor.Evaluate(lightHour / 24f) * SeasonSunTint * (isDay ? sunWarmth : Color.white);
            }
            RenderSettings.ambientIntensity = Mathf.Max(0f, settings.ambientIntensity.Evaluate(lightHour)) * SeasonAmbient;
            if (sky != null && sky.HasProperty("_Exposure"))
            {
                sky.SetFloat("_Exposure", baseExposure * Mathf.Max(0f, settings.skyExposure.Evaluate(lightHour)));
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
        public void SetupInEditor(DayCycleSettings cycleSettings, Light sunLight, SeasonSettings seasonSettings)
        {
            seasons = seasonSettings;
            settings = cycleSettings;
            sun = sunLight;
        }

        /// <summary>Бункер: часы те же, сезонов и солнца внизу нет.</summary>
        public void SetClockInEditor(DayCycleSettings cycleSettings)
        {
            settings = cycleSettings;
            clockOnly = true;
        }

        public void SetLowSunInEditor(Color warmth)
        {
            lowSun = true;
            sunWarmth = warmth;
        }
#endif
    }
}
