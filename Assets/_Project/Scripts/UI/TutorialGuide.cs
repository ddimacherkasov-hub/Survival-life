using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Обучение на базе: что сделать (табличка сверху), куда идти (стрелка) и что нажать (рамка), шаг за шагом.
    /// Здесь только список шагов и их цели; показ — <see cref="TutorialBanner"/>, ход — <see cref="TutorialFlow"/>.
    /// Ничего не блокирует, но задача висит, пока её не выполнят. Состояние — CampState.tutorial.
    /// </summary>
    public class TutorialGuide : MonoBehaviour
    {
        private const float BannerTop = 98f;    // под полосой ресурсов
        private const float LeftEdge = 556f;    // часы и предупреждение об орде
        private const float RightEdge = 320f;
        private const float TabletTop = 200f, TabletRightEdge = 460f;

        [SerializeField] private CampController camp;
        [SerializeField] private LotInfoPanel lotPanel;
        [Header("Кнопки и окна экрана базы")]
        [SerializeField] private RectTransform raidButton;
        [SerializeField] private RectTransform interactButton;
        [SerializeField] private GameObject loadoutWindow;
        [SerializeField] private GameObject radioEventWindow;
        [Tooltip("Пока открыто что-то из этого (итог рейда, отчёт о ночи, записка задания), подсказка ждёт")]
        [SerializeField] private GameObject[] waitWhileActive = new GameObject[0];

        private TutorialFlow flow;
        private TutorialBanner banner;
        private float nextCheck;
        private bool touch;
        private NightAttackController attacks;
        private RadioBroadcast radio;
        private RadioEventController radioEvents;
        private QuestController quests;
        private ExpeditionController expeditions;
        private LivingRooms rooms;
        private CraftWindow craftWindow;
        private SurvivorsWindow survivorsWindow;
        private SurvivorGearWindow gearWindow;
        private PersonPicker picker;

        /// <summary>Окно выбора ставит себя после загрузки сцены, позже Awake: ищем при первом обращении.</summary>
        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>();
        private ExpeditionsWindow tripsWindow;
        private float nextGearCheck;
        private bool canMakeGear;
        private BackpackWindow backpackWindow;
        private LoadoutWindow loadout;
        private QuestWindow questWindow;
        private GoalLine goalLine;
        private NightAttackHud nightHud;
        private InteriorWindow interiorWindow;
        private BuildMenu buildMenu;
        private BuildingGuideWindow guideWindow;
        private Vector3? walkedFrom;
        private RectTransform toast;
        private float toastHome;

        private GameSession Session => GameSession.Instance;

        /// <summary>id показанного шага (null — ничего). Для тестов.</summary>
        public string CurrentStep => banner != null && banner.Visible ? flow.Current?.Id : null;
        /// <summary>Что подсвечено: имя кнопки или место (для тестов).</summary>
        public string TargetName => flow?.Target.Ui != null ? flow.Target.Ui.name : flow?.Target.World?.ToString();
        public TutorialBanner Banner => banner;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (camp != null)
            {
                attacks = camp.GetComponent<NightAttackController>();
                radio = camp.GetComponent<RadioBroadcast>();
                radioEvents = camp.GetComponent<RadioEventController>();
                quests = camp.GetComponent<QuestController>();
                expeditions = camp.GetComponent<ExpeditionController>();
            }
            rooms = FindAnyObjectByType<LivingRooms>();
            survivorsWindow = FindAnyObjectByType<SurvivorsWindow>();
            craftWindow = FindAnyObjectByType<CraftWindow>();
            gearWindow = FindAnyObjectByType<SurvivorGearWindow>();
            tripsWindow = FindAnyObjectByType<ExpeditionsWindow>();
            loadout = FindAnyObjectByType<LoadoutWindow>();
            questWindow = FindAnyObjectByType<QuestWindow>();
            goalLine = FindAnyObjectByType<GoalLine>();
            nightHud = FindAnyObjectByType<NightAttackHud>();
            interiorWindow = FindAnyObjectByType<InteriorWindow>();
            buildMenu = FindAnyObjectByType<BuildMenu>();
            toast = transform.Find("QuestToast") as RectTransform;
        }

        private void Start()
        {
            if (camp == null)
            {
                enabled = false;
                return;
            }
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            toastHome = toast != null ? toast.anchoredPosition.y : 0f;
            // На планшете сверху ещё и кнопка паузы — табличка ниже неё, слева от кнопки рюкзака
            banner = PauseMenu.LowOnBase
                ? TutorialBanner.Create(transform.parent, 45, 20f, TabletRightEdge, TabletTop, camp.Hero)
                : TutorialBanner.Create(transform.parent, 45, LeftEdge, RightEdge, BannerTop, camp.Hero);
            banner.Spotlight = true;
            banner.Grow = true;
            flow = new TutorialFlow(banner, Blocked);
            BuildSteps();
        }

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // Первая орда у ворот: пока эти подсказки висят, отсчёт стоит. Сам бой — NightTutorial
            TutorialStep refill = Add("horde_refill", () => HordeWaits && Session.CanRefill && !TutorialFlow.IsDone("horde_ready"),
                () => !Session.CanRefill,
                () => PrepButton(nightHud != null ? nightHud.RefillButton : null));
            refill.Horde = true;
            refill.Sticky = false;
            TutorialStep ready = Add("horde_ready", () => HordeWaits, () => attacks.IsBattle,
                () => PrepButton(nightHud != null ? nightHud.FightButton : null));
            ready.Horde = true;

            // Первые минуты: походить, дом, награда, рейд
            Add("base_move", () => Raids == 0 && Session.GetStat(GameSession.StatHouseEntered) == 0, Walked, null)
                .Hint = () => Loc.Get(touch ? "tutorial.base_move.hint.touch" : "tutorial.base_move.hint.pc");
            Add("enter_house", () => Raids == 0, () => Session.GetStat(GameSession.StatHouseEntered) > 0, HouseDoor)
                .Hint = () => Loc.Get(touch ? "tutorial.enter_house.hint.touch" : "tutorial.enter_house.hint.pc");
            Add("quest_reward", () => ReadyReward, () => quests == null || quests.ClaimedCount > 0,
                () => questWindow == null ? default
                    : Ui(questWindow.IsOpen ? questWindow.FirstClaimButton : questWindow.OpenButtonRect));
            Add("first_raid", () => Raids == 0, () => Raids > 0, ToRaid);
            Add("unload", () => Session.LootTotal > 0 && Session.CanUnloadLoot, () => Session.LootTotal <= 0,
                () => camp.CanUnloadAtNearby ? Ui(interactButton) : GoTo(camp.IsStorage, "unload"));

            // Оружие со склада: найденный или собранный ствол сам в рейд не идёт, и новички ходили с одним пистолетом
            TutorialStep weapon = Add("pack_weapon", () => Session.LootTotal <= 0 && !HasGun && GunInStash != null, () => HasGun,
                () => ToPack(GunInStash));
            weapon.Hint = () => Loc.Format("tutorial.pack_weapon.hint", Name(GunInStash));
            TutorialStep ammo = Add("pack_ammo", () => HungryGun(out _) != null, () => HungryGun(out _) == null, () =>
            {
                HungryGun(out ItemData rounds);
                return ToPack(rounds);
            });
            ammo.Sticky = false;
            ammo.Hint = () =>
            {
                ItemData gun = HungryGun(out ItemData rounds);
                return Loc.Format("tutorial.pack_ammo.hint", Name(gun), Name(rounds));
            };

            // Первая постройка
            AddBuild("build_garden", "garden", () => Raids > 0 && Session.LootTotal <= 0, () => Has("garden"));
            TutorialStep wait = Add("build_wait", () => Has("garden") && !Built("garden"), () => Built("garden"), null);
            wait.Sticky = false;
            wait.Silent = true;
            wait.Hint = () =>
            {
                BuildingLot lot = FindLot(l => IsBuilding(l, "garden"));
                return Loc.Format("tutorial.build_wait.hint", UiFormat.Time(lot != null ? camp.RemainingSeconds(lot) : 0f));
            };
            Add("collect", () => FindLot(HasHarvest) != null, () => FindLot(HasHarvest) == null, () => GoTo(HasHarvest, "collect"));

            // Первый выживший: работа и вещи
            TutorialStep first = Add("survivor_work", () => Session.Camp.survivors.Exists(s => s != null && !s.IsAway) && FindLot(IsWorkplace) != null,
                () => Session.Camp.survivors.Exists(s => s != null && s.WorkLotId != null), () => Choice() ?? GoTo(IsWorkplace, "assign"));
            first.Task = () => Loc.Get(Picking ? "tutorial.people_work.task.window" : "tutorial.survivor_work.task");
            first.Hint = () => Loc.Get(Picking ? "tutorial.people_work.hint.window" : "tutorial.survivor_work.hint");
            AddPeopleSteps();

            // Первая ночь
            // Окно забора открывает и кнопка в окне места у ограды: герой у забора почти всегда стоит на таком месте
            bool FenceGrows() => camp.FenceLevel >= 2 || camp.FenceLot == null || camp.FenceLot.IsConstructing;
            TutorialStep night = AddBuild("night_prepare", CampController.FenceId, () => attacks != null && attacks.Attacks == 0 && Has("garden"),
                () => attacks == null || attacks.Attacks > 0 || FenceGrows(), CampController.IsFence, 2);
            night.Target = () => Lack(CampController.FenceId, 2).Length > 0 ? ToRaid() : ToFence("upgrade");
            Add("night_report", () => attacks != null && attacks.Attacks > 0 && !attacks.HasReport && FindLot(CanFix) != null,
                () => FindLot(IsBroken) == null, () => FindLot(IsBroken) == camp.FenceLot ? ToFence("repair") : GoTo(IsBroken, "repair")).Sticky = false;

            // Радио и первый сигнал
            Add("radio_tower", () => Built("radio_tower") && radio != null && radio.CanTurnOn, // без топлива не включить
                () => radio == null || radio.IsOn || radioEvents != null && radioEvents.IsOffered,
                () => GoTo(lot => IsBuilding(lot, "radio_tower"), "broadcast_on")).Sticky = false;
            Add("radio_signal", () => radioEvents != null && radioEvents.IsOffered,
                () => radioEvents == null || !radioEvents.IsOffered || radioEventWindow != null && radioEventWindow.activeInHierarchy,
                () => GoTo(lot => IsBuilding(lot, "radio_tower"), "radio_events"));

            // Дальше — лагерь по порядку, одна постройка за раз. Стоит в конце списка: всё срочное выше важнее
            bool AfterWall() => Raids > 0 && Has("garden") && (FenceGrows() || attacks != null && attacks.Attacks > 0);
            AddBuild("build_well", "well", AfterWall, () => Has("well"));
            AddBuild("upgrade_house", "house", () => AfterWall() && Has("well"), () => camp.HomeLevel >= 2 || HouseGrows,
                lot => IsBuilding(lot, "house"), 2);
            Add("furniture", () => camp.HomeLevel >= 2 && BedToAdd, () => Session.GetStat(InteriorWindow.StatOpened) > 0,
                () => GoTo(lot => IsBuilding(lot, "house"), "furniture")).Sticky = false;
            AddBuild("build_workshop", "workshop", () => camp.HomeLevel >= 2 && !HouseGrows, () => Has("workshop"));
            TutorialStep craft = Add("craft_first", () => Built("workshop"), () => Crafts > 0 || FindLot(l => camp.GetCraft(l).Active) != null, () =>
                craftWindow != null && craftWindow.IsOpen ? Ui(craftWindow.FirstMakeButton)
                    : CanCraftNow ? GoTo(lot => IsBuilding(lot, "workshop"), "craft") : ToRaid());
            craft.Hint = () => Loc.Get(craftWindow != null && craftWindow.IsOpen ? "tutorial.craft_first.hint.window"
                : CanCraftNow ? "tutorial.craft_first.hint" : "tutorial.craft_first.hint.need");
            Add("craft_take", () => Crafts == 0 && FindLot(l => camp.GetCraft(l).Ready) != null, () => FindLot(l => camp.GetCraft(l).Ready) == null, () =>
                craftWindow != null && craftWindow.IsOpen ? Ui(craftWindow.CollectButton) : GoTo(lot => camp.GetCraft(lot).Ready, "craft_collect")).Sticky = false;
            AddBuild("build_infirmary", "infirmary", () => Built("workshop") && Crafts > 0, () => Has("infirmary"));
            AddBuild("build_generator", "generator", () => Built("workshop") && Has("infirmary"), () => Has("generator"));
            AddBuild("build_radio_tower", "radio_tower", () => Built("generator"), () => Has("radio_tower"));
        }

        /// <summary>
        /// Что ещё можно с людьми: вещи, вылазка, другие постройки. Каждый шаг — когда это впервые можно сделать;
        /// кто уже делал сам (старые игры), тому не показываем. Перечитать — «?» в окнах выживших, вещей и вылазок.
        /// </summary>
        private void AddPeopleSteps()
        {
            // Окно часто закрывает подсказку, и на табличке остаётся только задача: в окне она говорит, что нажать
            TutorialStep gear = Add("people_gear", () => Session.LootTotal <= 0 && Session.Camp.survivors.Exists(CanDress) && (GearInStash || CanMakeGear),
                () => Session.Camp.survivors.FindAll(IsDressed).Count > 0, () =>
                {
                    if (!GearInStash)
                    {
                        return GoTo(lot => IsBuilding(lot, "workshop"), "craft");
                    }
                    RectTransform button = gearWindow != null && gearWindow.IsOpen ? gearWindow.EquipButton
                        : survivorsWindow == null ? null : survivorsWindow.FirstGearButton ?? survivorsWindow.OpenButtonRect;
                    return Ui(button);
                });
            gear.Sticky = false;
            gear.Task = () => Loc.Get(gearWindow != null && gearWindow.IsOpen ? "tutorial.people_gear.task.window" : "tutorial.people_gear.task");
            gear.Hint = () => Loc.Get(!GearInStash ? "tutorial.people_gear.hint.craft"
                : gearWindow != null && gearWindow.IsOpen ? "tutorial.people_gear.hint.window" : "tutorial.people_gear.hint");

            TutorialStep trip = Add("people_trip", () => CanSendSomeone, () => Session.GetStat(GameSession.StatExpeditionsSent) > 0, () =>
                Choice() ?? Ui(tripsWindow == null || survivorsWindow == null ? null : tripsWindow.IsOpen ? tripsWindow.FirstSendButton
                    : tripsWindow.OpenButtonRect ?? survivorsWindow.OpenButtonRect));
            trip.Sticky = false;
            trip.Task = () => Loc.Get(Picking ? "tutorial.people_trip.task.choose" : tripsWindow != null && tripsWindow.IsOpen ? "tutorial.people_trip.task.window" : "tutorial.people_trip.task");
            trip.Hint = () => Loc.Get(Picking ? "tutorial.people_work.hint.window" : tripsWindow != null && tripsWindow.IsOpen ? "tutorial.people_trip.hint.window" : "tutorial.people_trip.hint");

            TutorialStep work = Add("people_work", () => WorkedKinds == 1 && Session.Camp.survivors.Exists(s => s != null && s.IsFree) && FindLot(NeedsHands) != null,
                () => WorkedKinds > 1, () => Choice() ?? GoTo(NeedsHands, "assign"));
            work.Sticky = false;
            work.Task = () => Loc.Get(Picking ? "tutorial.people_work.task.window" : "tutorial.people_work.task");
            work.Hint = () =>
            {
                if (Picking)
                {
                    return Loc.Get("tutorial.people_work.hint.window");
                }
                BuildingLot lot = FindLot(NeedsHands);
                return Loc.Format("tutorial.people_work.hint", lot != null ? Loc.Get(lot.Building.nameKey) : string.Empty);
            };
        }

        /// <summary>Открыто окно, где выбирают человека.</summary>
        private bool Picking => Picker != null && Picker.IsOpen;

        /// <summary>Окно выбора открыто: стрелка на того, кого игра советует (выбрать можно любого).</summary>
        private TutorialTarget? Choice() => Picking ? Ui(Picker.AdvisedButton) : (TutorialTarget?)null;

        private static bool CanDress(SurvivorState survivor) => survivor != null && !survivor.IsAway && !survivor.IsGrandpa;

        /// <summary>На человеке есть вещь, которую дал игрок: пистолет-подарок первому охраннику не в счёт.</summary>
        private bool IsDressed(SurvivorState survivor)
        {
            if (survivor?.gear == null || survivor.IsGrandpa)
            {
                return false;
            }
            ItemData gift = Session.Camp.starterWeaponGiven && camp.SurvivorSettings != null ? camp.SurvivorSettings.starterWeapon : null;
            return survivor.gear.Exists(id => gift == null || id != gift.id);
        }

        private bool GearInStash => Array.Exists(SurvivorGear.Slots, slot => camp.GearOptions(slot).Count > 0);

        /// <summary>В Мастерской хватает на оружие или броню. Рецептов много, поэтому проверяем раз в пару секунд.</summary>
        private bool CanMakeGear
        {
            get
            {
                if (Time.unscaledTime >= nextGearCheck)
                {
                    nextGearCheck = Time.unscaledTime + 2f;
                    BuildingLot lot = FindLot(l => IsBuilding(l, "workshop") && l.Level > 0);
                    canMakeGear = false;
                    if (lot != null)
                    {
                        foreach (CraftRecipe recipe in camp.RecipesOf(lot))
                        {
                            canMakeGear |= SurvivorGear.SlotOf(recipe.output) != GearSlot.None && recipe.upgradeFrom == null && camp.CanCraft(lot, recipe).Ok;
                        }
                    }
                }
                return canMakeGear;
            }
        }

        private bool CanSendSomeone
        {
            get
            {
                // Снимать людей с работы ради урока не просим: ждём свободного
                if (expeditions == null || !Session.Camp.survivors.Exists(s => s != null && s.IsFree && !s.IsGrandpa))
                {
                    return false;
                }
                foreach (ExpeditionRoute route in expeditions.Routes)
                {
                    if (expeditions.CanSendTo(route))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>В скольких разных постройках кто-то работает.</summary>
        private int WorkedKinds
        {
            get
            {
                var kinds = new HashSet<string>();
                foreach (BuildingLot lot in camp.Lots)
                {
                    if (lot != null && !lot.IsEmpty && camp.WorkersOf(lot).Count > 0)
                    {
                        kinds.Add(lot.Building.id);
                    }
                }
                return kinds.Count;
            }
        }

        /// <summary>Постройка, где ещё никто не работает, а место есть.</summary>
        private bool NeedsHands(BuildingLot lot) => !lot.IsEmpty && camp.WorkplacesOf(lot) > 0 && camp.WorkersOf(lot).Count == 0;

        /// <summary>Герой отошёл от места, где появился: ходить умеет.</summary>
        private bool Walked()
        {
            if (camp.Hero == null)
            {
                return true;
            }
            walkedFrom ??= camp.Hero.position;
            return (camp.Hero.position - walkedFrom.Value).sqrMagnitude > 9f;
        }

        private bool HouseGrows => FindLot(lot => IsBuilding(lot, "house") && lot.IsConstructing) != null;

        private int Crafts => Session.GetStat(GameSession.StatCraftBatches);

        private bool CanCraftNow
        {
            get
            {
                BuildingLot lot = FindLot(l => IsBuilding(l, "workshop") && l.Level > 0);
                if (lot != null)
                {
                    foreach (CraftRecipe recipe in camp.RecipesOf(lot))
                    {
                        if (camp.CanCraft(lot, recipe).Ok)
                        {
                            return true;
                        }
                    }
                }
                return false;
            }
        }

        /// <summary>В Дом можно поставить ещё одну кровать, и на неё хватает.</summary>
        private bool BedToAdd
        {
            get
            {
                BuildingLot house = FindLot(lot => IsBuilding(lot, "house") && camp.HasInterior(lot));
                if (house == null)
                {
                    return false;
                }
                foreach (FurnitureData data in camp.FurnitureOptions(house))
                {
                    if (data.beds > 0 && camp.CanAddFurniture(house, data) is FurnitureCheck.Ok or FurnitureCheck.TooFar)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private TutorialStep Add(string id, Func<bool> start, Func<bool> done, Func<TutorialTarget> target)
        {
            var step = new TutorialStep { Id = id, Start = start, Done = done, Target = target, Key = InteractKey };
            flow.Add(step);
            return step;
        }

        /// <summary>«Построй…» во дворе: кнопка «ПОСТРОЙКИ» → карточка → место на экране и «Поставить».</summary>
        private TutorialStep AddBuild(string id, string building, Func<bool> start, Func<bool> done)
        {
            TutorialStep step = AddBuild(id, building, start, done, null);
            step.Target = () => Lack(building, 1).Length > 0 ? ToRaid() : ToBuild(building);
            Func<string> first = step.Hint;
            step.Hint = () => Lack(building, 1).Length > 0 ? first()
                : Puts(building) ? Loc.Get(touch ? "tutorial.place.hint.touch" : "tutorial.place.hint.pc")
                : buildMenu != null && buildMenu.IsOpen ? Loc.Format("tutorial.place.hint.card", BuildingName(building)) : first();
            return step;
        }

        private bool Puts(string building) => camp.IsYardPlacing && camp.Moving == null && camp.Placing.id == building;

        private TutorialTarget ToBuild(string building)
        {
            if (buildMenu == null)
            {
                return default;
            }
            if (camp.IsYardPlacing)
            {
                return Puts(building) && buildMenu.Bar.ConfirmButton != null ? Ui(buildMenu.Bar.ConfirmButton) : default;
            }
            if (buildMenu.IsOpen)
            {
                RectTransform card = buildMenu.CardRect(building);
                return card != null ? Ui(card) : default;
            }
            return rooms != null && rooms.HeroInside && rooms.ExitButton != null
                ? Ui((RectTransform)rooms.ExitButton.transform) : Ui(buildMenu.OpenButtonRect);
        }

        /// <summary>«Построй…»: не хватает материалов — вместо участка ведёт в рейд и говорит, чего и где искать.</summary>
        private TutorialStep AddBuild(string id, string building, Func<bool> start, Func<bool> done, Predicate<BuildingLot> where, int level = 1)
        {
            TutorialStep step = Add(id, start, done, () => Lack(building, level).Length > 0 ? ToRaid()
                : GoTo(where, level > 1 ? "upgrade" : "build:" + building));
            step.Task = () => Lack(building, level).Length > 0
                ? Loc.Format("tutorial.need.task_for", Loc.Get("tutorial." + id + ".task")) : Loc.Get("tutorial." + id + ".task");
            step.Hint = () =>
            {
                string lack = Lack(building, level);
                return lack.Length > 0 ? lack : Loc.Get("tutorial." + id + ".hint");
            };
            step.More = () =>
            {
                string lack = Lack(building, level);
                return lack.Length > 0 ? lack + "\n" + Loc.Get("tutorial.need.more")
                    : Loc.Format(level > 1 ? "tutorial.upgrade.more" : "tutorial.build.more", BuildingName(building));
            };
            return step;
        }

        private string BuildingName(string id)
        {
            BuildingData data = camp.Buildings.GetById(id);
            return data != null ? Loc.Get(data.nameKey) : string.Empty;
        }

        private string Lack(string buildingId, int level)
        {
            foreach (BuildingData data in camp.Buildings.Buildings)
            {
                if (data != null && data.id == buildingId)
                {
                    return UiFormat.Missing(data.GetLevel(level)?.cost, Session, expeditions != null ? expeditions.Settings : null);
                }
            }
            return string.Empty;
        }

        /// <summary>На ПК большую кнопку действия нажимают клавишей — она и стоит на плашке.</summary>
        private string InteractKey() => !touch && flow.Target.Ui == interactButton && interactButton != null
            ? KeyBindings.Label("interact") : null;

        private bool HordeWaits => attacks != null && attacks.Phase == NightPhase.Prep;

        private int Raids => Session.GetStat(GameSession.StatRaids);

        private bool ReadyReward
        {
            get
            {
                if (quests == null || quests.ReadyCount == 0)
                {
                    return false;
                }
                return quests.Journal().Exists(quest => quests.IsCompleted(quest) && quests.CanClaim(quest) == QuestClaimCheck.Ok);
            }
        }

        // ---------- Оружие ----------

        private static string Name(ItemData item) => item != null ? Loc.Get(item.nameKey) : string.Empty;

        private bool HasGun => Session.GetPackUse().Weapons > 0;

        private ItemData GunInStash => FirstGun(Session.CountInStash);

        private ItemData FirstGun(Func<ItemData, int> count)
        {
            foreach (ItemData item in Session.Items.Items)
            {
                if (item != null && Inventory.IsSlotWeapon(item) && count(item) > 0)
                {
                    return item;
                }
            }
            return null;
        }

        /// <summary>Ствол при герое, к которому с собой нет ни одного патрона, а на складе они есть.</summary>
        private ItemData HungryGun(out ItemData rounds)
        {
            rounds = null;
            foreach (ItemStack stack in Session.Carried)
            {
                if (stack.IsEmpty || !Inventory.IsSlotWeapon(stack.item) || stack.item.weapon.ammoItem == null)
                {
                    continue;
                }
                var kinds = new List<ItemData> { stack.item.weapon.ammoItem };
                if (stack.item.weapon.altAmmoItems != null)
                {
                    kinds.AddRange(stack.item.weapon.altAmmoItems);
                }
                if (kinds.Exists(kind => kind != null && Session.CountCarried(kind) > 0))
                {
                    continue;
                }
                rounds = kinds.Find(kind => kind != null && Session.CountInStash(kind) > 0 && Session.PackRoom(kind) > 0);
                if (rounds != null)
                {
                    return stack.item;
                }
            }
            return null;
        }

        /// <summary>«+» у предмета в сборах; окно закрыто — «В РЕЙД», которое его открывает.</summary>
        private TutorialTarget ToPack(ItemData item)
        {
            RectTransform plus = loadout != null && item != null ? loadout.PlusButton(item) : null;
            return Ui(plus != null ? plus : raidButton);
        }

        private TutorialTarget ToRaid() => Ui(loadoutWindow != null && loadoutWindow.activeInHierarchy
            ? FindIn(loadoutWindow, "StartButton") : raidButton);

        // ---------- Участки ----------

        private static bool IsBuilding(BuildingLot lot, string id) => !lot.IsEmpty && lot.Building.id == id;

        /// <summary>Постройка есть (хотя бы строится).</summary>
        private bool Has(string id) => FindLot(lot => IsBuilding(lot, id)) != null;

        /// <summary>Постройка достроена (уровень 1+).</summary>
        private bool Built(string id) => FindLot(lot => IsBuilding(lot, id) && lot.Level > 0) != null;

        private bool IsBroken(BuildingLot lot) => !lot.IsEmpty && camp.CanRepair(lot) != RepairCheck.NotDamaged;

        /// <summary>Сломано, и чинить есть чем: иначе подсказка требовала бы невозможного.</summary>
        private bool CanFix(BuildingLot lot) => !lot.IsEmpty && camp.CanRepair(lot) is RepairCheck.Ok or RepairCheck.TooFar;

        private bool HasHarvest(BuildingLot lot)
        {
            if (lot.IsEmpty || lot.Level <= 0 || lot.Building.category != BuildingCategory.Production)
            {
                return false;
            }
            ProductionInfo info = camp.GetProduction(lot);
            return info.Active && info.Stored > 0;
        }

        /// <summary>Куда поставить работника: огород, иначе любое производство.</summary>
        private bool IsWorkplace(BuildingLot lot) =>
            IsBuilding(lot, "garden") && lot.Level > 0 ||
            FindLot(l => IsBuilding(l, "garden") && l.Level > 0) == null &&
            !lot.IsEmpty && lot.Level > 0 && lot.Building.category == BuildingCategory.Production;

        private BuildingLot FindLot(Predicate<BuildingLot> match)
        {
            BuildingLot best = null;
            float bestDistance = float.MaxValue;
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot == null || !match(lot))
                {
                    continue;
                }
                float distance = camp.DistanceToHero(lot);
                if (distance < bestDistance)
                {
                    best = lot;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private TutorialTarget HouseDoor()
        {
            BuildingLot house = FindLot(lot => IsBuilding(lot, "house"));
            RectTransform enter = lotPanel != null ? lotPanel.Option("enter") : null;
            if (enter != null && camp.Selected == house)
            {
                return Ui(enter);
            }
            if (house != null && camp.NearbyLot == house && interactButton != null && interactButton.gameObject.activeInHierarchy)
            {
                return Ui(interactButton);
            }
            return house == null ? default : rooms != null
                ? TutorialTarget.Place(rooms.DoorOutside(house) + Vector3.up * 2.4f) : At(house);
        }

        /// <summary>
        /// «Сделай на участке»: кнопка на открытой панели участка; герой рядом с подходящим участком —
        /// большая кнопка действия; иначе — стрелка к ближайшему подходящему участку. Из дома сначала надо выйти.
        /// </summary>
        private TutorialTarget GoTo(Predicate<BuildingLot> match, string option)
        {
            RectTransform button = lotPanel != null ? lotPanel.Option(option) : null;
            if (button != null && camp.Selected != null && match(camp.Selected) &&
                (camp.IsHeroNear(camp.Selected) || button.GetComponent<Button>().interactable))
            {
                return Ui(button);
            }
            if (rooms != null && rooms.HeroInside && rooms.ExitButton != null)
            {
                return Ui((RectTransform)rooms.ExitButton.transform);
            }
            BuildingLot near = camp.NearbyLot;
            if (near != null && match(near) && camp.Selected != near && interactButton != null &&
                interactButton.gameObject.activeInHierarchy)
            {
                return Ui(interactButton);
            }
            BuildingLot lot = FindLot(match);
            return lot != null ? At(lot) : default;
        }

        /// <summary>К забору: подойти, открыть окно (или кнопку «Забор» в окне места у ограды) и нажать нужное.</summary>
        private TutorialTarget ToFence(string option)
        {
            BuildingLot fence = camp.FenceLot;
            RectTransform open = lotPanel != null ? lotPanel.Option("fence") : null;
            if (open != null && camp.Selected != null && camp.IsHeroNear(fence))
            {
                return Ui(open);
            }
            if (camp.Selected != fence && camp.NearbyLot != null && camp.Selected != camp.NearbyLot && camp.IsHeroNear(fence) &&
                (camp.NearbyLot == fence || camp.NearbyLot.Size == LotSize.Perimeter) &&
                interactButton != null && interactButton.gameObject.activeInHierarchy)
            {
                return Ui(interactButton);
            }
            return GoTo(CampController.IsFence, option);
        }

        private static TutorialTarget At(BuildingLot lot) =>
            TutorialTarget.Place(lot.Center + Vector3.up * (lot.IsEmpty ? 0.6f : 3.4f));

        /// <summary>Над кнопками сборов — сила орды, стрелка не должна её закрывать.</summary>
        private static TutorialTarget PrepButton(RectTransform rect) => new TutorialTarget { Ui = rect, Side = Vector2.right };

        private static TutorialTarget Ui(RectTransform rect) => TutorialTarget.Button(rect);

        private static RectTransform FindIn(GameObject root, string name)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>())
            {
                if (rect.name == name)
                {
                    return rect;
                }
            }
            return null;
        }

        // ---------- Каждый кадр ----------

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                Evaluate();
            }
        }

        /// <summary>Пересчитать шаг сейчас (для тестов).</summary>
        public void Evaluate()
        {
            nextCheck = Time.unscaledTime + 0.2f;
            flow.Evaluate();
            if (nightHud != null)
            {
                nightHud.RefillOnRight(flow.Current != null && flow.Current.Id == "horde_refill");
            }
            if (attacks != null)
            {
                attacks.PrepHeld = flow.Current != null && flow.Current.Horde;
            }
        }

        // Экран базы спрятан (ночной бой): табличка на своём холсте, сама бы не ушла
        private void OnDisable()
        {
            if (banner != null)
            {
                banner.Hide();
            }
            if (attacks != null)
            {
                attacks.PrepHeld = false;
            }
        }

        // Строка «Цель» ждёт, пока висит задача: две разные цели на экране путали. Плашки — под табличку
        private void LateUpdate()
        {
            if (goalLine != null)
            {
                goalLine.Quiet = banner.Visible;
            }
            if (toast != null)
            {
                float y = banner.Visible ? Mathf.Min(toastHome, -banner.Bottom - 10f) : toastHome;
                if (!Mathf.Approximately(toast.anchoredPosition.y, y))
                {
                    toast.anchoredPosition = new Vector2(toast.anchoredPosition.x, y);
                }
            }
        }

        private bool Blocked(TutorialStep step, TutorialTarget where)
        {
            foreach (GameObject window in waitWhileActive)
            {
                if (window != null && window.activeInHierarchy)
                {
                    return true;
                }
            }
            // В сборах — только шаги, которые ведут внутрь этого окна
            if (loadoutWindow != null && loadoutWindow.activeInHierarchy &&
                (where.Ui == null || !where.Ui.IsChildOf(loadoutWindow.transform)))
            {
                return true;
            }
            if (questWindow != null && questWindow.IsOpen && step.Id != "quest_reward")
            {
                return true;
            }
            if (craftWindow != null && craftWindow.IsOpen)
            {
                return where.Ui == null || step.Id != "craft_first" && step.Id != "craft_take";
            }
            if (guideWindow == null)
            {
                guideWindow = FindAnyObjectByType<BuildingGuideWindow>();
            }
            if (guideWindow != null && (guideWindow.IsOpen || guideWindow.Waiting && !step.Horde) || interiorWindow != null && interiorWindow.IsOpen)
            {
                return true; // читает, зачем постройка, или расставляет мебель
            }
            // Окно рюкзака ставит код (BaseScreen), в списке сцены его нет
            if (backpackWindow == null)
            {
                backpackWindow = FindAnyObjectByType<BackpackWindow>();
            }
            return backpackWindow != null && backpackWindow.IsOpen;
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, LotInfoPanel panel, RectTransform raid, RectTransform interact,
            GameObject loadoutRoot, GameObject radioEventsWindow, GameObject[] wait)
        {
            camp = controller;
            lotPanel = panel;
            raidButton = raid;
            interactButton = interact;
            loadoutWindow = loadoutRoot;
            radioEventWindow = radioEventsWindow;
            waitWhileActive = wait;
        }
#endif
    }
}
