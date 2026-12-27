using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Какая это локация (id из Data/Locations). Ставит генератор рейда — для счётчиков заданий.</summary>
    public class RaidLocation : MonoBehaviour
    {
        [SerializeField] private string locationId;

        [Tooltip("Во сколько раз чаще или реже обычного вещи падают с убитых здесь (ферма — реже)")]
        [Range(0f, 2f)] [SerializeField] private float dropShare = 1f;

        public string LocationId => locationId;

        /// <summary>Доля обычного шанса добычи с убитых на этой локации.</summary>
        public static float DropShare()
        {
            RaidLocation here = FindAnyObjectByType<RaidLocation>();
            return here != null ? here.dropShare : 1f;
        }
    }
}
