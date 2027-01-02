using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Готовая комната бункера: стены, обстановка, свет и места для людей. Боковые стены отдельно: к породе проём закрыт
    /// (<see cref="SetSide"/>), к соседу открыт, а у объединённых комнат стены нет совсем и пол идёт без шва.
    /// </summary>
    public class BunkerRoomView : MonoBehaviour
    {
        [Tooltip("Ключ таблички")]
        public string title;
        [Tooltip("Стена с проёмом и заглушка проёма: слева и справа")]
        public GameObject leftWall, rightWall, leftPlug, rightPlug;
        [Tooltip("Пол, потолок и задняя стена: отдельная, объединена слева, справа, с обеих сторон")]
        public GameObject[] shells = new GameObject[0];
        [Tooltip("Места внутри комнаты, от её середины")]
        public List<BunkerSpot> spots = new List<BunkerSpot>();

        private int joins; // 1 — слева, 2 — справа

        public void SetSide(bool right, bool door, bool joined)
        {
            (right ? rightPlug : leftPlug).SetActive(!door && !joined);
            (right ? rightWall : leftWall).SetActive(!joined);
            int mask = right ? 2 : 1;
            joins = joined ? joins | mask : joins & ~mask;
            for (int i = 0; i < shells.Length; i++)
            {
                shells[i].SetActive(i == joins);
            }
        }
    }
}
