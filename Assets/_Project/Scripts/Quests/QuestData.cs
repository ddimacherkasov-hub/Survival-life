using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>Вид задания (для группировки в журнале). Новые — только в конец (в ассетах хранится число).</summary>
    public enum QuestKind
    {
        Story,
        Side,
        Season,
        Survivor,
        Radio,
        /// <summary>Личная история Вилли («Где дед?») — всегда сверху журнала.</summary>
        Personal,
        /// <summary>Заказ на рейд (8.5): перебить, зачистить, принести.</summary>
        Raid,
        /// <summary>Квест на день (<see cref="DailyQuests"/>).</summary>
        Daily,
    }

    /// <summary>О чём квест на день: каждый день по одному каждого вида. Новые — только в конец.</summary>
    public enum DailySlot
    {
        Fight,
        Raid,
        Base,
    }

    /// <summary>Что должно быть у игрока, чтобы квест на день был выполним. Новые — только в конец.</summary>
    public enum DailyNeed
    {
        None,
        /// <summary>Побеждён хоть один босс (кроме главаря рейдеров): можно сходить к нему снова.</summary>
        AnyBossDefeated,
        /// <summary>Есть постройка, где уже можно что-то сделать.</summary>
        Craft,
        /// <summary>Есть огород, колодец или дровяник.</summary>
        Production,
        /// <summary>Есть кого и куда отправить на вылазку.</summary>
        Expedition,
    }

    /// <summary>Тип цели. Новые — только в конец (в ассетах хранится число).</summary>
    public enum QuestGoalType
    {
        /// <summary>Постройка building уровня ≥ level, count штук.</summary>
        Build,
        /// <summary>На складе count штук item (consume — сдать при получении награды).</summary>
        HaveItems,
        /// <summary>Счётчик игры stat вырос на count с начала задания (рейды, нападения, крафт...). Ключи — GameSession.Stat*.</summary>
        Stat,
        /// <summary>В лагере живёт count выживших.</summary>
        Survivors,
        /// <summary>В радиовышке установлено count деталей радио.</summary>
        RadioParts,
        /// <summary>Побеждён босс локации locationId.</summary>
        BossDefeated,
        /// <summary>Прожить count суток базы с начала задания.</summary>
        SurviveDays,
        /// <summary>Есть связь с count старыми союзниками (LegacyController).</summary>
        Allies,
        /// <summary>Люди держат count аванпостов сразу.</summary>
        Outposts,
        /// <summary>Назначен управляющий фермой.</summary>
        Manager,
        /// <summary>«Новая цивилизация»: выполнено count условий поселения (CivilizationGoals).</summary>
        Civilization,
        /// <summary>Люди держат аванпост на локации locationId.</summary>
        OutpostAt,
    }

    [Serializable]
    public class QuestGoal
    {
        public QuestGoalType type;
        [Tooltip("Build: какая постройка")]
        public BuildingData building;
        [Tooltip("Build: какой уровень (≥)")]
        [Min(1)] public int level = 1;
        [Tooltip("HaveItems: какой предмет")]
        public ItemData item;
        [Tooltip("HaveItems: забрать предметы со склада при получении награды")]
        public bool consume;
        [Tooltip("Stat: ключ счётчика (raids_survived, attacks, attacks_repelled, rescued, crafted, recruited, bosses...)")]
        public string stat;
        [Tooltip("Stat: засчитать и то, что случилось до задания (событие бывает один раз)")]
        public bool ever;
        [Tooltip("BossDefeated, OutpostAt: id локации (junkyard...)")]
        public string locationId;
        [Tooltip("Сколько нужно (штук, раз, суток, выживших)")]
        [Min(1)] public int count = 1;
        [Tooltip("Квест на день: сколько нужно новичку (пока жив первый босс). 0 — столько же")]
        [Min(0)] public int easyCount;
        [Tooltip("Свой текст цели (ключ, {0} — сейчас, {1} — нужно). Пусто — текст по типу")]
        public string textKey;
    }

    /// <summary>
    /// Задание (этап 8): цели, награда, после каких заданий открывается. Тексты — по ключам
    /// quest.&lt;id&gt;.title / .desc. Состояние (идёт / выполнено / награда получена) — в сохранении (CampState.quests).
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Quest", fileName = "Q_NewQuest")]
    public class QuestData : ScriptableObject
    {
        [Tooltip("Не менять после выхода: хранится в сохранениях")]
        public string id = "new_quest";
        public string devName = "Новое задание";
        public string titleKey = "quest.new_quest.title";
        public string descriptionKey = "quest.new_quest.desc";
        public QuestKind kind = QuestKind.Story;
        [Tooltip("Порядок в журнале (меньше — выше)")]
        public int order;
        [Tooltip("Откроется, когда за все эти задания получена награда. Пусто — сразу")]
        public List<QuestData> requires = new List<QuestData>();
        [Tooltip("Откроется только после финала, когда судьба деда решена (вылечен, отпустили, не спасли)")]
        public bool afterFinale;
        [Tooltip("Откроется, только если счётчик needStat равен needValue (ветка выбора). Пусто — всегда")]
        public string needStat;
        public int needValue;
        [Tooltip("Откроется, только когда открыта эта локация (id). Пусто — всегда")]
        public string needLocationId;
        public List<QuestGoal> goals = new List<QuestGoal>();
        [Tooltip("Награда — на склад")]
        public List<ItemStack> rewards = new List<ItemStack>();
        [Tooltip("Награда, которую нельзя положить на склад (умение, лечение): ключ текста для строки «Награда». Само действие — в коде по id задания")]
        public string rewardKey;
        [Tooltip("Скрыто, пока не выполнено: появляется сразу выполненным (исходы выбора — судьба деда)")]
        public bool hiddenUntilDone;
        [Tooltip("Запись (страница дневника, перехват эфира…), открывается при получении награды и остаётся " +
                 "в «Дневнике деда». Пусто — без записи")]
        public string recordKey;
        [Tooltip("Запись зависит от выбора игрока: счётчик, его значение дописывается к ключу (record_1, record_2). Пусто — запись одна")]
        public string recordStat;

        /// <summary>Ключ текста записи с учётом выбора.</summary>
        public string RecordText => string.IsNullOrEmpty(recordStat) ? recordKey : recordKey + "_" + Mathf.Max(1, Save.GameSession.Instance.GetStat(recordStat));

        /// <summary>Шаблон (просьба выжившего, заказ на рейд, квест на день): выдаётся кодом, может повторяться.</summary>
        public bool IsTemplate => survivorRequest || raidContract || daily;

        [Header("Сезонное задание (8.4)")]
        [Tooltip("Открывается в начале своего сезона каждый год; не выполнил до конца сезона — провал (failMood всем)")]
        public bool seasonal;
        public Season season;

        [Header("Просьба выжившего (8.4)")]
        [Tooltip("Шаблон просьбы: его выдаёт SurvivorStories конкретному выжившему ({0} в текстах — имя). Сам не открывается")]
        public bool survivorRequest;
        [Tooltip("Сколько часов реального времени есть на выполнение просьбы или заказа; у сезонного — не меньше этого " +
                 "(срок — конец сезона, но не раньше чем через столько часов от выдачи)")]
        [Min(0.5f)] public float expireHours = 8f;
        [Tooltip("Награда выжившему: прибавка к стату")]
        public SurvivorStat rewardStat;
        [Min(0)] public int rewardStatAmount;

        [Header("Заказ на рейд (8.5)")]
        [Tooltip("Шаблон заказа: его выдаёт RaidContracts по расписанию (срок — expireHours). Сам не открывается")]
        public bool raidContract;
        [Tooltip("Локация заказа: выдаётся, только когда туда можно идти; в сборах у неё — подсказка. Пусто — любая")]
        public string contractLocationId;
        [Tooltip("Выдаётся, только если босс этой локации уже побеждён (повторная охота)")]
        public bool requiresBossDefeated;

        [Header("Квест на день")]
        [Tooltip("Шаблон квеста на день: выдаёт DailyQuests, срок — до полуночи. Нужная локация — contractLocationId")]
        public bool daily;
        public DailySlot dailySlot;
        public DailyNeed dailyNeed;
        [Tooltip("Как часто выпадает среди своего вида: 1 — обычно, 0.5 — вдвое реже")]
        [Min(0.01f)] public float dailyWeight = 1f;

        [Header("Настроение (8.4)")]
        [Tooltip("При получении награды: просьба — выжившему, иначе — всем в лагере")]
        [Min(0f)] public float rewardMood;
        [Tooltip("При провале (не успели): просьба — выжившему, сезонное — всем в лагере")]
        [Min(0f)] public float failMood;
    }
}
