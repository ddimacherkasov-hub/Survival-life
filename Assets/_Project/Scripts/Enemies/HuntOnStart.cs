using System.Collections;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>Только что появился и сразу бежит к герою (волна на шум, охранники по тревоге). Встал на сетку — и компонент больше не нужен.</summary>
    public class HuntOnStart : MonoBehaviour
    {
        public float Seconds { get; set; } = 40f;

        private IEnumerator Start()
        {
            yield return null; // ZombieAI сначала встаёт на дорогу в своём Start
            if (TryGetComponent(out ZombieAI zombie))
            {
                zombie.HuntPlayer(Seconds);
            }
            Destroy(this);
        }
    }
}
