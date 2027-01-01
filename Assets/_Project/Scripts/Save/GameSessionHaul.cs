using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>«Рейс домой» (подарок завода): часть добычи уезжает из рейда прямо на склад.</summary>
    public partial class GameSession
    {
        /// <summary>Ячейка рюкзака, из которой можно отправить добычу.</summary>
        public struct HaulCell
        {
            public int Index;
            public ItemData Item;
            public int Count;
        }

        // С чем герой вышел с базы: это не добыча и домой не уезжает
        private readonly Dictionary<ItemData, int> broughtToRaid = new Dictionary<ItemData, int>();

        /// <summary>Итана в этом рейде уже вызывали. На другой этаж и другую локацию похода переходит вместе с героем, в сохранение не пишется.</summary>
        public bool HaulUsed { get; set; }

        private void RememberBrought(List<ItemStack> loadout)
        {
            HaulUsed = false;
            broughtToRaid.Clear();
            foreach (ItemStack stack in loadout)
            {
                broughtToRaid.TryGetValue(stack.item, out int count);
                broughtToRaid[stack.item] = count + stack.count;
            }
        }

        /// <summary>Добыча в рюкзаке по ячейкам. Взятое с собой не считается, где бы оно ни лежало: в руках, на герое или в рюкзаке.</summary>
        public List<HaulCell> HaulCells(Inventory pack)
        {
            var result = new List<HaulCell>();
            var spare = new Dictionary<ItemData, int>();
            for (int i = 0; i < pack.Slots.Count; i++)
            {
                ItemStack slot = pack.Slots[i];
                if (slot.IsEmpty || slot.item.IsStory)
                {
                    continue;
                }
                if (!spare.TryGetValue(slot.item, out int left))
                {
                    broughtToRaid.TryGetValue(slot.item, out int brought);
                    left = pack.Count(slot.item) - brought;
                }
                int count = Mathf.Min(slot.count, left);
                spare[slot.item] = left - Mathf.Max(0, count);
                if (count > 0)
                {
                    result.Add(new HaulCell { Index = i, Item = slot.item, Count = count });
                }
            }
            return result;
        }

        /// <summary>
        /// Отправить эти ячейки на склад, сколько влезет; что не влезло, остаётся в рюкзаке. Возвращает, сколько штук уехало:
        /// 0 — места нет, вызов не потрачен. Сохраняет сразу: отправленное цело, даже если герой погибнет.
        /// </summary>
        public int SendHome(Inventory pack, IReadOnlyList<HaulCell> cells)
        {
            int sent = 0;
            foreach (HaulCell cell in cells)
            {
                int took = pack.TakeFromCell(cell.Index, cell.Item, Mathf.Min(cell.Count, FreeFor(cell.Item)));
                sent += AddToStash(cell.Item, took);
            }
            if (sent > 0)
            {
                HaulUsed = true;
                Save();
            }
            return sent;
        }
    }
}
