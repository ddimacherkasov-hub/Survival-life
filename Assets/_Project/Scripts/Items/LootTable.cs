using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Save;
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

        /// <summary>
        /// Случайная добыча (пусто, если не выпал <see cref="lootChance"/>). Одинаковые предметы складываются.
        /// На уровнях опасности II и III вещей больше и они лучше (<see cref="RaidDanger"/>).
        /// Чему ещё рано попадаться (<see cref="GameSession.CanBeFound"/>), того в таблице как будто нет.
        /// </summary>
        public List<ItemStack> Roll()
        {
            var result = new List<ItemStack>();

            float totalWeight = 0f;
            var open = new List<Entry>(entries.Count);
            foreach (Entry entry in entries)
            {
                if (entry.item != null && GameSession.Instance.CanBeFound(entry.item))
                {
                    open.Add(entry);
                    totalWeight += WeightOf(entry);
                }
            }
            if (totalWeight <= 0f || (lootChance < 1f && Random.value >= lootChance))
            {
                return result;
            }

            int rolls = RaidDanger.ScaleRolls(Random.Range(minRolls, Mathf.Max(minRolls, maxRolls) + 1));
            for (int r = 0; r < rolls; r++)
            {
                Entry picked = Pick(open, totalWeight);
                if (picked == null)
                {
                    continue;
                }

                int amount = RaidDanger.ScaleAmount(Random.Range(picked.minAmount, Mathf.Max(picked.minAmount, picked.maxAmount) + 1), picked.maxAmount <= 1);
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

        /// <summary>Вес с учётом уровня опасности рейда: ценное попадается чаще.</summary>
        private static float WeightOf(Entry entry) => RaidDanger.ScaleWeight(entry.item, entry.EffectiveWeight);

        private static Entry Pick(List<Entry> open, float totalWeight)
        {
            float roll = Random.value * totalWeight;
            foreach (Entry entry in open)
            {
                roll -= WeightOf(entry);
                if (roll <= 0f)
                {
                    return entry;
                }
            }
            return open.Count > 0 ? open[open.Count - 1] : null;
        }
    }
}
