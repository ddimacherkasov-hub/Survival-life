using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>«Рейс домой»: картинка кнопки и тюк с добычей. Resources/HomeRun.asset, собирает Survival Life → Raid → Build Night Shift. Сколько ячеек увозят — в LastingGifts.asset.</summary>
    public class HomeRunSettings : ScriptableObject
    {
        public const string ResourcePath = "HomeRun";

        public Sprite icon;
        [Tooltip("Связанная добыча: ждёт машину там, где герой её оставил")]
        public GameObject bundle;
        [Tooltip("Отошёл на столько метров — тюк забрали")]
        [Min(5f)] public float pickedUpAt = 24f;
    }
}
