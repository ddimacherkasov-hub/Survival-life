using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно крафта постройки (Мастерская): вкладки-разделы (боеприпасы, оружие, экипировка), список рецептов
    /// с ценой и временем, закрытые по уровню — с подсказкой, что нужно. Улучшение брони — своя вкладка: только те вещи,
    /// что есть у героя или на складе; так же и разборка оружия. Сверху — что делается сейчас и «Забрать».
    /// Смотреть можно издалека, начать и забрать — только подойдя (как стройка).
    /// </summary>
    public class CraftWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        [Tooltip("Вкладки по порядку Categories: боеприпасы, оружие, экипировка, улучшение, переработка")]
        [SerializeField] private Button[] tabButtons;
        [Tooltip("Неактивный образец строки: дети Name (Text), Make (Button с Text)")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Text emptyText;
        [SerializeField] private Button collectButton;
        [SerializeField] private Text collectLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [SerializeField] private Color tabColor = new Color(0.25f, 0.27f, 0.25f, 0.95f);
        [SerializeField] private Color tabSelectedColor = new Color(0.85f, 0.6f, 0.2f, 0.95f);
        [SerializeField] private Color rowColor = new Color(0.2f, 0.22f, 0.2f, 0.95f);
        [SerializeField] private Color rowLockedColor = new Color(0.14f, 0.14f, 0.14f, 0.95f);
        [SerializeField] private Color makeColor = new Color(0.25f, 0.5f, 0.3f, 0.95f);
        [SerializeField] private Color makeDisabledColor = new Color(0.32f, 0.32f, 0.32f, 0.95f);

        private static readonly CraftCategory[] Categories =
            { CraftCategory.Ammo, CraftCategory.Weapons, CraftCategory.Equipment, CraftCategory.Upgrade, CraftCategory.Recycle,
              CraftCategory.Medicine }; // лазарет: раздел один, вкладка ему не нужна

        private class Row
        {
            public GameObject Root;
            public Image Background;
            public Text Name;
            public Button Make;
            public Text MakeLabel;
        }

        private readonly List<Row> rows = new List<Row>();
        private const int MaxLines = 7;
        private ScrollRect scroll;
        private LayoutElement scrollHeight;
        private GridLayoutGroup grid;
        private CraftCategory? scrolledTab;
        private readonly List<CraftRecipe> shown = new List<CraftRecipe>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private ICraftPlace place;
        private CraftCategory tab;
        private InputAction cancelAction;
        private GameObject confirm;
        private bool shownNear;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>Esc: сначала снять вопрос о разборке, потом закрыть окно.</summary>
        void IEscapeWindow.Escape()
        {
            if (confirm != null)
            {
                Destroy(confirm);
                confirm = null;
            }
            else
            {
                Close();
            }
        }

        public CraftCategory Tab => tab;

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
                MakeScrollable((RectTransform)rowTemplate.transform.parent);
            }
            cancelAction = new InputAction("CloseCraft", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            Listen();
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (camp != null)
            {
                camp.LotChanged += OnLotChanged;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
                session = null;
            }
            if (camp != null)
            {
                camp.LotChanged -= OnLotChanged;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        /// <summary>Следить за складом открытого прохождения: в пробе бункера его меняют, не закрывая сцены.</summary>
        private void Listen()
        {
            if (session == GameSession.Instance)
            {
                return;
            }
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
            }
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
        }

        private void Start()
        {
            for (int i = 0; i < tabButtons.Length && i < Categories.Length; i++)
            {
                CraftCategory category = Categories[i];
                if (tabButtons[i] != null)
                {
                    tabButtons[i].onClick.AddListener(() => SelectTab(category));
                }
            }
            if (collectButton != null)
            {
                collectButton.onClick.AddListener(() =>
                {
                    if (place != null)
                    {
                        place.Collect();
                        Refresh();
                    }
                });
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            SetText(closeLabel, Loc.Get("ui.craft.close"));
            if (!IsOpen)
            {
                Close();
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
            // Таймер крафта и «подошёл/отошёл» — раз в полсекунды
            if (Time.unscaledTime >= nextRefresh || place.Near != shownNear)
            {
                Refresh();
            }
        }

        public void Open(BuildingLot target)
        {
            if (target != null)
            {
                Open(new LotCraftPlace(camp, target));
            }
        }

        public void Open(ICraftPlace target)
        {
            if (!target.Valid)
            {
                return;
            }
            place = target;
            Listen();
            // Первый раздел, где есть рецепты
            tab = Categories[0];
            foreach (CraftCategory category in Categories)
            {
                if (HasRecipes(category))
                {
                    tab = category;
                    break;
                }
            }
            if (root != null)
            {
                root.SetActive(true);
            }
            Refresh();
        }

        public void Close()
        {
            if (confirm != null)
            {
                Destroy(confirm);
            }
            if (root != null)
            {
                root.SetActive(false);
            }
            place = null;
        }

        public void SelectTab(CraftCategory category)
        {
            tab = category;
            Refresh();
        }

        private void OnLotChanged(BuildingLot changed)
        {
            Refresh();
        }

        private bool HasRecipes(CraftCategory category)
        {
            foreach (CraftRecipe recipe in place.Building.recipes)
            {
                if (recipe != null && recipe.output != null && recipe.category == category)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- Содержимое ----------

        private void Refresh()
        {
            if (!IsOpen || place == null)
            {
                return;
            }
            if (!place.Valid)
            {
                Close();
                return;
            }
            nextRefresh = Time.unscaledTime + 0.5f;
            shownNear = place.Near;

            SetText(titleText, Loc.Format("ui.craft.title", Loc.Get(place.Building.nameKey), place.Level, place.Building.MaxLevel));
            RefreshTabs();
            RefreshStatus();
            RefreshRows();
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < tabButtons.Length && i < Categories.Length; i++)
            {
                Button button = tabButtons[i];
                if (button == null)
                {
                    continue;
                }
                CraftCategory category = Categories[i];
                button.gameObject.SetActive(HasRecipes(category));
                button.image.color = category == tab ? tabSelectedColor : tabColor;
                SetText(button.GetComponentInChildren<Text>(), Loc.Get(TabKey(category)));
            }
        }

        private void RefreshStatus()
        {
            List<CraftInfo> crafts = place.Crafts;
            CraftInfo craft = crafts.Find(c => c.Ready); // его и отдаёт кнопка «Забрать»
            builder.Clear();
            if (crafts.Count == 0)
            {
                builder.Append(Loc.Get("ui.craft.idle"));
            }
            foreach (CraftInfo one in crafts)
            {
                builder.Append(builder.Length > 0 ? "\n" : string.Empty).Append(UiFormat.CraftState(one));
            }
            builder.Append("\n<size=23>").Append(HelpText()).Append("</size>");
            if (!shownNear)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.camp.come_closer")));
            }
            SetText(statusText, builder.ToString());

            if (collectButton != null)
            {
                collectButton.gameObject.SetActive(craft.Ready);
                if (craft.Ready)
                {
                    bool full = !CraftRules.HasRoom(craft);
                    collectButton.interactable = !full && shownNear;
                    SetText(collectLabel, full
                        ? UiFormat.FullText(craft.Recipe.output)
                        : UiFormat.CraftCollect(craft));
                }
            }
        }

        /// <summary>Кто работает: Вилли делает сам, а работник — помощник, с ним быстрее.</summary>
        private string HelpText()
        {
            List<SurvivorState> workers = place.Workers;
            if (workers.Count > 0)
            {
                var names = new List<string>();
                workers.ForEach(worker => names.Add(worker.DisplayName));
                return Loc.Format("ui.craft.helped", string.Join(", ", names), Mathf.RoundToInt(place.WorkBonus * 100f));
            }
            SurvivorState free = place.FreeHelper;
            return free != null
                ? Loc.Format(place.HelperKey, free.DisplayName, Mathf.RoundToInt(place.BonusOf(free) * 100f))
                : Loc.Get("ui.craft.alone");
        }

        /// <summary>Первая вещь, которую можно сделать прямо сейчас (обучению); null — не на что.</summary>
        public RectTransform FirstMakeButton
        {
            get
            {
                Row row = IsOpen ? rows.Find(r => r.Root.activeSelf && r.Make.interactable) : null;
                return row != null ? (RectTransform)row.Make.transform : null;
            }
        }

        public RectTransform CollectButton => IsOpen && collectButton != null && collectButton.gameObject.activeSelf ? (RectTransform)collectButton.transform : null;

        /// <summary>Рецептов бывает больше, чем влезает: список листается, а окно остаётся обычного размера.</summary>
        private void MakeScrollable(RectTransform list)
        {
            var view = new GameObject("RowsView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
            view.transform.SetParent(list.parent, false);
            view.transform.SetSiblingIndex(list.GetSiblingIndex());
            view.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            list.SetParent(view.transform, false);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = list.anchoredPosition = Vector2.zero;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.GetComponent<ScrollRect>();
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            scrollHeight = view.GetComponent<LayoutElement>();
            grid = list.GetComponent<GridLayoutGroup>();
        }

        /// <summary>Высота списка: по числу строк, но не больше семи; половина следующей подсказывает, что есть ещё.</summary>
        private void FitScroll()
        {
            if (scroll == null || grid == null)
            {
                return;
            }
            int lines = (shown.Count + 1) / 2;
            float step = grid.cellSize.y + grid.spacing.y;
            scrollHeight.preferredHeight = scrollHeight.minHeight = lines > MaxLines ? (MaxLines - 0.5f) * step : Mathf.Max(0f, lines * step - grid.spacing.y);
            if (scrolledTab != tab)
            {
                scrolledTab = tab;
                // Две колонки ровно по ширине окна: лишнее обрезала бы маска
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.transform.parent);
                float width = ((RectTransform)scroll.transform).rect.width;
                if (width > 100f)
                {
                    grid.cellSize = new Vector2((width - grid.spacing.x) * 0.5f, grid.cellSize.y);
                }
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
        }

        private void RefreshRows()
        {
            shown.Clear();
            foreach (CraftRecipe recipe in place.Building.recipes)
            {
                if (recipe != null && recipe.output != null && recipe.category == tab &&
                    (recipe.upgradeFrom == null || session.CountOwned(recipe.upgradeFrom) > 0) && !IsRiddle(recipe) &&
                    (recipe.Dismantles == null || session.CountOwned(recipe.Dismantles) > 0))
                {
                    shown.Add(recipe);
                }
            }
            // Сначала доступные, потом по уровню открытия (порядок внутри уровня — как в данных)
            var order = new List<CraftRecipe>(shown);
            shown.Sort((a, b) => a.minLevel != b.minLevel
                ? a.minLevel.CompareTo(b.minLevel)
                : order.IndexOf(a).CompareTo(order.IndexOf(b)));

            for (int i = 0; i < shown.Count; i++)
            {
                FillRow(GetRow(i), shown[i]);
            }
            for (int i = shown.Count; i < rows.Count; i++)
            {
                rows[i].Root.SetActive(false);
            }
            FitScroll();
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(shown.Count == 0);
                SetText(emptyText, Loc.Get(tab == CraftCategory.Upgrade ? "ui.craft.empty_upgrade" : "ui.craft.empty"));
            }
        }

        /// <summary>Патроны, которые умеет только Нора, не показываем, пока игрок не знает ни её, ни ствола под них.</summary>
        private bool IsRiddle(CraftRecipe recipe)
        {
            if (!recipe.needsEngineer || recipe.category != CraftCategory.Ammo || NoraAtHome.IsHere)
            {
                return false;
            }
            foreach (ItemData gun in session.Items.Items)
            {
                if (gun != null && gun.weapon != null && gun.weapon.ammoItem == recipe.output && session.CountOwned(gun) > 0)
                {
                    return false;
                }
            }
            return true;
        }

        private void FillRow(Row row, CraftRecipe recipe)
        {
            row.Root.SetActive(true);
            BuildCheckResult check = place.Check(recipe);
            bool noEngineer = check.Code == BuildCheck.EngineerNeeded;
            bool locked = noEngineer || check.Code == BuildCheck.Requirement;
            ItemData gun = recipe.Dismantles;
            ItemData item = gun != null ? gun : recipe.output; // разборка: в строке — сам ствол, ниже — что из него выйдет
            ItemIcon.Beside(row.Name, item, 48f);
            WeaponCardButton.On(row.Name, item, recipe.upgradeFrom);

            builder.Clear();
            builder.Append("<b>").Append(UiFormat.ItemName(item)).Append("</b>");
            if (gun == null && recipe.outputCount > 1)
            {
                builder.Append(" ×").Append(recipe.outputCount);
            }
            if (recipe.upgradeFrom == null) // улучшаемая вещь и так своя: сколько её на складе, не важно
            {
                builder.Append("  <size=17>").Append(Loc.Format("ui.craft.in_stash", session.CountInStash(item)))
                    .Append(UiFormat.InPack(item, session)).Append("</size>");
            }
            builder.Append('\n');
            string extra = gun != null
                ? Loc.Format("ui.craft.dismantle_gives", UiFormat.CraftName(recipe), recipe.outputCount)
                : ItemDetails(item, recipe.upgradeFrom);
            if (!string.IsNullOrEmpty(extra))
            {
                builder.Append(extra).Append('\n');
            }
            if (locked)
            {
                builder.Append(UiFormat.Warning(noEngineer ? Loc.Get("ui.craft.engineer")
                    : Loc.Format("ui.craft.locked", Loc.Get(place.Building.nameKey), recipe.minLevel)));
            }
            else if (gun != null)
            {
                // Разбираем только со склада: то, что в руках, случайно не пропадёт
                builder.Append(session.CountInStash(gun) > 0 ? string.Empty : UiFormat.Warning(Loc.Get("ui.craft.dismantle_stash")) + " · ")
                    .Append(UiFormat.Time(place.Seconds(recipe)));
            }
            else
            {
                builder.Append(UiFormat.Cost(recipe.cost, session)).Append(" · ").Append(UiFormat.Time(place.Seconds(recipe)));
            }
            SetText(row.Name, builder.ToString());

            row.Background.color = locked ? rowLockedColor : rowColor;
            row.Make.interactable = check.Ok && shownNear;
            // Недоступная кнопка — серая (стандартное затемнение почти не видно на зелёном)
            row.Make.image.color = row.Make.interactable ? makeColor : makeDisabledColor;
            SetText(row.MakeLabel, noEngineer ? Loc.Get("ui.craft.engineer_short") : locked
                ? Loc.Format("ui.craft.level_short", recipe.minLevel)
                : Loc.Get(check.Code == BuildCheck.LotBusy ? "ui.craft.busy" : gun != null ? "ui.craft.dismantle"
                    : recipe.upgradeFrom != null ? "ui.craft.upgrade" : "ui.craft.make"));
            row.Make.onClick.RemoveAllListeners();
            row.Make.onClick.AddListener(() =>
            {
                if (place != null && gun != null)
                {
                    AskDismantle(place, recipe, gun);
                }
                else if (place != null)
                {
                    place.Make(recipe);
                    Refresh();
                }
            });
        }

        /// <summary>Ствол из фрагментов собирают несколько рейдов — перед разборкой переспрашиваем.</summary>
        private void AskDismantle(ICraftPlace target, CraftRecipe recipe, ItemData gun)
        {
            if (confirm != null)
            {
                Destroy(confirm);
            }
            confirm = MenuUi.Confirm(root.GetComponentInParent<Canvas>().transform,
                Loc.Format("ui.craft.dismantle_confirm", Loc.Get(gun.nameKey), UiFormat.CraftName(recipe), recipe.outputCount),
                Loc.Get("ui.craft.dismantle"), Loc.Get("ui.settings.cancel"), () =>
                {
                    target.Make(recipe);
                    Refresh();
                });
        }

        /// <summary>Строка свойств: для экипировки — слот, броня, сет; для оружия — редкость (задел).</summary>
        private static string ItemDetails(ItemData item, ItemData before)
        {
            switch (item.category)
            {
                case ItemCategory.Attachment:
                    return "<size=18>" + Loc.Get("ui.craft.attachment") + "</size>";
                case ItemCategory.Equipment when item.melee != null:
                    return "<size=18>" + Loc.Get("ui.rarity." + item.rarity.ToString().ToLowerInvariant()) + " · " + Loc.Get("ui.equip.slot.melee") + "</size>";
                case ItemCategory.Equipment:
                {
                    string text = Loc.Get("ui.equip.slot." + item.equipSlot.ToString().ToLowerInvariant()) + " · " +
                                  (before != null
                                      ? Loc.Format("ui.craft.armor_change", Mathf.RoundToInt(before.armor * 100f), Mathf.RoundToInt(item.armor * 100f))
                                      : Loc.Format("ui.craft.armor", Mathf.RoundToInt(item.armor * 100f)));
                    if (!string.IsNullOrEmpty(item.setId))
                    {
                        text += " · " + Loc.Format("ui.craft.set", Loc.Get("set." + item.setId + ".name"));
                    }
                    return "<size=18>" + text + "</size>";
                }
                case ItemCategory.Weapon:
                {
                    string rarity = Loc.Get("ui.rarity." + item.rarity.ToString().ToLowerInvariant());
                    if (before == null)
                    {
                        return "<size=18>" + rarity + "</size>";
                    }
                    WeaponStats was = WeaponStats.Of(before.weapon);
                    WeaponStats now = WeaponStats.Of(item.weapon);
                    return "<size=18>" + rarity + " · " + Loc.Format("ui.craft.weapon_change", UiFormat.Tenth(was.Damage), UiFormat.Tenth(now.Damage),
                        UiFormat.Tenth(was.ReloadTime), UiFormat.Tenth(now.ReloadTime)) + "</size>";
                }
                default:
                    return null;
            }
        }

        private static string TabKey(CraftCategory category)
        {
            switch (category)
            {
                case CraftCategory.Weapons: return "ui.craft.tab_weapons";
                case CraftCategory.Equipment: return "ui.craft.tab_equipment";
                case CraftCategory.Upgrade: return "ui.craft.tab_upgrade";
                case CraftCategory.Recycle: return "ui.craft.tab_recycle";
                default: return "ui.craft.tab_ammo";
            }
        }

        private Row GetRow(int index)
        {
            while (rows.Count <= index)
            {
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                go.name = "Row_" + rows.Count;
                Button make = go.transform.Find("Make").GetComponent<Button>();
                rows.Add(new Row
                {
                    Root = go,
                    Background = go.GetComponent<Image>(),
                    Name = go.transform.Find("Name").GetComponent<Text>(),
                    Make = make,
                    MakeLabel = make.GetComponentInChildren<Text>(),
                });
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
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject windowRoot, Text title, Text status, Button[] tabs,
            GameObject template, Text empty, Button collect, Text collectText, Button close, Text closeText)
        {
            camp = controller;
            root = windowRoot;
            titleText = title;
            statusText = status;
            tabButtons = tabs;
            rowTemplate = template;
            emptyText = empty;
            collectButton = collect;
            collectLabel = collectText;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
