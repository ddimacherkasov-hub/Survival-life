using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Реплики над головами (выжившие болтают, бормочут во сне): облачко на экране следует за точкой в мире,
    /// прячется, если точка за кадром. Сами тексты выбирает CampLife.
    /// </summary>
    public class SpeechBubbles : MonoBehaviour
    {
        [Tooltip("Неактивный образец облачка: Image, ребёнок Text")]
        [SerializeField] private RectTransform bubbleTemplate;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.4f, 0f);
        [SerializeField] private float maxWidth = 420f;
        [Tooltip("Поля облачка вокруг текста (по ширине и высоте вместе)")]
        [SerializeField] private Vector2 padding = new Vector2(28f, 18f);

        private class Bubble
        {
            public RectTransform Rect;
            public Text Text;
            public Transform Target;
            public float HideAt;
        }

        private readonly List<Bubble> bubbles = new List<Bubble>();
        private RectTransform area;
        private Camera cam;

        /// <summary>Сколько облачков сейчас видно (для тестов и отладки).</summary>
        public int ActiveCount
        {
            get
            {
                int count = 0;
                foreach (Bubble bubble in bubbles)
                {
                    if (bubble.Target != null && bubble.Rect.gameObject.activeSelf)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Тексты видимых облачков (для тестов).</summary>
        public List<string> ActiveTexts()
        {
            var result = new List<string>();
            foreach (Bubble bubble in bubbles)
            {
                if (bubble.Target != null && bubble.Rect.gameObject.activeSelf)
                {
                    result.Add(bubble.Text.text);
                }
            }
            return result;
        }

        private void Awake()
        {
            if (bubbleTemplate != null)
            {
                bubbleTemplate.gameObject.SetActive(false);
                area = bubbleTemplate.parent as RectTransform;
            }
        }

        /// <summary>Показать реплику над target на seconds секунд (у одного target — одно облачко).</summary>
        public void Say(Transform target, string text, float seconds)
        {
            if (bubbleTemplate == null || target == null)
            {
                return;
            }
            Bubble bubble = bubbles.Find(b => b.Target == target) ?? bubbles.Find(b => b.Target == null);
            if (bubble == null)
            {
                RectTransform rect = Instantiate(bubbleTemplate, bubbleTemplate.parent);
                rect.name = "Bubble_" + bubbles.Count;
                bubble = new Bubble { Rect = rect, Text = rect.GetComponentInChildren<Text>() };
                bubbles.Add(bubble);
            }
            bubble.Target = target;
            bubble.HideAt = Time.time + seconds;
            bubble.Text.text = text;
            // Ширина по тексту, но не больше maxWidth (дальше — перенос), высота — по строкам
            bubble.Text.verticalOverflow = VerticalWrapMode.Overflow;
            float width = Mathf.Min(maxWidth, bubble.Text.preferredWidth + padding.x);
            TextGenerator generator = bubble.Text.cachedTextGeneratorForLayout;
            TextGenerationSettings settings = bubble.Text.GetGenerationSettings(new Vector2(width - padding.x, 0f));
            float scale = bubble.Text.pixelsPerUnit > 0f ? bubble.Text.pixelsPerUnit : 1f;
            float height = generator.GetPreferredHeight(text, settings) / scale + padding.y;
            bubble.Rect.sizeDelta = new Vector2(width, height);
            Position(bubble);
        }

        public void HideAll()
        {
            foreach (Bubble bubble in bubbles)
            {
                bubble.Target = null;
                bubble.Rect.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            foreach (Bubble bubble in bubbles)
            {
                if (bubble.Target == null)
                {
                    continue;
                }
                if (Time.time >= bubble.HideAt || !bubble.Target.gameObject.activeInHierarchy)
                {
                    bubble.Target = null;
                    bubble.Rect.gameObject.SetActive(false);
                    continue;
                }
                Position(bubble);
            }
            Separate();
        }

        /// <summary>Облачка, наехавшие друг на друга (соседи по кроватям), — сдвигаем выше.</summary>
        private void Separate()
        {
            for (int i = 0; i < bubbles.Count; i++)
            {
                RectTransform a = bubbles[i].Rect;
                if (bubbles[i].Target == null || !a.gameObject.activeSelf)
                {
                    continue;
                }
                for (int j = 0; j < i; j++)
                {
                    RectTransform b = bubbles[j].Rect;
                    if (bubbles[j].Target == null || !b.gameObject.activeSelf)
                    {
                        continue;
                    }
                    bool overlapX = Mathf.Abs(a.anchoredPosition.x - b.anchoredPosition.x) < (a.sizeDelta.x + b.sizeDelta.x) * 0.5f;
                    float bottomA = a.anchoredPosition.y;
                    float bottomB = b.anchoredPosition.y;
                    bool overlapY = bottomA < bottomB + b.sizeDelta.y && bottomB < bottomA + a.sizeDelta.y;
                    if (overlapX && overlapY)
                    {
                        a.anchoredPosition = new Vector2(a.anchoredPosition.x, bottomB + b.sizeDelta.y + 6f);
                    }
                }
            }
        }

        private void Position(Bubble bubble)
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam == null || area == null)
            {
                return;
            }
            Vector3 screen = cam.WorldToScreenPoint(bubble.Target.position + worldOffset);
            bool visible = screen.z > 0f && screen.x >= 0f && screen.x <= cam.pixelWidth && screen.y >= 0f && screen.y <= cam.pixelHeight;
            bubble.Rect.gameObject.SetActive(visible);
            Canvas canvas = area.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, uiCamera, out Vector2 local))
            {
                bubble.Rect.anchoredPosition = local;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(RectTransform template)
        {
            bubbleTemplate = template;
        }
#endif
    }
}
