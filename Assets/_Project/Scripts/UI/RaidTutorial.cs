using System;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Обучение в рейде: тот же вид, что на базе, — задача сверху, стрелка к ящику или выходу, рамка вокруг кнопки
    /// (<see cref="TutorialBanner"/>, <see cref="TutorialFlow"/>). На ПК вместо кнопки — клавиша на жёлтой плашке.
    /// Сначала срочное (рана, зомби, пустой магазин), остальное — по порядку: пройтись, обыскать, рюкзак, ещё ящики, домой.
    /// Первый рейд на ферму — урок (<see cref="FarmLesson"/>): шаги строго по одному, <see cref="BuildLesson"/>.
    /// Состояние общее с базой — <c>CampState.tutorial</c>. id шагов (в сохранении — не менять): raid_move, raid_shoot,
    /// raid_reload, raid_melee, raid_heal, raid_hold, raid_weapon, raid_ammo, raid_loot, raid_bag, raid_bag_close, raid_crates,
    /// raid_rescue, raid_extract, raid_camera, raid_exit_closed. Советы о боссах — <see cref="BossTip"/>.
    /// </summary>
    public class RaidTutorial : MonoBehaviour
    {
        private const float CheckInterval = 0.2f;
        private const float MoveDistance = 2.5f;
        private const float EnemyNoticeRadius = 14f;
        private const float MeleeNoticeRadius = 4f;
        private const float CloseEnemyRadius = 8f;
        private const float ExtractAfterSeconds = 240f;
        private const float LeaveProgress = 0.9f; // из круга выхода уже не уйдёт
        private const int CratesToSearch = 3;
        private const float BannerTop = 12f;
        private const float LeftEdge = 500f;  // здоровье героя
        private const float RightEdge = 480f; // пауза и патроны

        private TutorialBanner banner;
        private TutorialFlow flow;
        private float nextCheck;
        private float startTime;

        private Transform player;
        private Health playerHealth;
        private PlayerShooter shooter;
        private PlayerMelee melee;
        private LootSearcher searcher;
        private Inventory inventory;
        private RaidInventoryScreen bag;
        private PauseMenu pause;
        private RaidMap map;
        private ExitChoiceWindow exitChoice;
        private ItemBarHud itemBar;
        private BossHealthBar bossBar;
        private RaidCameraControl cameraControl;
        private GameObject touchControls;
        private LootContainer[] crates = new LootContainer[0];
        private FarmLesson lesson;
        private TutorialStep closedExit;

        private Vector3 startPosition;
        private int killsAtStart;
        private int cratesOpened;
        private int lastMagazine = -1;
        private bool shotKill;
        private WeaponData lastWeapon;
        private ItemData lastAmmo;
        private bool reloaded;
        private bool meleeUsed;
        private bool openedBag;
        private bool healed;
        private bool weaponChanged;
        private bool ammoChanged;

        [Tooltip("Выходы рейда (стрелка «к выходу»), задаёт генератор")]
        [SerializeField] private ExtractionZone[] exits = new ExtractionZone[0];

        private static GameSession Session => GameSession.Instance;
        private bool Touch => touchControls != null && touchControls.activeInHierarchy;

        /// <summary>id показанного шага (null — ничего). Для тестов.</summary>
        public string CurrentStep => banner != null && banner.Visible ? flow.Current?.Id : null;

        /// <summary>Низ таблички обучения от верха экрана (0 — её нет): надписи рейда встают под неё.</summary>
        public float PlateBottom => banner != null && banner.Visible ? banner.Bottom : 0f;

        private void Start()
        {
            startTime = Time.time;
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null)
            {
                enabled = false;
                return;
            }
            player = playerGo.transform;
            startPosition = player.position;
            playerHealth = playerGo.GetComponent<Health>();
            shooter = playerGo.GetComponent<PlayerShooter>();
            melee = playerGo.GetComponent<PlayerMelee>();
            searcher = playerGo.GetComponent<LootSearcher>();
            inventory = playerGo.GetComponent<Inventory>();
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            pause = FindAnyObjectByType<PauseMenu>();
            map = FindAnyObjectByType<RaidMap>();
            bossBar = FindAnyObjectByType<BossHealthBar>();
            touchControls = GameObject.Find("TouchControls");
            crates = FindObjectsByType<LootContainer>();
            killsAtStart = Session.GetStat(RaidStats.Kills);
            lesson = FindAnyObjectByType<FarmLesson>();

            if (searcher != null)
            {
                searcher.ContainerOpened += OnContainerOpened;
            }
            if (playerHealth != null)
            {
                playerHealth.Healed += OnHealed;
            }
            if (melee != null)
            {
                melee.Landed += OnMelee;
            }
            if (shooter != null)
            {
                shooter.EnemyHit += OnEnemyHit;
            }
            banner = TutorialBanner.Create(transform, 55, LeftEdge, RightEdge, BannerTop, player);
            banner.Grow = true;
            flow = new TutorialFlow(banner, Blocked);
            BossTip.Attach(transform, player);
            ToxicTip.Attach(transform, player);
            if (Lesson)
            {
                BuildLesson();
            }
            else
            {
                BuildSteps();
            }
        }

        private void OnDestroy()
        {
            if (searcher != null)
            {
                searcher.ContainerOpened -= OnContainerOpened;
            }
            if (playerHealth != null)
            {
                playerHealth.Healed -= OnHealed;
            }
            if (melee != null)
            {
                melee.Landed -= OnMelee;
            }
            if (shooter != null)
            {
                shooter.EnemyHit -= OnEnemyHit;
            }
        }

        private void OnMelee(int hits) => meleeUsed |= hits > 0; // взмах мимо — не урок

        private void OnEnemyHit(Health enemy) => shotKill |= !enemy.IsAlive;

        private void OnContainerOpened(LootContainer container) => cratesOpened++;

        private void OnHealed(float amount) => healed = true;

        // ---------- Урок на ферме ----------

        private bool Lesson => lesson != null && lesson.On;

        /// <summary>Первый рейд: одно дело за раз, следующее — когда вышло это.</summary>
        private void BuildLesson()
        {
            // Первая же рана — когда рядом уже никого
            Add("raid_heal", () => TutorialFlow.IsDone("raid_shoot") && Calm && HealItem() != null
                                   && playerHealth.Current < playerHealth.Max * lesson.Settings.healLessonBelow,
                () => healed, HealTarget, () => KeyBindings.Label("heal")).Sticky = false;

            // Пришёл к выходу раньше времени: почему закрыто и что сделать. Стрелка — к делу, которое сейчас ждёт
            closedExit = Add("raid_exit_closed", () => lesson.AtClosedExit && !EnemyWithin(CloseEnemyRadius), () => false,
                () => flow.Waiting(closedExit)?.Target?.Invoke() ?? default, null);
            closedExit.Sticky = false;
            closedExit.Hint = ClosedExitHint;
            closedExit.Why = () => Captive ? Loc.Get("tutorial.raid_exit_closed.why") : null;

            // Ходить и лутать
            TutorialStep move = Add("raid_move", Always, () => cratesOpened > 0 || Flat(player.position - startPosition) >= MoveDistance,
                () => OnStick ? Button("MoveStick_Background") : CrateTarget(), () => Loc.Get("ui.tutorial.move_keys"));
            move.Task = () => Loc.Get(OnStick ? "tutorial.raid_move.task_stick" : "tutorial.raid_move.task");
            move.Hint = () => Loc.Get(OnStick ? "tutorial.raid_move.hint_stick" : HintKey("raid_move"));
            Add("raid_loot", Always, () => cratesOpened > 0, CrateTarget, null);
            Add("raid_bag", Always, () => openedBag, () => Button("BagButton"), () => KeyBindings.Label("bag"));
            Add("raid_bag_close", Always, () => openedBag && !(bag != null && bag.IsOpen),
                () => TutorialTarget.Button(bag != null && bag.IsOpen ? bag.CloseButton : null), () => KeyBindings.Label("bag"));

            // Драться
            Add("raid_shoot", Always, () => shotKill, () => ZombieTarget("FireButton", EnemyNoticeRadius), () => Loc.Get("ui.tutorial.mouse_left"))
                .Why = () => Loc.Get("tutorial.raid_shoot.why_lesson");
            Add("raid_reload", Always, () => reloaded || shooter == null || !shooter.CanReload,
                () => Button("ReloadButton"), () => KeyBindings.Label("reload"));
            Add("raid_melee", Always, () => melee == null || meleeUsed && lesson.Zombie == null,
                () => ZombieTarget("MeleeButton", MeleeNoticeRadius), () => KeyBindings.Label("melee"));

            // Собрать лут, спасти человека, уйти
            Add("raid_crates", Always, () => cratesOpened >= lesson.Settings.cratesToSearch || NearestCrate() == null, CrateTarget, null)
                .Task = () => Loc.Format("tutorial.raid_crates.task", cratesOpened, lesson.Settings.cratesToSearch);
            Add("raid_rescue", Always, () => lesson.Survivor == null || !lesson.Survivor.IsCaptive,
                () => lesson.Survivor != null ? TutorialTarget.Place(lesson.Survivor.transform.position + Vector3.up * 1.6f) : default, null);
            AddExtract(Always);
        }

        private bool Captive => lesson.Survivor != null && lesson.Survivor.IsCaptive;

        private string ClosedExitHint()
        {
            TutorialStep next = flow.Waiting(closedExit);
            if (next == null || next.Id == "raid_rescue")
            {
                return Loc.Get("tutorial.raid_exit_closed.hint");
            }
            string task = next.Task != null ? next.Task() : Loc.Get("tutorial." + next.Id + ".task");
            return Loc.Format(Captive ? "tutorial.raid_exit_closed.hint_first" : "tutorial.raid_exit_closed.hint_last", task);
        }

        private static bool Always() => true;

        /// <summary>На телефоне сначала показываем сам круг, а стрелку к ящику — когда герой тронулся с места.</summary>
        private bool OnStick => Touch && Flat(player.position - startPosition) < 0.3f;

        /// <summary>Мертвец далеко — стрелка на него, подошёл — кнопка, которую жать (на ПК кнопок нет — всегда он сам).</summary>
        private TutorialTarget ZombieTarget(string button, float near)
        {
            Enemies.ZombieAI zombie = lesson.Zombie;
            if (zombie == null)
            {
                return default;
            }
            return Touch && Flat(zombie.transform.position - player.position) < near
                ? Button(button) : TutorialTarget.Place(zombie.transform.position + Vector3.up * 1.2f);
        }

        private void TickLesson()
        {
            // У закрытого выхода урок не стоит: идёт то дело, что ждёт под подсказкой
            string step = (flow.Current == closedExit ? flow.Waiting(closedExit) : flow.Current)?.Id;
            if (step == "raid_shoot")
            {
                lesson.SpareAmmo(shooter, inventory);
            }
            lesson.Tick(step == "raid_shoot" || step == "raid_melee", step == "raid_crates", step == "raid_rescue", TutorialFlow.IsDone("raid_rescue"));
        }

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // Срочное: показывается, только пока нужно
            Urgent("raid_heal", () => playerHealth != null && playerHealth.Current <= playerHealth.Max * 0.5f && HealItem() != null,
                () => healed, "HealButton", "heal").Target = HealTarget;
            Urgent("raid_shoot", () => EnemyWithin(EnemyNoticeRadius), () => Session.GetStat(RaidStats.Kills) > killsAtStart,
                "FireButton", null).Key = () => Touch ? null : Loc.Get("ui.tutorial.mouse_left");
            Urgent("raid_reload", () => shooter != null && shooter.Weapon != null && shooter.StatsOf(shooter.Weapon).Magazine > 4
                                        && shooter.AmmoInMagazine <= 3 && shooter.CanReload,
                () => reloaded, "ReloadButton", "reload");
            Urgent("raid_melee", () => melee != null && Session.GetStat(RaidStats.Kills) > killsAtStart && EnemyWithin(MeleeNoticeRadius),
                () => meleeUsed, "MeleeButton", "melee");

            Add("raid_move", () => true, () => cratesOpened > 0 || Flat(player.position - startPosition) >= MoveDistance,
                () => Button("MoveStick_Background"), () => Loc.Get("ui.tutorial.move_keys"));

            // Оружие и патроны: спокойно, когда рядом никого
            TutorialStep hold = Add("raid_hold", () => GunInBag() != null && Calm, () => GunInBag() == null, HoldTarget,
                () => bag != null && bag.IsOpen ? null : KeyBindings.Label("bag"));
            hold.Hint = () => Loc.Format(HintKey("raid_hold"), GunInBag() is ItemData gun ? Loc.Get(gun.nameKey) : string.Empty);
            Add("raid_weapon", () => shooter != null && shooter.Weapons.Count > 1 && Calm, () => weaponChanged,
                () => Button("WeaponCell_" + OtherWeapon), () => (OtherWeapon + 1).ToString()).Sticky = false;
            TutorialStep ammo = Add("raid_ammo", () => OtherAmmo() != null && Calm, () => ammoChanged,
                () => Button(AmmoSwapHud.ButtonName), () => KeyBindings.Label("ammo"));
            ammo.Sticky = false;
            ammo.Hint = () => Loc.Format(HintKey("raid_ammo"), OtherAmmo() is ItemData item ? Loc.Get(item.nameKey) : string.Empty);

            // Добыча и дорога домой
            Add("raid_loot", () => NearestCrate() != null, () => cratesOpened > 0, CrateTarget, null);
            Add("raid_bag", () => cratesOpened > 0 || TutorialFlow.IsDone("raid_loot"), () => openedBag,
                () => Button("BagButton"), () => KeyBindings.Label("bag"));
            Add("raid_camera", () => TutorialFlow.IsDone("raid_bag") && Calm, () => CameraUsed, null,
                () => KeyBindings.Label(KeyBindings.CameraLeft) + "  " + KeyBindings.Label(KeyBindings.CameraRight)).Sticky = false;
            AddExtract(() => TutorialFlow.IsDone("raid_bag") && (TutorialFlow.IsDone("raid_crates") || BagFull || NearestCrate() == null)
                             || Time.time - startTime >= ExtractAfterSeconds);
            Add("raid_crates", () => TutorialFlow.IsDone("raid_bag") && !TutorialFlow.IsDone("raid_extract") && NearestCrate() != null,
                () => cratesOpened >= CratesToSearch, CrateTarget, null)
                .Task = () => Loc.Format("tutorial.raid_crates.task", cratesOpened, CratesToSearch);
        }

        /// <summary>«Домой»: с человеком, которого спасли, — вместе с ним; уже в круге — не выходить.</summary>
        private void AddExtract(Func<bool> start)
        {
            TutorialStep step = Add("raid_extract", start, Leaving, () => Lagging ? TutorialTarget.Place(lesson.Survivor.transform.position + Vector3.up * 2f) : ExitTarget(), null);
            step.Task = () => Loc.Format("tutorial." + ExtractText + ".task", CompanionName);
            step.Hint = () => Loc.Format("tutorial." + ExtractText + ".hint", CompanionName);
        }

        private string ExtractText => PlayerInExit() ? "raid_extract_zone" : Lagging ? "raid_extract_wait"
            : Companion != null ? "raid_extract_with" : "raid_extract";

        private RescueSurvivor Companion => Lesson && lesson.Survivor != null && lesson.Survivor.IsFollowing ? lesson.Survivor : null;

        private string CompanionName => Companion != null ? Companion.Person.DisplayName : string.Empty;

        private bool Lagging => Companion != null && Companion.IsWaiting;

        private TutorialTarget HealTarget() => Touch ? Button("HealButton")
            : TutorialTarget.Button(ItemBar != null ? ItemBar.CellOf(HealItem()) : null);

        private TutorialStep Add(string id, Func<bool> start, Func<bool> done, Func<TutorialTarget> target, Func<string> key)
        {
            var step = new TutorialStep
            {
                Id = id, Start = start, Done = done, Target = target,
                Key = () => Touch ? null : key?.Invoke(),
                Hint = () => Loc.Get(HintKey(id)),
                More = () => TutorialFlow.TextOf(id, Touch ? "more.touch" : "more.pc") ?? TutorialFlow.TextOf(id, "more"),
            };
            flow.Add(step);
            return step;
        }

        private TutorialStep Urgent(string id, Func<bool> start, Func<bool> done, string button, string key)
        {
            TutorialStep step = Add(id, start, done, () => Button(button), () => key != null ? KeyBindings.Label(key) : null);
            step.Sticky = false;
            return step;
        }

        /// <summary>На телефоне и ПК по-разному — два текста, одинаково — один.</summary>
        private string HintKey(string id)
        {
            string part = Touch ? !GameSettings.AutoAim && TutorialFlow.TextOf(id, "hint.touch_manual") != null
                ? "hint.touch_manual" : "hint.touch" : "hint.pc";
            return "tutorial." + id + "." + (TutorialFlow.TextOf(id, part) != null ? part : "hint");
        }

        private bool CameraUsed
        {
            get
            {
                if (cameraControl == null)
                {
                    cameraControl = FindAnyObjectByType<RaidCameraControl>();
                }
                return cameraControl != null && cameraControl.Used;
            }
        }

        private bool Calm => !EnemyWithin(EnemyNoticeRadius);

        private bool BagFull => inventory != null && inventory.UsedSlots >= inventory.SlotCount - 1;

        /// <summary>Ствол лежит в рюкзаке грузом, а в слоте оружия — бесплатный пистолет.</summary>
        private ItemData GunInBag()
        {
            if (inventory == null || !inventory.HasStarterWeapon)
            {
                return null;
            }
            foreach (ItemStack stack in inventory.Slots)
            {
                if (!stack.IsEmpty && Inventory.IsSlotWeapon(stack.item) && inventory.CountHeld(stack.item) == 0)
                {
                    return stack.item;
                }
            }
            return null;
        }

        private int OtherWeapon => shooter.Weapons.Count < 2 ? 0 : (shooter.CurrentWeaponIndex + 1) % shooter.Weapons.Count;

        /// <summary>Другие патроны к стволу в руках, которые есть с собой; null — таких нет.</summary>
        private ItemData OtherAmmo()
        {
            ItemData next = shooter != null ? shooter.NextAmmo() : null;
            return next != null && inventory != null && inventory.Count(next) > 0 ? next : null;
        }

        private ItemBarHud ItemBar => itemBar != null ? itemBar : itemBar = FindAnyObjectByType<ItemBarHud>();

        // ---------- Проверка ----------

        private void Update()
        {
            TrackEvents();
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckInterval;
                bool inBag = bag != null && bag.IsOpen;
                banner.Spotlight = inBag;
                banner.Low = inBag;
                flow.Evaluate();
                if (Lesson)
                {
                    TickLesson();
                }
            }
        }

        /// <summary>То, что надо ловить каждый кадр: перезарядка, смена ствола и патронов, открытый рюкзак.</summary>
        private void TrackEvents()
        {
            if (shooter != null)
            {
                WeaponData weapon = shooter.Weapon;
                int magazine = shooter.AmmoInMagazine;
                ItemData ammo = shooter.LoadedAmmoItem; // не выбранные, а уже заряженные: смену могли отменить
                if (lastWeapon == weapon)
                {
                    reloaded |= lastMagazine >= 0 && magazine > lastMagazine;
                    // Прежние кончились — оружие само берёт другие, это не заслуга игрока
                    ammoChanged |= lastAmmo != null && ammo != lastAmmo && inventory != null && inventory.Count(lastAmmo) > 0;
                }
                else if (lastWeapon != null && !(bag != null && bag.IsOpen)) // перекладывание в рюкзаке не в счёт
                {
                    weaponChanged = true;
                }
                lastWeapon = weapon;
                lastMagazine = magazine;
                lastAmmo = ammo;
            }
            openedBag |= bag != null && bag.IsOpen;
        }

        private bool Blocked(TutorialStep step, TutorialTarget where)
        {
            if (playerHealth != null && !playerHealth.IsAlive || bossBar != null && bossBar.Shown)
            {
                return true; // в бою с боссом на этом месте его здоровье
            }
            if (exitChoice == null)
            {
                exitChoice = FindAnyObjectByType<ExitChoiceWindow>();
            }
            if (pause != null && pause.IsOpen || map != null && map.IsOpen || exitChoice != null && exitChoice.IsOpen)
            {
                return true;
            }
            return bag != null && bag.IsOpen && step.Id != "raid_hold" && step.Id != "raid_bag_close";
        }

        // ---------- Цели ----------

        /// <summary>Экранная кнопка по имени; на ПК таких кнопок нет, но ячейки оружия и предметов есть везде.</summary>
        private static TutorialTarget Button(string name)
        {
            GameObject go = GameObject.Find(name);
            return TutorialTarget.Button(go != null ? go.transform as RectTransform : null);
        }

        private TutorialTarget HoldTarget() => bag != null && bag.IsOpen
            ? TutorialTarget.Button(bag.HoldButton(GunInBag())) : Button("BagButton");

        private TutorialTarget CrateTarget()
        {
            LootContainer crate = NearestCrate();
            return crate != null ? TutorialTarget.Place(crate.transform.position + Vector3.up * 0.9f) : default;
        }

        private TutorialTarget ExitTarget()
        {
            ExtractionZone best = null;
            float bestDistance = float.MaxValue;
            foreach (ExtractionZone exit in exits)
            {
                if (exit == null || !exit.isActiveAndEnabled)
                {
                    continue;
                }
                float distance = Flat(exit.transform.position - player.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = exit;
                }
            }
            return best != null ? TutorialTarget.Place(best.transform.position + Vector3.up * 1.2f) : default;
        }

        private LootContainer NearestCrate()
        {
            LootContainer best = null;
            float bestDistance = float.MaxValue;
            foreach (LootContainer crate in crates)
            {
                if (crate == null || crate.IsSearched || !crate.isActiveAndEnabled)
                {
                    continue;
                }
                float distance = Flat(crate.transform.position - player.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = crate;
                }
            }
            return best;
        }

        private ItemData HealItem()
        {
            if (inventory == null)
            {
                return null;
            }
            foreach (ItemStack stack in inventory.AllStacks)
            {
                if (stack != null && !stack.IsEmpty && stack.item.category == ItemCategory.Medical && stack.item.healAmount > 0f)
                {
                    return stack.item;
                }
            }
            return null;
        }

        private bool EnemyWithin(float radius)
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h != null && h.IsAlive && h.Team == Team.Enemy && Flat(h.transform.position - player.position) < radius
                    && h.TryGetComponent(out Enemies.ZombieAI _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool PlayerInExit()
        {
            foreach (ExtractionZone exit in exits)
            {
                if (exit != null && exit.PlayerInside)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Стоит в круге, и до ухода осталось чуть-чуть: шаг пройден. Зашёл и вышел — ещё нет.</summary>
        private bool Leaving()
        {
            foreach (ExtractionZone exit in exits)
            {
                if (exit != null && exit.PlayerInside && exit.Progress >= LeaveProgress)
                {
                    return true;
                }
            }
            return false;
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }
    }
}
