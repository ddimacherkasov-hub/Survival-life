using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Правила тира, одни на ферму и бункер: кого учат, сколько ждать до следующего раза, можно ли сейчас.
    /// Числа — в уровне постройки (trainMaxAim, trainCost, trainCooldownHours).
    /// </summary>
    public static class RangeRules
    {
        /// <summary>Кого можно тренировать: охрана — первой, потом по меткости (слабые — выше). Не на вылазке.</summary>
        public static List<SurvivorState> Candidates(BuildingLevel level, List<SurvivorState> people)
        {
            var list = new List<SurvivorState>();
            if (level == null || level.trainMaxAim <= 0)
            {
                return list;
            }
            foreach (SurvivorState survivor in people)
            {
                if (!survivor.IsAway && !survivor.IsGrandpa && survivor.aim < level.trainMaxAim)
                {
                    list.Add(survivor);
                }
            }
            list.Sort((a, b) => a.IsGuard != b.IsGuard ? (a.IsGuard ? -1 : 1) : a.aim.CompareTo(b.aim));
            return list;
        }

        /// <summary>Сколько секунд до следующей тренировки (0 — можно). faster — во сколько раз спешат часы пробы бункера.</summary>
        public static float CooldownSeconds(BuildingLevel level, SurvivorState survivor, float faster = 1f)
        {
            if (level == null || survivor == null || survivor.lastTrainUtcTicks <= 0)
            {
                return 0f;
            }
            double passed = (DateTime.UtcNow.Ticks - survivor.lastTrainUtcTicks) / (double)TimeSpan.TicksPerSecond * faster;
            return Mathf.Max(0f, (float)(level.trainCooldownHours * 3600.0 - passed));
        }

        public static TrainCheck Check(BuildingLevel level, SurvivorState survivor, float faster = 1f)
        {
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
            if (CooldownSeconds(level, survivor, faster) > 0f)
            {
                return TrainCheck.Cooldown;
            }
            return GameSession.Instance.HasForCamp(level.trainCost) ? TrainCheck.Ok : TrainCheck.NotEnoughResources;
        }
    }
}
