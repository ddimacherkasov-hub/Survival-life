using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Постепенное открытие систем на базе (разбор проекта 18.12): в первый час новичок видел все кнопки сразу —
    /// «Выжившие» без людей, торговца, героя без опыта. Теперь кнопка появляется вместе со своей системой:
    /// «Выжившие» — когда пришёл первый человек, «Торговец» — когда он начал ездить (после «Первой ночи»),
    /// «Герой» — после первого рейда. При открытии — плашка «Открыто: …» (только в игре, не при загрузке).
    /// Остальные кнопки столбцов (рейдеры, дед) прячут свои окна сами; здесь столбцы только сдвигаются без дыр.
    /// </summary>
    public class BaseUnlocks : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private QuestToast toast;
        [SerializeField] private GameObject survivorsButton;
        [SerializeField] private GameObject traderButton;
        [SerializeField] private GameObject heroButton;
        [Tooltip("Левый столбец снизу вверх (над «Постройками»): склад, выжившие, задания, торговец")]
        [SerializeField] private List<RectTransform> leftColumn = new List<RectTransform>();
        [SerializeField] private float leftFirstY;
        [SerializeField] private float leftStep;
        [Tooltip("Правый столбец сверху вниз: герой, рейдеры, дед")]
        [SerializeField] private List<RectTransform> rightColumn = new List<RectTransform>();
        [SerializeField] private float rightFirstY;
        [SerializeField] private float rightStep;

        private SurvivorController survivors;
        private TraderController trader;
        private float nextRefresh;
        private bool first = true;
        private bool wasSurvivors;
        private bool wasTrader;
        private bool wasHero;
        private RectTransform banner;

        private GameSession Session => GameSession.Instance;

        private void Awake()
        {
            banner = transform.Find("BackpackBanner") as RectTransform;
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (camp != null)
            {
                survivors = camp.GetComponent<SurvivorController>();
                trader = camp.GetComponent<TraderController>();
            }
        }

        // После Update других окон: рейдеры и дед включают свои кнопки сами — столбец сдвигаем уже по факту
        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
            Stack(leftColumn, leftFirstY, leftStep);
            int rows = Stack(rightColumn, rightFirstY, rightStep);
            // Плашка «Рюкзак» — под столбцом: кнопки рейдеров и деда ложились на неё
            if (banner != null)
            {
                float y = rightFirstY + Mathf.Max(1, rows) * rightStep + 10f;
                if (!Mathf.Approximately(banner.anchoredPosition.y, y))
                {
                    banner.anchoredPosition = new Vector2(banner.anchoredPosition.x, y);
                }
            }
        }

        public void Refresh()
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            if (Session == null)
            {
                return;
            }
            bool people = SurvivorsOpen;
            bool trade = trader == null || trader.IsUnlocked;
            bool hero = HeroOpen;
            Set(survivorsButton, people);
            Set(traderButton, trade);
            Set(heroButton, hero);
            if (!first)
            {
                Announce(people && !wasSurvivors, "ui.unlock.survivors");
                Announce(trade && !wasTrader, "ui.unlock.trader");
                Announce(hero && !wasHero, "ui.unlock.hero");
            }
            first = false;
            wasSurvivors = people;
            wasTrader = trade;
            wasHero = hero;
        }

        /// <summary>«Выжившие» открыты: в лагере (кроме деда), у ворот или в гостях кто-то есть или уже был.</summary>
        public bool SurvivorsOpen
        {
            get
            {
                CampState state = Session.Camp;
                return state.survivors.Exists(s => s != null && !s.IsGrandpa) || state.pendingSurvivors > 0 ||
                       state.visitors.Count > 0 || Session.GetStat(GameSession.StatRescued) > 0 ||
                       Session.GetStat(GameSession.StatRecruited) > 0;
            }
        }

        /// <summary>«Герой» открыт: был хотя бы один рейд (есть опыт и навыки).</summary>
        public bool HeroOpen => Session.GetStat(GameSession.StatRaids) > 0;

        private void Announce(bool opened, string key)
        {
            if (opened && toast != null)
            {
                toast.Show(Loc.Get(key), null);
            }
        }

        private static void Set(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        /// <summary>Видимые кнопки — подряд, без дыр от скрытых.</summary>
        private static int Stack(List<RectTransform> column, float firstY, float step)
        {
            int row = 0;
            foreach (RectTransform button in column)
            {
                if (button == null || !button.gameObject.activeSelf)
                {
                    continue;
                }
                float y = firstY + row * step;
                if (!Mathf.Approximately(button.anchoredPosition.y, y))
                {
                    button.anchoredPosition = new Vector2(button.anchoredPosition.x, y);
                }
                row++;
            }
            return row;
        }

        public void SetupInEditor(CampController controller, QuestToast questToast, GameObject survivors,
            GameObject trader, GameObject hero, List<RectTransform> left, float leftY, float leftDy,
            List<RectTransform> right, float rightY, float rightDy)
        {
            camp = controller;
            toast = questToast;
            survivorsButton = survivors;
            traderButton = trader;
            heroButton = hero;
            leftColumn = left;
            leftFirstY = leftY;
            leftStep = leftDy;
            rightColumn = right;
            rightFirstY = rightY;
            rightStep = rightDy;
        }
    }
}
