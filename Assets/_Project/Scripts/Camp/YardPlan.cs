using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Двор базы: по нему постройки ставят и двигают свободно, лишь бы между ними оставался проход.
    /// Числа — в Resources/YardPlan.asset; место двора, занятые углы и прежние участки пишет туда генератор сцены базы.
    /// </summary>
    [CreateAssetMenu(fileName = "YardPlan", menuName = "Survival Life/Yard Plan")]
    public class YardPlan : ScriptableObject
    {
        /// <summary>Место, где строить нельзя: въезд, пост охраны, могила.</summary>
        [Serializable]
        public class Block
        {
            public Rect rect;
            [Tooltip("Почему нельзя (ключ текста)")]
            public string reasonKey;
        }

        /// <summary>Прежний участок (до свободной расстановки): по его id старое сохранение знает, где стоит постройка.</summary>
        [Serializable]
        public class Place
        {
            [Tooltip("id из сохранений — не менять!")]
            public string id;
            public Vector2 position;
            [Tooltip("Что тут стоит с начала новой игры. Пусто — ничего")]
            public BuildingData start;
        }

        [Tooltip("Шаг сетки, м")]
        [Min(0.25f)] public float step = 0.5f;
        [Tooltip("Проход между постройками, м. Меньше метра герой и жители могут не пройти")]
        [Min(0f)] public float passage = 1f;
        [Tooltip("Сколько построек можно поставить во дворе при Доме 1, 2, 3 уровня (Дом, Склад и грузовик не в счёт). " +
                 "0 или нет строки — без предела")]
        public List<int> buildingsAtHome = new List<int> { 7 };

        [Header("Сколько места занимает постройка, м")]
        public Vector2 small = new Vector2(4f, 4f);
        public Vector2 large = new Vector2(8f, 6f);
        public Vector2 garage = new Vector2(7f, 3.6f);

        [Header("Пишет генератор сцены базы")]
        [Tooltip("Где можно строить (X, Z)")]
        public Rect area = new Rect(-19f, -19f, 38f, 38f);
        public List<Block> blocks = new List<Block>();
        public List<Place> places = new List<Place>();
        [Tooltip("Сетка и цветные зоны на земле, цвет — из вершин")]
        public Material overlay;

        public static bool IsYard(LotSize size) => size == LotSize.Small || size == LotSize.Large || size == LotSize.Garage;

        public Vector2 SizeOf(LotSize size) => size == LotSize.Large ? large : size == LotSize.Garage ? garage : small;

        public Rect RectAt(LotSize size, Vector2 center)
        {
            Vector2 full = SizeOf(size);
            return new Rect(center - full * 0.5f, full);
        }

        public Vector2 Snap(Vector2 point) => new Vector2(Mathf.Round(point.x / step) * step, Mathf.Round(point.y / step) * step);

        public Place FindPlace(string id) => places.Find(p => p.id == id);

        /// <summary>Сколько построек вмещает двор при Доме этого уровня; int.MaxValue — без предела.</summary>
        public int LimitAt(int homeLevel)
        {
            int index = homeLevel - 1;
            int limit = index >= 0 && index < buildingsAtHome.Count ? buildingsAtHome[index] : 0;
            return limit > 0 ? limit : int.MaxValue;
        }

        public static Rect Grow(Rect rect, float by) => new Rect(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);

        /// <summary>Перекрываются ли прямоугольники (касание краями — нет).</summary>
        public static bool Overlap(Rect a, Rect b)
        {
            const float touch = 0.01f;
            return a.xMin < b.xMax - touch && b.xMin < a.xMax - touch && a.yMin < b.yMax - touch && b.yMin < a.yMax - touch;
        }
    }
}
