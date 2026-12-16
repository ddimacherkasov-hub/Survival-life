using System.Collections.Generic;
using System.Text;
using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// ВРЕМЕННАЯ отладочная панель содержимого рюкзака (текстом, devName предметов).
    /// Позже заменится нормальным интерфейсом с иконками и локализацией.
    /// </summary>
    public class InventoryDebugPanel : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;
        [SerializeField] private Text text;

        private readonly StringBuilder builder = new StringBuilder();
        private readonly Dictionary<ItemData, int> totals = new Dictionary<ItemData, int>();
        private readonly List<ItemData> order = new List<ItemData>();

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.Changed += Refresh;
            }
            Refresh();
        }

        private void Start() => Refresh();

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            if (inventory == null || text == null)
            {
                return;
            }

            totals.Clear();
            order.Clear();
            foreach (ItemStack slot in inventory.AllStacks)
            {
                if (slot.IsEmpty)
                {
                    continue;
                }
                if (!totals.ContainsKey(slot.item))
                {
                    totals[slot.item] = 0;
                    order.Add(slot.item);
                }
                totals[slot.item] += slot.count;
            }

            builder.Clear();
            builder.Append("[DEBUG] Рюкзак ").Append(inventory.UsedSlots).Append('/').Append(inventory.SlotCount)
                .Append("   Патроны ").Append(inventory.UsedAmmoSlots).Append('/').Append(inventory.AmmoSlotCount);
            foreach (ItemData item in order)
            {
                builder.Append('\n').Append(item.devName).Append("  ×").Append(totals[item]);
            }
            text.text = builder.ToString();
        }
    }
}
