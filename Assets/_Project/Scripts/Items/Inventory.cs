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
    /// Рюкзак героя в рейде: экипировка (по слоту на шлем/броню/штаны/ботинки — <see cref="Equipped"/>),
    /// ячейки рюкзака (<see cref="Slots"/>) для всего, кроме патронов,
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
        // Индекс = (int)EquipmentSlot - 1: Head, Body, Legs, Feet
        private readonly ItemStack[] equipment =
        {
            new ItemStack(), new ItemStack(), new ItemStack(), new ItemStack(),
        };

        [Tooltip("Максимальное суммарное снижение урона бронёй")]
        [Range(0f, 0.9f)] [SerializeField] private float maxArmor = 0.75f;

        /// <summary>Ячейки рюкзака (без патронов).</summary>
        public IReadOnlyList<ItemStack> Slots => slots;

        /// <summary>Ячейки подсумка для патронов.</summary>
        public IReadOnlyList<ItemStack> AmmoSlots => ammoSlots;

        /// <summary>Надетая экипировка (пустые ячейки — IsEmpty).</summary>
        public IReadOnlyList<ItemStack> Equipped => equipment;

        /// <summary>Суммарное снижение урона от надетого (0..maxArmor).</summary>
        public float TotalArmor
        {
            get
            {
                float total = 0f;
                foreach (ItemStack s in equipment)
                {
                    if (!s.IsEmpty)
                    {
                        total += s.item.armor;
                    }
                }
                return Mathf.Clamp(total, 0f, maxArmor);
            }
        }

        /// <summary>Всё содержимое: надетое + рюкзак + подсумок (для итогов рейда).</summary>
        public IEnumerable<ItemStack> AllStacks
        {
            get
            {
                foreach (ItemStack s in equipment)
                {
                    yield return s;
                }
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

        public int SlotCount => slots.Count;
        public int AmmoSlotCount => ammoSlotCount;
        public int UsedSlots => CountUsed(slots);
        public int UsedAmmoSlots => CountUsed(ammoSlots);

        /// <summary>Содержимое рюкзака изменилось.</summary>
        public event Action Changed;

        private void Awake()
        {
            // Доп. ячейки навыка могли добавиться раньше (PlayerSkills работает первым)
            while (slots.Count < slotCount)
            {
                slots.Insert(0, new ItemStack());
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

        /// <summary>Доп. ячейки рюкзака (навык «Грузоподъёмность»). Только добавляет — вещи не теряются.</summary>
        public void SetBonusSlots(int bonus)
        {
            int target = slotCount + Mathf.Max(0, bonus);
            if (slots.Count >= target)
            {
                return;
            }
            while (slots.Count < target)
            {
                slots.Add(new ItemStack());
            }
            Changed?.Invoke();
        }

        /// <summary>Положить предметы. Возвращает, сколько реально поместилось.</summary>
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            int remaining = amount;
            bool equippedNow = TryEquip(item, ref remaining);
            remaining -= AddToList(ListFor(item), item, remaining);

            int added = amount - remaining;
            if (added > 0 || equippedNow)
            {
                Changed?.Invoke();
            }
            return added;
        }

        /// <summary>Разложить по стопкам списка (без надевания). Возвращает, сколько положили.</summary>
        private static int AddToList(List<ItemStack> list, ItemData item, int amount)
        {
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

            return amount - remaining;
        }

        // ---------- Экран рюкзака: надеть / снять / выбросить ----------

        /// <summary>Снять вещь в рюкзак. false — в рюкзаке нет места.</summary>
        public bool Unequip(int equipIndex)
        {
            if (equipIndex < 0 || equipIndex >= equipment.Length || equipment[equipIndex].IsEmpty)
            {
                return false;
            }
            ItemData item = equipment[equipIndex].item;
            if (AddToList(slots, item, 1) <= 0)
            {
                return false;
            }
            equipment[equipIndex].Clear();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Надеть вещь из ячейки рюкзака; надетая раньше в этом слоте уходит на её место.</summary>
        public bool EquipFromBackpack(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count || slots[slotIndex].IsEmpty)
            {
                return false;
            }
            ItemStack stack = slots[slotIndex];
            int equipIndex = EquipIndex(stack.item);
            if (equipIndex < 0)
            {
                return false;
            }

            ItemData newItem = stack.item;
            ItemData oldItem = equipment[equipIndex].IsEmpty ? null : equipment[equipIndex].item;
            stack.count--;
            if (stack.count <= 0)
            {
                stack.Clear();
            }
            equipment[equipIndex].item = newItem;
            equipment[equipIndex].count = 1;
            if (oldItem != null && AddToList(slots, oldItem, 1) <= 0)
            {
                // Некуда положить старую — откат
                equipment[equipIndex].item = oldItem;
                AddToList(slots, newItem, 1);
                return false;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Забрать всю стопку из ячейки (для «Выбросить»). ammoPouch — подсумок, иначе рюкзак.</summary>
        public ItemStack TakeStack(bool ammoPouch, int index)
        {
            List<ItemStack> list = ammoPouch ? ammoSlots : slots;
            if (index < 0 || index >= list.Count || list[index].IsEmpty)
            {
                return null;
            }
            var taken = new ItemStack(list[index].item, list[index].count);
            list[index].Clear();
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Снять и забрать надетое (для «Выбросить»).</summary>
        public ItemStack TakeEquipped(int equipIndex)
        {
            if (equipIndex < 0 || equipIndex >= equipment.Length || equipment[equipIndex].IsEmpty)
            {
                return null;
            }
            var taken = new ItemStack(equipment[equipIndex].item, 1);
            equipment[equipIndex].Clear();
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Экипировка в пустой слот надевается сама; остальное — в рюкзак.</summary>
        private bool TryEquip(ItemData item, ref int remaining)
        {
            int index = EquipIndex(item);
            if (index < 0 || remaining <= 0 || !equipment[index].IsEmpty)
            {
                return false;
            }
            equipment[index].item = item;
            equipment[index].count = 1;
            remaining--;
            return true;
        }

        private static int EquipIndex(ItemData item)
        {
            if (item == null || item.category != ItemCategory.Equipment || item.equipSlot == EquipmentSlot.None)
            {
                return -1;
            }
            int index = (int)item.equipSlot - 1;
            return index >= 0 && index < 4 ? index : -1;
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
            int equipIndex = EquipIndex(item);
            if (equipIndex >= 0 && equipment[equipIndex].item == item)
            {
                total += equipment[equipIndex].count;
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
            int equipIndex = EquipIndex(item);
            if (equipIndex >= 0 && equipment[equipIndex].IsEmpty)
            {
                space += 1; // наденется сам
            }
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
            foreach (ItemStack slot in equipment)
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
