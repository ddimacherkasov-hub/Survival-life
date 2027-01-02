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
    /// Окно торговца (этап 8.3): когда приедет / сколько ещё простоит, обмены «ресурсы → расходка» (кнопка «Обменять»,
    /// чего не хватает — красным) и два спецпредложения — оружие и броня за просмотр рекламы. Открывается кнопкой
    /// «Торговец» слева и нажатием на плашку «Приехал торговец».
    /// </summary>
    public class TraderWindow : MonoBehaviour, IEscapeWindow
    {
        private const string Missing = "#ff8a80";
        private const float WideWindow = 1240f, RowGap = 10f; // товары в две колонки: с «Причалом» и торговым постом их девять
        private const float TextPart = 0.71f; // слева товар и цена, справа — кнопка и сколько осталось

        [SerializeField] private TraderController trader;
        [SerializeField] private RewardedAds ads;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        [SerializeField] private Text barterHeader;
        [SerializeField] private Text[] barterTexts = new Text[0];
        [SerializeField] private Button[] barterButtons = new Button[0];
        [SerializeField] private Text[] barterLabels = new Text[0];
        [SerializeField] private Text specialHeader;
        [SerializeField] private Text[] specialTexts = new Text[0];
        [SerializeField] private Button[] specialButtons = new Button[0];
        [SerializeField] private Text[] specialLabels = new Text[0];
        [SerializeField] private Button debugButton;
        [SerializeField] private Text debugLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Header("Кнопка на экране базы")]
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private QuestToast toast;

        private static readonly Color AwayColor = new Color(0.4f, 0.35f, 0.25f, 0.95f);
        private static readonly Color HereColor = new Color(0.85f, 0.6f, 0.15f, 0.95f);

        private readonly StringBuilder builder = new StringBuilder();
        private readonly List<string> rowBarterIds = new List<string>();
        private InputAction cancelAction;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape()
        {
            if (ads == null || !ads.IsShowing)
            {
                Close();
            }
        }

        /// <summary>Всё видимое в окне одной строкой (для тестов).</summary>
        public string Body
        {
            get
            {
                var parts = new List<string> { statusText != null ? statusText.text : string.Empty };
                foreach (Text text in barterTexts)
                {
                    if (text != null && text.transform.parent.gameObject.activeSelf)
                    {
                        parts.Add(text.text);
                    }
                }
                foreach (Text text in specialTexts)
                {
                    if (text != null && text.transform.parent.gameObject.activeSelf)
                    {
                        parts.Add(text.text);
                    }
                }
                return string.Join(" | ", parts);
            }
        }

        private void Awake()
        {
            if (trader == null)
            {
                trader = FindAnyObjectByType<TraderController>();
            }
            if (ads == null)
            {
                ads = FindAnyObjectByType<RewardedAds>();
            }
            cancelAction = new InputAction("CloseTrader", InputActionType.Button, "<Gamepad>/buttonEast");
            PutInColumns("Barters", barterTexts, barterLabels);
            PutInColumns("Specials", specialTexts, specialLabels);
        }

        /// <summary>Строки окна — в две колонки: в одну они не помещаются на экран телефона и «Закрыть» уходит за край.</summary>
        private void PutInColumns(string title, Text[] texts, Text[] labels)
        {
            if (root == null || texts.Length == 0 || texts[0] == null)
            {
                return;
            }
            var window = (RectTransform)root.transform;
            window.sizeDelta = new Vector2(WideWindow, window.sizeDelta.y);
            var frame = root.GetComponent<LayoutGroup>();
            float inner = WideWindow - (frame != null ? frame.padding.horizontal : 0);

            Transform first = texts[0].transform.parent;
            var grid = new GameObject(title, typeof(RectTransform)).AddComponent<GridLayoutGroup>();
            grid.transform.SetParent(first.parent, false);
            grid.transform.SetSiblingIndex(first.GetSiblingIndex());
            grid.cellSize = new Vector2((inner - RowGap) * 0.5f, ((RectTransform)first).sizeDelta.y);
            grid.spacing = Vector2.one * RowGap;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            for (int i = 0; i < texts.Length; i++)
            {
                texts[i].transform.parent.SetParent(grid.transform, false);
                RectTransform text = texts[i].rectTransform;
                text.anchorMax = new Vector2(TextPart, text.anchorMax.y);
                text.offsetMax = new Vector2(0f, text.offsetMax.y);
                RectTransform label = labels[i].rectTransform;
                label.anchorMin = new Vector2(TextPart, 0f);
            }
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (trader != null)
            {
                trader.Changed += Refresh;
                trader.Arrived += OnArrived;
                trader.HeroAtVan += Open;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (trader != null)
            {
                trader.Changed -= Refresh;
                trader.Arrived -= OnArrived;
                trader.HeroAtVan -= Open;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            if (openButton != null)
            {
                openButton.onClick.AddListener(Open);
            }
            closeButton?.onClick.AddListener(Close);
            if (debugButton != null)
            {
                debugButton.gameObject.SetActive(Debug.isDebugBuild);
                debugButton.onClick.AddListener(() => trader?.DebugArriveNow());
            }
            for (int i = 0; i < barterButtons.Length; i++)
            {
                int index = i;
                barterButtons[i]?.onClick.AddListener(() => PressBarter(index));
            }
            for (int i = 0; i < specialButtons.Length; i++)
            {
                int index = i;
                specialButtons[i]?.onClick.AddListener(() => PressSpecial(index));
            }
            SetText(titleText, Loc.Get("ui.trader.title"));
            SetText(barterHeader, Loc.Get("ui.trader.barter_header"));
            SetText(specialHeader, Loc.Get("ui.trader.special_header"));
            SetText(debugLabel, Loc.Get("ui.trader.debug_arrive"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            if (root != null)
            {
                root.SetActive(false);
            }
            UpdateOpenButton();
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame() && (ads == null || !ads.IsShowing))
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

        private void OnArrived()
        {
            UpdateOpenButton();
            if (toast != null)
            {
                toast.Show(Loc.Format("ui.trader.toast_arrived", UiFormat.Time(trader.SecondsToLeave)), Open);
            }
        }

        private void UpdateOpenButton()
        {
            if (trader == null)
            {
                return;
            }
            bool here = trader.IsHere;
            SetText(openLabel, Loc.Get(here ? "ui.trader.button_here" : "ui.trader.button"));
            if (openButton != null && openButton.image != null)
            {
                openButton.image.color = here ? HereColor : AwayColor;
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
            if (!IsOpen || trader == null)
            {
                return;
            }
            bool here = trader.IsHere;
            SetText(statusText, here
                ? Loc.Format(trader.InBunker ? "ui.trader.here_bunker" : "ui.trader.here", UiFormat.Time(trader.SecondsToLeave))
                : Loc.Format("ui.trader.away", UiFormat.Time(trader.SecondsToArrival)));
            if (barterHeader != null)
            {
                barterHeader.gameObject.SetActive(here);
            }
            if (specialHeader != null)
            {
                specialHeader.gameObject.SetActive(here && trader.SpecialCount > 0);
            }

            List<(TraderBarter barter, int left)> barters = trader.Barters;
            rowBarterIds.Clear();
            while (barterTexts.Length > 0 && barterTexts.Length < barters.Count)
            {
                AddBarterRow(); // товаров больше, чем строк в сцене: торговый пост, «Причал»
            }
            for (int i = 0; i < barterTexts.Length; i++)
            {
                bool show = i < barters.Count;
                SetRowActive(barterTexts[i], show);
                if (!show)
                {
                    rowBarterIds.Add(null);
                    continue;
                }
                TraderBarter barter = barters[i].barter;
                rowBarterIds.Add(barter.id);
                TradeCheck check = trader.CanBarter(barter.id);
                ItemIcon.Beside(barterTexts[i], barter.get.item, 48f);
                SetText(barterTexts[i], BarterText(barter, trader.Settings.IsPier(barter)));
                string left = "\n<size=18>" + Loc.Format("ui.trader.left", barters[i].left) + "</size>";
                SetButton(barterButtons, barterLabels, i, check == TradeCheck.Ok, check switch
                {
                    TradeCheck.SoldOut => Loc.Get("ui.trader.sold_out"),
                    TradeCheck.NotEnough => Loc.Get("ui.trader.not_enough") + left,
                    TradeCheck.StashFull => UiFormat.NoPlace(barter.get.item),
                    _ => Loc.Get("ui.trader.trade") + left,
                });
            }

            for (int i = 0; i < specialTexts.Length; i++)
            {
                ItemData item = trader.Special(i);
                SetRowActive(specialTexts[i], item != null);
                if (item == null)
                {
                    continue;
                }
                TradeCheck check = trader.CanTakeSpecial(i);
                ItemIcon.Beside(specialTexts[i], item, 48f);
                bool ready = check == TradeCheck.Ok && ads != null && ads.IsReady;
                SetText(specialTexts[i], SpecialText(item, trader.SpecialAmount(i)));
                SetButton(specialButtons, specialLabels, i, ready, check switch
                {
                    TradeCheck.SoldOut => Loc.Get("ui.trader.taken"),
                    TradeCheck.StashFull => UiFormat.NoPlace(item),
                    _ => ads != null && ads.IsReady ? Loc.Get("ui.trader.watch_ad") : Loc.Get("ui.trader.ad_not_ready"),
                });
            }
        }

        private string BarterText(TraderBarter barter, bool pier)
        {
            builder.Clear();
            builder.Append("<b>").Append(barter.get.count).Append(' ').Append(Loc.Get(barter.get.item.nameKey)).Append("</b>");
            if (pier)
            {
                builder.Append(" <size=20><color=#7fd0dd>").Append(Loc.Get("ui.trader.pier")).Append("</color></size>");
            }
            builder.Append("\n← ");
            bool first = true;
            foreach (ItemStack stack in barter.give)
            {
                if (stack == null || stack.item == null)
                {
                    continue;
                }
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
                builder.Append(stack.count).Append(' ').Append(Loc.Get(stack.item.nameKey));
                if (!enough)
                {
                    builder.Append("</color>");
                }
            }
            return builder.ToString();
        }

        private static string SpecialText(ItemData item, int amount)
        {
            string text = "<b><color=#ffd54f>" + (amount > 1 ? amount + " " : string.Empty) + Loc.Get(item.nameKey) + "</color></b>";
            if (item.category != ItemCategory.Equipment)
            {
                return text + "\n<size=20>" + Loc.Get("ui.trader.special_supplies") + "</size>";
            }
            return text + "\n<size=20>" + Loc.Get("ui.trader.special_armor") + "</size>";
        }

        private void AddBarterRow()
        {
            int index = barterTexts.Length;
            Text last = barterTexts[index - 1];
            Transform row = last.transform.parent;
            Transform copy = Instantiate(row.gameObject, row.parent).transform;
            copy.name = "Barter" + index;
            copy.SetSiblingIndex(row.GetSiblingIndex() + 1);
            var button = copy.GetComponent<Button>();
            button.onClick.AddListener(() => PressBarter(index)); // слушатели из кода с копией не переходят
            System.Array.Resize(ref barterTexts, index + 1);
            System.Array.Resize(ref barterButtons, index + 1);
            System.Array.Resize(ref barterLabels, index + 1);
            barterTexts[index] = copy.GetChild(last.transform.GetSiblingIndex()).GetComponent<Text>();
            barterLabels[index] = copy.GetChild(barterLabels[index - 1].transform.GetSiblingIndex()).GetComponent<Text>();
            barterButtons[index] = button;
        }

        /// <summary>Нажать «Обменять» в строке (для тестов тоже).</summary>
        public void PressBarter(int row)
        {
            if (trader != null && row >= 0 && row < rowBarterIds.Count && rowBarterIds[row] != null)
            {
                trader.Barter(rowBarterIds[row]);
                Refresh();
            }
        }

        /// <summary>Спецпредложение: показать рекламу, по досмотру — отдать вещь.</summary>
        public void PressSpecial(int index)
        {
            if (trader == null || ads == null || !ads.IsReady || ads.IsShowing ||
                trader.CanTakeSpecial(index) != TradeCheck.Ok)
            {
                return;
            }
            ads.Show("trader_special", watched =>
            {
                if (watched)
                {
                    trader.TakeSpecial(index);
                }
                Refresh();
            });
        }

        private static void SetRowActive(Text text, bool active)
        {
            if (text != null && text.transform.parent.gameObject.activeSelf != active)
            {
                text.transform.parent.gameObject.SetActive(active);
            }
        }

        private static void SetButton(Button[] buttons, Text[] labels, int index, bool enabled, string label)
        {
            if (index < buttons.Length && buttons[index] != null)
            {
                buttons[index].interactable = enabled;
            }
            if (index < labels.Length)
            {
                SetText(labels[index], label);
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
        public void SetupInEditor(TraderController controller, RewardedAds rewardedAds, GameObject window, Text title,
            Text status, Text barterTitle, Text[] barterRowTexts, Button[] barterRowButtons, Text[] barterRowLabels,
            Text specialTitle, Text[] specialRowTexts, Button[] specialRowButtons, Text[] specialRowLabels,
            Button debug, Text debugText, Button close, Text closeText, Button open, Text openText, QuestToast questToast)
        {
            trader = controller;
            ads = rewardedAds;
            root = window;
            titleText = title;
            statusText = status;
            barterHeader = barterTitle;
            barterTexts = barterRowTexts;
            barterButtons = barterRowButtons;
            barterLabels = barterRowLabels;
            specialHeader = specialTitle;
            specialTexts = specialRowTexts;
            specialButtons = specialRowButtons;
            specialLabels = specialRowLabels;
            debugButton = debug;
            debugLabel = debugText;
            closeButton = close;
            closeLabel = closeText;
            openButton = open;
            openLabel = openText;
            toast = questToast;
        }
#endif
    }
}
