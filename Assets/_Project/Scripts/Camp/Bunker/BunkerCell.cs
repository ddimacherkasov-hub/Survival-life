using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Клетка бункера: порода, раскопка, пустая комната или комната с делом. Место — <c>room_&lt;этаж&gt;_&lt;место&gt;</c>, места 1–6 слева
    /// направо, между третьим и четвёртым лифт. Эти имена пойдут в сохранение, не менять.
    /// </summary>
    [Serializable]
    public class BunkerCell
    {
        public int floor = 1, place = 1;
        [Tooltip("Что построено; пусто — голая комната")]
        public string kind = "";
        [Min(1)] public int level = 1;
        [Tooltip("Сколько выкопано: 0 — порода, 1 — комната готова")]
        [Range(0f, 1f)] public float dug = 1f;

        [Tooltip("Сколько еды или воды накопилось и до какого момента это посчитано (DateTime.UtcNow.Ticks; 0 — ещё не начинали)")]
        public float stored;
        public long sinceUtcTicks;

        public string Id => "room_" + floor + "_" + place;
        public bool Open => dug >= 1f;
        public bool Digging => dug > 0f && dug < 1f;
        public bool Rock => dug <= 0f;
        public string Look => string.IsNullOrEmpty(kind) ? "empty" : kind;

        public BunkerCell Copy() => (BunkerCell)MemberwiseClone();
    }

    /// <summary>Размеры бункера, метры. По ним построены готовые комнаты: поменял — собери комнаты заново.</summary>
    public static class BunkerSize
    {
        public const int Floors = 5, Places = 6;
        public const float RoomW = 8f, RoomH = 3.5f, RoomD = 4.6f, Wall = 0.5f, Slab = 0.7f, LiftHalf = 1.5f, DoorH = 2.45f, DoorZ = 2f;
        public const float Storey = RoomH + Slab, Step = RoomW + Wall, Half = RoomW * 0.5f;
        /// <summary>От лифта до внешнего края крайней комнаты вместе со стеной.</summary>
        public const float Reach = LiftHalf + Wall + Places / 2 * Step;

        /// <summary>Середина комнаты.</summary>
        public static float X(int place) => place <= Places / 2 ? -(LiftHalf + Wall + Half + (Places / 2 - place) * Step) : LiftHalf + Wall + Half + (place - Places / 2 - 1) * Step;
        /// <summary>Пол этажа.</summary>
        public static float Y(int floor) => -floor * Storey;
        /// <summary>Левый край стены номер side (0–7) между местами: 3 и 4 — стены шахты.</summary>
        public static float WallX(int side) => side <= Places / 2 - 1 ? X(side + 1) - Half - Wall : side == Places / 2 ? -LiftHalf - Wall : side == Places / 2 + 1 ? LiftHalf : X(side - 1) + Half;
        /// <summary>Места слева и справа от стены: 0 — шахта, −1 — край бункера.</summary>
        public static int LeftOf(int side) => side == 0 ? -1 : side <= Places / 2 ? side : side == Places / 2 + 1 ? 0 : side - 1;
        public static int RightOf(int side) => side < Places / 2 ? side + 1 : side == Places / 2 ? 0 : side <= Places ? side : -1;
    }
}
