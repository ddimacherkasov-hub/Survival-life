using System;
using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Журнал лагеря (плейтест 17.12): последние события — орда, налёт, гонец, ушёл выживший, вылазки, аванпосты,
    /// торговец, гости, ссоры, дед, проваленные задания. Хранится в сохранении (последние MaxEntries), закрытое окно
    /// отчёта больше не стирает событие. Что случилось, пока игра была закрыта (досчитано при входе в первые секунды) —
    /// для окна «Пока тебя не было».
    /// </summary>
    [DefaultExecutionOrder(-10)] // подписаться раньше, чем системы досчитают офлайн
    public class CampJournal : MonoBehaviour
    {
        public const int MaxEntries = 20;
        [Tooltip("Столько секунд после входа события считаются «пока тебя не было» (досчёт офлайна)")]
        [SerializeField] private float catchUpSeconds = 3f;

        private NightAttackController attacks;
        private RaiderController raiders;
        private SurvivorController survivors;
        private ExpeditionController expeditions;
        private OutpostController outposts;
        private TraderController trader;
        private RadioBroadcast radio;
        private SurvivorStories stories;
        private GrandpaController grandpa;
        private QuestController quests;

        private readonly List<JournalEntry> away = new List<JournalEntry>();
        private float startTime;
        private float nextSeen;

        /// <summary>Новая запись.</summary>
        public event Action<JournalEntry> Added;

        private GameSession Session => GameSession.Instance;

        /// <summary>Последние события, старые — первыми.</summary>
        public IReadOnlyList<JournalEntry> Entries => Session.Camp.journal;
        /// <summary>Что случилось, пока игра была закрыта.</summary>
        public IReadOnlyList<JournalEntry> Away => away;
        /// <summary>Сколько секунд игра была закрыта (0 — новая игра или неизвестно).</summary>
        public float AwaySeconds { get; private set; }
        /// <summary>Досчёт офлайна закончился — сводку можно показывать.</summary>
        public bool CatchUpDone => Time.unscaledTime - startTime >= catchUpSeconds;

        private void Awake()
        {
            attacks = GetComponent<NightAttackController>();
            raiders = GetComponent<RaiderController>();
            survivors = GetComponent<SurvivorController>();
            expeditions = GetComponent<ExpeditionController>();
            outposts = GetComponent<OutpostController>();
            trader = GetComponent<TraderController>();
            radio = GetComponent<RadioBroadcast>();
            stories = GetComponent<SurvivorStories>();
            grandpa = GetComponent<GrandpaController>();
            quests = GetComponent<QuestController>();
            long seen = Session.Camp.lastSeenUtcTicks;
            AwaySeconds = seen > 0 ? Mathf.Max(0f, (float)TimeSpan.FromTicks(DateTime.UtcNow.Ticks - seen).TotalSeconds) : 0f;
            startTime = Time.unscaledTime;
        }

        private void OnEnable()
        {
            if (attacks != null) attacks.Resolved += OnAttack;
            if (raiders != null) { raiders.RaidResolved += OnRaid; raiders.EnvoyArrived += OnEnvoy; }
            if (survivors != null) { survivors.SurvivorLeft += OnLeft; survivors.PendingTurnedAway += OnTurnedAway; }
            if (expeditions != null) expeditions.Returned += OnReturned;
            if (outposts != null) outposts.Reported += OnOutpost;
            if (trader != null) trader.Arrived += OnTrader;
            if (radio != null) radio.VisitorArrived += OnVisitor;
            if (stories != null) stories.ConflictStarted += OnConflict;
            if (grandpa != null) grandpa.DoseMissed += OnDose;
            if (quests != null) quests.Failed += OnQuestFailed;
        }

        private void OnDisable()
        {
            if (attacks != null) attacks.Resolved -= OnAttack;
            if (raiders != null) { raiders.RaidResolved -= OnRaid; raiders.EnvoyArrived -= OnEnvoy; }
            if (survivors != null) { survivors.SurvivorLeft -= OnLeft; survivors.PendingTurnedAway -= OnTurnedAway; }
            if (expeditions != null) expeditions.Returned -= OnReturned;
            if (outposts != null) outposts.Reported -= OnOutpost;
            if (trader != null) trader.Arrived -= OnTrader;
            if (radio != null) radio.VisitorArrived -= OnVisitor;
            if (stories != null) stories.ConflictStarted -= OnConflict;
            if (grandpa != null) grandpa.DoseMissed -= OnDose;
            if (quests != null) quests.Failed -= OnQuestFailed;
        }

        private void Update()
        {
            // «Когда игрок был в последний раз» — сохраняется вместе с ближайшим сохранением
            if (Time.unscaledTime >= nextSeen)
            {
                nextSeen = Time.unscaledTime + 5f;
                Session.Camp.lastSeenUtcTicks = DateTime.UtcNow.Ticks;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                MarkSeen();
            }
        }

        private void OnApplicationQuit() => MarkSeen();

        private void MarkSeen()
        {
            if (GameSession.Instance != null)
            {
                Session.Camp.lastSeenUtcTicks = DateTime.UtcNow.Ticks;
                Session.Save();
            }
        }

        // ---------- События ----------

        private void OnAttack(NightAttackReport report) => Add(attacks.ReportTitle(report) + " · " +
            Loc.Format("ui.attack.report_battle", report.strength, report.fire), !NightAttackController.IsHardHold(report) && report.breach);

        private void OnRaid(RaiderRaidReport report) => Add(raiders.ReportTitle(report) + " · " +
            Loc.Format("ui.raiders.report_battle", report.strength, report.fire), report.breach);

        private void OnEnvoy() => Add(Loc.Format(raiders.IsMarket ? "ui.raiders.toast_market" : "ui.raiders.toast_envoy",
            UI.UiFormat.Time(raiders.SecondsToAnswer)), true);

        private void OnLeft(string name) => Add(Loc.Format("ui.survivors.left", name), true);

        private void OnTurnedAway(int count) => Add(Loc.Format("ui.journal.turned_away", count), true);

        private void OnReturned(ExpeditionReport report) => Add(expeditions.ReportText(report), report.Injured);

        private void OnOutpost(string text, bool important) => Add(text, important);

        private void OnTrader() => Add(Loc.Get("ui.journal.trader"), false);

        private void OnVisitor(string name) => Add(Loc.Format("ui.journal.visitor", name), false);

        private void OnConflict() => Add(Loc.Get("ui.journal.conflict"), true);

        private void OnDose(int misses) =>
            Add(Loc.Format("ui.grandpa.toast_missed", misses, grandpa != null ? grandpa.MaxMisses : 2), true);

        private void OnQuestFailed(QuestData quest) =>
            // Важное (красным) — только если провал чего-то стоил; заказы без штрафа — обычной строкой (плейтест 18.12)
            Add(quests != null ? quests.FailedText(quest) : quest.id, quests != null ? quests.FailCostsMood(quest) : quest.failMood > 0f);

        /// <summary>Записать событие (и в сводку «пока тебя не было», если идёт досчёт офлайна).</summary>
        public void Add(string text, bool important)
        {
            if (string.IsNullOrEmpty(text) || Session == null)
            {
                return;
            }
            var entry = new JournalEntry { utcTicks = DateTime.UtcNow.Ticks, text = text, important = important };
            List<JournalEntry> journal = Session.Camp.journal;
            journal.Add(entry);
            while (journal.Count > MaxEntries)
            {
                journal.RemoveAt(0);
            }
            if (!CatchUpDone)
            {
                away.Add(entry);
            }
            Added?.Invoke(entry);
        }

        /// <summary>Сводку показали — больше не нужна.</summary>
        public void ClearAway() => away.Clear();
    }
}
