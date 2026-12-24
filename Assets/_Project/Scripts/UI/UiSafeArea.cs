using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Вырез и закруглённые углы телефона: сдвигает внутрь всё, что прижато к краям холста (Screen.safeArea).
    /// Растянутые на весь экран фоны и полосы остаются от края до края, сдвигается их содержимое.
    /// На экране без выреза ничего не делает. Ставит <see cref="UiSkin"/>; экранные кнопки боя двигает
    /// <see cref="TouchControlsVisibility"/> через <see cref="Shift"/>.
    /// </summary>
    public class UiSafeArea : MonoBehaviour
    {
        private Canvas canvas;
        private Vector4 applied; // слева, справа, снизу, сверху — в единицах холста

        private void Awake() => canvas = GetComponent<Canvas>();

        private void Start() => Refresh();

        private void Update() => Refresh();

        private void Refresh()
        {
            if (canvas == null)
            {
                return;
            }
            Vector4 inset = Inset(canvas);
            Vector4 delta = inset - applied;
            if (delta.sqrMagnitude < 0.01f)
            {
                return;
            }
            applied = inset;
            Move((RectTransform)transform, delta);
        }

        /// <summary>Отступы безопасной зоны в единицах холста: слева, справа, снизу, сверху.</summary>
        public static Vector4 Inset(Canvas canvas)
        {
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            Rect safe = Screen.safeArea;
            return new Vector4(Mathf.Max(0f, safe.xMin), Mathf.Max(0f, Screen.width - safe.xMax),
                0f, Mathf.Max(0f, Screen.height - safe.yMax)) / scale; // снизу только полоска «домой»: она игре не мешает, а место дорого
        }

        /// <summary>На сколько сдвинуть элемент, прижатый якорем к краю.</summary>
        public static Vector2 Shift(RectTransform rect, Vector4 inset)
        {
            Vector2 min = rect.anchorMin, max = rect.anchorMax, shift = Vector2.zero;
            if (Mathf.Approximately(min.x, max.x))
            {
                shift.x = min.x < 0.01f ? inset.x : min.x > 0.99f ? -inset.y : 0f;
            }
            if (Mathf.Approximately(min.y, max.y))
            {
                shift.y = min.y < 0.01f ? inset.z : min.y > 0.99f ? -inset.w : 0f;
            }
            return shift;
        }

        private static void Move(RectTransform parent, Vector4 inset)
        {
            foreach (Transform child in parent)
            {
                if (!(child is RectTransform rect))
                {
                    continue;
                }
                rect.anchoredPosition += Shift(rect, inset);
                bool wide = rect.anchorMin.x < 0.01f && rect.anchorMax.x > 0.99f;
                bool tall = rect.anchorMin.y < 0.01f && rect.anchorMax.y > 0.99f;
                if ((wide || tall) && rect.GetComponent<UnityEngine.UI.LayoutGroup>() == null)
                {
                    // растянутый слой сам на месте, прижатое к его краям — внутрь
                    Move(rect, new Vector4(wide ? inset.x : 0f, wide ? inset.y : 0f, tall ? inset.z : 0f, tall ? inset.w : 0f));
                }
            }
        }
    }
}
