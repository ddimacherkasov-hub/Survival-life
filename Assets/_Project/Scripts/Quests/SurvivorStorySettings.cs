using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Истории выживших (этап 8.4): как часто выжившие просят о чём-то (шаблоны просьб — задания с флагом
    /// survivorRequest в базе заданий) и ссорятся. Часы — реального времени. Меню Survival Life → Create Default Quests.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Survivor Story Settings", fileName = "SurvivorStorySettings")]
    public class SurvivorStorySettings : ScriptableObject
    {
        [Header("Просьбы")]
        [Tooltip("Первая просьба — через столько после появления первого выжившего")]
        [Min(0f)] public float firstRequestHours = 1f;
        [Min(0.1f)] public float requestMinHours = 4f;
        [Min(0.1f)] public float requestMaxHours = 8f;
        [Tooltip("Больше просьб одновременно не бывает")]
        [Min(1)] public int maxActiveRequests = 2;

        [Header("Ссоры (нужно хотя бы двое в лагере)")]
        [Min(0f)] public float firstConflictHours = 3f;
        [Min(0.1f)] public float conflictMinHours = 8f;
        [Min(0.1f)] public float conflictMaxHours = 14f;
        [Tooltip("Сколько ждут решения; не рассудил — обоим хуже (ignoreMood)")]
        [Min(0.1f)] public float conflictAnswerHours = 12f;
        [Tooltip("Настроение того, чью сторону принял")]
        [Min(0f)] public float winnerMood = 10f;
        [Tooltip("Настроение второго (минус)")]
        [Min(0f)] public float loserMood = 12f;
        [Tooltip("«Помирить»: обоим плюс, но стоит reconcileCost")]
        [Min(0f)] public float reconcileMood = 5f;
        public List<ItemStack> reconcileCost = new List<ItemStack>();
        [Tooltip("Не рассудил вовремя — обоим минус")]
        [Min(0f)] public float ignoreMood = 10f;
        [Tooltip("Поводы для ссор: тексты ui.conflict.topic.<id> ({0}, {1} — имена). id хранится в сохранении")]
        public List<string> conflictTopics = new List<string> { "food", "snoring", "work", "radio", "stove" };
    }
}
