using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Меню построек: карточки всех построек (сколько есть, цена, время, почему нельзя).
    /// Нажал на карточку — меню закрывается и выбирают место (<see cref="CampController.BeginPlacement"/>): во дворе — где угодно
    /// (<see cref="YardPlacer"/>, <see cref="PlacementBar"/>), у забора и на заставе мигают подходящие места, сверху подсказка с «Отменой».
    /// Esc закрывает меню / отменяет выбор места.
    /// </summary>
    public class BuildMenu : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampController camp;

        [Header("Меню")]
        [SerializeField] private GameObject menuRoot;
        [Tooltip("Показывать постройки, до которых не дальше стольких уровней Дома (разбор 18.12: 18 карточек сразу — " +
                 "много для новичка; дальние появляются по мере роста)")]
        [SerializeField, Min(0)] private int homeLookahead = 1;
        [SerializeField] private Text menuTitle;
        [SerializeField] private Button openButton;
        [SerializeField] private Text openButtonLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeButtonLabel;
        [Tooltip("Неактивная карточка-образец (кнопка с текстом)")]
        [SerializeField] private Button cardTemplate;

        [Header("Подсказка при выборе участка")]
        [SerializeField] private GameObject hintRoot;
        [SerializeField] private Text hintText;
        [SerializeField] private Button hintCancelButton;
        [SerializeField] private Text hintCancelLabel;

        private readonly List<(Button button, Text label)> cards = new List<(Button, Text)>();
        private GameSession session;
        private readonly Dictionary<string, RectTransform> cardOf = new Dictionary<string, RectTransform>();

        /// <summary>Кнопка «ПОСТРОЙКИ» и карточки меню — для стрелки обучения.</summary>
        public RectTransform OpenButtonRect => openButton != null ? (RectTransform)openButton.transform : null;
        public RectTransform CardRect(string buildingId) => IsOpen && cardOf.TryGetValue(buildingId, out RectTransform card) ? card : null;
        public PlacementBar Bar { get; private set; }

        public bool IsOpen => menuRoot != null && menuRoot.activeSelf;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (cardTemplate != null)
            {
                cardTemplate.gameObject.SetActive(false);
            }
            if (camp != null)
            {
                Bar = gameObject.AddComponent<PlacementBar>();
                Bar.Setup(camp);
            }
        }

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.PlacementChanged += OnPlacementChanged;
                camp.LotChanged += OnLotChanged;
                camp.SelectionChanged += OnSelectionChanged;
            }
            session = GameSession.Instance;
            session.StashChanged += RefreshIfOpen;
            session.CarriedChanged += RefreshIfOpen;
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.PlacementChanged -= OnPlacementChanged;
                camp.LotChanged -= OnLotChanged;
                camp.SelectionChanged -= OnSelectionChanged;
            }
            if (session != null)
            {
                session.StashChanged -= RefreshIfOpen;
                session.CarriedChanged -= RefreshIfOpen;
            }
        }

        private void Start()
        {
            if (openButton != null)
            {
                openButton.onClick.AddListener(Toggle);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (hintCancelButton != null)
            {
                hintCancelButton.onClick.AddListener(() => camp.CancelPlacement());
            }

            SetText(openButtonLabel, Loc.Get("ui.build.menu_button"));
            SetText(menuTitle, Loc.Get("ui.build.title"));
            SetText(closeButtonLabel, Loc.Get("ui.common.close"));
            SetText(hintCancelLabel, Loc.Get("ui.build.cancel"));

            Close();
            OnPlacementChanged(camp != null ? camp.Placing : null);
        }

        bool IEscapeWindow.IsOpen => IsOpen || (camp != null && camp.Placing != null);

        /// <summary>Esc: сначала отменить выбор участка под постройку, потом закрыть меню.</summary>
        void IEscapeWindow.Escape()
        {
            if (camp != null && camp.Placing != null)
            {
                camp.CancelPlacement();
            }
            else
            {
                Close();
            }
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (camp == null || menuRoot == null)
            {
                return;
            }
            camp.CancelPlacement();
            camp.ClearSelection();
            menuRoot.SetActive(true);
            menuRoot.transform.SetAsLastSibling(); // поверх кнопок экрана (Торговец, Задания…)
            Refresh();
        }

        public void Close()
        {
            if (menuRoot != null)
            {
                menuRoot.SetActive(false);
            }
        }

        private void OnSelectionChanged(BuildingLot lot)
        {
            // Тапнули по участку — меню мешает, закрываем
            if (lot != null)
            {
                Close();
            }
        }

        private void OnLotChanged(BuildingLot lot) => RefreshIfOpen();

        private void RefreshIfOpen()
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (camp == null || camp.Buildings == null)
            {
                return;
            }
            int index = 0;
            int later = 0;
            cardOf.Clear();
            foreach (BuildingData data in camp.Buildings.Buildings)
            {
                if (data == null || data.retired || data.MaxLevel == 0)
                {
                    continue;
                }
                if (data.id == CampController.FenceId)
                {
                    FenceCard(data, index++);
                    continue;
                }
                BuildCheckResult check = camp.CanBuildAnywhere(data);
                if (!InSight(data, check))
                {
                    later++;
                    continue;
                }
                BuildingLevel first = data.GetLevel(1);
                // Дом и склад не строятся — стоят с начала игры
                string costLine = data.builtAtStart
                    ? Loc.Get("ui.build.built_at_start")
                    : Loc.Format("ui.build.cost_line", UiFormat.Cost(first.cost, session),
                        UiFormat.Time(camp.BuildSeconds(first)));
                string label = Loc.Format("ui.build.card",
                    Loc.Get(data.nameKey),
                    data.IsUnlimited ? camp.CountBuildings(data).ToString()
                        : Loc.Format("ui.build.count", camp.CountBuildings(data), camp.MaxCountOf(data)),
                    costLine,
                    StatusText(data, check),
                    UiFormat.Purpose(data));

                BuildingData captured = data;
                SetCard(index++, label, check.Ok, () =>
                {
                    Close();
                    camp.BeginPlacement(captured);
                });
                cardOf[data.id] = (RectTransform)cards[index - 1].button.transform;
                GuideMark.On(cardOf[data.id], data, new Vector2(-6f, -6f), label: cards[index - 1].label);
            }
            for (int i = index; i < cards.Count; i++)
            {
                cards[i].button.gameObject.SetActive(false);
            }
            // Заголовок: сколько строителей занято (лимит строек — по уровню Дома) и сколько построек откроется позже
            string extra = Loc.Format("ui.camp.builders", camp.ActiveConstructions, camp.BuildSlots);
            if (later > 0)
            {
                extra += " · " + Loc.Format("ui.build.more_later", later);
            }
            SetText(menuTitle, Loc.Get("ui.build.title") + "  <size=24>" + extra + "</size>");
        }

        /// <summary>Забор уже стоит: карточка ведёт в его окно — улучшить или починить.</summary>
        private void FenceCard(BuildingData data, int index)
        {
            BuildingLevel next = data.GetLevel(camp.FenceLevel + 1);
            string label = Loc.Format("ui.build.card",
                Loc.Get(data.nameKey),
                Loc.Format("ui.fence.level", camp.FenceLevel, data.MaxLevel),
                next != null
                    ? Loc.Format("ui.build.cost_line", UiFormat.Cost(next.cost, session), UiFormat.Time(camp.BuildSeconds(next)))
                    : Loc.Get("ui.camp.max_level"),
                camp.BrokenSections > 0 ? UiFormat.Warning(Loc.Format("ui.fence.holes", camp.BrokenSections)) : Loc.Get("ui.fence.look"),
                UiFormat.Purpose(data));
            SetCard(index, label, camp.FenceLot != null, () =>
            {
                Close();
                camp.SelectAndFocus(camp.FenceLot);
            });
            GuideMark.On((RectTransform)cards[index].button.transform, data, new Vector2(-6f, -6f), label: cards[index].label);
        }

        /// <summary>
        /// Постройка видна в меню: уже стоит, или до неё не дальше homeLookahead уровней Дома и одного шага по
        /// требованиям (нужная ей постройка строится уже сейчас: её требования и Дом выполнены).
        /// Застава (после финала деда) — только после финала.
        /// </summary>
        private bool InSight(BuildingData data, BuildCheckResult check)
        {
            if (camp.CountBuildings(data) > 0)
            {
                return true;
            }
            if (check.Code == BuildCheck.FinaleLocked)
            {
                return false;
            }
            var state = GameSession.Instance.Camp;
            foreach (BuildingRequirement req in data.requirements)
            {
                if (req?.building != null && state.MaxBuiltLevel(req.building.id) < req.level && !ReadyNow(req.building))
                {
                    return false; // нужна постройка, которую и саму пока не построить
                }
            }
            int need = data.GetLevel(1)?.requiredHomeLevel ?? 0;
            if (check.Code == BuildCheck.LotLocked)
            {
                need = Mathf.Max(need, camp.LockedLotHomeLevel(data));
            }
            return need <= camp.HomeLevel + homeLookahead;
        }

        /// <summary>Постройку можно ставить уже сейчас по требованиям и уровню Дома (ресурсы не в счёт).</summary>
        private bool ReadyNow(BuildingData data)
        {
            var state = GameSession.Instance.Camp;
            foreach (BuildingRequirement req in data.requirements)
            {
                if (req?.building != null && state.MaxBuiltLevel(req.building.id) < req.level)
                {
                    return false;
                }
            }
            return (data.GetLevel(1)?.requiredHomeLevel ?? 0) <= camp.HomeLevel;
        }

        private string StatusText(BuildingData data, BuildCheckResult check)
        {
            string lotName = Loc.Get(UiFormat.LotNameKey(data.lotSize));
            bool yard = YardPlan.IsYard(data.lotSize);
            switch (check.Code)
            {
                case BuildCheck.MaxCount:
                    return UiFormat.Warning(UiFormat.MaxCount(data, camp));
                case BuildCheck.Requirement:
                    return UiFormat.Warning(Loc.Format("ui.camp.reason_requires",
                        Loc.Get(check.MissingRequirement.building.nameKey), check.MissingRequirement.level));
                case BuildCheck.NoFreeLot:
                    return UiFormat.Warning(yard ? Loc.Get("ui.build.reason_yard_full") : Loc.Format("ui.build.reason_no_lot", lotName));
                case BuildCheck.LotLocked:
                    if (yard)
                    {
                        return UiFormat.Warning(Loc.Format("ui.build.reason_yard_limit", camp.YardLimit, camp.LockedLotHomeLevel(data)));
                    }
                    return UiFormat.Warning(Loc.Format("ui.build.reason_locked", lotName, camp.LockedLotHomeLevel(data)));
                case BuildCheck.FinaleLocked:
                    return UiFormat.Warning(Loc.Get("ui.camp.lot_locked_finale"));
                case BuildCheck.BuildersBusy:
                    return UiFormat.Warning(Loc.Format("ui.camp.reason_builders", camp.ActiveConstructions, camp.BuildSlots));
                case BuildCheck.NotEnoughResources:
                {
                    // Чего именно не хватает и где искать (плейтест 17.12)
                    ExpeditionController expeditions = camp.GetComponent<ExpeditionController>();
                    string missing = data.levels.Count > 0
                        ? UiFormat.Missing(data.levels[0].cost, session, expeditions != null ? expeditions.Settings : null)
                        : string.Empty;
                    return UiFormat.Warning(string.IsNullOrEmpty(missing) ? Loc.Get("ui.build.reason_resources") : missing);
                }
                default:
                    if (yard)
                    {
                        return camp.YardLimit == int.MaxValue ? Loc.Get("ui.build.status_yard")
                            : Loc.Format("ui.build.status_yard_limit", camp.YardCount, camp.YardLimit);
                    }
                    return Loc.Format("ui.build.status_ok", lotName, camp.CountFreeLots(data));
            }
        }

        private void SetCard(int index, string label, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            if (cardTemplate == null)
            {
                return;
            }
            while (cards.Count <= index)
            {
                Button created = Instantiate(cardTemplate, cardTemplate.transform.parent);
                created.name = "Card_" + cards.Count;
                cards.Add((created, created.GetComponentInChildren<Text>(true)));
            }
            (Button button, Text text) = cards[index];
            if (text != null && !text.resizeTextForBestFit)
            {
                // Длинное «Не хватает…» — ужать шрифт, а не обрезать
                text.resizeTextMaxSize = UiText.BaseSize(text);
                text.resizeTextMinSize = Mathf.Min(14, text.resizeTextMaxSize);
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
            }
            button.gameObject.SetActive(true);
            button.interactable = interactable;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(onClick);
            SetText(text, label);
        }

        private void OnPlacementChanged(BuildingData data)
        {
            if (camp != null && camp.IsYardPlacing)
            {
                data = null; // во дворе подсказывает PlacementBar
            }
            if (hintRoot != null)
            {
                hintRoot.SetActive(data != null);
                if (data != null)
                {
                    // На планшете кнопка паузы стоит ниже — подсказка под ней, иначе закрыта «Отмена»
                    var hintRect = (RectTransform)hintRoot.transform;
                    hintRect.anchoredPosition = new Vector2(hintRect.anchoredPosition.x, PauseMenu.LowOnBase ? -204f : -120f);
                }
            }
            if (data != null)
            {
                SetText(hintText, Loc.Format(camp.Moving != null ? "ui.move.choose_lot" : "ui.build.choose_lot", Loc.Get(data.nameKey)));
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject root, Text title, Button open, Text openLabel,
            Button close, Text closeLabel, Button template, GameObject hint, Text hintLabel, Button hintCancel,
            Text hintCancelText)
        {
            camp = controller;
            menuRoot = root;
            menuTitle = title;
            openButton = open;
            openButtonLabel = openLabel;
            closeButton = close;
            closeButtonLabel = closeLabel;
            cardTemplate = template;
            hintRoot = hint;
            hintText = hintLabel;
            hintCancelButton = hintCancel;
            hintCancelLabel = hintCancelText;
        }
#endif
    }
}
