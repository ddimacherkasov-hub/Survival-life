using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>Как показывать значение навыка: проценты, очки здоровья, HP/сек, ячейки.</summary>
    public enum SkillValueFormat
    {
        Percent,
        Health,
        HealthPerSecond,
        Slots,
    }

    /// <summary>Один навык героя. id идут в сохранение — не менять!</summary>
    [Serializable]
    public class HeroSkillDefinition
    {
        [Tooltip("id латиницей (сохранение, код: HeroSkills.*) — не менять!")]
        public string id;
        public string nameKey;
        public string descriptionKey;
        [Tooltip("Прибавка за одно очко (0.005 = 0.5%; для здоровья — HP; для ячеек — доля ячейки)")]
        public float perPoint;
        [Tooltip("Сколько очков можно вложить")]
        [Min(1)] public int maxPoints = 10;
        public SkillValueFormat format = SkillValueFormat.Percent;

        public float ValueAt(int points) => Mathf.Clamp(points, 0, maxPoints) * perPoint;
    }

    /// <summary>id навыков — для кода. Совпадают с id в ассете HeroProgression.</summary>
    public static class HeroSkills
    {
        public const string Health = "health";
        public const string Dodge = "dodge";
        public const string Crit = "crit";
        public const string Reload = "reload";
        public const string Accuracy = "accuracy";
        public const string Stamina = "stamina";
        public const string Regen = "regen";
        public const string Looting = "looting";
        public const string Luck = "luck";
        public const string BossHunter = "boss_hunter";
        public const string Carry = "carry";
        public const string Stealth = "stealth";
        public const string Throwing = "throwing";
        public const string Toughness = "toughness";
        public const string Stacks = "stacks";
    }

    /// <summary>
    /// Прокачка героя: уровни, опыт, очки и навыки. Ассет: Data/Hero/HeroProgression.asset
    /// (меню Survival Life → Create Hero Progression; создаёт и генератор рейда).
    /// </summary>
    [CreateAssetMenu(fileName = "HeroProgression", menuName = "Survival Life/Hero Progression")]
    public class HeroProgressionSettings : ScriptableObject
    {
        [Header("Уровни")]
        [Min(1)] public int maxLevel = 100;
        [Min(0)] public int pointsPerLevel = 3;
        [Tooltip("Опыта до 2-го уровня")]
        [Min(1)] public int xpBase = 100;
        [Tooltip("На сколько больше опыта нужно на каждый следующий уровень")]
        [Min(0)] public int xpGrowth = 40;

        [Header("Опыт")]
        [Tooltip("Бонус за успешный выход из рейда")]
        [Min(0)] public int extractionBonusXp = 50;

        [Header("Герой")]
        [Tooltip("Здоровье без прокачки")]
        [Min(1f)] public float baseHealth = 100f;
        [Tooltip("Регенерация включается, если героя не били столько секунд")]
        [Min(0f)] public float regenDelay = 5f;
        [Tooltip("Очищенная R-7 (награда за Восьмого): до какой доли здоровья раны затягиваются сами")]
        [Range(0f, 1f)] public float serumLimit = 0.5f;
        [Tooltip("Очищенная R-7: сколько здоровья в секунду")]
        [Min(0f)] public float serumPerSecond = 1.5f;
        [Tooltip("Очищенная R-7 действует, если героя не били столько секунд")]
        [Min(0f)] public float serumDelay = 8f;
        [Tooltip("Потолок снижения урона: броня + закалка")]
        [Range(0f, 0.95f)] public float maxDamageReduction = 0.75f;

        [Header("Раны после рейда")]
        [Tooltip("За столько реальных часов здоровье само восстанавливается с нуля до полного (лазарет ускоряет: injuryTimeFactor)")]
        [Min(0f)] public float woundHealHours = 4f;
        [Tooltip("Меньше этой доли здоровья после рейда или гибели не остаётся")]
        [Range(0.05f, 1f)] public float woundMinHealth = 0.4f;
        [Tooltip("Первые рейды новой игры ран не оставляют")]
        [Min(0)] public int woundFreeRaids = 2;

        [Header("Сброс навыков")]
        [Tooltip("Сбросить навыки можно только на базе. Выключить — можно и в рейде. Сброс бесплатный")]
        public bool resetOnlyAtHome = true;

        [Header("Навыки")]
        public List<HeroSkillDefinition> skills = new List<HeroSkillDefinition>();

        /// <summary>Опыта нужно, чтобы с уровня level перейти на следующий.</summary>
        public int XpToNext(int level) => xpBase + xpGrowth * Mathf.Max(0, level - 1);

        public HeroSkillDefinition Find(string id)
        {
            foreach (HeroSkillDefinition s in skills)
            {
                if (s != null && s.id == id)
                {
                    return s;
                }
            }
            return null;
        }
    }
}
