using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>Можно ли забрать награду.</summary>
    public enum QuestClaimCheck
    {
        Ok,
        NotCompleted,
        /// <summary>Цель «сдать предметы» — их уже нет на складе.</summary>
        MissingItems,
        /// <summary>Награда не влезет на склад.</summary>
        StashFull,
    }

    /// <summary>
    /// Задания на базе (этап 8.1). Открывает задания, когда получены награды за нужные (requires), раз в полсекунды
    /// проверяет цели, выполненное ждёт «Забрать награду» в окне заданий. Цели «счётчик» и «прожить суток»
    /// считаются с начала задания (отметки — в QuestState). Рейд меняет счётчики (GameSession.AddStat) —
    /// задание засчитается по возвращении на базу.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class QuestController : MonoBehaviour
    {
        [SerializeField] private QuestDatabase database;
        [SerializeField] private DayCycle dayCycle;
        [Tooltip("Как часто проверять цели, с")]
        [SerializeField] private float checkInterval = 0.5f;

        private float nextCheck;

        /// <summary>Задание открылось.</summary>
        public event Action<QuestData> Started;
        /// <summary>Цели задания выполнены (награда ждёт).</summary>
        public event Action<QuestData> Completed;
        /// <summary>Награда получена (окно записи откроется, если у задания есть запись).</summary>
        public event Action<QuestData> Claimed;
        /// <summary>Не успели: сезон кончился или вышел срок просьбы (настроение уже снижено).</summary>
        public event Action<QuestData> Failed;
        /// <summary>Что-то поменялось (старт, прогресс, награда).</summary>
        public event Action Changed;
        /// <summary>Новые квесты на день. true — вчерашняя несобранная награда уже на складе.</summary>
        public event Action<bool> DayStarted;
        /// <summary>Все квесты дня выполнены, ящик ждёт.</summary>
        public event Action BoxReady;

        /// <summary>Квесты на день: вешает себя сам, сцена про них не знает.</summary>
        public DailyQuests Daily { get; private set; }

        public QuestDatabase Database => database;
        private GameSession Session => GameSession.Instance;
        private List<QuestState> States => Session.Camp.quests;

        private void Awake()
        {
            Daily = gameObject.AddComponent<DailyQuests>();
        }

        private void Start()
        {
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
            Check();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                Check();
            }
        }

        // ---------- Состояние ----------

        public QuestState GetState(QuestData quest) =>
            quest != null && States != null ? States.Find(s => s.id == quest.id) : null;

        public bool IsActive(QuestData quest) => GetState(quest) is { status: QuestState.Active };
        public bool IsCompleted(QuestData quest) => GetState(quest) is { status: QuestState.Completed };
        public bool IsClaimed(QuestData quest) => GetState(quest) is { status: QuestState.Claimed };

        /// <summary>Задания в журнале: выполненные (ждут награду) сверху, потом идущие; по виду и порядку.</summary>
        public List<QuestData> Journal()
        {
            var list = new List<QuestData>();
            if (database == null)
            {
                return list;
            }
            foreach (QuestData quest in database.Quests)
            {
                QuestState state = GetState(quest);
                if (state != null && (state.status == QuestState.Active || state.status == QuestState.Completed))
                {
                    list.Add(quest);
                }
            }
            list.Sort((a, b) =>
            {
                int byStatus = GetState(b).status.CompareTo(GetState(a).status);
                if (byStatus != 0)
                {
                    return byStatus;
                }
                int byKind = KindOrder(a.kind).CompareTo(KindOrder(b.kind));
                return byKind != 0 ? byKind : a.order.CompareTo(b.order);
            });
            return list;
        }

        // Личная история — всегда сверху
        private static int KindOrder(QuestKind kind) => kind == QuestKind.Personal ? -1 : (int)kind;

        /// <summary>Записи полученных заданий (дневник деда) — в порядке цепочки.</summary>
        public List<QuestData> Records()
        {
            var list = new List<QuestData>();
            if (database == null)
            {
                return list;
            }
            foreach (QuestData quest in database.Quests)
            {
                if (quest != null && !string.IsNullOrEmpty(quest.recordKey) && IsClaimed(quest))
                {
                    list.Add(quest);
                }
            }
            list.Sort((a, b) => KindOrder(a.kind) != KindOrder(b.kind)
                ? KindOrder(a.kind).CompareTo(KindOrder(b.kind))
                : a.order.CompareTo(b.order));
            return list;
        }

        /// <summary>Сколько наград ждёт.</summary>
        public int ReadyCount => (States != null ? States.FindAll(s => s.status == QuestState.Completed).Count : 0) + Daily.ReadyBoxes;

        /// <summary>Сколько выполнено за игру. Квесты на день не считаются: завтра их уже не будет в сохранении.</summary>
        public int ClaimedCount => States != null
            ? States.FindAll(s => s.status == QuestState.Claimed && ById(s.id) is not { daily: true }).Count : 0;

        // ---------- Проверка ----------

        /// <summary>Открыть доступные задания и проверить цели идущих.</summary>
        public void Check()
        {
            nextCheck = Time.unscaledTime + checkInterval;
            if (database == null || Session == null)
            {
                return;
            }
            Session.Camp.quests ??= new List<QuestState>();
            bool changed = false;
            // Личная история открывается первой (плашки — по порядку)
            var order = new List<QuestData>(database.Quests);
            order.RemoveAll(q => q == null);
            order.Sort((a, b) => KindOrder(a.kind) != KindOrder(b.kind)
                ? KindOrder(a.kind).CompareTo(KindOrder(b.kind))
                : a.order.CompareTo(b.order));
            foreach (QuestData quest in order)
            {
                // Скрытое (исход выбора) — открывается, только когда уже выполнено
                if (CanStart(quest) && (!quest.hiddenUntilDone || AllGoalsMet(quest, null)))
                {
                    Begin(quest);
                    changed = true;
                }
            }
            changed |= CheckDeadlines();
            foreach (QuestData quest in database.Quests)
            {
                QuestState state = GetState(quest);
                if (state == null || state.status != QuestState.Active || !AllGoalsMet(quest, state))
                {
                    continue;
                }
                state.status = QuestState.Completed;
                changed = true;
                Debug.Log("[Quests] Выполнено: " + quest.id);
                Completed?.Invoke(quest);
            }
            if (changed)
            {
                Session.Save();
                Changed?.Invoke();
            }
        }

        private bool CanStart(QuestData quest)
        {
            if (quest.IsTemplate)
            {
                return false; // просьбы выдаёт SurvivorStories, заказы — RaidContracts
            }
            QuestState state = GetState(quest);
            if (quest.seasonal)
            {
                // В свой сезон; раз за сезон (прошлогоднее — сыграно или провалено — открывается снова)
                if (dayCycle == null || dayCycle.CurrentSeason != quest.season)
                {
                    return false;
                }
                if (state != null && (state.seasonIndex == SeasonIndex ||
                                      state.status == QuestState.Active || state.status == QuestState.Completed))
                {
                    return false;
                }
                // Срок сезонного дольше сезона (не меньше expireHours) — прошлые ещё идут; больше двух сразу — шум
                if (ActiveSeasonal >= MaxActiveSeasonal)
                {
                    return false;
                }
            }
            else if (state != null)
            {
                return false;
            }
            return RequirementsMet(quest);
        }

        private bool RequirementsMet(QuestData quest)
        {
            if (quest.afterFinale && Session.Camp.grandpa.stage < GrandpaState.Cured)
            {
                return false;
            }
            if (!string.IsNullOrEmpty(quest.needStat) && Session.GetStat(quest.needStat) != quest.needValue)
            {
                return false;
            }
            if (!string.IsNullOrEmpty(quest.needLocationId) && !Session.IsLocationUnlocked(Session.Locations?.GetById(quest.needLocationId)))
            {
                return false;
            }
            foreach (QuestData required in quest.requires)
            {
                if (required != null && !IsClaimed(required))
                {
                    return false;
                }
            }
            return true;
        }

        private void Begin(QuestData quest, SurvivorState survivor = null)
        {
            States.RemoveAll(s => s.id == quest.id); // сезонное/просьба — заново
            var state = new QuestState
            {
                id = quest.id,
                status = QuestState.Active,
                startDay = DayIndex,
                seasonIndex = SeasonIndex,
                survivorId = survivor?.id,
                startUtcTicks = DateTime.UtcNow.Ticks,
            };
            foreach (QuestGoal goal in quest.goals)
            {
                state.baseline.Add(goal.type == QuestGoalType.Stat && !quest.hiddenUntilDone && !goal.ever ? Session.GetStat(goal.stat) : 0);
            }
            States.Add(state);
            Debug.Log("[Quests] Новое задание: " + quest.id);
            if (!quest.hiddenUntilDone && !quest.daily) // о трёх сразу скажет DayStarted
            {
                Started?.Invoke(quest); // скрытое сразу выполняется — плашка «Выполнено» и так будет
            }
        }

        private int DayIndex => dayCycle != null ? dayCycle.DayIndexAt(dayCycle.NowTicks) : 0;

        /// <summary>Номер сезона с начала игры (0 — первая весна).</summary>
        private int SeasonIndex => dayCycle != null ? DayIndex / Mathf.Max(1, dayCycle.DaysInSeason) : 0;

        // ---------- Сезонные задания и просьбы выживших (8.4) ----------

        /// <summary>Провалы: сезон кончился, срок просьбы вышел, просивший ушёл из лагеря.</summary>
        private bool CheckDeadlines()
        {
            bool changed = false;
            long now = DateTime.UtcNow.Ticks;
            foreach (QuestData quest in database.Quests)
            {
                QuestState state = quest != null ? GetState(quest) : null;
                if (state == null || (state.status != QuestState.Active && state.status != QuestState.Completed))
                {
                    continue;
                }
                if (quest.survivorRequest)
                {
                    SurvivorState survivor = FindSurvivor(state.survivorId);
                    if (survivor == null)
                    {
                        state.status = QuestState.Failed; // ушёл — просьба пропала, без последствий
                        changed = true;
                    }
                    else if (state.status == QuestState.Active && now >= RequestDeadline(quest, state))
                    {
                        Fail(quest, state, survivor);
                        changed = true;
                    }
                }
                else if (quest.raidContract)
                {
                    if (state.status == QuestState.Active && Session.Locations != null &&
                        Session.IsLocationFinished(Session.Locations.GetById(quest.contractLocationId)))
                    {
                        state.status = QuestState.Failed; // ферма закрылась насовсем — заказ пропал, без последствий
                        changed = true;
                    }
                    else if (state.status == QuestState.Active && now >= RequestDeadline(quest, state))
                    {
                        Fail(quest, state, null); // просрочен (без последствий, если failMood = 0)
                        changed = true;
                    }
                }
                else if (quest.seasonal && state.status == QuestState.Active && now >= SeasonalDeadline(quest, state))
                {
                    // Срок вышел, пока игрока не было (проверка в игре идёт каждые несколько секунд) — без штрафа:
                    // задание, которое игрок не мог успеть, не должно бить по настроению (плейтест 18.12)
                    bool offline = now - SeasonalDeadline(quest, state) > OfflineFailTicks;
                    Fail(quest, state, null, !offline);
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// Текст провала: «— настроение упало» только если оно правда упало (у заказов failMood 0, в пустом лагере некому).
        /// </summary>
        public string FailedText(QuestData quest) =>
            Loc.Format(FailCostsMood(quest) ? "ui.quests.toast_failed" : "ui.quests.toast_failed_plain", quest != null ? Title(quest) : string.Empty);

        /// <summary>Провал чего-то стоил: штраф настроения есть и есть кого штрафовать (не только дед).</summary>
        public bool FailCostsMood(QuestData quest) =>
            quest != null && quest.failMood > 0f && !quietFails.Contains(quest.id) &&
            Session.Camp.survivors.Exists(s => s != null && !s.IsGrandpa);

        /// <summary>Проваленные без штрафа (срок вышел, пока игрока не было) — для текста провала.</summary>
        private readonly HashSet<string> quietFails = new HashSet<string>();

        /// <summary>Срок сезонного прошёл больше 10 мин назад — значит, игрока не было (в игре проверка каждые секунды).</summary>
        private static readonly long OfflineFailTicks = TimeSpan.TicksPerMinute * 10;

        private void Fail(QuestData quest, QuestState state, SurvivorState survivor, bool penalize = true)
        {
            state.status = QuestState.Failed;
            if (penalize)
            {
                quietFails.Remove(quest.id);
            }
            else
            {
                quietFails.Add(quest.id);
            }
            if (quest.failMood > 0f && penalize)
            {
                if (survivor != null)
                {
                    survivor.AddMood(-quest.failMood);
                }
                else
                {
                    foreach (SurvivorState each in Session.Camp.survivors)
                    {
                        each.AddMood(-quest.failMood);
                    }
                }
            }
            Debug.Log("[Quests] Не успели: " + quest.id);
            Failed?.Invoke(quest);
        }

        private static long RequestDeadline(QuestData quest, QuestState state) =>
            state.startUtcTicks + (long)(quest.expireHours * TimeSpan.TicksPerHour);

        /// <summary>
        /// Срок сезонного: конец его сезона, но не меньше expireHours реальных часов от выдачи. Сезон на базе — около
        /// 2,8 реального часа, задание, выданное под конец сезона, иначе проваливалось почти сразу (плейтест 18.12).
        /// </summary>
        private long SeasonalDeadline(QuestData quest, QuestState state)
        {
            long minimum = RequestDeadline(quest, state);
            if (dayCycle == null)
            {
                return minimum;
            }
            return Math.Max(minimum, dayCycle.NextSeasonChangeReal(state.startUtcTicks));
        }

        private SurvivorState FindSurvivor(string survivorId) =>
            string.IsNullOrEmpty(survivorId) ? null : Session.Camp.survivors.Find(s => s.id == survivorId);

        /// <summary>Чья просьба (или null).</summary>
        public SurvivorState RequestSurvivor(QuestData quest) =>
            quest != null && quest.survivorRequest ? FindSurvivor(GetState(quest)?.survivorId) : null;

        /// <summary>Шаблон свободен: просьба / заказ не идёт сейчас.</summary>
        public bool IsRequestFree(QuestData quest) =>
            quest != null && quest.IsTemplate &&
            !(GetState(quest) is { status: QuestState.Active } || GetState(quest) is { status: QuestState.Completed });

        /// <summary>У выжившего уже есть просьба.</summary>
        public bool HasRequest(SurvivorState survivor)
        {
            foreach (QuestData quest in database.Quests)
            {
                if (quest != null && quest.survivorRequest && !IsRequestFree(quest) && GetState(quest).survivorId == survivor.id)
                {
                    return true;
                }
            }
            return false;
        }

        private const int MaxActiveSeasonal = 2;

        /// <summary>Сколько сезонных идёт (выполненные, но не полученные — тоже).</summary>
        private int ActiveSeasonal
        {
            get
            {
                int count = 0;
                foreach (QuestData quest in database.Quests)
                {
                    if (quest != null && quest.seasonal && GetState(quest) is { status: QuestState.Active or QuestState.Completed })
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Сколько просьб идёт.</summary>
        public int ActiveRequests
        {
            get
            {
                int count = 0;
                foreach (QuestData quest in database.Quests)
                {
                    if (quest != null && quest.survivorRequest && !IsRequestFree(quest))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Сколько заказов на рейд идёт (выполненные, но не полученные — тоже).</summary>
        public int ActiveContracts
        {
            get
            {
                int count = 0;
                foreach (QuestData quest in database.Quests)
                {
                    if (quest != null && quest.raidContract && !IsRequestFree(quest))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Заказ можно выдать: свободен, открыт по цепочке, локация доступна, босс (если нужно) уже побеждён.</summary>
        public bool IsContractAvailable(QuestData quest)
        {
            if (quest == null || !quest.raidContract || !IsRequestFree(quest) || !RequirementsMet(quest))
            {
                return false;
            }
            if (string.IsNullOrEmpty(quest.contractLocationId))
            {
                return true;
            }
            LocationData location = Session.Locations != null ? Session.Locations.GetById(quest.contractLocationId) : null;
            // Главарь рейдеров зализывает раны — в карьере его нет, «ранить» некого
            if (quest.contractLocationId == GameSession.RaiderCampId && Session.IsRaiderLeaderRecovering &&
                quest.goals.Exists(g => g.stat == "boss_kills:" + GameSession.RaiderCampId))
            {
                return false;
            }
            return location != null && !location.oneTime && Session.CanStartRaid(location) &&
                   (!quest.requiresBossDefeated || Session.IsBossDefeated(quest.contractLocationId));
        }

        /// <summary>Идущие заказы на этой локации (для подсказки в сборах).</summary>
        public List<QuestData> ContractsAt(string locationId)
        {
            var list = new List<QuestData>();
            foreach (QuestData quest in database.Quests)
            {
                if (quest != null && quest.raidContract && IsActive(quest) && quest.contractLocationId == locationId)
                {
                    list.Add(quest);
                }
            }
            return list;
        }

        /// <summary>Выдать заказ на рейд (вызывает RaidContracts).</summary>
        public bool StartContract(QuestData template)
        {
            if (!IsContractAvailable(template))
            {
                return false;
            }
            Begin(template);
            Session.Save();
            Changed?.Invoke();
            Check();
            return true;
        }

        /// <summary>Выдать квест на день (вызывает DailyQuests; сохраняет он же). easy — новичку, цель меньше.</summary>
        public void StartDaily(QuestData template, bool easy)
        {
            Begin(template);
            GetState(template).easy = easy;
        }

        /// <summary>Убрать все квесты прошлого дня.</summary>
        public void RemoveDaily() => States.RemoveAll(s => ById(s.id) is { daily: true });

        public void NotifyDay(bool delivered)
        {
            DayStarted?.Invoke(delivered);
            Changed?.Invoke();
        }

        public void NotifyBox()
        {
            BoxReady?.Invoke();
            Changed?.Invoke();
        }

        public void NotifyChanged() => Changed?.Invoke();

        /// <summary>Выдать просьбу выжившему (вызывает SurvivorStories).</summary>
        public bool StartRequest(QuestData template, SurvivorState survivor)
        {
            if (!IsRequestFree(template) || !template.survivorRequest || survivor == null || !RequirementsMet(template))
            {
                return false;
            }
            Begin(template, survivor);
            Session.Save();
            Changed?.Invoke();
            Check(); // вдруг уже есть на складе
            return true;
        }

        /// <summary>Сколько секунд осталось: до конца сезона (сезонное) или срока просьбы. -1 — без срока.</summary>
        public float SecondsLeft(QuestData quest)
        {
            QuestState state = GetState(quest);
            if (state == null || state.status != QuestState.Active || quest.daily) // срок дня — один на всех, в строке ящика
            {
                return -1f;
            }
            if (quest.IsTemplate)
            {
                return Mathf.Max(0f, (float)((RequestDeadline(quest, state) - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond));
            }
            if (quest.seasonal)
            {
                return Mathf.Max(0f, (float)((SeasonalDeadline(quest, state) - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond));
            }
            return -1f;
        }

        private QuestData ById(string id)
        {
            foreach (QuestData quest in database.Quests)
            {
                if (quest != null && quest.id == id)
                {
                    return quest;
                }
            }
            return null;
        }

        /// <summary>Отладка и тесты: сдвинуть сроки просьб и заказов на часы.</summary>
        public void DebugSkipRequestHours(float hours)
        {
            foreach (QuestState state in States)
            {
                QuestData quest = ById(state.id);
                if (quest != null && quest.IsTemplate)
                {
                    state.startUtcTicks -= (long)(hours * TimeSpan.TicksPerHour);
                }
            }
            Check();
        }

        private bool AllGoalsMet(QuestData quest, QuestState state)
        {
            for (int i = 0; i < quest.goals.Count; i++)
            {
                Progress(quest.goals[i], state, i, out int current, out int target);
                if (current < target)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Прогресс цели: сколько есть и сколько нужно.</summary>
        public void Progress(QuestGoal goal, QuestState state, int index, out int current, out int target)
        {
            target = DailyQuestSettings.Target(goal, state is { easy: true });
            current = 0;
            CampState camp = Session.Camp;
            switch (goal.type)
            {
                case QuestGoalType.Build:
                    if (goal.building != null)
                    {
                        foreach (LotState lot in camp.lots)
                        {
                            if (lot.buildingId == goal.building.id && lot.level >= goal.level)
                            {
                                current++;
                            }
                        }
                    }
                    break;
                case QuestGoalType.HaveItems:
                    current = goal.item != null ? Session.CountInStash(goal.item) : 0;
                    break;
                case QuestGoalType.Stat:
                    int baseline = state != null && index < state.baseline.Count ? state.baseline[index] : 0;
                    current = Session.GetStat(goal.stat) - baseline;
                    break;
                case QuestGoalType.Survivors:
                    current = Session.SurvivorCount;
                    break;
                case QuestGoalType.RadioParts:
                    current = camp.radioParts != null ? camp.radioParts.Count : 0;
                    break;
                case QuestGoalType.BossDefeated:
                    target = 1;
                    current = Session.IsBossDefeated(goal.locationId) ? 1 : 0;
                    break;
                case QuestGoalType.SurviveDays:
                    current = state != null ? DayIndex - state.startDay : 0;
                    break;
                case QuestGoalType.Allies:
                    current = camp.legacy.allies.Count;
                    break;
                case QuestGoalType.Outposts:
                    current = camp.outposts.Count;
                    break;
                case QuestGoalType.OutpostAt:
                    target = 1;
                    current = camp.outposts.Exists(o => o != null && o.locationId == goal.locationId) ? 1 : 0;
                    break;
                case QuestGoalType.Manager:
                    target = 1;
                    current = camp.survivors.Exists(s => s != null && s.IsManager) ? 1 : 0;
                    break;
                case QuestGoalType.Civilization:
                    current = camp.legacy.civ.founded ? target : CivilizationGoals.CountDone();
                    break;
            }
            current = Mathf.Clamp(current, 0, target);
        }

        // ---------- Награда ----------

        public QuestClaimCheck CanClaim(QuestData quest)
        {
            QuestState state = GetState(quest);
            if (state == null || state.status != QuestState.Completed)
            {
                return QuestClaimCheck.NotCompleted;
            }
            foreach (QuestGoal goal in quest.goals)
            {
                if (goal.type == QuestGoalType.HaveItems && goal.consume && goal.item != null &&
                    Session.CountInStash(goal.item) < goal.count)
                {
                    return QuestClaimCheck.MissingItems;
                }
            }
            return NoPlaceFor(quest).Count == 0 ? QuestClaimCheck.Ok : QuestClaimCheck.StashFull;
        }

        /// <summary>В какие ящики не влезет награда (сданное по заданию место освобождает).</summary>
        public List<StashBox> NoPlaceFor(QuestData quest)
        {
            var handedIn = new List<ItemStack>();
            foreach (QuestGoal goal in quest.goals)
            {
                if (goal.type == QuestGoalType.HaveItems && goal.consume && goal.item != null)
                {
                    handedIn.Add(new ItemStack(goal.item, goal.count));
                }
            }
            return Session.NoPlaceFor(quest.rewards, handedIn);
        }

        /// <summary>Забрать награду: сдать предметы (если надо), положить награду на склад, открыть следующие задания.</summary>
        public bool Claim(QuestData quest)
        {
            if (CanClaim(quest) != QuestClaimCheck.Ok)
            {
                return false;
            }
            foreach (QuestGoal goal in quest.goals)
            {
                if (goal.type == QuestGoalType.HaveItems && goal.consume && goal.item != null)
                {
                    Session.RemoveFromStash(goal.item, goal.count);
                }
            }
            foreach (ItemStack stack in quest.rewards)
            {
                if (stack != null && stack.item != null && stack.count > 0)
                {
                    Session.AddToStash(stack.item, stack.count);
                }
            }
            SurvivorState requester = RequestSurvivor(quest);
            if (requester != null)
            {
                requester.AddMood(quest.rewardMood);
                if (quest.rewardStatAmount > 0)
                {
                    requester.AddToStat(quest.rewardStat, quest.rewardStatAmount);
                }
            }
            else if (quest.rewardMood > 0f)
            {
                foreach (SurvivorState each in Session.Camp.survivors)
                {
                    each.AddMood(quest.rewardMood);
                }
            }
            GetState(quest).status = QuestState.Claimed;
            Debug.Log("[Quests] Награда получена: " + quest.id);
            Session.Save();
            Claimed?.Invoke(quest);
            Changed?.Invoke();
            Check(); // следующие по цепочке
            return true;
        }

        // ---------- Тексты ----------

        public string Title(QuestData quest) =>
            quest.survivorRequest ? Loc.Format(quest.titleKey, RequesterName(quest)) : Loc.Get(quest.titleKey);

        public string Description(QuestData quest) =>
            quest.survivorRequest ? Loc.Format(quest.descriptionKey, RequesterName(quest)) : Loc.Get(quest.descriptionKey);

        private string RequesterName(QuestData quest) => RequestSurvivor(quest)?.DisplayName ?? "?";

        /// <summary>«Осталось 5:12:00» / «До конца сезона 1:40:00» или пусто.</summary>
        public string DeadlineText(QuestData quest)
        {
            float seconds = SecondsLeft(quest);
            if (seconds < 0f)
            {
                return string.Empty;
            }
            // «До конца сезона» — только пока срок и есть конец сезона; продлённое — просто «Осталось»
            bool seasonEnd = quest.seasonal && dayCycle != null &&
                             Mathf.Abs(seconds - dayCycle.SecondsToNextSeason) < 60f;
            return Loc.Format(seasonEnd ? "ui.quests.season_left" : "ui.quests.request_left", FormatTime(seconds));
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int h = total / 3600;
            int m = total / 60 % 60;
            int s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        /// <summary>Строка цели: «Построить: Огород — 0/1».</summary>
        public string GoalText(QuestData quest, int index)
        {
            QuestGoal goal = quest.goals[index];
            Progress(goal, GetState(quest), index, out int current, out int target);
            if (!string.IsNullOrEmpty(goal.textKey))
            {
                return Loc.Format(goal.textKey, current, target);
            }
            switch (goal.type)
            {
                case QuestGoalType.Build:
                    string building = goal.building != null ? Loc.Get(goal.building.nameKey) : "?";
                    return goal.level > 1
                        ? Loc.Format("ui.quests.goal.build_level", building, goal.level, current, target)
                        : Loc.Format("ui.quests.goal.build", building, current, target);
                case QuestGoalType.HaveItems:
                    string item = goal.item != null ? Loc.Get(goal.item.nameKey) : "?";
                    string have = Loc.Format(goal.consume ? "ui.quests.goal.hand_in" : "ui.quests.goal.have", item, current, target);
                    return goal.item != null && current < target ? have + UI.UiFormat.InPack(goal.item, Session) : have;
                case QuestGoalType.Stat:
                    return Loc.Format("quest.stat." + goal.stat, current, target);
                case QuestGoalType.Survivors:
                    return Loc.Format("ui.quests.goal.survivors", current, target);
                case QuestGoalType.RadioParts:
                    return Loc.Format("ui.quests.goal.radio_parts", current, target);
                case QuestGoalType.BossDefeated:
                    LocationData location = Session.Locations != null ? Session.Locations.GetById(goal.locationId) : null;
                    string boss = location != null && !string.IsNullOrEmpty(location.bossNameKey)
                        ? Loc.Get(location.bossNameKey)
                        : goal.locationId;
                    string place = location != null ? Loc.Get(location.nameKey) : goal.locationId;
                    return Loc.Format("ui.quests.goal.boss", boss, place);
                case QuestGoalType.SurviveDays:
                    return Loc.Format("ui.quests.goal.days", current, target);
                case QuestGoalType.Allies:
                    return Loc.Format("ui.quests.goal.allies", current, target);
                case QuestGoalType.Outposts:
                    return Loc.Format("ui.quests.goal.outposts", current, target);
                case QuestGoalType.OutpostAt:
                    LocationData held = Session.Locations != null ? Session.Locations.GetById(goal.locationId) : null;
                    return Loc.Format("ui.quests.goal.outpost_at", held != null ? Loc.Get(held.nameKey) : goal.locationId);
                case QuestGoalType.Manager:
                    return Loc.Format("ui.quests.goal.manager", current, target);
                case QuestGoalType.Civilization:
                    return Loc.Format("ui.quests.goal.civilization", current, target);
            }
            return string.Empty;
        }

        /// <summary>Цель выполнена.</summary>
        public bool GoalDone(QuestData quest, int index)
        {
            QuestState state = GetState(quest);
            if (state != null && state.status != QuestState.Active)
            {
                return true;
            }
            Progress(quest.goals[index], state, index, out int current, out int target);
            return current >= target;
        }

        /// <summary>«Награда: Дерево 10, Вода 5».</summary>
        public string RewardText(QuestData quest)
        {
            var parts = new List<string>();
            foreach (ItemStack stack in quest.rewards)
            {
                if (stack != null && stack.item != null && stack.count > 0)
                {
                    parts.Add(Loc.Get(stack.item.nameKey) + " " + stack.count);
                }
            }
            if (quest.rewardMood > 0f)
            {
                parts.Add(Loc.Format(quest.survivorRequest ? "ui.quests.reward_mood_one" : "ui.quests.reward_mood_all",
                    Mathf.RoundToInt(quest.rewardMood)));
            }
            if (quest.survivorRequest && quest.rewardStatAmount > 0 && quest.rewardStat != SurvivorStat.None)
            {
                parts.Add(Loc.Format("ui.quests.reward_stat", Loc.Get("ui.survivor_stat." + quest.rewardStat.ToString().ToLowerInvariant()),
                    quest.rewardStatAmount));
            }
            if (!string.IsNullOrEmpty(quest.rewardKey))
            {
                parts.Add(Loc.Get(quest.rewardKey));
            }
            return parts.Count > 0 ? Loc.Format("ui.quests.reward", string.Join(", ", parts)) : string.Empty;
        }

        // ---------- Отладка ----------

        /// <summary>Отладка: засчитать задание (награду — кнопкой).</summary>
        public void DebugComplete(QuestData quest)
        {
            QuestState state = GetState(quest);
            if (state == null || state.status != QuestState.Active)
            {
                return;
            }
            state.status = QuestState.Completed;
            Completed?.Invoke(quest);
            Session.Save();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestDatabase questDatabase, DayCycle cycle)
        {
            database = questDatabase;
            dayCycle = cycle;
        }
#endif
    }
}
