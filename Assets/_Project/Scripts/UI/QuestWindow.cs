using System.Collections.Generic;
using System.Text;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кнопка «Задания» на базе (с числом готовых наград) и окно-журнал (этап 8.1): по заданию — название, описание,
    /// цели с прогрессом (✓), награда и «Забрать награду». Сверху — выполненные, ждущие награду.
    /// Вкладки: все / сегодня / сюжет / сезон / просьбы / заказы — с числом заданий и готовых наград («(1!)»).
    /// </summary>
    public class QuestWindow : MonoBehaviour, IEscapeWindow
    {
        /// <summary>Вкладка журнала (порядок = порядок кнопок в сцене; «Сегодня» добавляет себя сама, <see cref="AddTodayTab"/>).</summary>
        public enum Tab
        {
            All,
            Story,
            Season,
            Requests,
            Contracts,
            /// <summary>Квесты на день и ящики за них.</summary>
            Today,
        }

        [SerializeField] private QuestController quests;
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text summaryText;
        [Tooltip("Неактивный образец строки: дети Info (Text) и ClaimButton (Button с Label)")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Text emptyText;
        [Tooltip("«Дневник» — все найденные записки (DiaryWindow)")]
        [SerializeField] private Button diaryButton;
        [SerializeField] private Text diaryLabel;
        [SerializeField] private QuestRecordWindow recordWindow;
        [SerializeField] private Button debugCompleteButton;
        [SerializeField] private Text debugCompleteLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [SerializeField] private Color openColor = new Color(0.45f, 0.3f, 0.5f, 0.95f);
        [SerializeField] private Color alertColor = new Color(0.85f, 0.5f, 0.15f, 0.95f);
        [SerializeField] private Color claimColor = new Color(0.25f, 0.55f, 0.3f, 0.95f);
        [SerializeField] private Color doneRowColor = new Color(0.22f, 0.3f, 0.18f, 0.95f);
        [SerializeField] private Color rowColor = new Color(0.18f, 0.2f, 0.26f, 0.95f);
        [Tooltip("Строка личной истории Вилли")]
        [SerializeField] private Color personalRowColor = new Color(0.32f, 0.22f, 0.12f, 0.95f);
        [SerializeField] private Color seasonRowColor = new Color(0.16f, 0.24f, 0.32f, 0.95f);
        [SerializeField] private Color requestRowColor = new Color(0.2f, 0.27f, 0.18f, 0.95f);
        [SerializeField] private Color contractRowColor = new Color(0.32f, 0.16f, 0.14f, 0.95f);
        [SerializeField] private Color dailyRowColor = new Color(0.13f, 0.25f, 0.26f, 0.95f);
        [SerializeField] private Color claimedRowColor = new Color(0.14f, 0.15f, 0.14f, 0.95f);
        [Header("Вкладки (по порядку Tab)")]
        [SerializeField] private Button[] tabButtons = new Button[0];
        [SerializeField] private Text[] tabLabels = new Text[0];
        [SerializeField] private Color tabColor = new Color(0.22f, 0.22f, 0.25f, 0.95f);
        [SerializeField] private Color tabSelectedColor = new Color(0.45f, 0.3f, 0.5f, 0.95f);
        [SerializeField] private Color tabEmptyColor = new Color(0.15f, 0.15f, 0.16f, 0.9f);
        [Header("Прокрутка списка")]
        [SerializeField] private LayoutElement rowsViewport;
        [SerializeField] private RectTransform rowsContent;
        [Tooltip("Список заданий выше — прокручивается")]
        [SerializeField] private float maxRowsHeight = 640f;

        private readonly List<(GameObject root, Text info, Button claim, Text claimLabel)> rows =
            new List<(GameObject, Text, Button, Text)>();
        private readonly StringBuilder builder = new StringBuilder();
        private InputAction cancelAction;
        private NamesWindow names;
        private float nextRefresh;
        private string notice;
        private Tab tab = Tab.All;

        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>Кнопка «Задания» и первая «Забрать награду» в журнале (для обучения); null — такой сейчас нет.</summary>
        public RectTransform OpenButtonRect => openButton != null ? (RectTransform)openButton.transform : null;
        public RectTransform FirstClaimButton
        {
            get
            {
                foreach ((GameObject _, Text _, Button claim, Text _) in rows)
                {
                    if (claim.gameObject.activeInHierarchy)
                    {
                        return (RectTransform)claim.transform;
                    }
                }
                return null;
            }
        }

        void IEscapeWindow.Escape() => Close();
        public Tab CurrentTab => tab;

        /// <summary>Надпись кнопки вкладки (для тестов).</summary>
        public string TabLabel(Tab which) => (int)which < tabLabels.Length && tabLabels[(int)which] != null
            ? tabLabels[(int)which].text : string.Empty;

        /// <summary>Сколько строк видно сейчас (для тестов).</summary>
        public int VisibleRows => rows.FindAll(r => r.root.activeSelf).Count;

        /// <summary>Вкладка задания.</summary>
        public static Tab TabOf(QuestData quest) =>
            quest.daily ? Tab.Today
            : quest.raidContract ? Tab.Contracts
            : quest.survivorRequest ? Tab.Requests
            : quest.seasonal ? Tab.Season
            : Tab.Story;

        /// <summary>Открыть вкладку.</summary>
        public void SelectTab(Tab which)
        {
            tab = which;
            notice = null;
            if (rowsContent != null)
            {
                rowsContent.anchoredPosition = Vector2.zero; // к началу списка
            }
            Refresh();
        }

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            if (quests == null)
            {
                quests = FindAnyObjectByType<QuestController>();
            }
            names = new GameObject("NamesWindow").AddComponent<NamesWindow>(); // не на холсте базы: у окна свой, на весь экран
            AddTodayTab();
            cancelAction = new InputAction("CloseQuests", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        /// <summary>Кнопка вкладки «Сегодня» — копия первой, стоит сразу за «Все». Сцену ради неё не пересоздаём.</summary>
        private void AddTodayTab()
        {
            if (tabButtons.Length != (int)Tab.Today || tabButtons[0] == null)
            {
                return;
            }
            Button today = Instantiate(tabButtons[0], tabButtons[0].transform.parent);
            today.name = "TabToday";
            today.transform.SetSiblingIndex(tabButtons[0].transform.GetSiblingIndex() + 1);
            tabButtons = new List<Button>(tabButtons) { today }.ToArray();
            tabLabels = new List<Text>(tabLabels) { today.GetComponentInChildren<Text>(true) }.ToArray();
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (quests != null)
            {
                quests.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (quests != null)
            {
                quests.Changed -= Refresh;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            if (openButton != null)
            {
                openButton.onClick.AddListener(() =>
                {
                    if (IsOpen)
                    {
                        Close();
                    }
                    else
                    {
                        Open();
                    }
                });
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (diaryButton != null)
            {
                // Все записки — в дневнике Вилли; лист recordWindow открывается сам, когда записка только что найдена
                diaryButton.onClick.AddListener(() =>
                {
                    var diary = FindAnyObjectByType<DiaryWindow>();
                    if (diary != null)
                    {
                        diary.Open(DiaryWindow.Tab.Notes);
                    }
                });
            }
            SetText(diaryLabel, Loc.Get("ui.quests.diary"));
            if (debugCompleteButton != null)
            {
                debugCompleteButton.gameObject.SetActive(Debug.isDebugBuild);
                debugCompleteButton.onClick.AddListener(() =>
                {
                    foreach (QuestData quest in quests.Journal())
                    {
                        if (quests.IsActive(quest))
                        {
                            quests.DebugComplete(quest);
                            break;
                        }
                    }
                });
            }
            for (int i = 0; i < tabButtons.Length; i++)
            {
                var which = (Tab)i;
                tabButtons[i]?.onClick.AddListener(() => SelectTab(which));
            }
            SetText(titleText, Loc.Get("ui.quests.title"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            SetText(debugCompleteLabel, Loc.Get("ui.quests.debug_complete"));
            SetText(emptyText, Loc.Get("ui.quests.empty"));
            Close();
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame() && (recordWindow == null || !recordWindow.IsOpen) && !names.IsShown &&
                (FindAnyObjectByType<DiaryWindow>() is not { IsOpen: true }))
            {
                Close();
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
            }
            notice = null;
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
            Refresh();
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (quests == null)
            {
                return;
            }
            int ready = quests.ReadyCount;
            // Сколько наград ждёт — в зелёном бейдже на кнопке (LeftBadges), в тексте не дублируем
            SetText(openLabel, Loc.Get("ui.quests.button"));
            if (openButton != null)
            {
                openButton.image.color = ready > 0 ? alertColor : openColor;
            }
            if (!IsOpen)
            {
                return;
            }

            List<QuestData> all = quests.Journal();
            RefreshTabs(all);
            DailyQuests daily = quests.Daily;
            // «Сегодня» показывает все три, и уже забранные; ящики — там же, а готовый ещё и во «Все»
            List<QuestData> journal = tab == Tab.All ? all
                : tab == Tab.Today ? daily.Today
                : all.FindAll(q => TabOf(q) == tab);
            bool today = tab == Tab.Today && journal.Count > 0;
            var boxes = new List<bool>(); // false — ящик дня, true — большой
            if (today || (tab == Tab.All && daily.BoxReady))
            {
                boxes.Add(false);
            }
            if (today || (tab == Tab.All && daily.BigBoxReady))
            {
                boxes.Add(true);
            }
            builder.Clear();
            builder.Append(Loc.Format("ui.quests.summary", all.Count, quests.ClaimedCount));
            if (!string.IsNullOrEmpty(notice))
            {
                builder.Append('\n').Append(UiFormat.Warning(notice));
            }
            SetText(summaryText, builder.ToString());
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(journal.Count == 0);
                emptyText.text = Loc.Get(tab == Tab.All ? "ui.quests.empty" : "ui.quests.empty_" + tab.ToString().ToLowerInvariant());
            }
            if (diaryButton != null)
            {
                diaryButton.gameObject.SetActive(quests.Records().Count > 0);
            }

            while (rows.Count < journal.Count + boxes.Count && rowTemplate != null)
            {
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                Button claim = go.transform.Find("ClaimButton").GetComponent<Button>();
                rows.Add((go, go.transform.Find("Info").GetComponent<Text>(), claim,
                    claim.GetComponentInChildren<Text>()));
            }
            for (int i = 0; i < rows.Count; i++)
            {
                // Готовые ящики во «Все» — сверху, как и выполненные задания; в «Сегодня» — под заданиями
                int first = today ? journal.Count : 0;
                bool box = i >= first && i < first + boxes.Count;
                int quest = i < first ? i : i - boxes.Count;
                rows[i].root.SetActive(box || quest < journal.Count);
                if (box)
                {
                    FillBox(rows[i], boxes[i - first]);
                }
                else if (quest < journal.Count)
                {
                    FillRow(rows[i], journal[quest]);
                }
            }
            FitRows();
        }

        /// <summary>Надписи вкладок: «Заказы 2 (1!)»; выбранная — ярче, пустая — темнее.</summary>
        private void RefreshTabs(List<QuestData> all)
        {
            for (int i = 0; i < tabButtons.Length; i++)
            {
                var which = (Tab)i;
                int count = 0, ready = 0;
                foreach (QuestData quest in all)
                {
                    if (which == Tab.All || TabOf(quest) == which)
                    {
                        count++;
                        if (quests.IsCompleted(quest))
                        {
                            ready++;
                        }
                    }
                }
                if (which == Tab.All || which == Tab.Today)
                {
                    ready += quests.Daily.ReadyBoxes;
                }
                string label = Loc.Get("ui.quests.tab." + which.ToString().ToLowerInvariant());
                if (count > 0)
                {
                    label += " " + count;
                }
                if (ready > 0)
                {
                    label += " " + Loc.Format("ui.quests.tab_ready", ready);
                }
                if (i < tabLabels.Length)
                {
                    SetText(tabLabels[i], label);
                }
                if (tabButtons[i] != null)
                {
                    tabButtons[i].image.color = which == tab ? tabSelectedColor
                        : ready > 0 ? alertColor
                        : count == 0 ? tabEmptyColor : tabColor;
                }
            }
        }

        /// <summary>Высота списка — по строкам, но не выше maxRowsHeight (дальше — прокрутка).</summary>
        private void FitRows()
        {
            if (rowsViewport == null || rowsContent == null)
            {
                return;
            }
            // Спрятанный (пустая вкладка) не меряется — сначала показать, потом решать
            rowsViewport.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowsContent);
            float height = LayoutUtility.GetPreferredHeight(rowsContent);
            rowsViewport.gameObject.SetActive(height > 0.5f);
            rowsViewport.preferredHeight = Mathf.Min(height, maxRowsHeight);
        }

        private void FillRow((GameObject root, Text info, Button claim, Text claimLabel) row, QuestData quest)
        {
            bool completed = quests.IsCompleted(quest);
            bool claimed = quests.IsClaimed(quest); // бывает только в «Сегодня»
            builder.Clear();
            builder.Append("<b><size=30>").Append(quests.Title(quest)).Append("</size></b>");
            if (claimed)
            {
                builder.Append("  <color=#9ccc65>").Append(Loc.Get("ui.daily.claimed")).Append("</color>");
                row.info.text = builder.ToString();
                row.root.GetComponent<Image>().color = claimedRowColor;
                row.claim.gameObject.SetActive(false);
                return;
            }
            if (completed)
            {
                builder.Append("  <color=#9ccc65>").Append(Loc.Get("ui.quests.completed")).Append("</color>");
            }
            builder.Append('\n').Append(quests.Description(quest));
            string deadline = quests.DeadlineText(quest);
            if (deadline.Length > 0)
            {
                builder.Append('\n').Append("<color=#ffb74d>").Append(deadline).Append("</color>");
            }
            for (int i = 0; i < quest.goals.Count; i++)
            {
                bool done = quests.GoalDone(quest, i);
                builder.Append('\n').Append(done ? "<color=#9ccc65>✓ " : "• ").Append(quests.GoalText(quest, i));
                if (done)
                {
                    builder.Append("</color>");
                }
            }
            string reward = quests.RewardText(quest);
            if (reward.Length > 0)
            {
                builder.Append('\n').Append("<color=#ffd54f>").Append(reward).Append("</color>");
            }
            row.info.text = builder.ToString();
            row.root.GetComponent<Image>().color = completed ? doneRowColor
                : quest.kind == QuestKind.Personal ? personalRowColor
                : quest.survivorRequest ? requestRowColor
                : quest.raidContract ? contractRowColor
                : quest.daily ? dailyRowColor
                : quest.seasonal ? seasonRowColor : rowColor;

            row.claim.gameObject.SetActive(completed);
            row.claim.onClick.RemoveAllListeners();
            if (completed)
            {
                QuestClaimCheck check = quests.CanClaim(quest);
                row.claimLabel.text = Loc.Get("ui.quests.claim");
                row.claim.image.color = check == QuestClaimCheck.Ok ? claimColor : new Color(0.35f, 0.35f, 0.35f, 0.95f);
                row.claim.onClick.AddListener(() => OnClaim(quest));
            }
            else if (quest.id == Raid.SevenNames.MatchQuest) // это задание делают не в рейде, а здесь же, в окне
            {
                row.claim.gameObject.SetActive(true);
                row.claimLabel.text = Loc.Get("ui.names.open");
                row.claim.image.color = alertColor;
                row.claim.onClick.AddListener(names.Open);
            }
        }

        private void FillBox((GameObject root, Text info, Button claim, Text claimLabel) row, bool big)
        {
            DailyQuests daily = quests.Daily;
            bool ready = big ? daily.BigBoxReady : daily.BoxReady;
            row.info.text = big ? DailyText.BigBox(daily) : DailyText.Box(daily);
            row.root.GetComponent<Image>().color = ready ? doneRowColor : !big && daily.BoxClaimed ? claimedRowColor : rowColor;
            row.claim.gameObject.SetActive(ready);
            row.claim.onClick.RemoveAllListeners();
            if (!ready)
            {
                return;
            }
            List<ItemStack> rewards = big ? daily.BigBoxRewards() : daily.BoxRewards();
            List<StashBox> full = GameSession.Instance.NoPlaceFor(rewards);
            row.claimLabel.text = Loc.Get("ui.quests.claim");
            row.claim.image.color = full.Count == 0 ? claimColor : new Color(0.35f, 0.35f, 0.35f, 0.95f);
            row.claim.onClick.AddListener(() =>
            {
                notice = full.Count > 0 ? Loc.Format("ui.quests.stash_full", UiFormat.BoxNames(full)) : null;
                daily.ClaimBox(big);
                Refresh();
            });
        }

        private void OnClaim(QuestData quest)
        {
            QuestClaimCheck check = quests.CanClaim(quest);
            notice = check switch
            {
                QuestClaimCheck.StashFull => Loc.Format("ui.quests.stash_full", UiFormat.BoxNames(quests.NoPlaceFor(quest))),
                QuestClaimCheck.MissingItems => Loc.Get("ui.quests.missing_items"),
                _ => null,
            };
            if (check == QuestClaimCheck.Ok)
            {
                quests.Claim(quest);
                if (quest.id == Raid.SevenNames.ThingsQuest)
                {
                    names.Open(); // вещи собраны — сразу показать, что с ними делать
                }
            }
            Refresh();
        }

        private static void SetText(Text text, string value)
        {
            if (text != null)
            {
                text.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestController controller, Button open, Text openText, GameObject window, Text title,
            Text summary, GameObject row, Text empty, Button debugComplete, Text debugCompleteText, Button close,
            Text closeText, Button diary, Text diaryText, QuestRecordWindow records)
        {
            diaryButton = diary;
            diaryLabel = diaryText;
            recordWindow = records;
            quests = controller;
            openButton = open;
            openLabel = openText;
            root = window;
            titleText = title;
            summaryText = summary;
            rowTemplate = row;
            emptyText = empty;
            debugCompleteButton = debugComplete;
            debugCompleteLabel = debugCompleteText;
            closeButton = close;
            closeLabel = closeText;
        }

        public void SetupTabsInEditor(Button[] buttons, Text[] labels)
        {
            tabButtons = buttons;
            tabLabels = labels;
        }

        public void SetupScrollInEditor(LayoutElement viewport, RectTransform content, float maxHeight)
        {
            rowsViewport = viewport;
            rowsContent = content;
            maxRowsHeight = maxHeight;
        }
#endif
    }
}
