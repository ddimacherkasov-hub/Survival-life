using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Панель предметов над слотами оружия: патроны к стволу в руках (по видам), броски и лечение — с количеством, без рюкзака.
    /// Нажать на патроны или бросок — выбрать их, на бинт или аптечку — вылечиться. Выбранное подсвечено.
    /// На ПК на ячейке видна клавиша: на патронах и бросках — та, что переключит на них, на лечении — чем вылечит кнопка.
    /// Ставит себя сама рядом с <see cref="AmmoHud"/>: пересоздавать сцены не нужно.
    /// </summary>
    public class ItemBarHud : MonoBehaviour
    {
        private const float CellWidth = 64f;
        private const float CellHeight = 64f;
        private const float Gap = 6f;
        private const float GroupGap = 18f;
        private const float Bottom = 112f; // над слотами оружия
        private const float TouchShift = 40f; // от кнопки «Удар» в сторону стика
        private const float CaptionSeconds = 1.6f;

        private static Color IdleColor => new Color(0.30f, 0.285f, 0.255f, 0.92f);
        private static Color SelectedColor => new Color(0.62f, 0.42f, 0.12f, 0.95f);
        private static Color EmptyCountColor => new Color(1f, 0.45f, 0.35f);

        private enum Group { Ammo, Throwable, Heal, Call }

        private class Cell
        {
            public RectTransform Rect;
            public Image Back;
            public Image Icon;
            public Text Key;
            public Text Count;
            public ItemData Item;
            public Group Group;
            public Raid.IRaidCall Call; // null — общая кнопка «Вызов»
        }

        private readonly List<Cell> cells = new List<Cell>();
        private readonly List<ItemData> healing = new List<ItemData>();
        private PlayerShooter shooter;
        private GrenadeThrower thrower;
        private QuickHeal heal;
        private Health health;
        private Inventory inventory;
        private Text caption;
        private float captionUntil;
        private ItemData shownAmmo;
        private ItemData shownThrowable;
        private WeaponData shownWeapon;
        private bool touch;
        private bool dirty = true;
        private int used;
        private float width;

        public static void Install(Transform canvas, PlayerShooter shooter)
        {
            if (canvas == null || shooter == null || canvas.Find("ItemBar") != null ||
                !shooter.TryGetComponent(out Inventory inventory))
            {
                return;
            }
            var go = new GameObject("ItemBar", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.AddComponent<ItemBarHud>().Build(shooter, inventory);
            ThrowableHud old = canvas.GetComponentInChildren<ThrowableHud>(true);
            if (old != null)
            {
                old.Hide();
            }
        }

        private void Build(PlayerShooter owner, Inventory pack)
        {
            shooter = owner;
            inventory = pack;
            shooter.TryGetComponent(out thrower);
            shooter.TryGetComponent(out heal);
            shooter.TryGetComponent(out health);
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            MenuUi.Rect(gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, Bottom), new Vector2(0f, CellHeight));
            caption = MenuUi.Heading(transform, "Caption", string.Empty, 22, TextAnchor.MiddleCenter,
                new Vector2(0f, CellHeight * 0.5f + 16f), new Vector2(560f, 30f));

            shooter.AmmoChanged += MarkDirty;
            inventory.Changed += MarkDirty;
            GameSettings.Changed += MarkDirty;
            if (thrower != null)
            {
                thrower.SelectionChanged += MarkDirty;
            }
            if (health != null)
            {
                health.Damaged += OnHealthChanged;
                health.Healed += OnHealthChanged;
            }
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= MarkDirty;
            if (shooter != null)
            {
                shooter.AmmoChanged -= MarkDirty;
            }
            if (inventory != null)
            {
                inventory.Changed -= MarkDirty;
            }
            if (thrower != null)
            {
                thrower.SelectionChanged -= MarkDirty;
            }
            if (health != null)
            {
                health.Damaged -= OnHealthChanged;
                health.Healed -= OnHealthChanged;
            }
        }

        private void MarkDirty() => dirty = true;

        /// <summary>Собрать ряд заново: подарок дали или уже потратили.</summary>
        public void Redraw() => dirty = true;

        // От здоровья зависит, чем вылечит кнопка
        private void OnHealthChanged(float amount) => dirty = true;

        private void LateUpdate()
        {
            if (dirty && shooter != null && inventory != null)
            {
                dirty = false;
                Refresh();
            }
            float left = captionUntil - Time.unscaledTime;
            if (caption.enabled != left > 0f)
            {
                caption.enabled = left > 0f;
            }
            if (left > 0f)
            {
                Color color = caption.color;
                color.a = Mathf.Clamp01(left / 0.4f);
                caption.color = color;
            }
        }

        /// <summary>Ячейка предмета на панели (обучение подсвечивает её); null — его там нет.</summary>
        public RectTransform CellOf(ItemData item)
        {
            for (int i = 0; i < used; i++)
            {
                if (cells[i].Item == item)
                {
                    return cells[i].Rect;
                }
            }
            return null;
        }

        // ---------- Содержимое ----------

        private void Refresh()
        {
            used = 0;
            width = 0f;
            ItemData ammo = shooter.CurrentAmmoItem;
            ItemData nextAmmo = shooter.NextAmmo();
            foreach (ItemData item in shooter.AmmoOptions())
            {
                AddCell(Group.Ammo, item, item == ammo, item == nextAmmo ? "ammo" : null);
            }
            if (thrower != null)
            {
                ItemData next = thrower.NextItem();
                foreach (ItemData item in thrower.Available())
                {
                    bool selected = item == thrower.SelectedItem;
                    AddCell(Group.Throwable, item, selected, selected ? "grenade" : item == next ? "grenade_next" : null);
                }
            }
            CollectHealing();
            ItemData best = heal != null ? heal.Best : null;
            foreach (ItemData item in healing)
            {
                AddCell(Group.Heal, item, false, item == best ? "heal" : null);
            }
            AddCalls();
            Place();
            AnnounceChange(ammo);
        }

        private void CollectHealing()
        {
            healing.Clear();
            CollectHealing(inventory.Pockets);
            CollectHealing(inventory.Safe);
            healing.Sort((a, b) => a.healAmount.CompareTo(b.healAmount));
        }

        private void CollectHealing(IReadOnlyList<ItemStack> slots)
        {
            foreach (ItemStack stack in slots)
            {
                if (!stack.IsEmpty && stack.item.category == ItemCategory.Medical && stack.item.healAmount > 0f && !healing.Contains(stack.item))
                {
                    healing.Add(stack.item);
                }
            }
        }

        private void AddCell(Group group, ItemData item, bool selected, string keyId)
        {
            if (used == cells.Count)
            {
                cells.Add(CreateCell());
            }
            Cell cell = cells[used];
            if (used > 0)
            {
                width += cells[used - 1].Group == group ? Gap : GroupGap;
            }
            cell.Rect.anchoredPosition = new Vector2(width + CellWidth * 0.5f, 0f);
            width += CellWidth;
            used++;

            cell.Item = item;
            cell.Group = group;
            int count = item != null ? inventory.Count(item) : 0;
            ItemIcon.Set(cell.Icon, item);
            cell.Back.color = selected ? SelectedColor : IdleColor;
            cell.Count.text = count.ToString();
            cell.Count.color = count > 0 ? MenuUi.TextColor : EmptyCountColor;
            cell.Key.text = touch || keyId == null ? string.Empty : KeyBindings.Label(keyId);
            cell.Rect.gameObject.SetActive(true);
        }

        /// <summary>Ракетница, «Рейс домой» и броневик: не вещи, а подарки, каждый раз за рейд. На телефоне, когда их два и больше, — одна кнопка «Вызов».</summary>
        private void AddCalls()
        {
            if (!shooter.TryGetComponent(out Raid.RaidCalls calls))
            {
                return;
            }
            IReadOnlyList<Raid.IRaidCall> all = calls.All;
            var look = touch && all.Count > 1 ? Resources.Load<Raid.ApcSettings>(Raid.ApcSettings.ResourcePath) : null;
            if (look != null)
            {
                AddGift(null, look.callsIcon, calls.Left, null);
                return;
            }
            foreach (Raid.IRaidCall call in all)
            {
                AddGift(call, call.Icon, call.Used ? 0 : 1, call.KeyId);
            }
        }

        private void AddGift(Raid.IRaidCall call, Sprite icon, int left, string keyId)
        {
            AddCell(Group.Call, null, false, keyId);
            Cell cell = cells[used - 1];
            cell.Call = call;
            bool spent = left == 0;
            cell.Icon.sprite = icon;
            cell.Icon.enabled = true;
            cell.Icon.color = spent ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            cell.Count.text = left.ToString();
            cell.Count.color = spent ? EmptyCountColor : MenuUi.TextColor;
        }

        /// <summary>Ряд — по центру экрана; с экранными кнопками — чуть в сторону стика, чтобы не лечь под «Удар».</summary>
        private void Place()
        {
            for (int i = used; i < cells.Count; i++)
            {
                cells[i].Rect.gameObject.SetActive(false);
            }
            for (int i = 0; i < used; i++)
            {
                cells[i].Rect.anchoredPosition -= new Vector2(width * 0.5f, 0f);
            }
            float shift = !touch ? 0f : GameSettings.LeftHanded ? TouchShift : -TouchShift;
            ((RectTransform)transform).anchoredPosition = new Vector2(shift, Bottom);
        }

        /// <summary>Сменил тип — на секунду показываем, что теперь выбрано: картинки патронов похожи.</summary>
        private void AnnounceChange(ItemData ammo)
        {
            ItemData throwable = thrower != null && thrower.SelectedCount > 0 ? thrower.SelectedItem : null;
            WeaponData weapon = shooter.Weapon;
            if (weapon == shownWeapon && ammo != shownAmmo && ammo != null)
            {
                ShowCaption(ammo);
            }
            else if (shownThrowable != null && throwable != null && throwable != shownThrowable)
            {
                ShowCaption(throwable);
            }
            shownWeapon = weapon;
            shownAmmo = ammo;
            shownThrowable = throwable;
        }

        private void ShowCaption(ItemData item)
        {
            caption.text = Loc.Get(item.nameKey);
            captionUntil = Time.unscaledTime + CaptionSeconds;
        }

        private void OnPressed(Cell cell)
        {
            if (Time.timeScale <= 0f)
            {
                return; // пауза, рюкзак или карта
            }
            switch (cell.Group)
            {
                case Group.Ammo:
                    shooter.SelectAmmo(cell.Item);
                    break;
                case Group.Throwable when thrower != null:
                    thrower.Select(cell.Item);
                    break;
                case Group.Call when cell.Call != null:
                    cell.Call.TryCall();
                    break;
                case Group.Call when shooter.TryGetComponent(out Raid.RaidCalls calls):
                    calls.Press();
                    break;
                case Group.Heal when heal != null:
                    heal.UseItem(cell.Item);
                    break;
            }
        }

        private Cell CreateCell()
        {
            var size = new Vector2(CellWidth, CellHeight);
            var cell = new Cell();
            Button button = MenuUi.Button(transform, "ItemCell_" + cells.Count, string.Empty, Vector2.zero, size, () => OnPressed(cell), IdleColor);
            // Пробел — это огонь: выбранная кнопка не должна нажиматься от него
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            cell.Rect = (RectTransform)button.transform;
            cell.Back = button.GetComponent<Image>();
            UiSkin.Set(cell.Back, UiPlate.Kind.Row, 5f, false);

            var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(button.transform, false);
            icon.transform.SetAsFirstSibling();
            MenuUi.Rect(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(CellWidth - 12f, CellHeight - 12f));
            cell.Icon = icon.GetComponent<Image>();

            cell.Key = button.GetComponentInChildren<Text>();
            cell.Key.alignment = TextAnchor.UpperLeft;
            cell.Key.fontSize = 18;
            cell.Key.horizontalOverflow = HorizontalWrapMode.Wrap;
            cell.Key.resizeTextForBestFit = true; // «Left Alt» и другие длинные клавиши
            cell.Key.resizeTextMinSize = 10;
            cell.Key.resizeTextMaxSize = 18;
            cell.Key.color = MenuUi.TitleColor;
            cell.Key.rectTransform.sizeDelta = size - new Vector2(10f, 6f);
            cell.Count = MenuUi.Heading(button.transform, "Count", string.Empty, 20, TextAnchor.LowerRight, Vector2.zero, size - new Vector2(10f, 4f));
            return cell;
        }
    }
}
