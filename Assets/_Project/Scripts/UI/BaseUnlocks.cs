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
    /// Телефон: левый столбец лежал бы под экранным стиком, поэтому кнопки собираются блоком над «В рейд», у края,
    /// противоположного стику (левша или стик передвинут — блок и «В рейд» переезжают на другую сторону).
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

        // Блок для телефона: ширина и отступ — как у «В рейд», высоты — как у столбца
        private const float BlockEdge = 40f, BlockWidth = 420f, BlockBottom = 272f, BuildHeight = 72f, RowHeight = 54f;
        private const float RowGap = 6f, CellGap = 34f; // между кнопками помещается бейдж
        private TouchControlsVisibility touch;
        private RectTransform buildButton, raidButton, interactButton, exitButton;

        // Плашки слева сверху: красная «Орда у ворот» и строка цели. Столбец уступает им место
        private const float PanelGap = 14f, BuildLowest = 60f;
        private RectTransform attackWarning, goalLine;
        private float buildY;
        private Canvas canvas;
        private readonly List<RectTransform> shown = new List<RectTransform>();
        private readonly Vector3[] corners = new Vector3[4];

        private GameSession Session => GameSession.Instance;

        private void Awake()
        {
            banner = transform.Find("BackpackBanner") as RectTransform;
            canvas = GetComponentInParent<Canvas>();
            touch = FindAnyObjectByType<TouchControlsVisibility>();
            buildButton = transform.Find("BuildMenuButton") as RectTransform;
            buildY = buildButton != null ? buildButton.anchoredPosition.y : 0f;
            attackWarning = transform.Find("AttackWarning") as RectTransform;
            goalLine = transform.Find("GoalLine") as RectTransform;
            raidButton = transform.Find("RaidButton") as RectTransform;
            interactButton = transform.Find("InteractButton") as RectTransform;
            exitButton = transform.Find("ExitRoomButton") as RectTransform;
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
            RectTransform stick = touch != null && touch.isActiveAndEnabled ? touch.Stick : null;
            if (stick != null)
            {
                PlaceAwayFrom(stick);
            }
            else
            {
                float down = RoomForPanels();
                Stack(leftColumn, leftFirstY - down, leftStep);
                if (buildButton != null && !Mathf.Approximately(buildButton.anchoredPosition.y, buildY - down))
                {
                    buildButton.anchoredPosition = new Vector2(buildButton.anchoredPosition.x, buildY - down);
                }
            }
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
            AnnounceLocations();
            first = false;
            wasSurvivors = people;
            wasTrader = trade;
            wasHero = hero;
        }

        private const string SeenPrefix = "location_seen:";

        /// <summary>Место после финала открылось: сказать один раз. В старых играх финал уже позади, итога рейда о нём не будет.</summary>
        private void AnnounceLocations()
        {
            if (toast == null || Session.Locations == null)
            {
                return;
            }
            foreach (Core.LocationData location in Session.Locations.Locations)
            {
                if (location != null && location.hiddenUntilOpen && Session.GetStat(SeenPrefix + location.id) == 0 && Session.CanStartRaid(location))
                {
                    MarkSeen(location);
                    toast.Show(Loc.Format("ui.base.location_opened", Loc.Get(location.nameKey)), () =>
                    {
                        Session.SelectLocation(location);
                        var loadout = FindAnyObjectByType<LoadoutWindow>();
                        if (loadout != null)
                        {
                            loadout.Open();
                        }
                    });
                }
            }
        }

        /// <summary>О новой локации игрок уже знает (сказал итог рейда или плашка).</summary>
        public static void MarkSeen(Core.LocationData location)
        {
            if (location != null && location.hiddenUntilOpen && GameSession.Instance.GetStat(SeenPrefix + location.id) == 0)
            {
                GameSession.Instance.AddStat(SeenPrefix + location.id);
            }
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

        // ---------- Телефон: кнопки не под стиком ----------

        private void PlaceAwayFrom(RectTransform stick)
        {
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            stick.GetWorldCorners(corners); // оба холста — поверх экрана: мировые координаты = пиксели
            float stickLeft = corners[0].x / scale;
            float stickRight = corners[2].x / scale;
            float width = ((RectTransform)transform).rect.width;
            bool right = stickLeft + stickRight < width; // стик слева — блок справа
            Vector4 inset = canvas != null ? UiSafeArea.Inset(canvas) : Vector4.zero;
            float edge = BlockEdge + (right ? inset.y : inset.x);

            Place(raidButton, right, edge, 100f, 0f, 0f);
            Place(interactButton, right, edge, 222f, 0f, 0f);
            Place(buildButton, right, edge, BlockBottom + BuildHeight * 0.5f, BlockWidth, BuildHeight);

            shown.Clear();
            foreach (RectTransform button in leftColumn)
            {
                if (button != null && button.gameObject.activeSelf)
                {
                    shown.Add(button);
                }
            }
            float cell = (BlockWidth - CellGap) * 0.5f;
            for (int i = 0; i < shown.Count; i++)
            {
                float y = BlockBottom + BuildHeight + RowGap + i / 2 * (RowHeight + RowGap) + RowHeight * 0.5f;
                bool wide = i % 2 == 0 && i == shown.Count - 1; // без пары — на всю ширину
                bool outer = i % 2 == (right ? 1 : 0); // у самого края экрана
                Place(shown[i], right, wide || outer ? edge : edge + cell + CellGap, y, wide ? BlockWidth : cell, RowHeight);
            }

            // «Выйти на улицу» — по центру, а если туда достаёт крупный стик — между ним и блоком
            if (exitButton != null)
            {
                float half = exitButton.rect.width * 0.5f + 12f;
                float x = width * 0.5f;
                if (right && stickRight > x - half)
                {
                    x = Mathf.Min(stickRight + half, width - edge - BlockWidth - half);
                }
                else if (!right && stickLeft < x + half)
                {
                    x = Mathf.Max(stickLeft - half, edge + BlockWidth + half);
                }
                exitButton.anchoredPosition = new Vector2(x - width * 0.5f, exitButton.anchoredPosition.y);
            }
        }

        /// <summary>Кнопка у правого или левого нижнего угла: edge — отступ её края, y — центр; размер 0 — не менять.</summary>
        private static void Place(RectTransform button, bool right, float edge, float y, float width, float height)
        {
            if (button == null)
            {
                return;
            }
            if (width > 0f)
            {
                button.sizeDelta = new Vector2(width, height);
            }
            button.anchorMin = button.anchorMax = new Vector2(right ? 1f : 0f, 0f);
            float x = edge + button.sizeDelta.x * 0.5f;
            button.anchoredPosition = new Vector2(right ? -x : x, y);
        }

        /// <summary>На сколько опустить левый столбец с «Постройками», чтобы плашка орды и строка цели не легли на кнопки.</summary>
        private float RoomForPanels()
        {
            int rows = 0;
            foreach (RectTransform button in leftColumn)
            {
                if (button != null && button.gameObject.activeSelf)
                {
                    rows++;
                }
            }
            float top = rows > 0 ? leftFirstY + (rows - 1) * leftStep + RowHeight * 0.5f : buildY + BuildHeight * 0.5f;
            float free = ((RectTransform)transform).rect.height - Mathf.Max(BottomOf(attackWarning), BottomOf(goalLine)) - PanelGap;
            return Mathf.Clamp(top - free, 0f, Mathf.Max(0f, buildY - BuildHeight * 0.5f - BuildLowest));
        }

        /// <summary>Нижний край плашки, закреплённой сверху: сколько от верха экрана. Скрытая — 0.</summary>
        private static float BottomOf(RectTransform panel) =>
            panel != null && panel.gameObject.activeSelf ? panel.rect.height - panel.anchoredPosition.y : 0f;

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
