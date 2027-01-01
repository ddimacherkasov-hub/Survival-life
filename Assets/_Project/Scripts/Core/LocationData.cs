using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Локация для рейда (выбор на экране сборов): сцена, какую локацию надо пройти до неё, кто босс и какую деталь радио
    /// он охраняет. Что считается «пройдена» и «открыта» — <c>GameSession.IsLocationPassed / IsLocationUnlocked</c>.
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
        [Tooltip("id локации, которую надо пройти до этой: победить её босса, а если босса нет — вернуться живым. Пусто — открыта сразу")]
        public string requiredLocationId;
        [Tooltip("Ещё нужны все детали радио в вышке (Луна-парк: сигнал надо расшифровать)")]
        public bool requiresAllRadioParts;
        [Tooltip("Деталь радио, которую охраняет босс (для подсказок; шанс выпадения — у босса)")]
        public ItemData radioPartReward;

        [Tooltip("Только один раз: вернулся живым — локация закрыта насовсем (учебная ферма)")]
        public bool oneTime;

        [Tooltip("Пока не открыта — её нет в списке совсем (места после финала: не выдавать их раньше времени)")]
        public bool hiddenUntilOpen;

        [Tooltip("Уровней опасности I, II, III нет: бой один и сразу трудный, сила — в числах самого босса (Научный комплекс)")]
        public bool oneDanger;

        public bool HasBoss => !string.IsNullOrEmpty(bossNameKey);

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
