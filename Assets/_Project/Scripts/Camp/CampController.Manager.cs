using System;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Управляющий фермой («Наследие выживших»): один человек, которого выбрал игрок. Помогает всей ферме своей самой сильной
    /// стороной: смекалка — крафт быстрее и починка дешевле, меткость — охрана сильнее, выносливость — больше еды и воды,
    /// сила — стройка быстрее. Другой работы у него нет. Сам людей не расставляет.
    /// </summary>
    public partial class CampController
    {
        /// <summary>С этого задания можно назначить управляющего.</summary>
        public const string ManagerQuestId = "legacy_manager";

        private LegacySettings legacySettings;

        public LegacySettings Legacy => legacySettings != null ? legacySettings : legacySettings = LegacySettings.Load();

        public SurvivorState Manager => State.survivors.Find(s => s != null && s.IsManager);

        /// <summary>Должность открыта: задание об управляющем уже выдано.</summary>
        public bool ManagerOpen => State.quests.Exists(q => q.id == ManagerQuestId);

        /// <summary>Сильная сторона человека (по нему самому, без вещей). Поровну — первая по списку.</summary>
        public static SurvivorStat ManagerSide(SurvivorState survivor)
        {
            SurvivorStat best = SurvivorStat.Wits;
            foreach (SurvivorStat stat in new[] { SurvivorStat.Aim, SurvivorStat.Endurance, SurvivorStat.Strength })
            {
                if (survivor.GetStat(stat) > survivor.GetStat(best))
                {
                    best = stat;
                }
            }
            return best;
        }

        /// <summary>Сколько пользы даст человек в управляющих (0.28 = 28%).</summary>
        public float ManagerBonusOf(SurvivorState survivor) => survivor == null || Legacy == null ? 0f
            : Legacy.managerBonusBase + Legacy.managerBonusPerStat * StatWithGear(survivor, ManagerSide(survivor));

        /// <summary>Польза от управляющего сейчас, если его сильная сторона — side. Раненый не помогает.</summary>
        private float ManagerBonus(SurvivorStat side)
        {
            SurvivorState manager = Manager;
            return manager != null && !manager.IsInjuredNow && ManagerSide(manager) == side ? ManagerBonusOf(manager) : 0f;
        }

        private float ManagerFoodBonus(ItemData item) =>
            item != null && item.category == ItemCategory.Food ? ManagerBonus(SurvivorStat.Endurance) : 0f;

        /// <summary>Сколько строить уровень, если начать сейчас.</summary>
        public float BuildSeconds(BuildingLevel level) => level.buildTimeSeconds / ((1f + ManagerBonus(SurvivorStat.Strength)) * (1f + CourseBonus(SettlementCourse.Build)));

        /// <summary>Назначить того, кого выбрал игрок. Прежний управляющий освобождается, новый уходит со своего места.</summary>
        public bool TryAppointManager(SurvivorState survivor)
        {
            if (!ManagerOpen || survivor == null || !survivor.IsAvailable || survivor.IsManager || !State.survivors.Contains(survivor))
            {
                return false;
            }
            ClearJob(Manager);
            ClearJob(survivor);
            AccrueAll(); // до смены скорости — по старой
            survivor.job = SurvivorState.ManagerJob;
            Debug.Log($"[Camp] Управляющий: {survivor.name}, {ManagerSide(survivor)} +{ManagerBonusOf(survivor):P0}");
            OnWorkersChanged(null);
            return true;
        }

        public void DismissManager()
        {
            if (Manager != null)
            {
                ClearJob(Manager);
                OnWorkersChanged(null);
            }
        }

        private void AccrueAll()
        {
            long now = DateTime.UtcNow.Ticks;
            foreach (LotState state in State.lots)
            {
                AccrueProduction(state, now);
            }
        }
    }
}
