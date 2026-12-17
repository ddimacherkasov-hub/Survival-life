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

        [Header("Радиовещание (радиовышка)")]
        [Tooltip("Чем платить за вещание")]
        public ItemData fuel;
        [Min(0)] public int fuelPerBroadcast = 1;
        [Tooltip("Раз во сколько часов реального времени — сигнал: шанс гостя и плата за следующий период")]
        [Min(0.01f)] public float broadcastIntervalHours = 4f;
        [Tooltip("Шанс, что на сигнал придёт гость, по уровню вышки (элемент 0 — уровень 1)")]
        public List<float> arrivalChanceByLevel = new List<float> { 0.35f, 0.6f };
        [Tooltip("Сколько гостей может ждать у ворот одновременно")]
        [Min(1)] public int maxVisitors = 2;
        [Tooltip("Сколько часов гость ждёт ответа у ворот")]
        [Min(0f)] public float visitorWaitHours = 24f;
        [Tooltip("Как близко герой должен подойти к воротам, чтобы принять гостя")]
        [Min(0.5f)] public float gateRadius = 3.5f;

        /// <summary>Шанс гостя для уровня вышки (0 — вышки нет).</summary>
        public float ArrivalChance(int towerLevel)
        {
            if (towerLevel <= 0 || arrivalChanceByLevel.Count == 0)
            {
                return 0f;
            }
            return arrivalChanceByLevel[Mathf.Min(towerLevel, arrivalChanceByLevel.Count) - 1];
        }

        [Header("Вещи на выживших и охрана")]
        [Tooltip("Бонусы вещей выжившим: предмет → стат +N; у оружия — ещё сила в охране. Вещь без строки надевается без бонуса")]
        public List<SurvivorGearBonus> gear = new List<SurvivorGearBonus>();
        [Tooltip("Сколько выживших может быть в охране периметра")]
        [Min(0)] public int maxGuards = 4;
        [Tooltip("Сила охранника = (меткость + сила с вещами) × это + сила оружия")]
        [Min(0f)] public float guardStatWeight = 1f;

        /// <summary>Бонус вещи (null — нет строки).</summary>
        public SurvivorGearBonus GearFor(ItemData item) => item == null ? null : gear.Find(g => g.item == item);

        [Header("Статы новичка (1..10)")]
        [Range(1, 10)] public int statMin = 1;
        [Range(1, 10)] public int statMax = 5;

        [Header("Имена (пока без локализации)")]
        public List<string> names = new List<string>();
    }
}
