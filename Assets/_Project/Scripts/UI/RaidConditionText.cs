using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;

namespace SurvivalLife.UI
{
    /// <summary>Условия рейда словами: «Ночь, дождь» и что это меняет. Для сборов и надписи в начале рейда.</summary>
    public static class RaidConditionText
    {
        public static string Weather(RaidWeather weather) => Loc.Get(weather == RaidWeather.Rain ? "ui.condition.rain"
            : weather == RaidWeather.Fog ? "ui.condition.fog" : "ui.condition.clear");

        public static string Title(RaidCondition condition) =>
            Loc.Format("ui.condition.title", Loc.Get(condition.Night ? "ui.condition.night" : "ui.condition.day"), Weather(condition.Weather));

        /// <summary>Что меняется в бою; в ясный день — пусто.</summary>
        public static string Rules(RaidCondition condition)
        {
            var lines = new List<string>();
            if (condition.Night)
            {
                lines.Add(Loc.Get("ui.condition.night_rules"));
            }
            if (condition.Weather == RaidWeather.Rain)
            {
                lines.Add(Loc.Get("ui.condition.rain_rules"));
            }
            else if (condition.Weather == RaidWeather.Fog)
            {
                lines.Add(Loc.Get("ui.condition.fog_rules"));
            }
            return string.Join("\n", lines);
        }
    }
}
