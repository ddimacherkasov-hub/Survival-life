using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Buildings — создаёт НЕДОСТАЮЩИЕ постройки стартового набора
    /// (существующие не трогает — их можно настраивать в Inspector; исключения: если у существующей постройки
    /// меньше уровней, чем в наборе, — недостающие добавляются в конец; рецепты крафта, которых у неё нет (по id), — добавляются).
    /// Survival Life → Refresh Building Database — собирает все постройки в BuildingDatabase.
    /// Цены и время — ПРОТОТИПНЫЕ (короткие, чтобы удобно тестировать), баланс потом.
    /// </summary>
    public static class BuildingsMenu
    {
        private const string Folder = "Assets/_Project/Data/Buildings";
        private const string DatabasePath = Folder + "/BuildingDatabase.asset";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private class LevelSpec
        {
            public (string id, int count)[] Cost = new (string, int)[0];
            public float Time;
            public int Storage;
            /// <summary>Склад: ящики еды, воды и патронов (не занимают общий склад).</summary>
            public int Food;
            public int Water;
            public int AmmoBox;
            /// <summary>Забор: сколько урона держит одна секция.</summary>
            public int Section;
            /// <summary>Улучшение только с Домом этого уровня (0 — не важно).</summary>
            public int HomeLevel;
            /// <summary>Дом: сколько строек одновременно (строители).</summary>
            public int BuildSlots;
            public string Produces;
            public float PerHour;
            public int Buffer;
            public int Slots;
            public float Defense;
            public int Fire;
            public string Ammo;
            public int AmmoPerAttack;
            public int InteriorW;
            public int InteriorH;
            /// <summary>Больше кроватей на этом уровне не поставить.</summary>
            public int InteriorBeds;
            public float RaidFactor;
            public TurretStyle Style;
            /// <summary>Тир: до какой меткости, цена тренировки, перерыв (реальные часы).</summary>
            public int TrainMaxAim;
            public (string id, int count)[] TrainCost = new (string, int)[0];
            public float TrainCooldown;
            /// <summary>Грузовик: вылазки быстрее / больше добычи / меньше ранений, топливо за поездку.</summary>
            public float TripSpeed;
            public float TripLoot;
            public float TripInjury;
            public int TripFuel;
            /// <summary>Застава: прожектор и обзор вышки, мины, торговый пост.</summary>
            public float GuardFire;
            public float WarnHours;
            public int Mines;
            public (string id, int count)[] Upkeep = new (string, int)[0];
            public float TraderInterval;
            public int TraderBarters;
            /// <summary>Штаб: сколько аванпостов.</summary>
            public int OutpostSlots;
            /// <summary>Штаб: предел натиска на аванпосты.</summary>
            public int OutpostThreatCap;
            /// <summary>Лазарет: доля обычного времени, сколько лежат раненые.</summary>
            public float InjuryTime;
            /// <summary>Лазарет: цена лечения Вилли до полного здоровья. Пусто — не лечит.</summary>
            public (string id, int count)[] HeroHealCost = new (string, int)[0];
        }

        /// <summary>Ветка улучшения (турель 3 ур.): уровни после основных, на выбор.</summary>
        private class BranchSpec
        {
            public string Id;
            public Color Color = Color.gray;
            public LevelSpec[] Levels;
        }

        private class Spec
        {
            public string Id;
            public string DevName;
            public BuildingCategory Category;
            /// <summary>Больше не строится: осталась только ради старых сохранений.</summary>
            public bool Retired;
            public LotSize Lot = LotSize.Small;
            public int MaxCount = 1;
            /// <summary>На сколько построек больше с каждым уровнем Дома после 1-го.</summary>
            public int ExtraPerHome;
            public bool BuiltAtStart;
            public Color Color = Color.gray;
            public float Height = 2f;
            public (string id, int level)[] Requires = new (string, int)[0];
            public LevelSpec[] Levels;
            public RecipeSpec[] Recipes = new RecipeSpec[0];
            public SurvivorStat WorkStat = SurvivorStat.None;
            public string[] Furniture = new string[0];
            public BranchSpec[] Branches = new BranchSpec[0];
        }

        private class RecipeSpec
        {
            public CraftCategory Category;
            public string Id;
            public string Output;
            public int Count = 1;
            public (string id, int count)[] Cost = new (string, int)[0];
            public float Time;
            public int MinLevel = 1;
            /// <summary>Улучшение: id вещи, которая уходит в работу.</summary>
            public string From;
            /// <summary>Вторая вещь на выходе (разборка оружия).</summary>
            public (string id, int count) Extra;
            /// <summary>Только с Норой в лагере.</summary>
            public bool Engineer;
        }

        private static (string, int)[] C(params (string, int)[] cost) => cost;

        /// <summary>Сколько фрагментов нужно на сборку оружия.</summary>
        private const int FragmentsPerWeapon = 6; // баланс 17.12

        private static RecipeSpec R(CraftCategory category, string id, string output, int count, float time, int minLevel,
            params (string, int)[] cost)
        {
            return new RecipeSpec
            {
                Category = category, Id = id, Output = output, Count = count, Time = time, MinLevel = minLevel, Cost = cost,
            };
        }

        /// <summary>Улучшение брони до уровня level: сама вещь прошлого уровня + материалы.</summary>
        private static RecipeSpec Up(string item, int level, float time, int minLevel, params (string, int)[] cost)
        {
            RecipeSpec recipe = R(CraftCategory.Upgrade, "upgrade_" + item + "_" + level, item + "_" + level, 1, time, minLevel, cost);
            recipe.From = level == 2 ? item : item + "_" + (level - 1);
            return recipe;
        }

        /// <summary>То же, но работу делает Нора: без неё рецепт закрыт.</summary>
        private static RecipeSpec UpByEngineer(string item, int level, float time, int minLevel, params (string, int)[] cost)
        {
            RecipeSpec recipe = Up(item, level, time, minLevel, cost);
            recipe.Engineer = true;
            return recipe;
        }

        private static RecipeSpec ByEngineer(RecipeSpec recipe)
        {
            recipe.Engineer = true;
            return recipe;
        }

        /// <summary>Разборка ствола на металл и детали.</summary>
        private static RecipeSpec Dismantle(string weapon, int metal, int parts, float time)
        {
            RecipeSpec recipe = R(CraftCategory.Recycle, "recycle_" + weapon, "metal", metal, time, 1, (weapon, 1));
            recipe.Extra = ("parts", parts);
            return recipe;
        }

        // Набор по Docs/02_Design/Mechanics.md (раздел «Лагерь»)
        private static Spec[] DefaultBuildings()
        {
            return new[]
            {
                new Spec
                {
                    Id = "house", DevName = "Дом деда", Category = BuildingCategory.Living, Lot = LotSize.Large,
                    BuiltAtStart = true, Color = new Color(0.62f, 0.45f, 0.32f), Height = 3f,
                    // Мебель (18.12): печь, стол, полки, верстак — дерево/металл/ткань в уют и пользу
                    Furniture = new[] { "bed", "stove", "table", "shelves", "workbench" },
                    // Кровати — из мебели в интерьере; Slots — сколько ставится бесплатно (новая игра / старое сохранение)
                    Levels = new[]
                    {
                        // BuildSlots — строек одновременно; уровень Дома открывает участки (BaseSceneBuilder.LotLayout)
                        new LevelSpec { Time = 0f, Slots = 2, InteriorW = 4, InteriorH = 3, InteriorBeds = 2, BuildSlots = 2 },
                        new LevelSpec { Cost = C(("wood", 20), ("metal", 5)), Time = 60f, Slots = 4, InteriorW = 5, InteriorH = 4, InteriorBeds = 5, BuildSlots = 3 },
                        new LevelSpec { Cost = C(("wood", 40), ("metal", 15), ("parts", 5)), Time = 300f, Slots = 6, InteriorW = 7, InteriorH = 4, InteriorBeds = 9, BuildSlots = 4 },
                    },
                },
                new Spec
                {
                    Id = "tent", DevName = "Палатка", Category = BuildingCategory.Living, MaxCount = 4,
                    Color = new Color(0.55f, 0.62f, 0.40f), Height = 1.2f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 6), ("cloth", 4)), Time = 45f, Slots = 2 },
                    },
                },
                new Spec
                {
                    Id = "storage", DevName = "Склад", Category = BuildingCategory.Storage, Lot = LotSize.Large,
                    BuiltAtStart = true, Color = new Color(0.55f, 0.47f, 0.38f), Height = 2.2f,
                    Levels = new[]
                    {
                        // 18.12 (плейтест ботами): общий склад без еды/воды/патронов — у них свои ящики
                        // Еда и вода ур. 4: 14 жителей × 3 в сутки × 1,25 (лето/зима) × 30 суток ≈ 1600
                        new LevelSpec { Time = 0f, Storage = 250, Food = 60, Water = 60, AmmoBox = 300 },
                        // 18.12 (второй плейтест): без дерева — дерево единственный дефицит, металл и детали лежат
                        new LevelSpec { Cost = C(("metal", 15), ("parts", 5)), Time = 120f, Storage = 500, Food = 150, Water = 150, AmmoBox = 600 },
                        new LevelSpec { Cost = C(("metal", 25), ("parts", 5)), Time = 600f, Storage = 900, Food = 400, Water = 400, AmmoBox = 1000 },
                        new LevelSpec { Cost = C(("wood", 30), ("metal", 40), ("parts", 15)), Time = 1200f, Storage = 1500, Food = 1600, Water = 1600, AmmoBox = 1500, HomeLevel = 3 },
                    },
                },
                new Spec
                {
                    Id = "garden", DevName = "Огород", Category = BuildingCategory.Production, MaxCount = 2,
                    Color = new Color(0.40f, 0.65f, 0.30f), Height = 0.4f, WorkStat = SurvivorStat.Endurance,
                    Levels = new[]
                    {
                        // Баланс 17.12 (лёгкое давление): 1 ур. кормит ~4–5 выживших, 3 ур. с работниками — ~18. Буфер ≈ полсуток
                        new LevelSpec { Cost = C(("wood", 8), ("cloth", 2)), Time = 45f, Produces = "food_can", PerHour = 0.5f, Buffer = 6, Slots = 1 },
                        new LevelSpec { Cost = C(("wood", 15), ("water", 5)), Time = 180f, Produces = "food_can", PerHour = 1f, Buffer = 12, Slots = 2 },
                        new LevelSpec { Cost = C(("wood", 25), ("parts", 3)), Time = 600f, Produces = "food_can", PerHour = 1.5f, Buffer = 18, Slots = 3 },
                    },
                },
                new Spec
                {
                    Id = "well", DevName = "Колодец", Category = BuildingCategory.Production,
                    Color = new Color(0.35f, 0.55f, 0.80f), Height = 1.2f, WorkStat = SurvivorStat.Endurance,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 5), ("metal", 5)), Time = 60f, Produces = "water", PerHour = 0.5f, Buffer = 6, Slots = 1 },
                        new LevelSpec { Cost = C(("metal", 10), ("parts", 2)), Time = 240f, Produces = "water", PerHour = 1.4f, Buffer = 16, Slots = 2 },
                    },
                },
                // Дровяник (баланс 17.12): дерево на базе больше нигде не производится. Свободный большой участок
                new Spec
                {
                    Id = "woodpile", DevName = "Дровяник", Category = BuildingCategory.Production, Lot = LotSize.Large,
                    Color = new Color(0.55f, 0.38f, 0.22f), Height = 1.1f, WorkStat = SurvivorStat.Strength,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 5), ("metal", 4)), Time = 60f, Produces = "wood", PerHour = 2f, Buffer = 20, Slots = 1 },
                        new LevelSpec { Cost = C(("metal", 10), ("parts", 3)), Time = 300f, Produces = "wood", PerHour = 3.5f, Buffer = 35, Slots = 2 },
                    },
                },
                new Spec
                {
                    Id = "workshop", DevName = "Мастерская", Category = BuildingCategory.Utility, Lot = LotSize.Large,
                    Color = new Color(0.50f, 0.42f, 0.35f), Height = 2.4f, WorkStat = SurvivorStat.Wits,
                    Requires = new[] { ("house", 2) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 15), ("metal", 10)), Time = 90f, Slots = 1 },
                        new LevelSpec { Cost = C(("metal", 20), ("parts", 5)), Time = 300f, Slots = 2 },
                        // Баланс 17.12: Мастерская 4 (оружие из фрагментов) — к 5–6 рейду
                        new LevelSpec { Cost = C(("wood", 20), ("metal", 30), ("parts", 10)), Time = 900f, Slots = 3 },
                        new LevelSpec { Cost = C(("wood", 25), ("metal", 40), ("parts", 15)), Time = 1200f, Slots = 4 },
                    },
                    // Три раздела; новое открывается с уровнем Мастерской. id рецептов идут в сохранение — не менять
                    Recipes = new[]
                    {
                        // Боеприпасы: обычные → особые
                        R(CraftCategory.Ammo, "craft_ammo_pistol", "ammo_pistol", 20, 45f, 1, ("metal", 3), ("parts", 1)),
                        R(CraftCategory.Ammo, "craft_ammo_shotgun", "ammo_shotgun", 10, 60f, 1, ("metal", 3), ("fuel", 1)),
                        R(CraftCategory.Ammo, "craft_molotov", "molotov", 2, 45f, 1, ("fuel", 2), ("cloth", 1)),
                        R(CraftCategory.Ammo, "craft_ammo_rifle", "ammo_rifle", 15, 60f, 2, ("metal", 4), ("parts", 1)),
                        R(CraftCategory.Ammo, "craft_ammo_pistol_ap", "ammo_pistol_ap", 15, 60f, 2, ("metal", 4), ("parts", 2)),
                        R(CraftCategory.Ammo, "craft_ammo_shotgun_inc", "ammo_shotgun_inc", 10, 90f, 2, ("fuel", 2), ("metal", 2)),
                        R(CraftCategory.Ammo, "craft_grenade", "grenade", 1, 90f, 2, ("metal", 3), ("fuel", 1), ("parts", 1)),
                        R(CraftCategory.Ammo, "craft_ammo_grenade", "ammo_grenade", 4, 180f, 4, ("metal", 9), ("fuel", 3), ("parts", 4)),
                        ByEngineer(R(CraftCategory.Ammo, "craft_ammo_cell", "ammo_cell", 8, 120f, 3, ("metal", 6), ("parts", 4), ("fuel", 2))),
                        R(CraftCategory.Ammo, "craft_ammo_rifle_ap", "ammo_rifle_ap", 15, 120f, 3, ("metal", 5), ("parts", 3)),
                        R(CraftCategory.Ammo, "craft_ammo_rifle_inc", "ammo_rifle_inc", 15, 120f, 3, ("fuel", 3), ("metal", 3)),
                        // Оружие (позже — варианты по редкости)
                        R(CraftCategory.Weapons, "craft_pistol", "pistol", 1, 180f, 1, ("metal", 8), ("parts", 4)),
                        R(CraftCategory.Weapons, "craft_shotgun", "shotgun", 1, 300f, 2, ("wood", 5), ("metal", 15), ("parts", 8)),
                        R(CraftCategory.Weapons, "craft_uzi_dual", "uzi_dual", 1, 420f, 2, ("metal", 20), ("parts", 12)),
                        // Ур. 4: сборка из фрагментов, найденных в рейде (8 шт.)
                        R(CraftCategory.Weapons, "craft_assault_rifle", "assault_rifle", 1, 600f, 4, ("assault_rifle_fragment", FragmentsPerWeapon)),
                        R(CraftCategory.Weapons, "craft_rifle", "rifle", 1, 600f, 4, ("rifle_fragment", FragmentsPerWeapon)),
                        // Новые стволы (26.12): только крафт, в рейдах готовыми не лежат
                        R(CraftCategory.Weapons, "craft_compact_smg", "compact_smg", 1, 480f, 3, ("metal", 30), ("parts", 18)),
                        R(CraftCategory.Weapons, "craft_combat_shotgun", "combat_shotgun", 1, 600f, 4, ("shotgun", 1), ("metal", 35), ("parts", 22)),
                        R(CraftCategory.Weapons, "craft_battle_rifle", "battle_rifle", 1, 720f, 4, ("assault_rifle_fragment", 5), ("rifle_fragment", 3), ("metal", 20), ("parts", 12)),
                        R(CraftCategory.Weapons, "craft_grenade_launcher", "grenade_launcher", 1, 900f, 4, ("assault_rifle_fragment", 4), ("rifle_fragment", 4), ("metal", 45), ("parts", 28)),
                        // Ближний бой: в слот экипировки вместо обычной биты
                        R(CraftCategory.Weapons, "craft_fire_axe", "fire_axe", 1, 360f, 3, ("wood", 10), ("metal", 22), ("parts", 6)),
                        R(CraftCategory.Weapons, "craft_chainsaw", "chainsaw", 1, 720f, 4, ("metal", 40), ("parts", 30), ("fuel", 8)),
                        R(CraftCategory.Upgrade, "craft_bat_nails", "bat_nails", 1, 120f, 1, ("wood", 4), ("metal", 12), ("parts", 2)),
                        // Обвесы: ставятся на ствол в окне характеристик
                        R(CraftCategory.Upgrade, "craft_att_grip", "att_grip", 1, 120f, 1, ("wood", 5), ("metal", 8)),
                        R(CraftCategory.Upgrade, "craft_att_silencer", "att_silencer", 1, 180f, 2, ("metal", 16), ("parts", 6), ("cloth", 3)),
                        R(CraftCategory.Upgrade, "craft_att_laser", "att_laser", 1, 240f, 2, ("metal", 6), ("parts", 14)),
                        R(CraftCategory.Upgrade, "craft_att_magazine", "att_magazine", 1, 240f, 3, ("metal", 18), ("parts", 9)),
                        R(CraftCategory.Upgrade, "craft_att_magazine_quick", "att_magazine_quick", 1, 360f, 4, ("metal", 26), ("parts", 18)),
                        // Экипировка: сет «Мародёр»
                        R(CraftCategory.Equipment, "craft_helmet_scavenger", "helmet_scavenger", 1, 120f, 1, ("metal", 6), ("cloth", 2)),
                        R(CraftCategory.Equipment, "craft_boots_scavenger", "boots_scavenger", 1, 90f, 1, ("cloth", 4), ("metal", 2)),
                        R(CraftCategory.Equipment, "craft_pants_scavenger", "pants_scavenger", 1, 120f, 2, ("cloth", 6), ("metal", 2)),
                        R(CraftCategory.Equipment, "craft_armor_scavenger", "armor_scavenger", 1, 240f, 2, ("metal", 12), ("cloth", 4), ("parts", 2)),
                        // Штурмовой комплект (25.12): 12 бронепластин; улучшения — Docs/02_Design/Balance.md, «Броня»
                        R(CraftCategory.Equipment, "craft_helmet_assault", "helmet_assault", 1, 300f, 3, ("armor_plate", 2), ("metal", 12), ("cloth", 6), ("parts", 4)),
                        R(CraftCategory.Equipment, "craft_boots_assault", "boots_assault", 1, 240f, 3, ("armor_plate", 2), ("metal", 6), ("cloth", 10), ("parts", 2)),
                        R(CraftCategory.Equipment, "craft_pants_assault", "pants_assault", 1, 360f, 4, ("armor_plate", 3), ("metal", 8), ("cloth", 12), ("parts", 4)),
                        R(CraftCategory.Equipment, "craft_armor_assault", "armor_assault", 1, 600f, 4, ("armor_plate", 5), ("metal", 20), ("cloth", 8), ("parts", 8)),
                        Up("helmet_scavenger", 2, 120f, 2, ("metal", 8), ("cloth", 3), ("parts", 2)),
                        Up("boots_scavenger", 2, 120f, 2, ("metal", 3), ("cloth", 5), ("parts", 1)),
                        Up("pants_scavenger", 2, 120f, 2, ("metal", 4), ("cloth", 8), ("parts", 1)),
                        Up("armor_scavenger", 2, 180f, 2, ("metal", 14), ("cloth", 5), ("parts", 4)),
                        Up("helmet_scavenger", 3, 180f, 3, ("metal", 12), ("cloth", 5), ("parts", 4)),
                        Up("boots_scavenger", 3, 180f, 3, ("metal", 6), ("cloth", 8), ("parts", 2)),
                        Up("pants_scavenger", 3, 180f, 3, ("metal", 8), ("cloth", 12), ("parts", 3)),
                        Up("armor_scavenger", 3, 300f, 3, ("metal", 20), ("cloth", 8), ("parts", 8)),
                        Up("helmet_assault", 2, 240f, 3, ("armor_plate", 1), ("metal", 10), ("cloth", 6), ("parts", 4)),
                        Up("boots_assault", 2, 240f, 3, ("armor_plate", 1), ("metal", 6), ("cloth", 10), ("parts", 3)),
                        Up("pants_assault", 2, 240f, 4, ("armor_plate", 2), ("metal", 8), ("cloth", 12), ("parts", 4)),
                        Up("armor_assault", 2, 300f, 4, ("armor_plate", 2), ("metal", 20), ("cloth", 8), ("parts", 8)),
                        Up("helmet_assault", 3, 300f, 4, ("armor_plate", 2), ("metal", 16), ("cloth", 8), ("parts", 6)),
                        Up("boots_assault", 3, 300f, 4, ("armor_plate", 2), ("metal", 10), ("cloth", 14), ("parts", 5)),
                        Up("pants_assault", 3, 300f, 4, ("armor_plate", 3), ("metal", 12), ("cloth", 16), ("parts", 6)),
                        Up("armor_assault", 3, 480f, 4, ("armor_plate", 3), ("metal", 30), ("cloth", 12), ("parts", 12)),
                        // Оружие: каждый уровень — на ступень редкости выше (26.12, Balance.md, «Оружие по уровням»)
                        Up("shotgun", 2, 180f, 2, ("metal", 15), ("parts", 8)),
                        Up("shotgun", 3, 300f, 3, ("metal", 25), ("parts", 14)),
                        Up("uzi_dual", 2, 240f, 3, ("metal", 18), ("parts", 12)),
                        Up("uzi_dual", 3, 360f, 4, ("metal", 28), ("parts", 18)),
                        Up("rifle", 2, 300f, 4, ("rifle_fragment", 2), ("metal", 20), ("parts", 10)),
                        Up("rifle", 3, 480f, 4, ("rifle_fragment", 3), ("metal", 30), ("parts", 16)),
                        Up("assault_rifle", 2, 300f, 4, ("assault_rifle_fragment", 2), ("metal", 20), ("parts", 12)),
                        Up("assault_rifle", 3, 480f, 4, ("assault_rifle_fragment", 3), ("metal", 30), ("parts", 18)),
                        Up("compact_smg", 2, 300f, 4, ("metal", 24), ("parts", 15)),
                        Up("compact_smg", 3, 420f, 4, ("metal", 34), ("parts", 22)),
                        Up("combat_shotgun", 2, 360f, 4, ("metal", 28), ("parts", 18)),
                        Up("combat_shotgun", 3, 540f, 4, ("metal", 40), ("parts", 26)),
                        Up("battle_rifle", 2, 360f, 4, ("assault_rifle_fragment", 3), ("metal", 24), ("parts", 14)),
                        Up("battle_rifle", 3, 540f, 4, ("assault_rifle_fragment", 4), ("metal", 34), ("parts", 20)),
                        Up("grenade_launcher", 2, 540f, 4, ("assault_rifle_fragment", 3), ("rifle_fragment", 3), ("metal", 40), ("parts", 25)),
                        // Опытные стволы: по одному улучшению, делает Нора
                        UpByEngineer("arc_shotgun", 2, 480f, 4, ("metal", 40), ("parts", 30), ("fuel", 10)),
                        UpByEngineer("nail_rifle", 2, 600f, 4, ("rifle_fragment", 4), ("metal", 50), ("parts", 35)),
                        UpByEngineer("harpoon", 2, 480f, 4, ("metal", 35), ("parts", 25), ("cloth", 6)),
                        // Переработка (18.12): лишнее → дефицит, курс заведомо невыгодный
                        R(CraftCategory.Recycle, "recycle_charcoal", "fuel", 2, 60f, 1, ("wood", 6)),
                        R(CraftCategory.Recycle, "recycle_bandage", "bandage", 2, 45f, 1, ("cloth", 4)),
                        R(CraftCategory.Recycle, "recycle_ammo_metal", "metal", 2, 30f, 1, ("ammo_pistol", 30)),
                        R(CraftCategory.Recycle, "recycle_parts", "parts", 3, 120f, 2, ("metal", 10)),
                        // Разборка лишнего оружия (25.12): около 40% цены крафта; ствол — только со склада
                        Dismantle("pistol", 3, 1, 45f),
                        Dismantle("shotgun", 6, 3, 60f),
                        Dismantle("uzi_dual", 8, 5, 90f),
                        Dismantle("rifle", 10, 6, 120f),
                        Dismantle("assault_rifle", 10, 6, 120f),
                        Dismantle("bat_nails", 5, 1, 60f),
                        Dismantle("fire_axe", 9, 3, 90f),
                        Dismantle("chainsaw", 16, 12, 150f),
                        Dismantle("compact_smg", 12, 7, 120f),
                        Dismantle("combat_shotgun", 18, 10, 150f),
                        Dismantle("battle_rifle", 16, 9, 150f),
                        Dismantle("grenade_launcher", 24, 14, 180f),
                        Dismantle("compact_smg_2", 21, 13, 150f),
                        Dismantle("compact_smg_3", 34, 21, 180f),
                        Dismantle("combat_shotgun_2", 28, 17, 180f),
                        Dismantle("combat_shotgun_3", 42, 27, 210f),
                        Dismantle("battle_rifle_2", 25, 14, 180f),
                        Dismantle("battle_rifle_3", 38, 22, 210f),
                        Dismantle("grenade_launcher_2", 38, 23, 210f),
                        Dismantle("shotgun_2", 12, 6, 90f),
                        Dismantle("shotgun_3", 22, 12, 120f),
                        Dismantle("uzi_dual_2", 15, 10, 120f),
                        Dismantle("uzi_dual_3", 26, 17, 150f),
                        Dismantle("rifle_2", 18, 10, 150f),
                        Dismantle("rifle_3", 30, 16, 180f),
                        Dismantle("assault_rifle_2", 18, 11, 150f),
                        Dismantle("assault_rifle_3", 30, 18, 180f),
                    },
                },
                new Spec
                {
                    Id = "infirmary", DevName = "Лазарет", Category = BuildingCategory.Utility,
                    Color = new Color(0.90f, 0.90f, 0.88f), Height = 2f, WorkStat = SurvivorStat.Wits,
                    Requires = new[] { ("house", 2) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 10), ("cloth", 10)), Time = 120f, Slots = 1, InjuryTime = 0.5f,
                            HeroHealCost = C(("cloth", 1)) },
                        new LevelSpec { Cost = C(("metal", 10), ("cloth", 15), ("parts", 3)), Time = 400f, Slots = 2, InjuryTime = 0.3333f,
                            HeroHealCost = C(("cloth", 1)) },
                    },
                    Recipes = new[]
                    {
                        R(CraftCategory.Medicine, "craft_bandage", "bandage", 2, 45f, 1, ("cloth", 3)),
                        R(CraftCategory.Medicine, "craft_medkit", "medkit", 1, 120f, 2, ("cloth", 5), ("parts", 2)),
                    },
                },
                new Spec
                {
                    Id = "generator", DevName = "Генератор", Category = BuildingCategory.Utility,
                    Color = new Color(0.85f, 0.70f, 0.20f), Height = 1.5f,
                    Requires = new[] { ("workshop", 1) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("metal", 20), ("parts", 5), ("fuel", 2)), Time = 300f },
                    },
                },
                new Spec
                {
                    Id = "radio_tower", DevName = "Радиовышка", Category = BuildingCategory.Special,
                    Color = new Color(0.50f, 0.52f, 0.55f), Height = 8f,
                    Requires = new[] { ("generator", 1) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("metal", 15), ("parts", 8)), Time = 600f },
                        new LevelSpec { Cost = C(("metal", 30), ("parts", 15), ("fuel", 5)), Time = 1800f },
                    },
                },
                new Spec
                {
                    // Весь забор вокруг двора — одна постройка: уровень общий, прочность у каждой секции своя.
                    // Цена первого уровня нужна только для починки: ветхий забор стоит с самого начала
                    Id = "fence", DevName = "Забор", Category = BuildingCategory.Defense, Lot = LotSize.Fence, MaxCount = 1,
                    BuiltAtStart = true, Color = new Color(0.45f, 0.33f, 0.22f), Height = 1.8f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 6)), Section = 40 },
                        new LevelSpec { Cost = C(("wood", 6)), Time = 20f, Section = 60 },
                        new LevelSpec { Cost = C(("wood", 40), ("metal", 25)), Time = 300f, Section = 110 },
                        new LevelSpec { Cost = C(("wood", 70), ("metal", 80), ("parts", 15)), Time = 900f, Section = 190, HomeLevel = 2 },
                        new LevelSpec { Cost = C(("wood", 100), ("metal", 150), ("parts", 45)), Time = 2400f, Section = 320, HomeLevel = 3 },
                    },
                },
                new Spec
                {
                    // Частоколов больше нет (29.12): вместо них прокачивается весь забор. Данные остались, чтобы вернуть
                    // потраченное в старых сохранениях (CampController.EnsureFence)
                    Retired = true,
                    Id = "wall", DevName = "Частокол", Category = BuildingCategory.Defense, Lot = LotSize.Perimeter, MaxCount = 12,
                    Color = new Color(0.45f, 0.33f, 0.22f), Height = 1.8f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 6)), Time = 20f, Defense = 100f },
                        new LevelSpec { Cost = C(("wood", 6), ("metal", 4)), Time = 90f, Defense = 250f },
                        // 3–4: середина и поздняя игра — запас на ночи без починки (урон за ночь ~100–350)
                        new LevelSpec { Cost = C(("wood", 10), ("metal", 10), ("parts", 2)), Time = 300f, Defense = 450f },
                        new LevelSpec { Cost = C(("wood", 10), ("metal", 20), ("parts", 6)), Time = 900f, Defense = 800f },
                    },
                },
                new Spec
                {
                    Id = "turret", DevName = "Турель", Category = BuildingCategory.Defense, Lot = LotSize.Perimeter,
                    MaxCount = 0, // сколько угодно: место в каждой клетке у забора (29.12)
                    Color = new Color(0.30f, 0.32f, 0.35f), Height = 1.6f,
                    Requires = new[] { ("workshop", 1) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("metal", 20), ("parts", 6)), Time = 300f, Defense = 150f,
                            Fire = 8 },
                        // 2: спаренный ствол — два пулемёта в одной турели
                        new LevelSpec { Cost = C(("metal", 20), ("parts", 8)), Time = 600f, Defense = 250f,
                            Fire = 14, Style = TurretStyle.Twin },
                    },
                    // 3: на выбор. Огнемёт — по орде сильнее всех, по рейдерам (держат дистанцию) вдвое слабее. Патронов турели не тратят.
                    // Миниган — по орде средне, по рейдерам сильнее всех. Переделать — за цену другой ветки
                    Branches = new[]
                    {
                        new BranchSpec
                        {
                            Id = "flamethrower", Color = new Color(0.55f, 0.22f, 0.12f),
                            Levels = new[]
                            {
                                new LevelSpec { Cost = C(("metal", 20), ("parts", 10), ("fuel", 10)), Time = 1200f, Defense = 350f,
                                    Fire = 28, RaidFactor = 0.5f, Style = TurretStyle.Flamethrower },
                            },
                        },
                        new BranchSpec
                        {
                            Id = "minigun", Color = new Color(0.22f, 0.24f, 0.28f),
                            Levels = new[]
                            {
                                new LevelSpec { Cost = C(("metal", 35), ("parts", 12)), Time = 1200f, Defense = 350f,
                                    Fire = 20, RaidFactor = 1.5f, Style = TurretStyle.Minigun },
                            },
                        },
                    },
                },
                // Тир (18.12): патроны и дерево → меткость выживших (охрана стреляет лучше), раз в сутки на человека
                new Spec
                {
                    Id = CampController.RangeId, DevName = "Тир", Category = BuildingCategory.Utility, Lot = LotSize.Perimeter,
                    Color = new Color(0.62f, 0.55f, 0.38f), Height = 1.2f,
                    Requires = new[] { ("workshop", 1) },
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 25), ("metal", 10)), Time = 300f,
                            TrainMaxAim = 6, TrainCost = C(("ammo_pistol", 20), ("wood", 5)), TrainCooldown = 24f },
                        new LevelSpec { Cost = C(("wood", 30), ("metal", 20), ("parts", 5)), Time = 900f,
                            TrainMaxAim = 8, TrainCost = C(("ammo_pistol", 25), ("wood", 5)), TrainCooldown = 24f },
                        new LevelSpec { Cost = C(("wood", 40), ("metal", 30), ("parts", 10)), Time = 1800f,
                            TrainMaxAim = 10, TrainCost = C(("ammo_rifle", 20), ("wood", 8)), TrainCooldown = 24f },
                    },
                },
                // Грузовик деда (18.12): большой проект поздней игры — металл и детали; топливо за каждую вылазку
                new Spec
                {
                    Id = CampController.TruckId, DevName = "Грузовик деда", Category = BuildingCategory.Special, Lot = LotSize.Garage,
                    Color = new Color(0.30f, 0.42f, 0.30f), Height = 1.8f,
                    Requires = new[] { ("workshop", 3) },
                    Levels = new[]
                    {
                        // 1: колёса и мотор — поехал
                        new LevelSpec { Cost = C(("wood", 20), ("metal", 40), ("parts", 20)), Time = 900f,
                            TripSpeed = 0.25f, TripFuel = 2 },
                        // 2: кузов — везёт больше
                        new LevelSpec { Cost = C(("metal", 60), ("parts", 25), ("cloth", 10)), Time = 1200f,
                            TripSpeed = 0.25f, TripLoot = 0.5f, TripFuel = 2 },
                        // 3: броня и бак — быстрее и безопаснее
                        new LevelSpec { Cost = C(("metal", 100), ("parts", 40), ("fuel", 20)), Time = 1800f,
                            TripSpeed = 0.4f, TripLoot = 0.5f, TripInjury = 0.5f, TripFuel = 3 },
                    },
                },
                // ---------- Застава у дороги (18.12): открывается после финала истории деда ----------
                // Сторожевая вышка: снайпер (огонь, патроны ему не нужны), прожектор (огонь охраны +), обзор (предупреждение раньше)
                new Spec
                {
                    Id = CampController.WatchtowerId, DevName = "Сторожевая вышка", Category = BuildingCategory.Defense,
                    Lot = LotSize.Outpost, Color = new Color(0.45f, 0.40f, 0.30f), Height = 5f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 40), ("metal", 30), ("parts", 10)), Time = 900f, Defense = 300f,
                            Fire = 10, GuardFire = 0.25f, WarnHours = 6f },
                        new LevelSpec { Cost = C(("wood", 30), ("metal", 60), ("parts", 20)), Time = 1800f, Defense = 500f,
                            Fire = 16, GuardFire = 0.5f, WarnHours = 12f },
                    },
                },
                // Минное поле: каждую ночь снимает силу орды, но мины надо перезаряжать (металл и топливо)
                new Spec
                {
                    Id = CampController.MinefieldId, DevName = "Минное поле", Category = BuildingCategory.Defense,
                    Lot = LotSize.Outpost, Color = new Color(0.35f, 0.30f, 0.22f), Height = 0.3f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("metal", 40), ("parts", 10), ("fuel", 10)), Time = 900f,
                            Mines = 8, Upkeep = C(("metal", 4), ("fuel", 2)) },
                        new LevelSpec { Cost = C(("metal", 60), ("parts", 20), ("fuel", 20)), Time = 1800f,
                            Mines = 14, Upkeep = C(("metal", 6), ("fuel", 3)) },
                        new LevelSpec { Cost = C(("metal", 90), ("parts", 30), ("fuel", 30)), Time = 2700f,
                            Mines = 20, Upkeep = C(("metal", 8), ("fuel", 4)) },
                    },
                },
                // Торговый пост: торговец приезжает чаще и везёт больше обменов
                new Spec
                {
                    Id = CampController.TradingPostId, DevName = "Торговый пост", Category = BuildingCategory.Special,
                    Lot = LotSize.Outpost, Color = new Color(0.70f, 0.55f, 0.30f), Height = 2.2f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 40), ("metal", 20), ("cloth", 10)), Time = 900f,
                            TraderInterval = 0.67f, TraderBarters = 1 },
                        new LevelSpec { Cost = C(("wood", 60), ("metal", 40), ("parts", 10)), Time = 1800f,
                            TraderInterval = 0.5f, TraderBarters = 2 },
                    },
                },
                // Штаб: выжившие держат аванпосты на зачищенных локациях (окно вылазок)
                new Spec
                {
                    Id = CampController.HqId, DevName = "Штаб", Category = BuildingCategory.Special,
                    Lot = LotSize.Outpost, Color = new Color(0.40f, 0.42f, 0.30f), Height = 2.6f,
                    Levels = new[]
                    {
                        new LevelSpec { Cost = C(("wood", 50), ("metal", 30), ("parts", 10)), Time = 900f, OutpostSlots = 1 },
                        new LevelSpec { Cost = C(("wood", 60), ("metal", 60), ("parts", 20)), Time = 1800f, OutpostSlots = 2 },
                        new LevelSpec { Cost = C(("metal", 90), ("parts", 40), ("fuel", 20)), Time = 2700f, OutpostSlots = 3 },
                        // «Новая цивилизация»: пять точек держать можно, только если натиск не растёт без конца
                        new LevelSpec { Cost = C(("wood", 60), ("metal", 110), ("parts", 45), ("fuel", 25)), Time = 3600f, OutpostSlots = 5, OutpostThreatCap = 20 },
                    },
                },
            };
        }

        private const string AttackSettingsPath = "Assets/_Project/Data/Defense/NightAttackSettings.asset";

        /// <summary>Ночные атаки и починка (Data/Defense/NightAttackSettings.asset): создать, если нет.</summary>
        public static NightAttackSettings GetOrCreateAttackSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<NightAttackSettings>(AttackSettingsPath);
            if (settings != null)
            {
                return settings;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data/Defense"))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Defense");
            }
            settings = ScriptableObject.CreateInstance<NightAttackSettings>();
            AssetDatabase.CreateAsset(settings, AttackSettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + AttackSettingsPath);
            return settings;
        }

        /// <summary>Ловушки перед оградой (18.12): добавить недостающие (по id), существующие не трогать.</summary>
        private static void SyncTraps(NightAttackSettings settings, ItemDatabase items)
        {
            var specs = new (string id, int power, (string, int)[] cost)[]
            {
                ("stakes", 2, C(("wood", 4))),
                ("wire", 4, C(("metal", 3), ("cloth", 1))),
            };
            bool changed = false;
            foreach (var (id, power, cost) in specs)
            {
                if (settings.GetTrap(id) != null)
                {
                    continue;
                }
                var trap = new TrapData { id = id, nameKey = "trap." + id + ".name", power = power };
                foreach (var (itemId, count) in cost)
                {
                    ItemData item = items.GetById(itemId);
                    if (item != null)
                    {
                        trap.cost.Add(new ItemStack(item, count));
                    }
                }
                settings.traps.Add(trap);
                changed = true;
            }
            if (settings.mineSideCost.Count == 0) // мины за забором: цена целой стороны
            {
                settings.mineSideCost.Add(new ItemStack(items.GetById("metal"), 20));
                settings.mineSideCost.Add(new ItemStack(items.GetById("fuel"), 8));
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[Survival Life] Ловушки: " + settings.traps.Count);
            }
        }

        [MenuItem("Survival Life/Create Default Buildings")]
        public static void CreateDefaultBuildings()
        {
            // Недостающие предметы (цены, продукция, изделия крафта) — существующие не трогаются
            ItemsMenu.CreateDefaultItems();
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);

            CreateDefaultFurniture(items);
            SyncTraps(GetOrCreateAttackSettings(), items);
            SurvivorsMenu.GetOrCreateSeasons(); // обогрев дровами (18.12)
            Spec[] specs = DefaultBuildings();
            var created = new List<(Spec spec, BuildingData data)>();
            int skipped = 0;

            // Проход 1: создаём недостающие ассеты
            foreach (Spec spec in specs)
            {
                string path = Folder + "/B_" + ToPascal(spec.Id) + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<BuildingData>(path);
                if (data != null)
                {
                    skipped++;
                    if (data.levels.Count < spec.Levels.Length)
                    {
                        for (int i = data.levels.Count; i < spec.Levels.Length; i++)
                        {
                            data.levels.Add(MakeLevel(spec.Levels[i], spec, items));
                        }
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: добавлены уровни, теперь {data.levels.Count}");
                    }
                    if (data.branches.Count == 0 && spec.Branches.Length > 0)
                    {
                        data.branches = MakeBranches(spec, items);
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: добавлены ветки ({data.branches.Count})");
                    }
                    if (data.retired != spec.Retired)
                    {
                        data.retired = spec.Retired;
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: больше не строится");
                    }
                    if (SyncDefense(data, spec, items))
                    {
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: обновлены огонь и патроны обороны");
                    }
                    if (spec.MaxCount == 0 && !data.IsUnlimited)
                    {
                        data.maxCount = data.extraPerHomeLevel = 0;
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: предела больше нет");
                    }
                    if (!data.IsUnlimited && spec.MaxCount > data.maxCount)
                    {
                        data.maxCount = spec.MaxCount; // частокол 8 → 12 (ограда шире)
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: максимум {data.maxCount}");
                    }
                    if (spec.ExtraPerHome > data.extraPerHomeLevel)
                    {
                        data.extraPerHomeLevel = spec.ExtraPerHome; // турели: больше с каждым Домом
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: +{data.extraPerHomeLevel} за уровень Дома");
                    }
                    if (SyncStorageBoxes(data, spec, items))
                    {
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: склад — новая вместимость, ящики еды/воды/патронов, цены");
                    }
                    if (SyncWorkplaces(data, spec))
                    {
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: обновлены рабочие места, стат работы, интерьер");
                    }
                    int addedRecipes = AddMissingRecipes(data, spec, items);
                    if (addedRecipes > 0)
                    {
                        EditorUtility.SetDirty(data);
                        Debug.Log($"[Survival Life] {spec.Id}: добавлены рецепты ({addedRecipes})");
                    }
                    continue;
                }

                data = ScriptableObject.CreateInstance<BuildingData>();
                Fill(data, spec, items);
                AssetDatabase.CreateAsset(data, path);
                created.Add((spec, data));
            }

            // Проход 2: требования (ссылаются на другие постройки, поэтому после создания всех)
            foreach (var (spec, data) in created)
            {
                data.requirements = new List<BuildingRequirement>();
                foreach (var req in spec.Requires)
                {
                    var target = AssetDatabase.LoadAssetAtPath<BuildingData>(Folder + "/B_" + ToPascal(req.id) + ".asset");
                    if (target != null)
                    {
                        data.requirements.Add(new BuildingRequirement { building = target, level = req.level });
                    }
                }
                EditorUtility.SetDirty(data);
            }

            AssetDatabase.SaveAssets();
            BuildingDatabase database = RefreshDatabase();
            Selection.activeObject = database;
            EditorGUIUtility.PingObject(database);
            Debug.Log($"[Survival Life] Постройки: создано {created.Count}, уже были {skipped}. " +
                      $"В базе всего {database.Buildings.Count}.");
        }

        private static void Fill(BuildingData data, Spec spec, ItemDatabase items)
        {
            data.id = spec.Id;
            data.devName = spec.DevName;
            data.nameKey = "building." + spec.Id + ".name";
            data.descriptionKey = "building." + spec.Id + ".desc";
            data.category = spec.Category;
            data.lotSize = spec.Lot;
            data.maxCount = spec.MaxCount;
            data.extraPerHomeLevel = spec.ExtraPerHome;
            data.builtAtStart = spec.BuiltAtStart;
            data.retired = spec.Retired;
            data.prototypeColor = spec.Color;
            data.prototypeHeight = spec.Height;
            BuildingModelsMenu.DefaultModelPlacement(data);
            data.workStat = spec.WorkStat;
            data.interiorFurniture = FurnitureList(spec);

            data.levels = new List<BuildingLevel>();
            foreach (LevelSpec l in spec.Levels)
            {
                data.levels.Add(MakeLevel(l, spec, items));
            }
            FillRecipes(data, spec, items);
            data.branches = MakeBranches(spec, items);
        }

        private static List<BuildingBranch> MakeBranches(Spec spec, ItemDatabase items)
        {
            var list = new List<BuildingBranch>();
            foreach (BranchSpec b in spec.Branches)
            {
                var branch = new BuildingBranch
                {
                    id = b.Id,
                    nameKey = "building." + spec.Id + "." + b.Id + ".name",
                    descriptionKey = "building." + spec.Id + "." + b.Id + ".desc",
                    prototypeColor = b.Color,
                };
                foreach (LevelSpec l in b.Levels)
                {
                    branch.levels.Add(MakeLevel(l, spec, items));
                }
                list.Add(branch);
            }
            return list;
        }

        private static BuildingLevel MakeLevel(LevelSpec l, Spec spec, ItemDatabase items)
        {
            {
                var level = new BuildingLevel
                {
                    buildTimeSeconds = l.Time,
                    storageCapacity = l.Storage,
                    foodCapacity = l.Food,
                    waterCapacity = l.Water,
                    ammoCapacity = l.AmmoBox,
                    requiredHomeLevel = l.HomeLevel,
                    buildSlots = l.BuildSlots,
                    producedItem = string.IsNullOrEmpty(l.Produces) ? null : items.GetById(l.Produces),
                    producedPerHour = l.PerHour,
                    productionCapacity = l.Buffer,
                    survivorSlots = l.Slots,
                    interiorWidth = l.InteriorW,
                    interiorHeight = l.InteriorH,
                    interiorBeds = l.InteriorBeds,
                    defenseHealth = l.Defense,
                    fenceHealth = l.Section,
                    defensePower = l.Fire,
                    ammoItem = string.IsNullOrEmpty(l.Ammo) ? null : items.GetById(l.Ammo),
                    ammoPerAttack = l.AmmoPerAttack,
                    raidFireFactor = l.RaidFactor,
                    turretStyle = l.Style,
                    trainMaxAim = l.TrainMaxAim,
                    trainCooldownHours = l.TrainCooldown,
                    tripSpeedBonus = l.TripSpeed,
                    tripLootBonus = l.TripLoot,
                    tripInjuryReduction = l.TripInjury,
                    tripFuel = l.TripFuel,
                    guardFireBonus = l.GuardFire,
                    warnBonusHours = l.WarnHours,
                    hordeReduction = l.Mines,
                    traderIntervalFactor = l.TraderInterval,
                    traderExtraBarters = l.TraderBarters,
                    outpostSlots = l.OutpostSlots,
                    outpostThreatCap = l.OutpostThreatCap,
                    injuryTimeFactor = l.InjuryTime,
                    healsHero = l.HeroHealCost.Length > 0,
                };
                foreach (var (id, count) in l.Upkeep)
                {
                    ItemData item = items.GetById(id);
                    if (item != null)
                    {
                        level.upkeepPerAttack.Add(new ItemStack(item, count));
                    }
                }
                foreach (var (id, count) in l.HeroHealCost)
                {
                    ItemData item = items.GetById(id);
                    if (item != null)
                    {
                        level.heroHealCost.Add(new ItemStack(item, count));
                    }
                }
                foreach (var (id, count) in l.TrainCost)
                {
                    ItemData item = items.GetById(id);
                    if (item != null)
                    {
                        level.trainCost.Add(new ItemStack(item, count));
                    }
                }
                foreach (var (id, count) in l.Cost)
                {
                    ItemData item = items.GetById(id);
                    if (item == null)
                    {
                        Debug.LogWarning("[Survival Life] Нет предмета " + id + " для цены постройки " + spec.Id);
                        continue;
                    }
                    level.cost.Add(new ItemStack(item, count));
                }
                return level;
            }
        }

        /// <summary>Старые ассеты: проставить рабочие места и стат, только если их не было (настройки в Inspector не трогаем).</summary>
        /// <summary>Огонь и патроны обороны (этап 6) — в существующие ассеты, если там ещё пусто.</summary>
        private static bool SyncDefense(BuildingData data, Spec spec, ItemDatabase items)
        {
            bool changed = false;
            for (int i = 0; i < data.levels.Count && i < spec.Levels.Length; i++)
            {
                LevelSpec l = spec.Levels[i];
                BuildingLevel level = data.levels[i];
                if (level.defensePower == 0 && l.Fire > 0)
                {
                    level.defensePower = l.Fire;
                    level.ammoItem = string.IsNullOrEmpty(l.Ammo) ? null : items.GetById(l.Ammo);
                    level.ammoPerAttack = l.AmmoPerAttack;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// Склад до 18.12 был без ящиков: уровни без ящиков получают вместимость, ящики, цену и время из спецификации.
        /// Уже настроенные (есть ящики) не трогаем — правки в ассете сохраняются.
        /// </summary>
        private static bool SyncStorageBoxes(BuildingData data, Spec spec, ItemDatabase items)
        {
            bool changed = false;
            for (int i = 0; i < data.levels.Count && i < spec.Levels.Length; i++)
            {
                LevelSpec l = spec.Levels[i];
                BuildingLevel level = data.levels[i];
                if (l.HomeLevel > 0 && level.requiredHomeLevel == 0)
                {
                    level.requiredHomeLevel = l.HomeLevel; // Склад 4 — только с Домом 3
                    changed = true;
                }
                if (l.Food + l.Water + l.AmmoBox <= 0 || level.foodCapacity + level.waterCapacity + level.ammoCapacity > 0)
                {
                    continue;
                }
                BuildingLevel fresh = MakeLevel(l, spec, items);
                level.storageCapacity = fresh.storageCapacity;
                level.foodCapacity = fresh.foodCapacity;
                level.waterCapacity = fresh.waterCapacity;
                level.ammoCapacity = fresh.ammoCapacity;
                level.cost = fresh.cost;
                level.buildTimeSeconds = fresh.buildTimeSeconds;
                changed = true;
            }
            return changed;
        }

        private static bool SyncWorkplaces(BuildingData data, Spec spec)
        {
            bool changed = false;
            if (data.workStat == SurvivorStat.None && spec.WorkStat != SurvivorStat.None)
            {
                data.workStat = spec.WorkStat;
                changed = true;
            }
            for (int i = 0; i < data.levels.Count && i < spec.Levels.Length; i++)
            {
                if (data.levels[i].survivorSlots == 0 && spec.Levels[i].Slots > 0)
                {
                    data.levels[i].survivorSlots = spec.Levels[i].Slots;
                    changed = true;
                }
                if (data.levels[i].buildSlots == 0 && spec.Levels[i].BuildSlots > 0)
                {
                    data.levels[i].buildSlots = spec.Levels[i].BuildSlots; // строители Дома (с 17.12)
                    changed = true;
                }
                if (data.levels[i].interiorWidth == 0 && spec.Levels[i].InteriorW > 0)
                {
                    data.levels[i].interiorWidth = spec.Levels[i].InteriorW;
                    data.levels[i].interiorHeight = spec.Levels[i].InteriorH;
                    changed = true;
                }
            }
            // Новая мебель из набора — в конец списка (существующую не трогаем)
            foreach (FurnitureData furniture in FurnitureList(spec))
            {
                if (!data.interiorFurniture.Contains(furniture))
                {
                    data.interiorFurniture.Add(furniture);
                    changed = true;
                }
            }
            return changed;
        }

        // ---------- Мебель ----------

        private const string FurnitureFolder = "Assets/_Project/Data/Furniture";

        /// <summary>Мебель по умолчанию: создаётся, если нет (существующую не трогаем).</summary>
        private static void CreateDefaultFurniture(ItemDatabase items)
        {
            if (!AssetDatabase.IsValidFolder(FurnitureFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Furniture");
            }
            CreateFurniture(items, "bed", "Кровать", 1, 2, 1, new Color(0.45f, 0.55f, 0.75f), ("wood", 5), ("cloth", 3));
            // 18.12: куда девать дерево, металл и ткань. Эффекты — FurnitureData (одна печь и верстак на лагерь)
            Setup(CreateFurniture(items, "stove", "Печь", 1, 1, 0, new Color(0.35f, 0.33f, 0.32f), ("metal", 20), ("parts", 4)),
                f => { f.maxCount = 1; f.roomHeight = 1.1f; f.heatingFactor = 0.5f; f.moodPerMeal = 1f; });
            Setup(CreateFurniture(items, "table", "Стол", 2, 1, 0, new Color(0.6f, 0.45f, 0.3f), ("wood", 15), ("cloth", 4)),
                f => { f.maxCount = 2; f.roomHeight = 0.75f; f.moodPerMeal = 1f; });
            Setup(CreateFurniture(items, "shelves", "Полки с припасами", 1, 1, 0, new Color(0.5f, 0.38f, 0.25f), ("wood", 20), ("metal", 5)),
                f => { f.maxCount = 4; f.roomHeight = 1.8f; f.foodBoxBonus = 100; f.waterBoxBonus = 100; });
            Setup(CreateFurniture(items, "workbench", "Верстак", 2, 1, 0, new Color(0.45f, 0.4f, 0.32f), ("wood", 25), ("metal", 15), ("parts", 5)),
                f => { f.maxCount = 1; f.roomHeight = 0.9f; f.craftSpeedBonus = 0.25f; });
            AssetDatabase.SaveAssets();
        }

        /// <summary>Эффекты новой мебели (существующую — null — не трогаем: правки в Inspector сохраняются).</summary>
        private static void Setup(FurnitureData data, System.Action<FurnitureData> setup)
        {
            if (data == null)
            {
                return;
            }
            setup(data);
            EditorUtility.SetDirty(data);
        }

        /// <summary>Создать мебель, если нет. Возвращает новую или null (уже была).</summary>
        private static FurnitureData CreateFurniture(ItemDatabase items, string id, string devName, int width, int height, int beds,
            Color color, params (string id, int count)[] cost)
        {
            string path = FurnitureFolder + "/F_" + ToPascal(id) + ".asset";
            if (AssetDatabase.LoadAssetAtPath<FurnitureData>(path) != null)
            {
                return null;
            }
            var data = ScriptableObject.CreateInstance<FurnitureData>();
            data.id = id;
            data.devName = devName;
            data.nameKey = "furniture." + id + ".name";
            data.width = width;
            data.height = height;
            data.beds = beds;
            data.color = color;
            foreach (var (itemId, count) in cost)
            {
                ItemData item = items.GetById(itemId);
                if (item != null)
                {
                    data.cost.Add(new ItemStack(item, count));
                }
            }
            AssetDatabase.CreateAsset(data, path);
            Debug.Log("[Survival Life] Создана мебель " + path);
            return data;
        }

        private static List<FurnitureData> FurnitureList(Spec spec)
        {
            var list = new List<FurnitureData>();
            foreach (string id in spec.Furniture)
            {
                var data = AssetDatabase.LoadAssetAtPath<FurnitureData>(FurnitureFolder + "/F_" + ToPascal(id) + ".asset");
                if (data != null)
                {
                    list.Add(data);
                }
            }
            return list;
        }

        private static void FillRecipes(BuildingData data, Spec spec, ItemDatabase items)
        {
            data.recipes = new List<CraftRecipe>();
            AddMissingRecipes(data, spec, items);
        }

        /// <summary>Добавить рецепты из набора, которых ещё нет у постройки (по id). Существующие не трогает.</summary>
        private static int AddMissingRecipes(BuildingData data, Spec spec, ItemDatabase items)
        {
            if (data.recipes == null)
            {
                data.recipes = new List<CraftRecipe>();
            }
            int added = 0;
            foreach (RecipeSpec r in spec.Recipes)
            {
                if (data.GetRecipe(r.Id) != null)
                {
                    continue;
                }
                ItemData output = items.GetById(r.Output);
                if (output == null)
                {
                    Debug.LogWarning("[Survival Life] Нет предмета " + r.Output + " для рецепта " + r.Id);
                    continue;
                }
                var recipe = new CraftRecipe
                {
                    id = r.Id,
                    category = r.Category,
                    output = output,
                    outputCount = r.Count,
                    craftTimeSeconds = r.Time,
                    minLevel = r.MinLevel,
                    needsEngineer = r.Engineer,
                    upgradeFrom = string.IsNullOrEmpty(r.From) ? null : items.GetById(r.From),
                    extraOutput = new ItemStack(string.IsNullOrEmpty(r.Extra.id) ? null : items.GetById(r.Extra.id), r.Extra.count),
                };
                foreach (var (id, count) in r.Cost)
                {
                    ItemData item = items.GetById(id);
                    if (item == null)
                    {
                        Debug.LogWarning("[Survival Life] Нет предмета " + id + " для цены рецепта " + r.Id);
                        continue;
                    }
                    recipe.cost.Add(new ItemStack(item, count));
                }
                data.recipes.Add(recipe);
                added++;
            }
            return added;
        }

        [MenuItem("Survival Life/Refresh Building Database")]
        private static void RefreshDatabaseMenu()
        {
            BuildingDatabase database = RefreshDatabase();
            Selection.activeObject = database;
            Debug.Log("[Survival Life] BuildingDatabase обновлена: " + database.Buildings.Count + " построек.");
        }

        public static BuildingDatabase RefreshDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<BuildingDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<BuildingDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }

            List<BuildingData> all = AssetDatabase.FindAssets("t:" + nameof(BuildingData))
                .Select(guid => AssetDatabase.LoadAssetAtPath<BuildingData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(b => b != null)
                .OrderBy(b => b.category)
                .ThenBy(b => b.id)
                .ToList();

            foreach (IGrouping<string, BuildingData> duplicate in all.GroupBy(b => b.id).Where(g => g.Count() > 1))
            {
                Debug.LogError("[Survival Life] Одинаковый id «" + duplicate.Key + "» у построек: " +
                               string.Join(", ", duplicate.Select(b => b.name)));
            }

            database.SetBuildings(all);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            return database;
        }

        private static string ToPascal(string id)
        {
            return string.Concat(id.Split('_').Where(p => p.Length > 0)
                .Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        }
    }
}
