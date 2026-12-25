using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Прицел вместо курсора в рейде на ПК: пуля летит туда, где перекрестие. Над кнопками, в окнах, на паузе и карте —
    /// обычный курсор. Играешь с геймпада — нет ни того, ни другого, двинул мышь — прицел вернулся. На телефоне прицела нет.
    /// Ставится кодом (<see cref="Install"/>): сцены рейда пересоздавать не нужно.
    /// </summary>
    public class AimCursor : MonoBehaviour
    {
        private const float Size = 62f; // точек при высоте экрана 1080
        private const int Pixels = 128;

        private PlayerShooter shooter;
        private Health health;
        private Image image;
        private Texture2D texture;
        private Sprite sprite;
        private bool gamepadLast;

        /// <summary>Перекрестие сейчас на экране.</summary>
        public bool Shown => image != null && image.enabled;

        public static void Install(PlayerShooter shooter)
        {
            if (shooter == null || Application.isMobilePlatform || FindAnyObjectByType<TouchControlsVisibility>() != null)
            {
                return; // экранные кнопки на месте — играют пальцами
            }
            Canvas canvas = MenuUi.CreateCanvas(null, "AimCursor", 28); // под рюкзаком (30) и окнами
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            Destroy(canvas.GetComponent<CanvasScaler>());
            canvas.gameObject.AddComponent<AimCursor>().Setup(shooter);
        }

        private void Setup(PlayerShooter playerShooter)
        {
            shooter = playerShooter;
            health = shooter.GetComponent<Health>();
            var go = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            image = go.GetComponent<Image>();
            texture = Draw();
            sprite = Sprite.Create(texture, new Rect(0f, 0f, Pixels, Pixels), new Vector2(0.5f, 0.5f));
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = false;
        }

        private void LateUpdate()
        {
            Mouse mouse = Mouse.current;
            WatchDevices(mouse);
            bool playing = mouse != null && shooter != null && shooter.isActiveAndEnabled && Time.timeScale > 0f
                && (health == null || health.IsAlive);
            bool overUi = playing && !gamepadLast && PlayerShooter.IsPointerOverUI();
            image.enabled = playing && !gamepadLast && !overUi;
            Cursor.visible = !playing || overUi;
            if (image.enabled)
            {
                transform.localScale = Vector3.one;
                image.rectTransform.position = mouse.position.ReadValue();
                image.rectTransform.sizeDelta = Vector2.one * (Size * Screen.height / 1080f);
            }
        }

        private void OnDisable()
        {
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            Destroy(sprite);
            Destroy(texture);
        }

        /// <summary>Чем играют сейчас: что трогали последним.</summary>
        private void WatchDevices(Mouse mouse)
        {
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0.01f || mouse.leftButton.isPressed))
            {
                gamepadLast = false;
                return;
            }
            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                gamepadLast = false;
                return;
            }
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.rightStick.ReadValue().sqrMagnitude > 0.04f)
            {
                gamepadLast = true;
                return;
            }
            foreach (InputControl control in pad.allControls)
            {
                if (control is ButtonControl button && !button.synthetic && button.isPressed)
                {
                    gamepadLast = true;
                    return;
                }
            }
        }

        /// <summary>Кольцо, четыре штриха и точка с тёмной обводкой: видно и на снегу, и ночью.</summary>
        private static Texture2D Draw()
        {
            var result = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) { name = "AimCursor" };
            var light = new Color(1f, 0.95f, 0.82f);
            var dark = new Color(0.05f, 0.04f, 0.03f);
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    float u = Mathf.Abs(x - (Pixels - 1) * 0.5f);
                    float v = Mathf.Abs(y - (Pixels - 1) * 0.5f);
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ring = Mathf.Abs(r - 36f) - 2.2f;
                    float tick = Mathf.Min(Bar(u, v), Bar(v, u));
                    float shape = Mathf.Min(r - 4f, Mathf.Min(ring, tick));
                    float fill = Mathf.Clamp01(0.5f - shape);
                    float ink = Mathf.Clamp01(0.5f - (shape - 3f));
                    Color color = Color.Lerp(dark, light, fill);
                    color.a = Mathf.Max(fill, ink * 0.8f);
                    result.SetPixel(x, y, color);
                }
            }
            result.Apply();
            return result;
        }

        /// <summary>Расстояние до штриха вдоль оси: от 24 до 56 точек от середины.</summary>
        private static float Bar(float along, float across) => Mathf.Max(Mathf.Abs(along - 40f) - 16f, across - 2.6f);
    }
}
