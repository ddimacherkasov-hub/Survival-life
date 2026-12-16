using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Бросок гранаты: G / правая кнопка мыши / правый бампер геймпада / экранная кнопка.
    /// ПК (прицел мышью): летит в точку под курсором (не дальше maxThrowDistance).
    /// Телефон/геймпад: в цель автоприцела, а если её нет — вперёд.
    /// Гранаты берутся из рюкзака.
    /// </summary>
    [RequireComponent(typeof(Inventory))]
    public class GrenadeThrower : MonoBehaviour
    {
        [SerializeField] private ItemData grenadeItem;
        [SerializeField] private Grenade grenadePrefab;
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
        private float nextThrowTime;

        public int GrenadeCount => inventory != null ? inventory.Count(grenadeItem) : 0;

        private void Awake()
        {
            inventory = GetComponent<Inventory>();
            shooter = GetComponent<PlayerShooter>();
            cam = Camera.main;

            throwAction = new InputAction("Throw", InputActionType.Button);
            throwAction.AddBinding("<Keyboard>/g");
            throwAction.AddBinding("<Gamepad>/rightShoulder");
        }

        private void OnEnable() => throwAction.Enable();

        private void OnDisable() => throwAction.Disable();

        private void OnDestroy() => throwAction.Dispose();

        private void Update()
        {
            bool mouseThrow = Mouse.current != null && !Application.isMobilePlatform &&
                              Mouse.current.rightButton.wasPressedThisFrame && !IsPointerOverUI();

            if (throwAction.WasPressedThisFrame() || mouseThrow)
            {
                TryThrow();
            }
        }

        public bool TryThrow()
        {
            if (grenadePrefab == null || grenadeItem == null || Time.time < nextThrowTime)
            {
                return false;
            }
            if (inventory.Remove(grenadeItem, 1) <= 0)
            {
                return false;
            }

            Vector3 start = transform.position + Vector3.up * throwHeight + transform.forward * 0.4f;
            Vector3 target = ResolveTarget();

            Grenade grenade = Instantiate(grenadePrefab, start, Quaternion.identity);
            grenade.Launch(start, target, flightTime);

            nextThrowTime = Time.time + cooldown;
            return true;
        }

        private Vector3 ResolveTarget()
        {
            Vector3 origin = transform.position;
            origin.y = 0f;
            Vector3 point;

            if (shooter != null && shooter.UsingMouseAim && TryGetMouseGroundPoint(out Vector3 mousePoint))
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

            float clamped = Mathf.Clamp(distance, minThrowDistance, maxThrowDistance);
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
