using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Параметры оружия. Создаётся через Assets → Create → Survival Life → Weapon.
    /// </summary>
    [CreateAssetMenu(fileName = "W_NewWeapon", menuName = "Survival Life/Weapon")]
    public class WeaponData : ScriptableObject
    {
        /// <summary>Молния электрического дробовика: от первого, в кого попал выстрел, перескакивает на соседей.</summary>
        [System.Serializable]
        public class ArcSettings
        {
            [Tooltip("На скольких соседей перескакивает. 0 — обычный ствол")]
            public int targets;
            [Tooltip("Как далеко прыгает от одного к другому, метры")]
            public float radius = 4.5f;
            [Tooltip("Доля урона всего выстрела, которую получает сосед")]
            [Range(0f, 1f)] public float share = 0.4f;
            [Tooltip("Скорость цели после удара током (0.4 = 40%)")]
            [Range(0.05f, 1f)] public float slow = 0.4f;
            public float slowTime = 1f;
            [Tooltip("Каждый какой выстрел — полный разряд")]
            [Min(1)] public int chargeShots = 4;
            [Tooltip("Полный разряд: на скольких перескакивает")]
            public int fullTargets = 7;
            [Tooltip("Полный разряд: столько секунд цели почти стоят. Боссов он только замедляет")]
            public float fullStun = 1.4f;
        }

        /// <summary>Рельсовая винтовка: держишь спуск — копится заряд, полный — выстрел сквозь всех на линии и любую броню.</summary>
        [System.Serializable]
        public class RailSettings
        {
            [Tooltip("Сколько секунд держать спуск. 0 — обычный ствол")]
            public float chargeTime;
        }

        [Tooltip("Ключ строки в таблице локализации, например item.pistol.name")]
        public string nameKey = "item.pistol.name";

        [Header("Семья и уровень")]
        [Tooltip("id предмета первого уровня (shotgun у всех трёх дробовиков). По нему хранятся обвесы: улучшил ствол — они остались")]
        public string family;
        [Tooltip("1 — обычный, 2 и 3 — улучшенный в Мастерской. Числа улучшенных считает Survival Life → Weapons → Build Weapons")]
        [Min(1)] public int level = 1;
        [Tooltip("Какие обвесы встают на этот ствол")]
        public AttachmentSlot[] attachmentSlots = new AttachmentSlot[0];

        public string Family => string.IsNullOrEmpty(family) ? name : family;

        [Header("Урон и темп")]
        public float damage = 25f;
        [Tooltip("Выстрелов в секунду")]
        public float fireRate = 4f;
        [Tooltip("true — стреляет, пока зажата кнопка; false — один выстрел на нажатие")]
        public bool automatic = true;
        [Tooltip("Пуль за выстрел (дробовик — больше 1)")]
        public int pelletsPerShot = 1;

        [Header("Магазин")]
        [Tooltip("Какие патроны берутся из рюкзака. Пусто — бесконечный запас (для тестов)")]
        public ItemData ammoItem;
        /// <summary>Ствол на энергоячейках: бесплатного магазина на каждый рейд у него нет.</summary>
        public bool UsesCells => ammoItem != null && ammoItem.craftOnly;
        [Tooltip("Особые патроны того же калибра (бронебойные, зажигательные). Переключение — B / долгое нажатие перезарядки")]
        public System.Collections.Generic.List<ItemData> altAmmoItems = new System.Collections.Generic.List<ItemData>();
        public int magazineSize = 12;
        [Tooltip("Патронов с увеличенным магазином (обвес); 0 — на этот ствол не ставится")]
        public int extendedMagazine;
        [Tooltip("Патронов с быстросъёмным магазином (обвес)")]
        public int quickMagazine;
        [Tooltip("Секунд на перезарядку")]
        public float reloadTime = 1.2f;
        [Tooltip("Заряжается по одному патрону (винтовка, дробовики): сколько не хватает, столько и вставит. reloadTime — на полный магазин")]
        public bool loadsByOne;
        [Tooltip("Скользящий затвор: рука сперва открывает его, а после зарядки закрывает (винтовка)")]
        public bool boltAction;

        [Header("Части тела")]
        [Tooltip("Шанс хедшота при попадании по телу (0..1)")]
        [Range(0f, 1f)] public float headshotChance = 0.1f;
        [Tooltip("Множитель урона при хедшоте")]
        public float headshotMultiplier = 2f;
        [Tooltip("Шанс попасть по ногам: меньше урона, но цель замедляется")]
        [Range(0f, 1f)] public float legshotChance = 0.15f;

        [Header("Полёт пули")]
        [Tooltip("Полный угол разброса в градусах")]
        public float spreadAngle = 4f;
        [Tooltip("Дальность в метрах (и радиус автоприцела)")]
        public float range = 20f;
        public float bulletSpeed = 40f;

        [Header("Снаряд вместо пули (гранатомёт)")]
        [Tooltip("Граната со взрывом при ударе. Пусто — обычные пули. Урон ствола — в центре взрыва")]
        public ThrownProjectile projectile;
        [Tooltip("Радиус взрыва, метров. Героя рядом тоже ранит")]
        public float blastRadius = 3.5f;

        [Header("Молния (электрический дробовик)")]
        public ArcSettings arc = new ArcSettings();
        public bool HasArc => arc != null && arc.targets > 0;

        [Header("Рельсовая винтовка («Гвоздь»)")]
        public RailSettings rail = new RailSettings();
        public bool HasRail => rail != null && rail.chargeTime > 0f;

        [Header("Два ствола (по одному в каждой руке)")]
        [Tooltip("Пули вылетают поочерёдно из левой и правой руки")]
        public bool dualWield;
        [Tooltip("Расстояние от центра до каждой руки")]
        public float dualOffset = 0.32f;

        [Header("Шум")]
        [Tooltip("Радиус, в котором зомби слышат выстрел")]
        public float noiseRadius = 15f;

        [Header("Эффекты (Survival Life → Effects)")]
        [Tooltip("Вспышка у ствола (префаб с EffectBurst). Пусто — старая простая вспышка")]
        public UnityEngine.GameObject muzzleEffect;
        [Tooltip("Гильзы (префаб с EffectBurst). Пусто — без гильз")]
        public UnityEngine.GameObject shellEffect;

        [Header("3D-модель в руке (Survival Life → Models → Setup Skins)")]
        [Tooltip("Art/Models/Weapons/<имя без W_>.fbx. Пусто — в руке ничего")]
        public UnityEngine.GameObject model;
        [Tooltip("Сдвиг от кисти, метры")]
        public UnityEngine.Vector3 gripPosition = new UnityEngine.Vector3(0.05f, 0.03f, 0f);
        [Tooltip("Поворот относительно кисти, градусы")]
        public UnityEngine.Vector3 gripRotation;
        [Tooltip("Размер (1 — как в файле)")]
        [Min(0.01f)] public float modelScale = 1f;
    }
}
