using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Броневик: модель, картинки кнопок и как он едет. Resources/ApcCall.asset, собирает Survival Life → Raid → Build Seven Names. Сколько его ждать — в LastingGifts.asset.</summary>
    public class ApcSettings : ScriptableObject
    {
        public const string ResourcePath = "ApcCall";

        public Sprite icon;
        [Tooltip("Общая кнопка «Вызов», когда вызовов два и больше")]
        public Sprite callsIcon;
        [Tooltip("Модель с отдельными колёсами: Survival Life → Models → Build Company Truck")]
        public GameObject apc;
        [Tooltip("Дойл: стоит у броневика за воротами фермы")]
        public Visual.CharacterSkin doyle;
        [Tooltip("Скорость на последних метрах, м/с")]
        [Min(1f)] public float pace = 6f;
        [Tooltip("Мотор слышен издалека: зомби идут к месту, куда он едет")]
        [Min(0f)] public float noise = 24f;
        [Min(0.5f)] public float noiseEvery = 3f;
        [Tooltip("Круг посадки и сколько в нём стоять")]
        [Min(4f)] public float circle = 5.6f;
        [Min(0.5f)] public float boardSeconds = 3f;
        [Tooltip("Ближе этого идёт бой с боссом — не приедет")]
        [Min(10f)] public float bossNear = 60f;
    }
}
