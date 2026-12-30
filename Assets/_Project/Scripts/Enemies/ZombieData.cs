using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    public enum ZombieAttackKind
    {
        Melee,
        Ranged,
    }

    /// <summary>
    /// Тип зомби: здоровье, скорость, чувства, атака, лут, частота появления.
    /// Создаётся генератором рейда (Data/Enemies/Z_*.asset) или Assets → Create → Survival Life → Zombie.
    /// Существующие ассеты генератор не перезаписывает — значения можно крутить в Inspector,
    /// изменения применяются к зомби при их появлении (Awake).
    /// </summary>
    [CreateAssetMenu(fileName = "Z_NewZombie", menuName = "Survival Life/Zombie")]
    public class ZombieData : ScriptableObject
    {
        public string id = "walker";
        [Tooltip("Только для редактора и логов")]
        public string devName = "Ходок";
        public string nameKey = "enemy.walker.name";

        [Header("Здоровье")]
        [Min(1)] public float maxHealth = 60f;
        [Tooltip("Приоритет для автоприцела героя: 2 = целиться в первую очередь")]
        [Min(0.1f)] public float aimPriority = 1f;

        [Header("Броня и сопротивления")]
        [Tooltip("Броня: доля урона пуль, которая срезается (0.55 = −55%). Бронебойные её игнорируют. Взрыв режется вполовину слабее")]
        [Range(0f, 0.9f)] public float armor;
        [Tooltip("Множитель урона огнём (0 = иммунитет, 2 = уязвимость)")]
        [Min(0f)] public float fireMultiplier = 1f;
        [Tooltip("Множитель урона кислотой")]
        [Min(0f)] public float acidMultiplier = 1f;
        [Tooltip("Множитель урона взрывом")]
        [Min(0f)] public float explosiveMultiplier = 1f;
        [Tooltip("Доп. множитель урона при хедшоте (Крикун — 1.5, т.е. ×3 вместо ×2)")]
        [Min(0f)] public float headshotBonus = 1f;
        [Tooltip("Доп. множитель урона при попадании по ногам (Бугай — слабые ноги)")]
        [Min(0f)] public float legshotBonus = 1f;
        [Tooltip("Каска: сколько урона по голове держит, пока не слетит (0 — без каски). Нужна часть Helmet на модели")]
        [Min(0f)] public float helmet;

        [Header("Вода и скафандр (Затопленный город)")]
        [Tooltip("Во сколько раз быстрее в воде, чем на суше (утопленник — 1.9). 0 — вода его тормозит, как всех")]
        [Min(0f)] public float waterSpeed;
        [Tooltip("Доля урона огнём, пока мокрый (1 — горит как обычно)")]
        [Range(0f, 1f)] public float wetFire = 1f;
        [Tooltip("Сколько секунд сохнет, когда вышел из воды")]
        [Min(0f)] public float dryTime = 6f;
        [Tooltip("Поворачивается не быстрее, градусов в секунду (0 — как все): водолаза можно обежать")]
        [Min(0f)] public float turnSpeed;
        [Tooltip("Скафандр: какая доля пули проходит спереди (0 — скафандра нет)")]
        [Range(0f, 1f)] public float suitFront;
        [Tooltip("Прочность баллона на спине: пробили — взрыв (0 — баллона нет)")]
        [Min(0f)] public float tank;

        [Header("Босс")]
        [Tooltip("Только у боссов: во сколько раз он жёстче и какие у него новые удары (Data/Bosses). Пусто — без изменений")]
        public BossDifficulty bossDifficulty;

        [Header("Скорость (м/с; герой бегает 5)")]
        public float wanderSpeed = 1.2f;
        public float investigateSpeed = 2.2f;
        public float chaseSpeed = 3.6f;

        [Header("Чувства")]
        public float sightDistance = 12f;
        [Tooltip("Полный угол обзора")]
        public float sightAngle = 120f;
        [Tooltip("1 = слышит выстрел ровно в его радиусе шума")]
        public float hearingMultiplier = 1f;

        [Header("Атака")]
        public ZombieAttackKind attackKind = ZombieAttackKind.Melee;
        [Tooltip("Ближний бой: дистанция удара. Дальний: дистанция плевка")]
        public float attackRange = 1.6f;
        public float attackDamage = 15f;
        [Tooltip("Секунд между атаками")]
        public float attackCooldown = 1.2f;
        [Tooltip("Замах: столько секунд от начала удара до урона. Успел отойти — промах. 0 — бьёт сразу")]
        [Min(0f)] public float attackWindup;
        [Tooltip("Только для дальней атаки: скорость снаряда")]
        public float projectileSpeed = 12f;
        [Tooltip("Удар поджигает героя: урон огнём в секунду (0 — нет)")]
        [Min(0f)] public float burnOnHitDps;
        [Min(0f)] public float burnOnHitDuration;

        [Header("Лут")]
        public LootTable lootTable;
        [Range(0f, 1f)] public float dropChance = 0.5f;
        [Tooltip("Опыт герою за убийство (засчитывается при выходе из рейда)")]
        [Min(0)] public int xpReward = 5;

        [Header("Спавн")]
        [Tooltip("Насколько часто появляется относительно других типов")]
        [Min(0f)] public float spawnWeight = 1f;

        [Header("Вид (прототип)")]
        public Color bodyColor = new Color(0.45f, 0.58f, 0.38f);
        public Color armColor = new Color(0.30f, 0.36f, 0.26f);
        [Tooltip("Размер относительно обычного зомби")]
        [Min(0.3f)] public float scale = 1f;
        [Tooltip("3D-модель (пусто — «кубики»). Меню Survival Life → Models → Setup Skins")]
        public SurvivalLife.Visual.CharacterSkin skin;
        [Tooltip("Другие виды того же типа (модели <id>_2.fbx, <id>_3.fbx…). Каждый зомби при появлении берёт случайный " +
                 "из skin и этого списка. Setup Skins заполняет сам")]
        public SurvivalLife.Visual.CharacterSkin[] skinVariants = new SurvivalLife.Visual.CharacterSkin[0];
        [Tooltip("Свои модели на отдельных локациях (Больница — медсёстры вместо обычных ходоков). Там они заменяют " +
                 "skin и skinVariants. Setup Skins заполняет сам (ModelsMenu.LocationVariant)")]
        public LocationSkins[] locationSkins = new LocationSkins[0];
        [Tooltip("Цвет крови (попадания, смерть): красная — обычная, зелёная — Матка, личинки, Плевун; тёмная — обугленные")]
        public Color bloodColor = new Color(0.58f, 0.04f, 0.04f);

        /// <summary>Модели этого зомби на одной локации.</summary>
        [System.Serializable]
        public class LocationSkins
        {
            [Tooltip("id локации (Data/Locations): hospital")]
            public string locationId;
            public SurvivalLife.Visual.CharacterSkin[] skins = new SurvivalLife.Visual.CharacterSkin[0];
        }

        /// <summary>
        /// Случайный вид: на локации со своими моделями (<see cref="locationSkins"/>) — одна из них; иначе skin или
        /// один из skinVariants (пустые пропускаются); null — моделей нет.
        /// </summary>
        public SurvivalLife.Visual.CharacterSkin PickSkin(string locationId = null)
        {
            var all = new System.Collections.Generic.List<SurvivalLife.Visual.CharacterSkin>();
            if (!string.IsNullOrEmpty(locationId) && locationSkins != null)
            {
                foreach (LocationSkins entry in locationSkins)
                {
                    if (entry == null || entry.locationId != locationId || entry.skins == null)
                    {
                        continue;
                    }
                    foreach (SurvivalLife.Visual.CharacterSkin s in entry.skins)
                    {
                        if (s != null)
                        {
                            all.Add(s);
                        }
                    }
                }
                if (all.Count > 0)
                {
                    return all[Random.Range(0, all.Count)];
                }
            }
            if (skin != null)
            {
                all.Add(skin);
            }
            if (skinVariants != null)
            {
                foreach (SurvivalLife.Visual.CharacterSkin s in skinVariants)
                {
                    if (s != null)
                    {
                        all.Add(s);
                    }
                }
            }
            return all.Count == 0 ? null : all[Random.Range(0, all.Count)];
        }

        /// <summary>Цвет крови для эффектов; null — обычная красная (эффекты как в префабе).</summary>
        public Color? BloodTint =>
            Mathf.Abs(bloodColor.r - 0.58f) < 0.02f && Mathf.Abs(bloodColor.g - 0.04f) < 0.02f &&
            Mathf.Abs(bloodColor.b - 0.04f) < 0.02f
                ? (Color?)null
                : bloodColor;

        /// <summary>Цвет крови по id типа (для генераторов новых ассетов).</summary>
        public static Color BloodColorFor(string zombieId)
        {
            switch (zombieId)
            {
                case "spitter":
                case "larva":
                case "boss_matriarch":
                    return new Color(0.35f, 0.62f, 0.08f);
                case "charred":
                case "boss_pyro":
                    return new Color(0.16f, 0.07f, 0.05f);
                default:
                    return new Color(0.58f, 0.04f, 0.04f);
            }
        }
    }
}
