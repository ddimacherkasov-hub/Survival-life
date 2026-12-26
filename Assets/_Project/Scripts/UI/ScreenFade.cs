using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Экран темнеет и светлеет: за темнотой меняется то, чего игрок видеть не должен.</summary>
    public class ScreenFade : MonoBehaviour
    {
        private Image image;

        /// <summary>Прозрачная занавеска поверх всего, кроме паузы.</summary>
        public static ScreenFade Create()
        {
            var go = new GameObject("ScreenFade", typeof(Canvas), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;
            var fade = go.AddComponent<ScreenFade>();
            var curtain = new GameObject("Curtain", typeof(RectTransform), typeof(Image));
            curtain.transform.SetParent(go.transform, false);
            var rect = (RectTransform)curtain.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            fade.image = curtain.GetComponent<Image>();
            fade.Set(0f);
            return fade;
        }

        /// <summary>Довести темноту до alpha (0 — видно всё, 1 — черно) за столько секунд.</summary>
        public IEnumerator To(float alpha, float seconds)
        {
            float from = image.color.a;
            for (float t = 0f; t < seconds; t += Mathf.Min(Time.deltaTime, 0.05f))
            {
                Set(Mathf.Lerp(from, alpha, t / seconds));
                yield return null;
            }
            Set(alpha);
        }

        private void Set(float alpha)
        {
            image.color = new Color(0.01f, 0.012f, 0.02f, alpha);
            image.raycastTarget = alpha > 0.5f;
        }
    }
}
