using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Список всех построек игры (поиск по id для сохранений).
    /// Обновляется меню Survival Life → Refresh Building Database.
    /// </summary>
    [CreateAssetMenu(fileName = "BuildingDatabase", menuName = "Survival Life/Building Database")]
    public class BuildingDatabase : ScriptableObject
    {
        [SerializeField] private List<BuildingData> buildings = new List<BuildingData>();

        private Dictionary<string, BuildingData> byId;

        public IReadOnlyList<BuildingData> Buildings => buildings;

        public BuildingData GetById(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, BuildingData>();
                foreach (BuildingData b in buildings)
                {
                    if (b == null)
                    {
                        continue;
                    }
                    if (byId.ContainsKey(b.id))
                    {
                        Debug.LogError("[BuildingDatabase] Повторяющийся id постройки: " + b.id, b);
                        continue;
                    }
                    byId.Add(b.id, b);
                }
            }
            return id != null && byId.TryGetValue(id, out BuildingData data) ? data : null;
        }

        public void SetBuildings(IEnumerable<BuildingData> newBuildings)
        {
            buildings = new List<BuildingData>(newBuildings);
            byId = null;
        }

        private void OnValidate()
        {
            byId = null;
        }
    }
}
