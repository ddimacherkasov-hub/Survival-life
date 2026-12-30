using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Стат выжившего. None — постройке подходит любой (бонус только базовый).</summary>
    public enum SurvivorStat
    {
        None,
        Strength,
        Aim,
        Wits,
        Endurance,
    }

    /// <summary>Один выживший в лагере. Только данные — сохраняется в JSON вместе с лагерем (CampState).</summary>
    [Serializable]
    public class SurvivorState
    {
        [Tooltip("Уникальный id (для назначений и сохранений)")]
        public string id;
        [Tooltip("Имя латиницей из SurvivorSettings (в старых сохранениях — русское). На экран — DisplayName")]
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
        [Tooltip("Надетые вещи и оружие: id предметов (по одной на место, см. GearSlot). Сняты — вернулись на склад")]
        public List<string> gear = new List<string>();
        [Tooltip("Когда ушёл на вылазку (job = expedition:локация)")]
        public long expeditionStartUtcTicks;
        [Tooltip("До какого момента ранен (0 — здоров): лежит в кровати, не работает")]
        public long injuredUntilUtcTicks;
        [Tooltip("Когда последний раз тренировался в тире (версия 27)")]
        public long lastTrainUtcTicks;
        [Tooltip("Ушёл на вылазку на грузовике деда: быстрее, больше добычи (версия 27)")]
        public bool byTruck;

        /// <summary>Префикс работы «в постройке»: job = "lot:" + id участка.</summary>
        public const string LotJobPrefix = "lot:";

        /// <summary>Работа «охрана периметра».</summary>
        public const string GuardJob = "guard";

        /// <summary>Работа «управляющий фермой» (CampController.Manager): один на лагерь.</summary>
        public const string ManagerJob = "manager";

        /// <summary>id деда (вылечили в финале): не уходит из лагеря, на вылазки и по сигналам не ходит.</summary>
        public const string GrandpaId = "grandpa";

        public bool IsGrandpa => id == GrandpaId;

        /// <summary>id Норы Кейн (NoraAtHome) и имя её наряда в SurvivorLooks.</summary>
        public const string NoraId = "nora_kane";
        public const string NoraLook = "NoraKane";

        public bool IsNora => id == NoraId;

        /// <summary>Дед и Нора: живут на ферме насовсем, кровать не занимают, за ворота не ходят.</summary>
        public bool StaysHome => IsGrandpa || IsNora;

        /// <summary>Имя на языке игры.</summary>
        public string DisplayName => IsGrandpa ? Localization.Loc.Get("grandpa.name") : IsNora ? Localization.Loc.Get("nora.name") : SurvivorNames.Show(name);

        public bool HasJob => !string.IsNullOrEmpty(job);

        public bool IsGuard => job == GuardJob;

        public bool IsManager => job == ManagerJob;

        /// <summary>Префикс вылазки: job = "expedition:" + id локации.</summary>
        public const string ExpeditionJobPrefix = "expedition:";

        public bool IsAway => job != null && job.StartsWith(ExpeditionJobPrefix);

        /// <summary>Ушёл по сигналу вышки (8.3): job = "expedition:radio:" + id события. Тоже IsAway.</summary>
        public const string RadioJobPrefix = ExpeditionJobPrefix + "radio:";

        public bool IsRadioTrip => job != null && job.StartsWith(RadioJobPrefix);

        /// <summary>Держит аванпост (штаб заставы): job = "expedition:outpost:" + id локации. Тоже IsAway, но не возвращается сам.</summary>
        public const string OutpostJobPrefix = ExpeditionJobPrefix + "outpost:";

        public bool IsOutpost => job != null && job.StartsWith(OutpostJobPrefix);

        /// <summary>id локации аванпоста или null.</summary>
        public string OutpostLocationId => IsOutpost ? job.Substring(OutpostJobPrefix.Length) : null;

        /// <summary>В отряде на помощь аванпосту: job = "expedition:help:" + id локации. Тоже IsAway, вернётся после нападения.</summary>
        public const string HelpJobPrefix = ExpeditionJobPrefix + "help:";

        public bool IsHelper => job != null && job.StartsWith(HelpJobPrefix);

        /// <summary>id локации аванпоста, которому помогает, или null.</summary>
        public string HelpLocationId => IsHelper ? job.Substring(HelpJobPrefix.Length) : null;

        /// <summary>Гонец к старому союзнику: job = "expedition:ally:" + id союзника. Тоже IsAway.</summary>
        public const string AllyJobPrefix = ExpeditionJobPrefix + "ally:";

        public bool IsMessenger => job != null && job.StartsWith(AllyJobPrefix);

        /// <summary>id союзника, к которому идёт, или null.</summary>
        public string AllyId => IsMessenger ? job.Substring(AllyJobPrefix.Length) : null;

        /// <summary>Обычная вылазка за лутом: не сигнал вышки, не аванпост, не отряд и не гонец.</summary>
        public bool IsTrip => IsAway && !IsRadioTrip && !IsOutpost && !IsHelper && !IsMessenger;

        /// <summary>id события вышки или null.</summary>
        public string RadioEventId => IsRadioTrip ? job.Substring(RadioJobPrefix.Length) : null;

        /// <summary>id локации вылазки или null.</summary>
        public string ExpeditionLocationId => IsAway ? job.Substring(ExpeditionJobPrefix.Length) : null;

        public bool IsInjuredAt(long utcTicks) => injuredUntilUtcTicks > utcTicks;

        public bool IsInjuredNow => IsInjuredAt(DateTime.UtcNow.Ticks);

        /// <summary>Можно занять делом: без работы, не на вылазке и не ранен.</summary>
        public bool IsFree => !HasJob && !IsInjuredNow;

        /// <summary>В лагере и здоров: можно поставить на любое дело (с прежнего места уйдёт).</summary>
        public bool IsAvailable => !IsAway && !IsInjuredNow;

        /// <summary>id участка, где работает, или null.</summary>
        public string WorkLotId => job != null && job.StartsWith(LotJobPrefix) ? job.Substring(LotJobPrefix.Length) : null;

        /// <summary>Самый высокий стат выжившего (прибавки — до него).</summary>
        public const int MaxStat = 10;

        /// <summary>Прибавить к стату (не выше MaxStat, не ниже 1).</summary>
        public void AddToStat(SurvivorStat stat, int amount)
        {
            switch (stat)
            {
                case SurvivorStat.Strength: strength = Mathf.Clamp(strength + amount, 1, MaxStat); break;
                case SurvivorStat.Aim: aim = Mathf.Clamp(aim + amount, 1, MaxStat); break;
                case SurvivorStat.Wits: wits = Mathf.Clamp(wits + amount, 1, MaxStat); break;
                case SurvivorStat.Endurance: endurance = Mathf.Clamp(endurance + amount, 1, MaxStat); break;
            }
        }

        /// <summary>Изменить настроение (0..100).</summary>
        public void AddMood(float delta) => mood = Mathf.Clamp(mood + delta, 0f, 100f);

        public int GetStat(SurvivorStat stat)
        {
            switch (stat)
            {
                case SurvivorStat.Strength: return strength;
                case SurvivorStat.Aim: return aim;
                case SurvivorStat.Wits: return wits;
                case SurvivorStat.Endurance: return endurance;
                default: return 0;
            }
        }
    }
}
