using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Уровень опасности рейда, который идёт сейчас. Вне рейда — уровень I, все множители равны 1, поэтому спрашивать можно
    /// откуда угодно (зомби на базе — те же, что в рейде). Здоровье и урон враги берут в Awake, а он раньше загрузки сцены
    /// «для всех», поэтому здесь ничего не хранится: уровень известен <see cref="GameSession"/> ещё до загрузки.
    /// </summary>
    public static class RaidDanger
    {
        public static int Level => GameSession.Instance.CurrentDanger;

        private static RaidDangerLevel Rules => GameSession.Instance.DangerRules;

        public static float EnemyHealth => Rules.enemyHealth;
        public static float EnemyDamage => Rules.enemyDamage;
        public static float EnemySpeed => Rules.enemySpeed;
        public static float EnemySenses => Rules.enemySenses;
        public static float Zombies => Rules.zombies;
        public static float BossHealth => Rules.bossHealth;
        public static float BossDamage => Rules.bossDamage;
        public static float BossCooldown => Rules.bossCooldown;
        public static int BossExtraBarrage => Rules.bossExtraBarrage;

        public static int ScaleXp(int amount) => Mathf.RoundToInt(amount * Rules.xp);

        /// <summary>Сколько раз тянуть из таблицы лута.</summary>
        public static int ScaleRolls(int rolls) => Round(rolls * Rules.lootRolls);

        /// <summary>Размер стопки. Штучное (<paramref name="single"/>: оружие, аптечка, фрагмент) не множится — оно чаще попадается.</summary>
        public static int ScaleAmount(int amount, bool single) => single ? amount : Round(amount * Rules.lootAmount);

        /// <summary>Вес предмета в таблице лута.</summary>
        public static float ScaleWeight(ItemData item, float weight)
        {
            float rare = Rules.rareWeight;
            return rare > 1f && GameSession.Instance.DangerSettings.IsValuable(item) ? weight * rare : weight;
        }

        /// <summary>Дробная часть — шанс на лишнюю единицу: в среднем выходит ровно столько, сколько задано.</summary>
        private static int Round(float value)
        {
            int whole = Mathf.FloorToInt(value + 0.0001f);
            float rest = value - whole;
            return rest > 0.001f && Random.value < rest ? whole + 1 : whole;
        }
    }
}
