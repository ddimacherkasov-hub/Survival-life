using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Тестовое снаряжение у старта локации — только когда сцену открыли напрямую в редакторе.
    /// Пришли с базы со сборами (есть pendingLoadout) — исчезает. Работает раньше Inventory,
    /// который забирает сборы.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class DevTestLoot : MonoBehaviour
    {
        private void Awake()
        {
            if (GameSession.Instance.HasPendingLoadout)
            {
                Destroy(gameObject);
            }
        }
    }
}
