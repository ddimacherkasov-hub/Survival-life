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

        public ExpeditionRoute RouteTo(string locationId) => routes.Find(r => r.location != null && r.location.id == locationId);
    }
}
