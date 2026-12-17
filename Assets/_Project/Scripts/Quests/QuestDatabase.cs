using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>Все задания игры (этап 8). Создаётся меню Survival Life → Create Default Quests.</summary>
    [CreateAssetMenu(menuName = "Survival Life/Quest Database", fileName = "QuestDatabase")]
    public class QuestDatabase : ScriptableObject
    {
        [SerializeField] private List<QuestData> quests = new List<QuestData>();

        public IReadOnlyList<QuestData> Quests => quests;

        public QuestData GetById(string id) => quests.Find(q => q != null && q.id == id);

        public void SetQuests(List<QuestData> list)
        {
            quests = list;
        }
    }
}
