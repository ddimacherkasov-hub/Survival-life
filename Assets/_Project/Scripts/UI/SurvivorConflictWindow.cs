using SurvivalLife.Localization;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно ссоры выживших (этап 8.4): кто с кем и из-за чего, сколько ждут решения; «На стороне: А», «На стороне: Б»,
    /// «Помирить (припасы)». Открывается плашкой «Ссора в лагере» и кнопкой в окне выживших (видна, пока ссора идёт).
    /// </summary>
    public class SurvivorConflictWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private SurvivorStories stories;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [Tooltip("По порядку: сторона А, сторона Б, помирить")]
        [SerializeField] private Button[] buttons = new Button[0];
        [SerializeField] private Text[] buttonLabels = new Text[0];
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("Кнопка «Ссора — рассудить» в окне выживших")]
        [SerializeField] private Button alertButton;
        [SerializeField] private Text alertLabel;
        [SerializeField] private QuestToast toast;

        private InputAction cancelAction;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();
        public string Body => bodyText != null ? bodyText.text : string.Empty;

        private void Awake()
        {
            if (stories == null)
            {
                stories = FindAnyObjectByType<SurvivorStories>();
            }
            cancelAction = new InputAction("CloseConflict", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (stories != null)
            {
                stories.Changed += Refresh;
                stories.ConflictStarted += OnConflictStarted;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (stories != null)
            {
                stories.Changed -= Refresh;
                stories.ConflictStarted -= OnConflictStarted;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                var verdict = (SurvivorStories.Verdict)i;
                buttons[i]?.onClick.AddListener(() => Press(verdict));
            }
            closeButton?.onClick.AddListener(Close);
            alertButton?.onClick.AddListener(Open);
            SetText(titleText, Loc.Get("ui.conflict.title"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            SetText(alertLabel, Loc.Get("ui.conflict.alert"));
            if (root != null)
            {
                root.SetActive(false);
            }
            Refresh();
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        private void OnConflictStarted()
        {
            if (toast != null && stories.HasConflict)
            {
                toast.Show(Loc.Format("ui.conflict.toast", stories.A.DisplayName, stories.B.DisplayName), Open);
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        /// <summary>Рассудить (для тестов тоже).</summary>
        public void Press(SurvivorStories.Verdict verdict)
        {
            if (stories != null && stories.Resolve(verdict))
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (stories == null)
            {
                return;
            }
            bool conflict = stories.HasConflict;
            if (alertButton != null && alertButton.gameObject.activeSelf != conflict)
            {
                alertButton.gameObject.SetActive(conflict);
            }
            if (!IsOpen)
            {
                return;
            }
            string last = stories.LastResultText;
            if (conflict)
            {
                // Что даёт каждое решение — внутри кнопок
                string body = "<i>" + stories.ConflictText + "</i>\n\n" +
                              Loc.Format("ui.conflict.answer_in", UiFormat.Time(stories.SecondsToAnswer));
                SetText(bodyText, body);
            }
            else
            {
                SetText(bodyText, Loc.Get("ui.conflict.none") +
                                  (last.Length > 0 ? "\n\n<size=22>" + Loc.Format("ui.conflict.last", last) + "</size>" : string.Empty));
            }
            string sideNote = conflict
                ? "\n<size=20>" + Loc.Format("ui.conflict.side_note", Mathf.RoundToInt(stories.Settings.winnerMood),
                    Mathf.RoundToInt(stories.Settings.loserMood)) + "</size>"
                : string.Empty;
            string[] labels =
            {
                conflict ? Loc.Format("ui.conflict.side", stories.A.DisplayName) + sideNote : string.Empty,
                conflict ? Loc.Format("ui.conflict.side", stories.B.DisplayName) + sideNote : string.Empty,
                conflict ? Loc.Format("ui.conflict.reconcile", stories.ReconcileCostText) + "\n<size=20>" +
                           Loc.Format("ui.conflict.reconcile_note", Mathf.RoundToInt(stories.Settings.reconcileMood)) + "</size>"
                    : string.Empty,
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null)
                {
                    continue;
                }
                buttons[i].gameObject.SetActive(conflict);
                buttons[i].interactable = i != (int)SurvivorStories.Verdict.Reconcile || stories.CanReconcile;
                if (i < buttonLabels.Length && i < labels.Length)
                {
                    SetText(buttonLabels[i], labels[i]);
                }
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value)
            {
                text.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(SurvivorStories storyController, GameObject window, Text title, Text body, Button[] answers,
            Text[] answerLabels, Button close, Text closeText, Button alert, Text alertText, QuestToast questToast)
        {
            stories = storyController;
            root = window;
            titleText = title;
            bodyText = body;
            buttons = answers;
            buttonLabels = answerLabels;
            closeButton = close;
            closeLabel = closeText;
            alertButton = alert;
            alertLabel = alertText;
            toast = questToast;
        }
#endif
    }
}
