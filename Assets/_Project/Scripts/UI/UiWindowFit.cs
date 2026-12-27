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

        /// <summary>Сколько торчит над окном (табличка с названием).</summary>
        public float Above { get; set; }

        /// <summary>Окно почти во всю ширину: на планшете (4:3) уменьшать и по ширине.</summary>
        public bool Wide { get; set; }

        /// <summary>Лежит ли на этой кнопке открытое окно (своё — <paramref name="own"/> — не в счёт). На планшете окна шире свободного места.</summary>
        public static bool Covers(RectTransform button, Transform own)
        {
            Rect place = OnScreen(button);
            foreach (UiWindowFit window in FindObjectsByType<UiWindowFit>())
            {
                if (window.isActiveAndEnabled && !window.transform.IsChildOf(own) && OnScreen((RectTransform)window.transform).Overlaps(place))
                {
                    return true;
                }
            }
            return false;
        }

        private static Rect OnScreen(RectTransform rect)
        {
            Vector2 low = rect.TransformPoint(rect.rect.min), high = rect.TransformPoint(rect.rect.max); // холсты поверх экрана: сразу в пикселях
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        private float home = float.NaN; // где окно стоит само
        private float placed = float.NaN;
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
            if (rect.pivot.y > 0.99f && rect.anchorMin.y > 0.99f)
            {
                // Окно под полосой ресурсов: сначала поднять, сколько можно, и только потом уменьшать — текст остаётся крупнее
                float y = rect.anchoredPosition.y;
                if (!Mathf.Approximately(y, placed))
                {
                    home = y;
                }
                placed = Mathf.Max(home, Mathf.Min(-Margin, height + Margin - full));
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, placed);
            }
            float pivot = rect.anchorMin.y * full + rect.anchoredPosition.y; // от нижнего края холста
            float above = rect.pivot.y < 0.99f ? (full - pivot - Margin) / ((1f - rect.pivot.y) * height + Above) : 1f;
            float below = rect.pivot.y > 0.01f ? (pivot - Margin) / (rect.pivot.y * height) : 1f;
            float scale = Mathf.Clamp(Mathf.Min(above, below, Wide ? (area.rect.width - 2f * Margin) / rect.rect.width : 1f), 0.5f, 1f);
            if (Mathf.Abs(rect.localScale.y - scale) > 0.001f)
            {
                rect.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
