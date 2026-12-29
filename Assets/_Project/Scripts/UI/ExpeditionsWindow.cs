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
    /// Окно вылазок (кнопка «Вылазки» в окне выживших): кто где и когда вернётся, маршруты на локации —
    /// «Отправить» (кого — выбирает игрок в <see cref="PersonPicker"/>), пока босс не побеждён — недоступно (в отладке — «Босс побеждён»).
    /// </summary>
    public class ExpeditionsWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private ExpeditionController expeditions;
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text summaryText;
        [Tooltip("Неактивный образец строки маршрута: дети Info, SendButton, DebugBossButton")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("Окно, которое прячется, пока открыты вылазки (окно выживших), и возвращается после")]
        [SerializeField] private GameObject replaces;

        private readonly List<(Text info, Button send, Button debug)> rows = new List<(Text, Button, Button)>();
        // Аванпосты (штаб заставы): кнопки «Аванпост»/«Укрепить» и «Снять» в строке маршрута (в старой сцене их нет)
        private readonly List<(Button outpost, Text outpostLabel, Button recall)> outpostButtons = new List<(Button, Text, Button)>();
        private OutpostController outposts;
        private QuestToast toast;
        private readonly List<string> notices = new List<string>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private InputAction cancelAction;
        private float nextRefresh;
        private bool hidReplaced;
        private PersonPicker picker;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        /// <summary>Кнопка «Вылазки» в окне выживших, пока оно открыто (для обучения).</summary>
        public RectTransform OpenButtonRect => openButton != null && openButton.gameObject.activeInHierarchy
            ? (RectTransform)openButton.transform : null;

        /// <summary>Первая кнопка «Отправить», которую можно нажать (для обучения).</summary>
        public RectTransform FirstSendButton
        {
            get
            {
                if (!IsOpen)
                {
                    return null;
                }
                foreach (var row in rows)
                {
                    if (row.send.interactable)
                    {
                        return (RectTransform)row.send.transform;
                    }
                }
                return null;
            }
        }

        private void Awake()
        {
            if (expeditions == null)
            {
                expeditions = FindAnyObjectByType<ExpeditionController>();
            }
            outposts = expeditions != null ? expeditions.GetComponent<OutpostController>() : null;
            toast = FindAnyObjectByType<QuestToast>();
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            cancelAction = new InputAction("CloseExpeditions", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.SurvivorsChanged += Refresh;
            if (expeditions != null)
            {
                expeditions.Changed += Refresh;
                expeditions.Returned += OnReturned;
            }
            if (outposts != null)
            {
                outposts.Changed += Refresh;
                outposts.Reported += OnOutpostReport;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.SurvivorsChanged -= Refresh;
            }
            if (expeditions != null)
            {
                expeditions.Changed -= Refresh;
                expeditions.Returned -= OnReturned;
            }
            if (outposts != null)
            {
                outposts.Changed -= Refresh;
                outposts.Reported -= OnOutpostReport;
            }
        }

        // Нападение на аванпост — плашкой (нажать — окно вылазок), добыча — только в окне
        private void OnOutpostReport(string text, bool important)
        {
            notices.Add(text);
            while (notices.Count > 6)
            {
                notices.RemoveAt(0);
            }
            if (important && !IsOpen && toast != null)
            {
                toast.Show(text, Open);
            }
            Refresh();
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            if (openButton != null)
            {
                openButton.onClick.AddListener(Open);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (openLabel != null)
            {
                openLabel.text = Loc.Get("ui.expeditions.open");
            }
            if (closeLabel != null)
            {
                closeLabel.text = Loc.Get("ui.expeditions.close");
            }
            if (titleText != null)
            {
                titleText.text = Loc.Get("ui.expeditions.title");
            }
            GuideMark.OnTopic(root, BuildingGuideWindow.PeopleTrips, new Vector2(-14f, -12f));
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (cancelAction.WasPressedThisFrame() && !Picker.Catches)
            {
                Close();
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh(); // «вернётся через» — раз в секунду
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
            if (replaces != null && replaces.activeSelf)
            {
                replaces.SetActive(false);
                hidReplaced = true;
            }
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
            if (hidReplaced && replaces != null)
            {
                replaces.SetActive(true); // назад к окну выживших
            }
            hidReplaced = false;
            notices.Clear();
        }

        private void OnReturned(ExpeditionReport report)
        {
            notices.Add(expeditions.ReportText(report));
            Refresh();
        }

        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>();

        /// <summary>Выбрать, кого отправить на маршрут номер index.</summary>
        public void Send(int index)
        {
            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            if (index < routes.Count)
            {
                Picker.OpenTrip(routes[index]);
            }
        }

        /// <summary>Аванпост на маршруте номер index: укрепить или выбрать, кто будет его держать.</summary>
        public void OutpostAction(int index)
        {
            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            if (outposts == null || index >= routes.Count || routes[index].location == null)
            {
                return;
            }
            OutpostState outpost = outposts.At(routes[index].location.id);
            if (outpost != null)
            {
                outposts.TryFortify(outpost);
            }
            else
            {
                Picker.OpenOutpost(routes[index]);
            }
        }

        /// <summary>Снять гарнизон с аванпоста на маршруте номер index.</summary>
        public void Recall(int index)
        {
            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            if (outposts != null && index < routes.Count && routes[index].location != null)
            {
                outposts.Recall(outposts.At(routes[index].location.id));
            }
        }

        public void DebugDefeat(int index)
        {
            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            if (index < routes.Count)
            {
                expeditions.DebugDefeatBoss(routes[index].location);
            }
        }

        private void Refresh()
        {
            if (!IsOpen || expeditions == null)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + 1f;
            List<SurvivorState> away = expeditions.Away;
            builder.Clear();
            builder.Append(Loc.Format("ui.expeditions.count", away.Count, expeditions.MaxExpeditions));
            foreach (SurvivorState survivor in away)
            {
                builder.Append('\n').Append(Loc.Format("ui.expeditions.away_line", survivor.DisplayName,
                    expeditions.LocationName(survivor.ExpeditionLocationId), UiFormat.Time(expeditions.SecondsToReturn(survivor))));
                if (survivor.byTruck)
                {
                    builder.Append(Loc.Get("ui.expeditions.by_truck"));
                }
            }
            // Грузовик деда: следующий поедет на нём, если хватает топлива
            BuildingLevel truck = expeditions.Camp != null ? expeditions.Camp.TruckLevel : null;
            bool truckReady = truck != null && expeditions.Camp.CanUseTruck;
            if (truck != null)
            {
                builder.Append('\n').Append(truckReady
                    ? Loc.Format("ui.expeditions.truck", Mathf.RoundToInt(truck.tripSpeedBonus * 100f),
                        Mathf.RoundToInt(truck.tripLootBonus * 100f), truck.tripFuel)
                    : UiFormat.Warning(Loc.Format("ui.expeditions.truck_no_fuel", truck.tripFuel)));
            }
            // Аванпосты: сколько держим из скольких (штаб на заставе)
            if (outposts != null && outposts.HasHq)
            {
                builder.Append('\n').Append(Loc.Format(outposts.ThreatCap > 0 ? "ui.outposts.summary_cap" : "ui.outposts.summary", outposts.All.Count, outposts.Slots,
                    outposts.Settings.outpostIncomeHours.ToString("0.#"), outposts.Settings.outpostAttackHours.ToString("0.#"), outposts.ThreatCap));
            }
            foreach (string notice in notices)
            {
                builder.Append('\n').Append(UiFormat.Warning(notice));
            }
            if (summaryText != null)
            {
                summaryText.text = builder.ToString();
            }

            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            SurvivorState candidate = expeditions.BestCandidate();
            for (int i = 0; i < routes.Count; i++)
            {
                var row = GetRow(i);
                ExpeditionRoute route = routes[i];
                bool cleared = route.location != null && session.IsBossDefeated(route.location.id);
                string problem = expeditions.Check(route);
                builder.Clear();
                builder.Append("<b>").Append(expeditions.LocationName(route.location != null ? route.location.id : "?")).Append("</b>  ")
                    .Append(Loc.Format("ui.expeditions.hours", (route.hours * (truckReady ? 1f - truck.tripSpeedBonus : 1f)).ToString("0.#")));
                builder.Append("\n<size=19>");
                if (problem == null)
                {
                    builder.Append(Loc.Format("ui.expeditions.who", candidate.DisplayName,
                        Mathf.RoundToInt(expeditions.RiskNow(candidate, route) * 100f)));
                }
                else
                {
                    string reason = Loc.Get(problem);
                    builder.Append(cleared ? reason : UiFormat.Warning(reason));
                }
                AppendOutpost(i, route, cleared);
                builder.Append("</size>");
                row.info.text = builder.ToString();
                row.send.interactable = problem == null;
                row.debug.gameObject.SetActive(Debug.isDebugBuild && !cleared);
            }
            for (int i = routes.Count; i < rows.Count; i++)
            {
                rows[i].info.transform.parent.gameObject.SetActive(false);
            }
        }

        /// <summary>Аванпост в строке маршрута: состояние или цена основать; кнопки «Аванпост»/«Укрепить» и «Снять».</summary>
        private void AppendOutpost(int index, ExpeditionRoute route, bool cleared)
        {
            var (button, label, recall) = index < outpostButtons.Count ? outpostButtons[index] : (null, null, null);
            bool show = outposts != null && outposts.HasHq && cleared && route.location != null;
            OutpostState outpost = show ? outposts.At(route.location.id) : null;
            if (button != null)
            {
                button.gameObject.SetActive(show);
            }
            if (recall != null)
            {
                recall.gameObject.SetActive(outpost != null);
            }
            if (!show)
            {
                return;
            }
            if (outpost != null)
            {
                SurvivorState garrison = outposts.Garrison(outpost);
                int threat = outposts.Threat(outpost);
                int defense = outposts.Defense(outpost);
                string state = Loc.Format("ui.outposts.state", garrison != null ? garrison.DisplayName : "?", defense, threat,
                    outpost.fort, outposts.MaxFort, UiFormat.Time(outposts.SecondsTo(outpost.nextAttackUtcTicks)));
                builder.Append('\n').Append(defense >= threat ? state : UiFormat.Warning(state));
                if (button != null)
                {
                    // Цена — мелко под надписью кнопки
                    label.text = Loc.Get("ui.outposts.fortify") + (outpost.fort < outposts.MaxFort
                        ? "\n<size=15>" + UiFormat.Cost(outposts.FortCost(outpost), null) + "</size>" : string.Empty);
                    button.interactable = outposts.CheckFortify(outpost) == null;
                }
                return;
            }
            string problem = outposts.CheckFound(route);
            SurvivorState candidate = outposts.BestGarrison();
            if (problem == null && candidate != null)
            {
                builder.Append('\n').Append(Loc.Format("ui.outposts.found_who", candidate.DisplayName));
            }
            else if (problem != null && problem != "ui.outposts.no_resources" && problem != "ui.expeditions.nobody")
            {
                builder.Append('\n').Append(Loc.Get(problem));
            }
            if (button != null)
            {
                label.text = Loc.Get("ui.outposts.found") + "\n<size=15>" + UiFormat.Cost(outposts.Settings.outpostCost, null) + "</size>";
                button.interactable = problem == null;
            }
        }

        private (Text info, Button send, Button debug) GetRow(int index)
        {
            while (rows.Count <= index)
            {
                int captured = rows.Count;
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                go.name = "Route_" + captured;
                go.SetActive(true);
                var send = go.transform.Find("SendButton").GetComponent<Button>();
                var debug = go.transform.Find("DebugBossButton").GetComponent<Button>();
                send.GetComponentInChildren<Text>().text = Loc.Get("ui.expeditions.send");
                debug.GetComponentInChildren<Text>().text = Loc.Get("ui.expeditions.debug_boss");
                send.onClick.AddListener(() => Send(captured));
                debug.onClick.AddListener(() => DebugDefeat(captured));
                var outpost = go.transform.Find("OutpostButton")?.GetComponent<Button>();
                var recall = go.transform.Find("RecallButton")?.GetComponent<Button>();
                if (outpost != null)
                {
                    outpost.onClick.AddListener(() => OutpostAction(captured));
                }
                if (recall != null)
                {
                    recall.GetComponentInChildren<Text>().text = Loc.Get("ui.outposts.recall");
                    recall.onClick.AddListener(() => Recall(captured));
                }
                outpostButtons.Add((outpost, outpost != null ? outpost.GetComponentInChildren<Text>() : null, recall));
                rows.Add((go.transform.Find("Info").GetComponent<Text>(), send, debug));
            }
            return rows[index];
        }

#if UNITY_EDITOR
        public void SetupInEditor(ExpeditionController controller, Button open, Text openText, GameObject windowRoot, Text title,
            Text summary, GameObject template, Button close, Text closeText, GameObject replacedWindow)
        {
            replaces = replacedWindow;
            expeditions = controller;
            openButton = open;
            openLabel = openText;
            root = windowRoot;
            titleText = title;
            summaryText = summary;
            rowTemplate = template;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
