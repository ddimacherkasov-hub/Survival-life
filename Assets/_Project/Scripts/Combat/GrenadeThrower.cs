using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using SurvivalLife.Visual;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Броски: граната, коктейль Молотова и всё, что добавим в <see cref="throwables"/>.
    /// Бросить выбранное: G / правая кнопка мыши / правый бампер геймпада / экранная кнопка.
    /// Сменить выбранное: T / крестовина вверх / маленькая экранная кнопка / ячейка на экране (<c>ItemBarHud</c>).
    /// ПК (прицел мышью): летит в точку под курсором, навёл на врага — ему под ноги (не дальше maxThrowDistance).
    /// Телефон/геймпад: в цель автоприцела, а если её нет — вперёд.
    /// Броски берутся из рюкзака.
    /// </summary>
    [RequireComponent(typeof(Inventory))]
    public class GrenadeThrower : MonoBehaviour
    {
        [Serializable]
        public class ThrowableEntry
        {
            public ItemData item;
            public ThrownProjectile prefab;
        }

        [SerializeField] private List<ThrowableEntry> throwables = new List<ThrowableEntry>();
        [SerializeField] private float maxThrowDistance = 12f;
        [SerializeField] private float defaultThrowDistance = 8f;
        [SerializeField] private float minThrowDistance = 2f;
        [SerializeField] private float flightTime = 0.9f;
        [SerializeField] private float cooldown = 1f;
        [Tooltip("Высота точки броска относительно центра героя")]
        [SerializeField] private float throwHeight = 0.7f;

        private Inventory inventory;
        private PlayerShooter shooter;
        private Camera cam;
        private InputAction throwAction;
        private InputAction cycleAction;
        private float nextThrowTime;
        private int selected;

        /// <summary>Что сейчас выбрано для броска.</summary>
        public ItemData SelectedItem => selected >= 0 && selected < throwables.Count ? throwables[selected].item : null;

        public int SelectedCount => inventory != null ? inventory.Count(SelectedItem) : 0;

        /// <summary>Сменился выбранный бросок или его количество.</summary>
        public event Action SelectionChanged;

        private SurvivalLife.Player.PlayerSkills skills;

        private void Awake()
        {
            skills = GetComponent<SurvivalLife.Player.PlayerSkills>();
            inventory = GetComponent<Inventory>();
            shooter = GetComponent<PlayerShooter>();
            cam = Camera.main;

            throwAction = new InputAction("Throw", InputActionType.Button);
            throwAction.AddBinding("<Keyboard>/g");
            throwAction.AddBinding("<Gamepad>/rightShoulder");

            cycleAction = new InputAction("CycleThrowable", InputActionType.Button);
            cycleAction.AddBinding("<Keyboard>/t");
            cycleAction.AddBinding("<Gamepad>/dpad/up");
            KeyBindings.Track(throwAction);
            KeyBindings.Track(cycleAction);
        }

        private void Start()
        {
            SelectFirstAvailable();
            SelectionChanged?.Invoke();
        }

        private void OnEnable()
        {
            throwAction.Enable();
            cycleAction.Enable();
            inventory.Changed += OnInventoryChanged;
        }

        private void OnDisable()
        {
            throwAction.Disable();
            cycleAction.Disable();
            inventory.Changed -= OnInventoryChanged;
        }

        private void OnDestroy()
        {
            throwAction.Dispose();
            cycleAction.Dispose();
        }

        private void OnInventoryChanged()
        {
            if (SelectedCount <= 0)
            {
                SelectFirstAvailable();
            }
            SelectionChanged?.Invoke();
        }

        private void Update()
        {
            if (cycleAction.WasPressedThisFrame())
            {
                Cycle();
            }

            bool mouseThrow = Mouse.current != null && !Application.isMobilePlatform &&
                              Mouse.current.rightButton.wasPressedThisFrame && !IsPointerOverUI();

            if (throwAction.WasPressedThisFrame() || mouseThrow)
            {
                TryThrow();
            }
        }

        /// <summary>Броски, которые есть с собой, — в постоянном порядке.</summary>
        public IEnumerable<ItemData> Available()
        {
            foreach (ThrowableEntry entry in throwables)
            {
                if (inventory.Count(entry.item) > 0)
                {
                    yield return entry.item;
                }
            }
        }

        /// <summary>На что переключит <see cref="Cycle"/>; null — другого с собой нет.</summary>
        public ItemData NextItem()
        {
            for (int step = 1; step < throwables.Count; step++)
            {
                ItemData item = throwables[(selected + step) % throwables.Count].item;
                if (inventory.Count(item) > 0)
                {
                    return item;
                }
            }
            return null;
        }

        /// <summary>Следующий бросок, который есть в рюкзаке.</summary>
        public void Cycle() => Select(NextItem());

        /// <summary>Приготовить этот бросок.</summary>
        public void Select(ItemData item)
        {
            int index = item != null ? throwables.FindIndex(t => t.item == item) : -1;
            if (index < 0 || inventory.Count(item) <= 0)
            {
                return;
            }
            selected = index;
            SelectionChanged?.Invoke();
        }

        public bool TryThrow()
        {
            if (Time.time < nextThrowTime || throwables.Count == 0)
            {
                return false;
            }

            if (SelectedCount <= 0)
            {
                SelectFirstAvailable();
            }

            ThrowableEntry entry = selected >= 0 && selected < throwables.Count ? throwables[selected] : null;
            if (entry == null || entry.prefab == null || entry.item == null)
            {
                return false;
            }
            if (inventory.Remove(entry.item, 1) <= 0)
            {
                return false;
            }

            if (shooter != null)
            {
                shooter.FreeHands();
            }
            Vector3 start = transform.position + Vector3.up * throwHeight + transform.forward * 0.4f;
            Vector3 target = ResolveTarget();

            ThrownProjectile projectile = Instantiate(entry.prefab, start, Quaternion.identity);
            projectile.DamageMultiplier = skills != null ? skills.ThrowMultiplier : 1f;
            projectile.Launch(start, target, flightTime);
            if (TryGetComponent(out CharacterVisual visual))
            {
                visual.Throw();
            }

            nextThrowTime = Time.time + cooldown;
            return true;
        }

        private void SelectFirstAvailable()
        {
            for (int i = 0; i < throwables.Count; i++)
            {
                if (inventory.Count(throwables[i].item) > 0)
                {
                    selected = i;
                    return;
                }
            }
        }

        private Vector3 ResolveTarget()
        {
            Vector3 origin = transform.position;
            origin.y = 0f;
            Vector3 point;

            if (shooter != null && shooter.UsingMouseAim && shooter.MouseTarget != null)
            {
                point = shooter.MouseTarget.transform.position; // навёл на врага — под ноги ему, а не за спину
            }
            else if (shooter != null && shooter.UsingMouseAim && TryGetMouseGroundPoint(out Vector3 mousePoint))
            {
                point = mousePoint;
            }
            else if (shooter != null && shooter.CurrentTarget != null)
            {
                point = shooter.CurrentTarget.transform.position;
            }
            else
            {
                Vector3 forward = transform.forward;
                forward.y = 0f;
                point = origin + forward.normalized * defaultThrowDistance;
            }

            point.y = 0f;
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                offset = transform.forward;
                offset.y = 0f;
                distance = 0f;
            }

            float maxDistance = maxThrowDistance * (skills != null ? skills.ThrowMultiplier : 1f);
            float clamped = Mathf.Clamp(distance, minThrowDistance, maxDistance);
            return origin + offset.normalized * clamped + Vector3.up * 0.15f;
        }

        private bool TryGetMouseGroundPoint(out Vector3 point)
        {
            point = Vector3.zero;
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam == null || Mouse.current == null)
            {
                return false;
            }

            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float enter))
            {
                return false;
            }
            point = ray.GetPoint(enter);
            return true;
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
