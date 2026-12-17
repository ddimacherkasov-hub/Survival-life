using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Какая это локация (id из Data/Locations). Ставит генератор рейда — для счётчиков заданий.</summary>
    public class RaidLocation : MonoBehaviour
    {
        [SerializeField] private string locationId;

        public string LocationId => locationId;
    }
}
