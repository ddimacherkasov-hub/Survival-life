using SurvivalLife.Camp;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Условия рейда. День или ночь — выбор игрока на сборах. Погода у каждой локации своя и меняется с новыми сутками базы
    /// и после каждого рейда; она вычисляется из них, поэтому в сохранение ничего не пишется, а переоткрыв сборы,
    /// другую погоду не выпросить. В походе по локациям время суток и погода остаются прежними.
    /// </summary>
    public partial class GameSession
    {
        private RaidConditionSettings conditionSettings;
        private DayCycle calendar;
        private RaidCondition planned;

        public RaidConditionSettings ConditionSettings
        {
            get
            {
                if (conditionSettings == null)
                {
                    conditionSettings = Resources.Load<RaidConditionSettings>(RaidConditionSettings.ResourcePath);
                    if (conditionSettings == null)
                    {
                        conditionSettings = ScriptableObject.CreateInstance<RaidConditionSettings>();
                    }
                }
                return conditionSettings;
            }
        }

        /// <summary>Игрок собирается ночью. Не сохраняется: после перезапуска игры — снова день.</summary>
        public bool RaidAtNight { get; set; }

        /// <summary>Есть ли на локации ночь и погода (на первой — всегда ясный день).</summary>
        public bool HasConditions(LocationData location) => location != null && !ConditionSettings.IsAlwaysPlain(location.id);

        /// <summary>Погода на локации, если выйти сейчас.</summary>
        public RaidWeather RaidForecast(LocationData location)
        {
            if (!HasConditions(location))
            {
                return RaidWeather.Clear;
            }
            if (calendar == null)
            {
                calendar = Object.FindAnyObjectByType<DayCycle>();
            }
            int day = calendar != null ? calendar.DayIndexAt(calendar.NowTicks) : 0;
            int season = calendar != null ? (int)calendar.CurrentSeason : 0;
            return ConditionSettings.Pick(season, Roll(Camp.calendarStartUtcTicks + ":" + day + ":" + GetStat(StatRaids) + ":" + location.id));
        }

        /// <summary>Условия рейда, который начат (или начнётся) на этой локации.</summary>
        public RaidCondition CurrentCondition =>
            inRaid && !string.IsNullOrEmpty(currentLocationId) && !ConditionSettings.IsAlwaysPlain(currentLocationId) ? planned : default;

        private void PlanCondition(LocationData location) => planned = new RaidCondition(RaidAtNight, RaidForecast(location));

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Для проверок: какая погода будет в этом рейде.</summary>
        public void DebugPlanCondition(RaidCondition condition) => planned = condition;
#endif

        /// <summary>Жребий 0..1, одинаковый для одинаковой строки (FNV-1a; string.GetHashCode на разных устройствах разный).</summary>
        private static float Roll(string key)
        {
            uint hash = 2166136261;
            foreach (char c in key)
            {
                hash = (hash ^ c) * 16777619;
            }
            hash ^= hash >> 15;
            hash *= 2246822519;
            hash ^= hash >> 13;
            return (hash & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
