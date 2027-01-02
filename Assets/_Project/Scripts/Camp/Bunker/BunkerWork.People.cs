using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Кто где работает. Место записано у самого человека: <c>work:&lt;клетка&gt;</c> в <see cref="SurvivorState.job"/>, отдельно не хранится.
    /// Сколько мест и какой стат важен, знает постройка фермы. У объединённых комнат места и польза общие. Ставит людей игрок.
    /// </summary>
    public partial class BunkerWork
    {
        public const string WorkJob = "work:";

        [Tooltip("Сколько пользы от работника: те же числа, что на ферме")]
        [SerializeField] private SurvivorSettings settings;

        public SurvivorSettings Settings => settings;
        /// <summary>Все, кто живёт в бункере.</summary>
        public List<SurvivorState> Folk => home.Folk;
        public string TitleOf(BunkerCell cell) => grid.TitleOf(cell);

        /// <summary>Комната, где человек работает; null — без места или копает.</summary>
        public BunkerCell WorkCell(SurvivorState who) => who.job != null && who.job.StartsWith(WorkJob) ? grid.Cell(who.job.Substring(WorkJob.Length)) : null;

        private int Places(string kind, int level)
        {
            BuildingLevel data = rules.LevelOf(kind, level);
            return data != null && (data.producedItem != null || Crafts(kind)) ? data.survivorSlots : 0;
        }

        /// <summary>Сколько здесь рабочих мест, вместе с объединёнными комнатами.</summary>
        public int PlacesOf(BunkerCell cell) => cell.Open && !string.IsNullOrEmpty(cell.kind) ? Places(cell.kind, cell.level) * grid.Group(cell).Count : 0;

        public List<SurvivorState> WorkersOf(BunkerCell cell)
        {
            List<BunkerCell> group = grid.Group(cell);
            return Folk.FindAll(w => WorkCell(w) is { } place && group.Contains(place));
        }

        public SurvivorStat WorkStatOf(string kind)
        {
            BuildingData building = rules.Room(kind)?.building;
            return building != null ? building.workStat : SurvivorStat.None;
        }

        /// <summary>На сколько один человек ускорит комнату (0.3 = +30%); в объединённых его труд делится на все.</summary>
        public float BonusOf(BunkerCell cell, SurvivorState who) => settings.WorkerBonus(who, WorkStatOf(cell.kind)) / grid.Group(cell).Count;

        public float WorkBonus(BunkerCell cell) => WorkBonus(cell, DateTime.UtcNow.Ticks);

        /// <summary>Раненый лежит: место за ним, а пользы нет.</summary>
        private float WorkBonus(BunkerCell cell, long ticks)
        {
            float sum = 0f;
            WorkersOf(cell).ForEach(w => sum += w.IsInjuredAt(ticks) ? 0f : BonusOf(cell, w));
            return sum;
        }

        public SurvivorState BestFreeWorker(BunkerCell cell)
        {
            SurvivorStat stat = WorkStatOf(cell.kind);
            SurvivorState best = SurvivorPick.Best(Folk, s => settings.StatWithGear(s, stat), false);
            return best != null && best.IsFree ? best : null;
        }

        /// <summary>Поставить на место. Место одно и занято — меняются. Копателя сначала надо отозвать.</summary>
        public bool Hire(BunkerCell cell, SurvivorState who)
        {
            int places = PlacesOf(cell);
            List<SurvivorState> workers = WorkersOf(cell);
            if (places <= 0 || !Folk.Contains(who) || !who.IsAvailable || Digs(who) || Learns(who) || workers.Contains(who) || workers.Count >= places && places > 1)
            {
                return false;
            }
            Accrue(DateTime.UtcNow.Ticks); // до смены людей — по старой скорости
            if (workers.Count >= places)
            {
                workers[0].job = string.Empty;
                home.Seat(workers[0]);
            }
            who.job = WorkJob + Roomiest(cell).Id;
            home.Seat(who);
            Session.NotifySurvivorsChanged();
            Touch();
            return true;
        }

        public void Dismiss(SurvivorState who)
        {
            if (WorkCell(who) == null)
            {
                return;
            }
            Accrue(DateTime.UtcNow.Ticks);
            who.job = string.Empty;
            home.Seat(who);
            Session.NotifySurvivorsChanged();
            Touch();
        }

        /// <summary>Из объединённых комнат та, где людей меньше: пусть не толпятся.</summary>
        private BunkerCell Roomiest(BunkerCell cell)
        {
            BunkerCell best = null;
            int least = int.MaxValue;
            foreach (BunkerCell one in grid.Group(cell))
            {
                int here = Folk.FindAll(w => WorkCell(w) == one).Count;
                if (here < least)
                {
                    (best, least) = (one, here);
                }
            }
            return best;
        }

        /// <summary>Вернуть копателя на прежнее место, если оно ещё есть и свободно.</summary>
        private void Return(SurvivorState who, string job)
        {
            who.job = job ?? string.Empty;
            if (who.job.Length > 0 && (WorkCell(who) is not { } cell || WorkersOf(cell).Count > PlacesOf(cell)))
            {
                who.job = string.Empty;
            }
            home.Seat(who);
        }

        /// <summary>После загрузки: убрать с работы тех, чьей комнаты или раскопки больше нет.</summary>
        private void CheckJobs()
        {
            foreach (SurvivorState who in Folk)
            {
                bool digs = Digs(who) || Learns(who) || who.IsAway;
                bool works = WorkCell(who) is { } cell && WorkersOf(cell).Count <= PlacesOf(cell);
                who.job = digs || works ? who.job : string.Empty;
            }
        }
    }
}
