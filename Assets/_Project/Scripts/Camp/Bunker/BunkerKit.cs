using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Из чего собран бункер: готовые комнаты по видам и уровням, материалы и вещи раскопок. Собирает Survival Life → Bunker → Build Rooms.
    /// </summary>
    public class BunkerKit : ScriptableObject
    {
        [Serializable]
        public class Room
        {
            public string kind;
            public int level = 1;
            public BunkerRoomView prefab;
        }

        public List<Room> rooms = new List<Room>();
        public Material rock, concrete, plain;
        [Tooltip("Обломки у забоя и тележка для породы")]
        public GameObject rubble, cart;
        [Tooltip("Кирка: начало — верх рукояти")]
        public Mesh pick;
        [Tooltip("Прозрачный, цвет из вершин: пыль")]
        public Material dust;

        /// <summary>Вид комнаты этого уровня; своего нет — ближайший ниже.</summary>
        public BunkerRoomView Find(string kind, int level)
        {
            Room best = null;
            foreach (Room room in rooms)
            {
                if (room.kind == kind && room.level <= Mathf.Max(1, level) && (best == null || room.level > best.level))
                {
                    best = room;
                }
            }
            return best?.prefab;
        }
    }
}
