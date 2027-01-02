using System;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    public enum HealCheck
    {
        Ok,
        /// <summary>Эта постройка Вилли не лечит (или ещё строится).</summary>
        NotInfirmary,
        NotWounded,
        NotEnoughResources,
        TooFar,
    }

    /// <summary>
    /// Раны Вилли на базе: заживают сами, с лазаретом быстрее; в лазарете лечат за ткань
    /// сразу до полного здоровья (BuildingLevel.healsHero и heroHealCost). Сами раны — Save/GameSessionWounds.cs.
    /// </summary>
    public partial class CampController
    {
        /// <summary>Рана затягивается, пока герой на базе и пока игра закрыта.</summary>
        private void UpdateHeroWounds()
        {
            long now = DateTime.UtcNow.Ticks;
            Session.FixWoundClock(now);
            Session.RecoverHero(now, InjuryTimeFactor);
        }

        /// <summary>Через сколько секунд Вилли поправится сам (с учётом лазарета).</summary>
        public float HeroRecoverySeconds => Session.HeroRecoverySeconds(InjuryTimeFactor);

        public bool HealsHero(BuildingLot lot) => lot != null && !lot.IsConstructing && LevelOf(lot) is BuildingLevel level && level.healsHero;

        public HealCheck CanHealHero(BuildingLot lot)
        {
            HealCheck check = HealsHero(lot) ? CheckHero(LevelOf(lot)) : HealCheck.NotInfirmary;
            return check == HealCheck.Ok && !IsHeroNear(lot) ? HealCheck.TooFar : check;
        }

        /// <summary>Вылечить Вилли в лазарете: цена со склада, здоровье сразу полное.</summary>
        public bool TryHealHero(BuildingLot lot)
        {
            if (CanHealHero(lot) != HealCheck.Ok || !HealHero(LevelOf(lot)))
            {
                return false;
            }
            LotChanged?.Invoke(lot);
            return true;
        }

        /// <summary>Можно ли вылечить Вилли в лазарете этого уровня: правило одно на ферму и бункер.</summary>
        public static HealCheck CheckHero(BuildingLevel level) =>
            level == null || !level.healsHero ? HealCheck.NotInfirmary
            : !GameSession.Instance.IsHeroWounded ? HealCheck.NotWounded
            : !GameSession.Instance.HasForCamp(level.heroHealCost) ? HealCheck.NotEnoughResources : HealCheck.Ok;

        public static bool HealHero(BuildingLevel level)
        {
            GameSession session = GameSession.Instance;
            if (CheckHero(level) != HealCheck.Ok || !session.TryPayForCamp(level.heroHealCost))
            {
                return false;
            }
            session.HealHero(session.HeroMaxHealth);
            Debug.Log($"[Camp] Лазарет: у Вилли {session.HeroHealth:0}/{session.HeroMaxHealth:0} здоровья");
            return true;
        }
    }
}
