using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Урок в тире: кто, где и до какого времени.</summary>
    [Serializable]
    public class BunkerLesson
    {
        [Tooltip("id человека")]
        public string who;
        [Tooltip("Клетка тира")]
        public string place;
        [Tooltip("Где работал до урока: туда и вернётся")]
        public string before = "";
        public long startUtcTicks;
        public float seconds = 1f;

        public long FinishTicks => startUtcTicks + (long)(seconds * (double)TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// Тир бункера: урок идёт <see cref="BunkerRules.lessonMinutes"/>, потом меткость +1. Цена, предел и отдых — как на ферме
    /// (<see cref="RangeRules"/>). В каждой комнате одна линия, в двойном тире учатся двое. Кого учить, решает игрок.
    /// </summary>
    public partial class BunkerWork
    {
        public const string LearnJob = "learn:";

        /// <summary>Урок кончился: меткость уже выросла.</summary>
        public event Action<SurvivorState> Learned;

        public bool Teaches(string kind) => rules.LevelOf(kind, 1) is { trainMaxAim: > 0 };
        public bool Learns(SurvivorState who) => LessonOf(who) != null;
        public BunkerLesson LessonOf(SurvivorState who) => state.lessons.Find(l => l.who == who.id);
        public BunkerLesson LessonIn(BunkerCell cell) => state.lessons.Find(l => l.place == cell.Id);
        public float LessonLeft(BunkerLesson lesson) => Mathf.Clamp(Seconds(lesson.FinishTicks - DateTime.UtcNow.Ticks), 0f, lesson.seconds) * hurry;
        public float LessonShare(BunkerLesson lesson) => 1f - LessonLeft(lesson) / Mathf.Max(0.01f, lesson.seconds * hurry);
        private static float Seconds(long ticks) => (float)(ticks / (double)TimeSpan.TicksPerSecond);

        public List<BunkerLesson> LessonsOf(BunkerCell cell)
        {
            List<BunkerCell> group = grid.Group(cell);
            return state.lessons.FindAll(l => group.Exists(c => c.Id == l.place));
        }

        /// <summary>Свободная линия; null — все заняты.</summary>
        public BunkerCell FreeLane(BunkerCell cell) => grid.Group(cell).Find(c => LessonIn(c) == null);

        public TrainCheck CanTrain(BunkerCell cell, SurvivorState who) =>
            Digs(who) || Learns(who) ? TrainCheck.Busy : who.IsGrandpa ? TrainCheck.MaxAim : RangeRules.Check(rules.LevelOf(cell.kind, cell.level), who, hurry);

        public float TrainCooldown(BunkerCell cell, SurvivorState who) => RangeRules.CooldownSeconds(rules.LevelOf(cell.kind, cell.level), who, hurry);

        /// <summary>Кому урок нужнее: охране, потом тому, кто стреляет хуже всех.</summary>
        public SurvivorState BestLearner(BunkerCell cell) =>
            RangeRules.Candidates(rules.LevelOf(cell.kind, cell.level), Folk).Find(w => w.IsFree && CanTrain(cell, w) == TrainCheck.Ok);

        public bool Train(BunkerCell cell, SurvivorState who)
        {
            BunkerCell lane = FreeLane(cell);
            if (lane == null || !Folk.Contains(who) || CanTrain(cell, who) != TrainCheck.Ok || !Session.TryPayForCamp(rules.LevelOf(cell.kind, cell.level).trainCost))
            {
                return false;
            }
            long now = DateTime.UtcNow.Ticks;
            Accrue(now); // ушёл со своего места: до этого — по старой скорости
            state.lessons.Add(new BunkerLesson { who = who.id, place = lane.Id, before = WorkCell(who) != null ? who.job : string.Empty, startUtcTicks = now, seconds = Real(rules.lessonMinutes) });
            who.job = LearnJob + lane.Id;
            home.Seat(who);
            Session.NotifySurvivorsChanged();
            Touch();
            return true;
        }

        private void Learn(BunkerLesson lesson)
        {
            state.lessons.Remove(lesson);
            SurvivorState who = Folk.Find(w => w.id == lesson.who);
            if (who == null)
            {
                return;
            }
            who.AddToStat(SurvivorStat.Aim, 1);
            who.lastTrainUtcTicks = lesson.FinishTicks;
            Return(who, lesson.before);
            Session.NotifySurvivorsChanged();
            Changed?.Invoke();
            Learned?.Invoke(who);
        }
    }
}
