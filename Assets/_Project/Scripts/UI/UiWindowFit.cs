using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Высокое окно на вытянутом экране: холст там ниже (около 960 вместо 1080), и нижние кнопки уезжали за край.
    /// Уменьшает окно ровно настолько, чтобы оно влезло; где места хватает, ничего не меняет. Ставит <see cref="UiSkin"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class UiWindowFit : MonoBehaviour
    {
        private const float Margin = 10f;

        private RectTransform rect;
        private RectTransform area;

        private void Awake()
        {
            rect = (RectTransform)transform;
            Canvas canvas = GetComponentInParent<Canvas>(true);
            area = canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
        }

        private void LateUpdate()
        {
            float height = rect.rect.height;
            if (area == null || height < 1f || !Mathf.Approximately(rect.anchorMin.y, rect.anchorMax.y))
            {
                return;
            }
            float full = area.rect.height;
            float pivot = rect.anchorMin.y * full + rect.anchoredPosition.y; // от нижнего края холста
            float above = rect.pivot.y < 0.99f ? (full - pivot - Margin) / ((1f - rect.pivot.y) * height) : 1f;
            float below = rect.pivot.y > 0.01f ? (pivot - Margin) / (rect.pivot.y * height) : 1f;
            float scale = Mathf.Clamp(Mathf.Min(above, below), 0.5f, 1f);
            if (Mathf.Abs(rect.localScale.y - scale) > 0.001f)
            {
                rect.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
