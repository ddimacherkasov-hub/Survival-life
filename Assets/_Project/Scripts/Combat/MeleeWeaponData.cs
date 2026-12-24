using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Ближний бой: бита, которая всегда с героем (<see cref="PlayerMelee"/>). Данные — Resources/Melee/Bat.asset.</summary>
    [CreateAssetMenu(menuName = "Survival Life/Melee Weapon", fileName = "Melee")]
    public class MeleeWeaponData : ScriptableObject
    {
        [Header("Удар")]
        public float damage = 30f;
        [Tooltip("Достаёт до края тела врага, метров от центра героя")]
        public float reach = 1.9f;
        [Tooltip("Полный угол взмаха в градусах")]
        public float arc = 130f;
        [Tooltip("Сколько врагов задевает один удар")]
        public int maxTargets = 3;
        [Tooltip("Насколько отлетает обычный зомби, метров. Тяжёлые — меньше, боссы стоят")]
        public float push = 0.9f;
        [Tooltip("Слышимость удара (пистолет — 15)")]
        public float noiseRadius = 3f;

        [Header("Время, секунд")]
        [Tooltip("Через сколько бита попадает по врагу")]
        public float hitTime = 0.24f;
        [Tooltip("Весь взмах: потом ствол снова в руках")]
        public float swingTime = 0.55f;
        [Tooltip("От удара до следующего удара")]
        public float cooldown = 0.8f;

        [Header("Вид (бита вдоль +Y, хват в нуле)")]
        public GameObject model;
        [Tooltip("За спиной, относительно груди")]
        public Vector3 backPosition = new Vector3(0.12f, 0.1f, -0.2f);
        public Vector3 backRotation = new Vector3(0f, 0f, 150f);
    }
}
