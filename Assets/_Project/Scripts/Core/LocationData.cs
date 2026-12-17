using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Локация для рейда (выбор на экране сборов): сцена, что нужно для открытия, кто босс и какую деталь радио он охраняет.
    /// Создаётся меню Survival Life → Create Default Locations (существующие не трогает).
    /// Раскладка самой карты — в генераторе рейда (сторона рейда), здесь — только то, что нужно базе.
    /// </summary>
    [CreateAssetMenu(fileName = "L_NewLocation", menuName = "Survival Life/Location")]
    public class LocationData : ScriptableObject
    {
        [Tooltip("Уникальный id латиницей. Идёт в сохранение (выбранная локация) — не менять!")]
        public string id = "new_location";
        [Tooltip("Только для редактора и логов")]
        public string devName = "Новая локация";

        [Header("Локализация")]
        public string nameKey = "location.new_location.name";
        public string descriptionKey = "location.new_location.desc";
        [Tooltip("Ключ имени босса (пусто — без босса)")]
        public string bossNameKey;

        [Header("Свойства")]
        [Tooltip("Порядок в списке и по сложности (0 — окрестности фермы)")]
        public int order;
        [Tooltip("Имя сцены рейда (должна быть в Build Settings). Пусто — локация ещё в разработке")]
        public string sceneName;
        [Tooltip("Деталь радио, которую надо установить в радиовышку, чтобы открыть локацию. Пусто — открыта сразу")]
        public ItemData requiredRadioPart;
        [Tooltip("Деталь радио, которую охраняет босс (для подсказок; шанс выпадения — у босса)")]
        public ItemData radioPartReward;

        /// <summary>Сцена есть и добавлена в Build Settings — можно загрузить.</summary>
        public bool HasScene => !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(id))
            {
                id = id.Trim().ToLowerInvariant().Replace(' ', '_');
            }
        }
    }
}
