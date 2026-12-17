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
        [Tooltip("Места для выживших: у жилья (категория Living) — кровати, у остальных — рабочие места " +
                 "(работают только там, где есть производство или крафт). У жилья с интерьером кровати — из мебели, " +
                 "а это число — сколько кроватей ставится бесплатно, когда интерьер появляется (новая игра, старое сохранение)")]
        [Min(0)] public int survivorSlots;
        [Header("Интерьер (Дом): сетка в клетках, 0 — нет интерьера")]
        [Min(0)] public int interiorWidth;
        [Min(0)] public int interiorHeight;
        [Header("Оборона (этап 6, ночные атаки)")]
        [Tooltip("Прочность (частокол, турели): принимает удар орды; 0 — не повреждается")]
        [Min(0)] public float defenseHealth;
        [Tooltip("Огневая мощь в ночном бою (турели)")]
        [Min(0)] public int defensePower;
        [Tooltip("Чем стреляет: за одно нападение тратит ammoPerAttack со склада; нет патронов — не стреляет")]
        public ItemData ammoItem;
        [Min(0)] public int ammoPerAttack;
    }

    /// <summary>Раздел крафта (вкладка в окне Мастерской). Новые — только в конец (сериализуются числом).</summary>
    public enum CraftCategory
    {
        /// <summary>Патроны всех типов и броски.</summary>
        Ammo,
        Weapons,
        /// <summary>Шлем, броня, штаны, ботинки.</summary>
        Equipment,
    }

    /// <summary>Рецепт крафта в постройке (Мастерская): что тратим, что получаем, сколько ждать.</summary>
    [Serializable]
    public class CraftRecipe
    {
        [Tooltip("Уникальный id рецепта латиницей. Идёт в сохранение (идущий крафт) — не менять!")]
        public string id = "craft_new";
        [Tooltip("Раздел (вкладка) в окне крафта")]
        public CraftCategory category = CraftCategory.Ammo;
        [Tooltip("Что получаем (редкость — у самого предмета)")]
        public ItemData output;
        [Min(1)] public int outputCount = 1;
        [Tooltip("Что тратим со склада")]
        public List<ItemStack> cost = new List<ItemStack>();
        [Tooltip("Время крафта в секундах (реальное время, идёт и когда игра закрыта)")]
        [Min(0)] public float craftTimeSeconds = 60f;
        [Tooltip("С какого уровня постройки доступен")]
        [Min(1)] public int minLevel = 1;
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

        [Header("Крафт (Мастерская)")]
        [Tooltip("Что можно изготовить в этой постройке. Пусто — постройка не крафтит")]
        public List<CraftRecipe> recipes = new List<CraftRecipe>();

        [Header("Интерьер")]
        [Tooltip("Какую мебель можно ставить внутрь (если у уровня есть сетка)")]
        public List<FurnitureData> interiorFurniture = new List<FurnitureData>();

        public FurnitureData GetFurniture(string furnitureId) => interiorFurniture.Find(f => f != null && f.id == furnitureId);

        [Header("Работники")]
        [Tooltip("Какой стат выжившего лучше ускоряет эту постройку")]
        public SurvivorStat workStat = SurvivorStat.None;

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

        public CraftRecipe GetRecipe(string recipeId)
        {
            return string.IsNullOrEmpty(recipeId) ? null : recipes.Find(r => r != null && r.id == recipeId);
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
