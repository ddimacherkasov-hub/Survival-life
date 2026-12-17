using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Сезоны по порядку года. Новые — только в конец (сериализуются числом).</summary>
    public enum Season
    {
        Spring,
        Summer,
        Autumn,
        Winter,
    }

    /// <summary>Сезонный множитель производства предмета (огород — консервы, колодец — вода).</summary>
    [Serializable]
    public class SeasonProduction
    {
        public ItemData item;
        [Min(0f)] public float factor = 1f;
    }

    /// <summary>Как сезон меняет жизнь лагеря.</summary>
    [Serializable]
    public class SeasonData
    {
        public Season season;
        public string nameKey = "season.spring";
        [Header("Ночь (часы базы): выжившие спят, охрана на постах, нападения")]
        [Range(0f, 24f)] public float morningHour = 6f;
        [Range(0f, 24f)] public float nightHour = 21f;
        [Header("Производство (только перечисленные предметы, остальные ×1)")]
        public List<SeasonProduction> production = new List<SeasonProduction>();
        [Header("Расход выживших за приём пищи (×)")]
        [Min(0f)] public float foodFactor = 1f;
        [Min(0f)] public float waterFactor = 1f;
        [Header("Обогрев")]
        [Tooltip("Топливо на обогрев за приём пищи каждого выжившего (0 — не нужно)")]
        [Min(0f)] public float heatingFuelPerMeal;
        [Tooltip("Не хватило топлива на обогрев — настроение минус")]
        [Min(0f)] public float moodCold = 10f;
        [Header("Ночные нападения")]
        [Tooltip("Сила орды ×")]
        [Min(0f)] public float hordeFactor = 1f;

        public float ProductionFactor(ItemData item)
        {
            SeasonProduction entry = item != null ? production.Find(p => p.item == item) : null;
            return entry != null ? entry.factor : 1f;
        }
    }

    /// <summary>
    /// Сезоны (этап 6.5). Data/Seasons/SeasonSettings.asset. Календарь идёт по часам базы (DayCycle):
    /// daysPerSeason суток базы — сезон, 4 сезона — год; новая игра начинается с весны.
    /// Дизайн — Docs/02_Design/Night_Attacks.md («Сезоны»).
    /// </summary>
    [CreateAssetMenu(fileName = "SeasonSettings", menuName = "Survival Life/Season Settings")]
    public class SeasonSettings : ScriptableObject
    {
        [Tooltip("Сколько суток базы длится сезон (сутки — DayCycleSettings.cycleMinutes)")]
        [Min(1)] public int daysPerSeason = 7;
        [Tooltip("За сколько игровых часов до смены сезона предупреждать")]
        [Min(0f)] public float warnHours = 24f;
        [Tooltip("Чем топят зимой")]
        public ItemData heatingFuel;
        [Tooltip("Весна, лето, осень, зима — по порядку")]
        public List<SeasonData> seasons = new List<SeasonData>();

        public SeasonData Get(Season season)
        {
            SeasonData data = seasons.Find(s => s.season == season);
            return data ?? (seasons.Count > 0 ? seasons[0] : null);
        }
    }
}
