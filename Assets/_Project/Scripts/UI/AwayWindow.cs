using System;
using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Пока тебя не было» (плейтест 17.12): при входе, если игра была закрыта дольше minAwayMinutes и что-то случилось, —
    /// одно окно со всем сразу (орда, налёт, гонец, ушли, вылазки, аванпосты...). Отчёты орды и налёта, досчитанные
    /// офлайн, уже в сводке — их окна не всплывают следом. По нажатию на часы — журнал: последние события.
    /// </summary>
    public class AwayWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampJournal journal;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button okButton;
        [SerializeField] private Text okLabel;
        [Tooltip("Открыть журнал (часы)")]
        [SerializeField] private Button journalButton;
        [SerializeField] private Text journalLabel;
        [Tooltip("Сводку — только если игры не было хотя бы столько минут")]
        [SerializeField] private float minAwayMinutes = 5f;
        [SerializeField] private float maxBodyHeight = 600f;

        private readonly StringBuilder builder = new StringBuilder();
        private InputAction cancelAction;
        private bool awayChecked;
        private NightAttackController attacks;
        private RaiderController raiders;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            if (journal == null)
            {
                journal = FindAnyObjectByType<CampJournal>();
            }
            if (journal != null)
            {
                attacks = journal.GetComponent<NightAttackController>();
                raiders = journal.GetComponent<RaiderController>();
            }
            cancelAction = new InputAction("CloseAway", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable() => cancelAction.Enable();
        private void OnDisable() => cancelAction.Disable();
        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            okButton?.onClick.AddListener(Close);
            journalButton?.onClick.AddListener(OpenJournal);
            if (okLabel != null) okLabel.text = Loc.Get("ui.journal.ok");
            if (journalLabel != null)
            {
                journalLabel.text = Loc.Get("ui.journal.open");
                // В строке времени, а не между строк: строка сезона с «скоро зима» занимает всю ширину
                journalLabel.rectTransform.anchoredPosition = new Vector2(journalLabel.rectTransform.anchoredPosition.x, 17f);
            }
            if (root != null) root.SetActive(false);
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
                return;
            }
            if (!awayChecked && journal != null && journal.CatchUpDone)
            {
                awayChecked = true;
                if (journal.Away.Count > 0 && journal.AwaySeconds >= minAwayMinutes * 60f)
                {
                    ShowAway();
                }
                journal.ClearAway();
            }
        }

        /// <summary>Сводка «Пока тебя не было».</summary>
        public void ShowAway()
        {
            if (journal == null)
            {
                return;
            }
            // Отчёты, досчитанные офлайн, — уже здесь: их окна не всплывают следом
            if (attacks != null && attacks.HasReport && attacks.Report != null && attacks.Report.offline)
            {
                attacks.DismissReport();
            }
            if (raiders != null && raiders.HasReport && raiders.Report != null && raiders.Report.offline)
            {
                raiders.DismissReport();
            }
            Show(Loc.Format("ui.journal.away_title", UiFormat.Duration(journal.AwaySeconds)), journal.Away, false);
        }

        /// <summary>Журнал: последние события (новые — сверху).</summary>
        public void OpenJournal()
        {
            if (journal == null)
            {
                return;
            }
            var list = new List<JournalEntry>(journal.Entries);
            list.Reverse();
            Show(Loc.Get("ui.journal.title"), list, true);
        }

        private void Show(string title, IReadOnlyList<JournalEntry> entries, bool withTime)
        {
            builder.Clear();
            long now = DateTime.UtcNow.Ticks;
            foreach (JournalEntry entry in entries)
            {
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                builder.Append("• ");
                if (withTime)
                {
                    float ago = (float)TimeSpan.FromTicks(now - entry.utcTicks).TotalSeconds;
                    builder.Append("<color=#B8B2A0>").Append(Loc.Format("ui.journal.ago", UiFormat.Duration(ago))).Append("</color> ");
                }
                builder.Append(entry.important ? UiFormat.Warning(entry.text) : entry.text);
            }
            if (builder.Length == 0)
            {
                builder.Append(Loc.Get("ui.journal.empty"));
            }
            if (titleText != null) titleText.text = title;
            if (bodyText != null)
            {
                bodyText.text = builder.ToString();
                FitBody();
            }
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
        }

        /// <summary>Высота текста — по содержимому (ширина известна после раскладки), не выше maxBodyHeight.</summary>
        private void FitBody()
        {
            LayoutElement element = bodyText != null ? bodyText.GetComponent<LayoutElement>() : null;
            if (element == null)
            {
                return;
            }
            float width = bodyText.rectTransform.rect.width;
            TextGenerationSettings settings = bodyText.GetGenerationSettings(new Vector2(width > 1f ? width : 900f, 0f));
            settings.resizeTextForBestFit = false;
            float height = bodyText.cachedTextGeneratorForLayout.GetPreferredHeight(bodyText.text, settings) / bodyText.pixelsPerUnit;
            height = Mathf.Clamp(height + 8f, 60f, maxBodyHeight);
            if (!Mathf.Approximately(element.preferredHeight, height))
            {
                element.minHeight = height;
                element.preferredHeight = height;
            }
        }

        private void LateUpdate()
        {
            if (IsOpen)
            {
                FitBody();
            }
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampJournal campJournal, GameObject windowRoot, Text title, Text body, Button ok, Text okText,
            Button openJournal, Text openJournalText)
        {
            journal = campJournal;
            root = windowRoot;
            titleText = title;
            bodyText = body;
            okButton = ok;
            okLabel = okText;
            journalButton = openJournal;
            journalLabel = openJournalText;
        }
#endif
    }
}
