using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Истории выживших (этап 8.4, на объекте Camp). Раз в несколько часов реального времени (и пока игра закрыта)
    /// кто-то из лагеря просит о чём-то — выдаёт задание-просьбу (<see cref="QuestController.StartRequest"/>): успел —
    /// ему лучше настроение и стат, нет — хуже. Иногда двое ссорятся: игрок принимает сторону (победителю плюс,
    /// второму минус), мирит за припасы (обоим плюс) или не успевает рассудить (обоим минус).
    /// </summary>
    [DefaultExecutionOrder(31)] // после QuestController
    public class SurvivorStories : MonoBehaviour
    {
        /// <summary>Как рассудил ссору.</summary>
        public enum Verdict
        {
            SideA,
            SideB,
            Reconcile,
        }

        [SerializeField] private QuestController quests;
        [SerializeField] private SurvivorStorySettings settings;

        private float nextCheck;

        /// <summary>Началась ссора.</summary>
        public event Action ConflictStarted;
        /// <summary>Ссора кончилась (рассудил или не успел).</summary>
        public event Action ConflictEnded;
        public event Action Changed;

        public SurvivorStorySettings Settings => settings;
        private GameSession Session => GameSession.Instance;
        private StoriesState State => Session.Camp.stories;
        private List<SurvivorState> Survivors => Session.Camp.survivors;

        public bool HasConflict => State.HasConflict && A != null && B != null;
        public SurvivorState A => Find(State.conflictA);
        public SurvivorState B => Find(State.conflictB);

        private void Awake()
        {
            if (quests == null)
            {
                quests = GetComponent<QuestController>();
            }
        }

        private void Start()
        {
            Process();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        public void Process()
        {
            if (settings == null || quests == null || Session == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = ProcessRequests(now);
            changed |= ProcessConflict(now);
            if (changed)
            {
                Session.Save();
                Changed?.Invoke();
            }
        }

        // ---------- Просьбы ----------

        private bool ProcessRequests(long now)
        {
            if (Survivors.Count == 0)
            {
                return false;
            }
            if (State.nextRequestUtcTicks == 0)
            {
                State.nextRequestUtcTicks = now + Hours(settings.firstRequestHours);
                return true;
            }
            if (now < State.nextRequestUtcTicks)
            {
                return false;
            }
            TryStartRequest();
            State.nextRequestUtcTicks = now + Hours(UnityEngine.Random.Range(settings.requestMinHours, settings.requestMaxHours));
            return true;
        }

        /// <summary>Выдать случайную просьбу случайному выжившему без просьбы. false — некому или нечего.</summary>
        public bool TryStartRequest(string templateId = null)
        {
            if (quests.ActiveRequests >= settings.maxActiveRequests && templateId == null)
            {
                return false;
            }
            var people = Survivors.FindAll(s => !quests.HasRequest(s));
            var templates = new List<QuestData>();
            foreach (QuestData quest in quests.Database.Quests)
            {
                if (quest != null && quests.IsRequestFree(quest) && (templateId == null || quest.id == templateId))
                {
                    templates.Add(quest);
                }
            }
            if (people.Count == 0 || templates.Count == 0)
            {
                return false;
            }
            SurvivorState survivor = people[UnityEngine.Random.Range(0, people.Count)];
            QuestData template = templates[UnityEngine.Random.Range(0, templates.Count)];
            return quests.StartRequest(template, survivor);
        }

        // ---------- Ссоры ----------

        private bool ProcessConflict(long now)
        {
            if (State.HasConflict)
            {
                if (A == null || B == null)
                {
                    ClearConflict(); // кто-то ушёл — ссора кончилась сама
                    return true;
                }
                if (now >= State.conflictUtcTicks + Hours(settings.conflictAnswerHours))
                {
                    A.AddMood(-settings.ignoreMood);
                    B.AddMood(-settings.ignoreMood);
                    EndConflict("ignored", A.DisplayName, B.DisplayName);
                    return true;
                }
                return false;
            }
            if (Survivors.Count < 2)
            {
                return false;
            }
            if (State.nextConflictUtcTicks == 0)
            {
                State.nextConflictUtcTicks = now + Hours(settings.firstConflictHours);
                return true;
            }
            if (now < State.nextConflictUtcTicks)
            {
                return false;
            }
            StartConflict(null);
            return true;
        }

        /// <summary>Начать ссору (topic null — случайный повод). Отладка и тесты тоже.</summary>
        public bool StartConflict(string topic)
        {
            if (State.HasConflict || Survivors.Count < 2 || settings.conflictTopics.Count == 0)
            {
                return false;
            }
            int a = UnityEngine.Random.Range(0, Survivors.Count);
            int b = (a + UnityEngine.Random.Range(1, Survivors.Count)) % Survivors.Count;
            State.conflictTopic = topic ?? settings.conflictTopics[UnityEngine.Random.Range(0, settings.conflictTopics.Count)];
            State.conflictA = Survivors[a].id;
            State.conflictB = Survivors[b].id;
            State.conflictUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log($"[Stories] Ссора ({State.conflictTopic}): {Survivors[a].name} и {Survivors[b].name}");
            ConflictStarted?.Invoke();
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        public bool CanReconcile => HasConflict && Session.HasInStash(settings.reconcileCost);

        /// <summary>Рассудить ссору.</summary>
        public bool Resolve(Verdict verdict)
        {
            if (!HasConflict)
            {
                return false;
            }
            SurvivorState a = A, b = B;
            switch (verdict)
            {
                case Verdict.SideA:
                case Verdict.SideB:
                    SurvivorState winner = verdict == Verdict.SideA ? a : b;
                    SurvivorState loser = verdict == Verdict.SideA ? b : a;
                    winner.AddMood(settings.winnerMood);
                    loser.AddMood(-settings.loserMood);
                    EndConflict("side", winner.DisplayName, loser.DisplayName);
                    break;
                case Verdict.Reconcile:
                    if (!Session.TryPayFromStash(settings.reconcileCost))
                    {
                        return false;
                    }
                    a.AddMood(settings.reconcileMood);
                    b.AddMood(settings.reconcileMood);
                    EndConflict("reconciled", a.DisplayName, b.DisplayName);
                    break;
            }
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        private void EndConflict(string result, string first, string second)
        {
            State.lastResult = result;
            State.lastA = first;
            State.lastB = second;
            ClearConflict();
            State.nextConflictUtcTicks = DateTime.UtcNow.Ticks +
                                         Hours(UnityEngine.Random.Range(settings.conflictMinHours, settings.conflictMaxHours));
            ConflictEnded?.Invoke();
        }

        private void ClearConflict()
        {
            State.conflictTopic = null;
            State.conflictA = null;
            State.conflictB = null;
            State.conflictUtcTicks = 0;
        }

        // ---------- Тексты ----------

        public float SecondsToAnswer => HasConflict
            ? Mathf.Max(0f, (float)((State.conflictUtcTicks + Hours(settings.conflictAnswerHours) - DateTime.UtcNow.Ticks)
                                    / (double)TimeSpan.TicksPerSecond))
            : 0f;

        public string ConflictText => HasConflict ? Loc.Format("ui.conflict.topic." + State.conflictTopic, A.DisplayName, B.DisplayName) : string.Empty;

        public string ReconcileCostText
        {
            get
            {
                var parts = new List<string>();
                foreach (ItemStack stack in settings.reconcileCost)
                {
                    if (stack != null && stack.item != null)
                    {
                        parts.Add(stack.count + " " + Loc.Get(stack.item.nameKey));
                    }
                }
                return string.Join(", ", parts);
            }
        }

        /// <summary>Итог прошлой ссоры одной строкой или пусто.</summary>
        public string LastResultText => string.IsNullOrEmpty(State.lastResult)
            ? string.Empty
            : Loc.Format("ui.conflict.result_" + State.lastResult, State.lastA, State.lastB);

        private SurvivorState Find(string id) => string.IsNullOrEmpty(id) ? null : Survivors.Find(s => s.id == id);

        private static long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour);

        /// <summary>Отладка и тесты: сдвинуть расписание и сроки на часы вперёд.</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = Hours(hours);
            if (State.nextRequestUtcTicks > 0) State.nextRequestUtcTicks -= shift;
            if (State.nextConflictUtcTicks > 0) State.nextConflictUtcTicks -= shift;
            if (State.HasConflict) State.conflictUtcTicks -= shift;
            quests.DebugSkipRequestHours(hours);
            Process();
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestController questController, SurvivorStorySettings storySettings)
        {
            quests = questController;
            settings = storySettings;
        }
#endif
    }
}
