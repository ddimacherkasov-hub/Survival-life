using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Плашка выбранного участка (прототип): что стоит, таймер стройки, кнопки «Построить» / «Улучшить».
    /// Скрыта, пока ничего не выбрано. Полноценное меню построек — шаг 5.
    /// </summary>
    public class LotInfoPanel : MonoBehaviour
    {
        private const string MissingColor = "#ff8a80";

        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text detailsText;
        [Tooltip("Неактивная кнопка-образец, из неё делаются кнопки вариантов")]
        [SerializeField] private Button buttonTemplate;
        [SerializeField] private float timerRefreshInterval = 0.2f;

        private readonly List<(Button button, Text label)> buttons = new List<(Button, Text)>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private BuildingLot shown;
        private float nextTimerRefresh;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (buttonTemplate != null)
            {
                buttonTemplate.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.SelectionChanged += Show;
                camp.LotChanged += OnLotChanged;
            }
            session = GameSession.Instance;
            session.StashChanged += Refresh;
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.SelectionChanged -= Show;
                camp.LotChanged -= OnLotChanged;
            }
            if (session != null)
            {
                session.StashChanged -= Refresh;
            }
        }

        private void Start()
        {
            Show(camp != null ? camp.Selected : null);
        }

        private void Update()
        {
            if (shown != null && shown.IsConstructing && Time.unscaledTime >= nextTimerRefresh)
            {
                nextTimerRefresh = Time.unscaledTime + timerRefreshInterval;
                SetText(detailsText, ConstructionText(shown));
            }
        }

        private void OnLotChanged(BuildingLot lot)
        {
            // Чужой участок тоже мог поменять счётчики (максимум построек, требования)
            Refresh();
        }

        private void Show(BuildingLot lot)
        {
            shown = lot;
            Refresh();
        }

        private void Refresh()
        {
            if (root != null)
            {
                root.SetActive(shown != null);
            }
            int used = 0;
            if (shown != null && camp != null)
            {
                used = shown.IsEmpty ? FillEmptyLot(shown) : FillBuiltLot(shown);
            }
            for (int i = used; i < buttons.Count; i++)
            {
                buttons[i].button.gameObject.SetActive(false);
            }
        }

        // ---------- Пустой участок: варианты построек ----------

        private int FillEmptyLot(BuildingLot lot)
        {
            SetText(titleText, Loc.Get(LotNameKey(lot.Size)));
            List<BuildingData> options = camp.BuildingsFor(lot);
            SetText(detailsText, Loc.Get(options.Count > 0 ? "ui.camp.lot_empty" : "ui.camp.no_options"));

            int index = 0;
            foreach (BuildingData data in options)
            {
                BuildCheckResult check = camp.CanBuild(lot, data);
                BuildingLevel first = data.GetLevel(1);
                string name = Loc.Get(data.nameKey);
                string label;
                switch (check.Code)
                {
                    case BuildCheck.MaxCount:
                        label = name + "\n" + Loc.Format("ui.camp.reason_max_count", data.maxCount);
                        break;
                    case BuildCheck.Requirement:
                        label = name + "\n" + Loc.Format("ui.camp.reason_requires",
                            Loc.Get(check.MissingRequirement.building.nameKey), check.MissingRequirement.level);
                        break;
                    default:
                        label = Loc.Format("ui.camp.build_option", name, CostText(first.cost),
                            FormatTime(first.buildTimeSeconds));
                        break;
                }

                BuildingData captured = data;
                SetButton(index++, label, check.Ok, () => camp.TryBuild(lot, captured));
            }
            return index;
        }

        // ---------- Постройка: уровень, стройка, улучшение ----------

        private int FillBuiltLot(BuildingLot lot)
        {
            SetText(titleText, Loc.Get(lot.Building.nameKey));
            if (lot.IsConstructing)
            {
                SetText(detailsText, ConstructionText(lot));
                if (Debug.isDebugBuild)
                {
                    SetButton(0, Loc.Get("ui.camp.debug_finish"), true, () => camp.DebugFinishNow(lot));
                    return 1;
                }
                return 0;
            }

            SetText(detailsText, Loc.Format("ui.camp.lot_built", lot.Level, lot.Building.MaxLevel,
                Loc.Get(LotNameKey(lot.Size))));

            BuildingLevel next = lot.Building.GetLevel(lot.Level + 1);
            if (next == null)
            {
                SetButton(0, Loc.Get("ui.camp.max_level"), false, null);
                return 1;
            }
            BuildCheckResult check = camp.CanUpgrade(lot);
            string label = Loc.Format("ui.camp.upgrade", lot.Level + 1, CostText(next.cost),
                FormatTime(next.buildTimeSeconds));
            SetButton(0, label, check.Ok, () => camp.TryUpgrade(lot));
            return 1;
        }

        private string ConstructionText(BuildingLot lot)
        {
            int target = lot.Level + 1;
            return Loc.Format("ui.camp.constructing", target, FormatTime(camp.RemainingSeconds(lot)),
                Mathf.FloorToInt(camp.Progress(lot) * 100f));
        }

        // ---------- Кнопки ----------

        private void SetButton(int index, string label, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            if (buttonTemplate == null)
            {
                return;
            }
            while (buttons.Count <= index)
            {
                Button created = Instantiate(buttonTemplate, buttonTemplate.transform.parent);
                created.name = "Option_" + buttons.Count;
                buttons.Add((created, created.GetComponentInChildren<Text>(true)));
            }

            (Button button, Text text) = buttons[index];
            button.gameObject.SetActive(true);
            button.interactable = interactable;
            button.onClick.RemoveAllListeners();
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            SetText(text, label);
        }

        // ---------- Форматирование ----------

        /// <summary>«8 Дерево, 2 Ткань»; чего не хватает на складе — красным.</summary>
        private string CostText(List<ItemStack> cost)
        {
            builder.Clear();
            if (cost != null)
            {
                foreach (ItemStack stack in cost)
                {
                    if (stack == null || stack.IsEmpty)
                    {
                        continue;
                    }
                    if (builder.Length > 0)
                    {
                        builder.Append(", ");
                    }
                    string part = Loc.Format("ui.camp.cost_item", Loc.Get(stack.item.nameKey), stack.count);
                    bool enough = session == null || session.CountInStash(stack.item) >= stack.count;
                    if (enough)
                    {
                        builder.Append(part);
                    }
                    else
                    {
                        builder.Append("<color=").Append(MissingColor).Append('>').Append(part).Append("</color>");
                    }
                }
            }
            return builder.Length > 0 ? builder.ToString() : Loc.Get("ui.camp.free");
        }

        /// <summary>0:45, 5:00, 1:30:00 — без слов, одинаково на всех языках.</summary>
        private static string FormatTime(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int h = total / 3600;
            int m = total / 60 % 60;
            int s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        private static string LotNameKey(LotSize size)
        {
            switch (size)
            {
                case LotSize.Large: return "ui.camp.lot_large";
                case LotSize.Perimeter: return "ui.camp.lot_perimeter";
                default: return "ui.camp.lot_small";
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject panelRoot, Text title, Text details,
            Button template)
        {
            camp = controller;
            root = panelRoot;
            titleText = title;
            detailsText = details;
            buttonTemplate = template;
        }
#endif
    }
}
