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
    public class SurvivorsWindow : MonoBehaviour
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
        [SerializeField] private Button debugAddButton;
        [SerializeField] private Text debugAddLabel;
        [SerializeField] private Button debugSkipButton;
        [SerializeField] private Text debugSkipLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [SerializeField] private Color openColor = new Color(0.25f, 0.4f, 0.55f, 0.95f);
        [SerializeField] private Color alertColor = new Color(0.85f, 0.5f, 0.15f, 0.95f);

        private readonly List<Text> rows = new List<Text>();
        private readonly List<string> leftNames = new List<string>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private InputAction cancelAction;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            if (survivors == null)
            {
                survivors = FindAnyObjectByType<SurvivorController>();
            }
            cancelAction = new InputAction("CloseSurvivors", InputActionType.Button, "<Keyboard>/escape");
            cancelAction.AddBinding("<Gamepad>/buttonEast");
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
                debugSkipButton.onClick.AddListener(() => survivors.DebugSkipHours(8f));
            }
            SetText(titleText, Loc.Get("ui.survivors.title"));
            SetText(closeLabel, Loc.Get("ui.survivors.close"));
            SetText(debugAddLabel, Loc.Get("ui.survivors.debug_add"));
            SetText(debugSkipLabel, Loc.Get("ui.survivors.debug_skip"));
            SetText(emptyText, Loc.Get("ui.survivors.empty"));
            Close();
            Refresh();
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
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
            if (root != null)
            {
                root.SetActive(false);
            }
            leftNames.Clear();
            Refresh();
        }

        private void OnLeft(string survivorName)
        {
            leftNames.Add(survivorName);
            Refresh();
        }

        private void Refresh()
        {
            if (survivors == null || session == null)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + 1f;
            IReadOnlyList<SurvivorState> list = survivors.Survivors;
            bool alert = leftNames.Count > 0 || survivors.Pending > 0;
            foreach (SurvivorState survivor in list)
            {
                alert |= survivors.IsUnhappy(survivor);
            }

            // Кнопка на базе: «Выжившие 2/4», оранжевая — если кто-то недоволен, ушёл или ждёт у ворот
            SetText(openLabel, Loc.Format("ui.survivors.button", list.Count, survivors.Beds) + (alert ? " (!)" : string.Empty));
            if (openButton != null)
            {
                openButton.image.color = alert ? alertColor : openColor;
            }
            if (!IsOpen)
            {
                return;
            }

            SetText(summaryText, Summary(list));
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
                emptyText.gameObject.SetActive(list.Count == 0);
            }
        }

        private string Summary(IReadOnlyList<SurvivorState> list)
        {
            SurvivorSettings settings = survivors.Settings;
            builder.Clear();
            builder.Append(Loc.Format("ui.survivors.beds", list.Count, survivors.Beds));
            if (survivors.Pending > 0)
            {
                builder.Append(" · ").Append(UiFormat.Warning(Loc.Format("ui.survivors.pending", survivors.Pending)));
            }
            if (list.Count > 0 && settings != null)
            {
                float food = survivors.SupplyHours(settings.food, settings.foodPerMeal);
                float water = survivors.SupplyHours(settings.water, settings.waterPerMeal);
                string line = Loc.Format("ui.survivors.supply", Hours(food), Hours(water));
                builder.Append('\n').Append(Mathf.Min(food, water) < settings.mealIntervalHours ? UiFormat.Warning(line) : line);
            }
            foreach (SurvivorState survivor in list)
            {
                if (survivors.IsUnhappy(survivor))
                {
                    builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.survivors.unhappy_warning", survivor.name,
                        Hours(survivors.HoursToLeave(survivor)))));
                }
            }
            foreach (string name in leftNames)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.survivors.left", name)));
            }
            return builder.ToString();
        }

        private string RowText(SurvivorState survivor)
        {
            builder.Clear();
            builder.Append("<b>").Append(survivor.name).Append("</b>  ");
            string mood = Loc.Format("ui.survivors.mood", Mathf.RoundToInt(survivor.mood));
            builder.Append(survivors.IsUnhappy(survivor) ? UiFormat.Warning(mood) : mood);
            builder.Append("\n<size=19>").Append(Loc.Format("ui.survivors.stats", survivor.strength, survivor.aim,
                survivor.wits, survivor.endurance)).Append("</size>");
            builder.Append("\n<size=19>").Append(Loc.Format("ui.survivors.meal_in", UiFormat.Time(survivors.SecondsToMeal(survivor))))
                .Append(" · ").Append(Loc.Get(string.IsNullOrEmpty(survivor.job) ? "ui.survivors.no_job" : "ui.survivors.has_job"))
                .Append("</size>");
            return builder.ToString();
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
                go.name = "Row_" + rows.Count;
                rows.Add(go.transform.Find("Info").GetComponent<Text>());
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
            Text summary, GameObject template, Text empty, Button debugAdd, Text debugAddText, Button debugSkip,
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
