using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    internal static class ItemIcon
    {
        public static void Set(Image image, ItemData item)
        {
            image.raycastTarget = false;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.sprite = item != null ? item.icon : null;
            image.enabled = item != null;
            Color tint = item != null && image.sprite == null ? item.prototypeColor : Color.white;
            tint.a = 1f;
            image.color = tint;
        }

        // Шаблоны строк уже есть в сценах. Резервируем место слева один раз при первом заполнении.
        public static void Beside(Text label, ItemData item, float size)
        {
            if (label == null)
            {
                return;
            }
            Transform child = label.transform.Find("ItemIcon");
            if (child == null)
            {
                float inset = size + 8f;
                label.rectTransform.offsetMin += Vector2.right * inset;
                label.resizeTextMaxSize = UiText.BaseSize(label);
                label.resizeTextMinSize = Mathf.Max(12, label.resizeTextMaxSize - 5);
                label.resizeTextForBestFit = true;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                var rect = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                rect.SetParent(label.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = Vector2.left * inset;
                rect.sizeDelta = Vector2.one * size;
                child = rect;
            }
            Set(child.GetComponent<Image>(), item);
        }
    }
}
