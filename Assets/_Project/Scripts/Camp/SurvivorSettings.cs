using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Баланс выживших: еда и вода, настроение, когда уходят, статы новичков, имена.
    /// Создаётся меню Survival Life → Create Base Prototype Scene (или Create Survivor Settings), существующий не трогается.
    /// Дизайн — Docs/02_Design/Survivors.md.
    /// </summary>
    [CreateAssetMenu(fileName = "SurvivorSettings", menuName = "Survival Life/Survivor Settings")]
    public class SurvivorSettings : ScriptableObject
    {
        [Header("Еда и вода")]
        public ItemData food;
        public ItemData water;
        [Min(0)] public int foodPerMeal = 1;
        [Min(0)] public int waterPerMeal = 1;
        [Tooltip("Раз во сколько часов реального времени выживший ест и пьёт")]
        [Min(0.01f)] public float mealIntervalHours = 8f;

        [Header("Настроение 0..100")]
        [Range(0f, 100f)] public float startMood = 70f;
        [Tooltip("Поел и попил")]
        public float moodFed = 5f;
        [Tooltip("Не хватило еды")]
        public float moodNoFood = 15f;
        [Tooltip("Не хватило воды")]
        public float moodNoWater = 15f;
        [Tooltip("Ниже — выживший недоволен (предупреждение)")]
        [Range(0f, 100f)] public float leaveMoodThreshold = 20f;
        [Tooltip("Сколько часов недовольства до ухода (отсчёт — не раньше, чем игрок вернулся в игру)")]
        [Min(0f)] public float leaveAfterHours = 24f;

        [Header("Работа в постройках")]
        [Tooltip("Ускорение от одного работника (0.1 = +10%), независимо от стата")]
        [Min(0f)] public float workBonusBase = 0.1f;
        [Tooltip("Плюс за каждое очко подходящего постройке стата (0.05 × смекалка 4 = +20%)")]
        [Min(0f)] public float workBonusPerStat = 0.05f;

        [Header("Статы новичка (1..10)")]
        [Range(1, 10)] public int statMin = 1;
        [Range(1, 10)] public int statMax = 5;

        [Header("Имена (пока без локализации)")]
        public List<string> names = new List<string>();
    }
}
