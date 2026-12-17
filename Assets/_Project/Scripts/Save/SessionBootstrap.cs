using SurvivalLife.Core;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Кладётся в каждую сцену: передаёт GameSession базу предметов (нужна для загрузки сохранения)
    /// и, если задана, базу локаций (нужна базе: выбор локации, радиовышка).
    /// Запускается раньше всех остальных скриптов.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class SessionBootstrap : MonoBehaviour
    {
        [SerializeField] private ItemDatabase itemDatabase;
        [Tooltip("Необязательно: база локаций (на сцене базы). Пусто — остаётся та, что уже есть у GameSession")]
        [SerializeField] private LocationDatabase locationDatabase;

        private void Awake()
        {
            GameSession.Instance.Initialize(itemDatabase, locationDatabase);
        }

#if UNITY_EDITOR
        /// <summary>Для генераторов сцен в редакторе.</summary>
        public void SetDatabaseInEditor(ItemDatabase database)
        {
            itemDatabase = database;
        }

        public void SetLocationsInEditor(LocationDatabase database)
        {
            locationDatabase = database;
        }
#endif
    }
}
