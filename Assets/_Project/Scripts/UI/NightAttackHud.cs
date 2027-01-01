using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Предупреждение под часами: «Ночью — нападение орды через 6:30: сила ~12, огонь лагеря 8».
    /// Орда у ворот — отсчёт до боя и кнопки «К бою» и «Пополнить» (26.12).
    /// Красное, если огня меньше силы (стенам придётся принять удар). И окно отчёта утром (NightReportWindow).
    /// </summary>
    public class NightAttackHud : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private NightAttackController attacks;
        [SerializeField] private CampController camp;
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private GameObject root;
        [SerializeField] private Text label;
        [Header("Отчёт утром")]
        [SerializeField] private GameObject reportRoot;
        [SerializeField] private Text reportTitle;
        [SerializeField] private Text reportText;
        [SerializeField] private Button reportOk;
        [SerializeField] private Text reportOkLabel;

        private float nextRefresh;
        private Button fightButton;
        private Button refillButton;
        private RectTransform prepRow;

        public bool ReportOpen => reportRoot != null && reportRoot.activeSelf;

        /// <summary>Кнопки сборов, пока они на экране (для обучения).</summary>
        public RectTransform FightButton => Shown(fightButton);
        public RectTransform RefillButton => Shown(refillButton);

        /// <summary>
        /// «Пополнить» справа от «К бою!»: рядом с ней свободно, и стрелка обучения ничего не закрывает (под кнопками — «Задания»).
        /// </summary>
        public void RefillOnRight(bool right)
        {
            if (refillButton != null && right != refillButton.transform.GetSiblingIndex() > fightButton.transform.GetSiblingIndex())
            {
                (right ? refillButton : fightButton).transform.SetAsLastSibling();
            }
        }

        private static RectTransform Shown(Button button) =>
            button != null && button.gameObject.activeInHierarchy ? (RectTransform)button.transform : null;

        bool IEscapeWindow.IsOpen => ReportOpen;

        void IEscapeWindow.Escape() => CloseReport();

        private AwayWindow away;
        private RaiderWindow raiderWindow;

        private void Start()
        {
            if (reportOk != null)
            {
                reportOk.onClick.AddListener(CloseReport);
            }
            if (reportOkLabel != null)
            {
                reportOkLabel.text = Loc.Get("ui.attack.report_ok");
            }
            if (reportRoot != null)
            {
                reportRoot.SetActive(false);
            }
            if (root != null)
            {
                root.transform.SetSiblingIndex(transform.GetSiblingIndex() + 1); // под окнами, а не поверх
            }
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            if (attacks == null)
            {
                return;
            }
            bool prep = attacks.Phase == NightPhase.Prep;
            bool warn = attacks.WarningActive || prep;
            if (root != null)
            {
                root.SetActive(warn);
            }
            ShowPrep(prep);
            if (warn && label != null)
            {
                int strength = attacks.ExpectedStrength;
                int fire = camp != null ? camp.NightFirePower : 0;
                int traps = camp != null ? camp.TrapsPower + camp.MinesPower : 0; // ловушки и минное поле
                string text = Loc.Format("ui.attack.warning", UiFormat.Time(attacks.SecondsToAttack), strength, fire);
                if (traps > 0)
                {
                    text += " " + Loc.Format("ui.attack.warning_traps", traps);
                }
                if (attacks.RadioWarns)
                {
                    text += ". " + Loc.Format("ui.attack.warning_side", Loc.Get("ui.mines.from" + attacks.ComingSide));
                }
                fire += traps; // ловушки тоже сдерживают орду
                if (attacks.RadioBonus > 0)
                {
                    text += " " + Loc.Format("ui.attack.warning_radio", attacks.RadioBonus);
                }
                // Раненый охранник не выходит на пост — огонь ниже, видно почему (плейтест 18.12)
                int injured = 0;
                if (GameSession.Instance != null)
                {
                    foreach (SurvivorState survivor in GameSession.Instance.Camp.survivors)
                    {
                        if (survivor != null && survivor.IsGuard && survivor.IsInjuredNow)
                        {
                            injured++;
                        }
                    }
                }
                if (injured > 0)
                {
                    text += " " + Loc.Format("ui.attack.warning_injured", injured);
                }
                if (attacks.IsGentle)
                {
                    label.text = text + ". " + Loc.Get("ui.attack.warning_gentle"); // разведчики не прорвутся
                }
                else
                {
                    label.text = fire < strength ? UiFormat.Warning(text + ". " + Loc.Get("ui.attack.warning_weak")) : text;
                }
                if (prep)
                {
                    label.text = UiFormat.Warning(Loc.Format("ui.attack.prep", UiFormat.Time(attacks.PrepLeft))) + "\n" +
                                 Loc.Format(attacks.IsGentle ? "ui.attack.prep_gentle" : "ui.attack.prep_hint", strength, fire);
                    if (NightAttackController.EarlySeconds > 0f)
                    {
                        label.text += "\n" + Loc.Format("ui.attack.prep_light", UiFormat.Time(NightAttackController.EarlySeconds));
                    }
                    if (attacks.RadioWarns)
                    {
                        label.text += "\n" + UiFormat.Warning(Loc.Format("ui.attack.warning_side", Loc.Get("ui.mines.from" + attacks.ComingSide)));
                    }
                }
            }
            // Отчёт — утром
            bool night = dayCycle != null && dayCycle.IsNight;
            // Очередь окон: не поверх сводки «Пока тебя не было» и окна рейдеров
            away ??= FindAnyObjectByType<AwayWindow>();
            raiderWindow ??= FindAnyObjectByType<RaiderWindow>();
            bool busy = away != null && away.IsOpen || raiderWindow != null && raiderWindow.IsOpen;
            // После боя с Вилли — сразу, старый посчитанный (сохранение до версии 42) — утром
            if (attacks.HasReport && (!night || attacks.Report.live) && !attacks.HoldsHero && !ReportOpen && !busy)
            {
                ShowReport();
            }
        }

        /// <summary>Кнопки под отсчётом: начать раньше и добрать рюкзак со склада.</summary>
        private void ShowPrep(bool prep)
        {
            if (fightButton == null)
            {
                if (!prep || root == null)
                {
                    return;
                }
                // Оба в один ряд: ниже — строка цели и кнопки базы
                var row = new GameObject("PrepRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(root.transform, false);
                prepRow = (RectTransform)row.transform;
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = 10f;
                layout.padding = new RectOffset(0, 0, 12, 0); // рамка обучения вокруг кнопки не ложится на строку выше
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                refillButton = PrepButton("Refill", "ui.pack.refill", MenuUi.ButtonColor, () =>
                {
                    GameSession.Instance.Refill();
                    Refresh();
                });
                fightButton = PrepButton("Fight", "ui.attack.fight", MenuUi.AccentColor, attacks.StartBattle);
            }
            prepRow.gameObject.SetActive(prep);
            refillButton.gameObject.SetActive(GameSession.Instance.CanRefill);
        }

        private Button PrepButton(string name, string key, Color color, UnityEngine.Events.UnityAction onClick)
        {
            Button button = MenuUi.Button(prepRow, name, Loc.Get(key), Vector2.zero, new Vector2(230f, 60f), onClick, color, 28);
            LayoutElement size = button.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 60f;
            size.flexibleWidth = 1f;
            return button;
        }

        private void ShowReport()
        {
            if (reportRoot == null)
            {
                return;
            }
            NightAttackReport report = attacks.Report;
            reportTitle.text = attacks.ReportTitle(report);
            reportTitle.color = NightAttackController.IsHardHold(report) ? new Color(1f, 0.82f, 0.4f) // жёлтым: с трудом, но отогнали
                : report.breach ? new Color(1f, 0.55f, 0.5f) : new Color(0.6f, 1f, 0.6f);
            reportText.text = attacks.ReportText(report);
            reportRoot.SetActive(true);
            reportRoot.transform.SetAsLastSibling();
        }

        public void CloseReport()
        {
            if (reportRoot != null)
            {
                reportRoot.SetActive(false);
            }
            attacks.DismissReport();
        }

#if UNITY_EDITOR
        public void SetupInEditor(NightAttackController controller, CampController campController, DayCycle cycle,
            GameObject warningRoot, Text warningText, GameObject window, Text title, Text text, Button ok, Text okLabel)
        {
            attacks = controller;
            camp = campController;
            dayCycle = cycle;
            root = warningRoot;
            label = warningText;
            reportRoot = window;
            reportTitle = title;
            reportText = text;
            reportOk = ok;
            reportOkLabel = okLabel;
        }
#endif
    }
}
