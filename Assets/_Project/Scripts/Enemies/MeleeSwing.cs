using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Замах для удара вплотную (только вид). Сам удар в игре без предупреждения, поэтому замах начинаем заранее: когда
    /// до удара (перезарядка и сближение) осталось меньше <see cref="windup"/>. Герой отошёл — рука бьёт мимо.
    /// </summary>
    public class MeleeSwing
    {
        private const float MinWindup = 0.12f; // герой сам влетел в руку — замах почти без времени
        private const float Recovery = 0.5f;   // промахнулся — новый замах не раньше

        private readonly string action;
        private readonly float windup;
        private float hitTime = -10f;
        private float lastDistance;
        private float closingSpeed;

        public MeleeSwing(string action, float windup)
        {
            this.action = action;
            this.windup = windup;
        }

        /// <summary>Каждый кадр боя: как быстро герой и босс сходятся.</summary>
        public void Track(float distance)
        {
            if (Time.deltaTime > 0f)
            {
                float now = (lastDistance - distance) / Time.deltaTime;
                closingSpeed = Mathf.Lerp(closingSpeed, Mathf.Clamp(now, -10f, 10f), 0.3f);
            }
            lastDistance = distance;
        }

        /// <summary>Пора ли замахиваться. <paramref name="busyFrom"/> — когда босс займётся другой атакой: до неё не успеть — не машем.</summary>
        public void Show(CharacterVisual visual, float distance, float range, float nextHit, float busyFrom)
        {
            if (visual == null || Time.time < hitTime)
            {
                return;
            }
            float gap = distance - range;
            float reach = gap <= 0f ? 0f : closingSpeed > 0.1f ? gap / closingSpeed : float.MaxValue;
            float hitIn = Mathf.Max(reach, nextHit - Time.time);
            if (hitIn > windup || Time.time + hitIn >= busyFrom || Time.time < hitTime + Recovery)
            {
                return;
            }
            Begin(visual, Mathf.Max(hitIn, MinWindup));
        }

        /// <summary>Урон прошёл: замах не угадали — бьёт сразу; дальше рука возвращается не спеша.</summary>
        public void Landed(CharacterVisual visual)
        {
            if (visual == null)
            {
                return;
            }
            if (Time.time > hitTime + 0.1f)
            {
                Begin(visual, MinWindup);
            }
            visual.ActionRate(action, windup);
        }

        private void Begin(CharacterVisual visual, float seconds)
        {
            hitTime = Time.time + seconds;
            visual.Action(action, seconds);
        }
    }
}
