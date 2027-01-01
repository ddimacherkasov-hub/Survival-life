using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Камера бункера (проба): смотрит на разрез спереди. Палец или мышь тянут картинку, два пальца или колесо приближают,
    /// двойное нажатие — комната во весь экран и обратно. Короткое нажатие отдаёт <see cref="Tapped"/>.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BunkerView : MonoBehaviour
    {
        private const float Nearest = 8.6f; // высота кадра не меньше 4.3 м: одна комната
        private const float TapTime = 0.3f, DoubleTime = 0.35f;

        [SerializeField] private BunkerProbe probe;
        [Tooltip("Наклон вниз, градусы: видно пол")]
        [SerializeField] private float tilt = 5f;

        private Camera cam;
        private Vector2 centre, goal, glide, last, downAt;
        private float width, goalWidth, downTime, lastTap = -1f, pinch;
        private bool held, moved;

        public event Action<Vector2> Tapped;
        /// <summary>0 — вся база на экране, 1 — одна комната.</summary>
        public float Closeness => Mathf.InverseLerp(Widest, Nearest, width);
        public Vector2 Centre => centre;

        private float Widest => Mathf.Max(probe.Now.view.width, probe.Now.view.height * cam.aspect);

        private void Awake()
        {
            cam = GetComponent<Camera>();
            probe.Changed += Whole;
        }

        private void OnDestroy() => probe.Changed -= Whole;

        private void Whole()
        {
            centre = goal = probe.Now.view.center;
            width = goalWidth = Widest;
            glide = Vector2.zero;
            Apply();
        }

        /// <summary>Показать место крупно. Для нажатий и проверок.</summary>
        public void Look(Vector2 at, float wide, bool now = false)
        {
            goal = at;
            goalWidth = Mathf.Clamp(wide, Nearest, Widest);
            glide = Vector2.zero;
            if (now)
            {
                centre = goal;
                width = goalWidth;
                Limit();
                Apply();
            }
        }

        private void LateUpdate()
        {
            Touchscreen touch = Touchscreen.current;
            int fingers = 0;
            Vector2 a = default, b = default;
            if (touch != null)
            {
                foreach (TouchControl finger in touch.touches)
                {
                    if (!finger.press.isPressed)
                    {
                        continue;
                    }
                    if (fingers++ == 0) a = finger.position.ReadValue(); else if (fingers == 2) b = finger.position.ReadValue();
                }
            }
            Mouse mouse = Mouse.current;
            if (fingers == 0 && mouse != null && mouse.leftButton.isPressed)
            {
                fingers = 1;
                a = mouse.position.ReadValue();
            }
            if (fingers >= 2)
            {
                float gap = Mathf.Max(1f, (a - b).magnitude);
                if (pinch > 0f)
                {
                    Zoom(pinch / gap, (a + b) * 0.5f);
                }
                pinch = gap;
                held = false;
                moved = true;
            }
            else
            {
                if (pinch > 0f)
                {
                    pinch = 0f;
                    held = false;
                }
                Drag(fingers == 1, a);
            }
            if (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)
            {
                Zoom(Mathf.Pow(0.86f, Mathf.Sign(mouse.scroll.ReadValue().y)), mouse.position.ReadValue());
            }
            if (!held)
            {
                goal += glide * Time.unscaledDeltaTime;
                glide *= Mathf.Exp(-5f * Time.unscaledDeltaTime);
            }
            Limit();
            float k = held ? 1f : 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime);
            width = Mathf.Lerp(width, goalWidth, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            centre = Vector2.Lerp(centre, goal, k);
            Apply();
        }

        private float PerPixel => width / Mathf.Max(1, Screen.width);

        private void Drag(bool pressed, Vector2 at)
        {
            if (pressed && !held)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }
                held = true;
                moved = false;
                downAt = last = at;
                downTime = Time.unscaledTime;
                goal = centre;
                glide = Vector2.zero;
            }
            else if (pressed)
            {
                if (!moved && (at - downAt).magnitude > Screen.height * 0.015f)
                {
                    moved = true;
                    last = at;
                }
                if (moved)
                {
                    Vector2 step = (last - at) * PerPixel;
                    goal += step;
                    glide = Vector2.Lerp(glide, step / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.35f);
                }
                last = at;
            }
            else if (held)
            {
                held = false;
                if (moved || Time.unscaledTime - downTime > TapTime)
                {
                    return;
                }
                glide = Vector2.zero;
                if (Time.unscaledTime - lastTap < DoubleTime)
                {
                    lastTap = -1f;
                    bool near = goalWidth < Widest * 0.6f;
                    Look(near ? probe.Now.view.center : Point(downAt), near ? Widest : 11f);
                    return;
                }
                lastTap = Time.unscaledTime;
                Tapped?.Invoke(downAt);
            }
        }

        private Vector2 Point(Vector2 screen) => centre + (screen - new Vector2(Screen.width, Screen.height) * 0.5f) * PerPixel;

        private void Zoom(float by, Vector2 around)
        {
            Vector2 before = Point(around);
            float wide = Mathf.Clamp(goalWidth * by, Nearest, Widest);
            goal = before + (goal - before) * (wide / goalWidth); // точка под пальцами остаётся на месте
            goalWidth = wide;
        }

        private void Limit()
        {
            Rect all = probe.Now.view;
            float halfX = goalWidth * 0.5f, halfY = halfX / cam.aspect;
            goal.x = halfX * 2f >= all.width ? all.center.x : Mathf.Clamp(goal.x, all.xMin + halfX, all.xMax - halfX);
            goal.y = halfY * 2f >= all.height ? all.center.y : Mathf.Clamp(goal.y, all.yMin + halfY, all.yMax - halfY);
        }

        /// <summary>Камера далеко и с узким углом: комнаты почти не искажаются, но глубина видна.</summary>
        private void Apply()
        {
            float half = width * 0.5f / cam.aspect, away = half / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Quaternion turn = Quaternion.Euler(tilt, 0f, 0f);
            transform.SetPositionAndRotation(new Vector3(centre.x, centre.y, 1f) - turn * Vector3.forward * away, turn);
            cam.nearClipPlane = Mathf.Max(0.3f, away - 12f);
            cam.farClipPlane = away + 90f;
        }

#if UNITY_EDITOR
        public void SetupInEditor(BunkerProbe owner) => probe = owner;
#endif
    }
}
