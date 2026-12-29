using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>На что поселение налегает (одно из четырёх). Имена в сохранение не пишутся — там <see cref="CourseData.id"/>.</summary>
    public enum SettlementCourse
    {
        /// <summary>Стройка и крафт быстрее.</summary>
        Build,
        /// <summary>Огород, колодец и дровяник дают больше.</summary>
        Harvest,
        /// <summary>Охрана стреляет сильнее, аванпосты держатся крепче.</summary>
        Guard,
        /// <summary>Аванпосты и старые друзья шлют больше.</summary>
        Roads,
    }

    /// <summary>Курс поселения. Тексты: civ.course.&lt;id&gt;.name / .effect.</summary>
    [Serializable]
    public class CourseData
    {
        [Tooltip("Хранится в сохранениях, не менять")]
        public string id;
        public SettlementCourse course;
        [Tooltip("Польза (0.25 = 25%)")]
        [Min(0f)] public float bonus = 0.25f;
        [Tooltip("Оборона: прибавка к обороне каждого аванпоста")]
        [Min(0)] public int outpostPower;
    }

    /// <summary>
    /// «Новая цивилизация»: чего ждём от поселения и что даёт статус. Resources/Civilization.asset,
    /// создаёт Survival Life → Civilization → Build.
    /// </summary>
    [CreateAssetMenu(fileName = "Civilization", menuName = "Survival Life/Civilization Settings")]
    public class CivilizationSettings : ScriptableObject
    {
        public const string ResourcePath = "Civilization";
        public const string QuestId = "legacy_civilization";
        public const int MaxNameLength = 20;

        [Header("Условия поселения")]
        [Min(1)] public int goalHq = 4;
        [Min(1)] public int goalOutposts = 5;
        [Tooltip("Аванпост оборудован, когда укрепления не ниже")]
        [Min(0)] public int goalFort = 3;
        [Tooltip("Оборона фермы: забор, целые турели и здоровая охрана")]
        [Min(1)] public int goalFence = 4;
        [Min(1)] public int goalTurrets = 8;
        [Min(1)] public int goalGuards = 3;

        [Header("Курс поселения")]
        [Tooltip("Сменить курс можно через столько часов")]
        [Min(0f)] public float courseHours = 12f;
        public List<CourseData> courses = new List<CourseData>();

        public static CivilizationSettings Load() => Resources.Load<CivilizationSettings>(ResourcePath);

        public CourseData Course(string id) => string.IsNullOrEmpty(id) ? null : courses.Find(c => c.id == id);
    }
}
