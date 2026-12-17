using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Игровые сутки на базе (только вид и распорядок выживших; производство и таймеры идут в реальном времени).
    /// Длительность и часы — правь в Inspector: Data/Survivors/DayCycleSettings.asset. Время берётся из реальных часов (UTC),
    /// поэтому после правки длительности сутки просто пойдут с новой скоростью.
    /// </summary>
    [CreateAssetMenu(fileName = "DayCycleSettings", menuName = "Survival Life/Day Cycle Settings")]
    public class DayCycleSettings : ScriptableObject
    {
        [Tooltip("Сколько реальных минут длятся одни игровые сутки")]
        [Min(1f)] public float cycleMinutes = 24f;
        [Tooltip("Сдвиг часов (игровые часы), если хочется, чтобы сутки начинались в другое время")]
        [Range(0f, 24f)] public float hourOffset;

        [Header("Распорядок (игровые часы 0..24)")]
        [Tooltip("Утро: выжившие просыпаются и идут на работу")]
        [Range(0f, 24f)] public float morningHour = 6f;
        [Tooltip("Вечер: выжившие идут спать")]
        [Range(0f, 24f)] public float nightHour = 21f;

        [Header("Свет")]
        [Tooltip("Яркость солнца (0..1 от исходной) по часам 0..24")]
        public AnimationCurve sunIntensity = new AnimationCurve(
            new Keyframe(0f, 0.12f), new Keyframe(5f, 0.12f), new Keyframe(6.5f, 0.6f), new Keyframe(9f, 1f),
            new Keyframe(17f, 1f), new Keyframe(20f, 0.6f), new Keyframe(21.5f, 0.15f), new Keyframe(24f, 0.12f));
        [Tooltip("Цвет солнца по суткам (0 — полночь, 0.5 — полдень)")]
        public Gradient sunColor = DefaultSunColor();
        [Tooltip("Рассеянный свет (множитель) по часам 0..24")]
        public AnimationCurve ambientIntensity = new AnimationCurve(
            new Keyframe(0f, 0.3f), new Keyframe(5f, 0.3f), new Keyframe(7f, 1f), new Keyframe(19f, 1f),
            new Keyframe(21.5f, 0.3f), new Keyframe(24f, 0.3f));
        [Tooltip("Яркость неба (множитель) по часам 0..24")]
        public AnimationCurve skyExposure = new AnimationCurve(
            new Keyframe(0f, 0.12f), new Keyframe(5f, 0.12f), new Keyframe(7f, 1f), new Keyframe(19f, 1f),
            new Keyframe(21.5f, 0.12f), new Keyframe(24f, 0.12f));

        public float CycleSeconds => Mathf.Max(60f, cycleMinutes * 60f);

        /// <summary>Ночь (выжившие спят) — между nightHour и morningHour.</summary>
        public bool IsNight(float hour)
        {
            return nightHour > morningHour ? hour >= nightHour || hour < morningHour : hour >= nightHour && hour < morningHour;
        }

        private static Gradient DefaultSunColor()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.55f, 0.62f, 0.95f), 0f),
                    new GradientColorKey(new Color(1f, 0.62f, 0.4f), 0.27f),
                    new GradientColorKey(new Color(1f, 0.97f, 0.9f), 0.4f),
                    new GradientColorKey(new Color(1f, 0.97f, 0.9f), 0.75f),
                    new GradientColorKey(new Color(1f, 0.55f, 0.35f), 0.85f),
                    new GradientColorKey(new Color(0.55f, 0.62f, 0.95f), 0.92f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }
    }
}
