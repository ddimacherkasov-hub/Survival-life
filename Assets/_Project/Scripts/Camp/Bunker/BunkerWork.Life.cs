using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Жизнь в бункере: кто на какой кровати спит, сколько людей ещё можно принять, как спится и кого послать по сигналу рубки связи.
    /// Кровати — места «спит» в командном пункте и жилых отсеках, одна на человека, деду и Норе тоже. Не хватило — матрас на полу.
    /// Едой, настроением, вещанием и сигналами занимаются те же <see cref="SurvivorController"/>, <see cref="RadioBroadcast"/> и
    /// <see cref="RadioEventController"/>, что на ферме: они спрашивают отсюда.
    /// </summary>
    public partial class BunkerWork
    {
        /// <summary>Показывают «всю базу»: прохождение ждёт, ничего не меняется.</summary>
        public bool ForShow => !keeps;

        private List<SurvivorState> Residents => keeps ? Session.Camp.survivors : Folk;
        /// <summary>Сколько человек живёт в бункере, вместе с ушедшими по сигналу.</summary>
        public int Heads => Residents.Count;

        // ---------- Кровати ----------

        private static bool IsBedroom(string kind) => kind == "living" || kind == "command";

        /// <summary>Сколько кроватей стоит в одной комнате.</summary>
        private int BedsIn(string kind, int level)
        {
            int beds = 0;
            foreach (BunkerSpot spot in grid.Kit.Find(kind, level).spots)
            {
                beds += spot.Pose == BunkerPose.Sleep ? 1 : 0;
            }
            return beds;
        }

        /// <summary>Комнаты с кроватями: сначала командный пункт, потом большие спальни — там настроение лучше.</summary>
        private List<BunkerCell> Bedrooms()
        {
            var rooms = new List<BunkerCell>();
            foreach (BunkerCell cell in grid.Cells)
            {
                if (cell.Open && IsBedroom(cell.kind))
                {
                    rooms.Add(cell);
                }
            }
            int Worth(BunkerCell c) => c.kind == "command" ? 9 : grid.Group(c).Count;
            rooms.Sort((a, b) => Worth(a) != Worth(b) ? Worth(b).CompareTo(Worth(a)) : a.floor != b.floor ? a.floor.CompareTo(b.floor) : a.place.CompareTo(b.place));
            return rooms;
        }

        public int SleepPlaces
        {
            get
            {
                int beds = 0;
                Bedrooms().ForEach(c => beds += BedsIn(c.kind, c.level));
                return beds;
            }
        }

        /// <summary>Сколько людей ещё можно принять: новому нужна своя кровать.</summary>
        public int FreeBeds => Mathf.Max(0, Mathf.Min(SleepPlaces, rules.mostPeople) - Heads);

        /// <summary>Сколько человек спит на полу.</summary>
        public int OnMats => Mathf.Max(0, Heads - SleepPlaces);

        /// <summary>Чья это кровать: комната и номер кровати в ней. null — матрас, number — который по счёту.</summary>
        public BunkerCell BedOf(SurvivorState who, out int number)
        {
            number = Turn(who);
            foreach (BunkerCell cell in Bedrooms())
            {
                int beds = BedsIn(cell.kind, cell.level);
                if (number < beds)
                {
                    return cell;
                }
                number -= beds;
            }
            return null;
        }

        /// <summary>Очередь на кровать: дед и Нора первыми, остальные — кто раньше пришёл.</summary>
        private int Turn(SurvivorState who)
        {
            List<SurvivorState> all = Residents;
            int own = all.IndexOf(who), before = 0;
            for (int i = 0; i < all.Count; i++)
            {
                before += i != own && (all[i].StaysHome != who.StaysHome ? all[i].StaysHome : i < own) ? 1 : 0;
            }
            return before;
        }

        /// <summary>Прибавка к настроению за сутки сна, считается с едой: большая спальня — лучше, матрас — хуже.</summary>
        public float SleepMood(SurvivorState who) =>
            BedOf(who, out _) is { } cell ? cell.kind == "living" ? BedroomMood(grid.Group(cell).Count) : 0f : -rules.matMood;

        public float BedroomMood(int together) => rules.bedroomMood[Mathf.Clamp(together, 1, rules.bedroomMood.Length) - 1];

        // ---------- Рубка связи ----------

        public int RadioLevel => First("radio")?.level ?? 0;

        /// <summary>Можно послать по сигналу: копателя сначала отзывают, ученик доучивается.</summary>
        public bool CanSend(SurvivorState who) => SurvivorPick.CanLeave(who) && !Digs(who) && !Learns(who);

        /// <summary>Куда ушёл по сигналу и когда вернётся.</summary>
        public string TripText(SurvivorState who) => Localization.Loc.Format("ui.survivors.away", home.Radio.TripName, UI.UiFormat.Time(home.Radio.SecondsToReturn));

        /// <summary>Ушёл с рабочего места: до этого мига еда и вода копились с ним.</summary>
        public void ClearJob(SurvivorState who)
        {
            Accrue(DateTime.UtcNow.Ticks);
            who.job = string.Empty;
        }

        /// <summary>Уходит из бункера насовсем: бросает все дела, вещи остаются на складе.</summary>
        public void Forget(SurvivorState who)
        {
            foreach (BunkerJob job in jobs.FindAll(j => j.crew.Contains(who.id)))
            {
                Recall(job);
            }
            state.lessons.RemoveAll(l => l.who == who.id);
            ClearJob(who);
            CampController.GearToStash(who);
        }

        /// <summary>
        /// Только для пробы: пока она была закрыта, еда, настроение и эфир шли по обычным часам, а не в тридцать раз быстрее.
        /// Иначе за ночь все бы оголодали.
        /// </summary>
        public void Calm()
        {
            CampState camp = Session.Camp;
            if (hurry <= 1f || !camp.bunker.settled)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            long Slow(long since) => since > 0 && since < now ? now - (long)((now - since) / hurry) : since;
            foreach (SurvivorState who in camp.survivors)
            {
                who.lastMealUtcTicks = Slow(who.lastMealUtcTicks);
                who.lowMoodSinceUtcTicks = Slow(who.lowMoodSinceUtcTicks);
            }
            camp.visitors.ForEach(v => v.arrivedUtcTicks = Slow(v.arrivedUtcTicks));
            camp.broadcastUtcTicks = Slow(camp.broadcastUtcTicks);
            camp.radioEvent.offeredUtcTicks = Slow(camp.radioEvent.offeredUtcTicks);
        }
    }
}
