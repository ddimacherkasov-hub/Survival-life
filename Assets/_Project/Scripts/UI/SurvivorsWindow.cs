using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кнопка «Выжившие N/кроватей» на базе и окно со списком: настроение, статы, когда поест, работа;
    /// сверху — кровати, кто ждёт у ворот, на сколько хватит еды и воды, кто недоволен / ушёл.
    /// </summary>
    public class SurvivorsWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private SurvivorController survivors;
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text summaryText;
        [Tooltip("Неактивный образец строки: ребёнок Text (Info)")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Text emptyText;
        [Tooltip("Неактивный образец строки гостя у ворот: дети Info, AcceptButton, DeclineButton")]
        [SerializeField] private GameObject visitorTemplate;
        [SerializeField] private Button debugAddButton;
        [SerializeField] private Text debugAddLabel;
        [SerializeField] private Button debugSkipButton;
        [SerializeField] private Text debugSkipLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [SerializeField] private Color openColor = new Color(0.25f, 0.4f, 0.55f, 0.95f);
        [SerializeField] private Color alertColor = new Color(0.85f, 0.5f, 0.15f, 0.95f);

        private readonly List<Text> rows = new List<Text>();
        private readonly List<string> notices = new List<string>();
        private readonly List<(GameObject root, Text info, Button accept, Button decline)> visitorRows =
            new List<(GameObject, Text, Button, Button)>();
        private RadioBroadcast radio;
        private SurvivorGearWindow gearWindow;
        private ExpeditionController expeditions;
        private ExpeditionsWindow expeditionsWindow;
        private PersonPicker picker;

        /// <summary>Окно выбора ставит себя после загрузки сцены, позже Awake: ищем при первом обращении.</summary>
        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private InputAction cancelAction;
        private float nextRefresh;

        /// <summary>Открыто (или спрятано под окном вылазок).</summary>
        public bool IsOpen => (root != null && root.activeSelf) || (expeditionsWindow != null && expeditionsWindow.IsOpen);

        void IEscapeWindow.Escape() => Close();

        /// <summary>Кнопка «Выжившие» слева (для обучения).</summary>
        public RectTransform OpenButtonRect => openButton != null ? (RectTransform)openButton.transform : null;

        /// <summary>Кнопка «Вещи» первого, кто сейчас в лагере и не дед (для обучения), null — окно закрыто или никого.</summary>
        public RectTransform FirstGearButton
        {
            get
            {
                if (root == null || !root.activeSelf)
                {
                    return null;
                }
                for (int i = 0; i < rows.Count && i < survivors.Survivors.Count; i++)
                {
                    SurvivorState survivor = survivors.Survivors[i];
                    if (!survivor.IsAway && !survivor.IsGrandpa && rows[i].transform.parent.gameObject.activeSelf)
                    {
                        return rows[i].transform.parent.Find("GearButton") as RectTransform;
                    }
                }
                return null;
            }
        }

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            if (visitorTemplate != null)
            {
                visitorTemplate.SetActive(false);
            }
            if (survivors == null)
            {
                survivors = FindAnyObjectByType<SurvivorController>();
            }
            radio = FindAnyObjectByType<RadioBroadcast>();
            gearWindow = FindAnyObjectByType<SurvivorGearWindow>();
            expeditions = FindAnyObjectByType<ExpeditionController>();
            expeditionsWindow = FindAnyObjectByType<ExpeditionsWindow>();
            cancelAction = new InputAction("CloseSurvivors", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.SurvivorsChanged += Refresh;
            session.StashChanged += Refresh;
            if (survivors != null)
            {
                survivors.SurvivorLeft += OnLeft;
            }
            if (survivors != null && survivors.Camp != null)
            {
                survivors.Camp.BedsChanged += Refresh; // кровати в интерьере / постройки
            }
            if (expeditions != null)
            {
                expeditions.Returned += OnExpeditionReturned;
            }
            if (radio != null)
            {
                radio.Changed += Refresh;
                radio.VisitorLeft += OnVisitorLeft;
                radio.GateApproached += Open;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.SurvivorsChanged -= Refresh;
                session.StashChanged -= Refresh;
            }
            if (survivors != null)
            {
                survivors.SurvivorLeft -= OnLeft;
            }
            if (survivors != null && survivors.Camp != null)
            {
                survivors.Camp.BedsChanged -= Refresh;
            }
            if (expeditions != null)
            {
                expeditions.Returned -= OnExpeditionReturned;
            }
            if (radio != null)
            {
                radio.Changed -= Refresh;
                radio.VisitorLeft -= OnVisitorLeft;
                radio.GateApproached -= Open;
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
            bool debug = Debug.isDebugBuild;
            if (debugAddButton != null)
            {
                debugAddButton.gameObject.SetActive(debug);
                debugAddButton.onClick.AddListener(() => survivors.AddSurvivor());
            }
            if (debugSkipButton != null)
            {
                debugSkipButton.gameObject.SetActive(debug);
                debugSkipButton.onClick.AddListener(() =>
                {
                    survivors.DebugSkipHours(8f);
                    if (radio != null)
                    {
                        radio.DebugSkipHours(8f);
                    }
                    if (expeditions != null)
                    {
                        expeditions.DebugSkipHours(8f);
                    }
                    FindAnyObjectByType<OutpostController>()?.DebugSkipHours(8f);
                });
            }
            SetText(titleText, Loc.Get("ui.survivors.title"));
            GuideMark.OnTopic(root, BuildingGuideWindow.People, new Vector2(-14f, -12f));
            SetText(closeLabel, Loc.Get("ui.survivors.close"));
            SetText(debugAddLabel, Loc.Get("ui.survivors.debug_add"));
            SetText(debugSkipLabel, Loc.Get("ui.survivors.debug_skip"));
            SetText(emptyText, Loc.Get("ui.survivors.empty"));
            Close();
            Refresh();
        }

        private void Update()
        {
            // B геймпада сначала закрывает окно вещей поверх
            if (IsOpen && cancelAction.WasPressedThisFrame() && (gearWindow == null || !gearWindow.IsOpen) &&
                (expeditionsWindow == null || !expeditionsWindow.IsOpen) && (Picker == null || !Picker.Catches))
            {
                Close();
                return;
            }
            // Таймеры «поест через» — раз в секунду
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
            Refresh();
        }

        public void Close()
        {
            // Сначала окна поверх (вылазки возвращают окно выживших — потом его и прячем)
            if (gearWindow != null)
            {
                gearWindow.Close();
            }
            if (expeditionsWindow != null)
            {
                expeditionsWindow.Close();
            }
            if (root != null)
            {
                root.SetActive(false);
            }
            notices.Clear();
            Refresh();
        }

        private void OnLeft(string survivorName)
        {
            notices.Add(Loc.Format("ui.survivors.left", survivorName));
            Refresh();
        }

        private void OnExpeditionReturned(ExpeditionReport report)
        {
            notices.Add(expeditions.ReportText(report));
            Refresh();
        }

        private void OnVisitorLeft(string visitorName)
        {
            notices.Add(Loc.Format("ui.survivors.visitor_left", visitorName));
            Refresh();
        }

        private IReadOnlyList<SurvivorState> VisitorList => radio != null ? radio.Visitors : new List<SurvivorState>();

        private void Refresh()
        {
            if (survivors == null || session == null)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + 1f;
            IReadOnlyList<SurvivorState> list = survivors.Survivors;
            bool alert = notices.Count > 0 || survivors.Pending > 0 || VisitorList.Count > 0;
            foreach (SurvivorState survivor in list)
            {
                alert |= survivors.IsUnhappy(survivor);
            }

            // Кнопка на базе: «Выжившие 2/4», оранжевая — если кто-то недоволен, ушёл или ждёт у ворот
            // (что именно — бейдж на кнопке, LeftBadges; «(!)» в тексте больше не нужен)
            SetText(openLabel, Loc.Format("ui.survivors.button", session.Camp.SurvivorsInBeds, survivors.Beds));
            if (openButton != null)
            {
                openButton.image.color = alert ? alertColor : openColor;
            }
            if (!IsOpen)
            {
                return;
            }

            SetText(summaryText, Summary(list));
            RefreshVisitors();
            for (int i = 0; i < list.Count; i++)
            {
                Text row = GetRow(i);
                row.transform.parent.gameObject.SetActive(true);
                row.text = RowText(list[i]);
            }
            for (int i = list.Count; i < rows.Count; i++)
            {
                rows[i].transform.parent.gameObject.SetActive(false);
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(list.Count == 0 && VisitorList.Count == 0);
            }
        }

        private string Summary(IReadOnlyList<SurvivorState> list)
        {
            SurvivorSettings settings = survivors.Settings;
            builder.Clear();
            builder.Append(Loc.Format("ui.survivors.beds", session.Camp.SurvivorsInBeds, survivors.Beds));
            if (survivors.Pending > 0)
            {
                builder.Append(" · ").Append(UiFormat.Warning(Loc.Format("ui.survivors.pending", survivors.Pending, survivors.MaxPending)));
            }
            if (list.Count > 0 && settings != null)
            {
                float food = survivors.SupplyHours(settings.food, settings.foodPerMeal);
                float water = survivors.SupplyHours(settings.water, settings.waterPerMeal);
                string line = Loc.Format("ui.survivors.supply", Hours(food), Hours(water));
                builder.Append('\n').Append(Mathf.Min(food, water) < settings.mealIntervalHours ? UiFormat.Warning(line) : line);
            }
            // Охрана периметра
            CampController camp = survivors.Camp;
            if (camp != null && list.Count > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.survivors.guards", camp.Guards.Count, camp.MaxGuards, camp.NightFirePower));
            }
            foreach (SurvivorState survivor in list)
            {
                if (survivors.IsUnhappy(survivor))
                {
                    builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.survivors.unhappy_warning", survivor.DisplayName,
                        Hours(survivors.HoursToLeave(survivor)))));
                }
            }
            // Гости у ворот: почему нельзя принять
            if (VisitorList.Count > 0)
            {
                if (survivors.FreeBeds <= 0)
                {
                    builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.survivors.visitor_hint_beds")));
                }
                else if (!radio.IsHeroNearGate)
                {
                    builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.survivors.visitor_hint_gate")));
                }
            }
            foreach (string notice in notices)
            {
                builder.Append('\n').Append(UiFormat.Warning(notice));
            }
            return builder.ToString();
        }

        private void RefreshVisitors()
        {
            IReadOnlyList<SurvivorState> visitors = VisitorList;
            for (int i = 0; i < visitors.Count && visitorTemplate != null; i++)
            {
                var row = GetVisitorRow(i);
                SurvivorState visitor = visitors[i];
                row.root.SetActive(true);
                row.info.text = "<b>" + Loc.Format("ui.survivors.visitor", visitor.DisplayName,
                                    Hours(radio.HoursToLeave(visitor))) + "</b>\n<size=19>" +
                                Loc.Format("ui.survivors.stats", visitor.strength, visitor.aim, visitor.wits, visitor.endurance) +
                                "</size>";
                row.accept.interactable = radio.CanAccept(visitor);
            }
            for (int i = visitors.Count; i < visitorRows.Count; i++)
            {
                visitorRows[i].root.SetActive(false);
            }
        }

        private (GameObject root, Text info, Button accept, Button decline) GetVisitorRow(int index)
        {
            while (visitorRows.Count <= index)
            {
                int captured = visitorRows.Count;
                GameObject go = Instantiate(visitorTemplate, visitorTemplate.transform.parent);
                go.name = "Visitor_" + captured;
                var accept = go.transform.Find("AcceptButton").GetComponent<Button>();
                var decline = go.transform.Find("DeclineButton").GetComponent<Button>();
                accept.GetComponentInChildren<Text>().text = Loc.Get("ui.survivors.accept");
                decline.GetComponentInChildren<Text>().text = Loc.Get("ui.survivors.decline");
                accept.onClick.AddListener(() => OnVisitor(captured, true));
                decline.onClick.AddListener(() => OnVisitor(captured, false));
                visitorRows.Add((go, go.transform.Find("Info").GetComponent<Text>(), accept, decline));
            }
            return visitorRows[index];
        }

        private void OnVisitor(int index, bool accept)
        {
            IReadOnlyList<SurvivorState> visitors = VisitorList;
            if (index >= visitors.Count)
            {
                return;
            }
            if (accept)
            {
                radio.Accept(visitors[index]);
            }
            else
            {
                radio.Decline(visitors[index]);
            }
        }

        private string RowText(SurvivorState survivor)
        {
            builder.Clear();
            builder.Append("<b>").Append(survivor.DisplayName).Append("</b>  ");
            string mood = Loc.Format("ui.survivors.mood", Mathf.RoundToInt(survivor.mood));
            builder.Append(survivors.IsUnhappy(survivor) ? UiFormat.Warning(mood) : mood);
            // Статы с вещами
            CampController camp = survivors.Camp;
            builder.Append("\n<size=19>").Append(camp != null
                ? Loc.Format("ui.survivors.stats", camp.StatWithGear(survivor, SurvivorStat.Strength),
                    camp.StatWithGear(survivor, SurvivorStat.Aim), camp.StatWithGear(survivor, SurvivorStat.Wits),
                    camp.StatWithGear(survivor, SurvivorStat.Endurance))
                : Loc.Format("ui.survivors.stats", survivor.strength, survivor.aim, survivor.wits, survivor.endurance))
                .Append("</size>");
            builder.Append("\n<size=19>").Append(Loc.Format("ui.survivors.meal_in", UiFormat.Time(survivors.SecondsToMeal(survivor))))
                .Append(" · ").Append(survivors.JobText(survivor))
                .Append("</size>");
            return builder.ToString();
        }

        /// <summary>Окно вещей выжившего из строки списка.</summary>
        public void OpenGear(int index)
        {
            if (gearWindow != null && index < survivors.Survivors.Count)
            {
                gearWindow.Open(survivors.Survivors[index]);
            }
        }

        private static string Hours(float hours)
        {
            return hours < 0f ? "—" : Mathf.FloorToInt(hours).ToString();
        }

        private Text GetRow(int index)
        {
            while (rows.Count <= index)
            {
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                int captured = rows.Count;
                go.name = "Row_" + captured;
                rows.Add(go.transform.Find("Info").GetComponent<Text>());
                Transform gear = go.transform.Find("GearButton");
                if (gear != null)
                {
                    gear.GetComponentInChildren<Text>().text = Loc.Get("ui.survivors.gear");
                    gear.GetComponent<Button>().onClick.AddListener(() => OpenGear(captured));
                }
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
        public void SetupInEditor(SurvivorController controller, Button open, Text openText, GameObject windowRoot, Text title,
            Text summary, GameObject template, Text empty, GameObject visitorRow, Button debugAdd, Text debugAddText, Button debugSkip,
            Text debugSkipText, Button close, Text closeText)
        {
            survivors = controller;
            openButton = open;
            openLabel = openText;
            root = windowRoot;
            titleText = title;
            summaryText = summary;
            rowTemplate = template;
            emptyText = empty;
            visitorTemplate = visitorRow;
            debugAddButton = debugAdd;
            debugAddLabel = debugAddText;
            debugSkipButton = debugSkip;
            debugSkipLabel = debugSkipText;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
