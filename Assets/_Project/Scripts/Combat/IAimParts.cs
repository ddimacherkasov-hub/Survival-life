using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// У цели есть отдельные части (головы Восьмого): целимся не в середину тела, а в нужную из них. Вешается рядом с <see cref="Health"/>,
    /// спрашивает <see cref="AimPicker"/>.
    /// </summary>
    public interface IAimParts
    {
        /// <summary>Куда стрелять сейчас.</summary>
        Vector3 AimPoint { get; }

        /// <summary>Игрок навёл сюда мышь: луч из камеры через прицел.</summary>
        void Point(Ray cursor);
    }
}
