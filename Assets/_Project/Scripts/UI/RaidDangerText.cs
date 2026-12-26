using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>Уровень опасности словами. Числа берутся из настроек: поменяли баланс — поменялся и текст.</summary>
    public static class RaidDangerText
    {
        public static string Number(int level) => level <= 1 ? "I" : level == 2 ? "II" : level == 3 ? "III" : level.ToString();

        public static string Title(int level) => Loc.Format("ui.danger.title", Number(level));

        /// <summary>Чем этот уровень отличается от первого: враги, босс и добыча.</summary>
        public static string Rules(int level, RaidDangerLevel rules)
        {
            if (level <= 1)
            {
                return Loc.Get("ui.danger.plain");
            }
            string boss = Loc.Format("ui.danger.boss", Percent(rules.bossHealth), Percent(rules.bossDamage));
            if (rules.bossExtraBarrage > 0)
            {
                boss += Loc.Format("ui.danger.boss_series", rules.bossExtraBarrage);
            }
            return Loc.Format("ui.danger.enemies", Percent(rules.enemyHealth), Percent(rules.enemyDamage)) + "\n" + boss + "\n" +
                   Loc.Format("ui.danger.loot", Percent(rules.lootRolls * rules.lootAmount), Percent(rules.rareWeight), Percent(rules.xp));
        }

        private static int Percent(float multiplier) => Mathf.RoundToInt((multiplier - 1f) * 100f);
    }
}
