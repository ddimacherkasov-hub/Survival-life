using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Три слота оружия внизу экрана рейда: картинка ствола, клавиша (на ПК), сколько к нему осталось патронов; ствол в руках
    /// подсвечен. Тап — взять этот ствол. Патроны, броски и бинты — строкой выше (<see cref="ItemBarHud"/>).
    /// Ставит себя сам рядом с <see cref="AmmoHud"/>: пересоздавать сцены не нужно.
    /// </summary>
    public class WeaponSlotsHud : MonoBehaviour
    {
        private const float Width = 132f;
        private const float Height = 78f;
        private const float Gap = 10f;

        private static Color IdleColor => new Color(0.38f, 0.36f, 0.32f, 0.92f);
        private static Color HeldColor => new Color(0.62f, 0.42f, 0.12f, 0.95f);
        private static Color EmptyColor => new Color(0.1f, 0.095f, 0.085f, 0.95f);
        private static Color NoRoundsColor => new Color(1f, 0.45f, 0.35f);

        private class Cell
        {
            public Image Back;
            public Image Icon;
            public Text Key;
            public Text Rounds;
            public Button Button;
        }

        private readonly Cell[] cells = new Cell[Inventory.WeaponSlotCount];
        private PlayerShooter shooter;
        private Inventory inventory;
        private ItemData starter;
        private bool touch;

        public static void Install(Transform canvas, PlayerShooter shooter)
        {
            if (canvas == null || shooter == null || canvas.Find("WeaponSlots") != null)
            {
                return;
            }
            var go = new GameObject("WeaponSlots", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.AddComponent<WeaponSlotsHud>().Build(shooter);
        }

        private void Build(PlayerShooter owner)
        {
            shooter = owner;
            shooter.TryGetComponent(out inventory);
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            ItemDatabase items = GameSession.Instance.Items;
            starter = items != null ? items.GetById(Inventory.StarterWeaponId) : null;

            float full = cells.Length * Width + (cells.Length - 1) * Gap;
            MenuUi.Rect(gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(full, Height));
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = CreateCell(i, -full * 0.5f + Width * 0.5f + i * (Width + Gap));
            }
            shooter.WeaponChanged += OnWeaponChanged;
            shooter.AmmoChanged += Refresh;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Refresh;
            if (shooter != null)
            {
                shooter.WeaponChanged -= OnWeaponChanged;
                shooter.AmmoChanged -= Refresh;
            }
        }

        private Cell CreateCell(int index, float x)
        {
            Button button = MenuUi.Button(transform, "WeaponCell_" + index, string.Empty, new Vector2(x, 0f),
                new Vector2(Width, Height), () => shooter.SelectWeapon(index), IdleColor);
            // Пробел — это огонь: выбранная кнопка не должна нажиматься от него
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var cell = new Cell { Button = button, Back = button.GetComponent<Image>(), Key = button.GetComponentInChildren<Text>() };
            UiSkin.Set(cell.Back, UiPlate.Kind.Row, 5f, false);
            var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(button.transform, false);
            icon.transform.SetAsFirstSibling();
            MenuUi.Rect(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width - 18f, Height - 10f));
            cell.Icon = icon.GetComponent<Image>();
            cell.Key.alignment = TextAnchor.UpperLeft;
            cell.Key.fontSize = 22;
            cell.Key.rectTransform.sizeDelta = new Vector2(Width - 16f, Height - 8f);
            cell.Key.text = (index + 1).ToString();
            cell.Key.enabled = !touch;
            cell.Rounds = MenuUi.Heading(button.transform, "Rounds", string.Empty, 20, TextAnchor.LowerRight, Vector2.zero,
                new Vector2(Width - 16f, Height - 8f));
            return cell;
        }

        private void OnWeaponChanged(WeaponData weapon) => Refresh();

        private void Refresh()
        {
            for (int i = 0; i < cells.Length; i++)
            {
                ItemData item = ItemOf(i < shooter.Weapons.Count ? shooter.Weapons[i] : null);
                bool held = item != null && i == shooter.CurrentWeaponIndex;
                ItemIcon.Set(cells[i].Icon, item);
                cells[i].Back.color = item == null ? EmptyColor : held ? HeldColor : IdleColor;
                cells[i].Button.interactable = item != null;
                int rounds = item != null ? shooter.RoundsLeft(shooter.Weapons[i]) : -1;
                cells[i].Rounds.text = rounds >= 0 ? rounds.ToString() : string.Empty;
                cells[i].Rounds.color = rounds == 0 ? NoRoundsColor : MenuUi.TextColor;
            }
        }

        private ItemData ItemOf(WeaponData weapon)
        {
            if (weapon == null)
            {
                return null;
            }
            if (inventory != null)
            {
                foreach (ItemStack stack in inventory.Weapons)
                {
                    if (stack.item.weapon == weapon)
                    {
                        return stack.item;
                    }
                }
            }
            return starter;
        }
    }
}
