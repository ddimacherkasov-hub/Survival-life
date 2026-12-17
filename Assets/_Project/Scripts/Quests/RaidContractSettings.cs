using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Заказы на рейд (этап 8.5): как часто приходят. Шаблоны — задания с флагом raidContract в базе заданий
    /// (срок — их expireHours). Часы — реального времени. Меню Survival Life → Create Default Quests.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Raid Contract Settings", fileName = "RaidContractSettings")]
    public class RaidContractSettings : ScriptableObject
    {
        [Tooltip("Первый заказ — через столько после того, как заказы открылись (по цепочке заданий)")]
        [Min(0f)] public float firstHours = 0.5f;
        [Min(0.1f)] public float minIntervalHours = 3f;
        [Min(0.1f)] public float maxIntervalHours = 6f;
        [Tooltip("Больше заказов одновременно не бывает")]
        [Min(1)] public int maxActive = 2;
    }
}
