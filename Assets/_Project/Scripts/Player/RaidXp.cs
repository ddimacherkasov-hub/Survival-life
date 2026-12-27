using System;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Опыт за рейд: копится за убийства, засчитывается герою только при выходе (<see cref="Commit"/>,
    /// вызывает ExtractionZone). Погиб — пропал, как и лут.
    /// </summary>
    public class RaidXp : MonoBehaviour
    {
        [SerializeField] private PlayerSkills skills;

        private bool committed;

        /// <summary>Опыт, набранный в этом рейде (ещё не засчитан).</summary>
        public int Pending { get; private set; }

        public event Action Changed;

        /// <summary>Зомби или босс убит — начислить опыт герою рейда (если он есть на сцене).</summary>
        public static void ReportKill(ZombieData data)
        {
            if (data == null || data.xpReward <= 0)
            {
                return;
            }
            RaidXp tracker = FindAnyObjectByType<RaidXp>();
            if (tracker != null)
            {
                tracker.Add(SurvivalLife.Core.RaidDanger.ScaleXp(data.xpReward));
            }
        }

        /// <summary>Опыт за убийство не-зомби (рейдер и т. п.).</summary>
        public static void ReportXp(int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            RaidXp tracker = FindAnyObjectByType<RaidXp>();
            if (tracker != null)
            {
                tracker.Add(SurvivalLife.Core.RaidDanger.ScaleXp(amount));
            }
        }

        public void Add(int amount)
        {
            if (committed || amount <= 0)
            {
                return;
            }
            Pending += amount;
            Changed?.Invoke();
        }

        /// <summary>
        /// Выход из рейда: опыт за рейд + бонус за выход → герою. Бонус не больше заработанного: зашёл и сразу вышел — ничего.
        /// Возвращает полученные уровни.
        /// </summary>
        public int Commit()
        {
            if (committed)
            {
                return 0;
            }
            committed = true;
            HeroProgress progress = HeroProgress.Instance;
            int bonus = progress.Settings != null ? Mathf.Min(progress.Settings.extractionBonusXp, Pending) : 0;
            int total = Pending + bonus;
            int levels = progress.AddXp(total);
            progress.RecordRaid(total, levels);
            return levels;
        }

        /// <summary>Погиб: опыт за рейд пропадает.</summary>
        public void Discard()
        {
            if (committed)
            {
                return;
            }
            committed = true;
            Pending = 0;
            HeroProgress.Instance.RecordRaid(0, 0);
            Changed?.Invoke();
        }
    }
}
