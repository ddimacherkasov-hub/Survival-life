using SurvivalLife.Enemies;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Счётчики рейда для заданий базы (GameSession.AddStat). Пишутся сразу при убийстве — даже если герой потом погиб.
    /// Ключи (не менять — на них держатся задания):
    /// <list type="bullet">
    /// <item><c>kills</c> — все убийства (зомби и боссы);</item>
    /// <item><c>kills:&lt;id зомби&gt;</c> — по типу: <c>kills:walker</c>, <c>kills:runner</c>, <c>kills:boss_screamer</c>…;</item>
    /// <item><c>kills_at:&lt;id локации&gt;</c> — убийства на локации: <c>kills_at:hospital</c>;</item>
    /// <item><c>boss_kills</c> — все убийства боссов (повторные тоже);</item>
    /// <item><c>boss_kills:&lt;id локации&gt;</c> — босс этой локации: <c>boss_kills:hospital</c>;</item>
    /// <item><c>boss_kills:&lt;id локации&gt;:2</c> — он же на уровне опасности II (III — <c>:3</c>), сверх общего счётчика;</item>
    /// <item><c>kills_bat</c>, <c>kills_head</c> — добиты в ближнем бою (битой, топором, пилой), выстрелом в голову;</item>
    /// <item><c>crates</c> — обыскано ящиков.</item>
    /// </list>
    /// «Зачистка локации» в первый раз — <c>GameSession.IsBossDefeated(id)</c> / счётчик <c>bosses</c>.
    /// </summary>
    public static class RaidStats
    {
        public const string Kills = "kills";
        public const string KillsByTypePrefix = "kills:";
        public const string KillsAtPrefix = "kills_at:";
        public const string BossKills = "boss_kills";
        public const string BossKillsAtPrefix = "boss_kills:";
        /// <summary>Все рейдеры (любого типа). По типу — kills:raider_shooter и т. д.</summary>
        public const string RaiderKills = "kills:raider";

        public const string BatKills = "kills_bat";
        public const string HeadKills = "kills_head";
        public const string Crates = "crates";

        /// <summary>Сколько убито всего — запомнить перед ударом, для <see cref="RecordHow"/>.</summary>
        public static int KillCount => GameSession.Instance.GetStat(Kills);

        /// <summary>Удар героя кого-то добил (убийства растут прямо во время удара): засчитать и то, чем.</summary>
        public static void RecordHow(string key, int killsBefore)
        {
            int killed = KillCount - killsBefore;
            if (killed > 0)
            {
                GameSession.Instance.AddStat(key, killed, false);
            }
        }

        /// <summary>Ящик обыскан.</summary>
        public static void RecordCrate() => GameSession.Instance.AddStat(Crates, 1, false);

        /// <summary>Зомби или босс убит.</summary>
        /// <param name="bossLocationId">Для босса — его локация (если известна); иначе берётся из сцены.</param>
        public static void RecordKill(ZombieData data, bool isBoss, string bossLocationId = null)
        {
            GameSession session = GameSession.Instance;
            string locationId = !string.IsNullOrEmpty(bossLocationId) ? bossLocationId : CurrentLocationId();

            session.AddStat(Kills, 1, false);
            if (data != null && !string.IsNullOrEmpty(data.id))
            {
                session.AddStat(KillsByTypePrefix + data.id, 1, false);
            }
            if (!string.IsNullOrEmpty(locationId))
            {
                session.AddStat(KillsAtPrefix + locationId, 1, false);
            }

            if (isBoss)
            {
                // Босс — редкое событие, сохраняем сразу
                session.AddStat(BossKills, 1, false);
                if (session.CurrentDanger > 1)
                {
                    session.AddStat(GameSession.BossWinsKey(locationId ?? "unknown", session.CurrentDanger), 1, false);
                }
                session.AddStat(BossKillsAtPrefix + (locationId ?? "unknown"), 1, true);
            }
        }

        /// <summary>Рейдер убит: kills, kills:raider, kills:&lt;id типа&gt;, kills_at:&lt;локация&gt;.</summary>
        public static void RecordRaiderKill(string raiderId)
        {
            GameSession session = GameSession.Instance;
            string locationId = CurrentLocationId();
            session.AddStat(Kills, 1, false);
            session.AddStat(RaiderKills, 1, false);
            if (!string.IsNullOrEmpty(raiderId))
            {
                session.AddStat(KillsByTypePrefix + raiderId, 1, false);
            }
            if (!string.IsNullOrEmpty(locationId))
            {
                session.AddStat(KillsAtPrefix + locationId, 1, false);
            }
        }

        public static string CurrentLocationId()
        {
            RaidLocation location = Object.FindAnyObjectByType<RaidLocation>();
            return location != null ? location.LocationId : null;
        }
    }
}
