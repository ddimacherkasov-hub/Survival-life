using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Таблица лута: из каких предметов и в каком количестве случайно выпадает добыча.
    /// Создаётся через Assets → Create → Survival Life → Loot Table.
    /// </summary>
    [CreateAssetMenu(fileName = "LT_NewTable", menuName = "Survival Life/Loot Table")]
    public class LootTable : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public ItemData item;
            [Min(1)] public int minAmount = 1;
            [Min(1)] public int maxAmount = 1;
            [Tooltip("Вес выпадения. 0 — взять lootWeight самого предмета")]
            [Min(0)] public float weight;

            public float EffectiveWeight => weight > 0f ? weight : (item != null ? item.lootWeight : 0f);
        }

        [Tooltip("Сколько раз тянем из таблицы (случайно между min и max)")]
        [Min(0)] public int minRolls = 1;
        [Min(0)] public int maxRolls = 2;
        [Tooltip("Шанс, что внутри вообще что-то есть. 1 — добыча всегда")]
        [Range(0f, 1f)] public float lootChance = 1f;
        public List<Entry> entries = new List<Entry>();

        /// <summary>Случайная добыча (пусто, если не выпал <see cref="lootChance"/>). Одинаковые предметы складываются.</summary>
        public List<ItemStack> Roll()
        {
            var result = new List<ItemStack>();

            float totalWeight = 0f;
            foreach (Entry entry in entries)
            {
                if (entry.item != null)
                {
                    totalWeight += entry.EffectiveWeight;
                }
            }
            if (totalWeight <= 0f || (lootChance < 1f && Random.value >= lootChance))
            {
                return result;
            }

            int rolls = Random.Range(minRolls, Mathf.Max(minRolls, maxRolls) + 1);
            for (int r = 0; r < rolls; r++)
            {
                Entry picked = Pick(totalWeight);
                if (picked == null)
                {
                    continue;
                }

                int amount = Random.Range(picked.minAmount, Mathf.Max(picked.minAmount, picked.maxAmount) + 1);
                ItemStack existing = result.Find(s => s.item == picked.item);
                if (existing != null)
                {
                    existing.count += amount;
                }
                else
                {
                    result.Add(new ItemStack(picked.item, amount));
                }
            }

            return result;
        }

        private Entry Pick(float totalWeight)
        {
            float roll = Random.value * totalWeight;
            foreach (Entry entry in entries)
            {
                if (entry.item == null)
                {
                    continue;
                }
                roll -= entry.EffectiveWeight;
                if (roll <= 0f)
                {
                    return entry;
                }
            }
            return entries.FindLast(e => e.item != null);
        }
    }
}
