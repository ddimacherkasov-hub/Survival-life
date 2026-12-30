using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Прицел вместо курсора в рейде на ПК: пуля летит туда, где перекрестие. Над кнопками, в окнах, на паузе и карте —
    /// обычный курсор. Играешь с геймпада — нет ни того, ни другого, двинул мышь — прицел вернулся. На телефоне прицела нет.
    /// Краснеет, когда выстрел попадёт во врага, и расходится на бегу, когда стреляешь хуже (<see cref="ShootingFeel"/>).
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
        private float spread = 1f;
        private Image ring;
        private Texture2D ringTexture;
        private Sprite ringSprite;
        private static readonly Color RailFilling = new Color(0.25f, 0.62f, 1f, 0.9f);
        private static readonly Color RailFull = new Color(0.55f, 0.95f, 1f);
        private static readonly Color OnEnemy = new Color(1f, 0.2f, 0.14f);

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

            // Заряд «Гвоздя» бежит кольцом вокруг перекрестия
            var ringObject = new GameObject("Charge", typeof(RectTransform), typeof(Image));
            ringObject.transform.SetParent(image.transform, false);
            ring = ringObject.GetComponent<Image>();
            ringTexture = DrawRing();
            ringSprite = Sprite.Create(ringTexture, new Rect(0f, 0f, Pixels, Pixels), new Vector2(0.5f, 0.5f));
            ring.sprite = ringSprite;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.raycastTarget = false;
            ring.enabled = false;
        }

        private void LateUpdate()
        {
            Mouse mouse = Mouse.current;
            bool playing = mouse != null && shooter != null && shooter.isActiveAndEnabled && Time.timeScale > 0f
                && (health == null || health.IsAlive);
            bool mouseAim = playing && shooter.UsingMouseAim;
            bool overUi = mouseAim && PlayerShooter.IsPointerOverUI();
            image.enabled = mouseAim && !overUi;
            Cursor.visible = !playing || overUi;
            float charge = image.enabled ? shooter.RailProgress : 0f;
            ring.enabled = charge > 0f;
            if (image.enabled)
            {
                transform.localScale = Vector3.one;
                image.rectTransform.position = mouse.position.ReadValue();
                image.color = shooter.AimOnEnemy && shooter.Feel != null && shooter.Feel.redCrosshair ? OnEnemy : Color.white;
                // На бегу перекрестие шире, стоя — собирается обратно
                spread = Mathf.Lerp(spread, Mathf.Clamp(shooter.SpreadFactor, 0.85f, 1.4f), 1f - Mathf.Exp(-14f * Time.deltaTime));
                image.rectTransform.sizeDelta = Vector2.one * (Size * spread * Screen.height / 1080f);
                if (charge > 0f)
                {
                    float beat = shooter.RailReady ? 0.5f + 0.5f * Mathf.Sin(Time.time * 14f) : 0f;
                    ring.fillAmount = charge;
                    ring.color = shooter.RailReady ? Color.Lerp(RailFull, Color.white, beat) : RailFilling;
                    ring.rectTransform.sizeDelta = Vector2.one * (Size * (1.45f + 0.12f * beat) * Screen.height / 1080f);
                }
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
            Destroy(ringSprite);
            Destroy(ringTexture);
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

        private static Texture2D DrawRing()
        {
            var result = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) { name = "AimCharge" };
            float middle = (Pixels - 1) * 0.5f;
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    float r = Mathf.Sqrt((x - middle) * (x - middle) + (y - middle) * (y - middle));
                    float shape = Mathf.Abs(r - (middle - 8f)) - 3.5f;
                    float fill = Mathf.Clamp01(0.5f - shape);
                    Color color = Color.Lerp(new Color(0.04f, 0.05f, 0.08f), Color.white, fill);
                    color.a = Mathf.Max(fill, Mathf.Clamp01(0.5f - (shape - 2.5f)) * 0.7f);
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
