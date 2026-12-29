using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Камера базы: изометрия сверху, перетаскивание (палец / ЛКМ), зум (щипок / колесо).
    /// Если задан <see cref="FollowTarget"/> (герой) — камера следует за ним, а WASD/стик двигают героя.
    /// Перетаскиванием можно «осмотреться»; как только герой сдвинулся — камера возвращается к нему.
    /// Без цели WASD/стик двигают камеру.
    /// Короткое касание без сдвига — «тап»: событие <see cref="Tapped"/> (по нему выбираются участки).
    /// Касания, начатые на UI (кнопки, стик), камеру не двигают и тапом не считаются.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BaseCameraController : MonoBehaviour
    {
        [Header("Ракурс")]
        [SerializeField] private Vector3 angles = new Vector3(35f, 45f, 0f);
        [SerializeField] private float distance = 40f;
        [Tooltip("Куда смотрит камера при старте (точка на земле)")]
        [SerializeField] private Vector3 startFocus = Vector3.zero;

        [Header("Границы (по земле, X и Z)")]
        [SerializeField] private Vector2 boundsMin = new Vector2(-16f, -16f);
        [SerializeField] private Vector2 boundsMax = new Vector2(16f, 16f);

        [Header("Зум (размер ортокамеры)")]
        [SerializeField] private float zoom = 12f;
        [SerializeField] private float minZoom = 6f;
        [SerializeField] private float maxZoom = 26f; // 18.12: база шире — весь лагерь в кадре
        [Tooltip("Насколько меняется зум за один щелчок колеса")]
        [SerializeField] private float wheelZoomStep = 1.2f;

        [Header("ПК")]
        [Tooltip("Скорость WASD (доля размера экрана в секунду)")]
        [SerializeField] private float keyboardPanSpeed = 1.2f;

        [Header("Следование за героем")]
        [Tooltip("Если задан — камера следует за ним, а WASD/стик двигают героя, а не камеру")]
        [SerializeField] private Transform followTarget;
        [Tooltip("Плавность следования, секунд")]
        [SerializeField] private float followSmoothTime = 0.12f;
        [Tooltip("Насколько герой должен отойти (м), чтобы камера вернулась к нему после «осмотра»")]
        [SerializeField] private float returnDistance = 0.3f;

        [Header("Полёт к точке")]
        [Tooltip("Время плавного перелёта камеры к участку, секунд")]
        [SerializeField] private float moveSmoothTime = 0.25f;

        [Header("Тап")]
        [Tooltip("Сдвиг пальца/мыши в миллиметрах, после которого это уже перетаскивание, а не тап")]
        [SerializeField] private float dragThresholdMm = 2.5f;

        private Camera cam;
        private Vector3 focus;
        private InputAction panAction;
        private bool movingToTarget;
        private Vector3 moveTarget;
        private Vector3 moveVelocity;
        private bool freeLook;
        private Vector3 freeLookAnchor;
        private Vector3 followVelocity;

        // Состояние указателя (мышь или пальцы)
        private int prevPointerCount;
        private Vector2 lastPosition;
        private Vector2 pressPosition;
        private float lastPinchDistance;
        private bool pressStartedOverUi;
        private bool dragging;
        private bool wasMultiTouch;

        private readonly List<Vector2> pointers = new List<Vector2>(2);
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private PointerEventData uiPointer;

        /// <summary>Короткое касание/клик по миру (координаты экрана).</summary>
        public event Action<Vector2> Tapped;

        /// <summary>Нажали на то, что тащат по земле (призрак постройки)? Да — палец ведёт его (<see cref="Grabbed"/>), а не камеру.</summary>
        public Func<Vector2, bool> GrabAt { get; set; }

        /// <summary>Палец с «грузом» сейчас здесь (координаты экрана).</summary>
        public event Action<Vector2> Grabbed;

        private bool grabbing;
        private const float EdgeShare = 0.09f; // у края экрана камера сама едет за «грузом»
        private const float EdgeSpeed = 0.9f;

        public Camera Camera => cam;
        public Vector3 Focus => focus;

        /// <summary>За кем следует камера (герой). null — свободная камера.</summary>
        public Transform FollowTarget => followTarget;

        /// <summary>
        /// Бой с ордой: камера только ведёт героя — ЛКМ стреляет, палец на стике, осматриваться и тыкать участки нельзя.
        /// Зум остаётся на колесе.
        /// </summary>
        public bool Combat { get; private set; }

        private float zoomBeforeCombat;

        public void SetCombat(bool on, float combatZoom = 0f)
        {
            if (on == Combat)
            {
                return;
            }
            Combat = on;
            freeLook = false;
            movingToTarget = false;
            dragging = false;
            wasMultiTouch = false;
            prevPointerCount = 0;
            if (on)
            {
                zoomBeforeCombat = zoom;
                zoom = Mathf.Clamp(combatZoom, minZoom, maxZoom);
            }
            else
            {
                zoom = zoomBeforeCombat;
            }
            Apply();
        }

        /// <summary>Игрок «осматривается» (камера отпущена от героя до его следующего шага).</summary>
        public bool IsFreeLook => followTarget != null && freeLook;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            focus = startFocus;

            panAction = new InputAction("CameraPan", InputActionType.Value);
            panAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            panAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            panAction.AddBinding("<Gamepad>/leftStick");
            KeyBindings.Track(panAction);

            Apply();
        }

        private void OnEnable() => panAction.Enable();

        private void OnDisable() => panAction.Disable();

        private void OnDestroy() => panAction.Dispose();

        private void Update()
        {
            if (followTarget == null)
            {
                HandleKeyboard();
            }
            HandleWheel();
            if (!Combat)
            {
                HandlePointers();
            }

            if (followTarget != null && freeLook && Flat(followTarget.position - freeLookAnchor).magnitude > returnDistance)
            {
                // Герой пошёл — хватит осматриваться
                freeLook = false;
                movingToTarget = false;
                followVelocity = Vector3.zero;
            }

            if (movingToTarget)
            {
                focus = Vector3.SmoothDamp(focus, moveTarget, ref moveVelocity, moveSmoothTime,
                    Mathf.Infinity, Time.unscaledDeltaTime);
                if ((focus - moveTarget).sqrMagnitude < 0.0004f)
                {
                    movingToTarget = false;
                }
            }
            else if (followTarget != null && !freeLook)
            {
                focus = Vector3.SmoothDamp(focus, Flat(followTarget.position), ref followVelocity, followSmoothTime,
                    Mathf.Infinity, Time.unscaledDeltaTime);
            }
            Apply();
        }

        /// <summary>Следовать за целью (героем) или отпустить камеру (null). snap — сразу навести без плавности.</summary>
        public void SetFollowTarget(Transform target, bool snap = true)
        {
            followTarget = target;
            freeLook = false;
            movingToTarget = false;
            followVelocity = Vector3.zero;
            if (target != null && snap)
            {
                FocusOn(target.position);
            }
        }

        /// <summary>Вернуть камеру к герою (если «осматривались»).</summary>
        public void ReturnToTarget()
        {
            freeLook = false;
            movingToTarget = false;
        }

        /// <summary>Навести камеру на точку мгновенно.</summary>
        public void FocusOn(Vector3 worldPoint)
        {
            movingToTarget = false;
            focus = worldPoint;
            Apply();
        }

        /// <summary>Плавно перелететь к точке (например, к участку). Перетаскивание игроком прерывает полёт.</summary>
        public void MoveTo(Vector3 worldPoint)
        {
            moveTarget = new Vector3(worldPoint.x, 0f, worldPoint.z);
            moveVelocity = Vector3.zero;
            movingToTarget = true;
            BeginFreeLook();
        }

        /// <summary>Камера отпущена от героя (до его следующего шага).</summary>
        private void BeginFreeLook()
        {
            if (followTarget == null)
            {
                return;
            }
            freeLook = true;
            freeLookAnchor = followTarget.position;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------- Ввод ----------

        private void HandleKeyboard()
        {
            Vector2 input = Vector2.ClampMagnitude(panAction.ReadValue<Vector2>(), 1f);
            if (input.sqrMagnitude < 0.0001f)
            {
                return;
            }
            // Направления относительно поворота камеры (вверх по экрану = «вперёд» по земле)
            Quaternion yaw = Quaternion.Euler(0f, angles.y, 0f);
            Vector3 move = yaw * new Vector3(input.x, 0f, input.y);
            movingToTarget = false;
            focus += move * (zoom * 2f * keyboardPanSpeed * Time.unscaledDeltaTime);
        }

        private void HandleWheel()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || IsTouchActive())
            {
                return;
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) < 0.01f)
            {
                return;
            }
            Vector2 position = mouse.position.ReadValue();
            if (IsOverUi(position))
            {
                return;
            }
            float factor = scroll > 0f ? 1f / wheelZoomStep : wheelZoomStep;
            ZoomAt(position, zoom * factor);
        }

        private void HandlePointers()
        {
            ReadPointers();
            int count = pointers.Count;

            if (count == 0)
            {
                if (prevPointerCount > 0 && !dragging && !grabbing && !wasMultiTouch && !pressStartedOverUi)
                {
                    Tapped?.Invoke(lastPosition);
                }
                dragging = false;
                grabbing = false;
                wasMultiTouch = false;
                pressStartedOverUi = false;
                prevPointerCount = 0;
                return;
            }

            if (count == 1)
            {
                Vector2 position = pointers[0];
                if (prevPointerCount == 0)
                {
                    // Новое касание
                    pressPosition = position;
                    pressStartedOverUi = IsOverUi(position);
                    dragging = false;
                    grabbing = !pressStartedOverUi && GrabAt != null && GrabAt(position);
                }
                else if (prevPointerCount > 1)
                {
                    // Отпустили один палец из двух — продолжаем от оставшегося без скачка
                    pressPosition = position;
                }
                else if (grabbing)
                {
                    PushAtEdge(position);
                    Grabbed?.Invoke(position);
                }
                else if (!pressStartedOverUi)
                {
                    if (!dragging && (position - pressPosition).magnitude > DragThresholdPixels())
                    {
                        dragging = true;
                    }
                    if (dragging)
                    {
                        PanByScreen(lastPosition, position);
                    }
                }
                lastPosition = position;
            }
            else
            {
                // Два пальца: щипок (зум) + сдвиг по середине
                Vector2 a = pointers[0];
                Vector2 b = pointers[1];
                Vector2 middle = (a + b) * 0.5f;
                float pinch = Vector2.Distance(a, b);

                grabbing = false;
                if (prevPointerCount < 2)
                {
                    wasMultiTouch = true;
                    pressStartedOverUi = IsOverUi(a) || IsOverUi(b);
                }
                else if (!pressStartedOverUi)
                {
                    PanByScreen(lastPosition, middle);
                    if (lastPinchDistance > 1f && pinch > 1f)
                    {
                        ZoomAt(middle, zoom * lastPinchDistance / pinch);
                    }
                }
                lastPosition = middle;
                lastPinchDistance = pinch;
            }

            prevPointerCount = count;
        }

        private void ReadPointers()
        {
            pointers.Clear();

            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                foreach (var touch in touchscreen.touches)
                {
                    if (touch.isInProgress)
                    {
                        pointers.Add(touch.position.ReadValue());
                        if (pointers.Count == 2)
                        {
                            break;
                        }
                    }
                }
                if (pointers.Count > 0)
                {
                    return;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.middleButton.isPressed))
            {
                pointers.Add(mouse.position.ReadValue());
            }
        }

        private bool IsTouchActive()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return false;
            }
            foreach (var touch in touchscreen.touches)
            {
                if (touch.isInProgress)
                {
                    return true;
                }
            }
            return false;
        }

        private float DragThresholdPixels()
        {
            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            return Mathf.Max(6f, dragThresholdMm / 25.4f * dpi);
        }

        /// <summary>Есть ли под точкой экрана кликабельный UI (кнопки и т. п.).</summary>
        private bool IsOverUi(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }
            uiPointer ??= new PointerEventData(eventSystem);
            uiPointer.Reset();
            uiPointer.position = screenPosition;
            uiHits.Clear();
            eventSystem.RaycastAll(uiPointer, uiHits);
            return uiHits.Count > 0;
        }

        // ---------- Движение камеры ----------

        /// <summary>«Груз» дотащили до края экрана — камера едет в ту сторону.</summary>
        private void PushAtEdge(Vector2 position)
        {
            float Push(float at, float size) => at < size * EdgeShare ? -1f : at > size * (1f - EdgeShare) ? 1f : 0f;
            var push = new Vector2(Push(position.x, Screen.width), Push(position.y, Screen.height));
            if (push == Vector2.zero)
            {
                return;
            }
            movingToTarget = false;
            BeginFreeLook();
            focus += Quaternion.Euler(0f, angles.y, 0f) * new Vector3(push.x, 0f, push.y) * (zoom * EdgeSpeed * Time.unscaledDeltaTime);
            Apply();
        }

        /// <summary>Сдвиг «хватом»: точка земли под пальцем остаётся под пальцем.</summary>
        private void PanByScreen(Vector2 from, Vector2 to)
        {
            if (TryGround(from, out Vector3 a) && TryGround(to, out Vector3 b))
            {
                movingToTarget = false;
                BeginFreeLook();
                focus += a - b;
                Apply();
            }
        }

        /// <summary>Зум к точке экрана: точка земли под пальцем/курсором остаётся на месте.</summary>
        private void ZoomAt(Vector2 screenPosition, float newZoom)
        {
            // Камера держит героя — зумим к центру экрана, иначе следование всё равно утянет обратно
            if (followTarget != null && !freeLook)
            {
                zoom = Mathf.Clamp(newZoom, minZoom, ZoomMax);
                Apply();
                return;
            }
            bool hadBefore = TryGround(screenPosition, out Vector3 before);
            zoom = Mathf.Clamp(newZoom, minZoom, ZoomMax);
            Apply();
            if (hadBefore && TryGround(screenPosition, out Vector3 after))
            {
                focus += before - after;
                Apply();
            }
        }

        private bool TryGround(Vector2 screenPosition, out Vector3 point)
        {
            Ray ray = cam.ScreenPointToRay(screenPosition);
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float enter))
            {
                point = ray.GetPoint(enter);
                return true;
            }
            point = Vector3.zero;
            return false;
        }

        /// <summary>Временные границы камеры (герой зашёл в комнату вдали от базы). Снять — ClearBoundsOverride.</summary>
        public void SetBoundsOverride(Vector2 min, Vector2 max)
        {
            boundsOverride = true;
            overrideMin = min;
            overrideMax = max;
        }

        /// <summary>В комнате камера не отъезжает дальше этого (0 — как обычно, до maxZoom). Снимается вместе с границами.</summary>
        public void SetZoomLimit(float limit)
        {
            zoomLimit = limit;
            Apply();
        }

        public void ClearBoundsOverride()
        {
            boundsOverride = false;
            zoomLimit = 0f;
        }

        /// <summary>Приближение камеры (ортографический размер, в пределах minZoom..maxZoom).</summary>
        /// <summary>Сколько метров от камеры до точки, на которую она смотрит.</summary>
        public float Distance => distance;

        public float Zoom
        {
            get => zoom;
            set
            {
                zoom = value;
                Apply();
            }
        }

        public float MinZoom => minZoom;

        private float zoomLimit;
        private float ZoomMax => zoomLimit > 0f ? Mathf.Clamp(zoomLimit, minZoom, maxZoom) : maxZoom;
        private bool boundsOverride;
        private Vector2 overrideMin;
        private Vector2 overrideMax;

        private void Apply()
        {
            Vector2 min = boundsOverride ? overrideMin : boundsMin;
            Vector2 max = boundsOverride ? overrideMax : boundsMax;
            focus.x = Mathf.Clamp(focus.x, min.x, max.x);
            focus.z = Mathf.Clamp(focus.z, min.y, max.y);
            focus.y = 0f;
            zoom = Mathf.Clamp(zoom, minZoom, ZoomMax);

            cam.orthographicSize = zoom;
            Quaternion rotation = Quaternion.Euler(angles);
            transform.rotation = rotation;
            transform.position = focus - rotation * Vector3.forward * distance;
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(Vector3 focusPoint, Vector2 min, Vector2 max, float startZoom)
        {
            startFocus = focusPoint;
            boundsMin = min;
            boundsMax = max;
            zoom = startZoom;
            if (cam == null)
            {
                cam = GetComponent<Camera>();
            }
            focus = startFocus;
            Apply();
        }

        private void OnValidate()
        {
            minZoom = Mathf.Max(1f, minZoom);
            maxZoom = Mathf.Max(minZoom, maxZoom);
        }
#endif
    }
}
