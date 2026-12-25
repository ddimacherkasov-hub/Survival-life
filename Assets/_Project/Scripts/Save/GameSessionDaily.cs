using SurvivalLife.Combat;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// «Рейд без урона» для квестов на день: героя ни разу не ранили за весь рейд (вместе с походом по другим локациям), он
    /// вернулся живым и убил не меньше <see cref="DailyQuestSettings.cleanRaidKills"/>. Прийти в рейд раненым можно.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Рейды без единого урона.</summary>
        public const string StatCleanRaids = "raids_clean";

        private bool raidWatched;
        private bool raidHurt;
        private int raidKillsBefore;

        /// <summary>В этом рейде героя уже ранили.</summary>
        public bool HurtThisRaid => raidHurt;

        /// <summary>Сколько убито за этот рейд.</summary>
        public int KillsThisRaid => raidWatched ? GetStat(RaidStats.Kills) - raidKillsBefore : 0;

        /// <summary>Рейд начался с базы.</summary>
        private void StartRaidWatch()
        {
            raidWatched = true;
            raidHurt = false;
            raidKillsBefore = GetStat(RaidStats.Kills);
        }

        /// <summary>Следить за уроном героя. Зовёт каждая сцена рейда: на новой локации герой — новый объект.</summary>
        public void WatchHero(GameObject hero)
        {
            if (hero.TryGetComponent(out Health body))
            {
                body.Damaged += _ => raidHurt = true;
            }
        }

        private void CountCleanRaid(bool survived)
        {
            DailyQuestSettings settings = DailyQuestSettings.Load();
            if (survived && raidWatched && !raidHurt && settings != null && KillsThisRaid >= settings.cleanRaidKills)
            {
                AddStat(StatCleanRaids, 1, false);
            }
            raidWatched = false;
        }
    }
}
