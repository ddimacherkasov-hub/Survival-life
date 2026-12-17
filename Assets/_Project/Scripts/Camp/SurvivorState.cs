using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Один выживший в лагере. Только данные — сохраняется в JSON вместе с лагерем (CampState).</summary>
    [Serializable]
    public class SurvivorState
    {
        [Tooltip("Уникальный id (для назначений и сохранений)")]
        public string id;
        public string name;

        [Header("Статы 1..10")]
        [Tooltip("Стройка, охрана")]
        public int strength;
        [Tooltip("Охрана, вылазки")]
        public int aim;
        [Tooltip("Мастерская, генератор")]
        public int wits;
        [Tooltip("Огород, колодец, вылазки")]
        public int endurance;

        [Header("Состояние")]
        [Range(0f, 100f)] public float mood;
        [Tooltip("Когда последний раз ел (по расписанию): DateTime.UtcNow.Ticks")]
        public long lastMealUtcTicks;
        [Tooltip("С какого момента настроение ниже порога (0 — не ниже)")]
        public long lowMoodSinceUtcTicks;
        [Tooltip("Работа: пусто — без работы (назначения — шаг 3.2+)")]
        public string job;
        public long arrivedUtcTicks;
    }
}
