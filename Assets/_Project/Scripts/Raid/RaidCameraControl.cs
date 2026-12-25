using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Чем игрок крутит и приближает камеру рейда (<see cref="IsometricCameraFollow"/>):
    /// • ПК: держать Q / E — заглянуть влево / вправо, отпустил — камера вернулась; колесо — ближе и дальше;
    /// • телефон: два пальца — повернуть и приблизить, после них камера возвращается сама через несколько секунд
    ///   (ходить и держать экран двумя пальцами сразу нельзя);
    /// • геймпад: правый стик вбок.
    /// Пальцы, начавшие на кнопках или стике, камеру не трогают. Приближение запоминается — это та же
    /// «Высота камеры», что в настройках. Ставится сам на любую сцену с камерой рейда.
    /// </summary>
    public class RaidCameraControl : MonoBehaviour
    {
        private const float WheelStep = 1.1f;
        private const float StickDeadZone = 0.25f;
        private const float TwistThreshold = 8f; // градусов: щипок сам по себе камеру не крутит
        private const float ReturnAfterTouch = 3f;
        private const float SaveDelay = 0.6f;    // настройки пишем, когда игрок закончил крутить колесо
        private const string HintKey = "hint.raid_camera"; // PlayerPrefs: подсказку уже видел
        private const float HintDelay = 4f;
        private const float HintSeconds = 9f;
        private const float ButtonMargin = 0.12f; // палец чуть мимо кнопки — всё ещё на кнопке

        private IsometricCameraFollow view;
        private TouchControlsVisibility buttons;

        private readonly List<int> freeFingers = new List<int>();  // начали на пустом месте
        private readonly List<int> knownFingers = new List<int>();
        private readonly List<int> liveFingers = new List<int>();
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private readonly Vector3[] corners = new Vector3[4];
        private PointerEventData uiPointer;

        private bool twoFingers;
        private bool twisting;
        private float twist;
        private float lastSpread;
        private float lastAngle;
        private float returnAt;
        private float saveAt = -1f;
        private float hintAt = float.PositiveInfinity;

        /// <summary>Игрок уже повернул или приблизил камеру (шаг обучения).</summary>
        public bool Used { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate();

        private static void TryCreate()
        {
            var follow = FindAnyObjectByType<IsometricCameraFollow>();
            if (follow != null && !follow.TryGetComponent(out RaidCameraControl _))
            {
                follow.gameObject.AddComponent<RaidCameraControl>();
            }
        }

        private void Awake()
        {
            view = GetComponent<IsometricCameraFollow>();
            buttons = FindAnyObjectByType<TouchControlsVisibility>(); // на ПК экранных кнопок нет — null
        }

        /// <summary>Обучение выключено — его шага про камеру игрок не увидит, а Q раньше меняла оружие: говорим один раз.</summary>
        private void Start()
        {
            if (GameSession.Instance.Camp.tutorial.skipped && PlayerPrefs.GetInt(HintKey, 0) == 0)
            {
                hintAt = Time.time + HintDelay;
            }
        }

        private void OnEnable() => GameSettings.Changed += OnSettings;

        private void OnDisable()
        {
            GameSettings.Changed -= OnSettings;
            SaveZoom();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SaveZoom();
            }
        }

        private void OnSettings()
        {
            if (saveAt < 0f)
            {
                view.Zoom = GameSettings.CameraHeight;
            }
        }

        private void Update()
        {
            bool playing = Time.timeScale > 0f; // карта, рюкзак и пауза берут колесо и пальцы себе
            TrackFingers(playing);
            if (saveAt >= 0f && (!playing || Time.unscaledTime >= saveAt))
            {
                SaveZoom();
            }
            if (!playing)
            {
                twoFingers = false;
                return;
            }

            if (Time.time >= hintAt)
            {
                hintAt = float.PositiveInfinity;
                PlayerPrefs.SetInt(HintKey, 1);
                bool touch = buttons != null && buttons.gameObject.activeInHierarchy;
                RaidNotice.Show(Loc.Get(touch ? "tutorial.raid_camera.hint.touch" : "tutorial.raid_camera.hint.pc"), HintSeconds);
            }
            Wheel();
            float side = Side();
            if (Mathf.Abs(side) > 0.01f)
            {
                view.Turn = side * view.MaxTurn;
                Used = true;
                returnAt = Time.time;
                twoFingers = false;
            }
            else if (!Fingers() && Time.time >= returnAt)
            {
                view.Turn = 0f;
            }
        }

        // ---------- ПК и геймпад ----------

        /// <summary>−1 — влево, 1 — вправо, 0 — камеру не держат.</summary>
        private static float Side()
        {
            float side = (KeyBindings.IsHeld(KeyBindings.CameraRight) ? 1f : 0f) - (KeyBindings.IsHeld(KeyBindings.CameraLeft) ? 1f : 0f);
            if (side == 0f && Gamepad.current != null)
            {
                float stick = Gamepad.current.rightStick.ReadValue().x;
                side = Mathf.Abs(stick) > StickDeadZone ? stick : 0f;
            }
            return Mathf.Clamp(side, -1f, 1f);
        }

        private void Wheel()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform || PlayerShooter.IsPointerOverUI())
            {
                return;
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                SetZoom(view.Zoom * (scroll > 0f ? 1f / WheelStep : WheelStep));
            }
        }

        private void SetZoom(float value)
        {
            view.Zoom = value;
            saveAt = Time.unscaledTime + SaveDelay;
            Used = true;
        }

        private void SaveZoom()
        {
            if (saveAt < 0f)
            {
                return;
            }
            saveAt = -1f;
            GameSettings.SetCameraHeight(view.Zoom);
        }

        // ---------- Телефон ----------

        /// <summary>Два свободных пальца на экране: поворот и щипок. false — их нет.</summary>
        private bool Fingers()
        {
            if (freeFingers.Count < 2 || !TryPosition(freeFingers[0], out Vector2 a) || !TryPosition(freeFingers[1], out Vector2 b))
            {
                twoFingers = false;
                return false;
            }
            Vector2 between = b - a;
            float spread = between.magnitude;
            float angle = Mathf.Atan2(between.y, between.x) * Mathf.Rad2Deg;
            if (!twoFingers)
            {
                twoFingers = true;
                twisting = false;
                twist = 0f;
            }
            else
            {
                if (spread > 1f && lastSpread > 1f && !Mathf.Approximately(spread, lastSpread))
                {
                    SetZoom(view.Zoom * lastSpread / spread);
                }
                // Мир крутится вслед за пальцами: против часовой стрелки — камера вправо
                float step = Mathf.DeltaAngle(lastAngle, angle);
                twist += step;
                if (twisting)
                {
                    view.Turn += step;
                    Used = true;
                }
                twisting |= Mathf.Abs(twist) > TwistThreshold;
            }
            lastSpread = spread;
            lastAngle = angle;
            returnAt = Time.time + ReturnAfterTouch;
            return true;
        }

        /// <summary>Кто из пальцев начал на пустом месте: решаем один раз, в момент касания.</summary>
        private void TrackFingers(bool playing)
        {
            Touchscreen screen = Touchscreen.current;
            if (screen == null)
            {
                return;
            }
            liveFingers.Clear();
            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.isPressed)
                {
                    continue;
                }
                int id = touch.touchId.ReadValue();
                liveFingers.Add(id);
                if (knownFingers.Contains(id))
                {
                    continue;
                }
                knownFingers.Add(id);
                Vector2 start = touch.startPosition.ReadValue();
                if (playing && !OnButton(start) && !OverUi(start))
                {
                    freeFingers.Add(id);
                }
            }
            knownFingers.RemoveAll(id => !liveFingers.Contains(id));
            int before = freeFingers.Count;
            freeFingers.RemoveAll(id => !liveFingers.Contains(id));
            if (freeFingers.Count != before)
            {
                twoFingers = false; // пара сменилась — считаем заново, без рывка
            }
        }

        private static bool TryPosition(int id, out Vector2 position)
        {
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                if (touch.press.isPressed && touch.touchId.ReadValue() == id)
                {
                    position = touch.position.ReadValue();
                    return true;
                }
            }
            position = default;
            return false;
        }

        /// <summary>Место под кнопкой или стиком. Фон стика касаний не ловит, поэтому одного <see cref="OverUi"/> мало.</summary>
        private bool OnButton(Vector2 point)
        {
            if (buttons == null)
            {
                return false;
            }
            foreach (RectTransform button in buttons.Buttons)
            {
                if (!button.gameObject.activeInHierarchy)
                {
                    continue;
                }
                button.GetWorldCorners(corners); // холст поверх экрана: углы сразу в пикселях
                Vector2 margin = (corners[2] - corners[0]) * ButtonMargin;
                if (point.x > corners[0].x - margin.x && point.x < corners[2].x + margin.x &&
                    point.y > corners[0].y - margin.y && point.y < corners[2].y + margin.y)
                {
                    return true;
                }
            }
            return false;
        }

        private bool OverUi(Vector2 point)
        {
            EventSystem events = EventSystem.current;
            if (events == null)
            {
                return false;
            }
            uiPointer ??= new PointerEventData(events);
            uiPointer.Reset();
            uiPointer.position = point;
            uiHits.Clear();
            events.RaycastAll(uiPointer, uiHits);
            return uiHits.Count > 0;
        }
    }
}
