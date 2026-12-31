using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Survivor Settings — создаёт Data/Survivors/SurvivorSettings.asset, если его нет
    /// (существующий не трогает — баланс настраивается в Inspector). Вызывается и генератором сцены базы.
    /// </summary>
    public static class SurvivorsMenu
    {
        private const string Folder = "Assets/_Project/Data/Survivors";
        private const string SettingsPath = Folder + "/SurvivorSettings.asset";
        private const string DayCyclePath = Folder + "/DayCycleSettings.asset";
        private const string ChatterPath = Folder + "/SurvivorChatter.asset";
        private const string ExpeditionsPath = Folder + "/ExpeditionSettings.asset";
        private const string ExpeditionLootFolder = Folder + "/ExpeditionLoot";
        private const string LocationDatabasePath = "Assets/_Project/Data/Locations/LocationDatabase.asset";

        /// <summary>Сколько реплик каждой темы в Loc.cs (chatter.work.1..N и т.д.).</summary>
        private const int WorkLines = 20, ReplyLines = 10, UnhappyLines = 6, SleepLines = 12, GuardLines = 8;
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private static readonly string[] DefaultNames =
        {
            "Annie", "Walter", "Helen", "Greg", "Daisy", "Eddie", "Jane", "Zoe", "Hank", "Carol",
            "Leo", "Molly", "Nick", "Holly", "Pete", "Ruth", "Sam", "Tina", "Rose", "Ted",
            "Christie", "Roy", "June", "Earl", "Donna", "Dale", "Nora", "Clyde", "Sally", "Matt",
        };

        [MenuItem("Survival Life/Create Survivor Settings")]
        private static void CreateMenu()
        {
            Selection.activeObject = GetOrCreateSettings();
        }

        private const string LooksPath = Folder + "/SurvivorLooks.asset";

        /// <summary>Модель и имена, которым она идёт (все имена — из DefaultNames).</summary>
        private static (string skin, string trade, string[] names)[] DefaultLooks() => new[]
        {
            ("survivor_1", "workshop", new[] { "Walter", "Greg", "Hank", "Roy", "Earl", "Dale", "Clyde" }),                 // механик
            ("survivor_2", "garden", new[] { "Annie", "Daisy", "Carol", "Molly", "Tina", "Rose", "June", "Sally" }),                 // фермерша
            ("survivor_3", "", new[] { "Eddie", "Leo", "Nick", "Pete", "Sam", "Ted", "Matt" }),                   // парень в худи
            ("survivor_4", "infirmary", new[] { "Helen", "Jane", "Zoe", "Holly", "Ruth", "Christie", "Donna", "Nora" }),         // медсестра
        };

        /// <summary>Бойцы: у каждого своя модель и своё имя (SurvivorSettings.fighters).</summary>
        private static (string skin, string name)[] FighterLooks() => new[]
        {
            ("fighter_1", "Jack"), // военный
            ("fighter_2", "Kate"), // военная
            ("fighter_3", "Frank"), // полицейский
            ("fighter_4", "Emma"), // полицейская
        };

        /// <summary>
        /// Вид выживших (Data/Survivors/SurvivorLooks.asset): создать, если нет. Существующий не трогается, только
        /// подставляются недостающие модели (Survival Life → Models → Setup Skins делает их из FBX).
        /// </summary>
        public static SurvivorLooks GetOrCreateLooks()
        {
            var looks = AssetDatabase.LoadAssetAtPath<SurvivorLooks>(LooksPath);
            if (looks == null)
            {
                looks = ScriptableObject.CreateInstance<SurvivorLooks>();
                foreach ((string _, string trade, string[] names) in DefaultLooks())
                {
                    looks.looks.Add(new SurvivorLooks.Look { names = new List<string>(names), trade = trade });
                }
                AssetDatabase.CreateAsset(looks, LooksPath);
            }
            (string skin, string trade, string[] names)[] defaults = DefaultLooks();
            bool noPlaces = looks.workPlaces.Count == 0;
            if (noPlaces)
            {
                looks.workPlaces.AddRange(DefaultPlaces());
            }
            for (int i = 0; i < looks.looks.Count && i < defaults.Length; i++)
            {
                if (looks.looks[i].skin == null)
                {
                    looks.looks[i].skin = LoadSkin(defaults[i].skin);
                }
                if (looks.looks[i].wardrobe == null)
                {
                    looks.looks[i].wardrobe = WardrobeMenu.GetOrCreate(defaults[i].skin);
                }
                if (noPlaces && string.IsNullOrEmpty(looks.looks[i].trade))
                {
                    looks.looks[i].trade = defaults[i].trade; // ассет старше рабочих мест
                }
            }
            // Нора Кейн: своя модель, больше никто так не выглядит
            SurvivorLooks.Look nora = looks.looks.Find(l => l.personal && l.names.Contains(SurvivorState.NoraLook));
            if (nora == null)
            {
                looks.looks.ForEach(l => l.names.Remove(SurvivorState.NoraLook)); // раньше ходила в виде медсестры
                nora = new SurvivorLooks.Look { names = new List<string> { SurvivorState.NoraLook }, trade = "workshop", personal = true };
                looks.looks.Add(nora);
            }
            if (nora.skin == null)
            {
                nora.skin = LoadSkin(SurvivorState.NoraId);
            }
            foreach ((string skin, string name) in FighterLooks())
            {
                SurvivorLooks.Look look = looks.looks.Find(l => l.names.Contains(name));
                if (look == null)
                {
                    look = new SurvivorLooks.Look { names = new List<string> { name }, trade = string.Empty, fighter = true };
                    looks.looks.Add(look);
                }
                if (look.skin == null)
                {
                    look.skin = LoadSkin(skin);
                }
            }
            if (looks.radioOperator == null)
            {
                looks.radioOperator = LoadSkin("radio_operator");
            }
            if (looks.towerSniper == null)
            {
                looks.towerSniper = LoadSkin("tower_sniper");
            }
            EditorUtility.SetDirty(looks);
            AssetDatabase.SaveAssets();
            return looks;
        }

        /// <summary>
        /// Рабочие места от центра участка. Модели построек на любом участке повёрнуты к камере одинаково (ModelFacing.Camera),
        /// и на всех уровнях проход, наковальня и крыльцо на одном месте, поэтому точки одни на все уровни.
        /// </summary>
        private static SurvivorLooks.WorkPlace[] DefaultPlaces()
        {
            SurvivorLooks.WorkSpot Spot(float yaw, params Vector2[] way) => new SurvivorLooks.WorkSpot
                { yaw = yaw, way = System.Array.ConvertAll(way, p => new Vector3(p.x, 0f, p.y)) };
            return new[]
            {
                new SurvivorLooks.WorkPlace
                {
                    buildingId = "garden", pose = WorkPose.Dig, // через калитку в проход между грядками
                    spots =
                    {
                        Spot(270f, new Vector2(0.6f, -2.6f), new Vector2(0.6f, -1.45f), new Vector2(0.25f, -0.75f)),
                        Spot(270f, new Vector2(0.6f, -2.6f), new Vector2(0.6f, -1.45f), new Vector2(0.25f, 0.2f)),
                    },
                },
                new SurvivorLooks.WorkPlace
                {
                    buildingId = "workshop", pose = WorkPose.Repair, // у наковальни; второй — у двигателя
                    spots =
                    {
                        Spot(270f, new Vector2(-1.2f, -3.5f), new Vector2(-1.65f, -1.9f)),
                        Spot(90f, new Vector2(0.6f, -3.5f), new Vector2(0.65f, -2.1f)),
                    },
                },
                new SurvivorLooks.WorkPlace
                {
                    buildingId = "infirmary", pose = WorkPose.Heal, // перед крыльцом, у койки
                    spots =
                    {
                        Spot(250f, new Vector2(0.3f, -2.5f)),
                        Spot(215f, new Vector2(1.4f, -2.5f)),
                    },
                },
            };
        }

        private static SurvivalLife.Visual.CharacterSkin LoadSkin(string id) =>
            AssetDatabase.LoadAssetAtPath<SurvivalLife.Visual.CharacterSkin>("Assets/_Project/Data/Skins/Skin_" + id + ".asset");

        private const string SeasonsPath = "Assets/_Project/Data/Seasons/SeasonSettings.asset";

        /// <summary>
        /// Сезоны (Data/Seasons/SeasonSettings.asset): создать, если нет (существующий не трогается — баланс в Inspector).
        /// Весна обычная; лето — огород ×1.25, колодец ×0.75, воды ×1.25, ночь короче; осень — урожай ×1.5, ночь длиннее,
        /// орда ×1.15; зима — огород не растёт, колодец ×0.75, еды ×1.25, обогрев топливом, длинная ночь, орда ×0.85.
        /// </summary>
        public static SeasonSettings GetOrCreateSeasons()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SeasonSettings>(SeasonsPath);
            if (settings != null)
            {
                if (FillSeasonVisuals(settings))
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Survival Life] Сезоны: добавлен вид (свет, земля, погода)");
                }
                if (FillHeating(settings, AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath)))
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Survival Life] Сезоны: обогрев дровами осенью и зимой");
                }
                return settings;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data/Seasons"))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Seasons");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            ItemData food = items != null ? items.GetById("food_can") : null;
            ItemData water = items != null ? items.GetById("water") : null;
            settings = ScriptableObject.CreateInstance<SeasonSettings>();
            settings.heatingFuel = items != null ? items.GetById("wood") : null;
            SeasonProduction P(ItemData item, float factor) => new SeasonProduction { item = item, factor = factor };
            settings.seasons = new List<SeasonData>
            {
                new SeasonData { season = Season.Spring, nameKey = "season.spring", morningHour = 6f, nightHour = 21f },
                new SeasonData
                {
                    season = Season.Summer, nameKey = "season.summer", morningHour = 5f, nightHour = 22f,
                    production = new List<SeasonProduction> { P(food, 1.25f), P(water, 0.75f) }, waterFactor = 1.25f,
                },
                new SeasonData
                {
                    season = Season.Autumn, nameKey = "season.autumn", morningHour = 6f, nightHour = 20f,
                    production = new List<SeasonProduction> { P(food, 1.5f) }, hordeFactor = 1.15f,
                },
                new SeasonData
                {
                    season = Season.Winter, nameKey = "season.winter", morningHour = 7f, nightHour = 19f,
                    production = new List<SeasonProduction> { P(food, 0f), P(water, 0.75f) }, foodFactor = 1.25f,
                    moodCold = 10f, hordeFactor = 0.85f,
                },
            };
            FillSeasonVisuals(settings);
            FillHeating(settings, items);
            AssetDatabase.CreateAsset(settings, SeasonsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + SeasonsPath);
            return settings;
        }

        /// <summary>
        /// Обогрев (18.12, «куда девать дерево»): топят дровами — осенью 1, зимой 2 на выжившего в сутки
        /// (приём пищи раз в 8 ч: 1/3 и 2/3). Один раз (heatingVersion), дальше — в Inspector.
        /// </summary>
        private static bool FillHeating(SeasonSettings settings, ItemDatabase items)
        {
            if (settings.heatingVersion >= 1)
            {
                return false;
            }
            ItemData wood = items != null ? items.GetById("wood") : null;
            if (wood != null)
            {
                settings.heatingFuel = wood;
            }
            foreach (SeasonData season in settings.seasons)
            {
                season.heatingFuelPerMeal = season.season == Season.Winter ? 2f / 3f : season.season == Season.Autumn ? 1f / 3f : 0f;
            }
            settings.heatingVersion = 1;
            return true;
        }

        /// <summary>
        /// Вид сезонов (6.5б) — один раз (visualsVersion): лето — тёплый свет, выгоревшая трава; осень — рыжая земля,
        /// листопад; зима — холодный свет, снег на земле и в воздухе. Дальше правится в Inspector.
        /// </summary>
        private static bool FillSeasonVisuals(SeasonSettings settings)
        {
            if (settings.visualsVersion >= 1)
            {
                return false;
            }
            foreach (SeasonData s in settings.seasons)
            {
                switch (s.season)
                {
                    case Season.Spring:
                        s.sunTint = Color.white; s.sunIntensity = 1f; s.ambientIntensity = 1f;
                        s.groundColor = new Color(0.4f, 0.6f, 0.3f); s.groundAmount = 0.3f; s.weather = SeasonWeather.None;
                        break;
                    case Season.Summer:
                        s.sunTint = new Color(1f, 0.96f, 0.86f); s.sunIntensity = 1.1f; s.ambientIntensity = 1.05f;
                        s.groundColor = new Color(0.62f, 0.62f, 0.32f); s.groundAmount = 0.45f; s.weather = SeasonWeather.None;
                        break;
                    case Season.Autumn:
                        s.sunTint = new Color(1f, 0.92f, 0.8f); s.sunIntensity = 0.9f; s.ambientIntensity = 0.95f;
                        s.groundColor = new Color(0.58f, 0.42f, 0.22f); s.groundAmount = 0.6f; s.weather = SeasonWeather.Leaves;
                        break;
                    case Season.Winter:
                        s.sunTint = new Color(0.82f, 0.9f, 1f); s.sunIntensity = 0.8f; s.ambientIntensity = 1.1f;
                        s.groundColor = new Color(0.9f, 0.93f, 0.97f); s.groundAmount = 0.85f; s.weather = SeasonWeather.Snow;
                        break;
                }
            }
            settings.visualsVersion = 1;
            return true;
        }

        /// <summary>Сутки базы (Data/Survivors/DayCycleSettings.asset): создать, если нет.</summary>
        public static DayCycleSettings GetOrCreateDayCycle()
        {
            var settings = AssetDatabase.LoadAssetAtPath<DayCycleSettings>(DayCyclePath);
            if (settings != null)
            {
                return settings;
            }
            EnsureFolder();
            settings = ScriptableObject.CreateInstance<DayCycleSettings>();
            AssetDatabase.CreateAsset(settings, DayCyclePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + DayCyclePath);
            return settings;
        }

        /// <summary>
        /// Вылазки (Data/Survivors/ExpeditionSettings.asset) и их добыча (Data/Survivors/ExpeditionLoot/LT_Exp_*.asset):
        /// создать, если нет; маршруты — на все локации с боссом, которых ещё нет в списке.
        /// </summary>
        public static ExpeditionSettings GetOrCreateExpeditions()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ExpeditionSettings>(ExpeditionsPath);
            bool created = settings == null;
            if (created)
            {
                EnsureFolder();
                settings = ScriptableObject.CreateInstance<ExpeditionSettings>();
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            var locations = AssetDatabase.LoadAssetAtPath<SurvivalLife.Core.LocationDatabase>(LocationDatabasePath);
            bool changed = false;
            if (items != null && locations != null)
            {
                foreach (SurvivalLife.Core.LocationData location in locations.Locations)
                {
                    // Лагерь рейдеров — не для вылазок: банда там живёт, главарь не побеждается (9.5)
                    if (location == null || string.IsNullOrEmpty(location.bossNameKey) || settings.RouteTo(location.id) != null ||
                        location.id == SurvivalLife.Save.GameSession.RaiderCampId)
                    {
                        continue;
                    }
                    ExpeditionRoute route = DefaultRoute(location, items);
                    if (route != null)
                    {
                        settings.routes.Add(route);
                        changed = true;
                    }
                }
                settings.routes.Sort((a, b) => (a.location != null ? a.location.order : 0).CompareTo(b.location != null ? b.location.order : 0));
            }
            // Где что лежит (подсказка «не хватает: …», 18.12): локация рейда → её таблица ящиков
            if (locations != null && settings.lootSources.Count == 0)
            {
                foreach (var (locationId, table) in new[]
                {
                    ("farm_outskirts", "LT_Crate"), ("junkyard", "LT_Junkyard"), ("meat_plant", "LT_MeatPlant"),
                    ("hospital", "LT_Hospital"), ("oil_depot", "LT_OilDepot"), ("treatment_plant", "LT_TreatmentPlant"),
                    ("amusement_park", "LT_AmusementPark"),
                })
                {
                    SurvivalLife.Core.LocationData location = locations.GetById(locationId);
                    var loot = AssetDatabase.LoadAssetAtPath<LootTable>("Assets/_Project/Data/LootTables/" + table + ".asset");
                    if (location != null && loot != null)
                    {
                        settings.lootSources.Add(new LootSource { location = location, loot = loot });
                        changed = true;
                    }
                }
            }
            // Места после финала добавились позже: дописать, если их ещё нет
            foreach (var (id, file) in new[] { ("industrial_zone", "LT_Industrial"), ("military_sector", "LT_Military"), ("flooded_city", "LT_FloodedCity"), ("science_complex", "LT_Science") })
            {
                if (locations != null && locations.GetById(id) is { } late && !settings.lootSources.Exists(s => s.location == late)
                    && AssetDatabase.LoadAssetAtPath<LootTable>("Assets/_Project/Data/LootTables/" + file + ".asset") is { } lateLoot)
                {
                    settings.lootSources.Add(new LootSource { location = late, loot = lateLoot });
                    changed = true;
                }
            }
            // Аванпосты (штаб заставы, 18.12): цены — если ещё не заданы
            if (items != null && settings.outpostCost.Count == 0)
            {
                AddStacks(settings.outpostCost, items, ("wood", 30), ("metal", 20), ("parts", 5));
                changed = true;
            }
            if (items != null && settings.outpostFortCost.Count == 0)
            {
                AddStacks(settings.outpostFortCost, items, ("wood", 15), ("metal", 10));
                changed = true;
            }
            if (created)
            {
                AssetDatabase.CreateAsset(settings, ExpeditionsPath);
                Debug.Log("[Survival Life] Создан " + ExpeditionsPath);
            }
            else if (changed)
            {
                EditorUtility.SetDirty(settings);
            }
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static void AddStacks(List<ItemStack> list, ItemDatabase items, params (string id, int count)[] stacks)
        {
            foreach (var (id, count) in stacks)
            {
                ItemData item = items.GetById(id);
                if (item != null)
                {
                    list.Add(new ItemStack(item, count));
                }
            }
        }

        /// <summary>Маршрут по умолчанию: часы, шанс ранения и добыча — по характеру локации.</summary>
        private static ExpeditionRoute DefaultRoute(SurvivalLife.Core.LocationData location, ItemDatabase items)
        {
            (string id, int min, int max, float weight)[] loot;
            float hours;
            float injury;
            int minRolls = 3, maxRolls = 4;
            switch (location.id)
            {
                case "junkyard":
                    hours = 4f; injury = 0.3f;
                    loot = new[] { ("metal", 2, 4, 3f), ("parts", 1, 2, 2f), ("wood", 2, 4, 2f), ("rifle_fragment", 1, 1, 0.3f) };
                    break;
                case "meat_plant":
                    hours = 5f; injury = 0.35f;
                    loot = new[] { ("food_can", 2, 3, 3f), ("cloth", 1, 3, 2f), ("fuel", 1, 1, 1f) };
                    break;
                case "hospital":
                    hours = 6f; injury = 0.4f; minRolls = 3; maxRolls = 3;
                    loot = new[] { ("bandage", 1, 2, 3f), ("medkit", 1, 1, 1f), ("cloth", 2, 3, 2f) };
                    break;
                case "oil_depot":
                    hours = 6f; injury = 0.4f;
                    loot = new[] { ("fuel", 2, 3, 3f), ("metal", 2, 3, 2f), ("parts", 1, 1, 1f) };
                    break;
                case "treatment_plant":
                    hours = 7f; injury = 0.45f;
                    loot = new[] { ("water", 2, 4, 3f), ("parts", 1, 2, 2f), ("metal", 1, 2, 1f) };
                    break;
                case "amusement_park":
                    hours = 8f; injury = 0.5f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("wood", 2, 4, 2f), ("cloth", 2, 3, 2f), ("parts", 1, 2, 2f), ("ammo_pistol", 6, 12, 1f) };
                    break;
                case "industrial_zone":
                    hours = 9f; injury = 0.5f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("metal", 3, 5, 3f), ("parts", 2, 3, 2f), ("fuel", 1, 2, 1f), ("ammo_rifle", 8, 14, 1f) };
                    break;
                case "military_sector":
                    hours = 10f; injury = 0.55f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("ammo_rifle", 12, 22, 3f), ("parts", 2, 4, 2f), ("metal", 2, 4, 2f), ("fuel", 1, 2, 1f), ("medkit", 1, 1, 0.6f) };
                    break;
                case "flooded_city":
                    hours = 11f; injury = 0.55f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("food_can", 3, 5, 2f), ("water", 3, 5, 2f), ("parts", 2, 4, 2f), ("metal", 2, 4, 2f), ("ammo_rifle", 10, 18, 1f), ("medkit", 1, 1, 0.6f) };
                    break;
                case "science_complex": // последнее место: лекарства из лазарета и патроны охраны; сыворотки тут нет нарочно
                    hours = 12f; injury = 0.6f; minRolls = 4; maxRolls = 5;
                    loot = new[] { ("ammo_rifle_ap", 8, 14, 2f), ("ammo_rifle", 12, 20, 2f), ("bandage", 2, 3, 2f), ("medkit", 1, 1, 1.2f), ("parts", 3, 5, 2f), ("metal", 2, 4, 1f) };
                    break;
                default:
                    hours = 6f; injury = 0.4f;
                    loot = new[] { ("metal", 1, 3, 2f), ("wood", 1, 3, 2f), ("cloth", 1, 2, 1f) };
                    break;
            }
            if (!AssetDatabase.IsValidFolder(ExpeditionLootFolder))
            {
                AssetDatabase.CreateFolder(Folder, "ExpeditionLoot");
            }
            string path = ExpeditionLootFolder + "/LT_Exp_" + location.id + ".asset";
            var table = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LootTable>();
                table.minRolls = minRolls;
                table.maxRolls = maxRolls;
                foreach (var (id, min, max, weight) in loot)
                {
                    ItemData item = items.GetById(id);
                    if (item != null)
                    {
                        table.entries.Add(new LootTable.Entry { item = item, minAmount = min, maxAmount = max, weight = weight });
                    }
                }
                AssetDatabase.CreateAsset(table, path);
            }
            return new ExpeditionRoute { location = location, hours = hours, loot = table, injuryChance = injury };
        }

        /// <summary>Реплики выживших (Data/Survivors/SurvivorChatter.asset): создать, если нет; пустые списки — заполнить.</summary>
        public static SurvivorChatter GetOrCreateChatter()
        {
            var chatter = AssetDatabase.LoadAssetAtPath<SurvivorChatter>(ChatterPath);
            bool created = chatter == null;
            if (created)
            {
                EnsureFolder();
                chatter = ScriptableObject.CreateInstance<SurvivorChatter>();
            }
            bool changed = Fill(chatter.workKeys, "work", WorkLines) | Fill(chatter.replyKeys, "reply", ReplyLines) |
                           Fill(chatter.unhappyKeys, "unhappy", UnhappyLines) | Fill(chatter.sleepKeys, "sleep", SleepLines) |
                           Fill(chatter.guardKeys, "guard", GuardLines);
            if (created)
            {
                AssetDatabase.CreateAsset(chatter, ChatterPath);
                Debug.Log("[Survival Life] Создан " + ChatterPath);
            }
            else if (changed)
            {
                EditorUtility.SetDirty(chatter);
            }
            AssetDatabase.SaveAssets();
            return chatter;
        }

        private static bool Fill(List<string> keys, string topic, int count)
        {
            if (keys.Count > 0)
            {
                return false;
            }
            for (int i = 1; i <= count; i++)
            {
                keys.Add("chatter." + topic + "." + i);
            }
            return true;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Survivors");
            }
        }

        /// <summary>Подарок первому охраннику: пистолет и 20 патронов 9 мм (18.12, после плейтеста).</summary>
        private static void SetStarter(SurvivorSettings settings, ItemDatabase items)
        {
            settings.starterWeapon = items.GetById("pistol");
            settings.starterAmmo = items.GetById("ammo_pistol");
            settings.starterAmmoCount = 20;
        }

        public static SurvivorSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SurvivorSettings>(SettingsPath);
            if (settings != null)
            {
                // Поля, добавленные позже (настройки в Inspector не трогаем — только пустые)
                var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
                bool dirty = false;
                if (settings.fuel == null)
                {
                    settings.fuel = db != null ? db.GetById("fuel") : null;
                    dirty = true;
                }
                dirty = FillGear(settings, db) || dirty; // новые вещи — в конец списка, прежние строки не трогаем
                if (settings.starterWeapon == null && db != null)
                {
                    SetStarter(settings, db);
                    dirty = true;
                }
                if (dirty)
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }
                return settings;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Survivors");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            settings = ScriptableObject.CreateInstance<SurvivorSettings>();
            settings.food = items != null ? items.GetById("food_can") : null;
            settings.water = items != null ? items.GetById("water") : null;
            settings.fuel = items != null ? items.GetById("fuel") : null;
            settings.names = new List<string>(DefaultNames);
            FillGear(settings, items);
            if (items != null)
            {
                SetStarter(settings, items);
            }
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Создан " + SettingsPath);
            return settings;
        }

        /// <summary>Бонусы вещей выжившим по умолчанию: экипировка мародёра — +1 к стату, штурмовая — +2, оружие — меткость/сила и сила в охране.</summary>
        private static bool FillGear(SurvivorSettings settings, ItemDatabase items)
        {
            if (items == null)
            {
                return false;
            }
            int before = settings.gear.Count;
            void Add(string id, SurvivorStat stat, int bonus, int guardPower)
            {
                ItemData item = items.GetById(id);
                if (item != null && !settings.gear.Exists(row => row.item == item))
                {
                    settings.gear.Add(new SurvivorGearBonus { item = item, stat = stat, bonus = bonus, guardPower = guardPower });
                }
            }
            foreach (string level in new[] { "", "_2", "_3" })
            {
                foreach ((string set, int bonus) in new[] { ("_scavenger", 1), ("_assault", 2) })
                {
                    Add("helmet" + set + level, SurvivorStat.Wits, bonus, 0);
                    Add("armor" + set + level, SurvivorStat.Strength, bonus, 0);
                    Add("pants" + set + level, SurvivorStat.Endurance, bonus, 0);
                    Add("boots" + set + level, SurvivorStat.Endurance, bonus, 0);
                }
            }
            Add("pistol", SurvivorStat.Aim, 1, 2);
            Add("shotgun", SurvivorStat.Strength, 1, 4);
            Add("uzi_dual", SurvivorStat.Aim, 1, 4);
            Add("rifle", SurvivorStat.Aim, 2, 5);
            Add("assault_rifle", SurvivorStat.Aim, 2, 6);
            Add("compact_smg", SurvivorStat.Aim, 1, 5);
            Add("combat_shotgun", SurvivorStat.Strength, 2, 6);
            Add("battle_rifle", SurvivorStat.Aim, 2, 7);
            foreach ((string level, int more) in new[] { ("_2", 1), ("_3", 2) })
            {
                Add("shotgun" + level, SurvivorStat.Strength, 1, 4 + more);
                Add("uzi_dual" + level, SurvivorStat.Aim, 1, 4 + more);
                Add("compact_smg" + level, SurvivorStat.Aim, 1, 5 + more);
                Add("combat_shotgun" + level, SurvivorStat.Strength, 2, 6 + more);
                Add("battle_rifle" + level, SurvivorStat.Aim, 2, 7 + more);
                Add("rifle" + level, SurvivorStat.Aim, 2, 5 + more);
                Add("assault_rifle" + level, SurvivorStat.Aim, 2, 6 + more);
            }
            return settings.gear.Count > before;
        }
    }
}
