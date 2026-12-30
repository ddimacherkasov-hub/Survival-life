using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Raid;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Рекорды прохождения: лучшее за один рейд, за одну ночь, серия рейдов без смерти, самая быстрая победа над боссом.
    /// Это такие же счётчики игры, как убийства (<see cref="GetStat"/>), поэтому формат сохранения не менялся: в старых играх
    /// рекордов ещё нет, они появятся со следующего рейда. Обычные счётчики (kills:walker и другие) здесь только читаются.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Больше всего убито за один рейд.</summary>
        public const string BestRaidKills = "best:raid_kills";
        /// <summary>Больше всего Вилли уложил сам за одну ночную орду.</summary>
        public const string BestNightKills = "best:night_kills";
        /// <summary>Самая быстрая победа над боссом, в секундах: <c>best:boss_seconds:junkyard</c>.</summary>
        public const string BestBossSecondsPrefix = "best:boss_seconds:";
        private const string BestRaidRow = "best:raid_row";
        private const string RaidRow = "raid_row";

        /// <summary>Рейдов подряд без смерти, считая последний. Ни разу не погиб — все рейды, и сыгранные до появления рекордов.</summary>
        public int RaidsInRow => GetStat(StatRaids) == GetStat(StatRaidsSurvived) ? GetStat(StatRaidsSurvived) : GetStat(RaidRow);

        /// <summary>Самая длинная серия рейдов без смерти.</summary>
        public int BestRaidsInRow => System.Math.Max(GetStat(BestRaidRow), RaidsInRow);

        /// <summary>Записать, если это больше прежнего.</summary>
        public void RaiseRecord(string key, int value) => SetStat(key, System.Math.Max(value, GetStat(key)));

        /// <summary>Босс побеждён за столько секунд: записать, если быстрее прежнего.</summary>
        public void RecordBossTime(string locationId, float seconds)
        {
            int time = System.Math.Max(1, (int)System.Math.Ceiling(seconds));
            int best = GetStat(BestBossSecondsPrefix + locationId);
            if (best == 0 || time < best)
            {
                SetStat(BestBossSecondsPrefix + locationId, time);
            }
        }

        /// <summary>Рейд кончился. Зовётся до того, как он попал в счётчики рейдов.</summary>
        private void KeepRaidRecords(bool survived)
        {
            RaiseRecord(BestRaidKills, KillsThisRaid);
            int row = survived ? RaidsInRow + 1 : 0;
            RaiseRecord(BestRaidRow, BestRaidsInRow); // серия до этого рейда: дальше она может оборваться
            RaiseRecord(BestRaidRow, row);
            SetStat(RaidRow, row);
        }

        /// <summary>Ключ: сколько энергоячеек осталось в стволе, плюс один. Нет записи — ствол ещё не стрелял, магазин полный. Не менять.</summary>
        private const string RoundsPrefix = "gun_rounds:";

        public int RoundsIn(WeaponData gun, int full)
        {
            int kept = GetStat(RoundsPrefix + gun.family);
            return kept > 0 ? kept - 1 : full;
        }

        public void KeepRounds(WeaponData gun, int rounds) => SetStat(RoundsPrefix + gun.family, System.Math.Max(0, rounds) + 1);

        private void SetStat(string key, int value) => AddStat(key, value - GetStat(key), false);

        /// <summary>Самый высокий уровень опасности, на котором побеждён босс, и где это было; 0 — ни одного босса.</summary>
        public int HighestDangerWon(out LocationData where)
        {
            where = null;
            int highest = 0;
            if (locationDatabase == null)
            {
                return 0;
            }
            foreach (LocationData location in locationDatabase.Locations)
            {
                if (location == null || !location.HasBoss || !IsLocationPassed(location))
                {
                    continue;
                }
                int level = 1;
                for (int i = 2; i <= DangerSettings.Max; i++)
                {
                    level = BossWinsAt(location.id, i) > 0 ? i : level;
                }
                if (level >= highest) // при равных — локация подальше
                {
                    highest = level;
                    where = location;
                }
            }
            return highest;
        }

        /// <summary>Самая быстрая победа над боссом в секундах и где; 0 — ещё не засекали.</summary>
        public int FastestBoss(out LocationData where)
        {
            where = null;
            int best = 0;
            if (locationDatabase == null)
            {
                return 0;
            }
            foreach (LocationData location in locationDatabase.Locations)
            {
                int time = location != null ? GetStat(BestBossSecondsPrefix + location.id) : 0;
                if (time > 0 && (best == 0 || time < best))
                {
                    best = time;
                    where = location;
                }
            }
            return best;
        }
    }
}
