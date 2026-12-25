using System;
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
            if (!HealsHero(lot))
            {
                return HealCheck.NotInfirmary;
            }
            if (!Session.IsHeroWounded)
            {
                return HealCheck.NotWounded;
            }
            if (!Session.HasInStash(LevelOf(lot).heroHealCost))
            {
                return HealCheck.NotEnoughResources;
            }
            return IsHeroNear(lot) ? HealCheck.Ok : HealCheck.TooFar;
        }

        /// <summary>Вылечить Вилли в лазарете: цена со склада, здоровье сразу полное.</summary>
        public bool TryHealHero(BuildingLot lot)
        {
            if (CanHealHero(lot) != HealCheck.Ok || !Session.TryPayFromStash(LevelOf(lot).heroHealCost))
            {
                return false;
            }
            Session.HealHero(Session.HeroMaxHealth);
            Debug.Log($"[Camp] Лазарет: у Вилли {Session.HeroHealth:0}/{Session.HeroMaxHealth:0} здоровья");
            LotChanged?.Invoke(lot);
            return true;
        }
    }
}
