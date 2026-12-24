using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Save
{
    /// <summary>Итог последнего рейда (для экрана базы).</summary>
    public class RaidResult
    {
        public bool Survived;
        /// <summary>id локации рейда (может быть пустым, если рейд запущен прямо из сцены).</summary>
        public string LocationId;
        public List<ItemStack> Items = new List<ItemStack>();
        /// <summary>Погиб — пропало и то, что лежало в рюкзаке неразгруженным с прошлых рейдов.</summary>
        public List<ItemStack> Lost = new List<ItemStack>();
        /// <summary>Сколько выживших герой вывел из этого рейда (ждут у ворот).</summary>
        public int Rescued;
    }

    /// <summary>
    /// Состояние игры между сценами: склад базы, рюкзак героя (добыча, ещё не разгруженная на склад),
    /// лагерь (постройки и стройки), сборы в рейд, итог рейда.
    /// Живёт всю игру (DontDestroyOnLoad). Склад, рюкзак и лагерь сохраняются в JSON
    /// (после действий, при сворачивании и выходе из игры).
    /// </summary>
    [AutoStaticsCleanup]
    public partial class GameSession : MonoBehaviour
    {
        private const string SaveFileName = "survival_life_save.json";
        // 1 — склад; 2 — + лагерь (постройки, стройки, производство); 3 — + рюкзак героя (неразгруженная добыча);
        // 4 — + крафт в постройках (поля craft* в LotState; в старых сохранениях их нет — крафта нет);
        // 5 — + детали радио в вышке (CampState.radioParts) и выбранная локация (в старых нет — ничего не установлено);
        // 6 — + выжившие (CampState.survivors, pendingSurvivors, defeatedBosses; в старых нет — никого);
        // 7 — + радиовещание (CampState.broadcastOn, broadcastUtcTicks, visitors; в старых — выключено, гостей нет);
        // 8 — + интерьер Дома (LotState.furniture, interiorReady; в старых — нет, база расставит кровати по уровню Дома)
        // 9 — + вещи на выживших (SurvivorState.gear) и охрана (job = "guard"); в старых gear нет — пустой
        // 10 — + вылазки и ранения (SurvivorState.expeditionStartUtcTicks, injuredUntilUtcTicks; job = "expedition:локация"); в старых — 0
        // 11 — + прочность обороны (LotState.damage — потеряно прочности; в старых — 0, целые)
        // 12 — + ночные нападения (CampState.attack: когда следующее, счёт, отчёт; в старых — назначится заново)
        // 13 — + риск радио (attack.broadcastSeconds, noiseUtcTicks, report.radioBonus; в старых — 0)
        // 14 — + сезоны (calendarStartUtcTicks — начало календаря, долги сезонного расхода; в старых — весна с сегодня)
        // 15 — + задания (CampState.quests) и счётчики игры (CampState.stats); в старых — нет, задания начнутся сначала
        // 16 — + события радиовышки (CampState.radioEvent, nextRadioEventUtcTicks, radioLog); в старых — сигналов ещё не было
        // 17 — + торговец (CampState.trader); в старых — ещё не приезжал
        // 18 — + истории выживших (CampState.stories) и сезонные задания/просьбы (QuestState.seasonIndex, survivorId)
        // 19 — + заказы на рейд (CampState.nextRaidContractUtcTicks); в старых — заказов ещё не было
        // 20 — + рейдеры (CampState.raiders: угроза, гонец, налёт, украденное, отчёт о налёте); в старых — ещё не заметили лагерь
        private const int SaveVersion = 31;
        private const int EmergencyAmmo = 12;

        private static GameSession instance;

        private readonly List<ItemStack> stash = new List<ItemStack>();
        private readonly List<ItemStack> carried = new List<ItemStack>();
        private ItemDatabase database;
        private LocationDatabase locationDatabase;
        private string selectedLocationId;
        private string currentLocationId;
        private List<ItemStack> pendingLoadout;
        private bool loaded;

        public static GameSession Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[GameSession]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<GameSession>();
                }
                return instance;
            }
        }

        public IReadOnlyList<ItemStack> Stash => stash;
        /// <summary>База всех предметов (задаёт SessionBootstrap сцены).</summary>
        public ItemDatabase Items => database;
        /// <summary>Постройки на участках, идущие стройки и производство. Сохраняется в JSON.</summary>
        public CampState Camp { get; private set; } = new CampState();

        /// <summary>Склад изменился (добавили, забрали, сбросили).</summary>
        public event Action StashChanged;

        /// <summary>
        /// Рюкзак героя: добыча рейдов, которую ещё не разгрузили на складе базы.
        /// Без лимита. Уходит в рейд вместе с героем и пропадает, если он погибнет.
        /// </summary>
        public IReadOnlyList<ItemStack> Carried => carried;

        /// <summary>Рюкзак изменился (принесли из рейда, разгрузили, пропал).</summary>
        public event Action CarriedChanged;

        /// <summary>Сколько всего штук в рюкзаке.</summary>
        public int CarriedTotal => Total(carried);
        public RaidResult LastRaid { get; private set; }

        // Выжившие, выведенные в текущем рейде (RegisterRescuedSurvivor до CompleteRaid) — для итога рейда
        private int rescuedThisRaid;
        public bool HasPendingLoadout => pendingLoadout != null;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        private static string TempSavePath => SavePath + ".tmp";

        /// <summary>Есть сохранение на диске (главное меню: «Продолжить»).</summary>
        public static bool HasSaveFile => File.Exists(SavePath) || File.Exists(TempSavePath);

        /// <summary>Вызывается из SessionBootstrap в каждой сцене.</summary>
        public void Initialize(ItemDatabase itemDatabase, LocationDatabase locations = null)
        {
            if (itemDatabase != null)
            {
                database = itemDatabase;
            }
            if (locations != null)
            {
                locationDatabase = locations;
            }
            if (!loaded && database != null)
            {
                Load();
                loaded = true;
            }
        }

        // ---------- Рейд ----------

        /// <summary>Сколько и чего возьмём в рейд со склада (без изменения склада).</summary>
        public List<ItemStack> PreviewLoadout() => BuildLoadout(false);

        /// <summary>
        /// В рейд: списать сборы со склада и загрузить сцену выбранной локации
        /// (нет базы локаций — тестовая Raid_Prototype). Закрытую или несделанную локацию не запускает.
        /// </summary>
        public bool StartRaid()
        {
            LocationData location = SelectedLocation;
            string scene = SceneNames.Raid;
            if (location != null)
            {
                if (!CanStartRaid(location))
                {
                    Debug.LogWarning("[GameSession] Локация недоступна: " + location.id);
                    return false;
                }
                scene = location.sceneName;
            }
            pendingLoadout = BuildLoadout(true);
            LastRaid = null;
            currentLocationId = location != null ? location.id : null;
            Save();
            SceneManager.LoadScene(scene);
            return true;
        }

        // ---------- Локации ----------

        /// <summary>База локаций (задаёт SessionBootstrap сцены базы). В рейде может быть null.</summary>
        public LocationDatabase Locations => locationDatabase;

        /// <summary>Выбор локации изменился (или открылась новая — после установки детали радио).</summary>
        public event Action LocationsChanged;

        /// <summary>Куда пойдём: выбранная игроком; если её нет или она недоступна — первая доступная.</summary>
        public LocationData SelectedLocation
        {
            get
            {
                if (locationDatabase == null)
                {
                    return null;
                }
                LocationData selected = locationDatabase.GetById(selectedLocationId);
                if (selected != null)
                {
                    return selected;
                }
                foreach (LocationData location in locationDatabase.Locations)
                {
                    if (CanStartRaid(location))
                    {
                        return location;
                    }
                }
                return locationDatabase.Locations.Count > 0 ? locationDatabase.Locations[0] : null;
            }
        }

        public void SelectLocation(LocationData location)
        {
            if (location == null || location.id == selectedLocationId)
            {
                return;
            }
            selectedLocationId = location.id;
            LocationsChanged?.Invoke();
            Save();
        }

        /// <summary>Открыта ли локация: без требований — сразу, иначе — когда нужная деталь стоит в радиовышке.</summary>
        public bool IsLocationUnlocked(LocationData location)
        {
            if (location != null && location.id == RaiderCampId && !IsRaiderCampFound)
            {
                return false; // лагерь рейдеров — не по радио, его надо выследить (9.5)
            }
            return location != null && (location.requiredRadioPart == null || IsRadioPartInstalled(location.requiredRadioPart));
        }

        /// <summary>Не показывать в выборе рейда: лагерь рейдеров, пока его не нашли.</summary>
        public bool IsLocationHidden(LocationData location) =>
            location != null && location.id == RaiderCampId && !IsRaiderCampFound;

        /// <summary>Можно идти: открыта и сцена уже сделана (есть в Build Settings).</summary>
        public bool CanStartRaid(LocationData location)
        {
            return IsLocationUnlocked(location) && location.HasScene;
        }

        // ---------- Рейдеры (этап 9; база считает угрозу, рейд читает и сообщает) ----------

        /// <summary>Угроза банды 0–100 (шанс засады в рейде). Считает база (RaiderController), в рейде не меняется.</summary>
        public float RaiderThreat => Camp.raiders != null ? Mathf.Clamp(Camp.raiders.threat, 0f, 100f) : 0f;

        /// <summary>Рейд: убит рейдер — угроза упадёт (учтёт база по возвращении). Счётчики заданий пишет RaidStats.</summary>
        public void RegisterRaiderKill()
        {
            Camp.raiders.pendingKills++;
        }

        /// <summary>
        /// Рейд: главарь ранен и сбежал (убить его нельзя) — угроза в 0 и тишина на RaiderSettings.leaderWoundedPauseHours
        /// (учтёт база). Счётчик boss_kills:raider_camp пишет рейд. MarkBossDefeated для лагеря рейдеров не вызывать.
        /// </summary>
        public void RegisterRaiderLeaderWounded()
        {
            Camp.raiders.leaderWoundedUtcTicks = DateTime.UtcNow.Ticks;
            Save();
        }

        /// <summary>Главарь ещё зализывает раны (тишина после ранения) — для рейда, если нужно (например, лагерь без главаря).</summary>
        public bool IsRaiderLeaderRecovering =>
            Camp.raiders.leaderWoundedUtcTicks > 0 || Camp.raiders.pauseUntilUtcTicks > DateTime.UtcNow.Ticks;

        /// <summary>Что рейдеры унесли с базы (лежит у них в лагере): id предмета и сколько.</summary>
        public IReadOnlyList<ItemCount> RaiderStolen => Camp.raiders.stolen;

        /// <summary>Налёт: рейдеры унесли (шаг 9.2).</summary>
        public void AddRaiderStolen(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return;
            }
            ItemCount entry = Camp.raiders.stolen.Find(s => s.id == item.id);
            if (entry != null)
            {
                entry.count += count;
            }
            else
            {
                Camp.raiders.stolen.Add(new ItemCount { id = item.id, count = count });
            }
        }

        /// <summary>Рейд: украденное разложено по ящикам лагеря рейдеров — у рейдеров его больше нет.</summary>
        public void ClearRaiderStolen()
        {
            Camp.raiders.stolen.Clear();
        }

        /// <summary>Лагерь рейдеров найден (разведка, шаг 9.5) — можно идти.</summary>
        public bool IsRaiderCampFound => Camp.raiders.campFound;

        /// <summary>id локации «Старый карьер» (лагерь рейдеров). В сохранениях — не менять.</summary>
        public const string RaiderCampId = "raider_camp";

        /// <summary>Разведка нашла лагерь рейдеров (вызывает RaiderController).</summary>
        public void MarkRaiderCampFound()
        {
            if (!Camp.raiders.campFound)
            {
                Camp.raiders.campFound = true;
                Save();
            }
        }

        // ---------- Выжившие (для рейда) ----------

        /// <summary>Сколько выживших живёт в лагере.</summary>
        public int SurvivorCount => Camp.survivors != null ? Camp.survivors.Count : 0;

        /// <summary>Сколько спасённых ждут у ворот свободную кровать.</summary>
        public int PendingSurvivors => Camp.pendingSurvivors;

        /// <summary>Выжившие изменились (пришёл, ушёл, ждёт у ворот).</summary>
        public event Action SurvivorsChanged;

        /// <summary>
        /// Рейд: герой вывел спасённого выжившего. Он придёт к воротам лагеря и поселится,
        /// как только освободится кровать (лагерь сам разберётся). Вызывать после успешной эвакуации.
        /// </summary>
        public void RegisterRescuedSurvivor()
        {
            rescuedThisRaid++;
            Camp.pendingSurvivors++;
            AddStat(StatRescued, 1, false);
            Debug.Log("[GameSession] Спасён выживший, ждёт у ворот: " + Camp.pendingSurvivors);
            NotifySurvivorsChanged();
            Save();
        }

        /// <summary>Рейд: босс локации побеждён (нужно для вылазок выживших на зачищенные локации).</summary>
        public void MarkBossDefeated(string locationId)
        {
            if (string.IsNullOrEmpty(locationId))
            {
                return;
            }
            AddStat(StatBosses, 1, false);
            if (IsBossDefeated(locationId))
            {
                Save();
                return;
            }
            Camp.defeatedBosses.Add(locationId);
            Save();
        }

        public bool IsBossDefeated(string locationId)
        {
            return !string.IsNullOrEmpty(locationId) && Camp.defeatedBosses != null && Camp.defeatedBosses.Contains(locationId);
        }

        // ---------- Счётчики игры (для заданий, этап 8) ----------
        // Рейд может добавлять свои: AddStat("kills") и т.п. — задание с целью Stat посчитает рост с начала задания.

        public const string StatRaids = "raids";
        public const string StatRaidsSurvived = "raids_survived";
        public const string StatRescued = "rescued";
        public const string StatBosses = "bosses";
        public const string StatAttacks = "attacks";
        public const string StatAttacksRepelled = "attacks_repelled";
        public const string StatCrafted = "crafted";
        public const string StatRecruited = "recruited";
        public const string StatHouseEntered = "house_entered";
        /// <summary>Ответы на сигналы вышки, доведённые до конца (8.3).</summary>
        public const string StatRadioEvents = "radio_events";
        /// <summary>Обменов и спецпредложений у торговца.</summary>
        public const string StatTrades = "trades";
        /// <summary>Отдано дани рейдерам (этап 9).</summary>
        public const string StatRaiderTributes = "raider_tributes";
        /// <summary>Налётов рейдеров на лагерь / отбито.</summary>
        public const string StatRaiderRaids = "raider_raids";
        public const string StatRaiderRaidsRepelled = "raider_raids_repelled";
        /// <summary>Застрелено гонцов рейдеров.</summary>
        public const string StatRaiderEnvoysShot = "raider_envoys_shot";
        /// <summary>Сделок на чёрном рынке рейдеров (9.6).</summary>
        public const string StatRaiderMarketDeals = "raider_market_deals";
        /// <summary>Судьба деда (финал личной линии): вылечили / отпустили / не спасли — по 1.</summary>
        public const string StatGrandpaCured = "grandpa_cured";
        public const string StatGrandpaFarewell = "grandpa_farewell";
        public const string StatGrandpaLost = "grandpa_lost";
        /// <summary>Префикс счётчика «вернулся живым с локации»: raids_survived:junkyard.</summary>
        public const string StatRaidsSurvivedAtPrefix = StatRaidsSurvived + ":";

        /// <summary>Сколько раз вернулся живым с этой локации.</summary>
        public int RaidsSurvivedAt(string locationId) => GetStat(StatRaidsSurvivedAtPrefix + locationId);

        /// <summary>Счётчик изменился (ключ).</summary>
        public event Action<string> StatChanged;

        public int GetStat(string key)
        {
            if (string.IsNullOrEmpty(key) || Camp.stats == null)
            {
                return 0;
            }
            ItemCount entry = Camp.stats.Find(s => s.id == key);
            return entry != null ? entry.count : 0;
        }

        /// <summary>Прибавить к счётчику игры (по умолчанию — и сохранить).</summary>
        public void AddStat(string key, int amount = 1, bool save = true)
        {
            if (string.IsNullOrEmpty(key) || amount == 0)
            {
                return;
            }
            Camp.stats ??= new List<ItemCount>();
            ItemCount entry = Camp.stats.Find(s => s.id == key);
            if (entry == null)
            {
                entry = new ItemCount { id = key };
                Camp.stats.Add(entry);
            }
            entry.count += amount;
            StatChanged?.Invoke(key);
            if (save)
            {
                Save();
            }
        }

        /// <summary>Для лагеря: сообщить подписчикам, что выжившие изменились.</summary>
        public void NotifySurvivorsChanged() => SurvivorsChanged?.Invoke();

        // ---------- Радиовышка ----------

        /// <summary>
        /// Установлена ли деталь радио в радиовышку. Только чтение — для босса (не ронять деталь второй раз)
        /// и для открытия локаций.
        /// </summary>
        public bool IsRadioPartInstalled(ItemData part)
        {
            return part != null && Camp.radioParts != null && Camp.radioParts.Contains(part.id);
        }

        /// <summary>id установленных деталей радио.</summary>
        public IReadOnlyList<string> InstalledRadioParts => Camp.radioParts;

        /// <summary>
        /// Поставить деталь радио со склада в вышку (проверки «вышка построена, герой рядом» — у CampController).
        /// Деталь списывается со склада. Возвращает false, если её нет на складе или она уже стоит.
        /// </summary>
        public bool InstallRadioPart(ItemData part)
        {
            if (part == null || IsRadioPartInstalled(part) || CountInStash(part) <= 0)
            {
                return false;
            }
            if (!TryPayFromStash(new List<ItemStack> { new ItemStack(part, 1) }))
            {
                return false;
            }
            if (Camp.radioParts == null)
            {
                Camp.radioParts = new List<string>();
            }
            Camp.radioParts.Add(part.id);
            Debug.Log("[GameSession] Деталь радио установлена: " + part.id);
            LocationsChanged?.Invoke();
            Save();
            return true;
        }

        /// <summary>Рюкзак забирает сборы один раз при старте рейда.</summary>
        public List<ItemStack> TakePendingLoadout()
        {
            List<ItemStack> loadout = pendingLoadout;
            pendingLoadout = null;
            return loadout;
        }

        /// <summary>
        /// Конец рейда. Выжил — всё из рейдового рюкзака остаётся у героя (<see cref="Carried"/>):
        /// на склад попадёт, когда герой разгрузится у склада. Погиб — пропало всё, в том числе
        /// неразгруженное с прошлых рейдов.
        /// </summary>
        public void CompleteRaid(bool survived, IEnumerable<ItemStack> raidInventory)
        {
            var result = new RaidResult { Survived = survived, LocationId = currentLocationId, Rescued = rescuedThisRaid };
            rescuedThisRaid = 0;
            currentLocationId = null;
            if (!survived)
            {
                foreach (ItemStack stack in carried)
                {
                    Merge(result.Lost, stack.item, stack.count);
                }
                carried.Clear();
            }
            if (raidInventory != null)
            {
                foreach (ItemStack stack in raidInventory)
                {
                    if (stack == null || stack.IsEmpty)
                    {
                        continue;
                    }
                    Merge(result.Items, stack.item, stack.count);
                    if (survived)
                    {
                        Merge(carried, stack.item, stack.count);
                    }
                }
            }

            LastRaid = result;
            pendingLoadout = null;
            AddStat(StatRaids, 1, false);
            if (survived)
            {
                AddStat(StatRaidsSurvived, 1, false);
                if (!string.IsNullOrEmpty(result.LocationId))
                {
                    AddStat(StatRaidsSurvivedAtPrefix + result.LocationId, 1, false);
                }
            }
            CarriedChanged?.Invoke();
            Save();
        }

        /// <summary>Разгрузить рюкзак на склад (сколько влезет, остальное остаётся). Возвращает, сколько положено.</summary>
        public int UnloadCarried()
        {
            int moved = 0;
            // Приоритет разгрузки (плейтест 17–18.12): сначала то, что лежит в своих ящиках (еда, вода, патроны — у них
            // своё место), потом в общий склад — то, чего на складе меньше всего: дерево при нуле раньше, чем ткань при 99.
            // Список идёт с конца — первые в разгрузке стоят в конце.
            carried.Sort((a, b) => UnloadRank(b).CompareTo(UnloadRank(a)));
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                ItemStack stack = carried[i];
                int added = AddToStash(stack.item, stack.count);
                moved += added;
                stack.count -= added;
                if (stack.count <= 0)
                {
                    carried.RemoveAt(i);
                }
            }
            if (moved > 0)
            {
                CarriedChanged?.Invoke();
                Save();
            }
            return moved;
        }

        /// <summary>Порядок разгрузки: меньше — раньше. Ящики — первыми, в общий склад — сначала то, чего меньше.</summary>
        private int UnloadRank(ItemStack stack)
        {
            if (stack == null || stack.item == null)
            {
                return int.MaxValue;
            }
            return stack.item.Box != StashBox.General ? -1 : CountInStash(stack.item);
        }

        /// <summary>Положить в рюкзак героя (неразгруженное): возврат за отменённую стройку, когда склад полон.</summary>
        public void AddToCarried(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return;
            }
            Merge(carried, item, count);
            CarriedChanged?.Invoke();
            Save();
        }

        public void ReturnToBase()
        {
            SceneManager.LoadScene(SceneNames.Base);
        }

        // ---------- Склад ----------

        public int CountInStash(ItemData item)
        {
            ItemStack stack = stash.Find(s => s.item == item);
            return stack != null ? stack.count : 0;
        }

        /// <summary>Вместимость общего склада в штуках (без ящиков еды, воды и патронов). 0 — без лимита: лагерь ещё не открывали.</summary>
        public int StashCapacity => Camp.storageCapacity;

        /// <summary>Сколько всего штук на складе (вместе с ящиками).</summary>
        public int StashTotal => Total(stash);

        /// <summary>Сколько штук лежит в общем складе (без ящиков еды, воды и патронов).</summary>
        public int StashUsed => BoxTotal(StashBox.General);

        /// <summary>Свободно в общем складе.</summary>
        public int StashFree => BoxFree(StashBox.General);

        /// <summary>Вместимость ящика (0 — без лимита).</summary>
        public int BoxCapacity(StashBox box) => box switch
        {
            StashBox.Food => Camp.foodCapacity,
            StashBox.Water => Camp.waterCapacity,
            StashBox.Ammo => Camp.ammoCapacity,
            _ => Camp.storageCapacity,
        };

        /// <summary>Сколько штук лежит в ящике.</summary>
        public int BoxTotal(StashBox box)
        {
            int total = 0;
            foreach (ItemStack stack in stash)
            {
                if (stack != null && stack.item != null && stack.item.Box == box)
                {
                    total += stack.count;
                }
            }
            return total;
        }

        public int BoxFree(StashBox box)
        {
            int capacity = BoxCapacity(box);
            return capacity > 0 ? Mathf.Max(0, capacity - BoxTotal(box)) : int.MaxValue;
        }

        public bool IsBoxFull(StashBox box) => BoxCapacity(box) > 0 && BoxFree(box) <= 0;

        /// <summary>Сколько штук этого предмета ещё влезет (в его ящик).</summary>
        public int FreeFor(ItemData item) => item != null ? BoxFree(item.Box) : 0;

        /// <summary>
        /// Влезет ли на склад всё из incoming, если сначала забрать outgoing (обмен, награда за сданное).
        /// Считается по ящикам: место под патроны не освобождает сданное дерево.
        /// </summary>
        public bool Fits(IEnumerable<ItemStack> incoming, IEnumerable<ItemStack> outgoing = null)
        {
            var need = new Dictionary<StashBox, int>();
            if (incoming != null)
            {
                foreach (ItemStack stack in incoming)
                {
                    if (stack != null && stack.item != null && stack.count > 0)
                    {
                        need[stack.item.Box] = (need.TryGetValue(stack.item.Box, out int n) ? n : 0) + stack.count;
                    }
                }
            }
            if (outgoing != null)
            {
                foreach (ItemStack stack in outgoing)
                {
                    if (stack != null && stack.item != null && stack.count > 0 && need.ContainsKey(stack.item.Box))
                    {
                        need[stack.item.Box] -= stack.count;
                    }
                }
            }
            foreach (KeyValuePair<StashBox, int> entry in need)
            {
                if (entry.Value > 0 && entry.Value > BoxFree(entry.Key))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Влезет ли на склад хоть что-то из рюкзака.</summary>
        public bool CanUnloadSome
        {
            get
            {
                foreach (ItemStack stack in carried)
                {
                    if (stack != null && !stack.IsEmpty && FreeFor(stack.item) > 0)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>Кладёт на склад (в ящик предмета) сколько влезет. Возвращает, сколько положено.</summary>
        public int AddToStash(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return 0;
            }
            int added = Mathf.Min(count, FreeFor(item));
            if (added <= 0)
            {
                return 0;
            }
            Merge(stash, item, added);
            StashChanged?.Invoke();
            return added;
        }

        /// <summary>Вызывает база, когда меняются постройки со вместимостью: общий склад и ящики еды, воды, патронов.</summary>
        public void SetStashCapacity(int capacity, int food, int water, int ammo)
        {
            capacity = Mathf.Max(0, capacity);
            if (Camp.storageCapacity == capacity && Camp.foodCapacity == food && Camp.waterCapacity == water &&
                Camp.ammoCapacity == ammo)
            {
                return;
            }
            Camp.storageCapacity = capacity;
            Camp.foodCapacity = Mathf.Max(0, food);
            Camp.waterCapacity = Mathf.Max(0, water);
            Camp.ammoCapacity = Mathf.Max(0, ammo);
            StashChanged?.Invoke();
        }

        public int RemoveFromStash(ItemData item, int count)
        {
            ItemStack stack = stash.Find(s => s.item == item);
            if (stack == null || count <= 0)
            {
                return 0;
            }
            int removed = Mathf.Min(count, stack.count);
            stack.count -= removed;
            if (stack.count <= 0)
            {
                stash.Remove(stack);
            }
            StashChanged?.Invoke();
            return removed;
        }

        /// <summary>Хватает ли на складе всего из списка.</summary>
        public bool HasInStash(IEnumerable<ItemStack> cost)
        {
            if (cost == null)
            {
                return true;
            }
            foreach (ItemStack stack in cost)
            {
                if (stack != null && !stack.IsEmpty && CountInStash(stack.item) < stack.count)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Списывает всё из списка, только если хватает всего. Иначе ничего не трогает.</summary>
        public bool TryPayFromStash(IEnumerable<ItemStack> cost)
        {
            if (!HasInStash(cost))
            {
                return false;
            }
            if (cost != null)
            {
                foreach (ItemStack stack in cost)
                {
                    if (stack != null && !stack.IsEmpty)
                    {
                        RemoveFromStash(stack.item, stack.count);
                    }
                }
            }
            return true;
        }

        /// <summary>Отладка: по N штук каждого ресурса, еды/воды и патронов на склад.</summary>
        public void DebugAddResources(int count)
        {
            if (database == null)
            {
                return;
            }
            foreach (ItemData item in database.Items)
            {
                if (item != null && (item.category == ItemCategory.Resource ||
                                     item.category == ItemCategory.Food ||
                                     item.category == ItemCategory.Ammo))
                {
                    AddToStash(item, count);
                }
            }
            Save();
        }

        public void ResetSave()
        {
            stash.Clear();
            carried.Clear();
            Camp = new CampState();
            LastRaid = null;
            pendingLoadout = null;
            selectedLocationId = null;
            currentLocationId = null;
            loadoutPlan.Clear();
            loadoutPlanned = false;
            foreach (string path in new[] { SavePath, TempSavePath })
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            StashChanged?.Invoke();
            CarriedChanged?.Invoke();
            Debug.Log("[GameSession] Сохранение сброшено.");
        }

        // ---------- Сборы ----------
        // Игрок сам выбирает на экране сборов, что взять со склада в рейд (план живёт до конца сеанса).
        // Ограничение — ячейки рейдового рюкзака: патроны идут в подсумок, оружие — в три слота, остальное — в рюкзак.

        /// <summary>Ячеек рейдового рюкзака (без патронов). Должно совпадать с Inventory в сцене рейда.</summary>
        public const int RaidBackpackSlots = 12;
        /// <summary>Ячеек подсумка для патронов. Должно совпадать с Inventory в сцене рейда.</summary>
        public const int RaidPouchSlots = 6;

        /// <summary>
        /// Ячеек рейдового рюкзака с навыком героя «Грузоподъёмность» (+1 за каждые 5 очков, до +4) — как считает
        /// PlayerSkills в рейде. Значение навыка — после HeroProgress.SetSettings (на базе его вызывает кнопка «Герой»).
        /// </summary>
        public int RaidBackpackCapacity => RaidBackpackSlots + CarryBonusSlots;

        /// <summary>Сколько ячеек рюкзака добавляет «Грузоподъёмность».</summary>
        public int CarryBonusSlots => Mathf.FloorToInt(HeroProgress.Instance.Value(HeroSkills.Carry) + 0.001f);

        private const string EmergencyAmmoId = "ammo_pistol";
        private readonly Dictionary<ItemData, int> loadoutPlan = new Dictionary<ItemData, int>();
        private bool loadoutPlanned;

        /// <summary>План сборов изменился.</summary>
        public event Action LoadoutChanged;

        /// <summary>Что вообще можно взять в рейд: оружие, патроны, медицина, броски, экипировка.</summary>
        public static bool IsRaidItem(ItemData item)
        {
            return item != null && (item.category == ItemCategory.Weapon || item.category == ItemCategory.Ammo ||
                                    item.category == ItemCategory.Medical || item.category == ItemCategory.Throwable ||
                                    item.category == ItemCategory.Equipment) &&
                   item.id != Inventory.StarterWeaponId; // бесплатный пистолет и так всегда с героем
        }

        /// <summary>Сколько стволов по плану ляжет в слоты оружия (по одному каждого вида) — они не занимают рюкзак.</summary>
        public int PlannedWeapons(ItemData exclude = null)
        {
            EnsureLoadoutPlan();
            int held = 0;
            foreach (ItemData item in loadoutPlan.Keys)
            {
                if (item != exclude && Inventory.IsSlotWeapon(item) && PlannedCount(item) > 0)
                {
                    held++;
                }
            }
            return Mathf.Min(held, Inventory.WeaponSlotCount);
        }

        /// <summary>Надевается на героя (шлем, броня, штаны, ботинки).</summary>
        public static bool IsWearable(ItemData item)
        {
            return item != null && item.category == ItemCategory.Equipment && item.equipSlot != EquipmentSlot.None;
        }

        /// <summary>
        /// Что герой наденет по плану сборов: по слоту (индекс = (int)EquipmentSlot) — первая вещь в порядке базы
        /// предметов (в этом порядке сборы попадают в рейд и надеваются). Надетое не занимает ячейку рюкзака.
        /// </summary>
        public ItemData[] PlannedWorn(ItemData exclude = null)
        {
            var worn = new ItemData[5];
            if (database == null)
            {
                return worn;
            }
            EnsureLoadoutPlan();
            foreach (ItemData item in database.Items)
            {
                if (item != exclude && IsWearable(item) && worn[(int)item.equipSlot] == null && PlannedCount(item) > 0)
                {
                    worn[(int)item.equipSlot] = item;
                }
            }
            return worn;
        }

        /// <summary>Сколько этого предмета возьмём (не больше, чем на складе).</summary>
        public int PlannedCount(ItemData item)
        {
            EnsureLoadoutPlan();
            return item != null && loadoutPlan.TryGetValue(item, out int count)
                ? Mathf.Min(count, CountInStash(item))
                : 0;
        }

        /// <summary>Занято ячеек рюкзака и подсумка по плану (без аварийных патронов).</summary>
        public void PlannedSlots(out int backpack, out int pouch) => PlannedSlots(null, out backpack, out pouch);

        /// <summary>То же без одного предмета (сколько места останется ему).</summary>
        private void PlannedSlots(ItemData exclude, out int backpack, out int pouch)
        {
            EnsureLoadoutPlan();
            backpack = 0;
            pouch = 0;
            int handsFree = Inventory.WeaponSlotCount;
            ItemData[] worn = PlannedWorn(exclude);
            foreach (KeyValuePair<ItemData, int> pair in loadoutPlan)
            {
                if (pair.Key == exclude)
                {
                    continue;
                }
                int count = Mathf.Min(pair.Value, CountInStash(pair.Key));
                // Надетое — не в рюкзаке
                if (count > 0 && IsWearable(pair.Key) && worn[(int)pair.Key.equipSlot] == pair.Key)
                {
                    count--;
                }
                // Ствол в слоте — тоже
                if (count > 0 && handsFree > 0 && Inventory.IsSlotWeapon(pair.Key))
                {
                    handsFree--;
                    count--;
                }
                int slots = SlotsFor(pair.Key, count);
                if (pair.Key.category == ItemCategory.Ammo)
                {
                    pouch += slots;
                }
                else
                {
                    backpack += slots;
                }
            }
        }

        /// <summary>
        /// Поставить, сколько взять. Ограничено складом и ячейками (если не влезает — берём сколько влезет).
        /// Возвращает, сколько в итоге в плане.
        /// </summary>
        public int SetPlanned(ItemData item, int count)
        {
            if (!IsRaidItem(item))
            {
                return 0;
            }
            EnsureLoadoutPlan();
            count = Mathf.Clamp(count, 0, CountInStash(item));
            count = Mathf.Min(count, PlanCapacity(item));
            loadoutPlan.Remove(item);
            if (count > 0)
            {
                loadoutPlan[item] = count;
            }
            LoadoutChanged?.Invoke();
            return count;
        }

        /// <summary>
        /// Сколько штук предмета влезет в сборы при остальном плане (склад не учитывает): свободные ячейки рюкзака
        /// или подсумка + одна штука, если это надеваемое или ствол и его слот ещё свободен.
        /// </summary>
        public int PlanCapacity(ItemData item)
        {
            if (!IsRaidItem(item))
            {
                return 0;
            }
            PlannedSlots(item, out int backpack, out int pouch);
            int freeSlots = item.category == ItemCategory.Ammo ? RaidPouchSlots - pouch : RaidBackpackCapacity - backpack;
            int capacity = Mathf.Max(0, freeSlots) * Mathf.Max(1, item.maxStack);
            if (IsWearable(item) && PlannedWorn(item)[(int)item.equipSlot] == null)
            {
                capacity++;
            }
            if (Inventory.IsSlotWeapon(item) && PlannedWeapons(item) < Inventory.WeaponSlotCount)
            {
                capacity++;
            }
            return capacity;
        }

        /// <summary>Ячеек стало меньше (сбросили «Грузоподъёмность») — лишнее остаётся на складе, а не пропадает в рейде.</summary>
        public void FitLoadoutPlan()
        {
            foreach (ItemData item in new List<ItemData>(loadoutPlan.Keys))
            {
                PlannedSlots(out int backpack, out _);
                if (backpack <= RaidBackpackCapacity)
                {
                    return;
                }
                if (item.category != ItemCategory.Ammo)
                {
                    SetPlanned(item, PlannedCount(item));
                }
            }
        }

        /// <summary>Очистить план (ничего не брать, кроме аварийных патронов).</summary>
        public void ClearLoadoutPlan()
        {
            loadoutPlanned = true;
            loadoutPlan.Clear();
            LoadoutChanged?.Invoke();
        }

        /// <summary>Сколько ячеек займёт столько штук.</summary>
        public static int SlotsFor(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return 0;
            }
            int stack = Mathf.Max(1, item.maxStack);
            return (count + stack - 1) / stack;
        }

        /// <summary>План по умолчанию (первое открытие сборов): патроны 9 мм, бинты, аптечка, гранаты.</summary>
        private void EnsureLoadoutPlan()
        {
            if (loadoutPlanned || database == null)
            {
                return;
            }
            loadoutPlanned = true;
            var defaults = new (string id, int count)[]
            {
                ("ammo_pistol", 48),
                ("bandage", 2),
                ("medkit", 1),
                ("grenade", 2),
            };
            foreach (var rule in defaults)
            {
                ItemData item = database.GetById(rule.id);
                if (item != null)
                {
                    loadoutPlan[item] = rule.count;
                }
            }
        }

        private List<ItemStack> BuildLoadout(bool removeFromStash)
        {
            var loadout = new List<ItemStack>();
            if (database == null)
            {
                return loadout;
            }
            EnsureLoadoutPlan();
            FitLoadoutPlan();

            // Порядок как в базе предметов — чтобы рюкзак в рейде раскладывался одинаково
            foreach (ItemData item in database.Items)
            {
                int take = PlannedCount(item);
                if (take <= 0)
                {
                    continue;
                }
                if (removeFromStash)
                {
                    take = RemoveFromStash(item, take);
                }
                if (take > 0)
                {
                    loadout.Add(new ItemStack(item, take));
                }
            }

            // Аварийные патроны (бесплатно), чтобы не застрять в рейде без возможности стрелять
            ItemData emergency = database.GetById(EmergencyAmmoId);
            if (emergency != null)
            {
                ItemStack pistolAmmo = loadout.Find(stack => stack.item == emergency);
                if (pistolAmmo == null)
                {
                    loadout.Add(new ItemStack(emergency, EmergencyAmmo));
                }
                else if (pistolAmmo.count < EmergencyAmmo)
                {
                    pistolAmmo.count = EmergencyAmmo;
                }
            }

            return loadout;
        }

        // ---------- Сохранение ----------

        private void OnApplicationPause(bool paused)
        {
            // Телефон: свернули игру — дальше её могут закрыть без предупреждения
            if (paused && loaded)
            {
                Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (loaded)
            {
                Save();
            }
        }

        [Serializable]
        private class SaveData
        {
            public int version;
            public List<SavedStack> stash = new List<SavedStack>();
            /// <summary>С версии 2. В старых сохранениях нет — лагерь начнётся с дома и склада.</summary>
            public CampState camp;
            /// <summary>С версии 3: рюкзак героя (неразгруженная добыча). В старых сохранениях нет — пустой.</summary>
            public List<SavedStack> carried = new List<SavedStack>();
            /// <summary>С версии 5: какую локацию выбрал игрок на экране сборов.</summary>
            public string selectedLocation;
        }

        [Serializable]
        private class SavedStack
        {
            public string id;
            public int count;
        }

        public void Save()
        {
            var data = new SaveData { version = SaveVersion, camp = Camp, selectedLocation = selectedLocationId };
            WriteStacks(stash, data.stash);
            WriteStacks(carried, data.carried);

            try
            {
                // Сначала во временный файл, потом подменяем: если игру убьют посреди записи,
                // старое сохранение останется целым
                File.WriteAllText(TempSavePath, JsonUtility.ToJson(data, true));
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }
                File.Move(TempSavePath, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось сохранить: " + e.Message);
            }
        }

        private void Load()
        {
            stash.Clear();
            carried.Clear();
            Camp = new CampState();

            // Запись прервалась между удалением старого и переименованием нового — берём новый
            string path = File.Exists(SavePath) ? SavePath : TempSavePath;
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null)
                {
                    return;
                }
                if (data.version > SaveVersion)
                {
                    Debug.LogWarning($"[GameSession] Сохранение из более новой версии игры ({data.version} > {SaveVersion})");
                }

                if (data.camp != null && data.camp.lots != null)
                {
                    Camp = data.camp;
                }
                if (Camp.radioParts == null)
                {
                    Camp.radioParts = new List<string>(); // сохранения до версии 5
                }
                Camp.survivors ??= new List<SurvivorState>(); // до версии 6
                Camp.defeatedBosses ??= new List<string>();
                Camp.quests ??= new List<QuestState>(); // до версии 15
                Camp.stats ??= new List<ItemCount>();
                Camp.radioEvent ??= new RadioEventState(); // до версии 16
                Camp.radioLog ??= new RadioEventLog();
                Camp.radioLog.loot ??= new List<ItemCount>();
                Camp.trader ??= new TraderState(); // до версии 17
                Camp.trader.barters ??= new List<ItemCount>();
                Camp.trader.specials ??= new List<ItemCount>();
                Camp.stories ??= new StoriesState(); // до версии 18
                Camp.raiders ??= new RaiderState(); // до версии 20
                Camp.raiders.tribute ??= new List<ItemCount>();
                Camp.raiders.marketLots ??= new List<ItemCount>(); // до версии 21 (чёрный рынок)
                Camp.tutorial ??= new TutorialState(); // до версии 22 (обучение)
                Camp.tutorial.done ??= new List<string>();
                Camp.grandpa ??= new GrandpaState(); // до версии 23 (судьба деда)
                if (data.version < 25 && Camp.initialized)
                {
                    Camp.allLotsOpen = true; // игра уже идёт — участки по уровню Дома не закрываем
                }
                // До версии 26 ящиков еды, воды и патронов не было: их вместимость 0 (без лимита), пока база не пересчитает
                // по уровню Склада (CampController при загрузке базы). Еда и патроны со старого склада переезжают в ящики сами.
                // Версия 27: ловушки (LotState.trapId), тир (SurvivorState.lastTrainUtcTicks), грузовик (byTruck) —
                // по умолчанию пусто/0/false, миграция не нужна.
                // Версия 28: ограда шире (новые участки), застава у дороги (после финала истории деда), минное поле в отчёте
                // ночи (NightAttackReport.mines). Участки старых игр встают на новые места по тем же id — миграция не нужна.
                // Версия 29: аванпосты на локациях (CampState.outposts, штаб заставы) — по умолчанию пусто, миграция не нужна.
                // Версия 30: журнал лагеря и время последнего захода (journal, lastSeenUtcTicks), подарок-пистолет охраннику
                // (starterWeaponGiven), мягкий старт рейдеров (RaiderState.activeSinceUtcTicks: 0 — старая игра, без него).
                // Версия 31: мягкий старт и рост орды по суткам (NightAttackState.startUtcTicks: 0 — старая игра,
                // NightAttackController ставит «мягкий старт уже прошёл»), разведчики в отчёте (NightAttackReport.gentle).
                if (data.version < 22 && GetStat(StatRaids) > 0)
                {
                    Camp.tutorial.skipped = true; // игра уже идёт — обучение не показываем
                }
                Camp.raiders.stolen ??= new List<ItemCount>();
                Camp.raiders.report ??= new RaiderRaidReport();
                Camp.visitors ??= new List<SurvivorState>(); // до версии 7
                foreach (LotState lot in Camp.lots)
                {
                    lot.furniture ??= new List<FurnitureState>(); // до версии 8
                }
                foreach (SurvivorState survivor in Camp.survivors)
                {
                    survivor.gear ??= new List<string>(); // до версии 9
                }
                foreach (SurvivorState visitor in Camp.visitors)
                {
                    visitor.gear ??= new List<string>();
                }
                selectedLocationId = data.selectedLocation;
                ReadStacks(data.stash, stash); // без лимита: вместимость пересчитает база
                ReadStacks(data.carried, carried);
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось загрузить сохранение: " + e.Message);
            }
        }

        private static void WriteStacks(List<ItemStack> from, List<SavedStack> to)
        {
            foreach (ItemStack stack in from)
            {
                if (!stack.IsEmpty)
                {
                    to.Add(new SavedStack { id = stack.item.id, count = stack.count });
                }
            }
        }

        private void ReadStacks(List<SavedStack> from, List<ItemStack> to)
        {
            if (from == null)
            {
                return;
            }
            foreach (SavedStack saved in from)
            {
                ItemData item = database.GetById(saved.id);
                if (item == null)
                {
                    Debug.LogWarning("[GameSession] В сохранении неизвестный предмет: " + saved.id);
                    continue;
                }
                if (saved.count > 0)
                {
                    Merge(to, item, saved.count);
                }
            }
        }

        private static int Total(List<ItemStack> list)
        {
            int total = 0;
            foreach (ItemStack stack in list)
            {
                total += stack.count;
            }
            return total;
        }

        private static void Merge(List<ItemStack> list, ItemData item, int count)
        {
            ItemStack existing = list.Find(s => s.item == item);
            if (existing != null)
            {
                existing.count += count;
            }
            else
            {
                list.Add(new ItemStack(item, count));
            }
        }
    }
}
