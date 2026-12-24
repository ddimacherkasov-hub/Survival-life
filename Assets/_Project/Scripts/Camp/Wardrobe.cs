using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Узор ткани: канал картинки с узорами (_OutfitPattern).</summary>
    public enum ClothPattern
    {
        None,
        /// <summary>Клетка.</summary>
        Plaid,
        /// <summary>Полоски.</summary>
        Stripes,
        /// <summary>Камуфляж.</summary>
        Camo,
        /// <summary>Рукава другого цвета.</summary>
        Sleeves,
    }

    /// <summary>
    /// Одежда одной модели жителя: у каждого имени свои цвета, узоры и вещь (шляпа, каска, жилет, рюкзак, медсумка), чтобы
    /// люди с одной моделью не были двойниками. Только вид: выбирается по имени, в сохранение не пишется
    /// (<see cref="SurvivorLooks"/>). Ткань красит шейдер Studio по маске (_OUTFIT), своих текстур у нарядов нет.
    /// Ассеты — Data/Survivors/Wardrobes (Survival Life → Create Wardrobes).
    /// </summary>
    [CreateAssetMenu(fileName = "Wardrobe", menuName = "Survival Life/Wardrobe")]
    public class Wardrobe : ScriptableObject
    {
        /// <summary>Сколько частей одежды у модели — каналы маски.</summary>
        public const int Parts = 4;

        [Serializable]
        public class Cloth
        {
            [Tooltip("Выключено — как нарисовано на модели")]
            public bool dyed;
            public Color color = Color.white;
            public ClothPattern pattern;
            [Tooltip("Второй цвет узора")]
            public Color second = Color.white;
        }

        [Serializable]
        public class Outfit
        {
            [Tooltip("Имя из SurvivorSettings")]
            public string name;
            [Tooltip("Части одежды по порядку partNames")]
            public Cloth[] parts = new Cloth[Parts];
            [Tooltip("Вещь: имя меша в things (Hat, Helmet, Vest, Backpack, Bag); пусто — без вещи")]
            public string thing;
            [Tooltip("Цвет вещи")]
            public Cloth thingCloth = new Cloth();
        }

        [Tooltip("Что это за части — подсказка для настройки")]
        public string[] partNames = new string[Parts];
        [Tooltip("Обычный материал модели, вместо него ставится cloth")]
        public Material plain;
        [Tooltip("Материал с масками одежды")]
        public Material cloth;
        [Tooltip("Модель с вещами: тот же скелет, что у жителя")]
        public GameObject things;
        public Material thingsMaterial;
        public List<Outfit> outfits = new List<Outfit>();

        /// <summary>Наряд по имени; незнакомое имя — любой, но всегда один и тот же. null — нарядов нет.</summary>
        public Outfit OutfitFor(string name, int hash)
        {
            Outfit own = outfits.Find(o => o.name == name);
            return own ?? (outfits.Count > 0 ? outfits[hash % outfits.Count] : null);
        }
    }
}
