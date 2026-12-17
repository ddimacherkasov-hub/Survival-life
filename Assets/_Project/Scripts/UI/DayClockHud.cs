using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Часы базы: «14:05 · день» / «23:10 · ночь — все спят».</summary>
    public class DayClockHud : MonoBehaviour
    {
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private Text label;
        [Tooltip("Отладка: кнопка «+3 часа» (только в отладочной сборке)")]
        [SerializeField] private Button debugSkipButton;
        [SerializeField] private Text debugSkipLabel;
        [SerializeField] private float debugSkipHours = 3f;
        [Tooltip("Отладка: «+1 сезон» — сдвиг часов на сезон")]
        [SerializeField] private Button debugSeasonButton;
        [SerializeField] private Text debugSeasonLabel;

        private float nextRefresh;

        private void Awake()
        {
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
        }

        private void Start()
        {
            if (debugSkipButton != null)
            {
                debugSkipButton.gameObject.SetActive(Debug.isDebugBuild);
                debugSkipButton.onClick.AddListener(() =>
                {
                    dayCycle.DebugOffsetHours += debugSkipHours;
                    CampLife life = FindAnyObjectByType<CampLife>();
                    if (life != null)
                    {
                        life.SnapAll();
                    }
                    Refresh();
                });
            }
            if (debugSkipLabel != null)
            {
                debugSkipLabel.text = Loc.Format("ui.clock.debug_skip", debugSkipHours);
            }
            if (debugSeasonButton != null)
            {
                debugSeasonButton.gameObject.SetActive(Debug.isDebugBuild && dayCycle != null && dayCycle.Seasons != null);
                debugSeasonButton.onClick.AddListener(() =>
                {
                    dayCycle.DebugOffsetHours += dayCycle.DaysInSeason * 24f;
                    CampLife life = FindAnyObjectByType<CampLife>();
                    if (life != null)
                    {
                        life.SnapAll();
                    }
                    Refresh();
                });
            }
            if (debugSeasonLabel != null)
            {
                debugSeasonLabel.text = Loc.Get("ui.clock.debug_season");
            }
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            if (dayCycle == null || label == null)
            {
                return;
            }
            string text = Loc.Format(dayCycle.IsNight ? "ui.clock.night" : "ui.clock.day", dayCycle.ClockText);
            SeasonData season = dayCycle.CurrentSeasonData;
            if (season != null)
            {
                // Вторая строка: «Весна · сутки 3 из 7 · год 1» (+ «скоро зима» за warnHours)
                string line = Loc.Format("ui.clock.season", Loc.Get(season.nameKey), dayCycle.DayOfSeason,
                    dayCycle.DaysInSeason, dayCycle.Year);
                if (dayCycle.SeasonChangeSoon)
                {
                    SeasonData next = dayCycle.Seasons.Get(dayCycle.NextSeason);
                    line += " · " + UiFormat.Warning(Loc.Format("ui.clock.season_soon",
                        Loc.Get(next.nameKey).ToLowerInvariant(), UiFormat.Time(dayCycle.SecondsToNextSeason)));
                }
                text += "\n<size=22>" + line + "</size>";
            }
            label.text = text;
        }

#if UNITY_EDITOR
        public void SetupInEditor(DayCycle cycle, Text text, Button debugSkip, Text debugSkipText, Button debugSeason,
            Text debugSeasonText)
        {
            debugSeasonButton = debugSeason;
            debugSeasonLabel = debugSeasonText;
            dayCycle = cycle;
            label = text;
            debugSkipButton = debugSkip;
            debugSkipLabel = debugSkipText;
        }
#endif
    }
}
