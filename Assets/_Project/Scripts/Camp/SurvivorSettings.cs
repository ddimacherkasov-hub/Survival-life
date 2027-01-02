using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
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

        [Header("Ворота")]
        [Tooltip("Сколько спасённых может ждать у ворот свободную кровать; лишние уходят искать другое убежище " +
                 "(плейтест 18.12: очередь росла до +12, рейд приносил «мёртвую» награду)")]
        [Min(1)] public int maxPendingSurvivors = 3;

        [Header("Вещи на выживших и охрана")]
        [Tooltip("Бонусы вещей выжившим: предмет → стат +N; у оружия — ещё сила в охране. Вещь без строки надевается без бонуса")]
        public List<SurvivorGearBonus> gear = new List<SurvivorGearBonus>();
        [Tooltip("Сколько выживших может быть в охране периметра")]
        [Min(0)] public int maxGuards = 4;
        [Tooltip("Сила охранника = (меткость + сила с вещами) × это + сила оружия")]
        [Min(0f)] public float guardStatWeight = 1f;
        [Tooltip("Подарок первому охраннику без оружия (раз за игру): «кое-что завалялось на складе»")]
        public ItemData starterWeapon;
        public ItemData starterAmmo;
        [Min(0)] public int starterAmmoCount = 20;

        /// <summary>Бонус вещи (null — нет строки).</summary>
        public SurvivorGearBonus GearFor(ItemData item) => item == null ? null : gear.Find(g => g.item == item);

        /// <summary>Сколько стату добавляют вещи на человеке.</summary>
        public int GearBonus(SurvivorState survivor, SurvivorStat stat)
        {
            int bonus = 0;
            ItemDatabase items = GameSession.Instance.Items;
            if (survivor?.gear == null || items == null || stat == SurvivorStat.None)
            {
                return 0;
            }
            foreach (string id in survivor.gear)
            {
                SurvivorGearBonus row = GearFor(items.GetById(id));
                if (row != null && row.stat == stat)
                {
                    bonus += row.bonus;
                }
            }
            return bonus;
        }

        public int StatWithGear(SurvivorState survivor, SurvivorStat stat) => survivor == null ? 0 : survivor.GetStat(stat) + GearBonus(survivor, stat);

        /// <summary>Ускорение от одного работника (0.3 = +30%).</summary>
        public float WorkerBonus(SurvivorState survivor, SurvivorStat stat) => workBonusBase + workBonusPerStat * StatWithGear(survivor, stat);

        [Header("Статы новичка (1..10)")]
        [Range(1, 10)] public int statMin = 1;
        [Range(1, 10)] public int statMax = 5;

        [Header("Бойцы: военные и полицейские для охраны")]
        [Tooltip("Имена бойцов латиницей (перевод — как у всех, SurvivorNames). Каждый — один человек: пока он в лагере или ждёт у ворот, второй такой не придёт. Вид — SurvivorLooks")]
        public List<string> fighters = new List<string> { "Jack", "Kate", "Frank", "Emma" };
        [Tooltip("Шанс, что новичок окажется бойцом (если есть свободное имя)")]
        [Range(0f, 1f)] public float fighterChance = 0.15f;
        [Tooltip("Сила и меткость бойца")]
        [Range(1, 10)] public int fighterCombatMin = 7;
        [Range(1, 10)] public int fighterCombatMax = 10;
        [Tooltip("Смекалка и выносливость бойца: в мастерской и огороде он слабее")]
        [Range(1, 10)] public int fighterWorkMin = 1;
        [Range(1, 10)] public int fighterWorkMax = 3;

        [Header("Дед (финал личной линии): лечение")]
        [Tooltip("Первая доза — этот предмет (ищут в Больнице)")]
        public string serumItemId = "serum";
        [Tooltip("Остальные дозы")]
        public string doseItemId = "medkit";
        [Min(1)] public int grandpaDoses = 3;
        [Tooltip("Доза раз в столько реальных часов; не дали ещё столько же — пропуск")]
        [Min(0.1f)] public float grandpaDoseHours = 24f;
        [Tooltip("Столько пропусков подряд — деда не спасти")]
        [Min(1)] public int grandpaMaxMisses = 2;
        [Header("Дед: статы (сила, меткость, смекалка, выносливость) и бонус к вышке")]
        public int grandpaStrength = 3;
        public int grandpaAim = 6;
        public int grandpaWits = 9;
        public int grandpaEndurance = 4;
        [Header("Нора Кейн, инженер (после «Военского сектора»): статы и скидка на починку")]
        public int noraStrength = 3;
        public int noraAim = 4;
        public int noraWits = 10;
        public int noraEndurance = 5;
        [Range(0f, 0.9f)] public float noraRepairDiscount = 0.25f;
        [Tooltip("Дед в лагере: интервал сигналов вышки ×")]
        [Range(0.1f, 1f)] public float grandpaRadioFactor = 0.7f;
        [Tooltip("Дедовы наушники на складе (деда отпустили / не спасли): интервал сигналов ×")]
        public string headphonesItemId = "grandpa_headphones";
        [Range(0.1f, 1f)] public float headphonesRadioFactor = 0.85f;

        [Header("Имена латиницей; перевод — Loc, ключ survivor.<имя маленькими>.name (SurvivorNames)")]
        public List<string> names = new List<string>();
    }
}
