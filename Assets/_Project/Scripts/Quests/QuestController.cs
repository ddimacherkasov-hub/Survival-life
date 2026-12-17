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
        /// <summary>Что-то поменялось (старт, прогресс, награда).</summary>
        public event Action Changed;

        public QuestDatabase Database => database;
        private GameSession Session => GameSession.Instance;
        private List<QuestState> States => Session.Camp.quests;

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
                if (state != null && state.status != QuestState.Claimed)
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
        public int ReadyCount => States != null ? States.FindAll(s => s.status == QuestState.Completed).Count : 0;

        public int ClaimedCount => States != null ? States.FindAll(s => s.status == QuestState.Claimed).Count : 0;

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
                if (GetState(quest) == null && CanStart(quest))
                {
                    Begin(quest);
                    changed = true;
                }
            }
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
            foreach (QuestData required in quest.requires)
            {
                if (required != null && !IsClaimed(required))
                {
                    return false;
                }
            }
            return true;
        }

        private void Begin(QuestData quest)
        {
            var state = new QuestState { id = quest.id, status = QuestState.Active, startDay = DayIndex };
            foreach (QuestGoal goal in quest.goals)
            {
                state.baseline.Add(goal.type == QuestGoalType.Stat ? Session.GetStat(goal.stat) : 0);
            }
            States.Add(state);
            Debug.Log("[Quests] Новое задание: " + quest.id);
            Started?.Invoke(quest);
        }

        private int DayIndex => dayCycle != null ? dayCycle.DayIndexAt(dayCycle.NowTicks) : 0;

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
            target = Mathf.Max(1, goal.count);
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
            int handedIn = 0;
            foreach (QuestGoal goal in quest.goals)
            {
                if (goal.type == QuestGoalType.HaveItems && goal.consume && goal.item != null)
                {
                    if (Session.CountInStash(goal.item) < goal.count)
                    {
                        return QuestClaimCheck.MissingItems;
                    }
                    handedIn += goal.count;
                }
            }
            int reward = 0;
            foreach (ItemStack stack in quest.rewards)
            {
                if (stack != null && stack.item != null)
                {
                    reward += stack.count;
                }
            }
            return reward > Session.StashFree + handedIn ? QuestClaimCheck.StashFull : QuestClaimCheck.Ok;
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
            GetState(quest).status = QuestState.Claimed;
            Debug.Log("[Quests] Награда получена: " + quest.id);
            Session.Save();
            Claimed?.Invoke(quest);
            Changed?.Invoke();
            Check(); // следующие по цепочке
            return true;
        }

        // ---------- Тексты ----------

        public string Title(QuestData quest) => Loc.Get(quest.titleKey);

        public string Description(QuestData quest) => Loc.Get(quest.descriptionKey);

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
                    return Loc.Format(goal.consume ? "ui.quests.goal.hand_in" : "ui.quests.goal.have", item, current, target);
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
