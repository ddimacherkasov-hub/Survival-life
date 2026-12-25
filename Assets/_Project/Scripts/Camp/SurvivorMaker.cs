using System;
using System.Collections.Generic;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Придумывает нового выжившего: имя, статы, изредка — боец со своим именем и видом. Работает и на базе (гости у ворот),
    /// и в рейде (связанный выживший): имя не повторяет никого из живущих в лагере, гостей и ждущих у ворот.
    /// </summary>
    public static class SurvivorMaker
    {
        /// <summary>Новый человек, ещё нигде не записан: кто его создал, тот и решает, куда он идёт.</summary>
        public static SurvivorState Create(SurvivorSettings settings, CampState camp)
        {
            long now = DateTime.UtcNow.Ticks;
            string fighter = PickFighter(settings, camp);
            bool fights = fighter != null;
            return new SurvivorState
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 12),
                name = fighter ?? PickName(settings, camp),
                strength = fights ? RollFighter(settings, true) : RollStat(settings),
                aim = fights ? RollFighter(settings, true) : RollStat(settings),
                wits = fights ? RollFighter(settings, false) : RollStat(settings),
                endurance = fights ? RollFighter(settings, false) : RollStat(settings),
                mood = settings != null ? settings.startMood : 70f,
                lastMealUtcTicks = now, // первая еда — через интервал после прихода
                job = string.Empty,
                arrivedUtcTicks = now,
            };
        }

        /// <summary>Человек с таким именем уже живёт в лагере, пришёл гостем или ждёт у ворот.</summary>
        private static bool Taken(CampState camp, string name)
        {
            bool Same(SurvivorState s) => s != null && SurvivorNames.Key(s.name) == name;
            return camp.survivors.Exists(Same) || camp.visitors.Exists(Same) || camp.pendingPeople.Exists(Same);
        }

        private static int RollStat(SurvivorSettings settings) =>
            settings != null ? Roll(settings.statMin, settings.statMax) : Roll(1, 5);

        /// <summary>Имя свободного бойца, если в этот раз пришёл он; иначе null.</summary>
        private static string PickFighter(SurvivorSettings settings, CampState camp)
        {
            if (settings == null || settings.fighters.Count == 0 || UnityEngine.Random.value >= settings.fighterChance)
            {
                return null;
            }
            List<string> free = settings.fighters.FindAll(n => !Taken(camp, n));
            return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : null;
        }

        private static int RollFighter(SurvivorSettings settings, bool combat) => combat
            ? Roll(settings.fighterCombatMin, settings.fighterCombatMax)
            : Roll(settings.fighterWorkMin, settings.fighterWorkMax);

        private static int Roll(int min, int max) => UnityEngine.Random.Range(min, Math.Max(min, max) + 1);

        /// <summary>Случайное имя, по возможности не повторяющееся в лагере.</summary>
        private static string PickName(SurvivorSettings settings, CampState camp)
        {
            if (settings == null || settings.names.Count == 0)
            {
                return "#" + (camp.survivors.Count + camp.pendingPeople.Count + 1);
            }
            List<string> free = settings.names.FindAll(n => !Taken(camp, n));
            List<string> pool = free.Count > 0 ? free : settings.names;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }
    }
}
