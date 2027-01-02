using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Лазарет бункера: раненые поправляются сами, а на кровати — быстрее, во столько же раз, во сколько на ферме
    /// (<see cref="BuildingLevel.injuryTimeFactor"/>). Кроватей столько, сколько их стоит в комнате. Ложатся сами: сначала те,
    /// кому лежать меньше, тогда кровать скорее освободится. Вилли лечится как на ферме.
    /// </summary>
    public partial class BunkerWork
    {
        private const long Blink = TimeSpan.TicksPerMillisecond;

        private readonly List<string> lying = new List<string>(), sick = new List<string>();

        /// <summary>Поправился и вернулся к делам.</summary>
        public event Action<SurvivorState> Healed;

        /// <summary>Первая готовая комната этого вида; null — нет.</summary>
        public BunkerCell First(string kind)
        {
            foreach (BunkerCell cell in grid.Cells)
            {
                if (cell.Open && cell.kind == kind)
                {
                    return cell;
                }
            }
            return null;
        }

        private BuildingLevel Ward => First("infirmary") is { } cell ? rules.LevelOf(cell.kind, cell.level) : null;

        /// <summary>Какую долю обычного времени лежат на кровати лазарета; 1 — лазарета нет.</summary>
        public float HealFactor => Ward is { injuryTimeFactor: > 0f } ward ? Mathf.Min(1f, ward.injuryTimeFactor) : 1f;

        /// <summary>Сколько кроватей в комнате этого уровня вместе с соседней.</summary>
        public int BedsOf(BunkerCell cell, int level)
        {
            int beds = 0;
            foreach (BunkerSpot spot in grid.Kit.Find(cell.kind, level).spots)
            {
                beds += spot.Pose == BunkerPose.Sleep ? 1 : 0;
            }
            return beds * grid.Group(cell).Count;
        }

        private int Beds => First("infirmary") is { } cell ? BedsOf(cell, cell.level) : 0;

        /// <summary>Раненые, сначала те, кому осталось меньше.</summary>
        public List<SurvivorState> Wounded => WoundedAt(DateTime.UtcNow.Ticks);

        private List<SurvivorState> WoundedAt(long ticks)
        {
            List<SurvivorState> list = Folk.FindAll(w => w.IsInjuredAt(ticks));
            list.Sort((a, b) => a.injuredUntilUtcTicks != b.injuredUntilUtcTicks ? a.injuredUntilUtcTicks.CompareTo(b.injuredUntilUtcTicks) : string.CompareOrdinal(a.id, b.id));
            return list;
        }

        public bool InBed(SurvivorState who) => lying.Contains(who.id);

        /// <summary>Сколько ещё лежать по часам игры.</summary>
        public float CareLeft(SurvivorState who) =>
            Mathf.Max(0f, (float)((who.injuredUntilUtcTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)) * (InBed(who) ? HealFactor : 1f);

        /// <summary>Во сколько раз быстрее настоящих часов заживает: номер в очереди решает, есть ли кровать.</summary>
        private double Mending(int place) => hurry / (place < Beds ? HealFactor : 1f);

        /// <summary>Когда поправится следующий; в этот миг он возвращается к работе, а его кровать занимает другой.</summary>
        private long NextHealed()
        {
            long best = long.MaxValue, from = state.healUtcTicks;
            List<SurvivorState> wounded = from > 0 ? WoundedAt(from) : new List<SurvivorState>();
            for (int i = 0; i < wounded.Count; i++)
            {
                best = Math.Min(best, from + (long)((wounded[i].injuredUntilUtcTicks - from) / Mending(i)));
            }
            return best;
        }

        /// <summary>Досчитать, сколько зажило к этому моменту: настоящие часы идут сами, здесь только прибавка сверх них.</summary>
        private void Mend(long until)
        {
            long from = state.healUtcTicks;
            if (from > 0 && from <= until)
            {
                List<SurvivorState> wounded = WoundedAt(from);
                for (int i = 0; i < wounded.Count; i++)
                {
                    long end = wounded[i].injuredUntilUtcTicks - (long)((until - from) * (Mending(i) - 1.0));
                    wounded[i].injuredUntilUtcTicks = end <= until + Blink ? until : end;
                }
            }
            state.healUtcTicks = until;
            if (keeps)
            {
                Session.FixWoundClock(until);
                Session.RecoverHero(until, HealFactor / hurry);
            }
        }

        /// <summary>Кто на какой кровати: люди идут туда и обратно сами.</summary>
        private void Lay(bool tell)
        {
            List<SurvivorState> wounded = WoundedAt(state.healUtcTicks);
            int beds = Beds;
            List<string> now = wounded.ConvertAll(w => w.id), before = new List<string>(sick), laid = new List<string>(lying);
            lying.Clear();
            lying.AddRange(now.GetRange(0, Mathf.Min(beds, now.Count)));
            sick.Clear();
            sick.AddRange(now);
            bool changed = false;
            foreach (SurvivorState who in Folk)
            {
                bool was = before.Contains(who.id), ill = now.Contains(who.id);
                if (was == ill && laid.Contains(who.id) == lying.Contains(who.id))
                {
                    continue;
                }
                changed = true;
                home.Seat(who);
                if (tell && was && !ill)
                {
                    Healed?.Invoke(who);
                }
            }
            if (changed && tell)
            {
                Session.NotifySurvivorsChanged();
                Touch();
            }
        }

        public HealCheck CanHealHero => CampController.CheckHero(Ward);

        /// <summary>Вылечить Вилли сразу и полностью, цена та же, что на ферме.</summary>
        public bool HealHero()
        {
            if (!CampController.HealHero(Ward))
            {
                return false;
            }
            Touch();
            return true;
        }

        /// <summary>Только для пробы: ранить двоих и Вилли, чтобы было кого лечить.</summary>
        public void Wound(float hours)
        {
            long now = DateTime.UtcNow.Ticks;
            Accrue(now);
            List<SurvivorState> healthy = Folk.FindAll(w => !w.IsInjuredNow && !w.StaysHome && !Digs(w) && !Learns(w));
            for (int i = 0; i < 2 && healthy.Count > 0; i++)
            {
                SurvivorState who = healthy[UnityEngine.Random.Range(0, healthy.Count)];
                healthy.Remove(who);
                who.injuredUntilUtcTicks = now + (long)(hours * (i + 1) * TimeSpan.TicksPerHour);
            }
            Session.SetProbeWounds(Session.HeroMaxHealth * 0.5f);
            Lay(true);
        }
    }
}
