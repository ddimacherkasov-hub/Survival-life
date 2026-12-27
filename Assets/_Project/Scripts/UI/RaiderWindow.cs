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
    /// После налёта (9.2) окно само открывается с отчётом; «Закрыть» — отчёт прочитан.
    /// </summary>
    public class RaiderWindow : MonoBehaviour, IEscapeWindow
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
        [SerializeField] private Button debugRaidButton;
        [SerializeField] private Text debugRaidLabel;
        [SerializeField] private Button debugCampButton;
        [SerializeField] private Text debugCampLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Header("Чёрный рынок (9.6)")]
        [SerializeField] private Button[] marketButtons = new Button[0];
        [SerializeField] private Text[] marketLabels = new Text[0];
        [SerializeField] private Button debugMarketButton;
        [SerializeField] private Text debugMarketLabel;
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

        void IEscapeWindow.Escape() => Close();

        private AwayWindow away;
        private NightAttackHud nightHud;
        /// <summary>Текст окна (для тестов).</summary>
        public string Body => bodyText != null ? bodyText.text : string.Empty;
        /// <summary>Надпись кнопки на экране (для тестов).</summary>
        public string ButtonText => openLabel != null ? openLabel.text : string.Empty;
        public bool ButtonVisible => openButton != null && openButton.gameObject.activeSelf;
        /// <summary>Заголовок окна (для тестов).</summary>
        public string Title => titleText != null ? titleText.text : string.Empty;

        private void Awake()
        {
            if (raiders == null)
            {
                raiders = FindAnyObjectByType<RaiderController>();
            }
            cancelAction = new InputAction("CloseRaiders", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (raiders != null)
            {
                raiders.Changed += Refresh;
                raiders.EnvoyArrived += OnEnvoyArrived;
                raiders.Answered += OnAnswered;
                raiders.CampFound += OnCampFound;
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
                raiders.CampFound -= OnCampFound;
            }
        }

        private void OnCampFound(string scout) => toast?.Show(Loc.Format("ui.raiders.toast_camp_found", scout), Open);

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
            debugRaidButton?.onClick.AddListener(() => raiders?.DebugRaidNow());
            debugCampButton?.onClick.AddListener(() => raiders?.DebugFindCamp());
            debugMarketButton?.onClick.AddListener(() => raiders?.DebugMarketNow());
            for (int i = 0; i < marketButtons.Length; i++)
            {
                int index = i;
                marketButtons[i]?.onClick.AddListener(() => PressMarket(index));
            }
            SetText(titleText, Loc.Get("ui.raiders.title"));
            SetText(refuseLabel, Loc.Get("ui.raiders.refuse"));
            SetText(shootLabel, Loc.Get("ui.raiders.shoot"));
            SetText(debugThreatLabel, Loc.Get("ui.raiders.debug_threat"));
            SetText(debugEnvoyLabel, Loc.Get("ui.raiders.debug_envoy"));
            SetText(debugRaidLabel, Loc.Get("ui.raiders.debug_raid"));
            SetText(debugCampLabel, Loc.Get("ui.raiders.debug_camp"));
            SetText(debugMarketLabel, Loc.Get("ui.raiders.debug_market"));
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
                // Отчёт о налёте — сразу, но по очереди: не поверх сводки «Пока тебя не было» и отчёта орды
                away ??= FindAnyObjectByType<AwayWindow>();
                nightHud ??= FindAnyObjectByType<NightAttackHud>();
                bool busy = away != null && away.IsOpen || nightHud != null && nightHud.ReportOpen;
                if (raiders != null && raiders.HasReport && !IsOpen && !busy)
                {
                    Open();
                }
                if (IsOpen)
                {
                    Refresh();
                }
            }
        }

        private void OnEnvoyArrived()
        {
            UpdateOpenButton();
            toast?.Show(Loc.Format(raiders.IsMarket ? "ui.raiders.toast_market" : "ui.raiders.toast_envoy",
                UiFormat.Time(raiders.SecondsToAnswer)), Open);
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
                RaiderController.Answer.MarketLeft => "ui.raiders.toast_market_left",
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
                label = Loc.Get(raiders.IsMarket ? "ui.raiders.button_market" : "ui.raiders.button_envoy");
                color = AlertColor;
            }
            else if (raiders.RaidPending)
            {
                label = raiders.IsBattle ? Loc.Get("ui.raiders.button_battle")
                    : Loc.Format("ui.raiders.button_raid", UiFormat.Time(raiders.SecondsToRaid));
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
            if (raiders != null && raiders.HasReport)
            {
                raiders.DismissReport();
            }
        }

        private void Refresh()
        {
            UpdateOpenButton();
            if (!IsOpen || raiders == null)
            {
                return;
            }
            bool report = raiders.HasReport;
            bool envoy = raiders.EnvoyHere && !report;
            bool market = envoy && raiders.IsMarket;
            SetText(titleText, report ? raiders.ReportTitle(raiders.Report)
                : Loc.Get(market ? "ui.raiders.market_title" : "ui.raiders.title"));
            if (titleText != null)
            {
                titleText.color = report && !raiders.Report.breach ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.45f);
            }
            bool debug = Debug.isDebugBuild && !report; // отладка: в обычной сборке кнопок нет
            SetActive(debugThreatButton, debug && !market);
            SetActive(debugEnvoyButton, debug && !market);
            SetActive(debugRaidButton, debug && !market);
            SetActive(debugCampButton, debug && !market && raiders.IsActive && !raiders.CampIsFound);
            SetActive(debugMarketButton, debug && !envoy && raiders.IsActive);
            SetText(closeLabel, Loc.Get(report ? "ui.attack.report_ok" : "ui.common.close"));
            SetActive(payButton, envoy && !market);
            SetActive(haggleButton, envoy && !market);
            SetActive(refuseButton, envoy);
            SetActive(shootButton, envoy);
            SetText(refuseLabel, market ? Loc.Get("ui.raiders.market_leave")
                : Loc.Get("ui.raiders.refuse") + "\n<size=20>" + Loc.Get("ui.raiders.refuse_note") + "</size>");
            RefreshMarket(market);
            SetText(bodyText, report ? raiders.ReportText(raiders.Report)
                : market ? MarketText() : envoy ? EnvoyText() : StatusText());
            if (!envoy || market)
            {
                return;
            }
            bool canPay = raiders.CanPay;
            payButton.interactable = canPay;
            SetText(payLabel, Loc.Get(canPay ? "ui.raiders.pay" : "ui.raiders.pay_not_enough"));
            haggleButton.interactable = raiders.CanHaggle;
            SurvivorState haggler = raiders.BestHaggler;
            string haggleNote = haggler != null
                ? Loc.Format("ui.raiders.haggle_note", haggler.DisplayName, haggler.GetStat(SurvivorStat.Wits))
                : Loc.Get("ui.raiders.haggle_note_hero");
            SetText(haggleLabel, raiders.CanHaggle
                ? Loc.Format("ui.raiders.haggle", Mathf.RoundToInt(raiders.HaggleChance * 100f)) + "\n<size=20>" + haggleNote + "</size>"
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
                int strength = raiders.ExpectedStrength, fire = raiders.RaidFirePower;
                string line = Loc.Format(raiders.IsBattle ? "ui.raiders.raid_battle" : "ui.raiders.raid_pending",
                    UiFormat.Time(raiders.SecondsToRaid), strength, fire);
                if (fire < strength)
                {
                    line += " " + Loc.Get("ui.raiders.raid_weak");
                }
                builder.Append("\n\n").Append(UiFormat.Warning(line));
            }
            builder.Append("\n\n").Append(Loc.Get(raiders.CampIsFound ? "ui.raiders.camp_found" : "ui.raiders.camp_unknown"));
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
            // Кто торгуется и чем грозит отказ — внутри кнопок «Поторговаться» / «Отказать»
            return builder.ToString();
        }

        // ---------- Чёрный рынок (9.6) ----------

        private void RefreshMarket(bool market)
        {
            for (int i = 0; i < marketButtons.Length; i++)
            {
                Button button = marketButtons[i];
                TraderBarter lot = market ? raiders.MarketLot(i) : null;
                SetActive(button, lot != null);
                if (lot == null || button == null)
                {
                    continue;
                }
                TradeCheck check = raiders.CanBuyMarket(i);
                button.interactable = check == TradeCheck.Ok;
                builder.Clear();
                builder.Append("<b>").Append(lot.get.count).Append(' ').Append(UiFormat.ItemName(lot.get.item)).Append("</b>");
                if (lot.get.item.category == ItemCategory.WeaponFragment)
                {
                    builder.Append(' ').Append(Loc.Format("ui.raiders.market_have", GameSession.Instance.CountInStash(lot.get.item)));
                }
                builder.Append("\n<size=20>");
                builder.Append(check switch
                {
                    TradeCheck.SoldOut => Loc.Get("ui.raiders.market_sold"),
                    TradeCheck.StashFull => UiFormat.NoPlace(lot.get.item),
                    _ => "← " + UiFormat.Cost(lot.give, GameSession.Instance, true),
                });
                builder.Append("</size>");
                Text label = i < marketLabels.Length ? marketLabels[i] : null;
                ItemIcon.Beside(label, lot.get.item, 52f);
                SetText(label, builder.ToString());
            }
        }

        private string MarketText()
        {
            builder.Clear();
            builder.Append(Loc.Get("ui.raiders.market_speech"));
            builder.Append("\n").Append(Loc.Format("ui.raiders.market_left", UiFormat.Time(raiders.SecondsToAnswer)));
            builder.Append("\n<size=22>").Append(Loc.Get("ui.raiders.market_hint")).Append("</size>");
            return builder.ToString();
        }

        /// <summary>Купить лот чёрного рынка (для тестов тоже).</summary>
        public void PressMarket(int index)
        {
            TraderBarter lot = raiders != null ? raiders.MarketLot(index) : null;
            if (lot != null && raiders.BuyMarket(index))
            {
                toast?.Show(Loc.Format("ui.raiders.toast_market_bought", Loc.Get(lot.get.item.nameKey), lot.get.count), Open);
            }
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
            Button debugRaid, Text debugRaidText, Button close, Text closeText, Button open, Text openText, QuestToast questToast)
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
            debugRaidButton = debugRaid;
            debugRaidLabel = debugRaidText;
            closeButton = close;
            closeLabel = closeText;
            openButton = open;
            openLabel = openText;
            toast = questToast;
        }

        public void SetupMarketInEditor(Button[] lots, Text[] lotTexts, Button debugMarket, Text debugMarketText)
        {
            marketButtons = lots;
            marketLabels = lotTexts;
            debugMarketButton = debugMarket;
            debugMarketLabel = debugMarketText;
        }

        public void SetupCampDebugInEditor(Button debugCamp, Text debugCampText)
        {
            debugCampButton = debugCamp;
            debugCampLabel = debugCampText;
        }
#endif
    }
}
