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
        /// <summary>Место у ограды — для турелей.</summary>
        Perimeter,
        /// <summary>Гараж у ворот (открывает Дом 3) — для грузовика деда.</summary>
        Garage,
        /// <summary>Застава у дороги за воротами — открывается после финала истории деда.</summary>
        Outpost,
        /// <summary>Весь забор: один участок вокруг двора, прочность — по секциям (CampController.Fence).</summary>
        Fence,
    }

    /// <summary>Куда развёрнута модель постройки на участке.</summary>
    public enum ModelFacing
    {
        /// <summary>К центру базы (дверь во двор).</summary>
        Yard,
        /// <summary>Наружу, за ограду (частокол, турели).</summary>
        Outward,
        /// <summary>Лицом к камере: она не поворачивается, поэтому у подробных моделей всегда видны перед и левый бок.</summary>
        Camera,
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
        [Tooltip("Улучшить до этого уровня можно только с Домом не ниже этого уровня. 0 — не важно")]
        [Min(0)] public int requiredHomeLevel;
        [Tooltip("3D-модель этого уровня (Art/Models/Buildings/<id>_<уровень>.fbx, ставит меню Survival Life → Models → " +
                 "Assign Building Models). Пусто — модель младшего уровня, нет ни одной — коробка-заглушка")]
        public GameObject model;

        [Header("Эффекты уровня")]
        [Tooltip("Сколько добавляет к вместимости склада (в штуках предметов). Еда, вода и патроны сюда не входят — у них свои ящики")]
        [Min(0)] public int storageCapacity;
        [Tooltip("Ящик еды на складе: сколько штук еды (консервы)")]
        [Min(0)] public int foodCapacity;
        [Tooltip("Ящик воды на складе: сколько штук питья")]
        [Min(0)] public int waterCapacity;
        [Tooltip("Ящик патронов на складе: сколько патронов всех видов вместе")]
        [Min(0)] public int ammoCapacity;
        [Tooltip("Дом: сколько строек и улучшений может идти одновременно (строители). 0 — не влияет")]
        [Min(0)] public int buildSlots;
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
        [Tooltip("Сколько кроватей можно поставить на этом уровне (0 — сколько влезет). Комната просторнее, чем нужно кроватям, " +
                 "а число жителей от этого расти не должно")]
        [Min(0)] public int interiorBeds;
        [Header("Оборона (этап 6, ночные атаки)")]
        [Tooltip("Прочность (частокол, турели): принимает удар орды; 0 — не повреждается")]
        [Min(0)] public float defenseHealth;
        [Tooltip("Забор: прочность одной секции")]
        [Min(0)] public float fenceHealth;
        [Tooltip("Огневая мощь в ночном бою (турели)")]
        [Min(0)] public int defensePower;
        [Tooltip("Чем стреляет: за одно нападение тратит ammoPerAttack со склада; нет патронов — не стреляет. Пусто — патроны не нужны (так у всех: у турелей, вышки и людей с оружием)")]
        public ItemData ammoItem;
        [Min(0)] public int ammoPerAttack;
        [Tooltip("Огонь против рейдеров днём = defensePower × это (0 — как ночью, ×1). Огнемёт < 1, миниган > 1")]
        [Min(0)] public float raidFireFactor;
        [Tooltip("Как выглядит и стреляет турель (стволы на заглушке, очереди в ночном бою)")]
        public TurretStyle turretStyle;

        [Header("Тир: тренировка меткости выживших")]
        [Tooltip("До какой меткости тренирует (0 — не тир)")]
        [Min(0)] public int trainMaxAim;
        [Tooltip("Цена одной тренировки (+1 меткость)")]
        public List<ItemStack> trainCost = new List<ItemStack>();
        [Tooltip("Один выживший — не чаще, чем раз в столько реальных часов")]
        [Min(0f)] public float trainCooldownHours;

        [Header("Грузовик: вылазки выживших")]
        [Tooltip("Вылазка на грузовике короче на эту долю (0.25 — на 25%)")]
        [Range(0f, 0.9f)] public float tripSpeedBonus;
        [Tooltip("Добычи с вылазки на грузовике больше на эту долю")]
        [Min(0f)] public float tripLootBonus;
        [Tooltip("Шанс ранения на вылазке на грузовике меньше на эту долю")]
        [Range(0f, 1f)] public float tripInjuryReduction;
        [Tooltip("Топлива за поездку (нет топлива — идут пешком, без бонусов)")]
        [Min(0)] public int tripFuel;

        [Header("Застава (после финала истории деда)")]
        [Tooltip("Сторожевая вышка: огонь охраны ночью × (1 + это) — прожектор")]
        [Min(0f)] public float guardFireBonus;
        [Tooltip("Сторожевая вышка: предупреждение о нападении и налёте раньше на столько игровых часов")]
        [Min(0f)] public float warnBonusHours;
        [Tooltip("Минное поле: столько силы орды снимает каждую ночь (если хватило на перезарядку)")]
        [Min(0)] public int hordeReduction;
        [Tooltip("Минное поле: перезарядка за одно нападение (нет — мины молчат)")]
        public List<ItemStack> upkeepPerAttack = new List<ItemStack>();
        [Tooltip("Торговый пост: торговец приезжает чаще (интервал × это; 0 — как обычно)")]
        [Range(0f, 1f)] public float traderIntervalFactor;
        [Tooltip("Торговый пост: обменов за приезд больше на столько")]
        [Min(0)] public int traderExtraBarters;
        [Tooltip("Штаб: сколько аванпостов на локациях можно держать")]
        [Min(0)] public int outpostSlots;
        [Tooltip("Штаб: выше этого натиск на аванпосты не растёт (рации на точках). 0 — растёт без предела")]
        [Min(0)] public int outpostThreatCap;
        [Tooltip("Лазарет: какую долю обычного времени лежат раненые (0.5 — вдвое быстрее). 0 — не влияет")]
        [Range(0f, 1f)] public float injuryTimeFactor;
        [Tooltip("Лазарет: лечит Вилли, за один раз до полного здоровья")]
        public bool healsHero;
        [Tooltip("Лазарет: цена лечения Вилли")]
        public List<ItemStack> heroHealCost = new List<ItemStack>();

        /// <summary>Огонь против рейдеров (днём).</summary>
        public int RaidFirePower => Mathf.RoundToInt(defensePower * (raidFireFactor > 0f ? raidFireFactor : 1f));
    }

    /// <summary>Вид турели: стволы на заглушке и стрельба в ночном бою. Новые — только в конец (сериализуются числом).</summary>
    public enum TurretStyle
    {
        Single,
        Twin,
        Flamethrower,
        Minigun,
    }

    /// <summary>
    /// Ветка улучшения (турель 3 ур.: огнемёт или миниган): с уровня levels.Count + 1 постройка идёт по выбранной ветке.
    /// Выбор хранится на участке (LotState.branch); переоборудовать в другую ветку — за цену её уровня.
    /// </summary>
    [Serializable]
    public class BuildingBranch
    {
        [Tooltip("id ветки латиницей. Идёт в сохранение — не менять!")]
        public string id = "branch";
        public string nameKey = "building.new_building.branch.name";
        public string descriptionKey = "building.new_building.branch.desc";
        [Tooltip("Цвет заглушки на этой ветке")]
        public Color prototypeColor = Color.gray;
        [Tooltip("Уровни ветки: элемент 0 = уровень levels.Count + 1 постройки")]
        public List<BuildingLevel> levels = new List<BuildingLevel>();
    }

    /// <summary>Раздел крафта (вкладка в окне Мастерской). Новые — только в конец (сериализуются числом).</summary>
    public enum CraftCategory
    {
        /// <summary>Патроны всех типов и броски.</summary>
        Ammo,
        Weapons,
        /// <summary>Шлем, броня, штаны, ботинки.</summary>
        Equipment,
        /// <summary>Переработка лишнего: дерево → топливо, ткань → бинты, патроны → металл, металл → детали, оружие → металл и детали.</summary>
        Recycle,
        /// <summary>Улучшение своей брони (рецепты с upgradeFrom).</summary>
        Upgrade,
        /// <summary>Лазарет: бинты и аптечки.</summary>
        Medicine,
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
        [Tooltip("Что ещё получаем вместе с этим (разборка оружия: металл и детали). Пусто — ничего")]
        public ItemStack extraOutput = new ItemStack();
        [Tooltip("Улучшение: какая вещь уходит в работу (одна штука, с героя или со склада). Пусто — обычный крафт")]
        public ItemData upgradeFrom;
        [Tooltip("Что тратим со склада")]
        public List<ItemStack> cost = new List<ItemStack>();
        [Tooltip("Время крафта в секундах (реальное время, идёт и когда игра закрыта)")]
        [Min(0)] public float craftTimeSeconds = 60f;
        [Tooltip("С какого уровня постройки доступен")]
        [Min(1)] public int minLevel = 1;
        [Tooltip("Умеет только инженер: рецепт откроется, когда в лагере живёт Нора (NoraAtHome)")]
        public bool needsEngineer;

        public bool HasExtra => extraOutput != null && !extraOutput.IsEmpty;

        /// <summary>Какой ствол идёт на разборку; null — обычный рецепт. Берётся только со склада: оружие при герое не трогаем.</summary>
        public ItemData Dismantles =>
            category == CraftCategory.Recycle && cost.Count == 1 && cost[0].item != null && (cost[0].item.category == ItemCategory.Weapon || cost[0].item.melee != null)
                ? cost[0].item
                : null;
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
        [Tooltip("Сколько таких построек можно иметь; 0 — сколько угодно")]
        [Min(0)] public int maxCount = 1;
        [Tooltip("На сколько это число больше с каждым уровнем Дома после 1-го")]
        [Min(0)] public int extraPerHomeLevel;
        [Tooltip("Есть на ферме с самого начала (уровень 1 без постройки)")]
        public bool builtAtStart;
        [Tooltip("Больше не строится и в меню не показывается. Данные остаются ради старых сохранений (частокол)")]
        public bool retired;

        [Header("Требования для первой постройки")]
        public List<BuildingRequirement> requirements = new List<BuildingRequirement>();

        [Header("Уровни (элемент 0 = уровень 1)")]
        public List<BuildingLevel> levels = new List<BuildingLevel>();

        [Header("Ветки улучшения (после основных уровней — на выбор)")]
        public List<BuildingBranch> branches = new List<BuildingBranch>();

        [Header("Крафт (Мастерская)")]
        [Tooltip("Что можно изготовить в этой постройке. Пусто — постройка не крафтит")]
        public List<CraftRecipe> recipes = new List<CraftRecipe>();

        [Header("Интерьер")]
        [Tooltip("Какую мебель можно ставить внутрь (если у уровня есть сетка)")]
        public List<FurnitureData> interiorFurniture = new List<FurnitureData>();

        /// <summary>Сколько угодно, лишь бы хватило мест и ресурсов (maxCount = 0): турели.</summary>
        public bool IsUnlimited => maxCount <= 0;

        /// <summary>Сколько таких построек можно иметь при Доме этого уровня.</summary>
        public int MaxCountAt(int homeLevel) => IsUnlimited ? int.MaxValue : maxCount + extraPerHomeLevel * Mathf.Max(0, homeLevel - 1);

        public FurnitureData GetFurniture(string furnitureId) => interiorFurniture.Find(f => f != null && f.id == furnitureId);

        [Header("Работники")]
        [Tooltip("Какой стат выжившего лучше ускоряет эту постройку")]
        public SurvivorStat workStat = SurvivorStat.None;

        [Header("Внешний вид (прототип)")]
        public Color prototypeColor = Color.gray;
        [Tooltip("Высота коробки-заглушки (с моделью — высота невидимого коллайдера)")]
        public float prototypeHeight = 2f;

        [Header("Модель (meshy): как ставится на участок")]
        [Tooltip("Куда смотрит перед модели (+Z): Двор — к центру базы (дверь во двор), Наружу — за ограду (частокол, турели), Камера — всегда передом к игроку")]
        public ModelFacing modelFacing = ModelFacing.Yard;
        [Tooltip("Доворот модели, градусы (если перед у FBX не +Z)")]
        public float modelYaw;
        [Tooltip("Какую долю участка занимает модель (по большей стороне, пропорции сохраняются)")]
        [Range(0.3f, 1.2f)] public float modelFill = 0.9f;

        /// <summary>Модель уровня: своя или ближайшего младшего (на ветке — сначала уровни ветки). Нет — null.</summary>
        public GameObject ModelFor(int level, string branchId)
        {
            for (int l = level; l >= 1; l--)
            {
                GameObject found = GetLevel(l, branchId)?.model;
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        /// <summary>Наибольший уровень (с ветками — по самой длинной).</summary>
        public int MaxLevel
        {
            get
            {
                int branchMax = 0;
                foreach (BuildingBranch branch in branches)
                {
                    if (branch != null)
                    {
                        branchMax = Mathf.Max(branchMax, branch.levels.Count);
                    }
                }
                return levels.Count + branchMax;
            }
        }

        /// <summary>Наибольший уровень на ветке (пусто — без ветки).</summary>
        public int MaxLevelOn(string branchId)
        {
            BuildingBranch branch = GetBranch(branchId);
            return levels.Count + (branch != null ? branch.levels.Count : 0);
        }

        /// <summary>Данные основного уровня (1..levels.Count), иначе null. С ветками — GetLevel(level, branch).</summary>
        public BuildingLevel GetLevel(int level)
        {
            return level >= 1 && level <= levels.Count ? levels[level - 1] : null;
        }

        /// <summary>Данные уровня: основные — как GetLevel(level), выше — уровень выбранной ветки (нет ветки — null).</summary>
        public BuildingLevel GetLevel(int level, string branchId)
        {
            if (level <= levels.Count)
            {
                return GetLevel(level);
            }
            BuildingBranch branch = GetBranch(branchId);
            int index = level - levels.Count - 1;
            return branch != null && index < branch.levels.Count ? branch.levels[index] : null;
        }

        public BuildingBranch GetBranch(string branchId) =>
            string.IsNullOrEmpty(branchId) ? null : branches.Find(b => b != null && b.id == branchId);

        /// <summary>Следующий уровень после level — выбор ветки (на основном уровне последнего перед ветками).</summary>
        public bool BranchesAfter(int level) => branches.Count > 0 && level == levels.Count;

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
