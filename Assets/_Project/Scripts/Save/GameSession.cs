using System;
using System.Collections.Generic;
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
        /// <summary>Сколько выживших герой вывел из этого рейда (ждут у ворот).</summary>
        public int Rescued;
        /// <summary>Их имена (как в сохранении).</summary>
        public List<string> RescuedNames = new List<string>();
        /// <summary>id локации, которую герой в этом рейде прошёл впервые (открывает следующую); null — не прошёл.</summary>
        public string FirstPassed;
        /// <summary>Какие уровни опасности открылись за рейд: id локации и новый уровень (поход бывает по нескольким).</summary>
        public readonly List<KeyValuePair<string, int>> OpenedDanger = new List<KeyValuePair<string, int>>();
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
        // 33 — локации открывает победа над боссом предыдущей, а не деталь радио (CampState.openedLocations); в старых — что было открыто, то и открыто
        // 34 — + кто именно ждёт у ворот (CampState.pendingPeople: имя, статы, внешность по имени); в старых — только число, людей придумает база
        // 35 — + раны Вилли (CampState.heroWounds, heroWoundsUtcTicks); в старых — 0, здоров
        // 37 — + сейв-слоты рюкзака (safe: что из рюкзака лежит в них); в старых — пусто, вещи просто в рюкзаке
        // 39 — + введённые подарочные коды (CampState.usedCodes); в старых — ни одного
        // 41 — у обвесов больше нет уровней (были только в 40), магазинов два: увеличенный и быстросъёмный.
        // 47 — + «Последний рубеж» (legacy.stand: предупреждали ли, начатый бой, победа) и его отчёт (NightAttackReport.stand); в старых — не начат
        // 48 — + «Новая цивилизация» (legacy.civ: основано ли поселение, имя, курс); в старых — ещё не основано
        // 49 — + бункер (CampState.bunker: клетки, шахта, дела, что накопили комнаты); в старых — ещё не переезжали
        private const int SaveVersion = 49;
        private const int EmergencyAmmo = 12;

        private static GameSession instance;

        private int slot; // прохождение, чьи файлы читаем и пишем (SaveSlots)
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
                    instance.slot = SaveSlots.Current;
                }
                return instance;
            }
        }

        /// <summary>Закрыть прохождение без сохранения: следующее обращение к <see cref="Instance"/> начнёт с чистого листа.</summary>
        public static void Close()
        {
            if (instance != null)
            {
                instance.loaded = false; // до конца кадра объект ещё жив, писать в файлы ему уже нельзя
                Destroy(instance.gameObject);
                instance = null;
            }
        }

        /// <summary>
        /// Проба бункера: открыть не само прохождение, а его копию (<see cref="SaveSlots.CopyForProbe"/>). Стройка в пробе
        /// тратит вещи из копии, ферма игрока не меняется. fresh — снять копию заново.
        /// </summary>
        public static void OpenProbe(ItemDatabase items, LocationDatabase locations, bool fresh)
        {
            if (instance != null)
            {
                instance.Save();
                Close();
            }
            SaveSlots.CopyForProbe(fresh);
            Instance.slot = SaveSlots.Probe;
            Instance.Initialize(items, locations);
        }

        /// <summary>Проба закрывается: записать копию и забыть её. Открыто настоящее прохождение — ничего не делает.</summary>
        public static void CloseProbe()
        {
            if (instance != null && instance.slot == SaveSlots.Probe)
            {
                instance.Save();
                Close();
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
        /// Рюкзак героя на базе: снаряжение и добыча, которую ещё не сложили на склад (подробно — GameSessionPack.cs).
        /// В рейд уходит то, что влезет в рейдовый рюкзак, остальное ждёт на базе.
        /// </summary>
        public IReadOnlyList<ItemStack> Carried => carried;

        /// <summary>Рюкзак изменился (принесли из рейда, разгрузили, пропал).</summary>
        public event Action CarriedChanged;

        /// <summary>Сколько всего штук в рюкзаке.</summary>
        public int CarriedTotal => Total(carried);
        public RaidResult LastRaid { get; private set; }

        // Выжившие, выведенные в текущем рейде (RegisterRescuedSurvivor до CompleteRaid) — для итога рейда
        private int rescuedThisRaid;
        private readonly List<string> rescuedNames = new List<string>();
        // Босс, впервые побеждённый в текущем рейде: id локации — для итога рейда («Открыта локация…»)
        private string firstPassedThisRaid;

        /// <summary>Ракетницу Элиаса в этом рейде уже пустили. На другой этаж и другую локацию похода переходит вместе с героем.</summary>
        public bool FlareUsed { get; set; }

        /// <summary>Броневик в этом рейде уже вызывали. Правила те же.</summary>
        public bool ApcUsed { get; set; }

        private string SavePath => SaveSlots.CampPath(slot);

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
                if (locationDatabase != null && IsLocationFinished(locationDatabase.GetById(selectedLocationId)))
                {
                    selectedLocationId = null; // в сборах стояла ферма, а она уже закрылась: первая открытая
                }
            }
        }

        // ---------- Рейд ----------

        /// <summary>
        /// В рейд: взять рюкзак героя (что влезет) и загрузить сцену выбранной локации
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
            PlanCondition(location);
            PlanDanger(location);
            pendingLoadout = PackForRaid();
            PrepareHeroHealth();
            LastRaid = null;
            firstPassedThisRaid = null;
            FlareUsed = false;
            ApcUsed = false;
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

        /// <summary>Урок пройден: в сборах сразу стоит следующая локация, на пустой ферме новичку больше делать нечего.</summary>
        private void SelectNextAfter(LocationData location)
        {
            int next = locationDatabase.IndexOf(location) + 1;
            if (SelectedLocation == location && next < locationDatabase.Locations.Count && CanStartRaid(locationDatabase.Locations[next]))
            {
                selectedLocationId = locationDatabase.Locations[next].id;
            }
        }

        /// <summary>
        /// Открыта ли локация: пройдена предыдущая (<see cref="IsLocationPassed"/>), а Луна-парку нужны ещё и все детали
        /// радио в вышке. Где герой уже побывал и вернулся (или победил босса) — остаётся открытой.
        /// </summary>
        public bool IsLocationUnlocked(LocationData location)
        {
            if (location == null)
            {
                return false;
            }
            if (location.id == RaiderCampId)
            {
                return IsRaiderCampFound; // лагерь рейдеров — не по порядку, его надо выследить (9.5)
            }
            if (Camp.openedLocations.Contains(location.id) || IsLocationPassed(location) || RaidsSurvivedAt(location.id) > 0)
            {
                return true;
            }
            if (location.id == Raid.LabFloors.LocationId && !Raid.CityStory.RoadOpen)
            {
                return false; // Научный комплекс: мало победить Паромщика, нужна ещё дорога — посуху или лодкой Ады
            }
            LocationData previous = PreviousLocation(location);
            return (previous == null || IsLocationPassed(previous)) && (!location.requiresAllRadioParts || AllRadioPartsInstalled);
        }

        /// <summary>Локация, которую надо пройти до этой (null — открыта сразу).</summary>
        public LocationData PreviousLocation(LocationData location) =>
            location != null && locationDatabase != null ? locationDatabase.GetById(location.requiredLocationId) : null;

        /// <summary>
        /// Пройдена: босс побеждён хотя бы раз; без босса — герой вернулся оттуда живым. Деталь этого босса уже в вышке —
        /// тоже побеждён (сохранения до версии 6 побед не помнят). Боссы возвращаются каждый рейд, а отметка остаётся.
        /// </summary>
        public bool IsLocationPassed(LocationData location) => IsLocationPassed(Camp, location);

        /// <summary>То же по лагерю из файла — для карточек прохождений в главном меню.</summary>
        public static bool IsLocationPassed(CampState camp, LocationData location)
        {
            if (location == null)
            {
                return false;
            }
            if (!location.HasBoss)
            {
                return StatOf(camp, StatRaidsSurvivedAtPrefix + location.id) > 0;
            }
            ItemData part = location.radioPartReward;
            return (camp.defeatedBosses != null && camp.defeatedBosses.Contains(location.id)) ||
                   (part != null && camp.radioParts != null && camp.radioParts.Contains(part.id)) ||
                   (location.id == RaiderCampId && StatOf(camp, "boss_kills:" + RaiderCampId) > 0); // Сорванца можно только ранить
        }

        /// <summary>
        /// Может ли предмет уже попадаться (добыча, торговец, чёрный рынок): пока закрыта его первая локация
        /// (<see cref="ItemData.foundFromLocation"/>: фрагменты автомата — Больница, бронепластины — Нефтебаза), его нет нигде.
        /// </summary>
        public bool CanBeFound(ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.foundFromLocation) || locationDatabase == null)
            {
                return true;
            }
            LocationData from = locationDatabase.GetById(item.foundFromLocation);
            return from == null || IsLocationUnlocked(from);
        }

        /// <summary>Не показывать в выборе рейда: лагерь рейдеров, пока его не нашли.</summary>
        public bool IsLocationHidden(LocationData location) =>
            location != null &&
            (location.id == RaiderCampId && !IsRaiderCampFound || location.hiddenUntilOpen && !IsLocationUnlocked(location));

        /// <summary>Одноразовая и уже пройдена (ферма после обучения): больше туда не ходят ни с базы, ни с другой локации.</summary>
        public bool IsLocationFinished(LocationData location) => location != null && location.oneTime && IsLocationPassed(location);

        /// <summary>Можно идти: открыта, не закрылась насовсем и сцена уже сделана (есть в Build Settings).</summary>
        public bool CanStartRaid(LocationData location)
        {
            return IsLocationUnlocked(location) && !IsLocationFinished(location) && location.HasScene;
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
        public void RegisterRescuedSurvivor(SurvivorState person)
        {
            rescuedThisRaid++;
            rescuedNames.Add(person.name);
            Camp.pendingSurvivors++;
            Camp.pendingPeople.Add(person);
            AddStat(StatRescued, 1, false);
            Debug.Log("[GameSession] Спасён выживший " + person.name + ", ждут у ворот: " + Camp.pendingSurvivors);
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
            firstPassedThisRaid = locationId;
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
        /// <summary>Готовый крафт, забранный целиком: пачка патронов — один раз (StatCrafted считает штуки).</summary>
        public const string StatCraftBatches = "crafts";
        /// <summary>Собрано с огорода, колодца и дровяника, штук.</summary>
        public const string StatHarvested = "harvested";
        /// <summary>Отправлено вылазок (не по сигналу вышки).</summary>
        public const string StatExpeditionsSent = "expeditions_sent";
        /// <summary>Пришла добыча с аванпоста или посылка союзника («Наследие выживших»).</summary>
        public const string StatDeliveries = "deliveries";
        /// <summary>«Последний рубеж» отбит.</summary>
        public const string StatLastStand = "last_stand";
        /// <summary>«Новая цивилизация»: поселение основано.</summary>
        public const string StatCivilization = "civilization";
        /// <summary>Префикс счётчика «вернулся живым с локации»: raids_survived:junkyard.</summary>
        public const string StatRaidsSurvivedAtPrefix = StatRaidsSurvived + ":";

        /// <summary>Сколько раз вернулся живым с этой локации.</summary>
        public int RaidsSurvivedAt(string locationId) => GetStat(StatRaidsSurvivedAtPrefix + locationId);

        /// <summary>Счётчик изменился (ключ).</summary>
        public event Action<string> StatChanged;

        public int GetStat(string key) => StatOf(Camp, key);

        public static int StatOf(CampState camp, string key)
        {
            if (string.IsNullOrEmpty(key) || camp.stats == null)
            {
                return 0;
            }
            ItemCount entry = camp.stats.Find(s => s.id == key);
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

        /// <summary>Деталь уже добыта: стоит в вышке, лежит на складе или в рюкзаке героя.</summary>
        public bool HasRadioPart(ItemData part) =>
            part != null && (IsRadioPartInstalled(part) || CountInStash(part) > 0 || CountCarried(part) > 0);

        /// <summary>Все детали, которые охраняют боссы, стоят в вышке — сигнал расшифрован.</summary>
        public bool AllRadioPartsInstalled
        {
            get
            {
                CountRadioParts(out int installed, out int total);
                return installed >= total;
            }
        }

        /// <summary>Сколько деталей радио стоит в вышке и сколько их всего (по базе локаций).</summary>
        public void CountRadioParts(out int installed, out int total)
        {
            installed = 0;
            total = 0;
            if (locationDatabase == null)
            {
                return;
            }
            foreach (LocationData location in locationDatabase.Locations)
            {
                if (location != null && location.radioPartReward != null)
                {
                    total++;
                    installed += IsRadioPartInstalled(location.radioPartReward) ? 1 : 0;
                }
            }
        }

        /// <summary>id установленных деталей радио.</summary>
        public IReadOnlyList<string> InstalledRadioParts => Camp.radioParts;

        /// <summary>
        /// Поставить деталь радио (со склада или из рюкзака) в вышку (проверки «вышка построена, герой рядом» — у CampController).
        /// Возвращает false, если детали нет или она уже стоит.
        /// </summary>
        public bool InstallRadioPart(ItemData part)
        {
            if (part == null || IsRadioPartInstalled(part) || CountForCamp(part) <= 0)
            {
                return false;
            }
            if (!TryPayForCamp(new List<ItemStack> { new ItemStack(part, 1) }))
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
        /// Конец рейда. Выжил — всё из рейдового рюкзака остаётся у героя (<see cref="Carried"/>): снаряжение — на
        /// следующий рейд, добычу он сложит у склада. Погиб — остаются броня и стволы, с которыми пришёл, и половина
        /// патронов и всё из сейв-слотов (<see cref="KeptAfterDeath"/>), остальное пропало.
        /// </summary>
        public void CompleteRaid(bool survived, Inventory raidPack)
        {
            var result = new RaidResult
            {
                Survived = survived, LocationId = currentLocationId, Rescued = rescuedThisRaid, FirstPassed = firstPassedThisRaid,
            };
            result.RescuedNames.AddRange(rescuedNames);
            rescuedThisRaid = 0;
            rescuedNames.Clear();
            firstPassedThisRaid = null;
            currentLocationId = null;
            if (raidPack != null)
            {
                foreach (ItemStack stack in raidPack.AllStacks)
                {
                    if (stack == null || stack.IsEmpty)
                    {
                        continue;
                    }
                    Merge(result.Items, stack.item, stack.count);
                }
                foreach (ItemStack stack in survived ? result.Items : KeptAfterDeath(result.Items, raidPack.Safe))
                {
                    Merge(carried, stack.item, stack.count);
                }
                SetSafe(raidPack.Safe);
                if (survived)
                {
                    AdoptGear(raidPack);
                }
            }

            LastRaid = result;
            pendingLoadout = null;
            raidGear.Clear();
            raidKeep.Clear();
            raidSafe.Clear();
            inRaid = false;
            KeepRaidRecords(survived);
            AddStat(StatRaids, 1, false);
            WoundAfterRaid(raidPack);
            CountCleanRaid(survived);
            if (survived)
            {
                AddStat(StatRaidsSurvived, 1, false);
                if (!string.IsNullOrEmpty(result.LocationId))
                {
                    AddStat(StatRaidsSurvivedAtPrefix + result.LocationId, 1, false);
                    LocationData location = locationDatabase != null ? locationDatabase.GetById(result.LocationId) : null;
                    if (location != null && !location.HasBoss && RaidsSurvivedAt(location.id) == 1)
                    {
                        result.FirstPassed = location.id;
                        SelectNextAfter(location);
                    }
                }
            }
            ReportDanger(result);
            CarriedChanged?.Invoke();
            Save();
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
                if (stack != null && stack.item != null && stack.item.Box == box && !stack.item.IsStory)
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

        /// <summary>Сколько штук этого предмета ещё влезет (в его ящик). Сюжетное влезает всегда.</summary>
        public int FreeFor(ItemData item) => item == null ? 0 : item.IsStory ? int.MaxValue : BoxFree(item.Box);

        /// <summary>
        /// Влезет ли на склад всё из incoming, если сначала забрать outgoing (обмен, награда за сданное).
        /// Считается по ящикам: место под патроны не освобождает сданное дерево.
        /// </summary>
        public bool Fits(IEnumerable<ItemStack> incoming, IEnumerable<ItemStack> outgoing = null) => NoPlaceFor(incoming, outgoing).Count == 0;

        /// <summary>В каких ящиках не хватит места (см. <see cref="Fits"/>): игроку надо сказать, какой из них полон.</summary>
        public List<StashBox> NoPlaceFor(IEnumerable<ItemStack> incoming, IEnumerable<ItemStack> outgoing = null)
        {
            var result = new List<StashBox>();
            var need = new Dictionary<StashBox, int>();
            if (incoming != null)
            {
                foreach (ItemStack stack in incoming)
                {
                    if (stack != null && stack.item != null && stack.count > 0 && !stack.item.IsStory)
                    {
                        need[stack.item.Box] = (need.TryGetValue(stack.item.Box, out int n) ? n : 0) + stack.count;
                    }
                }
            }
            if (outgoing != null)
            {
                foreach (ItemStack stack in outgoing)
                {
                    if (stack != null && stack.item != null && stack.count > 0 && !stack.item.IsStory && need.ContainsKey(stack.item.Box))
                    {
                        need[stack.item.Box] -= stack.count;
                    }
                }
            }
            foreach (KeyValuePair<StashBox, int> entry in need)
            {
                if (entry.Value > 0 && entry.Value > BoxFree(entry.Key))
                {
                    result.Add(entry.Key);
                }
            }
            return result;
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

        /// <summary>Вернуть на склад то, что игрок уже оплатил, даже если места нет (разобранные частоколы).</summary>
        public void ReturnToStash(ItemData item, int count)
        {
            if (item != null && count > 0)
            {
                Merge(stash, item, count);
                StashChanged?.Invoke();
            }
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
            attachments.Clear();
            Camp = new CampState();
            LastRaid = null;
            pendingLoadout = null;
            pendingHealth = 0f;
            raidGear.Clear();
            raidKeep.Clear();
            raidSafe.Clear();
            safe.Clear();
            inRaid = false;
            chosenDanger.Clear();
            selectedLocationId = null;
            currentLocationId = null;
            kit.Clear();
            kitReady = false;
            SaveFile.Delete(SavePath);
            StashChanged?.Invoke();
            CarriedChanged?.Invoke();
            Debug.Log("[GameSession] Сохранение сброшено.");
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
            /// <summary>С версии 37: сейв-слоты. Эти же вещи посчитаны и в carried. В старых сохранениях нет — пусто.</summary>
            public List<SavedStack> safe = new List<SavedStack>();
            /// <summary>С версии 32: набор героя (сколько чего он носит с собой). В старых сохранениях нет — набор по умолчанию.</summary>
            public List<SavedStack> kit = new List<SavedStack>();
            /// <summary>С версии 5: какую локацию выбрал игрок на экране сборов.</summary>
            public string selectedLocation;
            /// <summary>С версии 38: обвесы на оружии. В старых сохранениях нет — стволы без обвесов.</summary>
            public List<SavedAttachment> attachments = new List<SavedAttachment>();
            public List<SavedRank> attachmentRanks = new List<SavedRank>(); // только читаем: версия 40
        }

        [Serializable]
        private class SavedStack
        {
            public string id;
            public int count;
        }

        /// <summary>Записать на диск. false — не записалось (нет места, прохождение не открыто).</summary>
        public bool Save()
        {
            if (!loaded)
            {
                return false; // прохождение не открыто: пустая запись затёрла бы настоящую
            }
            RefreshRaidKeep();
            var data = new SaveData { version = SaveVersion, camp = Camp, selectedLocation = selectedLocationId };
            data.attachments = WriteAttachments();
            WriteStacks(stash, data.stash);
            WriteStacks(carried, data.carried);
            WriteStacks(raidKeep, data.carried); // рейд идёт: закроют игру — это как гибель
            WriteStacks(inRaid ? raidSafe : SafeStacks(), data.safe);
            EnsureKit();
            foreach (KeyValuePair<ItemData, int> pair in kit)
            {
                data.kit.Add(new SavedStack { id = pair.Key.id, count = pair.Value });
            }

            try
            {
                SaveFile.Write(SavePath, JsonUtility.ToJson(data, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось сохранить: " + e.Message);
                return false;
            }
        }

        private void Load()
        {
            stash.Clear();
            carried.Clear();
            safe.Clear();
            kit.Clear();
            kitReady = false;
            attachments.Clear();
            Camp = new CampState();

            try
            {
                var data = SaveFile.Read<SaveData>(SavePath, saved => saved.version > 0);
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
                Camp.pendingPeople ??= new List<SurvivorState>(); // до версии 34
                foreach (SurvivorState waiting in Camp.pendingPeople)
                {
                    waiting.gear ??= new List<string>();
                }
                Camp.pendingSurvivors = Mathf.Max(Camp.pendingSurvivors, Camp.pendingPeople.Count);
                Camp.openedLocations ??= new List<string>(); // до версии 33
                if (data.version < 33 && !Camp.openedLocations.Contains("junkyard"))
                {
                    Camp.openedLocations.Add("junkyard"); // раньше Свалка была открыта сразу — такой и остаётся
                }
                Camp.usedCodes ??= new List<string>(); // до версии 39
                Camp.quests ??= new List<QuestState>(); // до версии 15
                Camp.stats ??= new List<ItemCount>();
                Camp.daily ??= new DailyState(); // до версии 36 (квесты на день)
                Camp.daily.quests ??= new List<string>();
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
                // Версия 42: ночную орду отбивает сам Вилли, она ждёт его на базе (NightAttackState.fighting и ход боя,
                // новые строки отчёта). Старое сохранение посреди прежней ночи: срок прошёл или вот-вот — орда у ворот.
                Camp.attack ??= new NightAttackState();
                Camp.legacy ??= new LegacyState(); // до версии 44 (союзники)
                Camp.legacy.allies ??= new List<AllyState>();
                Camp.legacy.stand ??= new LastStandState(); // до версии 47
                Camp.legacy.civ ??= new CivilizationState(); // до версии 48
                Camp.bunker ??= new BunkerState(); // до версии 49
                Camp.bunker.cells ??= new List<BunkerCell>();
                Camp.bunker.jobs ??= new List<BunkerJob>();
                Camp.bunker.levels ??= new List<ItemCount>();
                Camp.legacy.stand.battle ??= new NightAttackState();
                Camp.legacy.stand.battle.battleSilent ??= new List<string>();
                Camp.legacy.stand.battle.draft ??= new NightAttackReport();
                Camp.legacy.stand.battle.draft.loot ??= new List<ItemCount>();
                // Версия 46: постройки двора стоят где угодно (LotState.x, z). Места построек старых игр пишет база по id участка
                // (CampController.CreateYardLots).
                // Версия 45: частоколов нет, прокачивается весь забор. Их разбирает и возвращает потраченное база
                // (CampController.EnsureFence): цены построек есть только у неё.
                Camp.fence ??= new List<FenceDamage>();
                Camp.mines ??= new List<int>();
                // Версия 43: кому не хватило патронов в идущем бою (NightAttackState.battleSilent); до неё — стреляют все.
                Camp.attack.battleSilent ??= new List<string>();
                Camp.attack.draft ??= new NightAttackReport();
                Camp.attack.report ??= new NightAttackReport();
                Camp.attack.draft.loot ??= new List<ItemCount>();
                Camp.attack.report.loot ??= new List<ItemCount>();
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
                ReadAttachments(data.attachments);
                ReadStacks(data.stash, stash); // без лимита: вместимость пересчитает база
                ConvertRanks(data.attachmentRanks);
                ReplaceUnfit();
                ReadStacks(data.carried, carried);
                foreach (SavedStack saved in data.safe ?? new List<SavedStack>())
                {
                    ItemData item = database.GetById(saved.id);
                    if (item != null && saved.count > 0 && safe.Count < Inventory.SafeSlotMax)
                    {
                        safe.Add(new ItemStack(item, saved.count)); // по ячейкам: одинаковые не складываем
                    }
                }
                // Версия 32: набор героя. До неё набора нет — соберёт EnsureKit
                kitReady = data.version >= 32;
                foreach (SavedStack saved in data.kit ?? new List<SavedStack>())
                {
                    ItemData item = database.GetById(saved.id);
                    if (item != null && saved.count > 0)
                    {
                        kit[item] = saved.count;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось загрузить сохранение: " + e);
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
