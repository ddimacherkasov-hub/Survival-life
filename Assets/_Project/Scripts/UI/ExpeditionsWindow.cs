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
    /// «Отправить» (уходит лучший свободный), пока босс не побеждён — недоступно (в отладке — «Босс побеждён»).
    /// </summary>
    public class ExpeditionsWindow : MonoBehaviour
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
        private readonly List<string> notices = new List<string>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private InputAction cancelAction;
        private float nextRefresh;
        private bool hidReplaced;

        public bool IsOpen => root != null && root.activeSelf;

        private void Awake()
        {
            if (expeditions == null)
            {
                expeditions = FindAnyObjectByType<ExpeditionController>();
            }
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            cancelAction = new InputAction("CloseExpeditions", InputActionType.Button, "<Keyboard>/escape");
            cancelAction.AddBinding("<Gamepad>/buttonEast");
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
            if (cancelAction.WasPressedThisFrame())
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

        /// <summary>Отправить на маршрут номер index (лучший свободный).</summary>
        public bool Send(int index)
        {
            IReadOnlyList<ExpeditionRoute> routes = expeditions.Routes;
            return index < routes.Count && expeditions.TrySend(routes[index]);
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
                builder.Append('\n').Append(Loc.Format("ui.expeditions.away_line", survivor.name,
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
                    builder.Append(Loc.Format("ui.expeditions.who", candidate.name,
                        Mathf.RoundToInt(expeditions.InjuryChance(candidate, route) * 100f)));
                }
                else
                {
                    string reason = Loc.Get(problem);
                    builder.Append(cleared ? reason : UiFormat.Warning(reason));
                }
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
