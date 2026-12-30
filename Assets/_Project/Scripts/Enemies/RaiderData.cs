using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>Роль рейдера в бою.</summary>
    public enum RaiderRole
    {
        /// <summary>Стрелок (пистолет): укрытие → высунулся → очередь → обратно.</summary>
        Shooter,
        /// <summary>Штурмовик (дробовик): лезет вплотную.</summary>
        Brawler,
        /// <summary>Снайпер (винтовка): далеко, перед выстрелом видна красная линия прицела.</summary>
        Sniper,
    }

    /// <summary>Умение бойца роты с военной базы (RaiderAI.Company.cs).</summary>
    public enum RaiderTrick
    {
        None,
        /// <summary>Сапёр: ставит мины и бросает гранаты.</summary>
        Sapper,
        /// <summary>Щитоносец: щит держит пули спереди.</summary>
        Shield,
        /// <summary>Офицер: рядом с ним рота стреляет метче.</summary>
        Officer,
    }

    /// <summary>
    /// Тип рейдера: живучесть, оружие, поведение. Ассеты Data/Enemies/R_*.asset (создаёт генератор рейда).
    /// id идёт в счётчики заданий (kills:raider_shooter…) — не менять.
    /// </summary>
    [CreateAssetMenu(fileName = "R_NewRaider", menuName = "Survival Life/Raider")]
    public class RaiderData : ScriptableObject
    {
        [Tooltip("id латиницей (счётчики заданий kills:<id>) — не менять!")]
        public string id = "raider_shooter";
        public string devName = "Рейдер";
        public string nameKey = "enemy.raider_shooter.name";
        public RaiderRole role = RaiderRole.Shooter;
        [Tooltip("Из большой группировки, а не из банды с карьера: угрозу банды лагерю его смерть не снижает")]
        public bool ownArmy;

        [Header("Живучесть")]
        [Min(1f)] public float maxHealth = 70f;
        [Min(0.1f)] public float aimPriority = 1.2f;
        [Tooltip("Бронежилет: доля, которую режут обычные пули (бронебойные игнорируют)")]
        [Range(0f, 0.9f)] public float armor = 0.1f;
        [Tooltip("Ранен ниже этой доли — отступает в дальнее укрытие (один раз)")]
        [Range(0f, 1f)] public float retreatHealthFraction = 0.35f;

        [Header("Движение и чувства")]
        [Min(0f)] public float walkSpeed = 2.2f;
        [Min(0f)] public float runSpeed = 4.2f;
        [Min(0f)] public float sightDistance = 20f;
        [Range(10f, 360f)] public float sightAngle = 140f;
        [Min(0f)] public float hearingMultiplier = 1.2f;

        [Header("Оружие")]
        [Min(0f)] public float damage = 9f;
        [Min(1)] public int pellets = 1;
        [Tooltip("Выстрелов в секунду внутри очереди")]
        [Min(0.05f)] public float fireRate = 3f;
        [Min(1)] public int burstSize = 3;
        [Min(1)] public int magazineSize = 12;
        [Min(0f)] public float reloadTime = 1.8f;
        [Tooltip("Разброс, градусы")]
        [Min(0f)] public float spreadAngle = 7f;
        [Min(1f)] public float range = 20f;
        [Min(0f)] public float preferredMinRange = 7f;
        [Min(0f)] public float preferredMaxRange = 16f;
        [Min(1f)] public float bulletSpeed = 45f;
        [Tooltip("Снайпер: сколько секунд целится (видна линия) перед выстрелом")]
        [Min(0f)] public float aimTime = 0f;
        [Tooltip("Шум выстрела — стягивает зомби")]
        [Min(0f)] public float shotNoiseRadius = 18f;

        [Header("Гранаты")]
        [Tooltip("Шанс бросить гранату, если герой спрятался")]
        [Range(0f, 1f)] public float grenadeChance = 0.35f;
        [Min(0f)] public float grenadeCooldown = 12f;

        [Header("Умение")]
        public RaiderTrick trick = RaiderTrick.None;
        [Tooltip("Щитоносец: сколько урона держит щит, пока не сломается")]
        [Min(0f)] public float shieldHealth = 260f;
        [Tooltip("Щитоносец: как быстро поворачивается, градусов в секунду")]
        [Min(10f)] public float shieldTurn = 95f;

        [Header("Лут и опыт")]
        public LootTable lootTable;
        [Range(0f, 1f)] public float dropChance = 0.85f;
        [Min(0)] public int xpReward = 15;

        [Header("Вид (прототип)")]
        public Color bodyColor = new Color(0.25f, 0.27f, 0.30f);
        public Color accentColor = new Color(0.75f, 0.15f, 0.12f);
        [Min(0.3f)] public float scale = 1f;
        [Tooltip("3D-модель (пусто — «кубики»). Меню Survival Life → Models → Setup Skins")]
        public SurvivalLife.Visual.CharacterSkin skin;
        [Tooltip("Модель оружия в руке (Art/Models/Weapons); пусто — без оружия в руке")]
        public SurvivalLife.Combat.WeaponData heldWeapon;
        [Tooltip("Вспышка у дула модели (Prefabs/Effects/FX_Muzzle_*); ставит Setup Skins")]
        public GameObject muzzleFlash;
        [Tooltip("Гильзы (Prefabs/Effects/FX_Shell_*); ставит Setup Skins")]
        public GameObject shellEject;
    }
}
