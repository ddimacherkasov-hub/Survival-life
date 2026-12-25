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
    /// Состояние общее с базой — <c>CampState.tutorial</c>. id шагов (в сохранении — не менять): raid_move, raid_shoot,
    /// raid_reload, raid_melee, raid_heal, raid_hold, raid_weapon, raid_ammo, raid_loot, raid_bag, raid_crates, raid_extract, raid_camera.
    /// </summary>
    public class RaidTutorial : MonoBehaviour
    {
        private const float CheckInterval = 0.2f;
        private const float MoveDistance = 2.5f;
        private const float EnemyNoticeRadius = 14f;
        private const float MeleeNoticeRadius = 4f;
        private const float ExtractAfterSeconds = 240f;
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

        private Vector3 startPosition;
        private int killsAtStart;
        private int cratesOpened;
        private int lastMagazine = -1;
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
            banner = TutorialBanner.Create(transform, 55, LeftEdge, RightEdge, BannerTop, player);
            flow = new TutorialFlow(banner, Blocked);
            BuildSteps();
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
        }

        private void OnMelee(int hits) => meleeUsed = true;

        private void OnContainerOpened(LootContainer container) => cratesOpened++;

        private void OnHealed(float amount) => healed = true;

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // Срочное: показывается, только пока нужно
            Urgent("raid_heal", () => playerHealth != null && playerHealth.Current <= playerHealth.Max * 0.5f && HealItem() != null,
                () => healed, "HealButton", "heal")
                .Target = () => Touch ? Button("HealButton") : TutorialTarget.Button(ItemBar != null ? ItemBar.CellOf(HealItem()) : null);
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
                () => TutorialTarget.Button(ItemBar != null ? ItemBar.CellOf(OtherAmmo()) : null), () => KeyBindings.Label("ammo"));
            ammo.Sticky = false;
            ammo.Hint = () => Loc.Format(HintKey("raid_ammo"), OtherAmmo() is ItemData item ? Loc.Get(item.nameKey) : string.Empty);

            // Добыча и дорога домой
            Add("raid_loot", () => NearestCrate() != null, () => cratesOpened > 0, CrateTarget, null);
            Add("raid_bag", () => cratesOpened > 0 || TutorialFlow.IsDone("raid_loot"), () => openedBag,
                () => Button("BagButton"), () => KeyBindings.Label("bag"));
            Add("raid_camera", () => TutorialFlow.IsDone("raid_bag") && Calm, () => CameraUsed, null,
                () => KeyBindings.Label(KeyBindings.CameraLeft) + "  " + KeyBindings.Label(KeyBindings.CameraRight)).Sticky = false;
            Add("raid_extract", () => TutorialFlow.IsDone("raid_bag") && (TutorialFlow.IsDone("raid_crates") || BagFull || NearestCrate() == null)
                                      || Time.time - startTime >= ExtractAfterSeconds,
                PlayerInExit, ExitTarget, null);
            Add("raid_crates", () => TutorialFlow.IsDone("raid_bag") && !TutorialFlow.IsDone("raid_extract") && NearestCrate() != null,
                () => cratesOpened >= CratesToSearch, CrateTarget, null)
                .Task = () => Loc.Format("tutorial.raid_crates.task", cratesOpened, CratesToSearch);
        }

        private TutorialStep Add(string id, Func<bool> start, Func<bool> done, Func<TutorialTarget> target, Func<string> key)
        {
            var step = new TutorialStep
            {
                Id = id, Start = start, Done = done, Target = target,
                Key = () => Touch ? null : key?.Invoke(),
                Hint = () => Loc.Get(HintKey(id)),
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

        private string HintKey(string id) => "tutorial." + id + (Touch ? ".hint.touch" : ".hint.pc");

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
            }
        }

        /// <summary>То, что надо ловить каждый кадр: перезарядка, смена ствола и патронов, открытый рюкзак.</summary>
        private void TrackEvents()
        {
            if (shooter != null)
            {
                WeaponData weapon = shooter.Weapon;
                int magazine = shooter.AmmoInMagazine;
                ItemData ammo = shooter.CurrentAmmoItem;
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
            return bag != null && bag.IsOpen && step.Id != "raid_hold";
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
                if (stack != null && !stack.IsEmpty && stack.item.healAmount > 0f)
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

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }
    }
}
