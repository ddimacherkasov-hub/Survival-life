using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Ракетница Элиаса: какой ящик она зовёт и как горит. Resources/FlareGun.asset, собирает Survival Life → Flood → Build City List.</summary>
    public class FlareGunSettings : ScriptableObject
    {
        public const string ResourcePath = "FlareGun";

        [Tooltip("Сброс по ракете: тот же ящик, что у обычного события, но ближе и зомби больше")]
        public SupplyDropEvent drop;
        public Sprite icon;
        [Tooltip("Огонёк со светом и дымом")]
        public GameObject flare;
        [Tooltip("Докуда взлетает над героем, м. Выше — уйдёт за край экрана")]
        [Min(3f)] public float height = 5f;
        [Min(0.2f)] public float riseSeconds = 0.9f;
        [Tooltip("Сколько горит")]
        [Min(1f)] public float burnSeconds = 14f;
        [Tooltip("Насколько далеко слышен выстрел, м")]
        [Min(0f)] public float noise = 40f;
    }
}
