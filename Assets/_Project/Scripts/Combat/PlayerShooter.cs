using System;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using Random = UnityEngine.Random;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Стрельба героя.
    /// ПК: герой смотрит на курсор, огонь — ЛКМ (или пробел).
    /// Телефон / геймпад: кнопка «Огонь» (правый курок), автоприцел в ближайшего видимого врага.
    /// Если мышью не пользовались <see cref="mouseAimTimeout"/> секунд — включается автоприцел.
    /// Перезарядка: R / кнопка West геймпада / экранная кнопка, или автоматически при пустом магазине.
    /// Патроны для перезарядки берутся из рюкзака (Inventory), если у оружия задан ammoItem.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerShooter : MonoBehaviour
    {
        [SerializeField] private WeaponData weapon;
        [SerializeField] private Bullet bulletPrefab;

        [Header("Патроны")]
        [Tooltip("Рюкзак, из которого берутся патроны. Пусто — ищется на этом же объекте")]
        [SerializeField] private Inventory inventory;
        [Tooltip("Запас, если у оружия не задан ammoItem или нет рюкзака")]
        [SerializeField] private int reserveAmmo = 60;

        [Header("Точка вылета пули (относительно центра героя)")]
        [SerializeField] private float muzzleHeight = 0.5f;
        [SerializeField] private float muzzleForward = 0.7f;

        [Header("Прицел")]
        [Tooltip("Через сколько секунд без мыши переключаться на автоприцел")]
        [SerializeField] private float mouseAimTimeout = 3f;

        private PlayerMovement movement;
        private Camera cam;
        private InputAction fireAction;
        private InputAction reloadAction;
        private ObjectPool<Bullet> bulletPool;

        private int ammoInMagazine;
        private float nextFireTime;
        private bool isReloading;
        private float reloadStartTime;
        private float reloadEndTime;
        private float lastMouseActivityTime = float.NegativeInfinity;

        public WeaponData Weapon => weapon;
        public int AmmoInMagazine => ammoInMagazine;
        public int ReserveAmmo => UsesInventoryAmmo ? inventory.Count(weapon.ammoItem) : reserveAmmo;

        private bool UsesInventoryAmmo => inventory != null && weapon != null && weapon.ammoItem != null;
        public bool IsReloading => isReloading;
        public bool UsingMouseAim { get; private set; }

        /// <summary>Текущая цель автоприцела (null, если нет или включён прицел мышью).</summary>
        public Health CurrentTarget { get; private set; }

        /// <summary>0..1 во время перезарядки.</summary>
        public float ReloadProgress =>
            isReloading ? Mathf.InverseLerp(reloadStartTime, reloadEndTime, Time.time) : 0f;

        /// <summary>Изменились патроны или состояние перезарядки.</summary>
        public event Action AmmoChanged;

        private Vector3 MuzzleOrigin => transform.position + Vector3.up * muzzleHeight;

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            if (inventory == null)
            {
                inventory = GetComponent<Inventory>();
            }
            cam = Camera.main;
            ammoInMagazine = weapon != null ? weapon.magazineSize : 0;

            fireAction = new InputAction("Fire", InputActionType.Button);
            fireAction.AddBinding("<Gamepad>/rightTrigger");
            fireAction.AddBinding("<Keyboard>/space");

            reloadAction = new InputAction("Reload", InputActionType.Button);
            reloadAction.AddBinding("<Keyboard>/r");
            reloadAction.AddBinding("<Gamepad>/buttonWest");

            bulletPool = new ObjectPool<Bullet>(
                createFunc: () => Instantiate(bulletPrefab),
                actionOnGet: b => b.gameObject.SetActive(true),
                actionOnRelease: b => b.gameObject.SetActive(false),
                actionOnDestroy: b => { if (b != null) Destroy(b.gameObject); },
                collectionCheck: false,
                defaultCapacity: 32,
                maxSize: 256);
        }

        private void OnEnable()
        {
            fireAction.Enable();
            reloadAction.Enable();
            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
            }
        }

        private void OnDisable()
        {
            fireAction.Disable();
            reloadAction.Disable();
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
            }
        }

        private void OnInventoryChanged() => AmmoChanged?.Invoke();

        private void OnDestroy()
        {
            fireAction.Dispose();
            reloadAction.Dispose();
            bulletPool?.Dispose();
        }

        private void Update()
        {
            if (weapon == null || bulletPrefab == null)
            {
                return;
            }

            UpdateAimMode();

            bool mouseFire = MouseFireHeld(out bool mouseFireDown);
            bool fireHeld = fireAction.IsPressed() || mouseFire;
            bool fireDown = fireAction.WasPressedThisFrame() || mouseFireDown;
            bool wantsToFire = weapon.automatic ? fireHeld : fireDown;

            Vector3 aimDirection = Vector3.zero;
            if (UsingMouseAim)
            {
                CurrentTarget = null;
                TryGetMouseAim(out aimDirection);
            }
            else
            {
                CurrentTarget = FindAutoAimTarget();
                if (CurrentTarget != null && (fireHeld || !movement.IsMoving))
                {
                    aimDirection = Flat(TargetPoint(CurrentTarget) - transform.position);
                }
            }
            movement.LookDirectionOverride = aimDirection;

            if (reloadAction.WasPressedThisFrame())
            {
                StartReload();
            }

            if (isReloading && Time.time >= reloadEndTime)
            {
                FinishReload();
            }

            if (wantsToFire)
            {
                TryFire(aimDirection);
            }
        }

        private void TryFire(Vector3 aimDirection)
        {
            if (isReloading || Time.time < nextFireTime)
            {
                return;
            }

            if (ammoInMagazine <= 0)
            {
                StartReload();
                return;
            }

            Vector3 direction = aimDirection.sqrMagnitude > 0.001f ? aimDirection.normalized : Flat(transform.forward);
            Vector3 spawn = MuzzleOrigin + direction * muzzleForward;

            nextFireTime = Time.time + 1f / Mathf.Max(0.01f, weapon.fireRate);

            int pellets = Mathf.Max(1, weapon.pelletsPerShot);
            float halfSpread = weapon.spreadAngle * 0.5f;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 shotDirection = Quaternion.Euler(0f, Random.Range(-halfSpread, halfSpread), 0f) * direction;
                Bullet bullet = bulletPool.Get();
                bullet.Launch(spawn, shotDirection, weapon.bulletSpeed, weapon.damage, weapon.range, bulletPool.Release);
            }

            ammoInMagazine--;
            AmmoChanged?.Invoke();
            NoiseEvents.Emit(transform.position, weapon.noiseRadius);

            if (ammoInMagazine <= 0)
            {
                StartReload();
            }
        }

        public void StartReload()
        {
            if (isReloading || weapon == null || ammoInMagazine >= weapon.magazineSize || ReserveAmmo <= 0)
            {
                return;
            }

            isReloading = true;
            reloadStartTime = Time.time;
            reloadEndTime = Time.time + weapon.reloadTime;
            AmmoChanged?.Invoke();
        }

        private void FinishReload()
        {
            int needed = weapon.magazineSize - ammoInMagazine;
            int taken;
            if (UsesInventoryAmmo)
            {
                taken = inventory.Remove(weapon.ammoItem, needed);
            }
            else
            {
                taken = Mathf.Min(needed, reserveAmmo);
                reserveAmmo -= taken;
            }
            ammoInMagazine += taken;
            isReloading = false;
            AmmoChanged?.Invoke();
        }

        /// <summary>Добавить патроны в запас (лут).</summary>
        public void AddReserveAmmo(int amount)
        {
            if (UsesInventoryAmmo)
            {
                inventory.Add(weapon.ammoItem, amount);
                return;
            }
            reserveAmmo += Mathf.Max(0, amount);
            AmmoChanged?.Invoke();
        }

        private void UpdateAimMode()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && !Application.isMobilePlatform && !IsPointerOverUI())
            {
                if (mouse.delta.ReadValue().sqrMagnitude > 0.01f || mouse.leftButton.isPressed)
                {
                    lastMouseActivityTime = Time.time;
                }
            }
            UsingMouseAim = Time.time - lastMouseActivityTime < mouseAimTimeout;
        }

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

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private bool TryGetMouseAim(out Vector3 direction)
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

            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            var aimPlane = new Plane(Vector3.up, MuzzleOrigin);
            if (!aimPlane.Raycast(ray, out float enter))
            {
                return false;
            }

            direction = Flat(ray.GetPoint(enter) - transform.position);
            return direction.sqrMagnitude > 0.01f;
        }

        private Health FindAutoAimTarget()
        {
            // Выбираем по «расстояние / приоритет»: приоритетные цели (Плевун) берутся раньше
            Health best = null;
            float bestScore = float.MaxValue;
            Vector3 origin = MuzzleOrigin;

            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health candidate = all[i];
                if (candidate == null || !candidate.IsAlive || candidate.Team != Team.Enemy)
                {
                    continue;
                }

                Vector3 point = TargetPoint(candidate);
                point.y = origin.y;
                Vector3 toTarget = point - origin;
                float distance = toTarget.magnitude;
                if (distance > weapon.range || distance < 0.01f)
                {
                    continue;
                }

                float score = distance / candidate.AimPriority;
                if (score >= bestScore)
                {
                    continue;
                }

                if (Physics.Raycast(origin, toTarget / distance, out RaycastHit hit, distance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Health>() != candidate)
                {
                    continue; // цель за стеной
                }

                best = candidate;
                bestScore = score;
            }

            return best;
        }

        private static Vector3 TargetPoint(Health target)
        {
            var col = target.GetComponentInChildren<Collider>();
            return col != null ? col.bounds.center : target.transform.position;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
