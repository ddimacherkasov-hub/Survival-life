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
        // 27.12: час — это каждая третья ночь (сутки базы — 24 мин, бой с подготовкой — ещё несколько минут)
        [Min(0.1f)] public float hoursBetweenAttacks = 1f;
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
        [Tooltip("+ к силе за каждый уровень построек (кроме обороны: забор и турели не считаются)")]
        [Min(0f)] public float strengthPerBuildingLevel = 1f;
        [Tooltip("+ к силе за каждое прошлое нападение (0 — не растёт от числа ночей)")]
        [Min(0f)] public float strengthPerAttack = 0f;
        // Баланс 17.12 (2): крепкая ограда и турели 2–3 ур. сделали оборону в разы сильнее — орда идёт на шум обороны.
        [Tooltip("+ к силе за каждый уровень прочей обороны без огня выше 1-го")]
        [Min(0f)] public float strengthPerWallUpgrade = 1f;
        // 29.12: забор вместо двенадцати частоколов. Уровень забора 3 — это прежние частоколы 2 ур., и так далее
        [Tooltip("+ к силе за каждый уровень забора выше 2-го (крепкая ограда — заметный лагерь)")]
        [Min(0f)] public float strengthPerFenceLevel = 8f;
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
        // 27.12: орда растёт вместе с прокачкой. Слабый лагерь — прежняя сила, развитый — почти вдвое больше
        [Tooltip("+ к силе за каждый уровень Вилли выше 1-го")]
        [Min(0f)] public float strengthPerHeroLevel = 0.15f;
        [Tooltip("До такой силы (без сезона и эфира) орда не усиливается...")]
        [Min(0f)] public float growthFrom = 15f;
        [Tooltip("...а с такой усилена полностью")]
        [Min(1f)] public float growthFull = 60f;
        [Tooltip("Во сколько раз сильнее орда у развитого лагеря")]
        [Min(1f)] public float growthMax = 1.6f;
        [Tooltip("Сильнее орда не бывает, даже осенью с эфиром: иначе бой тянется слишком долго")]
        [Min(1f)] public float maxStrength = 260f;
        [Tooltip("Разброс силы: ±доля")]
        [Range(0f, 0.5f)] public float strengthSpread = 0.15f;

        [Header("Мягкий старт (плейтест 18.12)")]
        [Tooltip("Первые столько реальных часов новой игры приходят разведчики: сила не выше обороны (огонь + ловушки, " +
                 "минимум 1), прорыва нет — только царапины. Раньше новичок ловил 2–4 «прорыва», пока строить было нечем")]
        [Min(0f)] public float gentleHours = 24f;
        [Tooltip("Разведчиков приходит не меньше, чем на такую силу (если орда вообще такая): иначе Вилли не с кем драться")]
        [Min(1f)] public float gentleStrength = 5f;

        [Header("Риск радио (этап 6.4)")]
        [Tooltip("Эфир слышат и зомби: если вещание шло весь промежуток между нападениями, орда сильнее на эту долю " +
                 "(шло половину времени — на половину от неё)")]
        [Range(0f, 3f)] public float broadcastStrengthBonus = 0.5f;

        [Header("Бой вместе с Вилли (26.12): орда приходит, только когда игрок на базе")]
        [Tooltip("Орда у ворот: столько секунд на подготовку перед боем (уйти в рейд уже нельзя)")]
        [Min(0f)] public float prepSeconds = 60f;
        [Tooltip("Вернулся, а орда уже ждёт: столько секунд на подготовку")]
        [Min(0f)] public float returnPrepSeconds = 120f;
        [Tooltip("Здоровья зомби на единицу силы орды (Ходок — 60, это ровно 1)")]
        [Min(1f)] public float healthPerStrength = 60f;
        [Tooltip("Какую долю своего огня охрана и турели переводят в настоящий урон за бой. Остальное — дело Вилли")]
        [Range(0f, 2f)] public float defenseShare = 0.6f;
        [Tooltip("За сколько секунд охрана и турели отстреливают свою долю: слабая орда — X, сильная — Y")]
        public Vector2 battleSeconds = new Vector2(60f, 150f);
        [Tooltip("При такой силе орды бой длится дольше всего, и в ней больше всего тяжёлых зомби")]
        [Min(1f)] public float fullStrength = 110f;
        [Tooltip("Сколько зомби на базе одновременно: слабая орда — X, сильная — Y (телефон)")]
        public Vector2Int maxAlive = new Vector2Int(12, 22);
        [Tooltip("Сколько волн: слабая орда — X, сильная — Y")]
        public Vector2Int waves = new Vector2Int(2, 5);
        [Tooltip("Пауза между волнами (с)")]
        [Min(0f)] public float waveGap = 5f;
        [Tooltip("Волну не добили за столько секунд — следующая всё равно выходит")]
        [Min(5f)] public float waveMax = 25f;
        [Tooltip("Кто приходит. weight — у слабой орды, fullWeight — у сильной")]
        public List<HordeMember> horde = new List<HordeMember>();
        [Tooltip("Единица силы орды у ограды снимает столько прочности в секунду")]
        [Min(0f)] public float clawPerSecond = 0.6f;
        [Tooltip("Чем дольше зомби рвёт забор, тем злее: через столько секунд бьёт вдвое сильнее, потом втрое — до rageMax")]
        [Min(1f)] public float rageSeconds = 45f;
        [Min(1f)] public float rageMax = 4f;
        [Tooltip("Урон на цифрах (Вилли упал, налёт рейдеров): столько секций забора ломают, потом принимаются за турели")]
        [Min(1)] public int fallSections = 6;
        [Tooltip("Ловушка бьёт зомби у своего участка: урона в секунду каждому")]
        [Min(0f)] public float trapDamagePerSecond = 25f;
        [Tooltip("Ловушка замедляет: доля скорости")]
        [Range(0.05f, 1f)] public float trapSlow = 0.4f;
        [Tooltip("Прорыв опустошает склад не сразу: столько секунд, помноженных на силу зомби во дворе, — полный ущерб")]
        [Min(1f)] public float breachSeconds = 150f;
        [Tooltip("+ к ним за каждую единицу силы орды")]
        [Min(0f)] public float breachSecondsPerStrength = 3f;
        [Tooltip("Столько секунд на силу во дворе не страшны: быстро перебили — прорыва не было")]
        [Min(0f)] public float breachGrace = 20f;
        [Tooltip("Доля обычной добычи с убитых ночью зомби")]
        [Range(0f, 1f)] public float lootShare = 0.25f; // 27.12: было 0,35 — орды стали вдвое чаще и больше
        [Tooltip("Вилли упал: какая доля опыта за ночь остаётся")]
        [Range(0f, 1f)] public float fallXpShare = 0.5f;
        [Tooltip("Зум камеры в бою")]
        [Min(1f)] public float combatZoom = 9.5f;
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
        [Range(0f, 1f)] public float maxStashLoss = 0.2f; // 27.12: было 0,3 — орды стали вдвое чаще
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

        [Tooltip("Починка забора: на столько секций рассчитана цена его уровня (одна сломанная секция — repairCostFactor / столько)")]
        [Min(1)] public int repairSections = 24;

        [Header("Ловушки перед оградой (одноразовые, на одно нападение)")]
        [Tooltip("Колья, колючая проволока... Ставятся на места у забора, ослабляют орду и сгорают за ночь. id — в сохранение")]
        public List<TrapData> traps = new List<TrapData>();

        public TrapData GetTrap(string id) => string.IsNullOrEmpty(id) ? null : traps.Find(t => t != null && t.id == id);

        [Header("Мины за забором")]
        [Tooltip("С какого уровня Мастерской их можно ставить")]
        [Min(1)] public int mineWorkshopLevel = 2;
        [Tooltip("Цена целой стороны (12 мин). Дозарядка — доля по числу взорванных")]
        public List<SurvivalLife.Items.ItemStack> mineSideCost = new List<SurvivalLife.Items.ItemStack>();
        [Tooltip("Урон каждому зомби в радиусе взрыва (обычный зомби — около 60 здоровья)")]
        [Min(1f)] public float mineDamage = 110f;
        [Min(0.5f)] public float mineBlast = 2.4f;
        [Tooltip("Рвётся, когда зомби подошёл на столько метров")]
        [Min(0.2f)] public float mineTrigger = 1f;

        [Header("Отладка")]
        [Tooltip("Кнопка «Повредить (отладка)» снимает эту долю прочности")]
        [Range(0f, 1f)] public float debugDamageFraction = 0.4f;
    }

    /// <summary>Кто приходит в ночной орде: рейдовый префаб зомби и как часто он встречается.</summary>
    [System.Serializable]
    public class HordeMember
    {
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;
        [Min(0f)] public float fullWeight = 1f;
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
