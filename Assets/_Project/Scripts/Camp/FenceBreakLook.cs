using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Как выглядит пролом в заборе базы (<see cref="FenceBreach"/>) на каждом уровне забора: что осталось стоять,
    /// обломки на земле и те же обломки по одному — они летят с забора на своё место.
    /// Собирает меню Survival Life → Models → Build Fence Breach (FenceBreachMenu) в Resources/FenceBreakLook.asset.
    /// </summary>
    public class FenceBreakLook : ScriptableObject
    {
        public const string ResourcePath = "FenceBreakLook";

        /// <summary>Доска в полёте: откуда (в заборе) и куда (на земле), в осях пролёта — X вдоль, Z наружу.</summary>
        [Serializable]
        public struct Piece
        {
            public Mesh mesh;
            public Vector3 from;
            public Quaternion fromRotation;
            public Vector3 to;
            public Quaternion toRotation;
        }

        [Serializable]
        public class Level
        {
            [Tooltip("Побитый пролёт: ещё держит, но доски перекосило")]
            public GameObject hurt;
            [Tooltip("Обломанный пролёт — встаёт на место целого")]
            public GameObject remains;
            [Tooltip("Доски, которые уже лежат")]
            public GameObject debris;
            public Piece[] pieces;
        }

        [Tooltip("По уровню забора: [0] — первый")]
        public Level[] levels = new Level[0];
        public Material material;
        [Tooltip("Мина за забором (Base/BaseMine)")]
        public GameObject mine;

        [Header("Поведение")]
        [Tooltip("Сколько летит доска (с): от и до")]
        public Vector2 flight = new Vector2(0.45f, 0.85f);
        [Tooltip("Высота дуги доски (м)")]
        public Vector2 arc = new Vector2(0.25f, 0.9f);
        [Tooltip("Проём ближе этого к постройке у ограды не делаем (м)")]
        public float clearance = 0.6f;
        [Tooltip("Секция потеряла такую долю прочности — выглядит побитой")]
        [Range(0f, 1f)] public float hurtFrom = 0.4f;
        [Tooltip("Нападающим дальше этого до готового пролома — проломят свой (м)")]
        public float attackerReach = 18f;
        [Tooltip("Сколько ударов по доскам выдержит пролёт, когда орда уже прорвалась")]
        public int blows = 3;
    }
}
