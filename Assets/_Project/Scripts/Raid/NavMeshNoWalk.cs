using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Метка для запекания NavMesh (<see cref="RuntimeNavMeshBaker"/>): этот объект и его дети — «не для ходьбы».
    /// Кислотные бассейны Очистных: зомби обходят, герой зайти может (жжёт).
    /// </summary>
    public class NavMeshNoWalk : MonoBehaviour
    {
    }
}
