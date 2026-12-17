using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Прячет экранные кнопки/стик на ПК без сенсорного экрана.
    /// В редакторе по умолчанию показывает их, чтобы можно было тестировать мышкой.
    /// Ещё применяет настройки управления (<see cref="GameSettings"/>): размер и прозрачность кнопок, режим левши
    /// (всё зеркально: стик справа, кнопки слева). Работает с любыми кнопками на этом холсте — и в рейде, и на базе.
    /// </summary>
    public class TouchControlsVisibility : MonoBehaviour
    {
        [SerializeField] private bool showInEditor = true;

        private struct Original
        {
            public RectTransform Rect;
            public Vector2 AnchorMin, AnchorMax, Pivot, Position;
            public Vector3 Scale;
        }

        private readonly List<Original> originals = new List<Original>();
        private readonly List<(Graphic graphic, float alpha)> graphics = new List<(Graphic, float)>();

        private void Awake()
        {
            bool show = Application.isMobilePlatform
                        || Touchscreen.current != null
                        || (Application.isEditor && showInEditor);

            gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            // Запоминаем исходную раскладку генератора: настройки применяются к ней, а не друг к другу
            foreach (Transform child in transform)
            {
                if (child is RectTransform rect)
                {
                    originals.Add(new Original
                    {
                        Rect = rect, AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, Pivot = rect.pivot,
                        Position = rect.anchoredPosition, Scale = rect.localScale,
                    });
                }
            }
            foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            {
                graphics.Add((g, g.color.a));
            }
            Apply();
        }

        private void OnEnable() => GameSettings.Changed += Apply;

        private void OnDisable() => GameSettings.Changed -= Apply;

        private void Apply()
        {
            float scale = GameSettings.ButtonsScale;
            float opacity = GameSettings.ButtonsOpacity;
            bool mirror = GameSettings.LeftHanded;

            foreach (Original o in originals)
            {
                if (o.Rect == null)
                {
                    continue;
                }
                o.Rect.anchorMin = mirror ? new Vector2(1f - o.AnchorMax.x, o.AnchorMin.y) : o.AnchorMin;
                o.Rect.anchorMax = mirror ? new Vector2(1f - o.AnchorMin.x, o.AnchorMax.y) : o.AnchorMax;
                o.Rect.pivot = mirror ? new Vector2(1f - o.Pivot.x, o.Pivot.y) : o.Pivot;
                // Отступ от края тоже растёт с размером, чтобы большая кнопка не уезжала за экран
                Vector2 position = o.Position * scale;
                o.Rect.anchoredPosition = mirror ? new Vector2(-position.x, position.y) : position;
                o.Rect.localScale = o.Scale * scale;
            }
            foreach ((Graphic graphic, float alpha) in graphics)
            {
                if (graphic != null)
                {
                    Color c = graphic.color;
                    c.a = alpha * opacity;
                    graphic.color = c;
                }
            }
        }
    }
}
