using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Как работает: взмах по нажатию или рез, пока держишь кнопку.</summary>
    public enum MeleeKind
    {
        Swing,
        Saw,
    }

    /// <summary>Когда бить этой атакой.</summary>
    public enum MeleeAttackUse { First, Chain, Surrounded }

    /// <summary>Удар готовым клипом: может попасть несколько раз. Клип играет ровно, в speed раз быстрее записи.</summary>
    [System.Serializable]
    public class MeleeAttack
    {
        public string name;
        [Tooltip("First — обычный удар, Chain — следующий подряд, Surrounded — враги с разных сторон.")]
        public MeleeAttackUse use;
        public AnimationClip clip;
        [Tooltip("Секунды в клипе: откуда играть, когда попадает и где кончить.")]
        public float clipStart;
        public float[] clipHits;
        public float clipEnd;
        public float speed = 1f;
        [Tooltip("Доля урона оружия за каждое попадание.")]
        public float damage = 1f;
        [Tooltip("Дуга попадания, градусы. 360 — вокруг.")]
        public float arc = 170f;
        [Tooltip("Секунды до следующего удара, от начала этого.")]
        public float cooldown = 1.35f;

        public float SwingTime => (clipEnd - clipStart) / speed;
        public float HitTime(int hit) => (clipHits[hit] - clipStart) / speed;
    }

    /// <summary>Как идёт удар: сбоку, сверху вниз, наискось или укол. Только вид, кого заденет — решают reach, arc и lineWidth.</summary>
    public enum MeleeSwing
    {
        Side,
        Chop,
        Slash,
        Thrust,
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

        [Tooltip("Укол: ширина полосы перед героем, метров, пробивает всех на ней по очереди. 0 — взмах, работает дуга arc")]
        public float lineWidth;
        [Tooltip("Доля урона, которую броня не держит")]
        [Range(0f, 1f)] public float pierce;
        [Tooltip("Удар с током: на сколько секунд останавливает врага. Боссов не останавливает. 0 — тока нет")]
        public float stunTime;

        [Header("Кровотечение: рана после удара, броня не держит")]
        [Tooltip("Урон в секунду. 0 — не режет. Удары не складываются, время начинается заново")]
        public float bleedDps;
        public float bleedTime;

        [Header("Звук")]
        public string swingSound = "bat_swing";
        [Tooltip("На какой секунде свист громче всего: это место ставим на сам удар")]
        public float swingPeak = 0.14f;
        public string hitSound = "bat_hit";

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
        [Tooltip("Нижняя рука на рукояти: метры от нуля модели, минус — к концу рукояти.")]
        public float lowHand = -0.13f;

        [Tooltip("Где на рукояти кулак, когда бьют одной правой.")]
        public float oneHand = -0.05f;

        [Tooltip("Готовые клипы двумя руками: дальше друг от друга кулаки не расходятся, иначе верхний съедет с рукояти, м")]
        public float maxHandGap = 0.5f;

        [Header("Готовые анимации")]
        [Tooltip("Удары гуманоидными клипами на всё тело. Пусто или клипов нет на этом компьютере — поза из кода и числа выше.")]
        public MeleeAttack[] attacks = new MeleeAttack[0];
        [Tooltip("За спиной, относительно груди: вправо, вверх. Насколько далеко от спины, решает сама одежда (BackRest)")]
        public Vector3 backPosition = new Vector3(0.12f, 0.1f, -0.2f);
        public Vector3 backRotation = new Vector3(0f, 0f, 150f);
        [Tooltip("Сторона, которой вещь лежит на спине (с ножнами), оси модели. Считает Build Hero Hands, руками не править")]
        public Vector3[] backPoints = new Vector3[0];
    }
}
