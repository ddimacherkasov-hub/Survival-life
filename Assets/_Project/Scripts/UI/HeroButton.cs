using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кнопка «Герой · ур. N» на базе: уровень героя и свободные очки навыков (подсвечена, пока есть что вложить),
    /// открывает окно навыков напарника <see cref="HeroSkillsWindow"/>. Задаёт HeroProgress настройки прокачки,
    /// чтобы навыки (например «Грузоподъёмность» в сборах) считались и до открытия окна.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class HeroButton : MonoBehaviour
    {
        [SerializeField] private HeroProgressionSettings settings;
        [SerializeField] private HeroSkillsWindow skillsWindow;
        [SerializeField] private Button button;
        [SerializeField] private Text label;

        private static readonly Color NormalColor = new Color(0.3f, 0.3f, 0.42f, 0.95f);
        private static readonly Color PointsColor = new Color(0.8f, 0.55f, 0.15f, 0.95f);

        private HeroProgress progress;

        /// <summary>Рядом с ней стоит кнопка дневника (<see cref="DiaryWindow"/>).</summary>
        public Button Button => button;

        private void Awake()
        {
            progress = HeroProgress.Instance;
            progress.SetSettings(settings);
        }

        private void OnEnable()
        {
            if (progress != null)
            {
                progress.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (progress != null)
            {
                progress.Changed -= Refresh;
            }
        }

        private void Start()
        {
            button?.onClick.AddListener(Open);
            Refresh();
        }

        public void Open()
        {
            if (skillsWindow != null)
            {
                skillsWindow.Open();
            }
        }

        private void Refresh()
        {
            int points = progress.UnspentPoints;
            if (label != null)
            {
                label.text = points > 0
                    ? Loc.Format("ui.hero.button_points", progress.Level, points)
                    : Loc.Format("ui.hero.button", progress.Level);
            }
            if (button != null && button.image != null)
            {
                button.image.color = points > 0 ? PointsColor : NormalColor;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(HeroProgressionSettings progression, HeroSkillsWindow window, Button open, Text text)
        {
            settings = progression;
            skillsWindow = window;
            button = open;
            label = text;
        }
#endif
    }
}
