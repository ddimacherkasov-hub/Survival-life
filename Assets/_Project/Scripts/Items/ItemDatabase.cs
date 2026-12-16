using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Список всех предметов игры. Нужен, чтобы по id из сохранения найти предмет.
    /// Обновляется меню Survival Life → Refresh Item Database.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Survival Life/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] private List<ItemData> items = new List<ItemData>();

        private Dictionary<string, ItemData> byId;

        public IReadOnlyList<ItemData> Items => items;

        public ItemData GetById(string id)
        {
            if (byId == null)
            {
                BuildLookup();
            }
            return id != null && byId.TryGetValue(id, out ItemData item) ? item : null;
        }

        public void SetItems(IEnumerable<ItemData> newItems)
        {
            items = new List<ItemData>(newItems);
            byId = null;
        }

        private void BuildLookup()
        {
            byId = new Dictionary<string, ItemData>();
            foreach (ItemData item in items)
            {
                if (item == null)
                {
                    continue;
                }
                if (byId.ContainsKey(item.id))
                {
                    Debug.LogError("[ItemDatabase] Повторяющийся id предмета: " + item.id, item);
                    continue;
                }
                byId.Add(item.id, item);
            }
        }

        private void OnValidate()
        {
            byId = null;
        }
    }
}
