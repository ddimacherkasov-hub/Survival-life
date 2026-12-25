using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Насколько жёстче босс, чем задано в сцене и в <see cref="ZombieData"/> (Data/Bosses/BD_*.asset, ссылка — ZombieData.bossDifficulty).
    /// Сцены пересоздавать не нужно: числа умножаются при запуске. Вернуть прежнего босса — снять галочку <see cref="enabled"/>.
    /// Новые удары каждый босс берёт отсюда же: 0 — удара нет.
    /// </summary>
    [CreateAssetMenu(fileName = "BD_NewBoss", menuName = "Survival Life/Boss Difficulty")]
    public class BossDifficulty : ScriptableObject
    {
        [Tooltip("Снять — босс дерётся как до 25.12.2026")]
        public bool enabled = true;

        [Header("Множители")]
        [Tooltip("Здоровье: ZombieData.maxHealth × это")]
        [Min(0.1f)] public float health = 1f;
        [Tooltip("Весь урон босса, вместе с огнём и кислотой на земле")]
        [Min(0f)] public float damage = 1f;
        [Tooltip("Скорость ходьбы")]
        [Min(0.1f)] public float speed = 1f;
        [Tooltip("Перезарядка ударов: 0.85 — бьёт чаще на 15%")]
        [Range(0.3f, 2f)] public float cooldown = 1f;
        [Tooltip("Ярость начинается при этой доле здоровья (0 — как в сцене)")]
        [Range(0f, 1f)] public float enrageAt;

        [Header("Прицел")]
        [Tooltip("Второй снаряд летит туда, куда герой бежит: 1 — точно на опережение, 0 — без опережения. " +
                 "Красный круг виден заранее, спасает смена направления")]
        [Range(0f, 1f)] public float lead;

        [Header("Больше того же")]
        [Tooltip("Лишние снаряды: обломки, плевки, лужи, коробки, гранаты")]
        [Min(0)] public int extraShots;
        [Tooltip("Лишние помощники за раз (и столько же к пределу живых)")]
        [Min(0)] public int extraMinions;

        [Header("Новый удар")]
        [Tooltip("Повторы подряд: рывок Мясника. В ярости на один больше")]
        [Min(0)] public int comboRepeats;
        [Tooltip("Предупреждение перед повтором, с: второй топот, рывок, волна, веер")]
        [Min(0.2f)] public float comboWindup = 0.9f;
        [Tooltip("Второй топот и вторая волна: радиус × это (0 — второго нет). Только в ярости")]
        [Min(0f)] public float comboRadius;
        [Tooltip("Удар по линии (визг Крикуна, огненная дорога Пиромана): раз в столько секунд, 0 — нет")]
        [Min(0f)] public float lineCooldown;
        [Min(0.2f)] public float lineWindup = 1f;
        [Min(1f)] public float lineLength = 18f;
        [Min(0.5f)] public float lineWidth = 2.6f;
        [Tooltip("Урон линии (на общий множитель не умножается)")]
        [Min(0f)] public float lineDamage = 15f;

        [Header("Серия ударов")]
        [Tooltip("Удары с неба один за другим, раз в столько секунд (0 — нет). Половина — под ноги, половина — туда, куда герой бежит: " +
                 "спасает только бег со сменой направления")]
        [Min(0f)] public float barrageCooldown;
        [Tooltip("Ударов в серии (в бешенстве на два больше)")]
        [Min(0)] public int barrageShots;
        [Tooltip("Секунд между ударами")]
        [Min(0.1f)] public float barrageInterval = 0.4f;
        [Tooltip("Сколько секунд красный круг виден до удара")]
        [Min(0.3f)] public float barrageFlight = 1.1f;
        [Min(0.5f)] public float barrageRadius = 2.2f;
        [Tooltip("Урон одного удара (на общий множитель не умножается)")]
        [Min(0f)] public float barrageDamage;

        [Header("Бешенство — третья фаза")]
        [Tooltip("При этой доле здоровья (0 — нет): бьёт ещё чаще, серии длиннее")]
        [Range(0f, 1f)] public float frenzyAt;
        [Tooltip("Перезарядка ударов в бешенстве, сверх ярости")]
        [Range(0.3f, 1f)] public float frenzyCooldown = 0.8f;
        [Tooltip("Второй топот, вторая волна, второй веер — с начала боя, а не только в ярости")]
        public bool comboFromStart;

        [Header("Патроны в бою — только когда у героя кончаются")]
        [Tooltip("Из босса выпадает горсть, когда всеми патронами героя (магазины и подсумок, все стволы с собой) " +
                 "можно нанести меньше урона, чем здесь: 250 — это 10 пистолетных")]
        [Min(0f)] public float ammoLow = 250f;
        [Tooltip("На какую долю всего здоровья босса хватит одной горсти, если четверть уйдёт мимо (0 — не падает)")]
        [Range(0f, 1f)] public float ammoShare = 0.1f;
        [Tooltip("Не чаще, чем раз в столько секунд")]
        [Min(0f)] public float ammoPause = 10f;

        [Header("Банда (только Сорванец)")]
        [Tooltip("Начался бой — поднимает рейдеров не дальше стольких метров от себя (0 — весь лагерь)")]
        [Min(0f)] public float alertRadius;
        [Tooltip("Пока с героем дерётся охрана лагеря, подкрепления живых не больше стольких (0 — как обычно)")]
        [Min(0)] public int guardedReinforcements;
    }
}
