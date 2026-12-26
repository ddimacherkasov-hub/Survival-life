using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Как работает: взмах по нажатию или рез, пока держишь кнопку.</summary>
    public enum MeleeKind
    {
        Swing,
        Saw,
    }

    /// <summary>Как идёт взмах: сбоку, сверху вниз или наискось. Только вид, кого заденет — решают reach и arc.</summary>
    public enum MeleeSwing
    {
        Side,
        Chop,
        Slash,
    }

    /// <summary>
    /// Ближний бой (<see cref="PlayerMelee"/>). Бита, которая всегда с героем, — Resources/Melee/Bat.asset; остальное надевают
    /// в слот «Ближний бой» (<see cref="Items.ItemData.melee"/>), ассеты — Data/Items/ME_*.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Melee Weapon", fileName = "Melee")]
    public class MeleeWeaponData : ScriptableObject
    {
        public MeleeKind kind;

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

        [Header("Кровотечение: рана после удара, броня не держит")]
        [Tooltip("Урон в секунду. 0 — не режет. Удары не складываются, время начинается заново")]
        public float bleedDps;
        public float bleedTime;

        [Header("Звук")]
        public string swingSound = "throw";
        public string hitSound = "punch";

        [Header("Время, секунд")]
        [Tooltip("Через сколько бита попадает по врагу")]
        public float hitTime = 0.24f;
        [Tooltip("Весь взмах: потом ствол снова в руках")]
        public float swingTime = 0.55f;
        [Tooltip("От удара до следующего удара")]
        public float cooldown = 0.8f;

        [Header("Пила: бьёт каждые cooldown секунд, пока держишь")]
        [Tooltip("На сколько секунд реза хватает одной канистры топлива из рюкзака. Нет топлива — герой бьёт битой")]
        public float fuelSeconds;
        [Tooltip("Доля урона по боссам, вместе с кровотечением: пилой их не распилить")]
        [Range(0f, 1f)] public float bossDamage = 1f;
        [Tooltip("Доля скорости героя, пока пила работает")]
        [Range(0.2f, 1f)] public float moveSpeed = 1f;

        /// <summary>Ударов в секунду.</summary>
        public float Rate => 1f / Mathf.Max(0.05f, cooldown);

        [Header("Вид (бита и топор вдоль +Y, лезвие к +Z; пила шиной к +Z; хват в нуле)")]
        public GameObject model;
        [Tooltip("Ножны, если есть: остаются на спине, когда клинок в руках. Оси — как у модели")]
        public GameObject sheath;
        public MeleeSwing swing;
        [Tooltip("Насколько левая рука ниже правой на рукояти, метров")]
        public float handGap = 0.1f;
        [Tooltip("За спиной, относительно груди")]
        public Vector3 backPosition = new Vector3(0.12f, 0.1f, -0.2f);
        public Vector3 backRotation = new Vector3(0f, 0f, 150f);
    }
}
