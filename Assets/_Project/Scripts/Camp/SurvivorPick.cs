using System;
using System.Collections.Generic;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Кого можно послать на дело и кого посоветовать. Выбирает игрок (окно UI/PersonPicker), игра только подсказывает:
    /// сначала смотрим свободных, а если таких нет — всех, кто в лагере и здоров (они уйдут со своего места).
    /// </summary>
    public static class SurvivorPick
    {
        /// <summary>Можно отправить из лагеря: здесь, здоров, не дед и не Нора.</summary>
        public static bool CanLeave(SurvivorState survivor) => survivor != null && survivor.IsAvailable && !survivor.StaysHome;

        /// <summary>Кто подходит лучше всех: у кого больше score. leaving — дело за воротами. null — некого.</summary>
        public static SurvivorState Best(List<SurvivorState> people, Func<SurvivorState, float> score, bool leaving)
        {
            SurvivorState best = null;
            foreach (SurvivorState survivor in people)
            {
                if (survivor == null || !survivor.IsAvailable || leaving && survivor.StaysHome)
                {
                    continue;
                }
                if (best == null || survivor.IsFree && !best.IsFree || survivor.IsFree == best.IsFree && score(survivor) > score(best))
                {
                    best = survivor;
                }
            }
            return best;
        }
    }
}
