using System.Collections.Generic;
using System.Text.RegularExpressions;
using SurvivalLife.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Размер текста» из настроек: увеличивает надпись настолько, насколько ей хватает места, и не больше выбранного.
    /// На обычном размере ничего не меняет. Окна по-прежнему сами задают текст и кегль — увеличение накладывается поверх,
    /// мелкие строки в тегах &lt;size&gt; растут вместе с основным текстом. Ставит <see cref="UiSkin"/>;
    /// надписи, созданные кодом позже, — через <see cref="Track"/>.
    /// </summary>
    [AutoStaticsCleanup]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Text))]
    public partial class UiText : MonoBehaviour
    {
        private const float Step = 0.05f;
        private const string SizeTag = "<size=";

        private static readonly List<UiText> queue = new List<UiText>();
        private static bool busy;

        // Сохраняются, чтобы копия строки-шаблона помнила свой настоящий кегль, а не увеличенный
        [SerializeField, HideInInspector] private bool scaled;
        [SerializeField, HideInInspector] private bool bestFit;
        [SerializeField, HideInInspector] private int baseSize;
        [SerializeField, HideInInspector] private int shownSize;
        [SerializeField, HideInInspector] private string baseText;
        [SerializeField, HideInInspector] private string shownText;

        private Text text;
        private bool queued;
        private Vector2 lastRoom;

        public static void Track(Text label)
        {
            if (label != null && label.GetComponent<UiText>() == null)
            {
                label.gameObject.AddComponent<UiText>();
            }
        }

        /// <summary>Кегль, заданный окном, без увеличения из настроек.</summary>
        public static int BaseSize(Text label)
        {
            return label.TryGetComponent(out UiText own) && own.scaled && !own.bestFit && label.fontSize == own.shownSize
                ? own.baseSize
                : label.fontSize;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Canvas.preWillRenderCanvases -= Flush;
            Canvas.preWillRenderCanvases += Flush;
            GameSettings.Changed -= OnSettings;
            GameSettings.Changed += OnSettings;
        }

        private static void OnSettings()
        {
            foreach (UiText label in FindObjectsByType<UiText>())
            {
                label.Enqueue();
            }
        }

        private static void Flush()
        {
            if (queue.Count == 0)
            {
                return;
            }
            busy = true;
            int again = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                UiText label = queue[i];
                if (label == null)
                {
                    continue;
                }
                label.queued = label.isActiveAndEnabled && label.Fit();
                if (label.queued)
                {
                    queue[again++] = label;
                }
            }
            queue.RemoveRange(again, queue.Count - again);
            busy = false;
        }

        private void OnEnable()
        {
            text = GetComponent<Text>();
            text.RegisterDirtyVerticesCallback(Enqueue);
            Enqueue();
        }

        private void OnDisable()
        {
            text.UnregisterDirtyVerticesCallback(Enqueue);
        }

        private void OnRectTransformDimensionsChange() => Enqueue();

        private void Enqueue()
        {
            if (queued || busy || text == null || !scaled && GameSettings.TextScale <= 1f)
            {
                return;
            }
            queued = true;
            queue.Add(this);
        }

        // ---------- Подбор ----------

        private int Size
        {
            get => bestFit ? text.resizeTextMaxSize : text.fontSize;
            set
            {
                if (bestFit)
                {
                    text.resizeTextMaxSize = value;
                }
                else
                {
                    text.fontSize = value;
                }
            }
        }

        /// <summary>Подобрать кегль. true — место с прошлого раза изменилось, проверить ещё раз в следующем кадре:
        /// раскладка окна считается после нас, а о новой ширине кнопки надпись с постоянной рамкой не узнает.</summary>
        private bool Fit()
        {
            // Окно поменяло текст или кегль после нас — это новые исходные значения
            if (bestFit != text.resizeTextForBestFit)
            {
                scaled = false;
                bestFit = text.resizeTextForBestFit;
            }
            if (!scaled || Size != shownSize)
            {
                baseSize = Size;
            }
            if (!scaled || text.text != shownText)
            {
                baseText = text.text;
            }

            float scale = GameSettings.TextScale;
            if (scale > 1f && !bestFit)
            {
                scale = Largest(scale); // «подгонку» Unity ограничивает рамкой сама
            }
            Size = shownSize = Mathf.RoundToInt(baseSize * scale);
            text.text = shownText = WithTags(baseText, bestFit ? 1f : scale);
            scaled = GameSettings.TextScale > 1f;

            Vector2 room = Room();
            bool changed = scaled && room != lastRoom;
            lastRoom = room;
            return changed;
        }

        private Vector2 Room()
        {
            Vector2 room = text.rectTransform.rect.size;
            if (transform.parent is RectTransform parent && parent.GetComponent<Button>() != null)
            {
                // На кнопке буквы не должны упираться в заклёпки и край; сама надпись бывает шире кнопки
                room = Vector2.Min(room, parent.rect.size) - new Vector2(28f, 10f);
            }
            return room;
        }

        private float Largest(float wanted)
        {
            Vector2 room = Room();
            if (string.IsNullOrEmpty(baseText) || room.x < 1f)
            {
                return 1f; // пусто или раскладка ещё не посчитана — позовут снова
            }
            bool wrap = text.horizontalOverflow == HorizontalWrapMode.Wrap;
            bool wideFree = Grows(transform, 0);
            bool tallFree = Grows(transform, 1);
            float frame = text.rectTransform.rect.width; // строки переносятся по рамке надписи, а не по кнопке
            // Одна строка остаётся одной строкой; абзац переносится, но слова не рвутся
            bool oneLine = wrap && !tallFree && Width(baseText, 1f) <= frame;
            string measured = wrap && !oneLine ? baseText.Replace(' ', '\n') : baseText;
            // Запас: строку, которой не хватило доли пикселя, Unity переносит, а не влезшую по высоте — прячет целиком
            float maxWidth = Mathf.Max(wrap ? room.x * 0.98f : room.x, Width(measured, 1f));
            float maxHeight = text.verticalOverflow == VerticalWrapMode.Truncate
                ? room.y * 0.95f - 1f
                : Mathf.Max(room.y, Height(frame, 1f));
            for (float scale = wanted; scale > 1f + Step * 0.5f; scale -= Step)
            {
                if ((wideFree || Width(measured, scale) <= maxWidth) && (tallFree || Height(frame, scale) <= maxHeight))
                {
                    return scale;
                }
            }
            return 1f;
        }

        private float Width(string value, float scale) => Measure(value, Vector2.zero, scale, true);

        private float Height(float width, float scale) => Measure(baseText, new Vector2(width, 0f), scale, false);

        private float Measure(string value, Vector2 extents, float scale, bool width)
        {
            TextGenerationSettings settings = text.GetGenerationSettings(extents);
            settings.fontSize = Mathf.RoundToInt(baseSize * scale);
            value = WithTags(value, scale);
            TextGenerator generator = text.cachedTextGeneratorForLayout;
            return (width ? generator.GetPreferredWidth(value, settings) : generator.GetPreferredHeight(value, settings)) / text.pixelsPerUnit;
        }

        /// <summary>Место под надпись растёт вместе с ней: размер по содержимому у неё самой или у окна над ней.</summary>
        private static bool Grows(Transform t, int axis)
        {
            while (t != null)
            {
                if (t.TryGetComponent(out ContentSizeFitter fitter) && fitter.enabled &&
                    (axis == 0 ? fitter.horizontalFit : fitter.verticalFit) != ContentSizeFitter.FitMode.Unconstrained)
                {
                    return true;
                }
                if (t.TryGetComponent(out LayoutElement element) &&
                    (element.ignoreLayout || (axis == 0 ? element.preferredWidth : element.preferredHeight) >= 0f))
                {
                    return false;
                }
                t = t.parent;
                if (t == null || !t.TryGetComponent(out HorizontalOrVerticalLayoutGroup group) || !group.enabled ||
                    !(axis == 0 ? group.childControlWidth : group.childControlHeight))
                {
                    return false;
                }
            }
            return false;
        }

        private static string WithTags(string value, float scale)
        {
            if (scale <= 1f || value == null || !value.Contains(SizeTag))
            {
                return value;
            }
            return Regex.Replace(value, "<size=(\\d+)>", m => SizeTag + Mathf.RoundToInt(int.Parse(m.Groups[1].Value) * scale) + ">");
        }
    }
}
