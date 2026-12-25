using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Combat;
using SurvivalLife.Items;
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
    /// Слева — герой: здоровье, броня, 4 слота экипировки; в центре — три слота оружия, рюкзак (12) и подсумок (6);
    /// справа — выбранный предмет: надеть/снять, взять ствол в слот или убрать, использовать (лечение), выбросить.
    /// Интерфейс строится кодом при запуске (генератору нужно только повесить компонент и дать ссылки).
    /// </summary>
    public class RaidInventoryScreen : MonoBehaviour, IEscapeWindow
    {
        private enum Source
        {
            None,
            Backpack,
            Pouch,
            Equipped,
            Weapon,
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
        };

        private readonly Color cellColor = new Color(0.20f, 0.22f, 0.24f, 1f);
        private readonly Color cellSelectedColor = new Color(0.55f, 0.48f, 0.20f, 1f);

        private Text hint;
        private Text closeHint;
        private InputAction toggleAction;
        private InputAction closeAction;
        private Font font;

        private GameObject root;
        private Text healthText;
        private Text armorText;
        private Text backpackLabel;
        private Text pouchLabel;
        private Image detailsIcon;
        private Text detailsTitle;
        private Text detailsBody;
        private Text messageText;
        private Text storyText; // сюжетные находки: своих ячеек у них нет
        private Button equipButton;
        private Button useButton;
        private Button dropButton;
        private Text equipButtonText;
        private Text skillsButtonText;

        private readonly List<Cell> equipCells = new List<Cell>();
        private readonly List<Cell> backpackCells = new List<Cell>();
        private readonly List<Cell> pouchCells = new List<Cell>();
        private readonly List<Cell> weaponCells = new List<Cell>();
        private Text weaponsLabel;
        private int swapFrom = -1; // ячейка рюкзака со стволом, которому игрок выбирает слот

        private Source selectedSource = Source.None;
        private int selectedIndex = -1;
        private float savedTimeScale = 1f;
        private float messageUntil;

        public bool IsOpen => root != null && root.activeSelf;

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
            storyText.enabled = !messageText.enabled;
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
            IReadOnlyList<ItemStack> list = selectedSource switch
            {
                Source.Backpack => inventory.Slots,
                Source.Pouch => inventory.AmmoSlots,
                Source.Equipped => inventory.Equipped,
                _ => null,
            };
            if (list == null || selectedIndex >= list.Count || list[selectedIndex].IsEmpty)
            {
                return null;
            }
            return list[selectedIndex];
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
            pouchLabel.text = Loc.Format("ui.raid.bag.pouch", inventory.UsedAmmoSlots, inventory.AmmoSlotCount);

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
                int points = HeroProgress.Instance.UnspentPoints;
                skillsButtonText.text = points > 0
                    ? Loc.Format("ui.raid.bag.skills_points", points)
                    : Loc.Get("ui.raid.bag.skills");
            }
            for (int i = 0; i < pouchCells.Count; i++)
            {
                ItemStack s = i < inventory.AmmoSlots.Count ? inventory.AmmoSlots[i] : null;
                FillCell(pouchCells[i], s, selectedSource == Source.Pouch && selectedIndex == i, null);
            }

            var story = new List<string>();
            foreach (ItemStack s in inventory.Story)
            {
                story.Add(Loc.Get(s.item.nameKey) + (s.count > 1 ? " ×" + s.count : string.Empty));
            }
            storyText.text = story.Count > 0 ? Loc.Format("ui.raid.bag.story", string.Join(", ", story)) : string.Empty;

            RefreshDetails();
        }

        private void FillCell(Cell cell, ItemStack stack, bool selected, string emptyLabel)
        {
            bool empty = stack == null || stack.IsEmpty;
            cell.Background.color = selected ? cellSelectedColor : cellColor;
            ItemIcon.Set(cell.Icon, empty ? null : stack.item);
            cell.Name.text = empty ? (emptyLabel ?? string.Empty) : UiFormat.ItemName(stack.item);
            cell.Name.color = empty ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            cell.Count.text = !empty && stack.count > 1 ? "×" + stack.count : string.Empty;
        }

        private void RefreshDetails()
        {
            ItemStack stack = SelectedStack();
            ItemIcon.Set(detailsIcon, stack?.item);
            if (stack == null)
            {
                detailsTitle.text = Loc.Get("ui.raid.bag.select");
                detailsBody.text = string.Empty;
                equipButton.gameObject.SetActive(false);
                useButton.gameObject.SetActive(false);
                dropButton.gameObject.SetActive(false);
                return;
            }

            ItemData item = stack.item;
            detailsTitle.text = UiFormat.ItemName(item);
            var lines = new List<string>();
            bool weapon = item.category == ItemCategory.Weapon && item.weapon != null;
            bool starter = weapon && selectedSource == Source.Weapon && WeaponIndex(selectedIndex) < 0;
            if (weapon)
            {
                WeaponData data = item.weapon;
                string damage = Mathf.RoundToInt(data.damage) + (data.pelletsPerShot > 1 ? " ×" + data.pelletsPerShot : string.Empty);
                lines.Add(Loc.Format("ui.raid.bag.stat.weapon", damage, data.magazineSize));
                if (starter)
                {
                    lines.Add(Loc.Get("ui.raid.bag.starter"));
                }
                else if (selectedSource == Source.Backpack)
                {
                    lines.Add(Loc.Get("ui.raid.bag.weapon_cargo"));
                }
            }
            if (item.category == ItemCategory.Equipment)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.armor", Mathf.RoundToInt(item.armor * 100f)));
            }
            if (item.healAmount > 0f)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.heal", Mathf.RoundToInt(item.healAmount)));
            }
            if (stack.count > 1)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.count", stack.count));
            }
            detailsBody.text = string.Join("\n", lines);

            bool isEquipment = item.category == ItemCategory.Equipment && item.equipSlot != EquipmentSlot.None;
            bool canHold = weapon && Inventory.IsSlotWeapon(item) && (selectedSource == Source.Weapon || inventory.CountHeld(item) == 0);
            equipButton.gameObject.SetActive(isEquipment && selectedSource != Source.Pouch || canHold && !starter);
            equipButtonText.text = Loc.Get(selectedSource == Source.Weapon ? "ui.raid.bag.stow"
                : canHold ? "ui.raid.bag.hold"
                : selectedSource == Source.Equipped ? "ui.raid.bag.unequip" : "ui.raid.bag.equip");
            useButton.gameObject.SetActive(item.healAmount > 0f && selectedSource == Source.Backpack);
            dropButton.gameObject.SetActive(!starter);
        }

        private void ShowMessage(string key)
        {
            messageText.text = Loc.Get(key);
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

        private void OnDropPressed()
        {
            ItemStack taken = selectedSource switch
            {
                Source.Equipped => inventory.TakeEquipped(selectedIndex),
                Source.Backpack => inventory.TakeStack(false, selectedIndex),
                Source.Pouch => inventory.TakeStack(true, selectedIndex),
                Source.Weapon => inventory.TakeWeapon(WeaponIndex(selectedIndex)),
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

            Button skills = CreateButton("Skills", t, Loc.Get("ui.raid.bag.skills"), new Color(0.55f, 0.45f, 0.15f), OpenSkills);
            skillsButtonText = skills.GetComponentInChildren<Text>();
            Place((RectTransform)skills.transform, 300f, -18f, 320f, 60f);

            closeHint = CreateText("CloseHint", t, string.Empty, 22, TextAnchor.MiddleRight);
            closeHint.color = new Color(1f, 1f, 1f, 0.5f);
            Place(closeHint.rectTransform, 900f, -26f, 520f, 44f);
            Button close = CreateButton("Close", t, "X", new Color(0.45f, 0.15f, 0.12f), Close);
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
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                equipCells.Add(CreateCell("Equip_" + i, t, 30f, -230f - i * 120f, 400f, 110f,
                    () => Select(Source.Equipped, index), wide: true));
            }

            // Оружие: три слота, первый — бесплатный пистолет, пока его не заменили
            const float gridX = 460f;
            const float cell = 120f;
            const float step = 130f;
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

            // Рюкзак 6×2 и подсумок 6×1
            backpackLabel = CreateText("BackpackLabel", t, string.Empty, 28, TextAnchor.MiddleLeft);
            backpackLabel.fontStyle = FontStyle.Bold;
            Place(backpackLabel.rectTransform, gridX, -252f, 600f, 40f);
            // До 18 ячеек: 12 + «Грузоподъёмность»; лишние прячутся
            for (int i = 0; i < 18; i++)
            {
                int index = i;
                backpackCells.Add(CreateCell("Backpack_" + i, t, gridX + (i % 6) * step, -300f - (i / 6) * step,
                    cell, cell, () => Select(Source.Backpack, index), wide: false));
            }
            pouchLabel = CreateText("PouchLabel", t, string.Empty, 28, TextAnchor.MiddleLeft);
            pouchLabel.fontStyle = FontStyle.Bold;
            Place(pouchLabel.rectTransform, gridX, -698f, 600f, 40f);
            for (int i = 0; i < 6; i++)
            {
                int index = i;
                pouchCells.Add(CreateCell("Pouch_" + i, t, gridX + i * step, -746f, cell, cell,
                    () => Select(Source.Pouch, index), wide: false));
            }

            // Выбранный предмет
            const float detailsX = 1270f;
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

            messageText = CreateText("Message", t, string.Empty, 26, TextAnchor.MiddleCenter);
            messageText.color = new Color(1f, 0.7f, 0.3f);
            Place(messageText.rectTransform, 460f, -890f, 1050f, 50f);
            messageText.enabled = false;
            storyText = CreateText("Story", t, string.Empty, 24, TextAnchor.MiddleLeft);
            storyText.color = new Color(1f, 0.86f, 0.42f);
            storyText.resizeTextForBestFit = true;
            storyText.resizeTextMinSize = 14;
            storyText.resizeTextMaxSize = 24;
            Place(storyText.rectTransform, 460f, -890f, 1050f, 50f);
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
                Place(c.Icon.rectTransform, (w - 72f) * 0.5f, -4f, 72f, 72f);
                Place(c.Name.rectTransform, 4f, -76f, w - 8f, h - 79f);
                c.Name.resizeTextForBestFit = true;
                c.Name.resizeTextMinSize = 11;
                c.Name.resizeTextMaxSize = 17;
            }
            Place(c.Count.rectTransform, 4f, -4f, w - 10f, 30f);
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
