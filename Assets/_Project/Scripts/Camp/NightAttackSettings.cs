using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ночные атаки и оборона (этап 6). Data/Defense/NightAttackSettings.asset.
    /// Расписание, сила орды, бой на цифрах, последствия, починка. Дизайн — Docs/02_Design/Night_Attacks.md.
    /// </summary>
    [CreateAssetMenu(fileName = "NightAttackSettings", menuName = "Survival Life/Night Attack Settings")]
    public class NightAttackSettings : ScriptableObject
    {
        [Header("Расписание (реальное время)")]
        [Tooltip("Первое нападение в новой игре — не раньше, чем через столько реальных часов")]
        [Min(0f)] public float firstAttackDelayHours = 1f;
        [Tooltip("Между нападениями — не меньше стольких реальных часов (нападение — в ближайшую ночь после)")]
        [Min(0.1f)] public float hoursBetweenAttacks = 2f;
        [Tooltip("В котором часу ночи (часы базы) приходит орда")]
        [Range(0f, 24f)] public float attackHour = 2f;
        [Tooltip("За сколько игровых часов до нападения появляется предупреждение")]
        [Min(0f)] public float warnHours = 12f;

        [Header("Орда")]
        // Баланс 17.12: сила орды — по размеру лагеря (выжившие + уровни построек), а не по числу ночей.
        // Большой лагерь шумнее и заметнее; полная оборона (4 охранника + 4 турели) держит полностью отстроенную базу.
        [Tooltip("Сила орды на пустую базу")]
        [Min(0f)] public float baseStrength = 2f;
        [Tooltip("+ к силе за каждого выжившего в лагере")]
        [Min(0f)] public float strengthPerSurvivor = 2f;
        [Tooltip("+ к силе за каждый уровень построек (кроме обороны: частокол и турели не считаются)")]
        [Min(0f)] public float strengthPerBuildingLevel = 1f;
        [Tooltip("+ к силе за каждое прошлое нападение (0 — не растёт от числа ночей)")]
        [Min(0f)] public float strengthPerAttack = 0f;
        // Баланс 17.12 (2): частокол 3–4 ур. и турели 2–3 ур. сделали оборону в разы сильнее — орда идёт на шум обороны.
        [Tooltip("+ к силе за каждый уровень частокола выше 1-го (крепкая ограда — заметный лагерь)")]
        [Min(0f)] public float strengthPerWallUpgrade = 1f;
        [Tooltip("+ к силе за каждый уровень турели выше 1-го (спаренные, огнемёты и миниганы шумят на всю округу)")]
        [Min(0f)] public float strengthPerTurretUpgrade = 3f;
        // 25.12: турелей до 8 — каждая сверх четырёх усиливает орду, но меньше, чем стреляет сама (даже осенью с эфиром)
        [Tooltip("Сколько турелей не привлекают лишнюю орду")]
        [Min(0)] public int freeTurrets = 4;
        [Tooltip("+ к силе: такая доля огня каждой турели сверх freeTurrets. Больше ~0,2 — лишняя турель осенью станет во вред")]
        [Range(0f, 1f)] public float extraTurretShare = 0.2f;
        // Плейтест 18.12: у пассивного лагеря (мало построек и людей) орда не росла всю неделю — оборона переставала быть решением
        [Tooltip("+ к силе за каждые реальные сутки с начала игры")]
        [Min(0f)] public float strengthPerDay = 1f;
        [Tooltip("Прибавка от суток — не больше этого")]
        [Min(0f)] public float maxDayStrength = 10f;
        [Tooltip("Разброс силы: ±доля")]
        [Range(0f, 0.5f)] public float strengthSpread = 0.15f;

        [Header("Мягкий старт (плейтест 18.12)")]
        [Tooltip("Первые столько реальных часов новой игры приходят разведчики: сила не выше обороны (огонь + ловушки, " +
                 "минимум 1), прорыва нет — только царапины. Раньше новичок ловил 2–4 «прорыва», пока строить было нечем")]
        [Min(0f)] public float gentleHours = 24f;

        [Header("Риск радио (этап 6.4)")]
        [Tooltip("Эфир слышат и зомби: если вещание шло весь промежуток между нападениями, орда сильнее на эту долю " +
                 "(шло половину времени — на половину от неё)")]
        [Range(0f, 3f)] public float broadcastStrengthBonus = 0.5f;

        [Header("Ночь нападения на базе (6.3)")]
        [Tooltip("Бой виден на базе столько игровых часов до расчёта (орда у стен, охрана и турели стреляют)")]
        [Min(0f)] public float battleHours = 1f;
        [Tooltip("Реплики охранников в бою (ключи Loc)")]
        public List<string> battleKeys = new List<string>
        {
            "chatter.battle.1", "chatter.battle.2", "chatter.battle.3", "chatter.battle.4",
            "chatter.battle.5", "chatter.battle.6", "chatter.battle.7", "chatter.battle.8",
        };

        [Header("Бой")]
        [Tooltip("Сколько прочности снимает 1 непогашенная огнём единица силы орды")]
        [Min(0f)] public float damagePerStrength = 10f;
        [Tooltip("Даже отбитая орда царапает оборону: эта доля от (сила × урон за единицу)")]
        [Range(0f, 1f)] public float scratchFactor = 0.1f;

        [Header("Прорыв (обороны не хватило)")]
        [Tooltip("Сколько ресурсов, еды, патронов и медицины со склада пропадает при полном прорыве (доля каждого)")]
        [Range(0f, 1f)] public float maxStashLoss = 0.3f;
        [Tooltip("Шанс ранения охранника на посту")]
        [Range(0f, 1f)] public float guardInjuryChance = 0.3f;
        [Tooltip("Шанс ранения остальных в лагере")]
        [Range(0f, 1f)] public float campInjuryChance = 0.15f;
        [Tooltip("Сколько реальных часов раненый не работает и не стоит на посту")]
        [Min(0f)] public float injuryHours = 6f;
        [Tooltip("Настроение всех в лагере после прорыва: минус")]
        [Min(0f)] public float breachMood = 15f;
        [Tooltip("Настроение всех в лагере после отбитой орды: плюс")]
        [Min(0f)] public float victoryMood = 5f;

        [Header("Починка")]
        [Tooltip("Полная починка разрушенной постройки стоит эту долю цены её уровня (поломка наполовину — половину от этого)")]
        [Range(0f, 2f)] public float repairCostFactor = 0.3f; // 18.12: было 0,5 — ремонт съедал дерево

        [Header("Ловушки перед оградой (одноразовые, на одно нападение)")]
        [Tooltip("Колья, колючая проволока... Ставятся на участки обороны, ослабляют орду и сгорают за ночь. id — в сохранение")]
        public List<TrapData> traps = new List<TrapData>();

        public TrapData GetTrap(string id) => string.IsNullOrEmpty(id) ? null : traps.Find(t => t != null && t.id == id);

        [Header("Отладка")]
        [Tooltip("Кнопка «Повредить (отладка)» снимает эту долю прочности")]
        [Range(0f, 1f)] public float debugDamageFraction = 0.4f;
    }

    /// <summary>Ловушка у ограды: цена и на сколько ослабляет орду. id в сохранениях не менять.</summary>
    [System.Serializable]
    public class TrapData
    {
        public string id = "stakes";
        public string nameKey = "trap.stakes.name";
        public List<SurvivalLife.Items.ItemStack> cost = new List<SurvivalLife.Items.ItemStack>();
        [Tooltip("Сколько силы орды снимает (сгорает за одно нападение)")]
        [Min(1)] public int power = 2;
    }
}
