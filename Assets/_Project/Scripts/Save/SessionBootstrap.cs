using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Кладётся в каждую сцену: передаёт GameSession базу предметов (нужна для загрузки сохранения).
    /// Запускается раньше всех остальных скриптов.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class SessionBootstrap : MonoBehaviour
    {
        [SerializeField] private ItemDatabase itemDatabase;

        private void Awake()
        {
            GameSession.Instance.Initialize(itemDatabase);
        }

#if UNITY_EDITOR
        /// <summary>Для генераторов сцен в редакторе.</summary>
        public void SetDatabaseInEditor(ItemDatabase database)
        {
            itemDatabase = database;
        }
#endif
    }
}
