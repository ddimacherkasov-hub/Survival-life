using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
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
        [Tooltip("Какие одинаковые комнаты рядом объединяются")]
        public List<string> merging = new List<string>();
        public Material rock, concrete, plain;
        [Tooltip("Обломки у забоя и тележка для породы")]
        public GameObject rubble, cart;
        [Tooltip("Кирка: начало — верх рукояти")]
        public Mesh pick;
        [Tooltip("Матрас: стелют на ночь тем, кому не хватило кровати")]
        public Mesh mat;
        [Tooltip("Прозрачный, цвет из вершин: пыль")]
        public Material dust;
        [Tooltip("Вспышка выстрела в тире")]
        public EffectBurst flash;

        /// <summary>Сколько уровней у комнаты.</summary>
        public int Levels(string kind)
        {
            int top = 0;
            foreach (Room room in rooms)
            {
                top = room.kind == kind ? Mathf.Max(top, room.level) : top;
            }
            return top;
        }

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
