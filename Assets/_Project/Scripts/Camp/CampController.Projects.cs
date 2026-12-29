using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Почему нельзя тренироваться в тире.</summary>
    public enum TrainCheck
    {
        Ok,
        NotRange,
        Busy,
        MaxAim,
        Cooldown,
        NotEnoughResources,
        TooFar,
    }

    /// <summary>
    /// Регулярные траты лагеря (18.12): тир (патроны и дерево → меткость выживших) и грузовик деда
    /// (большой проект: металл и детали; топливо за поездку → вылазки быстрее и прибыльнее).
    /// Дизайн — Docs/02_Design/Balance.md («Куда девать ресурсы»).
    /// </summary>
    public partial class CampController
    {
        public const string RangeId = "range";
        public const string TruckId = "truck";

        // ---------- Тир ----------

        public bool IsRange(BuildingLot lot) => LevelOf(lot) is BuildingLevel level && level.trainMaxAim > 0;

        /// <summary>Кого можно тренировать: охрана — первой, потом по меткости (слабые — выше). Не на вылазке.</summary>
        public List<SurvivorState> TrainCandidates(BuildingLot lot)
        {
            var list = new List<SurvivorState>();
            BuildingLevel level = LevelOf(lot);
            if (level == null || level.trainMaxAim <= 0)
            {
                return list;
            }
            foreach (SurvivorState survivor in State.survivors)
            {
                if (!survivor.IsAway && !survivor.IsGrandpa && survivor.aim < level.trainMaxAim)
                {
                    list.Add(survivor);
                }
            }
            list.Sort((a, b) => a.IsGuard != b.IsGuard ? (a.IsGuard ? -1 : 1) : a.aim.CompareTo(b.aim));
            return list;
        }

        /// <summary>Сколько секунд до следующей тренировки выжившего (0 — можно).</summary>
        public float TrainCooldownSeconds(BuildingLot lot, SurvivorState survivor)
        {
            BuildingLevel level = LevelOf(lot);
            if (level == null || survivor == null || survivor.lastTrainUtcTicks <= 0)
            {
                return 0f;
            }
            long ready = survivor.lastTrainUtcTicks + (long)(level.trainCooldownHours * TimeSpan.TicksPerHour);
            return Mathf.Max(0f, (float)TimeSpan.FromTicks(ready - DateTime.UtcNow.Ticks).TotalSeconds);
        }

        public TrainCheck CanTrain(BuildingLot lot, SurvivorState survivor)
        {
            BuildingLevel level = LevelOf(lot);
            if (level == null || level.trainMaxAim <= 0 || survivor == null)
            {
                return TrainCheck.NotRange;
            }
            if (survivor.IsAway || survivor.IsInjuredNow)
            {
                return TrainCheck.Busy;
            }
            if (survivor.aim >= level.trainMaxAim)
            {
                return TrainCheck.MaxAim;
            }
            if (TrainCooldownSeconds(lot, survivor) > 0f)
            {
                return TrainCheck.Cooldown;
            }
            if (!Session.HasForCamp(level.trainCost))
            {
                return TrainCheck.NotEnoughResources;
            }
            return IsHeroNear(lot) ? TrainCheck.Ok : TrainCheck.TooFar;
        }

        /// <summary>Тренировка: цена со склада, +1 меткость (сразу), следующая — через trainCooldownHours.</summary>
        public bool TryTrain(BuildingLot lot, SurvivorState survivor)
        {
            if (CanTrain(lot, survivor) != TrainCheck.Ok || !Session.TryPayForCamp(LevelOf(lot).trainCost))
            {
                return false;
            }
            survivor.AddToStat(SurvivorStat.Aim, 1);
            survivor.lastTrainUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log($"[Camp] Тир: {survivor.name} — меткость {survivor.aim}");
            Session.NotifySurvivorsChanged();
            LotChanged?.Invoke(lot);
            Session.Save();
            return true;
        }

        // ---------- Застава (после финала истории деда) ----------

        public const string WatchtowerId = "watchtower";
        public const string MinefieldId = "minefield";
        public const string TradingPostId = "trading_post";

        /// <summary>Достроенные уровни всех построек лагеря.</summary>
        private IEnumerable<BuildingLevel> BuiltLevels()
        {
            foreach (LotState state in State.lots)
            {
                if (LevelData(state) is BuildingLevel level)
                {
                    yield return level;
                }
            }
        }

        /// <summary>Прожектор вышки: огонь охраны ночью × (1 + это).</summary>
        public float GuardFireBonus
        {
            get
            {
                float sum = 0f;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    sum += level.guardFireBonus;
                }
                return sum + ManagerBonus(SurvivorStat.Aim) + CourseBonus(SettlementCourse.Guard); // меткий управляющий учит охрану
            }
        }

        /// <summary>Вышка: предупреждение о нападении раньше на столько игровых часов.</summary>
        public float WarnBonusHours
        {
            get
            {
                float best = 0f;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    best = Mathf.Max(best, level.warnBonusHours);
                }
                return best;
            }
        }

        /// <summary>Сколько силы орды снимет минное поле в ближайшую ночь (0 — нет поля или нечем перезарядить).</summary>
        public int MinesPower
        {
            get
            {
                int sum = 0;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    if (level.hordeReduction > 0 && Session.HasInStash(level.upkeepPerAttack))
                    {
                        sum += level.hordeReduction;
                    }
                }
                return sum;
            }
        }

        /// <summary>Нападение: мины срабатывают, перезарядка — со склада. Возвращает, сколько силы сняли.</summary>
        public int SpendMines()
        {
            int sum = 0;
            foreach (BuildingLevel level in BuiltLevels())
            {
                if (level.hordeReduction > 0 && Session.TryPayFromStash(level.upkeepPerAttack))
                {
                    sum += level.hordeReduction;
                }
            }
            return sum;
        }

        /// <summary>Торговый пост: интервал приездов торговца × (1 — нет поста).</summary>
        public float TraderIntervalFactor
        {
            get
            {
                float factor = 1f;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    if (level.traderIntervalFactor > 0f)
                    {
                        factor = Mathf.Min(factor, level.traderIntervalFactor);
                    }
                }
                return factor;
            }
        }

        public const string HqId = "hq";

        /// <summary>Штаб: сколько аванпостов можно держать (0 — штаба нет).</summary>
        public int OutpostSlots
        {
            get
            {
                int best = 0;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    best = Mathf.Max(best, level.outpostSlots);
                }
                return best;
            }
        }

        /// <summary>Штаб 4 уровня: выше этого натиск на аванпосты не растёт. 0 — предела нет.</summary>
        public int OutpostThreatCap
        {
            get
            {
                int best = 0;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    best = Mathf.Max(best, level.outpostThreatCap);
                }
                return best;
            }
        }

        /// <summary>Торговый пост: обменов за приезд больше на столько.</summary>
        public int TraderExtraBarters
        {
            get
            {
                int sum = 0;
                foreach (BuildingLevel level in BuiltLevels())
                {
                    sum += level.traderExtraBarters;
                }
                return sum;
            }
        }

        // ---------- Грузовик деда ----------

        /// <summary>Уровень грузовика (лучший достроенный) или null — нет грузовика.</summary>
        public BuildingLevel TruckLevel
        {
            get
            {
                BuildingLevel best = null;
                int bestLevel = 0;
                foreach (LotState state in State.lots)
                {
                    if (state.buildingId == TruckId && state.level > bestLevel && LevelData(state) is BuildingLevel level)
                    {
                        best = level;
                        bestLevel = state.level;
                    }
                }
                return best;
            }
        }

        /// <summary>Топливо, на котором ездит грузовик (то же, что у генератора / огнемёта).</summary>
        public ItemData TruckFuel => Session.Items != null ? Session.Items.GetById("fuel") : null;

        /// <summary>Можно поехать на грузовике прямо сейчас (построен и хватает топлива).</summary>
        public bool CanUseTruck
        {
            get
            {
                BuildingLevel truck = TruckLevel;
                return truck != null && (truck.tripFuel <= 0 ||
                                         TruckFuel != null && Session.CountInStash(TruckFuel) >= truck.tripFuel);
            }
        }

        /// <summary>Отправка на вылазку: заправить грузовик, если можно. true — поедет на грузовике.</summary>
        public bool TryFuelTruck()
        {
            BuildingLevel truck = TruckLevel;
            if (!CanUseTruck)
            {
                return false;
            }
            if (truck.tripFuel > 0)
            {
                return Session.TryPayFromStash(new List<ItemStack> { new ItemStack(TruckFuel, truck.tripFuel) });
            }
            return true;
        }
    }
}
