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
        [Tooltip("Ключ строки в таблице локализации, например item.pistol.name")]
        public string nameKey = "item.pistol.name";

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
        [Tooltip("Особые патроны того же калибра (бронебойные, зажигательные). Переключение — B / долгое нажатие перезарядки")]
        public System.Collections.Generic.List<ItemData> altAmmoItems = new System.Collections.Generic.List<ItemData>();
        public int magazineSize = 12;
        [Tooltip("Секунд на перезарядку")]
        public float reloadTime = 1.2f;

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
