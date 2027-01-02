using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Pool;
using Random = UnityEngine.Random;
using SurvivalLife.Visual;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Стрельба героя и смена оружия.
    /// ПК: герой смотрит на курсор, огонь — ЛКМ (или пробел).
    /// Телефон / геймпад: кнопка «Огонь» (правый курок), автоприцел в ближайшего видимого врага
    /// (с учётом приоритета цели). Взялся за мышь — прицел её, пока не тронули геймпад.
    /// Навёл мышь на врага — пуля летит в него самого, куда бы на нём ни указал (<see cref="AimPicker"/>).
    /// Красный прицел, доводка, упреждение и разброс стоя/на бегу — <see cref="ShootingFeel"/>.
    /// Перезарядка: R / кнопка West геймпада / экранная кнопка, или автоматически при пустом магазине.
    /// Тип патронов (обычные/бронебойные/зажигательные): B / крестовина вниз / ДОЛГОЕ нажатие перезарядки / ячейка
    /// на экране (<c>ItemBarHud</c>). Старые патроны уходят из магазина в карман, когда вставлены новые.
    /// Смена оружия: C / 1-5 / левый бампер геймпада / экранная кнопка.
    /// Оружие — три слота (<see cref="Inventory.Weapons"/>); бесплатный пистолет (<see cref="weapon"/>) занимает один, пока есть место.
    /// Патроны для перезарядки берутся из рюкзака (ammoItem оружия). Удар битой — <see cref="PlayerMelee"/>.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerShooter : MonoBehaviour
    {
        [Tooltip("Стартовое оружие, есть всегда (пистолет)")]
        [SerializeField] private WeaponData weapon;
        [SerializeField] private Bullet bulletPrefab;
        [Tooltip("Вспышка у ствола (необязательно)")]
        [SerializeField] private MuzzleFlash muzzleFlash;

        private CharacterVisual visual;
        private GameSession weaponSession;

        private void RefreshAttachments()
        {
            if (visual != null && Weapon != null)
            {
                ShowWeapon(Weapon);
            }
            AmmoChanged?.Invoke();
        }
        private Vector3 shotDirection;
        // Столько герой держит стойку после выстрела: между нажатиями «Огонь» на бегу он не вертится от врага и обратно
        private const float AimHold = .7f;
        private float holdAimUntil;
        private WeaponData pendingFlash;
        private Action<Vector3?> pendingShell; // снаряд вылетает в LateUpdate: руки уже встали, дуло на месте
        private EffectBurst flashing;          // вспышка, которая ещё держится у дула
        private float flashingUntil;
        private bool flashingLeft;
        private readonly List<Bullet> leaving = new List<Bullet>(); // пули последнего выстрела, след ещё у дула
        private float leavingUntil;
        private Quaternion barrelTurn = Quaternion.identity; // на выстреле ствол смотрит туда, куда летит видимая пуля
        private float barrelTurnLeft;
        private const float MaxBarrelTurn = 10f, FreeBarrelAngle = 3f, BarrelReturn = .15f; // градусы, градусы, секунды
        private readonly List<Bullet> pendingBullets = new List<Bullet>(); // пули этого кадра: покажем из дула, когда встанут руки
        private bool pendingLeftShot;

        [Header("Патроны")]
        [Tooltip("Рюкзак, из которого берутся патроны и оружие. Пусто — ищется на этом же объекте")]
        [SerializeField] private Inventory inventory;
        [Tooltip("Запас, если у оружия не задан ammoItem или нет рюкзака")]
        [SerializeField] private int reserveAmmo = 60;

        [Header("Точка вылета пули (относительно центра героя)")]
        [SerializeField] private float muzzleForward = 0.7f;

        [Header("Прицел")]
        [Tooltip("Автоприцел не берёт цели дальше этого (чтобы не стрелять за край экрана)")]
        [SerializeField] private float autoAimMaxRange = 15f;

        [Header("Смена оружия")]
        [SerializeField] private float swapCooldown = 0.25f;
        [Tooltip("Удержание кнопки перезарядки дольше этого — смена типа патронов")]
        [SerializeField] private float ammoHoldTime = 0.45f;

        private readonly List<WeaponData> weapons = new List<WeaponData>();
        private readonly Dictionary<WeaponData, int> magazines = new Dictionary<WeaponData, int>();
        private readonly Dictionary<WeaponData, ItemData> loadedAmmo = new Dictionary<WeaponData, ItemData>();
        private readonly Dictionary<WeaponData, ItemData> selectedAmmo = new Dictionary<WeaponData, ItemData>();
        private readonly List<ItemData> ammoOptions = new List<ItemData>();

        private PlayerMovement movement;
        private Camera cam;
        private InputAction fireAction;
        private InputAction reloadAction;
        private InputAction swapAction;
        private InputAction ammoAction;
        private float reloadPressTime;
        private bool reloadHoldUsed;
        private InputAction[] selectActions;
        private ObjectPool<Bullet> bulletPool;

        private int currentIndex;
        private float nextFireTime;
        private float nextSwapTime;
        private bool isReloading;
        private bool dualLeftNext;
        private float reloadStartTime;
        private float reloadEndTime;
        private ShootingFeel feel;
        private bool touchControls;
        private float unsteady; // 0 — стоит и целится, 1 — бежит

        /// <summary>Текущее оружие в руках.</summary>
        public WeaponData Weapon => weapons.Count > 0 ? weapons[Mathf.Clamp(currentIndex, 0, weapons.Count - 1)] : weapon;

        public IReadOnlyList<WeaponData> Weapons => weapons;

        /// <summary>Бесплатный пистолет (даже если слот сейчас занят другим стволом).</summary>
        public WeaponData StarterWeapon => weapon;

        /// <summary>
        /// Сколько урона ещё можно настрелять всем, что с собой: магазины и подсумок, все стволы под рукой.
        /// Общий калибр считается один раз, по самому слабому стволу. Бесконечные патроны — бесконечность.
        /// </summary>
        public float DamageLeft()
        {
            var perRound = new Dictionary<ItemData, float>();
            float total = 0f;
            foreach (WeaponData gun in weapons)
            {
                if (gun.ammoItem == null || inventory == null)
                {
                    return float.PositiveInfinity;
                }
                float shot = StatsOf(gun).ShotDamage;
                total += shot * (magazines.TryGetValue(gun, out int loaded) ? loaded : 0);
                CountRound(perRound, gun.ammoItem, shot);
                foreach (ItemData alt in gun.altAmmoItems)
                {
                    CountRound(perRound, alt, shot);
                }
            }
            foreach (KeyValuePair<ItemData, float> ammo in perRound)
            {
                total += inventory.Count(ammo.Key) * ammo.Value;
            }
            return total;
        }

        private static void CountRound(Dictionary<ItemData, float> perRound, ItemData ammo, float shot)
        {
            if (ammo != null)
            {
                perRound[ammo] = perRound.TryGetValue(ammo, out float known) ? Mathf.Min(known, shot) : shot;
            }
        }

        public int CurrentWeaponIndex => currentIndex;

        /// <summary>Итоговые числа ствола в этом рейде: с обвесами и навыками героя.</summary>
        public WeaponStats StatsOf(WeaponData gun) => WeaponStats.Of(gun,
            skills != null ? skills.SpreadMultiplier : 1f, skills != null ? skills.ReloadTimeMultiplier : 1f);

        private int MagazineSize => StatsOf(Weapon).Magazine;

        /// <summary>Сколько выстрелов осталось у ствола: магазин и все его патроны в подсумке. −1 — патроны не кончаются.</summary>
        public int RoundsLeft(WeaponData gun)
        {
            if (gun == null || gun.ammoItem == null || inventory == null)
            {
                return -1;
            }
            int rounds = (magazines.TryGetValue(gun, out int loaded) ? loaded : 0) + inventory.Count(gun.ammoItem);
            if (gun.altAmmoItems != null)
            {
                foreach (ItemData alt in gun.altAmmoItems)
                {
                    rounds += inventory.Count(alt);
                }
            }
            return rounds;
        }

        public int AmmoInMagazine => Weapon != null && magazines.TryGetValue(Weapon, out int ammo) ? ammo : 0;

        public int ReserveAmmo => UsesInventoryAmmo ? inventory.Count(CurrentAmmoItem) : reserveAmmo;

        /// <summary>Какими патронами заряжаемся сейчас (выбранный тип).</summary>
        public ItemData CurrentAmmoItem
        {
            get
            {
                WeaponData w = Weapon;
                if (w == null)
                {
                    return null;
                }
                return selectedAmmo.TryGetValue(w, out ItemData ammo) && ammo != null ? ammo : w.ammoItem;
            }
        }

        /// <summary>Чем заряжен магазин прямо сейчас (выбран может быть уже другой тип).</summary>
        public ItemData LoadedAmmoItem =>
            Weapon != null && loadedAmmo.TryGetValue(Weapon, out ItemData ammo) && ammo != null ? ammo : CurrentAmmoItem;

        /// <summary>В магазине ещё не тот тип, который выбран.</summary>
        private bool WrongAmmoLoaded => AmmoInMagazine > 0 && LoadedAmmoItem != CurrentAmmoItem;

        /// <summary>Есть чем и зачем заряжаться (для подсказки на экранной кнопке).</summary>
        public bool CanReload => Weapon != null && (AmmoInMagazine < MagazineSize || WrongAmmoLoaded) &&
                                 (ReserveAmmo > 0 || OtherAmmo() != null);

        private bool UsesInventoryAmmo => inventory != null && Weapon != null && CurrentAmmoItem != null;
        public bool IsReloading => isReloading;
        public bool UsingMouseAim { get; private set; }

        /// <summary>Текущая цель автоприцела (null, если нет или включён прицел мышью).</summary>
        public Health CurrentTarget { get; private set; }

        /// <summary>На ком стоит прицел мыши (или рядом с кем, если включена доводка). null — ни на ком.</summary>
        public Health MouseTarget { get; private set; }

        /// <summary>Прицел мыши на враге, и выстрел до него долетит.</summary>
        public bool AimOnEnemy { get; private set; }

        /// <summary>Во сколько раз разброс сейчас шире или уже обычного: стоя — меньше 1, на бегу — больше.</summary>
        public float SpreadFactor => feel != null && Weapon != null ? feel.SpreadFactor(unsteady, Weapon.pelletsPerShot) : 1f;

        public ShootingFeel Feel => feel;

        /// <summary>0..1 во время перезарядки.</summary>
        public float ReloadProgress =>
            isReloading ? Mathf.InverseLerp(reloadStartTime, reloadEndTime, Time.time) : 0f;

        /// <summary>Заряд «Гвоздя», 0..1. Растёт, пока держат спуск; у остальных стволов всегда 0.</summary>
        /// <summary>«Гвоздь» заряжен полностью и ждёт, пока отпустят спуск.</summary>
        public bool RailReady => rail != null && Weapon != null && Weapon.HasRail && rail.Full && rail.Held;
        public float RailProgress => rail != null && Weapon != null && Weapon.HasRail ? rail.Charge : 0f;

        /// <summary>Изменились патроны, оружие или состояние перезарядки.</summary>
        public event Action AmmoChanged;

        /// <summary>Пуля героя попала во врага (урон уже нанесён: жив он или нет, видно по <see cref="Health.IsAlive"/>).</summary>
        public event Action<Health> EnemyHit;

        private ArcDischarge arc; // молния «Разряда»; с другими стволами пусто
        private RailCharge rail;

        /// <summary>Сменилось оружие в руках.</summary>
        public event Action<WeaponData> WeaponChanged;

        // Пули летят на общей высоте (Ballistics.BulletHeight): ящики и машины — укрытия
        private Vector3 MuzzleOrigin => new Vector3(transform.position.x, FeetHeight + Ballistics.BulletHeight, transform.position.z);

        private CharacterController feetController;

        /// <summary>
        /// Высота ног героя: пули летят на 0.9 м над ним (яма на Очистных — стреляешь внизу на уровне дна).
        /// На обычной земле — ровно 0, как раньше.
        /// </summary>
        private float FeetHeight
        {
            get
            {
                if (feetController == null)
                {
                    feetController = GetComponent<CharacterController>();
                }
                float feet = feetController != null
                    ? transform.position.y + feetController.center.y - feetController.height * 0.5f
                    : transform.position.y;
                return Mathf.Abs(feet) < 0.5f ? 0f : feet;
            }
        }

        private PlayerSkills skills;
        private PlayerMelee melee;
        private bool resumeReload;

        private void Awake()
        {
            melee = PlayerMelee.Install(gameObject);
            feel = Resources.Load<ShootingFeel>(ShootingFeel.ResourcePath);
            skills = GetComponent<PlayerSkills>();
            movement = GetComponent<PlayerMovement>();
            if (inventory == null)
            {
                inventory = GetComponent<Inventory>();
            }
            cam = Camera.main;

            fireAction = new InputAction("Fire", InputActionType.Button);
            fireAction.AddBinding("<Gamepad>/rightTrigger");
            fireAction.AddBinding("<Keyboard>/space");

            reloadAction = new InputAction("Reload", InputActionType.Button);
            reloadAction.AddBinding("<Keyboard>/r");
            reloadAction.AddBinding("<Gamepad>/buttonWest");

            ammoAction = new InputAction("CycleAmmo", InputActionType.Button);
            ammoAction.AddBinding("<Keyboard>/b");
            ammoAction.AddBinding("<Gamepad>/dpad/down");

            swapAction = new InputAction("SwapWeapon", InputActionType.Button);
            swapAction.AddBinding("<Keyboard>/c");
            swapAction.AddBinding("<Gamepad>/leftShoulder");

            selectActions = new InputAction[5];
            for (int i = 0; i < selectActions.Length; i++)
            {
                selectActions[i] = new InputAction("SelectWeapon" + (i + 1), InputActionType.Button);
                selectActions[i].AddBinding("<Keyboard>/" + (i + 1));
                KeyBindings.Track(selectActions[i]);
            }
            KeyBindings.Track(fireAction);
            KeyBindings.Track(reloadAction);
            KeyBindings.Track(ammoAction);
            KeyBindings.Track(swapAction);

            bulletPool = new ObjectPool<Bullet>(
                createFunc: () => Instantiate(bulletPrefab),
                actionOnGet: b => b.gameObject.SetActive(true),
                actionOnRelease: b => b.gameObject.SetActive(false),
                actionOnDestroy: b => { if (b != null) Destroy(b.gameObject); },
                collectionCheck: false,
                defaultCapacity: 32,
                maxSize: 256);
        }

        private void ShowWeapon(WeaponData gun) =>
            visual.SetWeapon(gun, gun != null ? GameSession.Instance.AttachmentsOf(gun.Family) : null);

        /// <summary>На стволе глушитель: вспышки не видно, звук тише.</summary>
        public bool IsSilenced => Weapon != null && GameSession.Instance.AttachmentIn(Weapon, AttachmentSlot.Muzzle) != null;

        private void Start()
        {
            // Модель героя вешается в Awake движения — к Start она уже есть; оружие в руке меняется вместе с текущим
            if (TryGetComponent(out visual))
            {
                WeaponChanged += ShowWeapon;
                weaponSession = GameSession.Instance;
                weaponSession.AttachmentsChanged += RefreshAttachments;
            }
            // На ПК прицел с самого начала у мыши; экранные кнопки — это геймпад, там автоприцел
            touchControls = FindAnyObjectByType<SurvivalLife.UI.TouchControlsVisibility>() != null;
            UsingMouseAim = Mouse.current != null && !Application.isMobilePlatform && !touchControls;
            // Рюкзак заполняется в своём Awake — к Start оружие из него уже видно
            RefreshWeapons();
            AmmoChanged?.Invoke();
            WeaponChanged?.Invoke(Weapon);
        }

        private void OnEnable()
        {
            fireAction.Enable();
            reloadAction.Enable();
            swapAction.Enable();
            ammoAction.Enable();
            foreach (InputAction a in selectActions)
            {
                a.Enable();
            }
            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
            }
            if (weapons.Count > 0)
            {
                OnInventoryChanged(); // пока был открыт рюкзак, стволы могли поменять
            }
        }

        private void OnDisable()
        {
            movement.CombatAim = false;
            movement.LookDirectionOverride = Vector3.zero;
            pendingFlash = null;
            pendingBullets.Clear();
            fireAction.Disable();
            reloadAction.Disable();
            swapAction.Disable();
            ammoAction.Disable();
            foreach (InputAction a in selectActions)
            {
                a.Disable();
            }
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
            }
        }

        private void OnDestroy()
        {
            if (visual != null)
            {
                WeaponChanged -= ShowWeapon;
            }
            if (weaponSession != null)
            {
                weaponSession.AttachmentsChanged -= RefreshAttachments;
            }
            fireAction.Dispose();
            reloadAction.Dispose();
            swapAction.Dispose();
            ammoAction.Dispose();
            foreach (InputAction a in selectActions)
            {
                a.Dispose();
            }
            bulletPool?.Dispose();
            foreach (EffectBurst burst in bursts.Values)
            {
                if (burst != null)
                {
                    Destroy(burst.gameObject);
                }
            }
        }

        private void OnInventoryChanged()
        {
            RefreshWeapons();
            AmmoChanged?.Invoke();
        }

        /// <summary>Пересобрать список оружия: бесплатный пистолет + стволы в слотах (не больше трёх).</summary>
        private void RefreshWeapons()
        {
            WeaponData current = weapons.Count > 0 ? Weapon : null;

            weapons.Clear();
            // Бесплатный пистолет — пока в трёх слотах есть место
            if (weapon != null && (inventory == null || inventory.HasStarterWeapon))
            {
                weapons.Add(weapon);
            }
            if (inventory != null)
            {
                foreach (ItemStack slot in inventory.Weapons)
                {
                    if (!slot.IsEmpty && slot.item.weapon != null && !weapons.Contains(slot.item.weapon))
                    {
                        weapons.Add(slot.item.weapon);
                    }
                }
            }

            // Новое оружие приходит с полным магазином обычных патронов
            foreach (WeaponData w in weapons)
            {
                if (!magazines.ContainsKey(w))
                {
                    magazines[w] = StartRounds(w);
                    loadedAmmo[w] = w.ammoItem;
                }

                // Особые патроны кончились — выбор возвращается на обычные
                if (inventory != null && selectedAmmo.TryGetValue(w, out ItemData sel) && sel != null &&
                    sel != w.ammoItem && inventory.Count(sel) <= 0 &&
                    (!loadedAmmo.TryGetValue(w, out ItemData loaded) || loaded != sel || magazines[w] <= 0))
                {
                    selectedAmmo[w] = w.ammoItem;
                }
            }

            int index = current != null ? weapons.IndexOf(current) : 0;
            if (index < 0)
            {
                // Оружие в руках ушло из слотов — берём стартовое
                CancelReload();
                index = 0;
                currentIndex = 0;
                WeaponChanged?.Invoke(Weapon);
            }
            currentIndex = Mathf.Clamp(index, 0, Mathf.Max(0, weapons.Count - 1));
        }

        // ---------- Руки заняты ----------

        private Action dropLoad;

        /// <summary>В руках тяжёлая ноша (<see cref="Raid.HeavyLoad"/>): ствол убран, стрелять нечем.</summary>
        public bool HandsFull => dropLoad != null;

        /// <summary>Взял ношу. <paramref name="drop"/> — что делать, когда рукам нужна свобода: огонь, удар, бросок, смена ствола.</summary>
        public void TakeLoad(Action drop)
        {
            CancelReload();
            dropLoad = drop;
            ShowHands(false);
        }

        /// <summary>Освободить руки: ноша падает, ствол снова в руках.</summary>
        public void FreeHands()
        {
            Action drop = dropLoad;
            dropLoad = null;
            if (drop != null)
            {
                ShowHands(true);
                drop();
            }
        }

        private void ShowHands(bool free)
        {
            if (melee != null)
            {
                melee.HandsFull = !free;
            }
            if (visual != null)
            {
                visual.SetHeldVisible(free);
            }
        }

        /// <summary>Игрок взялся за оружие, пока несёт ношу.</summary>
        private bool WantsWeapon()
        {
            MouseFireHeld(out bool mouse);
            bool wants = mouse || fireAction.WasPressedThisFrame() || swapAction.WasPressedThisFrame() || melee != null && melee.enabled && melee.Wanted;
            foreach (InputAction select in selectActions)
            {
                wants |= select.WasPressedThisFrame();
            }
            return wants;
        }

        private void Update()
        {
            if (HandsFull)
            {
                if (!WantsWeapon())
                {
                    UpdateAimMode();
                    CurrentTarget = MouseTarget = null;
                    AimOnEnemy = false;
                    movement.CombatAim = false;
                    movement.LookDirectionOverride = Vector3.zero;
                    return;
                }
                FreeHands();
            }
            if (Weapon == null || bulletPrefab == null)
            {
                movement.CombatAim = false;
                movement.LookDirectionOverride = Vector3.zero;
                return;
            }

            HandleWeaponSwitch();
            UpdateAimMode();

            WeaponData current = Weapon;
            bool mouseFire = MouseFireHeld(out bool mouseFireDown);
            bool fireHeld = fireAction.IsPressed() || mouseFire;
            bool fireDown = fireAction.WasPressedThisFrame() || mouseFireDown;
            bool railShot = false;
            if (current.HasRail && !fireHeld && rail != null && rail.Held)
            {
                // Мышь заехала на кнопку экрана, но её не отпускали — заряд держим
                fireHeld = MouseDown && UsingMouseAim;
                railShot = !fireHeld && rail.Full && Time.timeScale > 0f && !(UsingMouseAim && IsPointerOverUI());
            }
            bool wantsToFire = railShot || (current.automatic ? fireHeld : fireDown);
            fireHeld |= railShot; // в кадр выстрела прицел ещё наводится

            UpdateSteadiness();
            Vector3 aimDirection = Vector3.zero;
            MouseTarget = null;
            AimOnEnemy = false;
            if (UsingMouseAim)
            {
                CurrentTarget = null;
                TryGetMouseAim(current, out aimDirection);
            }
            else
            {
                // Автоприцел можно выключить в настройках — тогда стреляет туда, куда смотрит герой
                CurrentTarget = GameSettings.AutoAim ? FindAutoAimTarget(Mathf.Min(StatsOf(current).Range, autoAimMaxRange)) : null;
                if (CurrentTarget != null && (fireHeld || !movement.IsMoving || Time.time < holdAimUntil))
                {
                    aimDirection = AimAt(CurrentTarget, current);
                }
            }
            movement.CombatAim = (fireHeld && aimDirection.sqrMagnitude > .001f) || Time.time < holdAimUntil;
            movement.LookDirectionOverride = movement.CombatAim && aimDirection.sqrMagnitude < .001f
                ? shotDirection : aimDirection;
            if (HandleMelee(UsingMouseAim ? aimDirection : Vector3.zero))
            {
                return;
            }

            HandleReloadAndAmmoInput();

            LoadByOne();
            if (isReloading && Time.time >= reloadEndTime)
            {
                FinishReload();
            }
            if (isReloading && load.Count > 0 && fireDown && AmmoInMagazine > 0 && !WrongAmmoLoaded)
            {
                CancelReload(); // вставил сколько успел — можно стрелять
            }

            if (wantsToFire)
            {
                TryFire(aimDirection, railShot);
            }
        }

        /// <summary>Удар битой. true — идёт взмах: герой повёрнут к цели, стрелять и заряжать нечем.</summary>
        private bool HandleMelee(Vector3 aim)
        {
            if (melee == null || !melee.enabled)
            {
                return false;
            }
            if (melee.Wanted)
            {
                Swing(aim);
            }
            if (melee.IsSwinging)
            {
                movement.CombatAim = true;
                movement.LookDirectionOverride = shotDirection = melee.Direction;
                return true;
            }
            if (resumeReload)
            {
                resumeReload = false;
                StartReload(); // удар прервал перезарядку — начинаем заново сами
            }
            return false;
        }

        private void Swing(Vector3 aim)
        {
            if (melee != null && melee.Swing(aim))
            {
                resumeReload |= isReloading; // пила зовёт сюда каждый кадр
                CancelReload();
            }
        }

        private void LateUpdate()
        {
            if (visual != null) visual.ApplyCombatStride();
            var held = visual != null ? visual.Sidearm : null;
            var flash = pendingFlash;
            pendingFlash = null;
            var launch = pendingShell;
            pendingShell = null;
            if (held == null || !held.Muzzle || visual.IsDead || HandsFull)
            {
                launch?.Invoke(null);
                pendingBullets.Clear();
                return;
            }
            bool raise = movement.CombatAim || !movement.IsMoving;
            var direction = flash ? shotDirection : movement.LookDirectionOverride;
            if (!raise || direction.sqrMagnitude < .001f) direction = transform.forward;
            held.Present(direction, raise, flash != null, ReloadProgress, pendingLeftShot, Load);
            if (flash != null) AimBarrel(held);
            else if (barrelTurnLeft > 0f)
            {
                barrelTurnLeft -= Time.deltaTime;
                held.Turn(Quaternion.Slerp(Quaternion.identity, barrelTurn, Mathf.SmoothStep(0f, 1f, barrelTurnLeft / BarrelReturn)));
            }
            if (rail != null) rail.Muzzle = held.Muzzle.position;
            launch?.Invoke(held.Muzzle.position);
            if (flashing && !flash && Time.time < flashingUntil) flashing.Follow(held.ShotMuzzle(flashingLeft).position);
            if (!flash && Time.time < leavingUntil)
            {
                foreach (Bullet bullet in leaving) bullet.HoldTrail(held.ShotMuzzle(flashingLeft).position);
            }
            if (flash)
            {
                Transform muzzle = held.ShotMuzzle(pendingLeftShot);
                leaving.Clear();
                leavingUntil = Time.time + .06f;
                foreach (Bullet bullet in pendingBullets)
                {
                    bullet.ShowFrom(muzzle.position);
                    leaving.Add(bullet);
                }
                pendingBullets.Clear();
                PlayFlash(flash, muzzle.position, shotDirection);
                flashingLeft = pendingLeftShot;
                if (flash.HasArc) arc.ShowMuzzle(muzzle, muzzle.position, shotDirection);
                if (flash.HasRail) rail.ShowBeam(muzzle.position, muzzle);
                PlayShell(flash, muzzle.parent.position + Vector3.up * .09f, shotDirection, pendingLeftShot, muzzle.parent);
            }
        }

        // Дуло выше и сбоку от настоящей линии огня: по близкой цели след шёл под углом к стволу. Прицел и попадания не меняются
        private void AimBarrel(SidearmPose held)
        {
            barrelTurnLeft = 0f;
            Transform muzzle = held.ShotMuzzle(pendingLeftShot);
            if (pendingBullets.Count == 0 || !pendingBullets[0].TryAim(muzzle.position, out Vector3 target)) return;
            if (pendingBullets.Count > 1)
            {
                // Дробь: по середине веера, а не по первой дробине
                Vector3 off = target - transform.position;
                target -= Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(off, shotDirection), Vector3.up);
            }
            Vector3 path = target - muzzle.position;
            float angle = Vector3.Angle(muzzle.forward, path);
            if (angle <= FreeBarrelAngle || path.sqrMagnitude < .01f) return;
            barrelTurn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(muzzle.forward, path),
                Mathf.Min(MaxBarrelTurn, angle - FreeBarrelAngle) / angle);
            barrelTurnLeft = BarrelReturn;
            held.Turn(barrelTurn);
        }

        private void PlayFlash(WeaponData current, Vector3 origin, Vector3 direction)
        {
            if (IsSilenced)
            {
                return;
            }
            if (current.muzzleEffect != null)
            {
                flashing = Burst(current.muzzleEffect);
                flashingUntil = Time.time + .08f;
                flashing?.Fire(origin, Quaternion.LookRotation(direction));
            }
            else if (muzzleFlash != null)
                muzzleFlash.Flash(origin, direction);
        }

        // ---------- Переход на другую локацию ----------

        /// <summary>Чем заряжены стволы и какой в руках: на другой локации магазины те же, а не полные.</summary>
        public class GunState
        {
            internal WeaponData Held;
            internal Dictionary<WeaponData, int> Magazines;
            internal Dictionary<WeaponData, ItemData> Loaded;
            internal Dictionary<WeaponData, ItemData> Selected;
        }

        public GunState CaptureGuns()
        {
            return new GunState
            {
                Held = Weapon,
                Magazines = new Dictionary<WeaponData, int>(magazines),
                Loaded = new Dictionary<WeaponData, ItemData>(loadedAmmo),
                Selected = new Dictionary<WeaponData, ItemData>(selectedAmmo),
            };
        }

        /// <summary>Вернуть магазины и ствол в руках. Рюкзак к этому времени уже на месте.</summary>
        public void RestoreGuns(GunState saved)
        {
            foreach (KeyValuePair<WeaponData, int> gun in saved.Magazines)
            {
                SetRounds(gun.Key, gun.Value);
            }
            foreach (KeyValuePair<WeaponData, ItemData> gun in saved.Loaded)
            {
                loadedAmmo[gun.Key] = gun.Value;
            }
            foreach (KeyValuePair<WeaponData, ItemData> gun in saved.Selected)
            {
                selectedAmmo[gun.Key] = gun.Value;
            }
            RefreshWeapons();
            currentIndex = Mathf.Max(0, weapons.IndexOf(saved.Held));
        }

        // ---------- Тип патронов ----------

        private void HandleReloadAndAmmoInput()
        {
            if (ammoAction.WasPressedThisFrame())
            {
                CycleAmmo();
            }

            // Короткое нажатие перезарядки — перезарядка, долгое — смена типа патронов (удобно на телефоне)
            if (reloadAction.WasPressedThisFrame())
            {
                reloadPressTime = Time.time;
                reloadHoldUsed = false;
            }
            if (reloadAction.IsPressed() && !reloadHoldUsed && Time.time - reloadPressTime >= ammoHoldTime)
            {
                reloadHoldUsed = true;
                CycleAmmo();
            }
            if (reloadAction.WasReleasedThisFrame() && !reloadHoldUsed)
            {
                StartReload();
            }
        }

        /// <summary>
        /// Типы патронов для оружия в руках: выбранный и те, что есть с собой. Порядок — как у оружия: обычные, потом особые.
        /// </summary>
        public IReadOnlyList<ItemData> AmmoOptions()
        {
            ammoOptions.Clear();
            WeaponData w = Weapon;
            if (w == null || w.ammoItem == null || inventory == null)
            {
                return ammoOptions;
            }
            AddAmmoOption(w.ammoItem);
            if (w.altAmmoItems != null)
            {
                foreach (ItemData alt in w.altAmmoItems)
                {
                    AddAmmoOption(alt);
                }
            }
            return ammoOptions;
        }

        private void AddAmmoOption(ItemData ammo)
        {
            if (ammo != null && !ammoOptions.Contains(ammo) && (ammo == CurrentAmmoItem || inventory.Count(ammo) > 0))
            {
                ammoOptions.Add(ammo);
            }
        }

        /// <summary>К стволу в руках бывают патроны разных видов (даже если сейчас с собой только один).</summary>
        public bool HasAmmoKinds => Weapon != null && Weapon.ammoItem != null && Weapon.altAmmoItems != null && Weapon.altAmmoItems.Count > 0;

        /// <summary>На какой тип переключит <see cref="CycleAmmo"/>; null — другого с собой нет.</summary>
        public ItemData NextAmmo()
        {
            IReadOnlyList<ItemData> options = AmmoOptions();
            return options.Count < 2 ? null : options[(ammoOptions.IndexOf(CurrentAmmoItem) + 1) % options.Count];
        }

        /// <summary>Другой тип, которым можно зарядиться, когда выбранный кончился; null — нечем.</summary>
        private ItemData OtherAmmo()
        {
            foreach (ItemData ammo in AmmoOptions())
            {
                if (ammo != CurrentAmmoItem)
                {
                    return ammo;
                }
            }
            return null;
        }

        /// <summary>Следующий тип патронов для оружия в руках (из тех, что есть в рюкзаке).</summary>
        public void CycleAmmo() => SelectAmmo(NextAmmo());

        /// <summary>Заряжаться этим типом патронов: сразу перезарядка, прежние патроны вернутся в карман.</summary>
        public void SelectAmmo(ItemData ammo)
        {
            AmmoOptions();
            if (ammo == null || ammo == CurrentAmmoItem || !ammoOptions.Contains(ammo))
            {
                return;
            }
            CancelReload();
            selectedAmmo[Weapon] = ammo;
            AmmoChanged?.Invoke();
            StartReload();
        }

        // ---------- Смена оружия ----------

        private void HandleWeaponSwitch()
        {
            if (weapons.Count < 2 || Time.time < nextSwapTime)
            {
                return;
            }

            if (swapAction.WasPressedThisFrame())
            {
                SelectWeapon(currentIndex + 1);
                return;
            }

            for (int i = 0; i < selectActions.Length; i++)
            {
                if (selectActions[i].WasPressedThisFrame() && i < weapons.Count)
                {
                    SelectWeapon(i);
                    return;
                }
            }
        }

        /// <summary>Взять оружие по номеру (по кругу).</summary>
        public void SelectWeapon(int index)
        {
            if (weapons.Count == 0)
            {
                return;
            }

            int wrapped = ((index % weapons.Count) + weapons.Count) % weapons.Count;
            if (wrapped == currentIndex)
            {
                return;
            }

            CancelReload();
            currentIndex = wrapped;
            nextSwapTime = Time.time + swapCooldown;
            nextFireTime = Mathf.Max(nextFireTime, Time.time + swapCooldown);
            WeaponChanged?.Invoke(Weapon);
            AmmoChanged?.Invoke();
        }

        // ---------- Стрельба и перезарядка ----------

        /// <summary>Сколько в магазине, когда ствол взяли в руки: обычный — полный, на энергоячейках — сколько осталось с прошлого раза.</summary>
        private int StartRounds(WeaponData gun)
        {
            int full = StatsOf(gun).Magazine;
            return gun.UsesCells && Save.GameSession.Instance != null ? Mathf.Min(full, Save.GameSession.Instance.RoundsIn(gun, full)) : full;
        }

        private void SetRounds(WeaponData gun, int rounds)
        {
            magazines[gun] = rounds;
            if (gun.UsesCells && Save.GameSession.Instance != null)
            {
                Save.GameSession.Instance.KeepRounds(gun, rounds);
            }
        }

        private void TryFire(Vector3 aimDirection, bool railShot)
        {
            WeaponData current = Weapon;
            if (isReloading || Time.time < nextFireTime)
            {
                return;
            }

            if (AmmoInMagazine <= 0)
            {
                StartReload();
                if (!isReloading)
                {
                    if (current.UsesCells)
                    {
                        bool nora = Camp.NoraAtHome.IsHere;
                        UI.RaidNotice.ShowOnce(nora ? "cells_nora" : "cells", Loc.Get(nora ? "ui.raid.cells_nora" : "ui.raid.cells"), 7f);
                    }
                    Swing(UsingMouseAim ? aimDirection : Vector3.zero); // стрелять больше нечем
                }
                return;
            }

            Vector3 direction = aimDirection.sqrMagnitude > 0.001f ? aimDirection.normalized : Flat(transform.forward);
            Vector3 spawn = MuzzleOrigin + direction * muzzleForward;
            if (current.HasRail)
            {
                if (rail == null && !TryGetComponent(out rail))
                {
                    rail = gameObject.AddComponent<RailCharge>();
                }
                if (!railShot)
                {
                    rail.Hold(current, MuzzleOrigin, direction, StatsOf(current).Range);
                    return; // выстрел — когда отпустят
                }
                rail.Release();
            }
            pendingLeftShot = current.dualWield && dualLeftNext;

            if (current.dualWield)
            {
                // Два ствола: по очереди из левой и правой руки
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
                spawn += right * (pendingLeftShot ? -current.dualOffset : current.dualOffset);
                dualLeftNext = !dualLeftNext;
            }

            WeaponStats stats = StatsOf(current);
            nextFireTime = Time.time + 1f / stats.FireRate - (current.HasRail ? current.rail.chargeTime : 0f);

            int pellets = current.projectile != null ? 0 : stats.Pellets;
            if (current.projectile != null)
            {
                float aimed = aimDirection.magnitude;
                pendingShell = muzzle => LaunchShell(current, stats, spawn, direction, aimed, muzzle);
            }
            if (current.HasArc)
            {
                if (arc == null && !TryGetComponent(out arc))
                {
                    arc = gameObject.AddComponent<ArcDischarge>();
                }
                arc.BeginShot(current, stats.ShotDamage);
            }
            float halfSpread = stats.Spread * SpreadFactor * 0.5f;
            float crit = skills != null ? skills.CritChance : 0f;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 shotDirection = Quaternion.Euler(0f, Random.Range(-halfSpread, halfSpread), 0f) * direction;
                Bullet bullet = bulletPool.Get();
                bullet.Launch(spawn, shotDirection, current, stats, loadedAmmo.TryGetValue(current, out ItemData ammoInGun) ? ammoInGun : null,
                    bulletPool.Release, crit, MuzzleOrigin, EnemyHit);
                pendingBullets.Add(bullet);
                if (current.HasRail)
                {
                    rail.Shot(spawn, bullet.End);
                }
            }

            if (visual != null)
            {
                visual.Shoot();
            }
            // Попадания считаются на высоте укрытий. Вспышку и видимую пулю рисуем в LateUpdate, из дула, когда руки уже встали
            shotDirection = direction;
            holdAimUntil = Time.time + AimHold;
            movement.CombatAim = true;
            movement.LookDirectionOverride = direction;
            if (visual != null && visual.Sidearm != null) pendingFlash = current;
            else
            {
                pendingBullets.Clear();
                PlayFlash(current, spawn, direction);
                if (current.HasArc) arc.ShowMuzzle(null, spawn, direction);
                if (current.HasRail) rail.ShowBeam(spawn);
                PlayShell(current, spawn - direction * .25f, direction, pendingLeftShot);
            }

            // Отдача камеры — сильнее у мощных выстрелов (дробовик, винтовка)
            IsometricCameraFollow.ShakeMain(Mathf.Clamp(stats.ShotDamage / 600f, 0.015f, 0.2f), 0.08f);

            SetRounds(current, AmmoInMagazine - 1);
            AmmoChanged?.Invoke();
            NoiseEvents.Emit(transform.position, stats.Noise);

            if (AmmoInMagazine <= 0)
            {
                StartReload();
            }
        }

        /// <summary>Гранатомёт: снаряд летит в точку прицела и рвётся там, где ударился. Вплотную — ранит и героя.</summary>
        private void LaunchShell(WeaponData gun, WeaponStats stats, Vector3 muzzle, Vector3 direction, float aimDistance, Vector3? shownMuzzle)
        {
            float half = stats.Spread * SpreadFactor * 0.5f;
            direction = Quaternion.Euler(0f, Random.Range(-half, half), 0f) * direction;
            float distance = aimDistance > 0.1f ? Mathf.Clamp(aimDistance, 1f, stats.Range) : Mathf.Min(stats.Range, 9f);
            Vector3 target = transform.position + direction * distance;
            target.y = 0.15f;
            // Враг вплотную: ствол уже внутри него — снаряд летит от плеча
            Vector3 start = Vector3.Lerp(MuzzleOrigin, muzzle, Mathf.Clamp01(distance - 1f));
            // Обычно — прямо из дула, если между плечом и дулом нет стены или врага
            if (shownMuzzle.HasValue && distance > 2f && !Physics.Linecast(MuzzleOrigin, shownMuzzle.Value,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                start = shownMuzzle.Value;
            }
            ThrownProjectile shell = Instantiate(gun.projectile, start, Quaternion.LookRotation(direction));
            if (shell is Grenade grenade)
            {
                grenade.Arm(stats.Damage, gun.blastRadius);
            }
            shell.Launch(start, target, distance / Mathf.Max(1f, gun.bulletSpeed));
        }

        /// <summary>Гильза: объёмная, падает на пол. Какая у какого ствола — Resources/ShellCasings; нет в списке — гильз нет.</summary>
        private void PlayShell(WeaponData current, Vector3 port, Vector3 direction, bool leftShot, Transform gun = null)
        {
            Vector3 outward = Vector3.Cross(Vector3.up, direction).normalized * (leftShot ? -1 : 1);
            ShellCasings casings = ShellCasings.Get();
            if (casings == null)
            {
                if (current.shellEffect) Burst(current.shellEffect)?.Fire(port, Quaternion.LookRotation(outward + Vector3.up * .7f - direction * .2f));
                return;
            }
            if (!casings.Of(current.Family, out ShellCasings.Gun casing)) return;
            if (gun != null) port = gun.TransformPoint(casing.port);
            casings.Throw(casing, port, outward, direction, gun);
        }

        public void StartReload()
        {
            if (HandsFull)
            {
                return;
            }
            WeaponData current = Weapon;

            // Выбранные патроны кончились — дальше заряжаемся теми, что остались
            if (!isReloading && current != null && UsesInventoryAmmo && AmmoInMagazine < MagazineSize &&
                inventory.Count(CurrentAmmoItem) <= 0)
            {
                ItemData other = OtherAmmo();
                if (other != null)
                {
                    selectedAmmo[current] = other;
                    AmmoChanged?.Invoke();
                }
            }

            if (isReloading || current == null || ReserveAmmo <= 0 ||
                !WrongAmmoLoaded && AmmoInMagazine >= MagazineSize)
            {
                return;
            }

            isReloading = true;
            if (visual != null)
            {
                visual.Reload(StatsOf(current).ReloadTime);
            }
            reloadStartTime = Time.time;
            reloadEndTime = Time.time + StatsOf(current).ReloadTime;
            load = default;
            if (current.loadsByOne)
            {
                int missing = MagazineSize - (WrongAmmoLoaded ? 0 : AmmoInMagazine);
                load = new SingleLoad(StatsOf(current).ReloadTime, MagazineSize, Mathf.Min(missing, ReserveAmmo),
                    current.boltAction || current.projectile, MagazineSize - missing); // затвор и барабан сначала открывают
                loadedRounds = 0;
                reloadEndTime = Time.time + load.Total;
            }
            AmmoChanged?.Invoke();
        }

        // Зарядка по одному: сначала рука в подсумок, потом патрон за патроном
        private SingleLoad load;
        private int loadedRounds;

        /// <summary>Ход зарядки по одному патрону; Count = 0 — магазин меняется целиком.</summary>
        public readonly struct SingleLoad
        {
            public readonly float Lead, Step, Tail;
            public readonly int Count, Had; // сколько вложить и сколько уже было в магазине
            public float Total => Lead + Step * Count + Tail;

            /// <summary>Полный магазин заряжается за то же время, что и раньше, неполный — быстрее.</summary>
            public SingleLoad(float full, int magazine, int count, bool opens, int had)
            {
                Lead = full * (opens ? .36f : .28f);
                Tail = full * (opens ? .2f : .1f);
                Step = (full - Lead - Tail) / Mathf.Max(1, magazine);
                Count = count;
                Had = had;
            }
        }

        public SingleLoad Load => isReloading ? load : default;

        private void LoadByOne()
        {
            if (!isReloading || load.Count == 0) return;
            int due = Mathf.Min(load.Count, Mathf.FloorToInt((Time.time - reloadStartTime - load.Lead) / load.Step + .45f));
            while (loadedRounds < due)
            {
                loadedRounds++;
                LoadRounds(1);
                AmmoChanged?.Invoke();
            }
        }

        private void FinishReload()
        {
            isReloading = false;
            if (load.Count == 0) LoadRounds(int.MaxValue);
            AmmoChanged?.Invoke();
        }

        /// <summary>Переложить патроны из кармана в магазин, не больше <paramref name="most"/>.</summary>
        private void LoadRounds(int most)
        {
            WeaponData current = Weapon;
            if (UsesInventoryAmmo)
            {
                ItemData ammo = CurrentAmmoItem;
                ItemData old = LoadedAmmoItem;
                int oldRounds = WrongAmmoLoaded ? AmmoInMagazine : 0;
                int kept = AmmoInMagazine - oldRounds;
                int taken = Mathf.Min(most, Mathf.Min(MagazineSize - kept, inventory.Count(ammo)));
                if (taken > 0)
                {
                    // Сначала магазин, потом карман: он сообщит об изменении, и числа уже должны быть верными
                    loadedAmmo[current] = ammo;
                    SetRounds(current, kept + taken);
                    inventory.Remove(ammo, taken);
                    inventory.PutBack(old, oldRounds);
                }
            }
            else
            {
                int taken = Mathf.Min(most, Mathf.Min(MagazineSize - AmmoInMagazine, reserveAmmo));
                reserveAmmo -= taken;
                SetRounds(current, AmmoInMagazine + taken);
            }
        }

        private void CancelReload()
        {
            if (isReloading)
            {
                isReloading = false;
                AmmoChanged?.Invoke();
            }
        }

        /// <summary>Добавить патроны текущего оружия в запас (лут).</summary>
        public void AddReserveAmmo(int amount)
        {
            if (UsesInventoryAmmo)
            {
                inventory.Add(Weapon.ammoItem, amount);
                return;
            }
            reserveAmmo += Mathf.Max(0, amount);
            AmmoChanged?.Invoke();
        }

        // ---------- Прицел ----------

        private void UpdateAimMode()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform)
            {
                UsingMouseAim = false;
                return;
            }
            // Что трогали последним. По времени не переключаемся: прицел стоит на месте, а герой вдруг стрелял бы в другую сторону
            if ((!touchControls || !IsPointerOverUI()) && (mouse.delta.ReadValue().sqrMagnitude > 0.01f || mouse.leftButton.isPressed))
            {
                UsingMouseAim = true;
            }
            else if (UsingMouseAim && GamepadTouched())
            {
                UsingMouseAim = false;
            }
        }

        private static bool GamepadTouched()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                return false;
            }
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.rightStick.ReadValue().sqrMagnitude > 0.04f)
            {
                return true;
            }
            foreach (InputControl control in pad.allControls)
            {
                if (control is ButtonControl button && !button.synthetic && button.isPressed)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Побежал — руки сразу гуляют, остановился — успокаиваются за settleTime.</summary>
        private void UpdateSteadiness()
        {
            float settle = feel != null ? feel.settleTime : 0f;
            unsteady = movement.IsMoving ? 1f : settle > 0f ? Mathf.MoveTowards(unsteady, 0f, Time.deltaTime / settle) : 0f;
        }

        private static bool MouseDown => Mouse.current != null && !Application.isMobilePlatform && Mouse.current.leftButton.isPressed;

        private bool MouseFireHeld(out bool pressedThisFrame)
        {
            pressedThisFrame = false;
            Mouse mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform || IsPointerOverUI())
            {
                return false;
            }
            pressedThisFrame = mouse.leftButton.wasPressedThisFrame;
            return mouse.leftButton.isPressed;
        }

        /// <summary>Мышь над кнопкой или окном: клик уйдёт интерфейсу, а не в выстрел.</summary>
        public static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        /// <summary>Куда стрелять, чтобы попасть в этого врага (с упреждением, если оно включено).</summary>
        private Vector3 AimAt(Health target, WeaponData gun)
        {
            Vector3 point = AimPicker.Center(target);
            if (feel != null && feel.leadTargets)
            {
                point += AimPicker.Lead(target, MuzzleOrigin, gun.bulletSpeed, feel.maxLead);
            }
            return Flat(point - transform.position);
        }

        private bool TryGetMouseAim(WeaponData gun, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam == null || Mouse.current == null)
            {
                return false;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            float range = StatsOf(gun).Range;
            MouseTarget = AimPicker.Find(cam, pointer, MuzzleOrigin, range, feel != null && feel.aimAssist ? feel.assistRadius : 0f);
            if (MouseTarget != null)
            {
                AimOnEnemy = MouseTarget.Team == Team.Enemy && AimPicker.WillHit(MuzzleOrigin, MouseTarget, range);
                direction = AimAt(MouseTarget, gun);
                return direction.sqrMagnitude > 0.01f;
            }

            Ray ray = cam.ScreenPointToRay(pointer);
            // Пуля летит на высоте пояса и проходит на экране через прицел; граната из гранатомёта падает на землю
            var aimPlane = new Plane(Vector3.up, gun.projectile != null ? new Vector3(0f, FeetHeight, 0f) : MuzzleOrigin);
            if (!aimPlane.Raycast(ray, out float enter))
            {
                return false;
            }

            direction = Flat(ray.GetPoint(enter) - transform.position);
            return direction.sqrMagnitude > 0.01f;
        }

        // Эффекты выстрела: по одному экземпляру на префаб (вспышки, гильзы), переиспользуются
        private readonly Dictionary<GameObject, EffectBurst> bursts = new Dictionary<GameObject, EffectBurst>();

        private EffectBurst Burst(GameObject prefab)
        {
            if (bursts.TryGetValue(prefab, out EffectBurst burst) && burst != null)
            {
                return burst;
            }
            GameObject instance = Instantiate(prefab);
            instance.name = prefab.name + " (" + name + ")";
            burst = instance.GetComponent<EffectBurst>();
            bursts[prefab] = burst;
            return burst;
        }

        private Health FindAutoAimTarget(float maxRange)
        {
            // Выбираем по «расстояние / приоритет»: приоритетные цели (Плевун) берутся раньше
            Health best = null;
            float bestScore = float.MaxValue;
            Vector3 origin = MuzzleOrigin;
            float seenRange = maxRange * SurvivalLife.Core.RaidConditions.AutoAim; // туман

            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health candidate = all[i];
                if (candidate == null || !candidate.IsAlive || candidate.Team != Team.Enemy)
                {
                    continue;
                }

                Vector3 point = AimPicker.Center(candidate);
                point.y = origin.y;
                Vector3 toTarget = point - origin;
                float distance = toTarget.magnitude;
                if (distance > maxRange || distance < 0.01f ||
                    (distance > seenRange && !candidate.TryGetComponent(out SurvivalLife.Enemies.BossBase _))) // босса видно и в тумане
                {
                    continue;
                }

                float score = distance / candidate.AimPriority;
                if (score >= bestScore)
                {
                    continue;
                }
                if (candidate.DecoyOf != null && SeesRealOne(candidate.DecoyOf, origin))
                {
                    continue; // кукла, а настоящий на виду
                }

                if (Physics.Raycast(origin, toTarget / distance, out RaycastHit hit, distance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Health>() != candidate)
                {
                    continue; // цель за стеной
                }
                if (SurvivalLife.Raid.QuarantineCurtain.Blocks(origin, point))
                {
                    continue; // за карантинной плёнкой не видно
                }

                best = candidate;
                bestScore = score;
            }

            return best;
        }

        private const float DecoySightRange = 30f; // вся арена: настоящий бывает дальше автоприцела, тогда к нему надо подойти

        /// <summary>Настоящий жив и не закрыт стеной или своей же куклой. Другие враги на пути не мешают.</summary>
        private static bool SeesRealOne(Health real, Vector3 origin)
        {
            if (!real.IsAlive || !real.isActiveAndEnabled)
            {
                return false;
            }
            Vector3 point = AimPicker.Center(real);
            point.y = origin.y;
            Vector3 way = point - origin;
            float distance = way.magnitude;
            if (distance > DecoySightRange || distance < 0.01f ||
                !Physics.Raycast(origin, way / distance, out RaycastHit hit, distance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                return distance <= DecoySightRange;
            }
            Health first = hit.collider.GetComponentInParent<Health>();
            return first != null && first.DecoyOf != real;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
