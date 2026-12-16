using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>Ячейка: какой предмет и сколько штук.</summary>
    [Serializable]
    public class ItemStack
    {
        public ItemData item;
        public int count;

        public ItemStack()
        {
        }

        public ItemStack(ItemData item, int count)
        {
            this.item = item;
            this.count = count;
        }

        public bool IsEmpty => item == null || count <= 0;

        public void Clear()
        {
            item = null;
            count = 0;
        }
    }

    /// <summary>
    /// Рюкзак: фиксированное число ячеек, в каждой — стопка одного предмета (до maxStack).
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Сколько ячеек в рюкзаке")]
        [SerializeField] private int slotCount = 12;
        [Tooltip("Что лежит в рюкзаке при старте (если рейд запущен не с базы — для тестов в редакторе)")]
        [SerializeField] private List<ItemStack> startingItems = new List<ItemStack>();
        [Tooltip("Брать содержимое из сборов на базе (GameSession), если они есть")]
        [SerializeField] private bool useSessionLoadout = true;

        private readonly List<ItemStack> slots = new List<ItemStack>();

        public IReadOnlyList<ItemStack> Slots => slots;
        public int SlotCount => slotCount;

        public int UsedSlots
        {
            get
            {
                int used = 0;
                foreach (ItemStack slot in slots)
                {
                    if (!slot.IsEmpty)
                    {
                        used++;
                    }
                }
                return used;
            }
        }

        /// <summary>Содержимое рюкзака изменилось.</summary>
        public event Action Changed;

        private void Awake()
        {
            for (int i = 0; i < slotCount; i++)
            {
                slots.Add(new ItemStack());
            }

            List<ItemStack> initial = startingItems;
            if (useSessionLoadout)
            {
                List<ItemStack> loadout = GameSession.Instance.TakePendingLoadout();
                if (loadout != null)
                {
                    initial = loadout;
                }
            }

            foreach (ItemStack start in initial)
            {
                if (start != null && !start.IsEmpty)
                {
                    Add(start.item, start.count);
                }
            }
        }

        /// <summary>Положить предметы. Возвращает, сколько реально поместилось.</summary>
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            int remaining = amount;
            int maxStack = Mathf.Max(1, item.maxStack);

            // Сначала докладываем в уже начатые стопки
            foreach (ItemStack slot in slots)
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (slot.item == item && slot.count < maxStack)
                {
                    int take = Mathf.Min(remaining, maxStack - slot.count);
                    slot.count += take;
                    remaining -= take;
                }
            }

            // Потом в пустые ячейки
            foreach (ItemStack slot in slots)
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (slot.IsEmpty)
                {
                    int take = Mathf.Min(remaining, maxStack);
                    slot.item = item;
                    slot.count = take;
                    remaining -= take;
                }
            }

            int added = amount - remaining;
            if (added > 0)
            {
                Changed?.Invoke();
            }
            return added;
        }

        /// <summary>Забрать предметы. Возвращает, сколько реально забрали.</summary>
        public int Remove(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            int remaining = amount;
            // С конца — чтобы первыми опустошались последние стопки
            for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
            {
                ItemStack slot = slots[i];
                if (slot.item != item)
                {
                    continue;
                }

                int take = Mathf.Min(remaining, slot.count);
                slot.count -= take;
                remaining -= take;
                if (slot.count <= 0)
                {
                    slot.Clear();
                }
            }

            int removed = amount - remaining;
            if (removed > 0)
            {
                Changed?.Invoke();
            }
            return removed;
        }

        public int Count(ItemData item)
        {
            if (item == null)
            {
                return 0;
            }

            int total = 0;
            foreach (ItemStack slot in slots)
            {
                if (slot.item == item)
                {
                    total += slot.count;
                }
            }
            return total;
        }

        /// <summary>Сколько ещё штук этого предмета влезет.</summary>
        public int SpaceFor(ItemData item)
        {
            if (item == null)
            {
                return 0;
            }

            int maxStack = Mathf.Max(1, item.maxStack);
            int space = 0;
            foreach (ItemStack slot in slots)
            {
                if (slot.IsEmpty)
                {
                    space += maxStack;
                }
                else if (slot.item == item)
                {
                    space += maxStack - slot.count;
                }
            }
            return space;
        }

        public void Clear()
        {
            foreach (ItemStack slot in slots)
            {
                slot.Clear();
            }
            Changed?.Invoke();
        }
    }
}
