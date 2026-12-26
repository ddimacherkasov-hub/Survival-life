using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кнопка «Герой · ур. N» на базе: уровень героя, а пока есть что вложить — цвет и бейдж с числом очков;
    /// после рейда о них напоминает плашка сверху. Нажатие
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

        /// <summary>Бейдж «есть свободные очки» — и на кнопке рюкзака в рейде.</summary>
        public static Color BadgeColor => new Color(0.24f, 0.67f, 0.31f);

        private HeroProgress progress;
        private RectTransform badge;
        private Text badgeText;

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
            BuildBadge();
            Refresh();
            // Только после рейда: в остальное время хватает бейджа
            int points = progress.PointsToSpend;
            if (points > 0 && GameSession.Instance.LastRaid != null)
            {
                var toast = GetComponentInChildren<QuestToast>(true);
                if (toast != null)
                {
                    toast.Show(Loc.Format("ui.hero.toast_points", points), Open);
                }
            }
        }

        /// <summary>Такой же, как у кнопок слева (<see cref="LeftBadges"/>): копия, сцену пересоздавать не нужно.</summary>
        private void BuildBadge()
        {
            Transform sample = transform.Find("QuestsButton/Badge");
            if (sample == null || button == null)
            {
                return;
            }
            badge = (RectTransform)Instantiate(sample.gameObject, button.transform, false).transform;
            badge.name = "Badge";
            badge.Find("Circle").GetComponent<Image>().color = BadgeColor;
            badgeText = badge.GetComponentInChildren<Text>(true);
            badgeText.color = Color.white;
        }

        private void Update()
        {
            if (badge != null && badge.gameObject.activeSelf)
            {
                badge.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f)));
            }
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
            int points = progress.PointsToSpend;
            if (badge != null)
            {
                badge.gameObject.SetActive(points > 0);
                badgeText.text = points.ToString();
            }
            if (label != null)
            {
                label.text = points > 0 && badge == null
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
