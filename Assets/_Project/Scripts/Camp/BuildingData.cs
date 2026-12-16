using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    public enum BuildingCategory
    {
        Living,
        Storage,
        Production,
        Utility,
        Defense,
        Special,
    }

    /// <summary>Тип участка на базе. Постройка ставится только на участок своего типа.</summary>
    public enum LotSize
    {
        Small,
        Large,
        /// <summary>Место у ограды — для частокола и турелей.</summary>
        Perimeter,
    }

    /// <summary>Требование: постройка X должна быть уровня не ниже N.</summary>
    [Serializable]
    public class BuildingRequirement
    {
        public BuildingData building;
        [Min(1)] public int level = 1;
    }

    /// <summary>Один уровень постройки: цена, время, что даёт.</summary>
    [Serializable]
    public class BuildingLevel
    {
        [Tooltip("Цена в ресурсах со склада")]
        public List<ItemStack> cost = new List<ItemStack>();
        [Tooltip("Время постройки/улучшения в секундах")]
        [Min(0)] public float buildTimeSeconds = 30f;

        [Header("Эффекты уровня")]
        [Tooltip("Сколько добавляет к вместимости склада (в штуках предметов)")]
        [Min(0)] public int storageCapacity;
        [Tooltip("Что производит (еда, вода...). Пусто — ничего")]
        public ItemData producedItem;
        [Tooltip("Сколько штук в час")]
        [Min(0)] public float producedPerHour;
        [Tooltip("Сколько продукции копится в постройке до сбора (дальше производство стоит)")]
        [Min(0)] public int productionCapacity;
        [Tooltip("Места для выживших (кровати / рабочие места) — пригодится на этапе 3")]
        [Min(0)] public int survivorSlots;
        [Tooltip("Прочность для обороны (стены, турели) — пригодится на этапе 6")]
        [Min(0)] public float defenseHealth;
    }

    /// <summary>
    /// Описание постройки лагеря со всеми уровнями.
    /// Создаётся через Assets → Create → Survival Life → Building или меню Survival Life → Create Default Buildings.
    /// </summary>
    [CreateAssetMenu(fileName = "B_NewBuilding", menuName = "Survival Life/Building")]
    public class BuildingData : ScriptableObject
    {
        [Tooltip("Уникальный id латиницей. Используется в сохранениях — после релиза не менять!")]
        public string id = "new_building";
        [Tooltip("Только для редактора и логов")]
        public string devName = "Новая постройка";

        [Header("Локализация")]
        public string nameKey = "building.new_building.name";
        public string descriptionKey = "building.new_building.desc";

        [Header("Свойства")]
        public BuildingCategory category = BuildingCategory.Utility;
        [Tooltip("На каком участке можно ставить")]
        public LotSize lotSize = LotSize.Small;
        [Tooltip("Сколько таких построек можно иметь")]
        [Min(1)] public int maxCount = 1;
        [Tooltip("Есть на ферме с самого начала (уровень 1 без постройки)")]
        public bool builtAtStart;

        [Header("Требования для первой постройки")]
        public List<BuildingRequirement> requirements = new List<BuildingRequirement>();

        [Header("Уровни (элемент 0 = уровень 1)")]
        public List<BuildingLevel> levels = new List<BuildingLevel>();

        [Header("Внешний вид (прототип)")]
        public Color prototypeColor = Color.gray;
        [Tooltip("Высота коробки-заглушки")]
        public float prototypeHeight = 2f;

        public int MaxLevel => levels.Count;

        /// <summary>Данные уровня (1..MaxLevel), иначе null.</summary>
        public BuildingLevel GetLevel(int level)
        {
            return level >= 1 && level <= levels.Count ? levels[level - 1] : null;
        }

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(id))
            {
                id = id.Trim().ToLowerInvariant().Replace(' ', '_');
            }
        }
    }
}
