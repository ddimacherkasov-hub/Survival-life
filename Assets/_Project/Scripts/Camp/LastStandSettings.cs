using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Одна волна «Последнего рубежа».</summary>
    [Serializable]
    public class LastStandWave
    {
        [Tooltip("Сила обычных зомби (Ходок — 1)")]
        [Min(1f)] public float strength = 30f;
        [Tooltip("Сколько тяжёлых: 0 — одни ходоки и бегуны, 1 — полицейские, бронированные и толстяки")]
        [Range(0f, 1f)] public float heavy = 0.5f;
        [Tooltip("Откуда идут: 0 север, 1 восток, 2 юг (ворота), 3 запад")]
        public int[] sides = { 0 };
        [Tooltip("С этой волной выходит Таран")]
        public bool boss;
    }

    /// <summary>
    /// «Последний рубеж» — сюжетный бой за ферму после «Наследия выживших». Начинает его игрок, сила волн не растёт от
    /// прокачки лагеря: лучше подготовился — меньше потерь. Resources/LastStand.asset, создаёт Survival Life → Last Stand → Build.
    /// </summary>
    [CreateAssetMenu(fileName = "LastStand", menuName = "Survival Life/Last Stand Settings")]
    public class LastStandSettings : ScriptableObject
    {
        public const string ResourcePath = "LastStand";
        /// <summary>Задание цепочки «Наследие выживших». Хранится в сохранениях, не менять.</summary>
        public const string QuestId = "legacy_last_stand";

        [Header("Бой")]
        public List<LastStandWave> waves = new List<LastStandWave>();
        [Tooltip("Особый сильный зомби последней волны (StandBoss)")]
        public GameObject boss;
        [Tooltip("Секунды от начала боя до первой волны")]
        [Min(0f)] public float firstWaveDelay = 6f;
        [Tooltip("Передышка между волнами, секунд")]
        [Min(5f)] public float breatherSeconds = 45f;
        [Tooltip("Сколько зомби на базе одновременно (телефон)")]
        [Min(4)] public int maxAlive = 22;
        [Tooltip("За сколько секунд охрана и турели отстреливают свою долю (см. NightAttackSettings.defenseShare). Меньше — помогают сильнее")]
        [Min(30f)] public float supportSeconds = 200f;

        [Header("Поражение")]
        [Tooltip("Вилли упал: потери не меньше такой доли полного прорыва (склад, раны). 0.35 — примерно 7% склада")]
        [Range(0f, 1f)] public float lossHarm = 0.35f;

        [Header("Готовность: сколько нужно на 100%")]
        [Min(1)] public int goalFence = 4;
        [Min(1)] public int goalTurretFire = 130;
        [Min(1)] public int goalGuards = 4;
        [Min(1)] public int goalMines = 48;
        [Tooltip("Магазинов к стволам в рюкзаке и на складе")]
        [Min(1)] public int goalMagazines = 30;
        [Min(1)] public int goalHeals = 8;
        [Tooltip("Дерева и металла на складе для починки в передышках")]
        [Min(1)] public int goalWood = 40;
        [Min(1)] public int goalMetal = 20;
        [Tooltip("С такой готовностью бой по силам, но с потерями; ниже — предупредить")]
        [Range(0f, 1f)] public float fairReadiness = 0.5f;
        [Tooltip("С такой — всё готово")]
        [Range(0f, 1f)] public float goodReadiness = 0.85f;

        public static LastStandSettings Load() => Resources.Load<LastStandSettings>(ResourcePath);

        /// <summary>Сила волны вместе с Тараном.</summary>
        public float StrengthOf(int wave, float healthPerStrength)
        {
            LastStandWave data = waves[wave];
            return data.strength + (data.boss ? BossStrength(healthPerStrength) : 0f);
        }

        /// <summary>Сила первых <paramref name="count"/> волн.</summary>
        public float StrengthOfFirst(int count, float healthPerStrength)
        {
            float sum = 0f;
            for (int i = 0; i < count && i < waves.Count; i++)
            {
                sum += StrengthOf(i, healthPerStrength);
            }
            return sum;
        }

        public float BossStrength(float healthPerStrength)
        {
            var ai = boss != null ? boss.GetComponent<Enemies.ZombieAI>() : null;
            return ai != null && ai.Data != null ? ai.Data.maxHealth / Mathf.Max(1f, healthPerStrength) : 0f;
        }
    }
}
