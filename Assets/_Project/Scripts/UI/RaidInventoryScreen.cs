using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран героя в рейде (Tab / I / Select на геймпаде / кнопка-рюкзак на телефоне). Игра на паузе.
    /// Слева — герой: здоровье, броня, 4 слота экипировки, под ними три сейв-слота (при гибели не пропадают);
    /// в центре — три слота оружия, рюкзак (12) и карманы: патроны, гранаты, лечение — по ячейке на вид, пустые тоже видны;
    /// ниже — сюжетные находки, если есть;
    /// справа — выбранный предмет: надеть/снять, взять ствол в слот или убрать, использовать (лечение), выбросить, в сейв.
    /// Интерфейс строится кодом при запуске (генератору нужно только повесить компонент и дать ссылки).
    /// </summary>
    public class RaidInventoryScreen : MonoBehaviour, IEscapeWindow
    {
        private enum Source
        {
            None,
            Backpack,
            Pocket,
            Equipped,
            Weapon,
            Safe,
            Story,
        }

        [SerializeField] private Inventory inventory;
        [SerializeField] private Health health;
        [SerializeField] private QuickHeal quickHeal;
        [SerializeField] private Transform player;
        [SerializeField] private ItemPickup pickupPrefab;
        [SerializeField] private Sprite panelSprite;
        [Tooltip("Окно навыков (кнопка «Навыки»)")]
        [SerializeField] private HeroSkillsWindow skillsWindow;
        [Tooltip("Что выключить, пока экран открыт (стрельба, ходьба, броски, лечение, обыск)")]
        [SerializeField] private Behaviour[] disableWhileOpen = new Behaviour[0];

        private readonly string[] slotKeys =
        {
            "ui.raid.bag.slot.head", "ui.raid.bag.slot.body", "ui.raid.bag.slot.legs", "ui.raid.bag.slot.feet",
            "ui.raid.bag.slot.melee",
        };

        private readonly Color cellColor = new Color(0.20f, 0.22f, 0.24f, 1f);
        private readonly Color cellSelectedColor = new Color(0.55f, 0.48f, 0.20f, 1f);
        private readonly Color safeCellColor = new Color(0.12f, 0.34f, 0.27f, 1f);
        private readonly Color storyCellColor = new Color(0.36f, 0.29f, 0.12f, 1f);
        private const int StoryCells = 7; // столько в игре разных сюжетных вещей

        private Text hint;
        private Text closeHint;
        private InputAction toggleAction;
        private InputAction closeAction;
        private Font font;

        private GameObject root;
        private Text healthText;
        private Text armorText;
        private Text backpackLabel;
        private Text throwLabel;
        private Text ammoLabel;
        private Text healLabel;
        private Text pocketNote;
        private PocketLimits pocketLimits;
        private bool touch;
        private Image detailsIcon;
        private Text detailsTitle;
        private Text detailsBody;
        private Text messageText;
        private Text storyLabel;
        private Text safeLabel;
        private Button equipButton;
        private Button useButton;
        private Button dropButton;
        private Button safeButton;
        private Text safeButtonText;
        private Text equipButtonText;
        private Text skillsButtonText;
        private static Color SkillsColor => new Color(0.55f, 0.45f, 0.15f);

        private readonly List<Cell> equipCells = new List<Cell>();
        private readonly List<Cell> backpackCells = new List<Cell>();
        private readonly List<Cell> pocketCells = new List<Cell>(); // по порядку PocketLimits.Items
        private readonly List<Cell> weaponCells = new List<Cell>();
        private readonly List<Cell> safeCells = new List<Cell>();
        private Transform safePanel;
        private readonly List<Cell> storyCells = new List<Cell>(); // сюжетное места в рюкзаке не занимает
        private Text weaponsLabel;
        private int swapFrom = -1; // ячейка рюкзака со стволом, которому игрок выбирает слот

        private WeaponCard card;
        private Button infoButton;
        private Source selectedSource = Source.None;
        private int selectedIndex = -1;
        private float savedTimeScale = 1f;
        private float messageUntil;

        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>Крестик окна — его подсвечивает обучение.</summary>
        public RectTransform CloseButton { get; private set; }

        private class Cell
        {
            public Image Background;
            public Image Icon;
            public Text Name;
            public Text Count;
        }

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            toggleAction = new InputAction("ToggleBag", InputActionType.Button);
            toggleAction.AddBinding("<Keyboard>/tab");
            toggleAction.AddBinding("<Keyboard>/i");
            toggleAction.AddBinding("<Gamepad>/select");
            KeyBindings.Track(toggleAction);
            closeAction = new InputAction("CloseBag", InputActionType.Button);
            closeAction.AddBinding("<Gamepad>/buttonEast");

            card = gameObject.AddComponent<WeaponCard>();
            pocketLimits = PocketLimits.Load();
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            BuildUi();
            RefreshHints();
            GameSettings.Changed += RefreshHints;
            root.SetActive(false);
        }

        private void OnEnable()
        {
            toggleAction.Enable();
            closeAction.Enable();
            if (inventory != null)
            {
                inventory.Changed += Refresh;
            }
        }

        void IEscapeWindow.Escape()
        {
            if (skillsWindow != null && skillsWindow.IsOpen)
            {
                skillsWindow.Escape();
                Refresh();
            }
            else
            {
                Close();
            }
        }

        private void OnDisable()
        {
            toggleAction.Disable();
            closeAction.Disable();
            if (inventory != null)
            {
                inventory.Changed -= Refresh;
            }
            if (IsOpen)
            {
                Close();
            }
        }

        /// <summary>Подсказки с клавишами: игрок мог сменить клавишу в настройках.</summary>
        private void RefreshHints()
        {
            hint.text = Loc.Get("ui.raid.bag.hint");
            closeHint.text = Loc.Get(FindAnyObjectByType<TouchControlsVisibility>() != null
                ? "ui.raid.bag.close_hint_touch" : "ui.raid.bag.close_hint");
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= RefreshHints;
            toggleAction.Dispose();
            closeAction.Dispose();
        }

        private void Update()
        {
            if (IsOpen && skillsWindow != null && skillsWindow.IsOpen)
            {
                if (toggleAction.WasPressedThisFrame() || closeAction.WasPressedThisFrame())
                {
                    skillsWindow.Close();
                    Refresh();
                }
                return;
            }

            if (toggleAction.WasPressedThisFrame())
            {
                if (IsOpen)
                {
                    Close();
                }
                else if (Time.timeScale > 0f) // открыта карта или пауза — не накладываемся
                {
                    Open();
                }
            }
            else if (IsOpen && closeAction.WasPressedThisFrame())
            {
                Close();
            }

            if (IsOpen && messageText.enabled && Time.unscaledTime >= messageUntil)
            {
                messageText.enabled = false;
            }
        }

        public void Open()
        {
            if (IsOpen || (health != null && !health.IsAlive))
            {
                return;
            }
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            foreach (Behaviour b in disableWhileOpen)
            {
                if (b != null)
                {
                    b.enabled = false;
                }
            }
            root.SetActive(true);
            selectedSource = Source.None;
            selectedIndex = -1;
            swapFrom = -1;
            messageText.enabled = false;
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            if (skillsWindow != null)
            {
                skillsWindow.Close();
            }
            card.Close();
            root.SetActive(false);
            Time.timeScale = savedTimeScale;
            foreach (Behaviour b in disableWhileOpen)
            {
                if (b != null)
                {
                    b.enabled = true;
                }
            }
        }

        /// <summary>Что нажать, чтобы взять ствол из рюкзака в руки (для обучения): его ячейка → «В руки» → слот на замену.</summary>
        public RectTransform HoldButton(ItemData gun)
        {
            if (!IsOpen)
            {
                return null;
            }
            if (swapFrom >= 0)
            {
                return weaponCells[0].Background.rectTransform; // там бесплатный пистолет
            }
            if (selectedSource == Source.Backpack && SelectedStack()?.item == gun)
            {
                return (RectTransform)equipButton.transform;
            }
            for (int i = 0; i < inventory.Slots.Count && i < backpackCells.Count; i++)
            {
                if (inventory.Slots[i].item == gun)
                {
                    return backpackCells[i].Background.rectTransform;
                }
            }
            return null;
        }

        // ---------- Данные ----------

        private ItemStack SelectedStack()
        {
            if (inventory == null || selectedIndex < 0)
            {
                return null;
            }
            if (selectedSource == Source.Weapon)
            {
                ItemStack held = HeldAt(selectedIndex);
                return held == null || held.IsEmpty ? null : held;
            }
            if (selectedSource == Source.Pocket)
            {
                return InPocket(PocketItem(selectedIndex));
            }
            IReadOnlyList<ItemStack> list = selectedSource switch
            {
                Source.Backpack => inventory.Slots,
                Source.Equipped => inventory.Equipped,
                Source.Safe => inventory.Safe,
                Source.Story => inventory.Story,
                _ => null,
            };
            if (list == null || selectedIndex >= list.Count || list[selectedIndex].IsEmpty)
            {
                return null;
            }
            return list[selectedIndex];
        }

        private ItemData PocketItem(int index) => pocketLimits.Items[index].item;

        /// <summary>Стопка этого вида в кармане; null — пусто.</summary>
        private ItemStack InPocket(ItemData item)
        {
            foreach (ItemStack stack in inventory.Pockets)
            {
                if (stack.item == item)
                {
                    return stack;
                }
            }
            return null;
        }

        /// <summary>Слот на экране → номер в <see cref="Inventory.Weapons"/>; -1 — бесплатный пистолет (он всегда первый).</summary>
        private int WeaponIndex(int cell) => inventory.HasStarterWeapon ? cell - 1 : cell;

        /// <summary>Что лежит в слоте оружия на экране; null — пусто.</summary>
        private ItemStack HeldAt(int cell)
        {
            int index = WeaponIndex(cell);
            if (index < 0)
            {
                ItemData pistol = GameSession.Instance.Items != null
                    ? GameSession.Instance.Items.GetById(Inventory.StarterWeaponId) : null;
                return pistol != null ? new ItemStack(pistol, 1) : null;
            }
            return index < inventory.Weapons.Count ? inventory.Weapons[index] : null;
        }

        private void Select(Source source, int index)
        {
            if (swapFrom >= 0)
            {
                int from = swapFrom;
                swapFrom = -1;
                messageText.enabled = false;
                if (source == Source.Weapon && inventory.HoldWeapon(from, WeaponIndex(index)))
                {
                    // Место в списке могло сдвинуться (ушёл пистолет) — показываем сам ствол
                    ItemData taken = inventory.Weapons[Mathf.Max(0, WeaponIndex(index) < 0 ? inventory.Weapons.Count - 1 : WeaponIndex(index))].item;
                    index = CellOf(taken);
                }
            }
            selectedSource = source;
            selectedIndex = index;
            Refresh();
        }

        private int CellOf(ItemData item)
        {
            for (int i = 0; i < Inventory.WeaponSlotCount; i++)
            {
                if (HeldAt(i)?.item == item)
                {
                    return i;
                }
            }
            return 0;
        }

        private void Refresh()
        {
            if (!IsOpen || inventory == null)
            {
                return;
            }

            if (health != null)
            {
                healthText.text = Loc.Format("ui.raid.bag.health", Mathf.CeilToInt(health.Current), Mathf.RoundToInt(health.Max));
            }
            armorText.text = Loc.Format("ui.raid.bag.armor", Mathf.RoundToInt(inventory.TotalArmor * 100f));
            backpackLabel.text = Loc.Format("ui.raid.bag.backpack", inventory.UsedSlots, inventory.SlotCount);
            ammoLabel.text = Loc.Get("ui.pocket.ammo");
            healLabel.text = Loc.Get("ui.pocket.heal");
            pocketNote.text = Loc.Get("ui.pocket.note");
            throwLabel.text = Loc.Format("ui.pocket.throwables", inventory.PocketThrowables, pocketLimits.ThrowableTotal);

            for (int i = 0; i < equipCells.Count; i++)
            {
                ItemStack s = i < inventory.Equipped.Count ? inventory.Equipped[i] : null;
                FillCell(equipCells[i], s, selectedSource == Source.Equipped && selectedIndex == i, Loc.Get(slotKeys[i]));
            }
            weaponsLabel.text = Loc.Get("ui.raid.bag.weapons");
            for (int i = 0; i < weaponCells.Count; i++)
            {
                ItemStack held = HeldAt(i);
                FillCell(weaponCells[i], held, selectedSource == Source.Weapon && selectedIndex == i, Loc.Get("ui.raid.bag.slot.weapon"));
                if (swapFrom >= 0)
                {
                    weaponCells[i].Background.color = cellSelectedColor; // «тапни, какой заменить»
                }
            }
            for (int i = 0; i < backpackCells.Count; i++)
            {
                bool exists = i < inventory.Slots.Count;
                backpackCells[i].Background.gameObject.SetActive(exists);
                if (exists)
                {
                    FillCell(backpackCells[i], inventory.Slots[i], selectedSource == Source.Backpack && selectedIndex == i, null);
                }
            }
            if (skillsButtonText != null)
            {
                int points = HeroProgress.Instance.PointsToSpend;
                skillsButtonText.GetComponentInParent<Button>(true).image.color = points > 0 ? MenuUi.AccentColor : SkillsColor;
                skillsButtonText.text = points > 0
                    ? Loc.Format("ui.raid.bag.skills_points", points)
                    : Loc.Get("ui.raid.bag.skills");
            }
            for (int i = 0; i < pocketCells.Count; i++)
            {
                FillPocket(pocketCells[i], PocketItem(i), selectedSource == Source.Pocket && selectedIndex == i);
            }

            LayoutSafe();
            safeLabel.text = Loc.Format("ui.raid.bag.safe", inventory.UsedSafeSlots, inventory.Safe.Count);
            for (int i = 0; i < safeCells.Count; i++)
            {
                FillCell(safeCells[i], inventory.Safe[i], selectedSource == Source.Safe && selectedIndex == i, null, safeCellColor);
            }

            int storyCount = Mathf.Min(inventory.Story.Count, storyCells.Count);
            storyLabel.enabled = storyCount > 0;
            float storyWidth = Mathf.Min(255f, (StoryRowWidth + 10f) / Mathf.Max(1, storyCount) - 10f);
            for (int i = 0; i < storyCells.Count; i++)
            {
                Cell cell = storyCells[i];
                cell.Background.gameObject.SetActive(i < storyCount);
                if (i < storyCount)
                {
                    RectTransform rect = cell.Background.rectTransform;
                    rect.anchoredPosition = new Vector2(StoryRowX + i * (storyWidth + 10f), rect.anchoredPosition.y);
                    rect.sizeDelta = new Vector2(storyWidth, rect.sizeDelta.y);
                    cell.Name.rectTransform.sizeDelta = new Vector2(storyWidth - 76f, cell.Name.rectTransform.sizeDelta.y);
                    cell.Count.rectTransform.sizeDelta = new Vector2(storyWidth - 10f, cell.Count.rectTransform.sizeDelta.y);
                    FillCell(cell, inventory.Story[i], selectedSource == Source.Story && selectedIndex == i, null, storyCellColor);
                }
            }

            RefreshDetails();
        }

        private void FillCell(Cell cell, ItemStack stack, bool selected, string emptyLabel) =>
            FillCell(cell, stack, selected, emptyLabel, cellColor);

        private void FillCell(Cell cell, ItemStack stack, bool selected, string emptyLabel, Color color)
        {
            bool empty = stack == null || stack.IsEmpty;
            cell.Background.color = selected ? cellSelectedColor : color;
            ItemIcon.Set(cell.Icon, empty ? null : stack.item);
            cell.Name.text = empty ? (emptyLabel ?? string.Empty) : UiFormat.ItemName(stack.item);
            cell.Name.color = empty ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            cell.Count.text = !empty && stack.count > 1 ? "×" + stack.count : string.Empty;
        }

        /// <summary>Ячейка кармана: вид и предел видны, даже когда пусто.</summary>
        private void FillPocket(Cell cell, ItemData item, bool selected)
        {
            int count = inventory.CountInPocket(item);
            int limit = pocketLimits.Of(item);
            cell.Background.color = selected ? cellSelectedColor : cellColor;
            ItemIcon.Set(cell.Icon, item);
            float alpha = count > 0 ? 1f : 0.3f;
            Color tint = cell.Icon.color;
            tint.a = alpha;
            cell.Icon.color = tint;
            cell.Name.text = Loc.Get(item.nameKey);
            cell.Name.color = new Color(1f, 1f, 1f, count > 0 ? 1f : 0.45f);
            cell.Count.text = UiFormat.OfLimit(count, limit);
            cell.Count.color = count >= limit ? FullColor : new Color(1f, 1f, 1f, count > 0 ? 1f : 0.6f);
        }

        private static Color FullColor => new Color(1f, 0.78f, 0.35f);

        /// <summary>Что это, сколько можно нести, как пользоваться и где взять — для любого вида из карманов, даже когда его нет.</summary>
        private void PocketDetails(ItemData item, List<string> lines)
        {
            lines.Add(Loc.Format("ui.pocket.carry", inventory.CountInPocket(item), pocketLimits.Of(item)));
            string kind = item.category == ItemCategory.Ammo ? "ammo" : item.category == ItemCategory.Throwable ? "throw" : "heal";
            lines.Add(Loc.Get("ui.pocket.how." + kind + (touch ? ".touch" : ".pc")));
            lines.Add(Loc.Get(pocketLimits.Items[selectedIndex].whereKey));
        }

        private void RefreshDetails()
        {
            ItemStack stack = SelectedStack();
            if (stack == null && selectedSource == Source.Pocket)
            {
                stack = new ItemStack(PocketItem(selectedIndex), 0); // пустой карман тоже рассказывает о себе
            }
            ItemIcon.Set(detailsIcon, stack?.item);
            if (stack == null)
            {
                detailsTitle.text = Loc.Get("ui.raid.bag.select");
                detailsBody.text = string.Empty;
                infoButton.gameObject.SetActive(false);
                equipButton.gameObject.SetActive(false);
                useButton.gameObject.SetActive(false);
                dropButton.gameObject.SetActive(false);
                safeButton.gameObject.SetActive(false);
                return;
            }

            ItemData item = stack.item;
            detailsTitle.text = UiFormat.ItemName(item);
            var lines = new List<string>();
            bool weapon = item.category == ItemCategory.Weapon && item.weapon != null;
            bool starter = weapon && selectedSource == Source.Weapon && WeaponIndex(selectedIndex) < 0;
            if (weapon)
            {
                WeaponStats data = WeaponStats.Of(item.weapon);
                string damage = Mathf.RoundToInt(data.Damage) + (data.Pellets > 1 ? " ×" + data.Pellets : string.Empty);
                lines.Add(Loc.Format("ui.raid.bag.stat.weapon", damage, data.Magazine));
                if (starter)
                {
                    lines.Add(Loc.Get("ui.raid.bag.starter"));
                }
                else if (selectedSource == Source.Backpack || selectedSource == Source.Safe)
                {
                    lines.Add(Loc.Get("ui.raid.bag.weapon_cargo"));
                }
            }
            if (item.melee != null)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.melee", Mathf.RoundToInt(item.melee.damage), item.melee.maxTargets));
                if (item.melee.bleedDps > 0f)
                {
                    lines.Add(Loc.Format("ui.raid.bag.stat.bleed", Mathf.RoundToInt(item.melee.bleedDps * item.melee.bleedTime), item.melee.bleedTime));
                }
                if (item.melee.stunTime > 0f)
                {
                    lines.Add(Loc.Format("ui.raid.bag.stat.stun", item.melee.stunTime));
                }
            }
            else if (item.category == ItemCategory.Equipment)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.armor", Mathf.RoundToInt(item.armor * 100f)));
            }
            if (item.healAmount > 0f)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.heal", Mathf.RoundToInt(Quests.LastingGifts.Heal(item.healAmount))));
            }
            bool pocket = selectedSource == Source.Pocket;
            if (pocket)
            {
                PocketDetails(item, lines);
            }
            else if (stack.count > 1)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.count", stack.count));
            }
            if (selectedSource == Source.Safe)
            {
                lines.Add(Loc.Get("ui.raid.bag.safe_note"));
            }
            else if (!pocket && item.category != ItemCategory.Equipment && ItemCard.Has(item))
            {
                lines.Add(Loc.Get(item.descriptionKey)); // материалы и детали: что это такое
            }
            detailsBody.text = string.Join("\n", lines);
            infoButton.gameObject.SetActive(WeaponCard.Has(item));
            detailsBody.rectTransform.sizeDelta = new Vector2(270f, WeaponCard.Has(item) ? 66f : pocket ? 222f : 130f);
            bool inSafe = selectedSource == Source.Safe;

            bool isEquipment = item.category == ItemCategory.Equipment && item.equipSlot != EquipmentSlot.None;
            bool canHold = weapon && Inventory.IsSlotWeapon(item) && (selectedSource == Source.Weapon || inventory.CountHeld(item) == 0);
            equipButton.gameObject.SetActive(!inSafe && (isEquipment || canHold && !starter));
            equipButtonText.text = Loc.Get(selectedSource == Source.Weapon ? "ui.raid.bag.stow"
                : canHold ? "ui.raid.bag.hold"
                : selectedSource == Source.Equipped ? "ui.raid.bag.unequip" : "ui.raid.bag.equip");
            useButton.gameObject.SetActive(item.healAmount > 0f && !stack.IsEmpty && (pocket || selectedSource == Source.Backpack || inSafe));
            dropButton.gameObject.SetActive(!starter && !item.IsStory && !stack.IsEmpty);
            safeButton.gameObject.SetActive(!starter && !stack.IsEmpty);
            safeButtonText.text = Loc.Get(inSafe ? "ui.raid.bag.from_safe" : "ui.raid.bag.to_safe");
        }

        /// <summary>Характеристики выбранного ствола; сравнение — с тем, что в руках, потом с остальными.</summary>
        private void ShowCard()
        {
            ItemData item = SelectedStack()?.item;
            var guns = new List<ItemData>();
            PlayerShooter shooter = inventory.GetComponent<PlayerShooter>();
            foreach (ItemStack held in inventory.Weapons)
            {
                guns.Insert(shooter != null && held.item.weapon == shooter.Weapon ? 0 : guns.Count, held.item);
            }
            guns.Add(GameSession.Instance.Items.GetById(Inventory.StarterWeaponId));
            card.Show(item, guns, false);
        }

        private void ShowMessage(string key) => ShowText(Loc.Get(key));

        private void ShowText(string text)
        {
            messageText.text = text;
            messageText.enabled = true;
            messageUntil = Time.unscaledTime + 2f;
        }

        // ---------- Действия ----------

        private void OnEquipPressed()
        {
            if (selectedSource == Source.Weapon)
            {
                if (!inventory.StowWeapon(WeaponIndex(selectedIndex)))
                {
                    ShowMessage("ui.raid.bag.no_space");
                }
                return;
            }
            if (selectedSource == Source.Backpack && Inventory.IsSlotWeapon(SelectedStack()?.item))
            {
                HoldSelected();
                return;
            }
            if (selectedSource == Source.Equipped)
            {
                if (!inventory.Unequip(selectedIndex))
                {
                    ShowMessage("ui.raid.bag.no_space");
                }
                return;
            }
            if (selectedSource == Source.Backpack)
            {
                ItemStack stack = SelectedStack();
                int equipIndex = stack != null ? (int)stack.item.equipSlot - 1 : -1;
                if (inventory.EquipFromBackpack(selectedIndex) && equipIndex >= 0)
                {
                    Select(Source.Equipped, equipIndex);
                }
            }
        }

        /// <summary>Ствол из рюкзака — в слот. Пустого слота нет — просим показать, какой ствол заменить.</summary>
        private void HoldSelected()
        {
            ItemData item = SelectedStack().item;
            if (inventory.Weapons.Count < Inventory.WeaponSlotCount - 1)
            {
                if (inventory.HoldWeapon(selectedIndex))
                {
                    Select(Source.Weapon, CellOf(item));
                }
                return;
            }
            swapFrom = selectedIndex;
            ShowMessage("ui.raid.bag.pick_slot");
            messageUntil = float.PositiveInfinity;
            Refresh();
        }

        private void OpenSkills()
        {
            if (skillsWindow != null)
            {
                skillsWindow.Open();
            }
        }

        private void OnUsePressed()
        {
            ItemStack stack = SelectedStack();
            if (stack == null || quickHeal == null)
            {
                return;
            }
            if (!quickHeal.UseItem(stack.item))
            {
                ShowMessage("ui.raid.bag.full_health");
            }
            Refresh();
        }

        /// <summary>В сейв-слот или обратно.</summary>
        private void OnSafePressed()
        {
            ItemStack stack = SelectedStack();
            if (stack == null)
            {
                return;
            }
            if (selectedSource == Source.Safe)
            {
                if (inventory.TakeOutOfSafe(selectedIndex) == 0)
                {
                    ShowText(UiFormat.NoRoom(stack.item, inventory.CountInPocket(stack.item)));
                }
                return;
            }
            ItemData item = stack.item;
            if (inventory.MoveToSafe(stack) == 0)
            {
                ShowMessage("ui.raid.bag.safe_full");
                return;
            }
            if (SelectedStack()?.item != item) // ушло целиком — показываем, куда
            {
                for (int i = 0; i < inventory.Safe.Count; i++)
                {
                    if (inventory.Safe[i].item == item)
                    {
                        Select(Source.Safe, i);
                        return;
                    }
                }
            }
        }

        private void OnDropPressed()
        {
            ItemStack taken = selectedSource switch
            {
                Source.Equipped => inventory.TakeEquipped(selectedIndex),
                Source.Backpack => inventory.TakeStack(selectedIndex),
                Source.Pocket => inventory.TakePocket(PocketItem(selectedIndex)),
                Source.Weapon => inventory.TakeWeapon(WeaponIndex(selectedIndex)),
                Source.Safe => inventory.TakeSafeStack(selectedIndex),
                _ => null,
            };
            if (taken == null || taken.IsEmpty)
            {
                return;
            }
            if (pickupPrefab != null && player != null)
            {
                Vector3 position = player.position + player.forward * 1.6f;
                position.y = 0.35f;
                ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
                pickup.Setup(taken.item, taken.count);
                pickup.MarkDropped();
            }
            selectedSource = Source.None;
            selectedIndex = -1;
            Refresh();
        }

        // ---------- Построение интерфейса ----------

        private const float StoryRowX = 460f;
        private const float StoryRowWidth = 1070f;

        /// <summary>Клетки сейв-слотов. Рюкзак узнаёт их число позже, чем строится окно, поэтому здесь, а не в BuildUi. Четвёртый слот — жетон Бенно.</summary>
        private void LayoutSafe()
        {
            int count = inventory.Safe.Count;
            if (safeCells.Count == count)
            {
                return;
            }
            foreach (Cell old in safeCells)
            {
                Destroy(old.Background.gameObject);
            }
            safeCells.Clear();
            float narrow = count > Inventory.SafeSlotCount ? 0.8f : 1f;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                safeCells.Add(CreateCell("Safe_" + i, safePanel, 30f + i * 130f * narrow, -746f, 120f * narrow, 120f, () => Select(Source.Safe, index), wide: false));
            }
        }

        private void BuildUi()
        {
            // Подсказка в углу (видна всегда)
            hint = CreateText("BagHint", transform, string.Empty, 24, TextAnchor.UpperLeft);
            SetRect(hint.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -126f), new Vector2(420f, 36f), new Vector2(0f, 1f));
            hint.color = new Color(1f, 1f, 1f, 0.6f);
            hint.gameObject.SetActive(FindAnyObjectByType<TouchControlsVisibility>() == null); // на телефоне нет Tab, есть кнопка-рюкзак

            root = new GameObject("BagScreen", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(transform, false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f); // перекрывает клики по игре

            Image panel = CreateImage("Panel", root.transform, new Color(0.10f, 0.11f, 0.12f, 0.96f));
            RectTransform p = panel.rectTransform;
            p.anchorMin = p.anchorMax = new Vector2(0.5f, 0.5f);
            p.pivot = new Vector2(0.5f, 0.5f);
            p.sizeDelta = new Vector2(1560f, 1010f);
            p.anchoredPosition = Vector2.zero;
            Transform t = panel.transform;

            Text title = CreateText("Title", t, Loc.Get("ui.raid.bag.title"), 40, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 30f, -20f, 260f, 56f);

            Button skills = CreateButton("Skills", t, Loc.Get("ui.raid.bag.skills"), SkillsColor, OpenSkills);
            skillsButtonText = skills.GetComponentInChildren<Text>();
            Place((RectTransform)skills.transform, 300f, -18f, 320f, 60f);

            closeHint = CreateText("CloseHint", t, string.Empty, 22, TextAnchor.MiddleRight);
            closeHint.color = new Color(1f, 1f, 1f, 0.5f);
            Place(closeHint.rectTransform, 900f, -26f, 520f, 44f);
            Button close = CreateButton("Close", t, "X", new Color(0.45f, 0.15f, 0.12f), Close);
            CloseButton = (RectTransform)close.transform;
            Place((RectTransform)close.transform, 1470f, -16f, 70f, 60f);

            // Герой
            Text heroLabel = CreateText("HeroLabel", t, Loc.Get("ui.raid.bag.hero"), 30, TextAnchor.MiddleLeft);
            heroLabel.fontStyle = FontStyle.Bold;
            Place(heroLabel.rectTransform, 30f, -90f, 400f, 40f);
            healthText = CreateText("Health", t, string.Empty, 26, TextAnchor.MiddleLeft);
            Place(healthText.rectTransform, 30f, -135f, 400f, 36f);
            armorText = CreateText("Armor", t, string.Empty, 26, TextAnchor.MiddleLeft);
            armorText.color = new Color(0.65f, 0.8f, 1f);
            Place(armorText.rectTransform, 30f, -175f, 400f, 36f);
            for (int i = 0; i < Inventory.EquipmentCount; i++)
            {
                int index = i;
                equipCells.Add(CreateCell("Equip_" + i, t, 30f, -222f - i * 97f, 400f, 92f,
                    () => Select(Source.Equipped, index), wide: true));
            }

            // Оружие: три слота, первый — бесплатный пистолет, пока его не заменили
            const float gridX = 460f;
            const float cell = 120f;
            const float step = 130f;
            const float smallCell = 90f; // рюкзак и карманы — по восемь в ряд
            const float smallHeight = 114f;
            const float smallStep = 97.5f;
            const float weaponWidth = 250f;
            weaponsLabel = CreateText("WeaponsLabel", t, string.Empty, 28, TextAnchor.MiddleLeft);
            weaponsLabel.fontStyle = FontStyle.Bold;
            Place(weaponsLabel.rectTransform, gridX, -90f, 600f, 40f);
            for (int i = 0; i < Inventory.WeaponSlotCount; i++)
            {
                int index = i;
                weaponCells.Add(CreateCell("Slot_Weapon_" + i, t, gridX + i * (weaponWidth + 10f), -140f, weaponWidth, 100f,
                    () => Select(Source.Weapon, index), wide: true));
            }

            // Рюкзак 8×2: 12 ячеек и до 4 от «Грузоподъёмности», лишние прячутся. С «Разгрузкой» Гордона — 9×2, ячейки чуть уже
            backpackLabel = CreateText("BackpackLabel", t, string.Empty, 28, TextAnchor.MiddleLeft);
            backpackLabel.fontStyle = FontStyle.Bold;
            Place(backpackLabel.rectTransform, gridX, -250f, 600f, 40f);
            int row = LastingGifts.PackSlots > 0 ? 9 : 8;
            for (int i = 0; i < row * 2; i++)
            {
                int index = i;
                backpackCells.Add(CreateCell("Backpack_" + i, t, gridX + (i % row) * smallStep * 8f / row, -292f - (i / row) * (smallHeight + 7f),
                    smallCell * 8f / row, smallHeight, () => Select(Source.Backpack, index), wide: false));
            }

            // Карманы: ряд патронов, под ним гранаты и лечение
            ammoLabel = Label("AmmoLabel", gridX, -534f, 780f);
            throwLabel = Label("ThrowLabel", gridX, -694f, 290f);
            healLabel = Label("HealLabel", gridX + 3.2f * smallStep, -694f, 200f);
            int ammo = 0, throwables = 0, heals = 0, ammoKinds = 0;
            foreach (PocketLimits.Entry entry in pocketLimits.Items)
            {
                ammoKinds += entry.item.category == ItemCategory.Ammo ? 1 : 0;
            }
            float squeeze = Mathf.Min(1f, 8f / Mathf.Max(1, ammoKinds)); // ряд патронов — ровно по ширине рюкзака
            for (int i = 0; i < pocketLimits.Items.Count; i++)
            {
                int index = i;
                ItemCategory category = PocketItem(i).category;
                float column = category == ItemCategory.Ammo ? ammo++ : category == ItemCategory.Throwable ? throwables++ : 3.2f + heals++;
                float fit = category == ItemCategory.Ammo ? squeeze : 1f;
                pocketCells.Add(CreateCell("Pocket_" + i, t, gridX + column * smallStep * fit, category == ItemCategory.Ammo ? -572f : -732f,
                    smallCell * fit, smallHeight, () => Select(Source.Pocket, index), wide: false));
            }
            pocketNote = CreateText("PocketNote", t, Loc.Get("ui.pocket.note"), 20, TextAnchor.UpperLeft);
            pocketNote.color = new Color(1f, 1f, 1f, 0.6f);
            pocketNote.resizeTextForBestFit = true;
            pocketNote.resizeTextMinSize = 14;
            pocketNote.resizeTextMaxSize = 20;
            Place(pocketNote.rectTransform, gridX + 5.35f * smallStep, -700f, 256f, 146f);

            Text Label(string labelName, float x, float y, float width)
            {
                Text label = CreateText(labelName, t, string.Empty, 26, TextAnchor.MiddleLeft);
                label.fontStyle = FontStyle.Bold;
                Place(label.rectTransform, x, y, width, 36f);
                return label;
            }

            // Сейв-слоты — под героем, в один ряд с гранатами
            safeLabel = CreateText("SafeLabel", t, string.Empty, 28, TextAnchor.MiddleLeft);
            safeLabel.fontStyle = FontStyle.Bold;
            safeLabel.color = new Color(0.55f, 0.95f, 0.75f);
            Place(safeLabel.rectTransform, 30f, -698f, 400f, 40f);
            safePanel = t;
            Text safeNote = CreateText("SafeNote", t, Loc.Get("ui.raid.bag.safe_hint"), 22, TextAnchor.UpperLeft);
            safeNote.color = new Color(1f, 1f, 1f, 0.6f);
            Place(safeNote.rectTransform, 30f, -876f, 400f, 90f);

            // Сюжетные находки: видны, только когда есть
            storyLabel = CreateText("StoryLabel", t, Loc.Get("ui.raid.bag.story_title"), 22, TextAnchor.MiddleLeft);
            storyLabel.color = new Color(1f, 0.86f, 0.42f);
            Place(storyLabel.rectTransform, StoryRowX, -872f, StoryRowWidth, 30f);
            for (int i = 0; i < StoryCells; i++)
            {
                int index = i;
                Cell c = CreateCell("Story_" + i, t, StoryRowX, -906f, 255f, 80f, () => Select(Source.Story, index), wide: true);
                Place(c.Icon.rectTransform, 6f, -10f, 60f, 60f);
                Place(c.Name.rectTransform, 70f, -4f, 179f, 72f);
                c.Name.resizeTextForBestFit = true;
                c.Name.resizeTextMinSize = 12;
                c.Name.resizeTextMaxSize = 22;
                storyCells.Add(c);
            }

            // Выбранный предмет
            const float detailsX = 1270f;
            // Значок ствола — тоже кнопка характеристик
            infoButton = CreateButton("WeaponInfo", t, Loc.Get("ui.weapon.info"), new Color(0.55f, 0.45f, 0.15f), ShowCard);
            Place((RectTransform)infoButton.transform, detailsX, -330f, 260f, 70f);
            detailsIcon = CreateImage("DetailsIcon", t, Color.white);
            Place(detailsIcon.rectTransform, detailsX + 84f, -164f, 92f, 92f);
            detailsTitle = CreateText("DetailsTitle", t, string.Empty, 28, TextAnchor.UpperLeft);
            detailsTitle.fontStyle = FontStyle.Bold;
            Place(detailsTitle.rectTransform, detailsX, -90f, 270f, 74f);
            detailsBody = CreateText("DetailsBody", t, string.Empty, 24, TextAnchor.UpperLeft);
            detailsBody.resizeTextForBestFit = true;
            detailsBody.resizeTextMinSize = 16;
            detailsBody.resizeTextMaxSize = 24;
            Place(detailsBody.rectTransform, detailsX, -262f, 270f, 130f);

            equipButton = CreateButton("Equip", t, string.Empty, new Color(0.25f, 0.45f, 0.7f), OnEquipPressed);
            equipButtonText = equipButton.GetComponentInChildren<Text>();
            Place((RectTransform)equipButton.transform, detailsX, -410f, 260f, 70f);
            useButton = CreateButton("Use", t, Loc.Get("ui.raid.bag.use"), new Color(0.25f, 0.6f, 0.3f), OnUsePressed);
            Place((RectTransform)useButton.transform, detailsX, -490f, 260f, 70f);
            dropButton = CreateButton("Drop", t, Loc.Get("ui.raid.bag.drop"), new Color(0.55f, 0.25f, 0.2f), OnDropPressed);
            Place((RectTransform)dropButton.transform, detailsX, -570f, 260f, 70f);
            safeButton = CreateButton("ToSafe", t, string.Empty, new Color(0.13f, 0.45f, 0.35f), OnSafePressed);
            safeButtonText = safeButton.GetComponentInChildren<Text>();
            Place((RectTransform)safeButton.transform, detailsX, -650f, 260f, 70f);

            messageText = CreateText("Message", t, string.Empty, 26, TextAnchor.UpperCenter);
            messageText.color = new Color(1f, 0.7f, 0.3f);
            messageText.resizeTextForBestFit = true;
            messageText.resizeTextMinSize = 16;
            messageText.resizeTextMaxSize = 26;
            Place(messageText.rectTransform, detailsX, -732f, 260f, 134f);
            messageText.enabled = false;
        }

        private Cell CreateCell(string cellName, Transform parent, float x, float y, float w, float h,
            UnityEngine.Events.UnityAction onClick, bool wide)
        {
            Button button = CreateButton(cellName, parent, string.Empty, cellColor, onClick);
            var rect = (RectTransform)button.transform;
            Place(rect, x, y, w, h);
            DestroyImmediate(button.GetComponentInChildren<Text>().gameObject);

            var c = new Cell { Background = button.GetComponent<Image>() };
            c.Icon = CreateImage("ItemIcon", button.transform, Color.white);
            c.Name = CreateText("Name", button.transform, string.Empty, wide ? 24 : 17, wide ? TextAnchor.MiddleLeft : TextAnchor.LowerCenter);
            c.Count = CreateText("Count", button.transform, string.Empty, 22, TextAnchor.UpperRight);
            c.Count.fontStyle = FontStyle.Bold;

            if (wide)
            {
                Place(c.Icon.rectTransform, 10f, -(h - 80f) * 0.5f, 80f, 80f);
                Place(c.Name.rectTransform, 100f, -6f, w - 110f, h - 12f);
            }
            else
            {
                Place(c.Icon.rectTransform, (w - 72f) * 0.5f, w < 100f ? -8f : -4f, 72f, 72f);
                Place(c.Name.rectTransform, 4f, -76f, w - 8f, h - 79f);
                c.Name.resizeTextForBestFit = true;
                c.Name.resizeTextMinSize = 11;
                c.Name.resizeTextMaxSize = 17;
            }
            Place(c.Count.rectTransform, 4f, -4f, w - 10f, 30f);
            c.Count.resizeTextForBestFit = true; // «240/240»
            c.Count.resizeTextMinSize = 14;
            c.Count.resizeTextMaxSize = 22;
            c.Count.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
            return c;
        }

        private Button CreateButton(string buttonName, Transform parent, string label, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            Image image = CreateImage(buttonName, parent, color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            button.onClick.AddListener(onClick);

            Text text = CreateText("Label", image.transform, label, 26, TextAnchor.MiddleCenter);
            RectTransform r = text.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            return button;
        }

        private Image CreateImage(string imageName, Transform parent, Color color)
        {
            var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            if (panelSprite != null)
            {
                image.sprite = panelSprite;
                image.type = Image.Type.Sliced;
            }
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text CreateText(string textName, Transform parent, string value, int size, TextAnchor anchor)
        {
            var go = new GameObject(textName, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.text = value;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        /// <summary>Позиция от левого верхнего угла родителя.</summary>
        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            SetRect(rect, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
        }

        private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
