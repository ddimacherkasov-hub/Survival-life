using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Починка в передышке «Последнего рубежа»: разом весь забор и постройки у него, где бы Вилли ни стоял — чинят жители.
    /// Цена обычная. Не хватает — чинят, на сколько хватит, начиная с дыр.
    /// </summary>
    public partial class CampController
    {
        /// <summary>Сколько стоит починить всю оборону (пусто — всё цело).</summary>
        public List<ItemStack> DefenseRepairCost()
        {
            var cost = FenceLot != null ? FenceRepairCost() : new List<ItemStack>();
            foreach (BuildingLot lot in DefenseLots())
            {
                if (lot.IsConstructing)
                {
                    continue;
                }
                foreach (ItemStack stack in RepairCost(lot))
                {
                    ItemStack have = cost.Find(s => s.item == stack.item);
                    if (have != null)
                    {
                        have.count += stack.count;
                    }
                    else
                    {
                        cost.Add(stack);
                    }
                }
            }
            return cost;
        }

        /// <summary>На какую долю этой починки хватает запасов, 0..1. Нет одной мелочи — чинят остальным.</summary>
        public float AffordableShare(List<ItemStack> cost)
        {
            float have = 0f, need = 0f;
            foreach (ItemStack stack in cost)
            {
                have += Mathf.Min(stack.count, Session.CountForCamp(stack.item));
                need += stack.count;
            }
            return need > 0f ? have / need : 1f;
        }

        /// <summary>Починить оборону. false — чинить нечего или совсем нечем.</summary>
        public bool TryRepairDefense()
        {
            List<ItemStack> cost = DefenseRepairCost();
            float share = AffordableShare(cost);
            if (cost.Count == 0 || share <= 0f)
            {
                return false;
            }
            var part = new List<ItemStack>();
            foreach (ItemStack stack in cost)
            {
                int have = Mathf.Min(stack.count, Session.CountForCamp(stack.item));
                if (have > 0)
                {
                    part.Add(new ItemStack(stack.item, have));
                }
            }
            if (!Session.TryPayForCamp(part))
            {
                return false;
            }
            if (share >= 1f)
            {
                MendFence();
            }
            else
            {
                MendWorst(share);
            }
            foreach (BuildingLot lot in DefenseLots())
            {
                LotState state = GetState(lot);
                if (state.damage > 0f && !lot.IsConstructing)
                {
                    state.damage = share >= 1f ? 0f : state.damage * (1f - share);
                    ShowLot(lot);
                    LotChanged?.Invoke(lot);
                }
            }
            Debug.Log($"[Camp] Починка в передышке: {share * 100f:0}%");
            Session.Save();
            return true;
        }

        /// <summary>Снять такую долю поломок забора, сначала — с самых разбитых секций.</summary>
        private void MendWorst(float share)
        {
            var worst = new List<FenceSection>(FenceSections);
            worst.RemoveAll(s => s.Damage <= 0f);
            worst.Sort((a, b) => b.Damage.CompareTo(a.Damage));
            float left = 0f;
            worst.ForEach(s => left += s.Damage);
            left *= share;
            foreach (FenceSection section in worst)
            {
                float mended = Mathf.Min(left, section.Damage);
                if (mended <= 0f)
                {
                    break;
                }
                left -= mended;
                section.Damage -= mended;
                FenceDamage saved = State.fence.Find(d => d.key == section.Key);
                if (saved != null)
                {
                    saved.damage = section.Damage;
                }
            }
            State.fence.RemoveAll(d => d.damage <= 0.01f);
            FenceChanged?.Invoke();
        }
    }
}
