using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Рюкзак героя на базе: слева — что при Вилли, справа — что можно взять со склада. Тап перекладывает (1, 10 или всё),
    /// Внизу слева — три сейв-слота: пустой ждёт вещь («нажми, что убрать»), занятый отдаёт её обратно в рюкзак.
    /// «Пополнить» добирает набор, «Сложить добычу» уносит лишнее. Открывается где угодно (кнопка «Рюкзак», на ПК Tab),
    /// перекладывать можно только у склада. Строит себя сам: <see cref="BaseScreen"/> вешает его на холст базы.
    /// </summary>
    public class BackpackWindow : MonoBehaviour, IEscapeWindow
    {
        private const float ColumnX = 372f;
        private const float ColumnWidth = 696f;
        private const float CellHeight = 78f;
        private const float ListHeight = 548f;
        private const float ListBottom = -222f;
        private static readonly int[] Amounts = { 1, 10, int.MaxValue };

        private static Color GearColor => new Color(0.24f, 0.25f, 0.22f, 0.95f);
        private static Color LootColor => new Color(0.42f, 0.28f, 0.10f, 0.95f);
        private static Color SafeColor => new Color(0.12f, 0.34f, 0.27f, 0.95f);
        private const float SafeHeight = 128f; // подпись и ряд сейв-слотов под списком рюкзака

        private class Row
        {
            public Button Button;
            public Image Icon;
            public Text Name;
            public Text Count;
            public Button Info;
        }

        private class Column
        {
            public Text Use;
            public Text Empty;
            public Transform Content;
            public readonly List<Row> Rows = new List<Row>();
        }

        private GameSession session;
        private CampController camp;
        private GameObject root;
        private Column pack;
        private Column stash;
        private int safeShown;
        private float safeWidth;
        private readonly Row[] safeRows = new Row[Inventory.SafeSlotMax];
        private bool toSafe; // игрок нажал пустой сейв-слот: следующая вещь пойдёт туда
        private Text hint;
        private Button refillButton;
        private Button unloadButton;
        private readonly Button[] amountButtons = new Button[Amounts.Length];
        private int amount = 1;
        private bool near;
        private InputAction toggleAction;
        private InputAction closeAction;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            toggleAction = new InputAction("Backpack", InputActionType.Button, "<Keyboard>/tab");
            KeyBindings.Track(toggleAction);
            closeAction = new InputAction("CloseBackpack", InputActionType.Button, "<Gamepad>/buttonEast");
            camp = FindAnyObjectByType<CampController>();
        }

        private void OnEnable()
        {
            toggleAction.Enable();
            closeAction.Enable();
            session = GameSession.Instance;
            session.CarriedChanged += Refresh;
            session.StashChanged += Refresh;
        }

        private void OnDisable()
        {
            toggleAction.Disable();
            closeAction.Disable();
            if (session != null)
            {
                session.CarriedChanged -= Refresh;
                session.StashChanged -= Refresh;
            }
        }

        private void OnDestroy()
        {
            toggleAction.Dispose();
            closeAction.Dispose();
        }

        private void Update()
        {
            if (Time.timeScale > 0f && toggleAction.WasPressedThisFrame())
            {
                if (IsOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }
            else if (IsOpen && closeAction.WasPressedThisFrame())
            {
                Close();
            }
            else if (IsOpen && near != IsNearStash)
            {
                Refresh(); // подошёл к складу или отошёл
            }
        }

        private bool IsNearStash => camp != null && camp.NearbyLot != null && camp.IsStorage(camp.NearbyLot);

        public void Open()
        {
            if (root == null)
            {
                Build();
            }
            toSafe = false;
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            root.SetActive(false);
            session.Save();
        }

        // ---------- Содержимое ----------

        private void Refresh()
        {
            if (!IsOpen)
            {
                return;
            }
            near = IsNearStash;
            GameSession.PackUse use = session.GetPackUse();
            bool over = use.Over;
            string places = Loc.Format("ui.pack.use", use.Weapons, Inventory.WeaponSlotCount, use.Backpack,
                session.RaidBackpackCapacity, use.Throwables, PocketLimits.Load().ThrowableTotal);
            pack.Use.text = over ? UiFormat.Warning(places) : places;
            stash.Use.text = Loc.Get("ui.pack.stash_note");

            // Слева сначала своё снаряжение, потом добыча
            int used = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (ItemData item in session.Items.Items)
                {
                    int count = session.LooseCount(item); // что в сейв-слотах — показано в них
                    int loot = count > 0 ? Mathf.Min(count, session.LootCount(item)) : 0;
                    if (count > 0 && pass == (loot == count ? 1 : 0))
                    {
                        string note = loot == count ? Loc.Get("ui.pack.loot")
                            : loot > 0 ? Loc.Format("ui.pack.extra", loot)
                            : use.OnHero.Contains(item) ? Loc.Get(GameSession.IsWearable(item) ? "ui.pack.worn" : "ui.pack.held")
                            : string.Empty;
                        if (GameSession.IsWearable(item))
                        {
                            note += (note.Length > 0 ? " · " : string.Empty) + ArmorNote(item);
                        }
                        Fill(pack, used++, item, count, note, loot == count, () => Put(item));
                        if (PocketLimits.InPocket(item))
                        {
                            pack.Rows[used - 1].Count.text = count + "<size=20>/" + PocketLimits.Load().Of(item) + "</size>";
                        }
                    }
                }
            }
            Trim(pack, used);
            FillSafe();

            used = 0;
            foreach (ItemData item in session.Items.Items)
            {
                int count = GameSession.IsRaidItem(item) ? session.CountInStash(item) : 0;
                if (count > 0)
                {
                    Fill(stash, used++, item, count, GameSession.IsWearable(item) ? ArmorNote(item) : string.Empty, false, () => Take(item));
                }
            }
            Trim(stash, used);

            if (toSafe)
            {
                Say("ui.pack.safe_pick", false);
            }
            else
            {
                Say(!near ? "ui.pack.come_closer" : over ? "ui.pack.over" : "ui.pack.tap", !near || over);
            }
            refillButton.interactable = near && session.CanRefill;
            unloadButton.interactable = near && session.CanUnloadLoot;
            for (int i = 0; i < Amounts.Length; i++)
            {
                amountButtons[i].GetComponent<Image>().color = amount == Amounts[i] ? MenuUi.AccentColor : MenuUi.ButtonColor;
            }
        }

        private static string ArmorNote(ItemData item) => Loc.Format("ui.craft.armor", Mathf.RoundToInt(item.armor * 100f));

        /// <summary>Сейв-слоты в ряд: три, с жетоном Бенно четыре. Тогда они уже, и название стоит над числом.</summary>
        private void LayoutSafe(int count)
        {
            if (count == safeShown)
            {
                return;
            }
            safeShown = count;
            float width = (ColumnWidth - 8f * (count - 1)) / count;
            for (int i = 0; i < safeRows.Length; i++)
            {
                var rect = (RectTransform)safeRows[i].Button.transform;
                rect.gameObject.SetActive(i < count);
                rect.sizeDelta = new Vector2(width, CellHeight);
                rect.anchoredPosition = new Vector2(-ColumnX - ColumnWidth * 0.5f + width * 0.5f + i * (width + 8f), ListBottom + CellHeight * 0.5f);
                safeRows[i].Icon.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + 40f, 0f);
                safeRows[i].Count.rectTransform.sizeDelta = new Vector2(width - 28f, CellHeight - 10f);
                safeRows[i].Count.alignment = Tight ? TextAnchor.LowerRight : TextAnchor.MiddleRight;
                safeRows[i].Name.resizeTextMinSize = Tight ? 11 : 15;
            }
            safeWidth = width;
        }

        private bool Tight => safeShown > Inventory.SafeSlotCount;

        /// <summary>Сейв-слоты. Перекладывать между ними и рюкзаком можно где угодно, не только у склада.</summary>
        private void FillSafe()
        {
            LayoutSafe(session.SafeSlots);
            for (int i = 0; i < safeShown; i++)
            {
                int index = i;
                Row row = safeRows[i];
                ItemStack stack = i < session.Safe.Count ? session.Safe[i] : null;
                row.Button.onClick.RemoveAllListeners();
                row.Button.onClick.AddListener(() => TapSafe(index));
                row.Button.GetComponent<Image>().color = stack == null && toSafe ? MenuUi.AccentColor : SafeColor;
                ItemIcon.Set(row.Icon, stack?.item);
                row.Name.text = Loc.Get(stack != null ? stack.item.nameKey : "ui.pack.safe_empty");
                // Пустой слот без значка: подпись — во всю ширину
                row.Name.alignment = stack != null ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                bool above = Tight && stack != null;
                row.Name.rectTransform.anchoredPosition = above ? new Vector2(34f, 13f) : new Vector2(stack != null ? 4f : 0f, 0f);
                row.Name.rectTransform.sizeDelta = above ? new Vector2(safeWidth - 80f, CellHeight - 32f) : new Vector2(safeWidth - (stack != null ? 156f : 28f), CellHeight - 6f);
                row.Count.text = stack != null ? stack.count.ToString() : string.Empty;
            }
        }

        private void TapSafe(int index)
        {
            if (index < session.Safe.Count)
            {
                toSafe = false;
                session.EmptySafe(index);
                return;
            }
            toSafe = !toSafe;
            Refresh();
        }

        /// <summary>Вещь выбрана для сейв-слота — из рюкзака или прямо со склада.</summary>
        private void Keep(ItemData item, bool fromStash)
        {
            toSafe = false;
            if ((fromStash ? session.MoveStashToSafe(item) : session.MoveToSafe(item)) == 0)
            {
                Refresh();
                Say(item.IsStory ? "ui.pack.safe_story" : "ui.raid.bag.safe_full", true);
            }
        }

        private void Put(ItemData item)
        {
            if (toSafe)
            {
                Keep(item, false);
                return;
            }
            if (session.MoveToStash(item, Mathf.Min(amount, session.LooseCount(item))) == 0)
            {
                hint.text = UiFormat.Warning(UiFormat.NoPlace(item));
            }
        }

        private void Take(ItemData item)
        {
            if (toSafe)
            {
                Keep(item, true);
                return;
            }
            if (session.MoveToPack(item, amount) == 0)
            {
                hint.text = UiFormat.Warning(UiFormat.NoRoom(item, session.LooseCount(item)));
            }
        }

        private void Say(string key, bool warning)
        {
            hint.text = warning ? UiFormat.Warning(Loc.Get(key)) : Loc.Get(key);
        }

        private void Fill(Column column, int index, ItemData item, int count, string note, bool loot, UnityEngine.Events.UnityAction onTap)
        {
            while (column.Rows.Count <= index)
            {
                column.Rows.Add(CreateRow(column.Content, "Row_" + column.Rows.Count, (ColumnWidth - 24f) * 0.5f));
            }
            Row row = column.Rows[index];
            row.Button.gameObject.SetActive(true);
            row.Button.interactable = near || toSafe && column == pack;
            row.Button.onClick.RemoveAllListeners();
            row.Button.onClick.AddListener(onTap);
            row.Button.GetComponent<Image>().color = loot ? LootColor : GearColor;
            ItemIcon.Set(row.Icon, item);
            row.Name.text = string.IsNullOrEmpty(note) ? UiFormat.ItemName(item) : UiFormat.ItemName(item) + "\n<size=18>" + note + "</size>";
            row.Count.text = count.ToString();
            bool info = WeaponCard.Has(item);
            row.Info.gameObject.SetActive(info);
            float room = (ColumnWidth - 24f) * 0.5f - (info ? 212f : 156f);
            row.Name.rectTransform.sizeDelta = new Vector2(room, CellHeight - 6f);
            row.Name.rectTransform.anchoredPosition = new Vector2(info ? -24f : 4f, 0f);
            row.Info.onClick.RemoveAllListeners();
            row.Info.onClick.AddListener(() => WeaponCardButton.Open(item));
        }

        private static void Trim(Column column, int used)
        {
            for (int i = used; i < column.Rows.Count; i++)
            {
                column.Rows[i].Button.gameObject.SetActive(false);
            }
            column.Empty.enabled = used == 0;
        }

        // ---------- Построение ----------

        private void Build()
        {
            root = new GameObject("BackpackWindow", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            MenuUi.Dim(root.transform);
            Transform panel = MenuUi.Panel(root.transform, "Panel", new Vector2(1540f, 940f)).transform;
            MenuUi.Title(panel, Loc.Get("ui.raid.bag.title"), 460f);

            pack = CreateColumn(panel, "Pack", -ColumnX, "ui.pack.hero", "ui.pack.empty", SafeHeight);
            stash = CreateColumn(panel, "Stash", ColumnX, "ui.base.stash", "ui.pack.stash_empty", 0f);
            MenuUi.Label(panel, "SafeTitle", Loc.Get("ui.pack.safe"), 24, TextAnchor.MiddleLeft,
                new Vector2(-ColumnX, ListBottom + 101f), new Vector2(ColumnWidth, 36f), new Color(0.55f, 0.95f, 0.75f));
            for (int i = 0; i < safeRows.Length; i++)
            {
                safeRows[i] = CreateRow(panel, "Safe_" + i, 200f); // ширину даст LayoutSafe
            }

            hint = MenuUi.Label(panel, "Hint", string.Empty, 26, TextAnchor.MiddleCenter, new Vector2(0f, -248f), new Vector2(1440f, 44f));
            for (int i = 0; i < Amounts.Length; i++)
            {
                int value = Amounts[i];
                amountButtons[i] = MenuUi.Button(panel, "Amount_" + i, value == int.MaxValue ? Loc.Get("ui.pack.all") : value.ToString(),
                    new Vector2((i - 1) * 170f, -312f), new Vector2(158f, 66f), () =>
                    {
                        amount = value;
                        Refresh();
                    }, null, 32);
            }
            refillButton = MenuUi.Button(panel, "Refill", Loc.Get("ui.pack.refill"), new Vector2(-490f, -402f),
                new Vector2(440f, 88f), () => session.Refill(), new Color(0.24f, 0.44f, 0.22f), 34);
            unloadButton = MenuUi.Button(panel, "Unload", Loc.Get("ui.pack.unload"), new Vector2(0f, -402f),
                new Vector2(500f, 88f), () => session.UnloadLoot(), MenuUi.AccentColor, 34);
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(490f, -402f),
                new Vector2(440f, 88f), Close, null, 34);
        }

        private static Column CreateColumn(Transform panel, string name, float x, string titleKey, string emptyKey, float below)
        {
            MenuUi.Heading(panel, name + "Title", Loc.Get(titleKey), 34, TextAnchor.MiddleLeft, new Vector2(x, 388f), new Vector2(ColumnWidth, 44f));
            var column = new Column
            {
                Use = MenuUi.Label(panel, name + "Use", string.Empty, 24, TextAnchor.MiddleLeft, new Vector2(x, 350f), new Vector2(ColumnWidth, 36f)),
            };

            var view = new GameObject(name + "List", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            view.transform.SetParent(panel, false);
            MenuUi.Rect(view, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 
                new Vector2(x, ListBottom + (ListHeight + below) * 0.5f), new Vector2(ColumnWidth, ListHeight - below));
            var back = view.GetComponent<Image>();
            back.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            UiSkin.Set(back, UiPlate.Kind.Groove, 3f, false);

            var content = new GameObject("Rows", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(view.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = Vector2.one;
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.spacing = new Vector2(8f, 8f);
            grid.cellSize = new Vector2((ColumnWidth - 24f) * 0.5f, CellHeight);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.GetComponent<ScrollRect>();
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;

            column.Content = content.transform;
            column.Empty = MenuUi.Label(view.transform, "Empty", Loc.Get(emptyKey), 26, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(ColumnWidth - 80f, 200f), MenuUi.DimTextColor);
            return column;
        }

        private static Row CreateRow(Transform parent, string rowName, float width)
        {
            Button button = MenuUi.Button(parent, rowName, string.Empty, Vector2.zero, new Vector2(width, CellHeight), null, GearColor, 30);
            // Пробел и Enter не должны нажимать последнюю тронутую строку
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            UiSkin.Set(button.GetComponent<Image>(), UiPlate.Kind.Row, 5f, false);
            var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(button.transform, false);
            MenuUi.Rect(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-width * 0.5f + 40f, 0f), new Vector2(62f, 62f));
            Text name = MenuUi.Label(button.transform, "Name", string.Empty, 24, TextAnchor.MiddleLeft,
                new Vector2(4f, 0f), new Vector2(width - 156f, CellHeight - 6f));
            name.lineSpacing = 0.85f;
            name.resizeTextForBestFit = true; // длинные названия — мельче, но в строке
            name.resizeTextMinSize = 15;
            name.resizeTextMaxSize = 24;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            Text count = button.transform.Find("Text").GetComponent<Text>();
            count.alignment = TextAnchor.MiddleRight;
            count.rectTransform.sizeDelta = new Vector2(width - 28f, CellHeight);
            // Характеристики ствола: сама строка перекладывает вещь, поэтому у них своя кнопка
            Button info = MenuUi.Button(button.transform, "Info", "i", new Vector2(width * 0.5f - 84f, 0f), new Vector2(58f, CellHeight - 14f),
                null, new Color(0.55f, 0.45f, 0.15f), 34);
            info.navigation = new Navigation { mode = Navigation.Mode.None };
            info.gameObject.SetActive(false);
            return new Row { Button = button, Icon = icon.GetComponent<Image>(), Name = name, Count = count, Info = info };
        }
    }
}
