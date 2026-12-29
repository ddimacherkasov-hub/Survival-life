using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Старый союзник деда: что отнести, чтобы поверил, и что он потом присылает. Тексты: ally.&lt;id&gt;.name / .about.</summary>
    [Serializable]
    public class AllyData
    {
        [Tooltip("Хранится в сохранениях, не менять")]
        public string id;
        [Tooltip("Что несёт гонец (со склада и из рюкзака)")]
        public List<ItemStack> gift = new List<ItemStack>();
        [Tooltip("Сколько часов гонец в пути, туда и обратно")]
        [Min(0.01f)] public float hours = 2f;
        [Tooltip("Шанс ранения гонца до учёта меткости и силы")]
        [Range(0f, 1f)] public float injuryChance = 0.3f;
        [Tooltip("Что присылает, когда связь есть")]
        public List<ItemStack> supply = new List<ItemStack>();
        [Min(0.1f)] public float supplyHours = 24f;

        public string NameKey => "ally." + id + ".name";
        public string AboutKey => "ally." + id + ".about";
    }

    /// <summary>
    /// «Наследие выживших» (после финала): управляющий фермой, старые союзники, отряд на помощь аванпосту.
    /// Resources/Legacy.asset, создаёт Survival Life → Legacy → Build.
    /// </summary>
    [CreateAssetMenu(fileName = "Legacy", menuName = "Survival Life/Legacy Settings")]
    public class LegacySettings : ScriptableObject
    {
        public const string ResourcePath = "Legacy";

        [Header("Управляющий: польза по его самой сильной стороне")]
        [Tooltip("Польза без учёта характеристики (0.1 = 10%)")]
        [Min(0f)] public float managerBonusBase = 0.1f;
        [Tooltip("За каждое очко сильной стороны, с вещами (0.02 × 9 = +18%)")]
        [Min(0f)] public float managerBonusPerStat = 0.02f;

        [Header("Отряд на помощь аванпосту")]
        [Tooltip("Сколько человек можно послать на одну точку")]
        [Min(0)] public int helpersMax = 2;
        [Tooltip("Отбились с отрядом: натиск слабеет на столько прошлых нападений за каждого человека")]
        [Min(0)] public int calmPerHelper = 3;

        public List<AllyData> allies = new List<AllyData>();

        public static LegacySettings Load() => Resources.Load<LegacySettings>(ResourcePath);
    }
}
