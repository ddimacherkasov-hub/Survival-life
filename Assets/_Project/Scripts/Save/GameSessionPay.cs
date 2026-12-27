using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Чем платят за дела в лагере (стройка, улучшение, починка, ловушки, мебель, крафт, лечение, тир, детали радио): считается
    /// всё, что есть у игрока, — и склад, и рюкзак. Списывается по порядку: сначала добыча из рюкзака (он сразу освобождается),
    /// потом склад, и только если не хватило — то, что герой собрал с собой в рейд.
    /// Оружие, броня и обвесы — только со склада: надетое случайно не уйдёт.
    /// Обмены, дань, аванпосты и расходы лагеря (еда, дрова, топливо вышки) по-прежнему идут со склада.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Можно ли тратить эту вещь прямо из рюкзака.</summary>
        public static bool PaysFromPack(ItemData item) =>
            item != null && item.category != ItemCategory.Weapon && item.category != ItemCategory.Equipment &&
            item.category != ItemCategory.Attachment;

        /// <summary>Сколько этого есть для дел лагеря: склад и рюкзак вместе.</summary>
        public int CountForCamp(ItemData item) =>
            item == null ? 0 : CountInStash(item) + (PaysFromPack(item) ? CountCarried(item) : 0);

        /// <summary>Хватает ли на складе и в рюкзаке всего из списка.</summary>
        public bool HasForCamp(IEnumerable<ItemStack> cost)
        {
            if (cost != null)
            {
                foreach (ItemStack stack in cost)
                {
                    if (stack != null && !stack.IsEmpty && CountForCamp(stack.item) < stack.count)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Списывает всё из списка, только если хватает всего. Иначе ничего не трогает.</summary>
        public bool TryPayForCamp(IEnumerable<ItemStack> cost)
        {
            if (!HasForCamp(cost))
            {
                return false;
            }
            if (cost == null)
            {
                return true;
            }
            bool fromPack = false;
            foreach (ItemStack stack in cost)
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                int left = stack.count;
                if (PaysFromPack(stack.item))
                {
                    int loot = TakeCarried(stack.item, Mathf.Min(left, LootCount(stack.item)));
                    left -= loot;
                    fromPack |= loot > 0;
                }
                left -= RemoveFromStash(stack.item, left);
                if (left > 0)
                {
                    // Набор (kit) не меняем: «Пополнить» потом доберёт потраченное со склада
                    TakeCarried(stack.item, left);
                    fromPack = true;
                }
            }
            if (fromPack)
            {
                CarriedChanged?.Invoke();
            }
            return true;
        }

        private int TakeCarried(ItemData item, int count)
        {
            int taken = 0;
            for (int i = carried.Count - 1; i >= 0 && taken < count; i--)
            {
                if (carried[i].item != item)
                {
                    continue;
                }
                int take = Mathf.Min(count - taken, carried[i].count);
                carried[i].count -= take;
                taken += take;
                if (carried[i].count <= 0)
                {
                    carried.RemoveAt(i);
                }
            }
            return taken;
        }
    }
}
