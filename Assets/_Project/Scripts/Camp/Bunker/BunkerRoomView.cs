using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Готовая комната бункера: стены, обстановка, свет и места для людей. Боковые стены отдельно: к породе проём закрыт
    /// (<see cref="SetSide"/>), к соседу открыт, а у объединённых комнат стены не будет совсем.
    /// </summary>
    public class BunkerRoomView : MonoBehaviour
    {
        [Tooltip("Ключ таблички")]
        public string title;
        [Tooltip("Стена с проёмом и заглушка проёма: слева и справа")]
        public GameObject leftWall, rightWall, leftPlug, rightPlug;
        [Tooltip("Места внутри комнаты, от её середины")]
        public List<BunkerSpot> spots = new List<BunkerSpot>();

        public void SetSide(bool right, bool door)
        {
            GameObject plug = right ? rightPlug : leftPlug;
            plug.SetActive(!door);
        }
    }
}
