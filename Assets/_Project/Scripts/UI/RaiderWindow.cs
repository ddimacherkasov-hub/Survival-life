using System.Collections.Generic;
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
    /// Рейдеры на базе (этап 9.1): кнопка справа («Рейдеры: присматриваются» / «Гонец у ворот!» / «Налёт через …»),
    /// окно — что с бандой, а когда у ворот гонец — его требование и ответы: отдать дань, поторговаться (шанс по
    /// смекалке), отказать, застрелить. Плашка при приходе гонца, итог разговора — плашкой.
    /// </summary>
    public class RaiderWindow : MonoBehaviour
    {
        private const string Missing = "#ff8a80";

        [SerializeField] private RaiderController raiders;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button payButton;
        [SerializeField] private Text payLabel;
        [SerializeField] private Button haggleButton;
        [SerializeField] private Text haggleLabel;
        [SerializeField] private Button refuseButton;
        [SerializeField] private Text refuseLabel;
        [SerializeField] private Button shootButton;
        [SerializeField] private Text shootLabel;
        [SerializeField] private Button debugThreatButton;
        [SerializeField] private Text debugThreatLabel;
        [SerializeField] private Button debugEnvoyButton;
        [SerializeField] private Text debugEnvoyLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Header("Кнопка на экране базы")]
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private QuestToast toast;

        private static readonly Color CalmColor = new Color(0.32f, 0.3f, 0.28f, 0.95f);
        private static readonly Color WatchColor = new Color(0.7f, 0.45f, 0.15f, 0.95f);
        private static readonly Color AngryColor = new Color(0.6f, 0.18f, 0.12f, 0.95f);
        private static readonly Color AlertColor = new Color(0.85f, 0.15f, 0.1f, 0.95f);

        private readonly StringBuilder builder = new StringBuilder();
        private InputAction cancelAction;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;
        /// <summary>Текст окна (для тестов).</summary>
        public string Body => bodyText != null ? bodyText.text : string.Empty;
        /// <summary>Надпись кнопки на экране (для тестов).</summary>
        public string ButtonText => openLabel != null ? openLabel.text : string.Empty;
        public bool ButtonVisible => openButton != null && openButton.gameObject.activeSelf;

        private void Awake()
        {
            if (raiders == null)
            {
                raiders = FindAnyObjectByType<RaiderController>();
            }
            cancelAction = new InputAction("CloseRaiders", InputActionType.Button, "<Keyboard>/escape");
            cancelAction.AddBinding("<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (raiders != null)
            {
                raiders.Changed += Refresh;
                raiders.EnvoyArrived += OnEnvoyArrived;
                raiders.Answered += OnAnswered;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (raiders != null)
            {
                raiders.Changed -= Refresh;
                raiders.EnvoyArrived -= OnEnvoyArrived;
                raiders.Answered -= OnAnswered;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            payButton?.onClick.AddListener(PressPay);
            haggleButton?.onClick.AddListener(PressHaggle);
            refuseButton?.onClick.AddListener(PressRefuse);
            shootButton?.onClick.AddListener(PressShoot);
            debugThreatButton?.onClick.AddListener(() => raiders?.DebugAddThreat(20f));
            debugEnvoyButton?.onClick.AddListener(() => raiders?.DebugEnvoyNow());
            SetText(titleText, Loc.Get("ui.raiders.title"));
            SetText(refuseLabel, Loc.Get("ui.raiders.refuse"));
            SetText(shootLabel, Loc.Get("ui.raiders.shoot"));
            SetText(debugThreatLabel, Loc.Get("ui.raiders.debug_threat"));
            SetText(debugEnvoyLabel, Loc.Get("ui.raiders.debug_envoy"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            if (root != null)
            {
                root.SetActive(false);
            }
            UpdateOpenButton();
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
                nextRefresh = Time.unscaledTime + 1f;
                UpdateOpenButton();
                if (IsOpen)
                {
                    Refresh();
                }
            }
        }

        private void OnEnvoyArrived()
        {
            UpdateOpenButton();
            toast?.Show(Loc.Format("ui.raiders.toast_envoy", UiFormat.Time(raiders.SecondsToAnswer)), Open);
        }

        private void OnAnswered(RaiderController.Answer answer)
        {
            string key = answer switch
            {
                RaiderController.Answer.Paid => "ui.raiders.toast_paid",
                RaiderController.Answer.HaggleWon => "ui.raiders.toast_haggle_won",
                RaiderController.Answer.HaggleLost => "ui.raiders.toast_haggle_lost",
                RaiderController.Answer.Shot => "ui.raiders.toast_shot",
                RaiderController.Answer.Ignored => "ui.raiders.toast_ignored",
                _ => "ui.raiders.toast_refused",
            };
            toast?.Show(Loc.Format(key, UiFormat.Time(raiders.SecondsToRaid)), Open);
            if (answer != RaiderController.Answer.HaggleWon && answer != RaiderController.Answer.Ignored)
            {
                Close();
            }
        }

        private void UpdateOpenButton()
        {
            if (raiders == null || openButton == null)
            {
                return;
            }
            bool active = raiders.IsActive;
            if (openButton.gameObject.activeSelf != active)
            {
                openButton.gameObject.SetActive(active);
            }
            if (!active)
            {
                return;
            }
            string label;
            Color color;
            if (raiders.EnvoyHere)
            {
                label = Loc.Get("ui.raiders.button_envoy");
                color = AlertColor;
            }
            else if (raiders.RaidPending)
            {
                label = Loc.Format("ui.raiders.button_raid", UiFormat.Time(raiders.SecondsToRaid));
                color = AlertColor;
            }
            else if (raiders.IsPaused)
            {
                label = Loc.Get("ui.raiders.button_paused");
                color = CalmColor;
            }
            else
            {
                RaiderController.Mood mood = raiders.CurrentMood;
                label = Loc.Format("ui.raiders.button", Loc.Get("ui.raiders.mood." + mood.ToString().ToLowerInvariant()));
                color = mood == RaiderController.Mood.Angry ? AngryColor
                    : mood == RaiderController.Mood.Watching ? WatchColor : CalmColor;
            }
            SetText(openLabel, label);
            if (openButton.image != null)
            {
                openButton.image.color = color;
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

        private void Refresh()
        {
            UpdateOpenButton();
            if (!IsOpen || raiders == null)
            {
                return;
            }
            bool envoy = raiders.EnvoyHere;
            SetActive(payButton, envoy);
            SetActive(haggleButton, envoy);
            SetActive(refuseButton, envoy);
            SetActive(shootButton, envoy);
            SetText(bodyText, envoy ? EnvoyText() : StatusText());
            if (!envoy)
            {
                return;
            }
            bool canPay = raiders.CanPay;
            payButton.interactable = canPay;
            SetText(payLabel, Loc.Get(canPay ? "ui.raiders.pay" : "ui.raiders.pay_not_enough"));
            haggleButton.interactable = raiders.CanHaggle;
            SetText(haggleLabel, raiders.CanHaggle
                ? Loc.Format("ui.raiders.haggle", Mathf.RoundToInt(raiders.HaggleChance * 100f))
                : Loc.Get("ui.raiders.haggled"));
        }

        private string StatusText()
        {
            builder.Clear();
            if (!raiders.IsActive)
            {
                return Loc.Get("ui.raiders.inactive");
            }
            if (raiders.IsPaused)
            {
                builder.Append(Loc.Format("ui.raiders.paused", UiFormat.Time(raiders.SecondsOfPause)));
            }
            else
            {
                string mood = raiders.CurrentMood.ToString().ToLowerInvariant();
                builder.Append(Loc.Get("ui.raiders.status." + mood));
                if (raiders.RichStash)
                {
                    builder.Append('\n').Append(Loc.Get("ui.raiders.rich"));
                }
                if (GameSession.Instance.Camp.broadcastOn)
                {
                    builder.Append('\n').Append(Loc.Get("ui.raiders.radio"));
                }
            }
            if (raiders.RaidPending)
            {
                builder.Append("\n\n").Append(UiFormat.Warning(Loc.Format("ui.raiders.raid_pending",
                    UiFormat.Time(raiders.SecondsToRaid))));
            }
            builder.Append("\n\n<size=22>").Append(Loc.Get("ui.raiders.hint")).Append("</size>");
            return builder.ToString();
        }

        private string EnvoyText()
        {
            builder.Clear();
            builder.Append(Loc.Get(raiders.Haggled ? "ui.raiders.envoy_speech_haggled" : "ui.raiders.envoy_speech"));
            builder.Append("\n\n<b>").Append(Loc.Get("ui.raiders.tribute")).Append("</b> ");
            bool first = true;
            foreach (ItemStack stack in raiders.Tribute)
            {
                if (!first)
                {
                    builder.Append(", ");
                }
                first = false;
                bool enough = GameSession.Instance.CountInStash(stack.item) >= stack.count;
                if (!enough)
                {
                    builder.Append("<color=").Append(Missing).Append('>');
                }
                builder.Append(Loc.Get(stack.item.nameKey)).Append(' ').Append(stack.count);
                if (!enough)
                {
                    builder.Append("</color>");
                }
            }
            builder.Append("\n").Append(Loc.Format("ui.raiders.answer_left", UiFormat.Time(raiders.SecondsToAnswer)));
            if (raiders.CanHaggle)
            {
                SurvivorState best = raiders.BestHaggler;
                builder.Append("\n<size=22>").Append(best != null
                    ? Loc.Format("ui.raiders.haggle_who", best.name, best.GetStat(SurvivorStat.Wits))
                    : Loc.Get("ui.raiders.haggle_hero")).Append("</size>");
            }
            builder.Append("\n<size=22>").Append(Loc.Get("ui.raiders.refuse_hint")).Append("</size>");
            return builder.ToString();
        }

        // ---------- Ответы (для тестов тоже) ----------

        public void PressPay() => raiders?.Pay();
        public void PressHaggle() => raiders?.Haggle();
        public void PressRefuse() => raiders?.Refuse();
        public void PressShoot() => raiders?.ShootEnvoy();

        private static void SetActive(Button button, bool active)
        {
            if (button != null && button.gameObject.activeSelf != active)
            {
                button.gameObject.SetActive(active);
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
        public void SetupInEditor(RaiderController controller, GameObject window, Text title, Text body,
            Button pay, Text payText, Button haggle, Text haggleText, Button refuse, Text refuseText,
            Button shoot, Text shootText, Button debugThreat, Text debugThreatText, Button debugEnvoy, Text debugEnvoyText,
            Button close, Text closeText, Button open, Text openText, QuestToast questToast)
        {
            raiders = controller;
            root = window;
            titleText = title;
            bodyText = body;
            payButton = pay;
            payLabel = payText;
            haggleButton = haggle;
            haggleLabel = haggleText;
            refuseButton = refuse;
            refuseLabel = refuseText;
            shootButton = shoot;
            shootLabel = shootText;
            debugThreatButton = debugThreat;
            debugThreatLabel = debugThreatText;
            debugEnvoyButton = debugEnvoy;
            debugEnvoyLabel = debugEnvoyText;
            closeButton = close;
            closeLabel = closeText;
            openButton = open;
            openLabel = openText;
            toast = questToast;
        }
#endif
    }
}
