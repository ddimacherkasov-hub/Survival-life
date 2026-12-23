using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// 3D-модель участника боя за базу (<see cref="NightBattleView"/>) вместо кубиков: рейдер (<see cref="RaidFigure"/>)
    /// или зомби орды (<see cref="HordeFigure"/>). Только вид: ходом боя заведует NightBattleView.
    /// </summary>
    public abstract class BattleFigure : MonoBehaviour
    {
        private const float SinkDelay = 3.5f;
        private const float SinkTime = 1.2f;

        private bool lies;
        private float lieTime;

        /// <summary>Идёт к ограде.</summary>
        public abstract void Walk();

        /// <summary>Бой кончился: рвётся в лагерь или уходит прочь (<paramref name="retreat"/>).</summary>
        public abstract void Run(bool retreat);

        /// <summary>Пуля задела и сдвинула: вздрагивает, но не считает сдвиг шагом.</summary>
        public abstract void Flinch();

        /// <summary>Убит выстрелом с этой стороны.</summary>
        public abstract void Die(Vector3 from);

        /// <summary>Бой о нём забыл: тело ещё лежит и потом уходит в землю.</summary>
        public void LeaveBody()
        {
            lies = true;
            Destroy(gameObject, SinkDelay + SinkTime);
        }

        /// <summary>Тел слишком много: это уходит в землю сразу.</summary>
        public void SinkNow()
        {
            if (lies && lieTime < SinkDelay)
            {
                lieTime = SinkDelay;
                Destroy(gameObject, SinkTime);
            }
        }

        private void Update()
        {
            if (!lies)
            {
                return;
            }
            lieTime += Time.deltaTime;
            if (lieTime > SinkDelay)
            {
                transform.position += Vector3.down * (0.8f / SinkTime * Time.deltaTime);
            }
        }
    }
}
