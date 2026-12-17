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
            label.text = Loc.Format(dayCycle.IsNight ? "ui.clock.night" : "ui.clock.day", dayCycle.ClockText);
        }

#if UNITY_EDITOR
        public void SetupInEditor(DayCycle cycle, Text text, Button debugSkip, Text debugSkipText)
        {
            dayCycle = cycle;
            label = text;
            debugSkipButton = debugSkip;
            debugSkipLabel = debugSkipText;
        }
#endif
    }
}
