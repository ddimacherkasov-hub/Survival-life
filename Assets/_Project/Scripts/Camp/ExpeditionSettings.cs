using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Маршрут вылазки: на какую локацию, сколько часов, что приносят.</summary>
    [Serializable]
    public class ExpeditionRoute
    {
        public LocationData location;
        [Tooltip("Сколько часов реального времени длится вылазка")]
        [Min(0.01f)] public float hours = 4f;
        [Tooltip("Что приносят (таблица добычи)")]
        public LootTable loot;
        [Tooltip("Шанс ранения на этом маршруте до учёта статов (0.3 = 30%)")]
        [Range(0f, 1f)] public float injuryChance = 0.3f;
    }

    /// <summary>Где что лежит: локация рейда и её основная таблица добычи (для подсказки «где найти»).</summary>
    [Serializable]
    public class LootSource
    {
        public LocationData location;
        public LootTable loot;
    }

    /// <summary>
    /// Вылазки выживших (шаг 3.6): только на локации, где босс уже побеждён. Data/Survivors/ExpeditionSettings.asset.
    /// Дизайн — Docs/02_Design/Survivors.md.
    /// </summary>
    [CreateAssetMenu(fileName = "ExpeditionSettings", menuName = "Survival Life/Expedition Settings")]
    public class ExpeditionSettings : ScriptableObject
    {
        [Tooltip("Сколько выживших может быть на вылазках одновременно")]
        [Min(0)] public int maxExpeditions = 2;
        public List<ExpeditionRoute> routes = new List<ExpeditionRoute>();

        [Header("Кого отправлять и сколько принесут")]
        [Tooltip("Кто пойдёт: свободный с лучшей суммой этих двух статов (с вещами)")]
        public SurvivorStat pickStatA = SurvivorStat.Aim;
        public SurvivorStat pickStatB = SurvivorStat.Endurance;
        [Tooltip("Больше добычи за очко выносливости (0.05 × 5 = +25%)")]
        [Min(0f)] public float lootPerEndurance = 0.05f;

        [Header("Ранение")]
        [Tooltip("Меньше шанс ранения за очко меткости и силы (с вещами)")]
        [Min(0f)] public float injuryPerStat = 0.02f;
        [Range(0f, 1f)] public float minInjuryChance = 0.05f;
        [Tooltip("Раненый приносит эту долю добычи")]
        [Range(0f, 1f)] public float injuredLootFactor = 0.5f;
        [Tooltip("Сколько часов раненый лежит (не работает, не ходит в охрану и на вылазки)")]
        [Min(0f)] public float injuryHours = 12f;
        [Tooltip("Минус настроения раненому")]
        public float injuryMood = 15f;

        [Header("Аванпосты (штаб заставы): выживший держит зачищенную локацию")]
        [Tooltip("Цена основать аванпост")]
        public List<ItemStack> outpostCost = new List<ItemStack>();
        [Tooltip("Добыча с аванпоста — раз в столько часов")]
        [Min(0.1f)] public float outpostIncomeHours = 6f;
        [Tooltip("Доля добычи вылазки за раз (× выносливость гарнизона, как у вылазок)")]
        [Min(0f)] public float outpostLootFactor = 0.6f;
        [Tooltip("Нападение на аванпост — раз в столько часов")]
        [Min(0.1f)] public float outpostAttackHours = 12f;
        [Tooltip("Сила первого нападения")]
        [Min(0)] public int outpostBaseThreat = 8;
        [Tooltip("Насколько сильнее каждое следующее")]
        [Min(0)] public int outpostThreatPerAttack = 2;
        [Tooltip("Оборона за уровень укреплений (плюс сила гарнизона, как у охраны)")]
        [Min(0)] public int outpostFortPower = 5;
        [Min(0)] public int outpostMaxFort = 5;
        [Tooltip("Цена укрепления: × (уровень + 1)")]
        public List<ItemStack> outpostFortCost = new List<ItemStack>();

        [Header("Где найти (подсказка «не хватает: …» в меню построек)")]
        [Tooltip("Локация рейда → её основная таблица добычи (ящики). Чем больше предмета в таблице, тем выше в подсказке")]
        public List<LootSource> lootSources = new List<LootSource>();

        /// <summary>
        /// Где искать предмет: до max локаций, где его в среднем больше всего за бросок. Сначала среди подходящих
        /// под isOpen (открытых); если предмета там нет — среди всех.
        /// </summary>
        public List<LocationData> SourcesOf(ItemData item, Predicate<LocationData> isOpen = null, int max = 2)
        {
            var found = new List<(LocationData location, float amount)>();
            foreach (LootSource source in lootSources)
            {
                if (source == null || source.location == null || source.loot == null || item == null)
                {
                    continue;
                }
                float total = 0f;
                float mine = 0f;
                foreach (LootTable.Entry entry in source.loot.entries)
                {
                    if (entry == null || entry.item == null)
                    {
                        continue;
                    }
                    total += entry.EffectiveWeight;
                    if (entry.item == item)
                    {
                        mine += entry.EffectiveWeight * (entry.minAmount + entry.maxAmount) * 0.5f;
                    }
                }
                if (mine > 0f && total > 0f)
                {
                    found.Add((source.location, mine / total));
                }
            }
            found.Sort((a, b) => b.amount.CompareTo(a.amount));
            if (isOpen != null && found.Exists(f => isOpen(f.location)))
            {
                found.RemoveAll(f => !isOpen(f.location));
                if (found.Exists(f => f.location.HasBoss))
                {
                    found.RemoveAll(f => !f.location.HasBoss); // учебная ферма небогатая: зовём туда, только пока больше некуда
                }
            }
            var result = new List<LocationData>();
            for (int i = 0; i < found.Count && result.Count < max; i++)
            {
                result.Add(found[i].location);
            }
            return result;
        }

        public ExpeditionRoute RouteTo(string locationId) => routes.Find(r => r.location != null && r.location.id == locationId);
    }
}
