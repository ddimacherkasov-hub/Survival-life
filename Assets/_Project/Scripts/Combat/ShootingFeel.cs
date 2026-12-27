using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Помощь в стрельбе: четыре отдельные вещи, каждая выключается своей галочкой (<c>Resources/ShootingFeel.asset</c>, можно прямо в Play).
    /// То, что пуля летит в того, на кого наведён прицел, сюда не входит: это работает всегда (<see cref="AimPicker"/>).
    /// </summary>
    [CreateAssetMenu(fileName = "ShootingFeel", menuName = "Survival Life/Shooting Feel")]
    public class ShootingFeel : ScriptableObject
    {
        public const string ResourcePath = "ShootingFeel";

        [Header("1. Красный прицел")]
        [Tooltip("Прицел краснеет, когда выстрел попадёт во врага: он под прицелом, достаёт дальность и не мешает укрытие")]
        public bool redCrosshair = true;

        [Header("2. Лёгкая доводка")]
        [Tooltip("Чуть промахнулся мимо зомби — пуля всё равно летит в него")]
        public bool aimAssist = true;
        [Tooltip("Насколько можно промахнуться мимо края врага, м")]
        [Range(0f, 1.5f)] public float assistRadius = 0.55f;

        [Header("3. Упреждение")]
        [Tooltip("По бегущему стреляем туда, где он окажется, когда долетит пуля. Без этого пистолет по бегуну, который бежит поперёк, не попадает совсем. Работает и для автоприцела")]
        public bool leadTargets = true;
        [Tooltip("Упреждение не дальше этого, м")]
        [Range(0f, 3f)] public float maxLead = 1.5f;

        [Header("4. Стоя точнее, на бегу хуже")]
        public bool steadyAim = true;
        [Tooltip("Разброс стоя: 0.5 — вдвое уже обычного")]
        [Range(0.1f, 1f)] public float standingSpread = 0.5f;
        [Tooltip("Разброс на бегу: 1.3 — на треть шире обычного")]
        [Range(1f, 2f)] public float runningSpread = 1.3f;
        [Tooltip("За сколько секунд герой успокаивает руки, когда остановился")]
        [Range(0f, 1f)] public float settleTime = 0.35f;
        [Tooltip("Какая доля этого правила достаётся дроби: дробовик должен бить широко и стоя")]
        [Range(0f, 1f)] public float pelletShare = 0.35f;

        /// <summary>Множитель разброса. unsteady: 0 — стоит, 1 — бежит.</summary>
        public float SpreadFactor(float unsteady, int pellets)
        {
            if (!steadyAim)
            {
                return 1f;
            }
            float factor = Mathf.Lerp(standingSpread, runningSpread, unsteady);
            return pellets > 1 ? Mathf.Lerp(1f, factor, pelletShare) : factor;
        }
    }
}
