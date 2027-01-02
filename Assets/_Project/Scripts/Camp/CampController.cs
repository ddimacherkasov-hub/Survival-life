using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Можно ли строить/улучшать и если нет — почему.</summary>
    public enum BuildCheck
    {
        Ok,
        LotBusy,
        WrongLot,
        MaxCount,
        Requirement,
        MaxLevel,
        NotEnoughResources,
        /// <summary>Нет свободного участка подходящего типа.</summary>
        NoFreeLot,
        /// <summary>Герой далеко от участка — нужно подойти.</summary>
        TooFar,
        /// <summary>Следующий уровень — на выбор (ветки): нужно указать ветку.</summary>
        BranchRequired,
        /// <summary>Переоборудование: уже на этой ветке.</summary>
        SameBranch,
        /// <summary>Участок закрыт: откроется с более высоким уровнем Дома.</summary>
        LotLocked,
        /// <summary>Все строители заняты: одновременно идёт столько строек, сколько позволяет Дом.</summary>
        BuildersBusy,
        /// <summary>Застава: откроется после финала истории деда.</summary>
        FinaleLocked,
        /// <summary>Рецепт умеет только инженер, а Норы в лагере ещё нет.</summary>
        EngineerNeeded,
    }

    public struct BuildCheckResult
    {
        public BuildCheck Code;
        /// <summary>Для Requirement — какое требование не выполнено.</summary>
        public BuildingRequirement MissingRequirement;

        public bool Ok => Code == BuildCheck.Ok;

        public BuildCheckResult(BuildCheck code, BuildingRequirement missing = null)
        {
            Code = code;
            MissingRequirement = missing;
        }
    }

    /// <summary>Производство постройки на текущем уровне.</summary>
    public struct ProductionInfo
    {
        public ItemData Item;
        public float PerHour;
        public int Capacity;
        /// <summary>Сколько целых штук можно забрать.</summary>
        public int Stored;

        /// <summary>Множитель сезона (огород зимой — 0: не растёт, но накопленное можно забрать).</summary>
        public float SeasonFactor;

        public bool Active => Item != null && Capacity > 0;
    }

    /// <summary>Крафт на участке: что делается, сколько осталось, готово ли.</summary>
    public struct CraftInfo
    {
        public CraftRecipe Recipe;
        public int Count;
        public float RemainingSeconds;
        public float Progress;

        public bool Active => Recipe != null;
        public bool Ready => Active && RemainingSeconds <= 0f;
    }

    /// <summary>
    /// Лагерь на сцене базы: участки, выбор тапом, строительство и улучшения,
    /// эффекты построек (вместимость склада, производство).
    /// Состояние (что где стоит, таймеры) живёт в <see cref="GameSession.Camp"/> и переживает рейды;
    /// таймеры — в реальном времени (UTC), стройка идёт, даже пока игрок в рейде.
    /// Действия (строить, улучшить, собрать) — только когда герой рядом с участком;
    /// смотреть окно постройки можно издалека.
    /// </summary>
    public partial class CampController : MonoBehaviour
    {
        [SerializeField] private BaseCameraController cameraController;
        [SerializeField] private BuildingDatabase buildingDatabase;
        [Tooltip("Баланс выживших: бонус работников")]
        [SerializeField] private SurvivorSettings survivorSettings;
        [Tooltip("Какие слои считаются при тапе по миру")]
        [SerializeField] private LayerMask tapMask = ~0;
        [SerializeField] private float tapMaxDistance = 200f;
        [Tooltip("Как часто проверять таймеры, секунд")]
        [SerializeField] private float timerCheckInterval = 0.25f;

        [Header("Герой")]
        [Tooltip("Герой на базе. Пусто — действия доступны отовсюду (как раньше)")]
        [SerializeField] private Transform hero;
        [Tooltip("С какого расстояния до края участка (м) герой может с ним работать")]
        [SerializeField] private float interactDistance = 1.2f;

        private readonly List<BuildingLot> lots = new List<BuildingLot>();
        private DayCycle dayCycle;
        private readonly HashSet<string> readyCrafts = new HashSet<string>();
        private float nextTimerCheck;

        public IReadOnlyList<BuildingLot> Lots => lots;
        public BuildingDatabase Buildings => buildingDatabase;
        public BuildingLot Selected { get; private set; }
        /// <summary>Постройка, для которой игрок сейчас выбирает участок (null — режима нет).</summary>
        public BuildingData Placing { get; private set; }
        /// <summary>Ближайший участок, до которого герой дотягивается (null — нет такого).</summary>
        public BuildingLot NearbyLot { get; private set; }
        public Transform Hero => hero;

        private GameSession Session => GameSession.Instance;
        private CampState State => Session.Camp;

        /// <summary>Выбран другой участок (null — выбор снят).</summary>
        public event Action<BuildingLot> SelectionChanged;

        /// <summary>На участке что-то поменялось: начали/закончили стройку.</summary>
        public event Action<BuildingLot> LotChanged;

        /// <summary>Начался (постройка) или закончился (null) выбор участка для постройки.</summary>
        public event Action<BuildingData> PlacementChanged;

        /// <summary>Герой подошёл к другому участку (null — отошёл от всех).</summary>
        public event Action<BuildingLot> NearbyLotChanged;

        private void Awake()
        {
            GetComponentsInChildren(true, lots);
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<BaseCameraController>();
            }
            dayCycle = FindAnyObjectByType<DayCycle>();
        }

        private void OnEnable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped += OnTapped;
            }
        }

        private void OnDisable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped -= OnTapped;
            }
        }

        private void Start()
        {
            EnsureFence(); // до стартовых построек: по ним видно, новая ли игра
            InitializeNewGame();
            CreateYardLots();
            WarnUnknownLots();
            CompleteFinishedConstructions(); // то, что достроилось, пока были в рейде / игра была закрыта
            UpdateProduction();               // и что наросло за это время
            UpdateHeroWounds();
            EnsureInteriors();
            RecalculateStorageCapacity();
            foreach (BuildingLot lot in lots)
            {
                ShowLot(lot);
            }
            lastHomeLevel = HomeLevel;
        }

        private void Update()
        {
            UpdateNearbyLot();
            if (Time.unscaledTime >= nextTimerCheck)
            {
                nextTimerCheck = Time.unscaledTime + timerCheckInterval;
                CompleteFinishedConstructions();
                UpdateProduction();
                UpdateHeroWounds();
                UpdateCrafts();
                RefreshFinaleLocks();
                StopMovingIfBlocked();
            }
        }

        // ---------- Запросы ----------

        public BuildingLot GetLot(string lotId) => lots.Find(l => l.Id == lotId);

        /// <summary>Расстояние от героя до края участка по земле (0 — герой на участке).</summary>
        public float DistanceToHero(BuildingLot lot)
        {
            if (hero == null || lot == null)
            {
                return 0f;
            }
            if (IsFence(lot))
            {
                return DistanceToFence();
            }
            Vector3 offset = hero.position - lot.Center;
            float dx = Mathf.Max(0f, Mathf.Abs(offset.x) - lot.Footprint.x * 0.5f);
            float dz = Mathf.Max(0f, Mathf.Abs(offset.z) - lot.Footprint.y * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Жильё, внутри которого герой (ставит LivingRooms): комната далеко от участка, но герой — «у постройки».</summary>
        public BuildingLot HeroRoom { get; set; }

        /// <summary>Герой достаточно близко, чтобы работать с участком (героя нет — всегда да).</summary>
        public bool IsHeroNear(BuildingLot lot)
        {
            return hero == null || (lot != null && (lot == HeroRoom || DistanceToHero(lot) <= (IsFence(lot) ? fenceReach : interactDistance)));
        }

        public LotState GetState(BuildingLot lot) => lot != null ? State.Get(lot.Id) : null;

        /// <summary>Сколько секунд до конца стройки на участке (0 — стройки нет или готово).</summary>
        public float RemainingSeconds(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? state.RemainingSeconds(DateTime.UtcNow) : 0f;
        }

        public float Progress(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? state.Progress(DateTime.UtcNow) : 1f;
        }

        /// <summary>Что и сколько производит постройка на участке (уровень ≥ 1).</summary>
        public ProductionInfo GetProduction(BuildingLot lot)
        {
            LotState state = GetState(lot);
            BuildingLevel level = LevelData(state);
            if (level == null)
            {
                return default;
            }
            float season = dayCycle != null ? dayCycle.ProductionFactor(level.producedItem) : 1f;
            return new ProductionInfo
            {
                Item = level.producedItem,
                SeasonFactor = season,
                PerHour = HarvestRate(level, WorkBonus(lot)) * season,
                Capacity = level.productionCapacity,
                Stored = Mathf.FloorToInt(state.stored),
            };
        }

        /// <summary>Забрать накопленное на склад (сколько влезет). Возвращает, сколько забрали.</summary>
        public int Collect(BuildingLot lot)
        {
            if (!IsHeroNear(lot))
            {
                return 0;
            }
            LotState state = GetState(lot);
            ProductionInfo info = GetProduction(lot);
            if (state == null || !info.Active || info.Stored <= 0)
            {
                return 0;
            }
            int added = Session.AddToStash(info.Item, info.Stored);
            if (added <= 0)
            {
                return 0;
            }
            state.stored = Mathf.Max(0f, state.stored - added);
            Session.AddStat(GameSession.StatHarvested, added, false);
            Debug.Log($"[Camp] Собрано: {info.Item.id} ×{added} с {lot.Id}");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            return added;
        }

        // ---------- Радиовышка ----------

        /// <summary>id постройки, в которую ставят детали радио.</summary>
        public const string RadioTowerId = "radio_tower";

        /// <summary>Радиовышка, достроенная хотя бы до 1-го уровня, — сюда ставят детали радио.</summary>
        public bool IsRadioTower(BuildingLot lot)
        {
            return lot != null && !lot.IsEmpty && lot.Level >= 1 && lot.Building.id == RadioTowerId;
        }

        /// <summary>Детали радио по порядку локаций (из базы локаций): деталь → на какой локации её охраняет босс.</summary>
        public List<(ItemData part, LocationData from)> RadioPartsInOrder()
        {
            var list = new List<(ItemData, LocationData)>();
            LocationDatabase locations = Session.Locations;
            if (locations == null)
            {
                return list;
            }
            foreach (LocationData location in locations.Locations)
            {
                if (location != null && location.radioPartReward != null)
                {
                    list.Add((location.radioPartReward, location));
                }
            }
            return list;
        }

        /// <summary>Поставить деталь радио со склада в вышку (герой должен стоять у вышки).</summary>
        public bool TryInstallRadioPart(BuildingLot lot, ItemData part)
        {
            if (!IsRadioTower(lot) || !IsHeroNear(lot) || !RadioPartsInOrder().Exists(p => p.part == part) ||
                !Session.InstallRadioPart(part))
            {
                return false;
            }
            LotChanged?.Invoke(lot);
            return true;
        }

        /// <summary>Склад (постройка, дающая вместимость), достроенный хотя бы до 1-го уровня — сюда разгружают рюкзак.</summary>
        public bool IsStorage(BuildingLot lot)
        {
            if (lot == null || lot.IsEmpty || lot.Level < 1)
            {
                return false;
            }
            BuildingLevel level = lot.Building.GetLevel(lot.Level, lot.Branch);
            return level != null && level.storageCapacity > 0;
        }

        /// <summary>Сложить добычу и лишнее из рюкзака героя на склад (герой должен стоять у склада). Возвращает, сколько положено.</summary>
        public int Unload(BuildingLot lot)
        {
            if (!IsHeroNear(lot) || !IsStorage(lot) || Session.LootTotal <= 0)
            {
                return 0;
            }
            int moved = Session.UnloadLoot();
            Debug.Log($"[Camp] Разгружено на склад: {moved} шт., осталось добычи {Session.LootTotal}");
            LotChanged?.Invoke(lot);
            return moved;
        }

        // ---------- Лазарет ----------

        /// <summary>Какую долю обычного времени лежат раненые: 1 — лазарета нет.</summary>
        public float InjuryTimeFactor
        {
            get
            {
                float best = 1f;
                foreach (LotState state in State.lots)
                {
                    float factor = LevelData(state)?.injuryTimeFactor ?? 0f;
                    if (factor > 0f)
                    {
                        best = Mathf.Min(best, factor);
                    }
                }
                return best;
            }
        }

        /// <summary>Сколько лежать раненому, в тиках: обычный срок с поправкой на лазарет.</summary>
        public long InjuryTicks(float hours) => (long)(hours * InjuryTimeFactor * TimeSpan.TicksPerHour);

        /// <summary>Лазарет достроили — тем, кто уже лежит, остаток срока тоже короче.</summary>
        private void ShortenInjuries(float factor, long sinceTicks)
        {
            foreach (SurvivorState survivor in State.survivors)
            {
                long left = survivor.injuredUntilUtcTicks - sinceTicks;
                if (left > 0)
                {
                    survivor.injuredUntilUtcTicks = sinceTicks + (long)(left * factor);
                }
            }
        }

        // ---------- Крафт ----------

        /// <summary>Рецепты постройки на участке (пусто — не крафтит).</summary>
        public IReadOnlyList<CraftRecipe> RecipesOf(BuildingLot lot)
        {
            return lot != null && !lot.IsEmpty ? lot.Building.recipes : (IReadOnlyList<CraftRecipe>)Array.Empty<CraftRecipe>();
        }

        public CraftInfo GetCraft(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state == null || !state.HasCraft || lot.IsEmpty)
            {
                return default;
            }
            CraftRecipe recipe = lot.Building.GetRecipe(state.craftRecipeId);
            if (recipe == null)
            {
                return default;
            }
            float remaining = state.CraftRemainingSeconds(DateTime.UtcNow);
            return new CraftInfo
            {
                Recipe = recipe,
                Count = state.craftCount,
                RemainingSeconds = remaining,
                Progress = state.craftDurationSeconds > 0f ? 1f - remaining / state.craftDurationSeconds : 1f,
            };
        }

        /// <summary>Можно ли начать крафт: постройка достроена до нужного уровня, свободна, хватает ресурсов (без проверки расстояния).</summary>
        public BuildCheckResult CanCraft(BuildingLot lot, CraftRecipe recipe)
        {
            if (lot == null || lot.IsEmpty || recipe == null || !lot.Building.recipes.Contains(recipe))
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (lot.Level < recipe.minLevel)
            {
                return new BuildCheckResult(BuildCheck.Requirement,
                    new BuildingRequirement { building = lot.Building, level = recipe.minLevel });
            }
            if (recipe.needsEngineer && !NoraAtHome.IsHere)
            {
                return new BuildCheckResult(BuildCheck.EngineerNeeded);
            }
            LotState state = GetState(lot);
            if (lot.IsConstructing || (state != null && state.HasCraft))
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            if (!Session.HasForCamp(recipe.cost) || (recipe.upgradeFrom != null && Session.CountOwned(recipe.upgradeFrom) <= 0))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        /// <summary>Начать крафт: списать цену со склада (улучшение забирает и саму вещь), запустить таймер (реальное время).</summary>
        public bool TryCraft(BuildingLot lot, CraftRecipe recipe)
        {
            if (!IsHeroNear(lot) || !CanCraft(lot, recipe).Ok || !Session.TryPayForCamp(recipe.cost))
            {
                return false;
            }
            if (recipe.upgradeFrom != null)
            {
                Session.TakeForUpgrade(recipe.upgradeFrom);
            }
            LotState state = State.GetOrCreate(lot.Id);
            float seconds = CraftTime(lot, recipe); // скорость — по работникам на момент запуска
            state.StartCraft(recipe.id, recipe.outputCount, seconds, DateTime.UtcNow);
            Debug.Log($"[Camp] Крафт: {recipe.id} ×{recipe.outputCount} на {lot.Id}, {seconds:0} с");
            readyCrafts.Remove(lot.Id);
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            UpdateCrafts(); // время 0 — готово сразу
            return true;
        }

        /// <summary>Улучшенную вещь герой сразу надевает, если это место у него пустое. Обычный крафт идёт на склад.</summary>
        public bool WearsCraft(CraftInfo info) =>
            info.Active && info.Recipe.upgradeFrom != null && Session.CanWearNow(info.Recipe.output);

        /// <summary>
        /// Есть куда забрать готовое: на героя или на склад. Когда получаем две вещи сразу (разборка оружия), на складе
        /// должно хватить места для обеих: частями их не отдаём.
        /// </summary>
        public bool HasRoomForCraft(CraftInfo info)
        {
            if (!info.Active)
            {
                return false;
            }
            return info.Recipe.HasExtra
                ? Session.Fits(new[] { new ItemStack(info.Recipe.output, info.Count), info.Recipe.extraOutput })
                : WearsCraft(info) || Session.FreeFor(info.Recipe.output) > 0;
        }

        /// <summary>Забрать готовое на склад, сколько влезет (улучшенное — на героя). Возвращает, сколько забрали.</summary>
        public int CollectCraft(BuildingLot lot)
        {
            CraftInfo info = GetCraft(lot);
            if (!IsHeroNear(lot) || !info.Ready || !HasRoomForCraft(info))
            {
                return 0;
            }
            LotState state = GetState(lot);
            int added;
            if (WearsCraft(info))
            {
                Session.Wear(info.Recipe.output);
                added = 1;
            }
            else
            {
                added = Session.AddToStash(info.Recipe.output, info.Count);
            }
            if (added <= 0)
            {
                return 0;
            }
            state.craftCount -= added;
            Session.AddStat(GameSession.StatCrafted, added, false);
            if (info.Recipe.HasExtra)
            {
                Session.AddToStash(info.Recipe.extraOutput.item, info.Recipe.extraOutput.count);
            }
            if (state.craftCount <= 0)
            {
                Session.AddStat(GameSession.StatCraftBatches, 1, false);
                state.ClearCraft();
                readyCrafts.Remove(lot.Id);
            }
            Debug.Log($"[Camp] Забрано из крафта: {info.Recipe.output.id} ×{added} с {lot.Id}");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            return added;
        }

        /// <summary>Отладка: доделать крафт мгновенно.</summary>
        public void DebugFinishCraft(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state != null && state.HasCraft)
            {
                state.craftFinishUtcTicks = DateTime.UtcNow.Ticks;
                UpdateCrafts();
            }
        }

        /// <summary>Крафт, закончившийся только что (в том числе пока были в рейде), — значок «готово» и событие.</summary>
        private void UpdateCrafts()
        {
            DateTime now = DateTime.UtcNow;
            foreach (LotState state in State.lots)
            {
                if (!state.HasCraft || state.CraftRemainingSeconds(now) > 0f || readyCrafts.Contains(state.lotId))
                {
                    continue;
                }
                readyCrafts.Add(state.lotId);
                BuildingLot lot = GetLot(state.lotId);
                if (lot != null)
                {
                    Debug.Log($"[Camp] Крафт готов: {state.craftRecipeId} на {state.lotId}");
                    ShowLot(lot);
                    LotChanged?.Invoke(lot);
                }
            }
        }

        /// <summary>Отладка: промотать производство постройки на N часов вперёд.</summary>
        public void DebugSkipProduction(BuildingLot lot, float hours)
        {
            LotState state = GetState(lot);
            if (state == null || state.productionUtcTicks == 0)
            {
                return;
            }
            state.productionUtcTicks -= (long)(hours * TimeSpan.TicksPerHour);
            UpdateProduction();
            LotChanged?.Invoke(lot);
        }

        /// <summary>Постройки, которые вообще ставятся на этот участок (по типу участка).</summary>
        public List<BuildingData> BuildingsFor(BuildingLot lot)
        {
            var result = new List<BuildingData>();
            if (buildingDatabase == null || lot == null)
            {
                return result;
            }
            foreach (BuildingData data in buildingDatabase.Buildings)
            {
                if (data != null && lot.CanHost(data) && !data.retired && data.MaxLevel > 0)
                {
                    result.Add(data);
                }
            }
            return result;
        }

        public BuildCheckResult CanBuild(BuildingLot lot, BuildingData data)
        {
            if (lot == null || data == null || data.retired || !lot.CanHost(data) || data.MaxLevel == 0)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (!lot.IsEmpty)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            if (!IsLotOpen(lot))
            {
                return new BuildCheckResult(BuildCheck.LotLocked);
            }
            return CheckBuildingRules(data);
        }

        /// <summary>Можно ли поставить постройку хоть куда-нибудь (для меню построек).</summary>
        public BuildCheckResult CanBuildAnywhere(BuildingData data)
        {
            if (data == null || data.retired || data.MaxLevel == 0)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            BuildCheckResult rules = CheckBuildingRules(data);
            if (rules.Code == BuildCheck.MaxCount || rules.Code == BuildCheck.Requirement)
            {
                return rules;
            }
            if (YardPlan.IsYard(data.lotSize))
            {
                if (YardFull(data))
                {
                    return new BuildCheckResult(LockedLotHomeLevel(data) > 0 ? BuildCheck.LotLocked : BuildCheck.NoFreeLot);
                }
                return FindPlace(data.lotSize, Vector2.zero, out _) ? rules : new BuildCheckResult(BuildCheck.NoFreeLot);
            }
            if (CountFreeLots(data) == 0)
            {
                // Свободные есть, но закрыты — подскажем, какой Дом нужен (застава — после финала истории деда)
                if (data.lotSize == LotSize.Outpost && !FinaleDone)
                {
                    return new BuildCheckResult(BuildCheck.FinaleLocked);
                }
                return new BuildCheckResult(LockedLotHomeLevel(data) > 0 ? BuildCheck.LotLocked : BuildCheck.NoFreeLot);
            }
            return rules;
        }

        /// <summary>Сколько свободных открытых участков подходит постройке.</summary>
        public int CountFreeLots(BuildingData data)
        {
            int count = 0;
            foreach (BuildingLot lot in lots)
            {
                if (lot.IsEmpty && lot.CanHost(data) && IsLotOpen(lot))
                {
                    count++;
                }
            }
            return count;
        }

        // ---------- Участки по уровню Дома и строители ----------

        public const string HouseId = "house";

        private int lastHomeLevel;

        /// <summary>Уровень Дома (достроенный; не меньше 1).</summary>
        public int HomeLevel => Mathf.Max(1, State.MaxBuiltLevel(HouseId));

        /// <summary>
        /// Открыт ли участок: занятый — всегда; свободный — если Дом не ниже <see cref="BuildingLot.HomeLevel"/>.
        /// В играх, начатых до версии сохранения 25, все участки открыты (<see cref="CampState.allLotsOpen"/>).
        /// </summary>
        public bool IsLotOpen(BuildingLot lot)
        {
            if (lot != null && lot.RequiresFinale && !FinaleDone)
            {
                return !lot.IsEmpty; // застава — только после финала истории деда (старые игры тоже)
            }
            return lot != null && (!lot.IsEmpty || State.allLotsOpen || lot.HomeLevel <= HomeLevel);
        }

        /// <summary>История деда закончилась (вылечен, отпустили или не спасли) — открыта застава у дороги.</summary>
        public bool FinaleDone => State.grandpa != null && State.grandpa.stage >= GrandpaState.Cured;

        private bool lastFinaleDone;

        /// <summary>Финал случился — перекрасить участки заставы (зовёт OutpostZone и проверка таймеров).</summary>
        public void RefreshFinaleLocks()
        {
            bool done = FinaleDone;
            if (done == lastFinaleDone)
            {
                return;
            }
            lastFinaleDone = done;
            foreach (BuildingLot lot in lots)
            {
                if (lot.RequiresFinale)
                {
                    lot.SetLocked(!IsLotOpen(lot));
                    LotChanged?.Invoke(lot);
                }
            }
        }

        /// <summary>Какой уровень Дома откроет ближайший закрытый свободный участок под постройку (0 — таких нет).</summary>
        public int LockedLotHomeLevel(BuildingData data)
        {
            if (data != null && YardPlan.IsYard(data.lotSize))
            {
                BuildingData house = buildingDatabase != null ? buildingDatabase.GetById(HouseId) : null;
                for (int level = HomeLevel + 1; house != null && level <= house.MaxLevel; level++)
                {
                    if (YardLimitAt(level) > YardLimit)
                    {
                        return level;
                    }
                }
                return 0;
            }
            int best = 0;
            foreach (BuildingLot lot in lots)
            {
                if (lot.IsEmpty && lot.CanHost(data) && !IsLotOpen(lot) && !lot.RequiresFinale &&
                    (best == 0 || lot.HomeLevel < best))
                {
                    best = lot.HomeLevel;
                }
            }
            return best;
        }

        /// <summary>Сколько строек может идти одновременно: столько строителей даёт уровень Дома (не меньше 1).</summary>
        public int BuildSlots
        {
            get
            {
                LotState house = State.lots.Find(l => l.buildingId == HouseId && l.level > 0);
                BuildingLevel level = LevelData(house);
                return Mathf.Max(1, level != null ? level.buildSlots : 1);
            }
        }

        /// <summary>Сколько строек и улучшений идёт сейчас.</summary>
        public int ActiveConstructions => State.lots.FindAll(l => l.IsConstructing).Count;

        /// <summary>Все строители заняты — новую стройку не начать.</summary>
        public bool BuildersBusy => ActiveConstructions >= BuildSlots;

        /// <summary>Дом улучшили — перекрасить участки и сообщить, сколько открылось.</summary>
        private void RefreshLocks()
        {
            foreach (BuildingLot lot in lots)
            {
                lot.SetLocked(!IsLotOpen(lot));
            }
            int home = HomeLevel;
            if (home > lastHomeLevel && lastHomeLevel > 0)
            {
                if (YardLimitAt(home) > YardLimitAt(lastHomeLevel))
                {
                    YardGrew?.Invoke(home, YardLimitAt(home));
                }
            }
            lastHomeLevel = home;
        }

        /// <summary>Сколько таких построек уже есть (включая строящиеся).</summary>
        public int CountBuildings(BuildingData data) => data != null ? State.CountBuildings(data.id) : 0;

        /// <summary>Сколько таких построек можно иметь при нынешнем Доме (турелей с каждым уровнем Дома больше).</summary>
        public int MaxCountOf(BuildingData data) => data != null ? data.MaxCountAt(HomeLevel) : 0;

        /// <summary>Правила, не зависящие от участка: лимит, требования, ресурсы.</summary>
        private BuildCheckResult CheckBuildingRules(BuildingData data)
        {
            if (State.CountBuildings(data.id) >= MaxCountOf(data))
            {
                return new BuildCheckResult(BuildCheck.MaxCount);
            }
            foreach (BuildingRequirement req in data.requirements)
            {
                if (req?.building != null && State.MaxBuiltLevel(req.building.id) < req.level)
                {
                    return new BuildCheckResult(BuildCheck.Requirement, req);
                }
            }
            if (BuildersBusy)
            {
                return new BuildCheckResult(BuildCheck.BuildersBusy);
            }
            if (!Session.HasForCamp(data.GetLevel(1).cost))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        /// <summary>Можно ли улучшить. На развилке (ветки) нужно указать branchId.</summary>
        public BuildCheckResult CanUpgrade(BuildingLot lot, string branchId = null)
        {
            if (lot == null || lot.IsEmpty)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (lot.IsConstructing)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            bool fork = lot.Building.BranchesAfter(lot.Level);
            if (fork && lot.Building.GetBranch(branchId) == null)
            {
                return new BuildCheckResult(BuildCheck.BranchRequired);
            }
            BuildingLevel next = lot.Building.GetLevel(lot.Level + 1, fork ? branchId : lot.Branch);
            if (next == null)
            {
                return new BuildCheckResult(BuildCheck.MaxLevel);
            }
            if (next.requiredHomeLevel > HomeLevel)
            {
                // Как требование постройки: «Нужно: Дом ур. N» (Склад 4 — только с Домом 3)
                BuildingData house = buildingDatabase != null ? buildingDatabase.GetById(HouseId) : null;
                return new BuildCheckResult(BuildCheck.Requirement,
                    house != null ? new BuildingRequirement { building = house, level = next.requiredHomeLevel } : null);
            }
            if (BuildersBusy)
            {
                return new BuildCheckResult(BuildCheck.BuildersBusy);
            }
            if (!Session.HasForCamp(next.cost))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        // ---------- Действия ----------

        /// <summary>Начать постройку на пустом участке: списать цену со склада, запустить таймер.</summary>
        public bool TryBuild(BuildingLot lot, BuildingData data)
        {
            if (!IsHeroNear(lot) || !CanBuild(lot, data).Ok)
            {
                return false;
            }
            BuildingLevel level = data.GetLevel(1);
            if (!Session.TryPayForCamp(level.cost))
            {
                return false;
            }

            LotState state = State.GetOrCreate(lot.Id);
            state.buildingId = data.id;
            state.level = 0;
            state.StartConstruction(1, BuildSeconds(level), DateTime.UtcNow);
            AfterChange(lot, state);
            return true;
        }

        /// <summary>Начать улучшение до следующего уровня (на развилке — по ветке branchId).</summary>
        public bool TryUpgrade(BuildingLot lot, string branchId = null)
        {
            if (!IsHeroNear(lot) || !CanUpgrade(lot, branchId).Ok)
            {
                return false;
            }
            bool fork = lot.Building.BranchesAfter(lot.Level);
            BuildingLevel next = lot.Building.GetLevel(lot.Level + 1, fork ? branchId : lot.Branch);
            if (!Session.TryPayForCamp(next.cost))
            {
                return false;
            }

            LotState state = State.GetOrCreate(lot.Id);
            state.targetBranch = fork ? branchId : null;
            state.StartConstruction(lot.Level + 1, BuildSeconds(next), DateTime.UtcNow);
            AfterChange(lot, state);
            return true;
        }

        /// <summary>
        /// Переоборудовать на другую ветку (огнемёт ↔ миниган): цена и время первого уровня той ветки.
        /// Пока идёт переделка, постройка работает как последний основной уровень (турель — спаренная).
        /// </summary>
        public BuildCheckResult CanRefit(BuildingLot lot, string branchId)
        {
            if (lot == null || lot.IsEmpty || string.IsNullOrEmpty(lot.Branch))
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (lot.IsConstructing)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            BuildingBranch branch = lot.Building.GetBranch(branchId);
            if (branch == null || branch.levels.Count == 0)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (branchId == lot.Branch)
            {
                return new BuildCheckResult(BuildCheck.SameBranch);
            }
            if (BuildersBusy)
            {
                return new BuildCheckResult(BuildCheck.BuildersBusy);
            }
            if (!Session.HasForCamp(branch.levels[0].cost))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        public bool TryRefit(BuildingLot lot, string branchId)
        {
            if (!IsHeroNear(lot) || !CanRefit(lot, branchId).Ok)
            {
                return false;
            }
            BuildingLevel first = lot.Building.GetBranch(branchId).levels[0];
            if (!Session.TryPayForCamp(first.cost))
            {
                return false;
            }
            LotState state = State.GetOrCreate(lot.Id);
            int forkLevel = lot.Building.levels.Count;
            state.level = forkLevel; // на время переделки — последний основной уровень
            state.targetBranch = branchId;
            state.StartConstruction(forkLevel + 1, BuildSeconds(first), DateTime.UtcNow);
            Debug.Log($"[Camp] Переоборудование {state.buildingId} на {lot.Id}: {state.branch} → {branchId}");
            AfterChange(lot, state);
            return true;
        }

        /// <summary>
        /// Что вернётся на склад при отмене стройки: полная цена того, что строится (первый уровень, улучшение,
        /// ветка или переоборудование). Пусто — отменять нечего.
        /// </summary>
        public List<ItemStack> CancelRefund(BuildingLot lot)
        {
            LotState state = GetState(lot);
            BuildingData data = lot != null ? lot.Building : null;
            if (state == null || data == null || !state.IsConstructing)
            {
                return new List<ItemStack>();
            }
            BuildingLevel building = data.GetLevel(state.targetLevel,
                !string.IsNullOrEmpty(state.targetBranch) ? state.targetBranch : state.branch);
            return building != null ? building.cost : new List<ItemStack>();
        }

        /// <summary>
        /// Отменить стройку: ресурсы — обратно на склад (что не влезло — в рюкзак героя), участок — как был:
        /// первая стройка — пустой, улучшение — прежний уровень, переоборудование — прежняя ветка. Нужно подойти.
        /// </summary>
        public bool TryCancelConstruction(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state == null || !state.IsConstructing || !IsYardLot(lot) && !IsHeroNear(lot))
            {
                return false;
            }
            List<ItemStack> refund = new List<ItemStack>(CancelRefund(lot));
            int forkLevel = lot.Building.levels.Count;
            bool refit = !string.IsNullOrEmpty(state.branch) && !string.IsNullOrEmpty(state.targetBranch) &&
                         state.level == forkLevel;
            if (state.level == 0)
            {
                Vacate(state); // первая стройка — участок снова пуст
            }
            else
            {
                if (refit)
                {
                    state.level = forkLevel + 1; // переоборудование — прежняя ветка
                }
                state.targetLevel = state.level;
                state.targetBranch = null;
                state.finishUtcTicks = 0;
                state.durationSeconds = 0f;
            }
            foreach (ItemStack stack in refund)
            {
                int added = Session.AddToStash(stack.item, stack.count);
                if (added < stack.count)
                {
                    Session.AddToCarried(stack.item, stack.count - added); // склад полон — в рюкзак, не пропадёт
                }
            }
            Debug.Log($"[Camp] Стройка отменена: {lot.Building.id} на {lot.Id}");
            ShowLot(lot);
            if (lot.IsEmpty && IsYardLot(lot))
            {
                RemoveYardLot(lot);
                Session.Save();
                return true;
            }
            RefreshLocks();
            LotChanged?.Invoke(lot);
            Session.Save();
            return true;
        }

        /// <summary>Данные текущего уровня постройки на участке (с учётом ветки). null — пусто или строится впервые.</summary>
        public BuildingLevel LevelOf(BuildingLot lot) => LevelData(GetState(lot));

        /// <summary>Отладка: достроить мгновенно.</summary>
        public void DebugFinishNow(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state == null || !state.IsConstructing)
            {
                return;
            }
            state.finishUtcTicks = DateTime.UtcNow.Ticks;
            CompleteFinishedConstructions();
        }

        /// <summary>
        /// Меню построек: начать выбор участка для постройки. Подходящие свободные участки мигают,
        /// камера летит к ближайшему. Тап по такому участку — стройка.
        /// </summary>
        public bool BeginPlacement(BuildingData data)
        {
            if (!CanBuildAnywhere(data).Ok)
            {
                return false;
            }
            Moving = null;
            if (YardPlan.IsYard(data.lotSize))
            {
                StartYardPlacing(data);
                return true;
            }
            StartChoosing(data, cameraController != null ? cameraController.Focus : Vector3.zero);
            return true;
        }

        /// <summary>Выбор места во дворе: дальше ведёт <see cref="YardPlacer"/>.</summary>
        private void StartYardPlacing(BuildingData data)
        {
            ClearSelection();
            Placing = data;
            if (!TryGetComponent(out YardPlacer placer))
            {
                placer = gameObject.AddComponent<YardPlacer>();
            }
            placer.Begin(this, cameraController);
            PlacementChanged?.Invoke(data);
        }

        /// <summary>Режим выбора участка: подходящие мигают, камера — к ближайшему от focus.</summary>
        private void StartChoosing(BuildingData data, Vector3 focus)
        {
            ClearSelection();
            Placing = data;

            BuildingLot nearest = null;
            float best = float.MaxValue;
            foreach (BuildingLot lot in lots)
            {
                bool fits = CanPlaceAt(lot);
                lot.SetPlacementHighlight(fits);
                float distance = (lot.Center - focus).sqrMagnitude;
                if (fits && distance < best)
                {
                    best = distance;
                    nearest = lot;
                }
            }
            if (nearest != null && cameraController != null)
            {
                cameraController.MoveTo(nearest.Center);
            }
            PlacementChanged?.Invoke(data);
        }

        /// <summary>Подходит ли участок тому, что сейчас ставят или переставляют.</summary>
        public bool CanPlaceAt(BuildingLot lot)
        {
            if (Placing == null || lot == null)
            {
                return false;
            }
            return Moving != null ? CanMoveTo(Moving, lot) : lot.IsEmpty && lot.CanHost(Placing) && IsLotOpen(lot);
        }

        /// <summary>Участок выбран: построить (нужно стоять рядом, иначе откроется окно участка) или переставить сюда.</summary>
        private void PlaceAt(BuildingLot lot)
        {
            BuildingData data = Placing;
            BuildingLot from = Moving;
            CancelPlacement();
            if (from == null)
            {
                TryBuild(lot, data);
                Select(lot);
            }
            else if (!TryMove(from, lot))
            {
                Select(from); // пока выбирали, что-то изменилось (начался бой) — окно скажет, что мешает
            }
        }

        public void CancelPlacement()
        {
            if (Placing == null)
            {
                return;
            }
            Placing = null;
            Moving = null;
            foreach (BuildingLot lot in lots)
            {
                lot.SetPlacementHighlight(false);
            }
            PlacementChanged?.Invoke(null);
        }

        /// <summary>Выбрать участок и плавно навести на него камеру.</summary>
        public void SelectAndFocus(BuildingLot lot)
        {
            Select(lot);
            if (lot != null && cameraController != null)
            {
                cameraController.MoveTo(lot.Center);
            }
        }

        public void Select(BuildingLot lot)
        {
            if (lot == Selected)
            {
                return;
            }
            if (Selected != null)
            {
                Selected.SetSelected(false);
            }
            Selected = lot;
            if (Selected != null)
            {
                Selected.SetSelected(true);
            }
            SelectionChanged?.Invoke(Selected);
        }

        public void ClearSelection() => Select(null);

        /// <summary>
        /// Кнопка «Действие» (E): открыть/закрыть окно участка, у которого стоит герой.
        /// В режиме выбора участка — построить выбранную постройку здесь, если участок подходит.
        /// </summary>
        public void Interact()
        {
            if (IsYardPlacing)
            {
                return; // место во дворе подтверждает своя кнопка (PlacementBar)
            }
            BuildingLot lot = NearbyLot;
            if (lot == null)
            {
                return;
            }
            if (CanPlaceAt(lot))
            {
                PlaceAt(lot);
                return;
            }
            if (CanUnloadAtNearby)
            {
                Unload(lot);
                Select(lot);
                return;
            }
            Select(Selected == lot ? null : lot);
        }

        /// <summary>Действие «Сложить добычу»: герой у склада, есть что сложить и есть место.</summary>
        public bool CanUnloadAtNearby => IsStorage(NearbyLot) && Session.CanUnloadLoot;

        /// <summary>Действие «Построить здесь» доступно (режим выбора участка + герой у подходящего участка).</summary>
        public bool CanPlaceAtNearby => CanPlaceAt(NearbyLot);

        // ---------- Внутреннее ----------

        private void UpdateNearbyLot()
        {
            if (hero == null)
            {
                return;
            }
            // Пока выбирают место для постройки, подходящие участки важнее: малый участок не перебивает место у ограды
            // Строго «меньше»: при равенстве (герой в проходе между двумя участками) берём первый по списку
            UpdateFenceAnchor();
            BuildingLot nearest = null;
            bool nearestFits = false;
            float best = interactDistance + 0.001f;
            foreach (BuildingLot lot in lots)
            {
                float distance = DistanceToHero(lot);
                if (distance > interactDistance || IsFence(lot))
                {
                    continue;
                }
                bool fits = CanPlaceAt(lot);
                if ((fits && !nearestFits) || (fits == nearestFits && distance < best))
                {
                    best = distance;
                    nearest = lot;
                    nearestFits = fits;
                }
            }
            if (nearest == null && Placing == null && FenceLot != null && IsHeroNear(FenceLot))
            {
                nearest = FenceLot; // забор — когда рядом больше ничего нет
            }
            if (nearest == NearbyLot)
            {
                return;
            }
            if (NearbyLot != null)
            {
                NearbyLot.SetNearby(false);
            }
            NearbyLot = nearest;
            if (NearbyLot != null)
            {
                NearbyLot.SetNearby(true);
            }
            NearbyLotChanged?.Invoke(NearbyLot);
        }

        /// <summary>Новая игра: ставим стартовые постройки (дом, склад) на их участки.</summary>
        private void InitializeNewGame()
        {
            if (State.initialized)
            {
                return;
            }
            foreach (YardPlan.Place place in yardPlan.places)
            {
                if (place.start != null && State.Get(place.id) == null)
                {
                    LotState yard = State.GetOrCreate(place.id);
                    yard.buildingId = place.start.id;
                    yard.level = yard.targetLevel = 1;
                    yard.PutAt(place.position);
                }
            }
            foreach (BuildingLot lot in lots)
            {
                BuildingData start = lot.StartBuilding;
                if (start == null || !lot.CanHost(start) || State.Get(lot.Id) != null)
                {
                    continue;
                }
                LotState state = State.GetOrCreate(lot.Id);
                state.buildingId = start.id;
                state.level = 1;
                state.targetLevel = 1;
            }
            State.initialized = true;
            Session.Save();
        }

        /// <summary>В сохранении есть участки, которых нет на сцене (переименовали/удалили в генераторе).</summary>
        private void WarnUnknownLots()
        {
            foreach (LotState state in State.lots)
            {
                if (GetLot(state.lotId) == null)
                {
                    Debug.LogWarning($"[Camp] В сохранении участок «{state.lotId}» ({state.buildingId}), " +
                                     "которого нет на сцене. id участков менять нельзя!");
                }
            }
        }

        private void CompleteFinishedConstructions()
        {
            DateTime now = DateTime.UtcNow;
            bool anyCompleted = false;
            foreach (LotState state in State.lots)
            {
                if (!state.IsConstructing || state.RemainingSeconds(now) > 0f)
                {
                    continue;
                }

                // Производство до момента окончания — по старому уровню, дальше — по новому
                long finishedAt = Math.Min(state.finishUtcTicks, now.Ticks);
                AccrueProduction(state, finishedAt);
                float injuryBefore = InjuryTimeFactor;
                Session.RecoverHero(finishedAt, injuryBefore); // до окончания стройки рана заживала по-старому
                state.CompleteConstruction();
                float injuryAfter = InjuryTimeFactor;
                if (injuryAfter < injuryBefore)
                {
                    ShortenInjuries(injuryAfter / injuryBefore, finishedAt);
                }
                state.productionUtcTicks = finishedAt;
                state.damage = 0f; // новый уровень — целая
                if (state.buildingId == FenceId)
                {
                    MendFence();
                }
                anyCompleted = true;

                BuildingLot lot = GetLot(state.lotId);
                if (lot != null)
                {
                    Debug.Log($"[Camp] Готово: {state.buildingId} ур. {state.level} на {state.lotId}");
                    ShowLot(lot);
                    LotChanged?.Invoke(lot);
                }
            }
            if (anyCompleted)
            {
                EnsureInteriors();
                RecalculateStorageCapacity();
                RefreshLocks(); // Дом подрос — новые участки
                Session.Save();
            }
        }

        /// <summary>Досчитать производство всех построек до текущего момента и обновить значки «готово».</summary>
        private void UpdateProduction()
        {
            long now = DateTime.UtcNow.Ticks;
            foreach (LotState state in State.lots)
            {
                if (state.level < 1)
                {
                    continue;
                }
                AccrueProduction(state, now);
                BuildingLot lot = GetLot(state.lotId);
                if (lot != null)
                {
                    UpdateReadyMarker(lot, state);
                }
            }
        }

        /// <summary>Сколько даёт за час без сезона. Одна формула для окна и для самого производства, чтобы не разошлись.</summary>
        private float HarvestRate(BuildingLevel level, float work) => HarvestRate(level, work, ManagerFoodBonus(level.producedItem), CourseBonus(SettlementCourse.Harvest));

        /// <summary>Та же формула для комнат бункера: прибавки управляющего и курса передаёт тот, кто их знает.</summary>
        public static float HarvestRate(BuildingLevel level, float work, float manager, float course) => level.producedPerHour * (1f + work) * (1f + manager) *
            (1f + course) * (level.producedItem != null && level.producedItem.id == WaterId ? 1f + LastingGifts.Value(LastingGifts.RiverPump) : 1f);

        private const string WaterId = "water"; // «Речной насос» Ирэн качает только воду

        private void AccrueProduction(LotState state, long untilTicks)
        {
            BuildingLevel level = LevelData(state);
            if (level == null || level.producedItem == null)
            {
                state.productionUtcTicks = untilTicks;
                return;
            }
            float perHour = HarvestRate(level, WorkBonus(state.lotId));
            if (dayCycle == null || dayCycle.Seasons == null || state.productionUtcTicks <= 0)
            {
                state.AccrueProduction(untilTicks, perHour, level.productionCapacity);
                return;
            }
            // По кускам между сменами сезона: у каждого куска свой множитель (и пока игра была закрыта)
            int guard = 64;
            while (state.productionUtcTicks < untilTicks && guard-- > 0)
            {
                long from = state.productionUtcTicks;
                long segmentEnd = Math.Min(untilTicks, dayCycle.NextSeasonChangeReal(from));
                if (segmentEnd <= from)
                {
                    segmentEnd = untilTicks;
                }
                float factor = dayCycle.SeasonDataAtReal(from)?.ProductionFactor(level.producedItem) ?? 1f;
                state.AccrueProduction(segmentEnd, perHour * factor, level.productionCapacity);
            }
            if (state.productionUtcTicks < untilTicks)
            {
                state.productionUtcTicks = untilTicks;
            }
        }

        // ---------- Работники ----------

        public SurvivorSettings SurvivorSettings => survivorSettings;

        /// <summary>Сколько рабочих мест: у не-жилых построек с производством или крафтом — survivorSlots уровня.</summary>
        public int WorkplacesOf(BuildingLot lot)
        {
            LotState state = GetState(lot);
            BuildingLevel level = LevelData(state);
            BuildingData data = lot != null ? lot.Building : null;
            if (level == null || data == null || data.category == BuildingCategory.Living)
            {
                return 0;
            }
            bool useful = (level.producedItem != null && level.producedPerHour > 0f) || data.recipes.Count > 0;
            return useful ? level.survivorSlots : 0;
        }

        public List<SurvivorState> WorkersOf(BuildingLot lot)
        {
            return lot == null ? new List<SurvivorState>() : WorkersOf(lot.Id);
        }

        private List<SurvivorState> WorkersOf(string lotId)
        {
            return State.survivors.FindAll(s => s.WorkLotId == lotId);
        }

        /// <summary>Подходящий постройке стат работника.</summary>
        public SurvivorStat WorkStatOf(BuildingLot lot) => lot != null && lot.Building != null ? lot.Building.workStat : SurvivorStat.None;

        /// <summary>Ускорение от одного работника (0.3 = +30%).</summary>
        public float WorkerBonus(SurvivorState survivor, SurvivorStat stat)
        {
            if (survivorSettings == null || survivor == null)
            {
                return 0f;
            }
            return survivorSettings.workBonusBase + survivorSettings.workBonusPerStat * StatWithGear(survivor, stat);
        }

        /// <summary>Суммарное ускорение постройки от работников (0.5 = +50%).</summary>
        public float WorkBonus(BuildingLot lot) => lot == null ? 0f : WorkBonus(lot.Id);

        private float WorkBonus(string lotId)
        {
            BuildingLot lot = GetLot(lotId);
            SurvivorStat stat = WorkStatOf(lot);
            float bonus = 0f;
            foreach (SurvivorState survivor in State.survivors)
            {
                if (survivor.WorkLotId == lotId)
                {
                    bonus += WorkerBonus(survivor, stat);
                }
            }
            return bonus;
        }

        /// <summary>Время крафта с учётом работников.</summary>
        public float CraftTime(BuildingLot lot, CraftRecipe recipe)
        {
            // Работники, верстак в Доме и толковый управляющий
            return recipe == null ? 0f : recipe.craftTimeSeconds / ((1f + WorkBonus(lot) + FurnitureCraftBonus) * (1f + ManagerBonus(SurvivorStat.Wits)) * (1f + CourseBonus(SettlementCourse.Build)));
        }

        /// <summary>Кого посоветовать на эту работу: свободный с лучшим подходящим статом. null — некого.</summary>
        public SurvivorState BestFreeWorker(BuildingLot lot)
        {
            SurvivorStat stat = WorkStatOf(lot);
            SurvivorState best = SurvivorPick.Best(State.survivors, s => StatWithGear(s, stat), false);
            return best != null && best.IsFree ? best : null;
        }

        /// <summary>
        /// Поставить на работу того, кого выбрал игрок. Он уходит со своего прежнего места. Рабочее место одно и занято —
        /// меняются: прежний работник освобождается. Мест несколько и все заняты — сначала надо кого-то снять.
        /// </summary>
        public bool TryAssignWorker(BuildingLot lot, SurvivorState survivor)
        {
            int places = WorkplacesOf(lot);
            if (places <= 0 || survivor == null || !State.survivors.Contains(survivor) || !survivor.IsAvailable || survivor.WorkLotId == lot.Id)
            {
                return false;
            }
            List<SurvivorState> workers = WorkersOf(lot);
            if (workers.Count >= places && places > 1)
            {
                return false;
            }
            AccrueProduction(State.GetOrCreate(lot.Id), DateTime.UtcNow.Ticks); // до смены скорости — по старой
            if (workers.Count >= places)
            {
                ClearJob(workers[0]);
            }
            ClearJob(survivor);
            survivor.job = SurvivorState.LotJobPrefix + lot.Id;
            Debug.Log($"[Camp] {survivor.name} работает: {lot.Building.id} ({lot.Id})");
            OnWorkersChanged(lot);
            return true;
        }

        /// <summary>Снять выжившего с работы (перед уходом из лагеря, переназначением).</summary>
        public void ClearJob(SurvivorState survivor)
        {
            string lotId = survivor != null ? survivor.WorkLotId : null;
            if (lotId == null)
            {
                if (survivor != null)
                {
                    if (survivor.IsManager)
                    {
                        AccrueAll(); // производство досчитывается с его прибавкой
                    }
                    survivor.job = string.Empty;
                }
                return;
            }
            LotState state = State.lots.Find(l => l.lotId == lotId);
            if (state != null)
            {
                AccrueProduction(state, DateTime.UtcNow.Ticks);
            }
            survivor.job = string.Empty;
            OnWorkersChanged(GetLot(lotId));
        }

        private void OnWorkersChanged(BuildingLot lot)
        {
            if (lot != null)
            {
                LotChanged?.Invoke(lot);
            }
            Session.NotifySurvivorsChanged();
            Session.Save();
        }

        /// <summary>Вместимость склада = сумма вместимостей достроенных уровней всех построек.</summary>
        /// <summary>Вместимость склада и число кроватей (жильё) по достроенным постройкам.</summary>
        private void RecalculateStorageCapacity()
        {
            int capacity = 0, food = 0, water = 0, ammo = 0;
            int beds = 0;
            foreach (LotState state in State.lots)
            {
                BuildingLevel level = LevelData(state);
                if (level != null)
                {
                    capacity += level.storageCapacity;
                    food += level.foodCapacity;
                    water += level.waterCapacity;
                    ammo += level.ammoCapacity;
                    BuildingData data = buildingDatabase.GetById(state.buildingId);
                    if (data != null && data.category == BuildingCategory.Living)
                    {
                        // С интерьером (Дом) — по расставленной мебели, иначе (Палатка) — по уровню
                        beds += InteriorLayout.HasInterior(level) ? InteriorLayout.Beds(state, data) : level.survivorSlots;
                    }
                }
            }
            // Полки в Доме — к ящикам еды и воды (только когда склад уже есть)
            if (food > 0 || water > 0)
            {
                (int shelfFood, int shelfWater) = FurnitureBoxBonus();
                food += shelfFood;
                water += shelfWater;
            }
            Session.SetStashCapacity(capacity, food, water, ammo);
            if (State.bedCapacity != beds)
            {
                State.bedCapacity = beds;
                BedsChanged?.Invoke();
            }
        }

        /// <summary>Кроватей в лагере (Дом, Палатки — достроенные уровни).</summary>
        public int BedCapacity => State.bedCapacity;

        /// <summary>Число кроватей изменилось (достроили жильё).</summary>
        public event Action BedsChanged;

        /// <summary>Данные достроенного уровня постройки на участке (null — пусто или ещё строится впервые).</summary>
        private BuildingLevel LevelData(LotState state)
        {
            if (state == null || state.level < 1 || buildingDatabase == null)
            {
                return null;
            }
            BuildingData data = buildingDatabase.GetById(state.buildingId);
            return data != null ? data.GetLevel(state.level, state.branch) : null;
        }

        private void UpdateReadyMarker(BuildingLot lot, LotState state)
        {
            BuildingLevel level = LevelData(state);
            bool ready = level != null && level.producedItem != null && state.stored >= 1f;
            ItemData item = ready ? level.producedItem : null;
            // Готовый крафт — тоже значок (иконка изделия)
            CraftInfo craft = GetCraft(lot);
            if (!ready && craft.Ready)
            {
                item = craft.Recipe.output;
            }
            lot.SetReadyMarker(item);
        }

        private void AfterChange(BuildingLot lot, LotState state)
        {
            Debug.Log($"[Camp] Стройка: {state.buildingId} → ур. {state.targetLevel} на {lot.Id}, " +
                      $"{state.durationSeconds:0} с");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            CompleteFinishedConstructions(); // время 0 — готово сразу
        }

        private void ShowLot(BuildingLot lot)
        {
            LotState state = State.Get(lot.Id);
            BuildingData data = state != null && buildingDatabase != null
                ? buildingDatabase.GetById(state.buildingId)
                : null;
            if (state != null && !string.IsNullOrEmpty(state.buildingId) && data == null)
            {
                Debug.LogWarning($"[Camp] Неизвестная постройка «{state.buildingId}» на участке {lot.Id}", lot);
            }
            lot.SetProgressSource(() => Progress(lot));
            lot.Show(data, state?.level ?? 0, state != null && state.IsConstructing, state?.branch);
            lot.SetLocked(!IsLotOpen(lot));
            lot.SetDamage(DamageFraction(lot));
            lot.SetTrap(state?.trapId);
            UpdateReadyMarker(lot, state);
        }

        private const float FenceTapHeight = 2f; // невидимая стена выше забора

        private void OnTapped(Vector2 screenPosition)
        {
            Camera cam = cameraController.Camera;
            if (cam == null || IsYardPlacing)
            {
                return;
            }

            Ray ray = cam.ScreenPointToRay(screenPosition);
            BuildingLot lot = null;
            if (Physics.Raycast(ray, out RaycastHit hit, tapMaxDistance, tapMask, QueryTriggerInteraction.Ignore))
            {
                lot = hit.collider.GetComponentInParent<BuildingLot>();
                if (lot == null && FenceLot != null && hit.point.y < FenceTapHeight && hit.collider.name.StartsWith("Fence"))
                {
                    lot = FenceLot; // нажали на сам забор (столкновения — у невидимых стен)
                }
            }

            if (Placing != null)
            {
                // Режим выбора участка: реагируем только на подходящие участки
                if (CanPlaceAt(lot))
                {
                    PlaceAt(lot);
                    cameraController.MoveTo(lot.Center);
                }
                return;
            }
            Select(lot);
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(BaseCameraController controller, BuildingDatabase database)
        {
            cameraController = controller;
            buildingDatabase = database;
        }

        public void SetSurvivorSettingsInEditor(SurvivorSettings settings)
        {
            survivorSettings = settings;
        }

        public void SetHeroInEditor(Transform heroTransform)
        {
            hero = heroTransform;
        }
#endif
    }
}
