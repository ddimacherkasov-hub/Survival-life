using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Насколько рейд труднее и богаче обычного. Все единицы — как на уровне I.</summary>
    [Serializable]
    public class RaidDangerLevel
    {
        [Header("Зомби и рейдеры")]
        [Min(0.1f)] public float enemyHealth = 1f;
        [Min(0f)] public float enemyDamage = 1f;
        [Tooltip("Скорость погони (и босса тоже)")]
        [Min(0.1f)] public float enemySpeed = 1f;
        [Tooltip("Дальше видят и слышат")]
        [Min(0.1f)] public float enemySenses = 1f;
        [Tooltip("Зомби на карте")]
        [Min(0f)] public float zombies = 1f;

        [Header("Босс — сверх BossDifficulty")]
        [Min(0.1f)] public float bossHealth = 1f;
        [Min(0f)] public float bossDamage = 1f;
        [Tooltip("Перезарядка ударов: 0.9 — бьёт чаще на 10%")]
        [Range(0.3f, 1f)] public float bossCooldown = 1f;
        [Tooltip("Лишние удары в серии с неба")]
        [Min(0)] public int bossExtraBarrage;

        [Header("Награда")]
        [Tooltip("Сколько раз тянем из таблиц лута (дробная часть — шанс на лишний раз)")]
        [Min(1f)] public float lootRolls = 1f;
        [Tooltip("Размер стопок: патроны, металл, ткань")]
        [Min(1f)] public float lootAmount = 1f;
        [Tooltip("Во сколько раз чаще попадается ценное (список valuables и всё необычное и редкое)")]
        [Min(1f)] public float rareWeight = 1f;
        [Min(1f)] public float xp = 1f;
    }

    /// <summary>
    /// Уровни опасности локаций: победил босса — та же локация открывается труднее и богаче. Лежит в Resources/RaidDanger.asset.
    /// Какой уровень открыт и выбран — <c>GameSession.OpenDanger / ChosenDanger</c>, что действует в рейде — <see cref="RaidDanger"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "RaidDanger", menuName = "Survival Life/Raid Danger")]
    public class RaidDangerSettings : ScriptableObject
    {
        public const string ResourcePath = "RaidDanger";

        [Tooltip("По порядку: I, II, III. Первый — обычный рейд, все единицы")]
        public RaidDangerLevel[] levels =
        {
            new RaidDangerLevel(),
            new RaidDangerLevel
            {
                enemyHealth = 1.3f, enemyDamage = 1.25f, enemySpeed = 1.05f, enemySenses = 1.1f, zombies = 1.1f,
                bossHealth = 1.2f, bossDamage = 1.15f, bossCooldown = 0.93f, bossExtraBarrage = 1,
                lootRolls = 1.25f, lootAmount = 1.15f, rareWeight = 1.5f, xp = 1.3f,
            },
            new RaidDangerLevel
            {
                enemyHealth = 1.65f, enemyDamage = 1.5f, enemySpeed = 1.1f, enemySenses = 1.2f, zombies = 1.2f,
                bossHealth = 1.4f, bossDamage = 1.3f, bossCooldown = 0.86f, bossExtraBarrage = 2,
                lootRolls = 1.5f, lootAmount = 1.3f, rareWeight = 2.2f, xp = 1.6f,
            },
        };

        [Tooltip("Ценное, хоть редкость у него и обычная: фрагменты, бронепластины, аптечки. Попадается чаще (rareWeight)")]
        public List<ItemData> valuables = new List<ItemData>();

        [Tooltip("Шанс детали для радио с 1-й, 2-й, 3-й… победы над боссом, пока её нет; дальше — как у последней. Уровень опасности не важен")]
        public float[] radioPartChances = { 0.5f, 0.75f, 1f };

        /// <summary>Шанс детали, если побед над этим боссом уже <paramref name="wins"/>.</summary>
        public float RadioPartChance(int wins) => radioPartChances == null || radioPartChances.Length == 0
            ? 1f : Mathf.Clamp01(radioPartChances[Mathf.Clamp(wins, 0, radioPartChances.Length - 1)]);

        public int Max => Mathf.Max(1, levels.Length);

        public RaidDangerLevel RulesFor(int level) =>
            levels.Length > 0 ? levels[Mathf.Clamp(level, 1, levels.Length) - 1] : new RaidDangerLevel();

        public bool IsValuable(ItemData item) => item != null && (item.rarity != ItemRarity.Common || valuables.Contains(item));
    }
}
