using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Все локации по порядку. Собирается меню Survival Life → Create Default Locations.</summary>
    [CreateAssetMenu(fileName = "LocationDatabase", menuName = "Survival Life/Location Database")]
    public class LocationDatabase : ScriptableObject
    {
        [SerializeField] private List<LocationData> locations = new List<LocationData>();

        /// <summary>Локации по возрастанию order.</summary>
        public IReadOnlyList<LocationData> Locations => locations;

        public LocationData GetById(string id)
        {
            return string.IsNullOrEmpty(id) ? null : locations.Find(l => l != null && l.id == id);
        }

        public int IndexOf(LocationData location) => locations.IndexOf(location);

#if UNITY_EDITOR
        public void SetLocations(List<LocationData> list)
        {
            locations = list;
        }
#endif
    }
}
