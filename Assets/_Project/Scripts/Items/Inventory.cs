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
    /// Рюкзак героя в рейде: ячейки рюкзака (<see cref="Slots"/>) для всего, кроме патронов,
    /// и отдельный подсумок (<see cref="AmmoSlots"/>) только для патронов (категория Ammo).
    /// В каждой ячейке — стопка одного предмета (до maxStack).
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Сколько ячеек в рюкзаке (всё, кроме патронов)")]
        [SerializeField] private int slotCount = 12;
        [Tooltip("Сколько ячеек в подсумке для патронов")]
        [SerializeField] private int ammoSlotCount = 6;
        [Tooltip("Что лежит в рюкзаке при старте (если рейд запущен не с базы — для тестов в редакторе)")]
        [SerializeField] private List<ItemStack> startingItems = new List<ItemStack>();
        [Tooltip("Брать содержимое из сборов на базе (GameSession), если они есть")]
        [SerializeField] private bool useSessionLoadout = true;

        private readonly List<ItemStack> slots = new List<ItemStack>();
        private readonly List<ItemStack> ammoSlots = new List<ItemStack>();

        /// <summary>Ячейки рюкзака (без патронов).</summary>
        public IReadOnlyList<ItemStack> Slots => slots;

        /// <summary>Ячейки подсумка для патронов.</summary>
        public IReadOnlyList<ItemStack> AmmoSlots => ammoSlots;

        /// <summary>Всё содержимое: рюкзак + подсумок (для итогов рейда).</summary>
        public IEnumerable<ItemStack> AllStacks
        {
            get
            {
                foreach (ItemStack s in slots)
                {
                    yield return s;
                }
                foreach (ItemStack s in ammoSlots)
                {
                    yield return s;
                }
            }
        }

        public int SlotCount => slotCount;
        public int AmmoSlotCount => ammoSlotCount;
        public int UsedSlots => CountUsed(slots);
        public int UsedAmmoSlots => CountUsed(ammoSlots);

        /// <summary>Содержимое рюкзака изменилось.</summary>
        public event Action Changed;

        private void Awake()
        {
            for (int i = 0; i < slotCount; i++)
            {
                slots.Add(new ItemStack());
            }
            for (int i = 0; i < ammoSlotCount; i++)
            {
                ammoSlots.Add(new ItemStack());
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

        /// <summary>Патроны лежат в подсумке, всё остальное — в рюкзаке.</summary>
        private List<ItemStack> ListFor(ItemData item)
        {
            return item != null && item.category == ItemCategory.Ammo ? ammoSlots : slots;
        }

        /// <summary>Положить предметы. Возвращает, сколько реально поместилось.</summary>
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            List<ItemStack> list = ListFor(item);
            int remaining = amount;
            int maxStack = Mathf.Max(1, item.maxStack);

            // Сначала докладываем в уже начатые стопки
            foreach (ItemStack slot in list)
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
            foreach (ItemStack slot in list)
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

            List<ItemStack> list = ListFor(item);
            int remaining = amount;
            // С конца — чтобы первыми опустошались последние стопки
            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                ItemStack slot = list[i];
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
            foreach (ItemStack slot in ListFor(item))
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
            foreach (ItemStack slot in ListFor(item))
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
            foreach (ItemStack slot in ammoSlots)
            {
                slot.Clear();
            }
            Changed?.Invoke();
        }

        private static int CountUsed(List<ItemStack> list)
        {
            int used = 0;
            foreach (ItemStack slot in list)
            {
                if (!slot.IsEmpty)
                {
                    used++;
                }
            }
            return used;
        }
    }
}
