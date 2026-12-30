using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// То, что встречает пулю раньше тела: каска зомби-солдата, щит роты. Спрашивает <see cref="Bullet"/> до урона.
    /// </summary>
    public interface IHitGuard
    {
        /// <param name="kind">Вид попадания: каска превращает попадание в голову в обычное.</param>
        /// <param name="amount">Урон пули, уже с множителями.</param>
        /// <param name="direction">Куда летит пуля.</param>
        /// <param name="shown">Где попадание видно.</param>
        /// <returns>true — пуля остановлена, до тела урон не дошёл.</returns>
        bool Guard(ref HitKind kind, ref float amount, Vector3 direction, bool armorPiercing, Vector3 shown);

        /// <summary>Попал «Гвоздь»: каска слетает, щит ломается, урон по телу проходит весь.</summary>
        void Smash(Vector3 direction);
    }
}
