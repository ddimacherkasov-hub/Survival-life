using System.Collections.Generic;
using System.Linq;
using System.Text;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран сборов в рейд: куда идти (локация: ‹ ›, закрытые — с подсказкой, кого сначала победить; пройденные — «Босс побеждён»),
    /// что при герое и что взять со склада (оружие, экипировка, патроны, броски, медицина), кнопки −/+,
    /// «Пополнить» и «Сложить добычу», сколько ячеек занято, что герой наденет (по вещи на слот — не занимает ячеек).
    /// «В РЕЙД» — старт; если в рюкзаке добыча — сначала переспрашивает (она займёт место и пропадёт, если герой погибнет).
    /// </summary>
    public class LoadoutWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text slotsText;
        [Header("Локация")]
        [SerializeField] private Text locationText;
        [SerializeField] private Button locationPrev;
        [SerializeField] private Button locationNext;
        [Tooltip("Неактивный образец строки: дети Name (Text), Minus (Button), Count (Text), Plus (Button)")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Text emptyText;
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("Шаг кнопок −/+ для патронов (остальное — по 1)")]
        [SerializeField] private int ammoStep = 10;
        [SerializeField] private float confirmSeconds = 4f;

        private const string PassedColor = "#8bd97a";

        private class Row
        {
            public GameObject Root;
            public Text Name;
            public Text Count;
            public Button Minus;
            public Button Plus;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<ItemData> shownItems = new List<ItemData>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private ItemDatabase database;
        private InputAction cancelAction;
        private float confirmUntil;
        private int startFontSize;
        private Button refillButton;
        private Button unloadButton;
        private GameObject conditionRow;
        private Button dayButton;
        private Button nightButton;
        private Text conditionText;
        private GameObject dangerRow;
        private readonly List<Button> dangerButtons = new List<Button>(); // I, II, III
        private Text dangerText;
        private ScrollRect scroll;
        private LayoutElement scrollHeight;
        private GridLayoutGroup grid;
        private SurvivalLife.Camp.RadioEventController radioEvents;
        private SurvivalLife.Quests.QuestController quests;
        private Color startColor;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            cancelAction = new InputAction("CloseLoadout", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
            session.LocationsChanged += Refresh;
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
                session.LocationsChanged -= Refresh;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            database = session.Items;
            if (startButton != null)
            {
                startButton.onClick.AddListener(OnStartClicked);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (locationPrev != null)
            {
                locationPrev.onClick.AddListener(() => StepLocation(-1));
            }
            if (locationNext != null)
            {
                locationNext.onClick.AddListener(() => StepLocation(1));
            }
            if (startLabel != null)
            {
                startFontSize = UiText.BaseSize(startLabel);
            }
            if (startButton != null)
            {
                startColor = startButton.image.color;
            }
            SetText(titleText, Loc.Get("ui.loadout.title"));
            SetText(closeLabel, Loc.Get("ui.loadout.cancel"));
            SetText(emptyText, Loc.Get("ui.loadout.empty"));
            MakeScrollable();
            BuildPackRow();
            BuildConditionRow();
            BuildDangerRow();
            ResetConfirm();
            Close();
        }

        /// <summary>«Пополнить» и «Сложить добычу» — строкой над «В РЕЙД». Ставятся кодом: сцену пересоздавать не нужно.</summary>
        private void BuildPackRow()
        {
            if (startButton == null)
            {
                return;
            }
            Transform footer = startButton.transform.parent;
            var row = new GameObject("PackRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(footer.parent, false);
            row.transform.SetSiblingIndex(footer.GetSiblingIndex());
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childForceExpandHeight = true;
            var height = row.GetComponent<LayoutElement>();
            height.minHeight = 72f;
            height.preferredHeight = 72f;
            refillButton = MenuUi.Button(row.transform, "Refill", Loc.Get("ui.pack.refill"), Vector2.zero,
                new Vector2(480f, 72f), () => session.Refill(), new Color(0.24f, 0.44f, 0.22f), 32);
            unloadButton = MenuUi.Button(row.transform, "Unload", Loc.Get("ui.pack.unload"), Vector2.zero,
                new Vector2(480f, 72f), () => session.UnloadLoot(), MenuUi.AccentColor, 32);
            foreach (Button button in new[] { refillButton, unloadButton })
            {
                button.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        /// <summary>Строка под локацией: «День / Ночь» — выбор игрока, рядом погода и что всё это меняет.</summary>
        private void BuildConditionRow()
        {
            if (locationText == null)
            {
                return;
            }
            const float buttonWidth = 132f;
            conditionRow = AddRow("ConditionRow", 1);
            dayButton = MenuUi.Button(conditionRow.transform, "Day", Loc.Get("ui.condition.day"), Vector2.zero,
                new Vector2(buttonWidth, 72f), () => ChooseNight(false), null, 30);
            nightButton = MenuUi.Button(conditionRow.transform, "Night", Loc.Get("ui.condition.night"), Vector2.zero,
                new Vector2(buttonWidth, 72f), () => ChooseNight(true), null, 30);
            Pin(dayButton, buttonWidth * 0.5f);
            Pin(nightButton, buttonWidth * 1.5f + 8f);

            conditionText = AddRowText(conditionRow, "Condition");
        }

        /// <summary>Ещё строка: уровень опасности I, II, III. Закрытые — серые с замком, рядом написано, что меняется и как открыть.</summary>
        private void BuildDangerRow()
        {
            if (locationText == null)
            {
                return;
            }
            const float buttonWidth = 85f, step = buttonWidth + 8.5f;
            dangerRow = AddRow("DangerRow", 2);
            for (int i = 1; i <= session.DangerSettings.Max; i++)
            {
                int level = i;
                Button button = MenuUi.Button(dangerRow.transform, "Danger" + level, RaidDangerText.Number(level), Vector2.zero,
                    new Vector2(buttonWidth, 72f), () => ChooseDanger(level), null, 32);
                Pin(button, buttonWidth * 0.5f + step * (level - 1));
                ColorBlock colors = button.colors;
                colors.disabledColor = Color.white; // серым кнопку красим сами
                button.colors = colors;

                var go = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(button.transform, false);
                MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(26f, 26f));
                var icon = go.GetComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("UI/TouchIcons/lock");
                icon.color = new Color(0.66f, 0.63f, 0.57f);
                icon.raycastTarget = false;
                dangerButtons.Add(button);
            }
            dangerText = AddRowText(dangerRow, "Danger");
        }

        /// <summary>Строка под названием локации: слева кнопки, справа пояснение (<see cref="AddRowText"/>).</summary>
        private GameObject AddRow(string rowName, int below)
        {
            const float height = 84f;
            Transform location = locationText.transform.parent;
            var row = new GameObject(rowName, typeof(RectTransform), typeof(LayoutElement));
            row.transform.SetParent(location.parent, false);
            row.transform.SetSiblingIndex(location.GetSiblingIndex() + below);
            var size = row.GetComponent<LayoutElement>();
            size.minHeight = height;
            size.preferredHeight = height;
            return row;
        }

        private static Text AddRowText(GameObject row, string textName)
        {
            const float left = 292f; // правее кнопок
            Text text = MenuUi.Label(row.transform, textName, string.Empty, 24, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            RectTransform box = text.rectTransform;
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = new Vector2(left, 0f);
            box.offsetMax = Vector2.zero;
            text.lineSpacing = 0.9f;
            return text;
        }

        private void ChooseDanger(int level)
        {
            session.ChooseDanger(session.SelectedLocation, level);
            Refresh();
        }

        private void RefreshDanger(LocationData location, bool canGo)
        {
            if (dangerRow == null)
            {
                return;
            }
            dangerRow.SetActive(canGo && session.HasDanger(location));
            if (!dangerRow.activeSelf)
            {
                return;
            }
            int open = session.OpenDanger(location), chosen = session.ChosenDanger(location);
            for (int i = 0; i < dangerButtons.Count; i++)
            {
                Button button = dangerButtons[i];
                bool locked = i + 1 > open;
                button.interactable = !locked;
                button.image.color = locked ? new Color(0.17f, 0.165f, 0.155f, 1f) : i + 1 == chosen ? MenuUi.AccentColor : MenuUi.ButtonColor;
                Text number = button.GetComponentInChildren<Text>();
                number.color = locked ? new Color(0.60f, 0.58f, 0.53f) : MenuUi.TextColor;
                number.rectTransform.anchoredPosition = new Vector2(0f, locked ? 13f : 0f);
                button.transform.Find("Lock").gameObject.SetActive(locked);
            }
            builder.Clear();
            builder.Append("<b>").Append(RaidDangerText.Title(chosen)).Append("</b>");
            if (open < session.DangerSettings.Max)
            {
                builder.Append("  <size=20>").Append(open == 1
                    ? Loc.Format("ui.danger.next_first", RaidDangerText.Number(2))
                    : Loc.Format("ui.danger.next", RaidDangerText.Number(open + 1), RaidDangerText.Number(open))).Append("</size>");
            }
            dangerRow.GetComponent<LayoutElement>().minHeight = dangerRow.GetComponent<LayoutElement>().preferredHeight = chosen > 1 ? 112f : 84f;
            builder.Append('\n').Append(RaidDangerText.Rules(chosen, session.DangerSettings.RulesFor(chosen)));
            SetText(dangerText, builder.ToString());
        }

        private static void Pin(Button button, float x)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        private void ChooseNight(bool night)
        {
            session.RaidAtNight = night;
            Refresh();
        }

        private void RefreshCondition(LocationData location, bool canGo)
        {
            if (conditionRow == null)
            {
                return;
            }
            conditionRow.SetActive(canGo && session.HasConditions(location));
            if (!conditionRow.activeSelf)
            {
                return;
            }
            bool night = session.RaidAtNight;
            dayButton.image.color = night ? MenuUi.ButtonColor : MenuUi.AccentColor;
            nightButton.image.color = night ? MenuUi.AccentColor : MenuUi.ButtonColor;
            var condition = new RaidCondition(night, session.RaidForecast(location));
            string rules = RaidConditionText.Rules(condition);
            SetText(conditionText, "<b>" + Loc.Format("ui.condition.weather", RaidConditionText.Weather(condition.Weather)) + "</b>" +
                (rules.Length > 0 ? "\n" + rules : string.Empty));
        }

        private void Update()
        {
            if (confirmUntil > 0f && Time.unscaledTime > confirmUntil)
            {
                ResetConfirm();
            }
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
            }
            ResetConfirm();
            Refresh();
        }

        /// <summary>Кнопка «+» у предмета (обучение подсвечивает её); null — окно закрыто или такой строки нет.</summary>
        public RectTransform PlusButton(ItemData item)
        {
            int index = IsOpen ? shownItems.IndexOf(item) : -1;
            return index >= 0 && index < rows.Count ? (RectTransform)rows[index].Plus.transform : null;
        }

        public void Close()
        {
            if (root != null)
            {
                if (IsOpen && session.Items != null)
                {
                    session.Save(); // переложенное между рюкзаком и складом
                }
                root.SetActive(false);
            }
        }

        private void OnStartClicked()
        {
            if (HordeAtGate)
            {
                RefreshLocation(); // окно было открыто, когда орда подошла
                return;
            }
            if (session.CanUnloadLoot && confirmUntil <= 0f)
            {
                confirmUntil = Time.unscaledTime + confirmSeconds;
                SetText(startLabel, Loc.Get("ui.base.raid_confirm"));
                if (startLabel != null)
                {
                    startLabel.fontSize = Mathf.RoundToInt(startFontSize * 0.6f);
                }
                return;
            }
            session.StartRaid();
        }

        /// <summary>Листать локации (по кругу), в том числе закрытые — чтобы было видно, что впереди.
        /// Лагерь рейдеров не показывается, пока его не выследили.</summary>
        private void StepLocation(int step)
        {
            LocationDatabase locations = session.Locations;
            if (locations == null || locations.Locations.Count == 0)
            {
                return;
            }
            int count = locations.Locations.Count;
            int index = Mathf.Max(0, locations.IndexOf(session.SelectedLocation));
            for (int tries = 0; tries < count; tries++)
            {
                index = ((index + step) % count + count) % count;
                if (!session.IsLocationHidden(locations.Locations[index]))
                {
                    break;
                }
            }
            session.SelectLocation(locations.Locations[index]);
        }

        private Camp.NightAttackController night;

        /// <summary>Орда у ворот: в рейд уже не уйти, сначала отбиться.</summary>
        private bool HordeAtGate
        {
            get
            {
                night ??= FindAnyObjectByType<Camp.NightAttackController>();
                return night != null && night.HoldsHero;
            }
        }

        private void RefreshLocation()
        {
            LocationData location = session.SelectedLocation;
            bool canGo = (location == null || session.CanStartRaid(location)) && !HordeAtGate;
            if (startButton != null)
            {
                startButton.interactable = canGo;
                // Закрытая локация — кнопка серая (стандартное затемнение на красном почти не видно)
                startButton.image.color = canGo ? startColor : new Color(0.32f, 0.32f, 0.32f, startColor.a);
            }
            RefreshCondition(location, canGo);
            RefreshDanger(location, canGo);
            bool many = session.Locations != null && session.Locations.Locations.Count > 1;
            if (locationPrev != null)
            {
                locationPrev.interactable = many;
            }
            if (locationNext != null)
            {
                locationNext.interactable = many;
            }
            if (HordeAtGate)
            {
                SetText(locationText, UiFormat.Warning(Loc.Get("ui.attack.no_raid")));
                return;
            }
            if (location == null)
            {
                SetText(locationText, string.Empty);
                return;
            }

            builder.Clear();
            builder.Append("<b>").Append(Loc.Get(location.nameKey)).Append("</b>");
            if (location.HasBoss)
            {
                builder.Append("  <size=22>").Append(session.IsLocationPassed(location)
                    ? "<color=" + PassedColor + ">" + Loc.Get("ui.location.boss_defeated") + "</color>"
                    : Loc.Format("ui.location.boss", Loc.Get(location.bossNameKey))).Append("</size>");
            }
            builder.Append("\n<size=22>");
            if (!session.IsLocationUnlocked(location))
            {
                builder.Append(UiFormat.Warning(LockedText(location)));
            }
            else if (session.IsLocationFinished(location))
            {
                builder.Append(UiFormat.Warning(Loc.Get("ui.location.finished")));
            }
            else if (!location.HasScene)
            {
                builder.Append(UiFormat.Warning(Loc.Get("ui.location.in_development")));
            }
            else
            {
                builder.Append(Loc.Get(location.descriptionKey));
                if (location.radioPartReward != null && !session.HasRadioPart(location.radioPartReward))
                {
                    // Босса уже победили, а деталь не выпала — видно, куда за ней вернуться
                    builder.Append(" · ").Append(Loc.Format(session.IsLocationPassed(location)
                        ? "ui.location.reward_left" : "ui.location.reward", Loc.Get(location.radioPartReward.nameKey)));
                    float chance = session.RadioPartChance(location.radioPartReward, location.id);
                    builder.Append(chance >= 1f ? Loc.Get("ui.location.reward_sure")
                        : Loc.Format("ui.location.reward_chance", Mathf.RoundToInt(chance * 100f)));
                }
                // Записаны координаты тайника (вышка, 8.3) — вернись отсюда живым
                if (radioEvents == null)
                {
                    radioEvents = FindAnyObjectByType<SurvivalLife.Camp.RadioEventController>();
                }
                if (radioEvents != null && radioEvents.CacheLocationId == location.id)
                {
                    builder.Append(" · ").Append(UiFormat.Warning(Loc.Get("ui.location.radio_cache")));
                }
                // Лагерь рейдеров (9.5): там лежит украденное с базы; главарь может зализывать раны
                if (location.id == GameSession.RaiderCampId)
                {
                    AppendRaiderCampHints();
                }
                // Заказы на рейд (8.5) на этой локации
                if (quests == null)
                {
                    quests = FindAnyObjectByType<SurvivalLife.Quests.QuestController>();
                }
                if (quests != null)
                {
                    foreach (SurvivalLife.Quests.QuestData contract in quests.ContractsAt(location.id))
                    {
                        builder.Append(" · ").Append(UiFormat.Warning(Loc.Format("ui.location.contract", quests.Title(contract))));
                    }
                }
            }
            builder.Append("</size>");
            SetText(locationText, builder.ToString());
        }

        /// <summary>Почему закрыта: сначала победи такого-то / вернись живым с фермы / собери детали радио / выследи лагерь.</summary>
        private string LockedText(LocationData location)
        {
            if (location.id == GameSession.RaiderCampId)
            {
                return Loc.Get("ui.location.locked_scout");
            }
            LocationData previous = session.PreviousLocation(location);
            string text = string.Empty;
            if (previous != null && !session.IsLocationPassed(previous))
            {
                // Имя босса в винительном падеже («победи Бугая») — отдельным ключом
                text = previous.HasBoss
                    ? Loc.Format("ui.location.locked_boss", Loc.Get(previous.bossNameKey + "_whom"))
                    : Loc.Format("ui.location.locked_visit", Loc.Get(previous.nameKey));
            }
            if (location.requiresAllRadioParts && !session.AllRadioPartsInstalled)
            {
                session.CountRadioParts(out int installed, out int total);
                text += (text.Length > 0 ? "\n" : string.Empty) + Loc.Format("ui.location.locked_radio", installed, total);
            }
            return text;
        }

        private void AppendRaiderCampHints()
        {
            var stolen = new List<string>();
            var hints = new List<string>();
            foreach (SurvivalLife.Camp.ItemCount entry in session.RaiderStolen)
            {
                ItemData item = session.Items != null ? session.Items.GetById(entry.id) : null;
                if (item != null && entry.count > 0)
                {
                    stolen.Add(Loc.Get(item.nameKey) + " " + entry.count);
                }
            }
            if (stolen.Count > 0)
            {
                const int shown = 4;
                string list = string.Join(", ", stolen.GetRange(0, Mathf.Min(shown, stolen.Count)));
                if (stolen.Count > shown)
                {
                    list += " " + Loc.Format("ui.location.stolen_more", stolen.Count - shown);
                }
                hints.Add(UiFormat.Warning(Loc.Format("ui.location.stolen", list)));
            }
            if (session.IsRaiderLeaderRecovering)
            {
                hints.Add(Loc.Get("ui.location.leader_away"));
            }
            if (hints.Count > 0)
            {
                builder.Append('\n').Append(string.Join(" · ", hints)); // своей строкой — описание не обрезается
            }
        }

        private void ResetConfirm()
        {
            confirmUntil = 0f;
            SetText(startLabel, Loc.Get("ui.base.to_raid"));
            if (startLabel != null && startFontSize > 0)
            {
                startLabel.fontSize = startFontSize;
            }
        }

        // ---------- Список ----------

        /// <summary>Вещей бывает больше, чем влезает на экран: список листается, а кнопки «В РЕЙД» и «Отмена» видны всегда.</summary>
        private void MakeScrollable()
        {
            if (rowTemplate == null || !rowTemplate.transform.parent.TryGetComponent(out grid))
            {
                return;
            }
            var list = (RectTransform)grid.transform;
            var view = new GameObject("RowsView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
            view.transform.SetParent(list.parent, false);
            view.transform.SetSiblingIndex(list.GetSiblingIndex());
            view.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            list.SetParent(view.transform, false);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = list.anchoredPosition = Vector2.zero;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.GetComponent<ScrollRect>();
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            scrollHeight = view.GetComponent<LayoutElement>();
            grid.spacing = new Vector2(4f, grid.spacing.y); // колонки шире: «броня 12%» не заезжает под «−»
        }

        /// <summary>Высота списка: сколько осталось на экране; половина следующей строки подсказывает, что есть ещё.</summary>
        private void FitScroll()
        {
            if (scroll == null)
            {
                return;
            }
            const float margin = 24f;
            const int minLines = 2;
            var window = (RectTransform)scroll.transform.parent;
            scrollHeight.minHeight = scrollHeight.preferredHeight = 0f;
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
            float width = ((RectTransform)scroll.transform).rect.width;
            if (width > 100f)
            {
                grid.cellSize = new Vector2((width - grid.spacing.x) * 0.5f, grid.cellSize.y); // лишнее обрезала бы маска
            }
            float room = ((RectTransform)window.parent).rect.height - margin - LayoutUtility.GetPreferredHeight(window);
            float step = grid.cellSize.y + grid.spacing.y;
            int lines = (shownItems.Count + 1) / 2;
            float full = Mathf.Max(0f, lines * step - grid.spacing.y);
            float fits = (Mathf.Max(minLines, Mathf.Floor(room / step + 0.5f)) - 0.5f) * step;
            scrollHeight.minHeight = scrollHeight.preferredHeight = full <= room ? full : fits;
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        }

        private void Refresh()
        {
            if (!IsOpen || session == null)
            {
                return;
            }
            RefreshLocation();
            CollectItems();

            for (int i = 0; i < shownItems.Count; i++)
            {
                FillRow(GetRow(i), shownItems[i]);
            }
            for (int i = shownItems.Count; i < rows.Count; i++)
            {
                rows[i].Root.SetActive(false);
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(shownItems.Count == 0);
            }

            if (refillButton != null)
            {
                refillButton.interactable = session.CanRefill;
                unloadButton.interactable = session.CanUnloadLoot;
            }

            GameSession.PackUse use = session.GetPackUse();
            builder.Clear();
            builder.Append(Loc.Format("ui.loadout.slots", use.Backpack, session.RaidBackpackCapacity,
                use.Throwables, PocketLimits.Load().ThrowableTotal));
            builder.Append('\n').Append(Loc.Get("ui.loadout.pockets"));
            if (session.CarryBonusSlots > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.loadout.carry_bonus", session.CarryBonusSlots));
            }
            if (LastingGifts.PackSlots > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.loadout.gift_bonus", LastingGifts.PackSlots));
            }
            builder.Append('\n').Append(Loc.Format("ui.loadout.weapons", use.Weapons, Inventory.WeaponSlotCount));
            var wornNames = new List<string>();
            float armor = 0f;
            foreach (ItemData item in use.Worn)
            {
                if (item != null)
                {
                    wornNames.Add(Loc.Get(item.nameKey));
                    armor += item.armor;
                }
            }
            if (wornNames.Count > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.loadout.wear", string.Join(", ", wornNames)))
                    .Append(" · ").Append(Loc.Format("ui.craft.armor", Mathf.RoundToInt(armor * 100f)));
            }
            if (use.Over)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.pack.over")));
            }
            else if (use.Backpack == session.RaidBackpackCapacity)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.loadout.no_room_for_loot")));
            }
            if (session.LootTotal > 0)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.loadout.loot", session.LootTotal)));
            }
            if (session.CountCarried(database != null ? database.GetById("ammo_pistol") : null) < 12)
            {
                builder.Append('\n').Append(Loc.Get("ui.loadout.emergency_ammo"));
            }
            SetText(slotsText, builder.ToString());
            FitScroll();
        }

        /// <summary>Что показываем: всё, что можно взять в рейд и что есть при герое или на складе. Оружие → экипировка → патроны → броски → медицина.</summary>
        private void CollectItems()
        {
            shownItems.Clear();
            if (database == null)
            {
                return;
            }
            var order = new[]
            {
                ItemCategory.Weapon, ItemCategory.Equipment, ItemCategory.Ammo, ItemCategory.Throwable, ItemCategory.Medical,
            };
            foreach (ItemCategory category in order)
            {
                foreach (ItemData item in database.Items)
                {
                    if (item != null && item.category == category && GameSession.IsRaidItem(item) &&
                        session.CountInStash(item) + session.CountCarried(item) > 0 && !IsWeakSpare(item))
                    {
                        shownItems.Add(item);
                    }
                }
            }
        }

        /// <summary>Броня лежит на складе, а на это место есть вещь крепче: в сборах не показываем (в окне рюкзака она видна).</summary>
        private bool IsWeakSpare(ItemData item) =>
            GameSession.IsWearable(item) && session.CountCarried(item) == 0 &&
            database.Items.Any(i => i != null && GameSession.IsWearable(i) && i.equipSlot == item.equipSlot && i.armor > item.armor && session.CountOwned(i) > 0);

        private void FillRow(Row row, ItemData item)
        {
            row.Root.SetActive(true);
            int stash = session.CountInStash(item);
            int carried = session.CountCarried(item);
            // Предел — только у кармана: что лежит в сейв-слотах, пишем отдельно
            int inSafe = PocketLimits.InPocket(item) ? session.SafeCount(item) : 0;
            ItemIcon.Beside(row.Name, item, 44f);
            WeaponCardButton.On(row.Name, item);
            SetText(row.Name, GameSession.IsWearable(item)
                ? Loc.Format("ui.loadout.row_wear", UiFormat.ItemName(item), stash, Mathf.RoundToInt(item.armor * 100f))
                : inSafe > 0 ? Loc.Format("ui.loadout.row_safe", UiFormat.ItemName(item), stash, inSafe)
                : Loc.Format("ui.loadout.row", UiFormat.ItemName(item), stash));
            SetText(row.Count, PocketLimits.InPocket(item)
                ? carried - inSafe + "\n<size=17>" + Loc.Format("ui.pocket.of", PocketLimits.Load().Of(item)) + "</size>" : carried.ToString());
            row.Count.lineSpacing = 0.8f;
            row.Count.verticalOverflow = VerticalWrapMode.Overflow; // две строки: сколько взято и предел

            int step = item.category == ItemCategory.Ammo ? Mathf.Max(1, ammoStep) : 1;
            // «−» выключен, если на складе нет места; «+» — если на складе пусто или ячейки кончились
            row.Minus.interactable = carried > 0 && session.FreeFor(item) > 0;
            row.Plus.interactable = stash > 0 && (session.PackRoom(item) > 0 || session.CanSwapWorn(item));

            row.Minus.onClick.RemoveAllListeners();
            row.Plus.onClick.RemoveAllListeners();
            row.Minus.onClick.AddListener(() => session.MoveToStash(item, step));
            row.Plus.onClick.AddListener(() => session.MoveToPack(item, step));
        }

        private Row GetRow(int index)
        {
            while (rows.Count <= index)
            {
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                go.name = "Row_" + rows.Count;
                rows.Add(new Row
                {
                    Root = go,
                    Name = go.transform.Find("Name").GetComponent<Text>(),
                    Count = go.transform.Find("Count").GetComponent<Text>(),
                    Minus = go.transform.Find("Minus").GetComponent<Button>(),
                    Plus = go.transform.Find("Plus").GetComponent<Button>(),
                });
            }
            return rows[index];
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
        public void SetupInEditor(GameObject windowRoot, Text title, Text slots, GameObject template, Text empty,
            Button start, Text startText, Button close, Text closeText, Text location, Button prev, Button next)
        {
            locationText = location;
            locationPrev = prev;
            locationNext = next;
            root = windowRoot;
            titleText = title;
            slotsText = slots;
            rowTemplate = template;
            emptyText = empty;
            startButton = start;
            startLabel = startText;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
