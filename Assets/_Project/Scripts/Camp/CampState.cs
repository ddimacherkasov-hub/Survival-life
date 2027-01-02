using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Сколько прочности потеряла секция забора. key — сторона × 100 + место вдоль неё (FenceSection.Key).</summary>
    [Serializable]
    public class FenceDamage
    {
        public int key;
        public float damage;
    }

    /// <summary>
    /// Состояние одного участка: что стоит, какого уровня, идёт ли стройка.
    /// Только id и числа — готово к JSON-сохранению (шаг 6).
    /// </summary>
    [Serializable]
    public class LotState
    {
        public string lotId;
        public string buildingId;
        [Tooltip("Сколько прочности потеряно (турели); 0 — целая")]
        public float damage;
        [Tooltip("Достроенный уровень. 0 — постройка ещё возводится впервые")]
        public int level;
        [Tooltip("До какого уровня идёт стройка. Равен level — стройки нет")]
        public int targetLevel;
        [Tooltip("Когда стройка закончится: DateTime.UtcNow.Ticks")]
        public long finishUtcTicks;
        [Tooltip("Полное время стройки в секундах (защита от перевода часов)")]
        public float durationSeconds;
        [Tooltip("Ветка улучшения (турель 3 ур.: flamethrower / minigun); пусто — основные уровни. С версии сохранения 24")]
        public string branch;
        [Tooltip("На какую ветку идёт стройка (улучшение или переоборудование); пусто — ветка не меняется")]
        public string targetBranch;
        [Tooltip("Ловушка перед оградой (NightAttackSettings.traps): сгорает в ближайшее нападение. Пусто — нет (версия 27)")]
        public string trapId;
        [Tooltip("Где стоит постройка двора (середина, X и Z). С версии сохранения 46; у забора и на заставе место задаёт участок")]
        public float x;
        public float z;
        [Tooltip("Место уже записано (нет — игра до версии 46: место берётся по id прежнего участка)")]
        public bool placed;

        public void PutAt(Vector2 point)
        {
            x = point.x;
            z = point.y;
            placed = true;
        }

        [Header("Производство")]
        [Tooltip("Сколько продукции накоплено в постройке (дробное — копится понемногу)")]
        public float stored;
        [Tooltip("До какого момента производство уже посчитано: DateTime.UtcNow.Ticks. 0 — ещё не начиналось")]
        public long productionUtcTicks;

        [Header("Крафт")]
        [Tooltip("Какой рецепт в работе или готов к выдаче (пусто — крафта нет)")]
        public string craftRecipeId;
        [Tooltip("Когда крафт закончится: DateTime.UtcNow.Ticks")]
        public long craftFinishUtcTicks;
        [Tooltip("Полное время крафта в секундах (защита от перевода часов)")]
        public float craftDurationSeconds;
        [Tooltip("Сколько штук ещё не забрали (после окончания крафта)")]
        public int craftCount;

        [Header("Интерьер (с версии сохранения 8)")]
        [Tooltip("Мебель внутри (Дом)")]
        public List<FurnitureState> furniture = new List<FurnitureState>();
        [Tooltip("Стартовая мебель уже расставлена (в старых сохранениях — нет, расставится по кроватям уровня)")]
        public bool interiorReady;

        public bool IsConstructing => targetLevel > level;
        public bool HasCraft => !string.IsNullOrEmpty(craftRecipeId);

        /// <summary>Сколько секунд крафта осталось (0 — готово). Перевод часов назад не даёт больше полного времени.</summary>
        public float CraftRemainingSeconds(DateTime utcNow)
        {
            if (!HasCraft)
            {
                return 0f;
            }
            double remaining = (new DateTime(craftFinishUtcTicks, DateTimeKind.Utc) - utcNow).TotalSeconds;
            if (remaining > craftDurationSeconds)
            {
                craftFinishUtcTicks = utcNow.AddSeconds(craftDurationSeconds).Ticks;
                remaining = craftDurationSeconds;
            }
            return remaining > 0 ? (float)remaining : 0f;
        }

        public void StartCraft(string recipeId, int count, float seconds, DateTime utcNow)
        {
            craftRecipeId = recipeId;
            craftCount = count;
            craftDurationSeconds = Math.Max(0f, seconds);
            craftFinishUtcTicks = utcNow.AddSeconds(craftDurationSeconds).Ticks;
        }

        public void ClearCraft()
        {
            craftRecipeId = null;
            craftCount = 0;
            craftFinishUtcTicks = 0;
            craftDurationSeconds = 0f;
        }

        /// <summary>Сколько секунд осталось (0 — готово). Перевод часов назад не даёт больше полного времени.</summary>
        public float RemainingSeconds(DateTime utcNow)
        {
            if (!IsConstructing)
            {
                return 0f;
            }
            double remaining = (new DateTime(finishUtcTicks, DateTimeKind.Utc) - utcNow).TotalSeconds;
            if (remaining > durationSeconds)
            {
                // Часы перевели назад — не даём стройке удлиниться
                finishUtcTicks = utcNow.AddSeconds(durationSeconds).Ticks;
                remaining = durationSeconds;
            }
            return remaining > 0 ? (float)remaining : 0f;
        }

        /// <summary>Доля готовности 0..1.</summary>
        public float Progress(DateTime utcNow)
        {
            if (!IsConstructing || durationSeconds <= 0f)
            {
                return 1f;
            }
            return 1f - RemainingSeconds(utcNow) / durationSeconds;
        }

        public void StartConstruction(int toLevel, float seconds, DateTime utcNow)
        {
            targetLevel = toLevel;
            durationSeconds = Math.Max(0f, seconds);
            finishUtcTicks = utcNow.AddSeconds(durationSeconds).Ticks;
        }

        /// <summary>
        /// Досчитать производство до момента untilTicks по ставке perHour, не больше capacity.
        /// Часы переведены назад — производство за это время не идёт.
        /// </summary>
        public void AccrueProduction(long untilTicks, float perHour, int capacity)
        {
            if (productionUtcTicks > 0 && untilTicks > productionUtcTicks && perHour > 0f && capacity > 0)
            {
                double hours = (untilTicks - productionUtcTicks) / (double)TimeSpan.TicksPerHour;
                stored = (float)Math.Min(capacity, stored + perHour * hours);
            }
            if (capacity > 0 && stored > capacity)
            {
                stored = capacity; // после уменьшения лимита (на будущее)
            }
            productionUtcTicks = untilTicks;
        }

        public void CompleteConstruction()
        {
            level = targetLevel;
            if (!string.IsNullOrEmpty(targetBranch))
            {
                branch = targetBranch;
                targetBranch = null;
            }
            finishUtcTicks = 0;
            durationSeconds = 0f;
        }
    }

    /// <summary>Предмет и количество (по id) — для отчётов в сохранении.</summary>
    [Serializable]
    public class ItemCount
    {
        public string id;
        public int count;
    }

    /// <summary>
    /// Судьба деда после финала «Где дед?»: дед укушен — лечить (Лазарет, Сыворотка, потом аптечки раз в сутки)
    /// или отпустить. Время — DateTime.UtcNow.Ticks.
    /// </summary>
    /// <summary>
    /// Аванпост (штаб заставы): выживший держит зачищенную локацию — приносит добычу, на точку нападают всё сильнее.
    /// Время — DateTime.UtcNow.Ticks.
    /// </summary>
    [Serializable]
    public class OutpostState
    {
        [Tooltip("id локации (как у вылазок)")]
        public string locationId;
        [Tooltip("id выжившего-гарнизона")]
        public string survivorId;
        public long foundedUtcTicks;
        public long nextIncomeUtcTicks;
        public long nextAttackUtcTicks;
        [Tooltip("Укрепления (0..outpostMaxFort)")]
        public int fort;
        [Tooltip("Сколько нападений пережил: угроза растёт с каждым")]
        public int attacks;
    }

    /// <summary>Старый союзник, с которым уже есть связь (LegacyController). Нет в списке — связи нет.</summary>
    [Serializable]
    public class AllyState
    {
        [Tooltip("id союзника (LegacySettings)")]
        public string id;
        [Tooltip("Когда придёт следующая посылка (UTC)")]
        public long nextSupplyUtcTicks;
    }

    /// <summary>«Наследие выживших» (с версии сохранения 44). Управляющий, гонцы и отряды — в работе выживших (SurvivorState.job).</summary>
    [Serializable]
    public class LegacyState
    {
        public List<AllyState> allies = new List<AllyState>();
        public LastStandState stand = new LastStandState();
        public CivilizationState civ = new CivilizationState();
    }

    /// <summary>«Новая цивилизация» (с версии 48): поселение основано, его имя и курс.</summary>
    [Serializable]
    public class CivilizationState
    {
        [Tooltip("Окно с условиями уже открывалось само")]
        public bool announced;
        [Tooltip("Уже сказали, что всё готово и поселение можно основать")]
        public bool readyTold;
        [Tooltip("Статус поселения: получен один раз и навсегда, даже если аванпост потом пал")]
        public bool founded;
        [Tooltip("Имя, которое дал игрок. Пусто — имя по умолчанию")]
        public string name = string.Empty;
        [Tooltip("Курс поселения (id из CivilizationSettings). Пусто — ещё не выбран")]
        public string course = string.Empty;
        [Tooltip("Когда курс выбран (UTC)")]
        public long courseUtcTicks;
    }

    /// <summary>«Последний рубеж» (с версии 47): большой бой за ферму, который игрок начинает сам.</summary>
    [Serializable]
    public class LastStandState
    {
        [Tooltip("Радио уже предупредило: окно открывалось само")]
        public bool announced;
        public bool won;
        public int tries;
        [Tooltip("Сколько волн отбито в начатом бою: закрыл игру — продолжит с этой")]
        public int wave;
        [Tooltip("Начатый бой: fighting, ущерб, счёт. Отдельно от обычной орды, поэтому сама она его не продолжит")]
        public NightAttackState battle = new NightAttackState();
    }

    /// <summary>Запись журнала лагеря (CampJournal): когда, что, важно ли (красным).</summary>
    [Serializable]
    public class JournalEntry
    {
        public long utcTicks;
        public string text;
        public bool important;
    }

    [Serializable]
    public class GrandpaState
    {
        public const int None = 0;
        public const int Choice = 1;
        public const int Treatment = 2;
        public const int Cured = 3;
        public const int Farewell = 4;
        public const int Lost = 5;

        [Tooltip("0 — ещё не было, 1 — ждёт решения, 2 — лечится, 3 — вылечен, 4 — отпустили, 5 — не спасли")]
        public int stage;
        [Tooltip("Сколько доз уже дали")]
        public int doses;
        [Tooltip("С этого момента можно дать следующую дозу; через doseHours после — пропуск")]
        public long doseDueUtcTicks;
        [Tooltip("Пропущено доз подряд")]
        public int misses;
    }

    /// <summary>Обучение на базе (10А): какие подсказки уже пройдены. id шагов — в сохранениях, не менять.</summary>
    [Serializable]
    public class TutorialState
    {
        [Tooltip("Игрок пропустил обучение (или сохранение старше обучения)")]
        public bool skipped;
        [Tooltip("Пройденные шаги: id из TutorialGuide (база) и RaidTutorial (рейд): first_raid, build_garden, raid_loot… Не переименовывать")]
        public List<string> done = new List<string>();
    }

    /// <summary>Рейдеры (этап 9): угроза, гонец у ворот, назначенный налёт, украденное. Время — DateTime.UtcNow.Ticks.</summary>
    [Serializable]
    public class RaiderState
    {
        [Tooltip("Рейдеры уже заметили лагерь (после задания из RaiderSettings.requiredQuestId)")]
        public bool active;
        [Tooltip("Угроза 0–100 (на момент lastUtcTicks)")]
        public float threat;
        public long lastUtcTicks;
        [Tooltip("Когда банда заметила лагерь (версия 30; 0 — старая игра, мягкого старта нет)")]
        public long activeSinceUtcTicks;
        [Tooltip("Главарь ранен: до этого момента — тишина (ни роста, ни гонцов, ни налётов)")]
        public long pauseUntilUtcTicks;
        [Tooltip("Рейд: убито рейдеров, ещё не учтено базой (угроза −killThreatDrop за каждого)")]
        public int pendingKills;
        [Tooltip("Рейд: главарь ранен, база ещё не учла (момент ранения)")]
        public long leaderWoundedUtcTicks;

        [Tooltip("Когда придёт следующий гонец (0 — не назначен)")]
        public long nextEnvoyUtcTicks;
        [Tooltip("Гонец у ворот ждёт ответа до этого момента (0 — гонца нет)")]
        public long envoyUntilUtcTicks;
        [Tooltip("Чего требует гонец")]
        public List<ItemCount> tribute = new List<ItemCount>();
        [Tooltip("С этим гонцом уже торговались (успешно — дань вдвое меньше)")]
        public bool haggled;
        [Tooltip("Дань платили столько раз подряд (отказ, выстрел, молчание, провал торга, чёрный рынок — сброс). " +
                 "С RaiderSettings.marketMinPaid гонец может прийти торговать (9.6)")]
        public int paidStreak;
        [Tooltip("Этот гонец пришёл с чёрным рынком: дани не требует")]
        public bool market;
        [Tooltip("Лоты чёрного рынка у гонца: id лота (RaiderSettings.marketLots) и сколько осталось")]
        public List<ItemCount> marketLots = new List<ItemCount>();

        [Tooltip("Назначенный налёт (0 — нет); расчёт — шаг 9.2")]
        public long raidUtcTicks;
        [Tooltip("Почему налёт: RaiderController.RaidReason")]
        public int raidReason;

        [Tooltip("Что рейдеры унесли с базы — лежит у них в лагере (рейд, 9.4)")]
        public List<ItemCount> stolen = new List<ItemCount>();
        [Tooltip("Лагерь рейдеров найден (разведка, 9.5)")]
        public bool campFound;

        [Tooltip("Налётов всего / отбито")]
        public int raids;
        public int raidsRepelled;
        [Tooltip("Отчёт о последнем налёте ждёт, пока его закроют")]
        public bool hasReport;
        public RaiderRaidReport report = new RaiderRaidReport();
    }

    /// <summary>Отчёт о налёте рейдеров (9.2).</summary>
    [Serializable]
    public class RaiderRaidReport
    {
        public long utcTicks;
        [Tooltip("RaiderController.RaidReason")]
        public int reason;
        public int strength;
        public int fire;
        public bool breach;
        public int damage;
        public int broken;
        [Tooltip("Сколько секций забора проломили (с версии 45)")]
        public int fenceBroken;
        public int ammoSpent;
        public bool offline;
        public List<ItemCount> stolen = new List<ItemCount>();
        public List<ItemCount> trophies = new List<ItemCount>();
        public List<string> injured = new List<string>();
    }

    /// <summary>
    /// Торговец (8.3): когда приехал и уедет, когда приедет снова, что привёз в этот раз. barters — id обмена и сколько
    /// раз ещё можно обменять; specials — id предмета и 1 (ещё можно взять) / 0 (уже взяли).
    /// </summary>
    /// <summary>Истории выживших (8.4): когда следующая просьба и ссора, текущая ссора (topic пустой — нет).</summary>
    [Serializable]
    public class StoriesState
    {
        public long nextRequestUtcTicks;
        public long nextConflictUtcTicks;
        public string conflictTopic;
        public string conflictA;
        public string conflictB;
        public long conflictUtcTicks;
        [Tooltip("Чем кончилась последняя ссора (ключ текста ui.conflict.result_*) и с кем")]
        public string lastResult;
        public string lastA;
        public string lastB;
        public bool HasConflict => !string.IsNullOrEmpty(conflictTopic);
    }

    [Serializable]
    public class TraderState
    {
        public long arrivedUtcTicks;
        public long leaveUtcTicks;
        [Tooltip("Когда приедет в следующий раз (0 — расписание ещё не начато)")]
        public long nextUtcTicks;
        public List<ItemCount> barters = new List<ItemCount>();
        public List<ItemCount> specials = new List<ItemCount>();
    }

    /// <summary>Событие радиовышки (8.3): пойманный сигнал и ответ на него. id пустой — сигнала нет.</summary>
    [Serializable]
    public class RadioEventState
    {
        public const int Offered = 1;
        /// <summary>Выживший ушёл (бедствие, караван): job = SurvivorState.RadioJobPrefix + id события.</summary>
        public const int SurvivorSent = 2;
        /// <summary>Координаты записаны: герой идёт в рейд на locationId.</summary>
        public const int CacheAccepted = 3;

        public string id;
        public int status;
        public long offeredUtcTicks;
        public long startUtcTicks;
        [Tooltip("Тайник: на какой локации")]
        public string locationId;
        [Tooltip("Тайник: счётчик «рейдов живым на локации» в момент «записать» (GameSession.RaidsSurvivedAt)")]
        public int baseline;

        public bool IsEmpty => string.IsNullOrEmpty(id) || status == 0;
    }

    /// <summary>Чем кончилось последнее событие вышки (показывается в окне эфира).</summary>
    [Serializable]
    public class RadioEventLog
    {
        public string id;
        public string survivorName;
        public bool injured;
        public int rescued;
        public List<ItemCount> loot = new List<ItemCount>();
        public int lost;
        /// <summary>Не дождались ответа / не дошли до тайника.</summary>
        public bool missed;
        public long utcTicks;
    }

    /// <summary>Ночные нападения: когда следующее, сколько было, отчёт о последнем (показывается утром).</summary>
    [Serializable]
    public class NightAttackState
    {
        [Tooltip("Когда придёт орда (тики UTC часов базы); 0 — ещё не назначено")]
        public long nextAttackUtcTicks;
        [Tooltip("С какой стороны пойдёт главный удар: 1 север, 2 восток, 3 юг, 4 запад; 0 — ещё не решено (с версии 45)")]
        public int comingFrom;
        public int attacks;
        public int breaches;
        [Tooltip("Есть непоказанный отчёт")]
        public bool hasReport;
        [Tooltip("Сколько реальных секунд шло радиовещание с прошлого нападения (эфир привлекает орду)")]
        public float broadcastSeconds;
        [Tooltip("До какого момента (тики UTC) учтено вещание")]
        public long noiseUtcTicks;
        [Tooltip("С какого момента (тики UTC) лагерь знают орды: мягкий старт и рост силы по суткам (версия 31)")]
        public long startUtcTicks;
        [Tooltip("Бой с ордой начат и не закончен: игру закрыли посреди боя (версия 42)")]
        public bool fighting;
        [Tooltip("Сила этой орды с разбросом и сколько уже перебито — продолжаем с того же места (версия 42)")]
        public float battleStrength;
        public float battleSlain;
        [Tooltip("Урон от прорвавшихся за этот бой 0..1 (версия 42)")]
        public float battleHarm;
        [Tooltip("Кому не хватило патронов в начале боя — участки: и после перезапуска не стреляют (версия 43)")]
        public List<string> battleSilent = new List<string>();
        [Tooltip("Отчёт, который пишется по ходу боя: убитые, опыт и добыча тоже, чтобы не пропали, если игру закроют (версия 42)")]
        public NightAttackReport draft = new NightAttackReport();
        public NightAttackReport report = new NightAttackReport();
    }

    [Serializable]
    public class NightAttackReport
    {
        public long utcTicks;
        public int strength;
        public int fire;
        public bool breach;
        public int damage;
        public int broken;
        [Tooltip("Сколько секций забора проломили (с версии 45)")]
        public int fenceBroken;
        public int ammoSpent;
        public bool offline;
        [Tooltip("Сколько силы добавило радиовещание")]
        public int radioBonus;
        [Tooltip("Сколько силы сняли ловушки перед оградой (версия 27)")]
        public int traps;
        [Tooltip("Сколько силы сняло минное поле заставы (версия 28)")]
        public int mines;
        [Tooltip("Сколько мин за забором взорвалось (с версии 45)")]
        public int fenceMines;
        [Tooltip("Мягкий старт: приходили разведчики, прорыва не может быть (версия 31)")]
        public bool gentle;
        [Tooltip("Это «Последний рубеж», а не обычная ночь (версия 47)")]
        public bool stand;
        [Tooltip("Отбивались вместе с Вилли (версия 42). false — отчёт старой, посчитанной ночи")]
        public bool live;
        [Tooltip("Сколько зомби уложил Вилли и сколько — охрана, турели и ловушки (версия 42)")]
        public int heroKills;
        public int campKills;
        [Tooltip("Вилли упал, не добив орду (версия 42)")]
        public bool heroFell;
        [Tooltip("Сколько зомби пролезло во двор (версия 42)")]
        public int inside;
        [Tooltip("Опыт за ночь (версия 42)")]
        public int xp;
        [Tooltip("Собрали с убитых на склад (версия 42)")]
        public List<ItemCount> loot = new List<ItemCount>();
        public List<ItemCount> lost = new List<ItemCount>();
        public List<string> injured = new List<string>();
    }

    /// <summary>Задание в сохранении (этап 8): статус и отметки начала для целей «с начала задания».</summary>
    [Serializable]
    public class QuestState
    {
        public const int Active = 0;
        public const int Completed = 1;
        public const int Claimed = 2;
        /// <summary>Не успели (сезон кончился, срок просьбы вышел). Сезонное/просьба может открыться снова.</summary>
        public const int Failed = 3;

        [Tooltip("id задания (QuestData.id)")]
        public string id;
        [Tooltip("0 — идёт, 1 — цели выполнены (ждёт «Забрать награду»), 2 — награда получена")]
        public int status;
        [Tooltip("Номер суток календаря базы, когда задание началось (цели «прожить N суток»)")]
        public int startDay;
        [Tooltip("Значение счётчика игры на старте — по цели (цели «счётчик вырос на N»)")]
        public List<int> baseline = new List<int>();
        [Tooltip("Сезонное: номер сезона с начала игры, в котором открылось")]
        public int seasonIndex;
        [Tooltip("Просьба: id выжившего")]
        public string survivorId;
        [Tooltip("Просьба: когда открылась (UTC)")]
        public long startUtcTicks;
        [Tooltip("Квест на день: выдан новичку, цель меньше (QuestGoal.easyCount)")]
        public bool easy;
    }

    /// <summary>Квесты на день (с версии сохранения 36). Сами задания — в CampState.quests, здесь — какие они и ящики.</summary>
    [Serializable]
    public class DailyState
    {
        [Tooltip("Какой это день: номер календарных суток по часам устройства. 0 — ещё не открывались")]
        public int day;
        [Tooltip("id заданий на этот день: бой, рейд, база")]
        public List<string> quests = new List<string>();
        [Tooltip("Все задания дня выполнены (день полный)")]
        public bool closed;
        public bool boxClaimed;
        [Tooltip("Редкая вещь в ящике дня: «id:штук»")]
        public string rare;
        [Tooltip("Сколько всего было полных дней (подряд не обязательно)")]
        public int fullDays;
        [Tooltip("Сколько больших ящиков ждёт")]
        public int bigBoxes;
        public string bigRare;
    }

    /// <summary>
    /// Состояние лагеря между сценами. Живёт в GameSession, сцена базы (CampController) его показывает и меняет.
    /// </summary>
    [Serializable]
    public class CampState
    {
        [Tooltip("Стартовые постройки (дом, склад) уже расставлены")]
        public bool initialized;
        [Tooltip("Все участки открыты, уровень Дома не важен: игры, начатые до версии сохранения 25")]
        public bool allLotsOpen;
        [Tooltip("Вместимость склада по достроенным постройкам. Пересчитывает база (CampController). 0 — без лимита")]
        public int storageCapacity;
        [Tooltip("Ящики склада: еда, вода, патроны (с версии сохранения 26). Пересчитывает база. 0 — без лимита")]
        public int foodCapacity;
        public int waterCapacity;
        public int ammoCapacity;
        public List<LotState> lots = new List<LotState>();
        [Tooltip("Повреждённые секции забора (с версии сохранения 45). Уровень забора — на участке lot_fence")]
        public List<FenceDamage> fence = new List<FenceDamage>();
        [Tooltip("Мины за забором по сторонам (север, восток, юг, запад): бит — целая мина (с версии 45)")]
        public List<int> mines = new List<int>();
        [Tooltip("id деталей радио, установленных в радиовышку (все вместе открывают Луна-парк). С версии сохранения 5")]
        public List<string> radioParts = new List<string>();

        [Header("Выжившие (с версии сохранения 6)")]
        public List<SurvivorState> survivors = new List<SurvivorState>();
        [Tooltip("Кроватей по достроенным жилым постройкам. Пересчитывает база (CampController)")]
        public int bedCapacity;
        [Tooltip("Спасённые в рейде, ждут у ворот свободную кровать")]
        public int pendingSurvivors;
        [Tooltip("Кто именно ждёт у ворот (с версии сохранения 34). Меньше числа pendingSurvivors — остальные из старой игры: кто они, выяснится при заселении")]
        public List<SurvivorState> pendingPeople = new List<SurvivorState>();
        [Tooltip("id локаций, где босс побеждён (для вылазок)")]
        public List<string> defeatedBosses = new List<string>();
        [Tooltip("id локаций, открытых ещё до версии сохранения 33 (тогда их открывали детали радио, Свалка — сразу)")]
        public List<string> openedLocations = new List<string>();

        [Tooltip("Отпечатки введённых подарочных кодов (PromoBook). С версии сохранения 39")]
        public List<string> usedCodes = new List<string>();

        [Header("Радиовещание (с версии сохранения 7)")]
        public bool broadcastOn;
        [Tooltip("Когда был последний сигнал (оплачен период до следующего): DateTime.UtcNow.Ticks")]
        public long broadcastUtcTicks;
        [Tooltip("Гости у ворот: ждут ответа (arrivedUtcTicks — когда пришли)")]
        public List<SurvivorState> visitors = new List<SurvivorState>();
        [Tooltip("Начало календаря (тики UTC часов базы): день 1 весны. 0 — назначится при входе (с версии 14)")]
        public long calendarStartUtcTicks;
        [Tooltip("Дробные остатки сезонного расхода (×1.25 еды и т.п.): копятся и списываются целыми")]
        public float foodDebt;
        public float waterDebt;
        public float fuelDebt;
        [Tooltip("Ночные нападения (этап 6): расписание, счёт, отчёт")]
        public NightAttackState attack = new NightAttackState();

        [Header("Задания (этап 8, с версии сохранения 15)")]
        public List<QuestState> quests = new List<QuestState>();
        [Tooltip("Квесты на день (с версии сохранения 36)")]
        public DailyState daily = new DailyState();
        [Tooltip("Счётчики игры (рейды, нападения, крафт...) — для заданий. Ключи — GameSession.Stat*")]
        public List<ItemCount> stats = new List<ItemCount>();

        [Header("События радиовышки (этап 8.3, с версии сохранения 16)")]
        public RadioEventState radioEvent = new RadioEventState();
        [Tooltip("Когда поймается следующий сигнал (0 — вышки ещё нет)")]
        public long nextRadioEventUtcTicks;
        public RadioEventLog radioLog = new RadioEventLog();

        [Header("Торговец (этап 8.3, с версии сохранения 17)")]
        public TraderState trader = new TraderState();

        [Header("Истории выживших (этап 8.4, с версии сохранения 18)")]
        public StoriesState stories = new StoriesState();

        [Header("Рейдеры (этап 9, с версии сохранения 20)")]
        public RaiderState raiders = new RaiderState();

        [Header("Обучение на базе (10А, с версии сохранения 22)")]
        public TutorialState tutorial = new TutorialState();

        [Header("Судьба деда (финал личной линии, с версии сохранения 23)")]
        public GrandpaState grandpa = new GrandpaState();

        [Header("Журнал лагеря (версия 30): последние события и когда игрок был в последний раз")]
        public List<JournalEntry> journal = new List<JournalEntry>();
        public long lastSeenUtcTicks;

        [Tooltip("Первому охраннику без оружия уже выдали пистолет со склада (версия 30)")]
        public bool starterWeaponGiven;

        [Header("Раны Вилли (с версии сохранения 35)")]
        [Tooltip("Сколько здоровья не хватает на момент heroWoundsUtcTicks (0 — здоров). Меняет GameSession: конец рейда, лечение, время")]
        public float heroWounds;
        public long heroWoundsUtcTicks;

        [Header("Аванпосты на локациях (штаб заставы, с версии сохранения 29)")]
        public List<OutpostState> outposts = new List<OutpostState>();

        [Header("Наследие выживших (с версии сохранения 44)")]
        public LegacyState legacy = new LegacyState();

        [Header("База в бункере (с версии сохранения 49)")]
        public BunkerState bunker = new BunkerState();

        /// <summary>Сколько выживших спит на кроватях: дед живёт в своём доме, Нора спит в мастерской, кровати им не нужны.</summary>
        public int SurvivorsInBeds
        {
            get
            {
                int count = 0;
                foreach (SurvivorState survivor in survivors)
                {
                    if (survivor != null && !survivor.StaysHome)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        [Header("Заказы на рейд (этап 8.5, с версии сохранения 19)")]
        [Tooltip("Когда придёт следующий заказ (0 — заказы ещё не открылись)")]
        public long nextRaidContractUtcTicks;

        public LotState Get(string lotId)
        {
            return lots.Find(l => l.lotId == lotId);
        }

        public LotState GetOrCreate(string lotId)
        {
            LotState state = Get(lotId);
            if (state == null)
            {
                state = new LotState { lotId = lotId };
                lots.Add(state);
            }
            return state;
        }

        /// <summary>Сколько таких построек есть (включая строящиеся).</summary>
        public int CountBuildings(string buildingId)
        {
            int count = 0;
            foreach (LotState lot in lots)
            {
                if (lot.buildingId == buildingId)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Максимальный достроенный уровень постройки (0 — нет).</summary>
        public int MaxBuiltLevel(string buildingId)
        {
            int best = 0;
            foreach (LotState lot in lots)
            {
                if (lot.buildingId == buildingId && lot.level > best)
                {
                    best = lot.level;
                }
            }
            return best;
        }
    }
}
