using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Короткая надпись сверху по центру в рейде («Найден ключ от тайника», «Замок сорван взрывом!»).
    /// Создаёт себя сама при первом вызове <see cref="Show"/> — в генератор сцены добавлять не нужно.
    /// </summary>
    public class RaidNotice : MonoBehaviour
    {
        private const float ShowSeconds = 3.5f;
        private const float FadeSeconds = 0.5f;
        private const float HomeTop = 150f;
        private const float OpeningSeconds = 4.5f;
        private const float Width = 1200f;
        private const float SideRoom = 324f; // слева мини-карта: на узком экране длинная надпись переносится, а не ложится на неё

        private Text label;
        private float hideAt;
        private float openingUntil;
        private readonly System.Collections.Generic.HashSet<string> told = new System.Collections.Generic.HashSet<string>(); // что уже объяснили в этом рейде

        /// <summary>Показать надпись (уже переведённый текст: Loc.Get).</summary>
        public static void Show(string message, float seconds = ShowSeconds)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }
            RaidNotice notice = FindAnyObjectByType<RaidNotice>(FindObjectsInactive.Include);
            if (notice == null)
            {
                notice = Create();
            }
            notice.label.text = message;
            notice.hideAt = Time.unscaledTime + seconds;
            notice.gameObject.SetActive(true);
        }

        /// <summary>Первая надпись рейда: погода и уровень опасности. Подсказки у входа ждут, пока её прочтут (<see cref="IsOpening"/>).</summary>
        public static void ShowOpening(string message, float seconds)
        {
            Show(message, seconds);
            RaidNotice notice = string.IsNullOrEmpty(message) ? null : FindAnyObjectByType<RaidNotice>(FindObjectsInactive.Include);
            if (notice != null)
            {
                notice.openingUntil = Time.unscaledTime + Mathf.Min(seconds, OpeningSeconds);
            }
        }

        /// <summary>Ещё читают первую надпись рейда.</summary>
        public static bool IsOpening
        {
            get
            {
                RaidNotice notice = FindAnyObjectByType<RaidNotice>();
                return notice != null && Time.unscaledTime < notice.openingUntil;
            }
        }

        /// <summary>
        /// Объяснить новое новичку: раз за рейд и только в первых двух рейдах, где это встретилось (счётчик <c>raid_tip:id</c>, ключ не менять).
        /// </summary>
        public static void ShowOnce(string id, string message, float seconds)
        {
            var session = Save.GameSession.Instance;
            string stat = "raid_tip:" + id;
            RaidNotice notice = FindAnyObjectByType<RaidNotice>(FindObjectsInactive.Include);
            if (session == null || session.GetStat(stat) >= 2 || (notice != null && !notice.told.Add(id)))
            {
                return;
            }
            Show(message, seconds);
            if (notice == null)
            {
                FindAnyObjectByType<RaidNotice>(FindObjectsInactive.Include).told.Add(id);
            }
            session.AddStat(stat);
        }

        /// <summary>Уступить место табличке обучения: не выше этого отступа от верха (0 — обычное место).</summary>
        public void KeepBelow(float top) => label.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Max(HomeTop, top));

        /// <summary>Лежит ли на надписи прямоугольник (середина и половины сторон, экранные пиксели) — для стрелки выхода.</summary>
        public bool Covers(Vector2 middle, Vector2 half)
        {
            if (!isActiveAndEnabled)
            {
                return false;
            }
            RectTransform rect = label.rectTransform;
            Vector2 at = rect.TransformPoint(rect.rect.center); // холст поверх экрана: сразу в пикселях
            Vector2 size = (Letters * 0.5f + Vector2.one * 8f) * rect.lossyScale.x;
            return Mathf.Abs(middle.x - at.x) < half.x + size.x && Mathf.Abs(middle.y - at.y) < half.y + size.y;
        }

        /// <summary>Сколько места занимают сами буквы, в единицах холста.</summary>
        private Vector2 Letters => new Vector2(Mathf.Min(label.preferredWidth, label.rectTransform.rect.width), label.preferredHeight);

        /// <summary>
        /// Где кончаются буквы: левый край и низ, в единицах холста от левого верхнего угла. false — надписи сейчас нет.
        /// </summary>
        public bool Edges(out float left, out float bottom)
        {
            left = bottom = 0f;
            if (!isActiveAndEnabled)
            {
                return false;
            }
            RectTransform rect = label.rectTransform;
            Vector2 letters = Letters;
            left = (((RectTransform)transform).rect.width - letters.x) * 0.5f;
            bottom = -rect.anchoredPosition.y + (rect.rect.height + letters.y) * 0.5f; // текст по середине рамки, две строки выходят за неё
            return true;
        }

        private static RaidNotice Create()
        {
            var canvasGo = new GameObject("RaidNotice", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            textGo.transform.SetParent(canvasGo.transform, false);
            var rect = textGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -HomeTop);
            rect.sizeDelta = new Vector2(Width, 60f);
            var text = textGo.GetComponent<Text>();
            text.font = UiSkin.Heavy;
            text.fontSize = 36;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, 0.9f, 0.55f);
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow; // длинная надпись — в две строки, без обрезки
            UiText.Track(text);
            var outline = textGo.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);

            var notice = canvasGo.AddComponent<RaidNotice>();
            notice.label = text;
            return notice;
        }

        private void Update()
        {
            float left = hideAt - Time.unscaledTime;
            if (left <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            Color c = label.color;
            c.a = Mathf.Clamp01(left / FadeSeconds);
            label.color = c;
        }

        private void LateUpdate()
        {
            RectTransform rect = label.rectTransform;
            float width = Mathf.Min(Width, ((RectTransform)transform).rect.width - SideRoom * 2f);
            if (!Mathf.Approximately(rect.sizeDelta.x, width))
            {
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
        }
    }
}
