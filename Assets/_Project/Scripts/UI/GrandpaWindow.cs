using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Дед» (финал личной линии): решение — лечить или отпустить, потом курс лечения (дозы раз в сутки).
    /// Кнопка на экране базы видна, пока решение не принято или лечение идёт.
    /// </summary>
    public class GrandpaWindow : MonoBehaviour, IEscapeWindow
    {
        private const string Missing = "#ff8a80";
        private const string Good = "#a5d6a7";

        [SerializeField] private GrandpaController grandpa;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button treatButton;
        [SerializeField] private Text treatLabel;
        [SerializeField] private Button doseButton;
        [SerializeField] private Text doseLabel;
        [SerializeField] private Button letGoButton;
        [SerializeField] private Text letGoLabel;
        [SerializeField] private Button debugSkipButton;
        [SerializeField] private Text debugSkipLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Header("Кнопка на экране базы")]
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private QuestToast toast;

        private static readonly Color CalmColor = new Color(0.35f, 0.3f, 0.22f, 0.95f);
        private static readonly Color AlertColor = new Color(0.7f, 0.45f, 0.1f, 0.95f);

        private readonly StringBuilder builder = new StringBuilder();
        private InputAction cancelAction;
        private float nextRefresh;
        private int lastStage = -1;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();
        public string Body => bodyText != null ? bodyText.text : string.Empty;
        public string ButtonText => openLabel != null ? openLabel.text : string.Empty;
        public bool ButtonVisible => openButton != null && openButton.gameObject.activeSelf;

        private void Awake()
        {
            if (grandpa == null)
            {
                grandpa = FindAnyObjectByType<GrandpaController>();
            }
            cancelAction = new InputAction("CloseGrandpa", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (grandpa != null)
            {
                grandpa.Changed += OnChanged;
                grandpa.DoseMissed += OnDoseMissed;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (grandpa != null)
            {
                grandpa.Changed -= OnChanged;
                grandpa.DoseMissed -= OnDoseMissed;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            treatButton?.onClick.AddListener(PressTreat);
            doseButton?.onClick.AddListener(PressDose);
            letGoButton?.onClick.AddListener(PressLetGo);
            debugSkipButton?.onClick.AddListener(() => grandpa?.DebugSkipHours(24f));
            SetText(titleText, Loc.Get("ui.grandpa.title"));
            // Что значит выбор — мелко внутри кнопки (компактно), а не абзацем над ними
            SetText(treatLabel, Loc.Get("ui.grandpa.treat") + "\n<size=20>" + Loc.Get("ui.grandpa.treat_hint") + "</size>");
            SetText(letGoLabel, Loc.Get("ui.grandpa.let_go") + "\n<size=20>" + Loc.Get("ui.grandpa.let_go_hint") + "</size>");
            SetText(debugSkipLabel, Loc.Get("ui.grandpa.debug_skip"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            lastStage = grandpa != null ? grandpa.Stage : -1;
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
                nextRefresh = Time.unscaledTime + 0.5f;
                Refresh();
            }
        }

        public void Open()
        {
            if (root == null)
            {
                return;
            }
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        public void PressTreat()
        {
            grandpa?.StartTreatment();
            Refresh();
        }

        public void PressDose()
        {
            grandpa?.GiveDose();
            Refresh();
        }

        public void PressLetGo()
        {
            if (grandpa == null)
            {
                return;
            }
            grandpa.LetGo();
            Close(); // запись в дневнике откроется сама (скрытое задание выполнено → получить награду)
        }

        private void OnChanged()
        {
            int stage = grandpa != null ? grandpa.Stage : -1;
            if (stage != lastStage)
            {
                if (stage == GrandpaState.Choice && lastStage >= 0)
                {
                    toast?.Show(Loc.Get("ui.grandpa.toast_choice"), Open);
                }
                else if (stage == GrandpaState.Lost)
                {
                    toast?.Show(Loc.Get("ui.grandpa.toast_lost"), null);
                }
                else if (stage == GrandpaState.Cured)
                {
                    toast?.Show(Loc.Get("ui.grandpa.toast_cured"), null);
                }
                lastStage = stage;
            }
            Refresh();
        }

        private void OnDoseMissed(int misses) =>
            toast?.Show(Loc.Format("ui.grandpa.toast_missed", misses, grandpa != null ? grandpa.MaxMisses : 2), Open);

        private void Refresh()
        {
            if (grandpa == null || GameSession.Instance == null)
            {
                return;
            }
            bool story = grandpa.IsOpenStory;
            if (openButton != null)
            {
                if (openButton.gameObject.activeSelf != story)
                {
                    openButton.gameObject.SetActive(story);
                }
                if (story)
                {
                    bool due = grandpa.AwaitsChoice || grandpa.SecondsToDose <= 0f;
                    SetText(openLabel, grandpa.AwaitsChoice
                        ? Loc.Get("ui.grandpa.button_choice")
                        : due
                            ? Loc.Get("ui.grandpa.button_due")
                            : Loc.Format("ui.grandpa.button_wait", Duration(grandpa.SecondsToDose)));
                    openButton.image.color = due ? AlertColor : CalmColor;
                }
            }
            if (!IsOpen)
            {
                return;
            }
            if (!story)
            {
                Close();
                return;
            }

            builder.Clear();
            if (grandpa.AwaitsChoice)
            {
                builder.Append(Loc.Get("ui.grandpa.choice_text"));
                builder.Append("\n\n");
                builder.Append(Loc.Get("ui.grandpa.treat_needs"));
                builder.Append('\n');
                AppendRequirement(grandpa.HasInfirmary, Loc.Get("ui.grandpa.need_infirmary"));
                ItemData serum = grandpa.NextDoseItem;
                AppendItem(serum, 1);
                builder.Append('\n');
                builder.Append(Loc.Format("ui.grandpa.treat_course", grandpa.DosesNeeded, grandpa.MaxMisses));
            }
            else
            {
                builder.Append(Loc.Format("ui.grandpa.treatment", grandpa.Doses, grandpa.DosesNeeded));
                builder.Append('\n');
                if (grandpa.Misses > 0)
                {
                    builder.Append($"<color={Missing}>")
                        .Append(Loc.Format("ui.grandpa.misses", grandpa.Misses, grandpa.MaxMisses))
                        .Append("</color>\n");
                }
                if (grandpa.SecondsToDose > 0f)
                {
                    builder.Append(Loc.Format("ui.grandpa.next_dose", Duration(grandpa.SecondsToDose))).Append('\n');
                }
                else
                {
                    builder.Append(Loc.Format("ui.grandpa.dose_due", Duration(grandpa.SecondsToMiss))).Append('\n');
                }
                AppendRequirement(grandpa.HasInfirmary, Loc.Get("ui.grandpa.need_infirmary"));
                AppendItem(grandpa.NextDoseItem, 1);
            }
            SetText(bodyText, builder.ToString());

            Show(treatButton, grandpa.AwaitsChoice);
            if (treatButton != null)
            {
                treatButton.interactable = grandpa.CanTreat;
            }
            Show(doseButton, grandpa.IsTreating);
            if (doseButton != null && grandpa.IsTreating)
            {
                doseButton.interactable = grandpa.CanGiveDose() == GrandpaController.DoseCheck.Ok;
                ItemData item = grandpa.NextDoseItem;
                SetText(doseLabel, Loc.Format("ui.grandpa.dose", item != null ? Loc.Get(item.nameKey) : "?"));
            }
            Show(debugSkipButton, Debug.isDebugBuild && grandpa.IsTreating);
        }

        private void AppendRequirement(bool met, string text)
        {
            builder.Append(met ? $"<color={Good}>✔ " : $"<color={Missing}>✘ ").Append(text).Append("</color>\n");
        }

        private void AppendItem(ItemData item, int count)
        {
            if (item == null)
            {
                return;
            }
            int have = GameSession.Instance.CountInStash(item);
            AppendRequirement(have >= count, Loc.Format("ui.grandpa.need_item", Loc.Get(item.nameKey), have, count));
        }

        private static string Duration(float seconds) => UiFormat.Time(seconds);

        private static void Show(Button button, bool visible)
        {
            if (button != null && button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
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
        public void SetupInEditor(GrandpaController controller, GameObject window, Text title, Text body,
            Button treat, Text treatText, Button dose, Text doseText, Button letGo, Text letGoText,
            Button debugSkip, Text debugSkipText, Button close, Text closeText,
            Button open, Text openText, QuestToast questToast)
        {
            grandpa = controller;
            root = window;
            titleText = title;
            bodyText = body;
            treatButton = treat;
            treatLabel = treatText;
            doseButton = dose;
            doseLabel = doseText;
            letGoButton = letGo;
            letGoLabel = letGoText;
            debugSkipButton = debugSkip;
            debugSkipLabel = debugSkipText;
            closeButton = close;
            closeLabel = closeText;
            openButton = open;
            openLabel = openText;
            toast = questToast;
        }
#endif
    }
}
