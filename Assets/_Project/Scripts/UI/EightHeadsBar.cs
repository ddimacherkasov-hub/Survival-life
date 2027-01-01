using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Три шкалы под полоской Восьмого: головы и чем каждая бьёт. Готовит удар — её табличка мигает; выбита — серая, идёт отсчёт,
    /// сколько ей ещё висеть. Хор появляется вместе со второй частью боя. На самой полоске — засечки, где начинаются части. Ставит сам босс, в сцене её нет.
    /// </summary>
    public class EightHeadsBar : MonoBehaviour
    {
        private const float Width = 176f, Height = 34f, Gap = 10f, Top = -104f, NoticeTop = 178f;
        private static readonly string[] Keys = { "ui.boss.eight_front", "ui.boss.eight_left", "ui.boss.eight_right" };
        private static readonly Color[] Tints = { new Color(0.80f, 0.20f, 0.14f), new Color(0.34f, 0.60f, 0.14f), new Color(0.50f, 0.28f, 0.68f) };
        private static readonly Color Back = new Color(0.10f, 0.08f, 0.07f, 0.92f), Grey = new Color(0.34f, 0.32f, 0.30f), Bright = new Color(1f, 0.93f, 0.70f);

        private sealed class Row
        {
            public RectTransform root;
            public Image edge, fill;
            public Text label;
            public string shown;
        }

        private BossEight boss;
        private BossHealthBar bar;
        private RectTransform holder;
        private RaidNotice notice;
        private float nextLook;
        private readonly Row[] rows = new Row[3];

        public static void Attach(BossEight eight)
        {
            BossHealthBar found = FindAnyObjectByType<BossHealthBar>();
            if (found != null && !found.TryGetComponent(out EightHeadsBar _))
            {
                var own = found.gameObject.AddComponent<EightHeadsBar>();
                own.boss = eight;
                own.bar = found;
            }
        }

        private void Update()
        {
            if (boss == null || boss.IsDead)
            {
                if (holder != null)
                {
                    Destroy(holder.gameObject);
                }
                Destroy(this);
                return;
            }
            if (!bar.Shown || bar.Bar == null)
            {
                return;
            }
            if (holder == null)
            {
                Build();
            }
            int count = boss.IsEnraged ? 3 : 2;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].root.gameObject.SetActive(i < count);
                rows[i].root.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * (Width + Gap), 0f);
                Show(rows[i], i);
            }
        }

        /// <summary>Надписи по центру встают под шкалами, а не поверх них.</summary>
        private void LateUpdate()
        {
            if (holder == null)
            {
                return;
            }
            if (notice == null && Time.time >= nextLook)
            {
                nextLook = Time.time + 0.5f;
                notice = FindAnyObjectByType<RaidNotice>();
            }
            if (notice != null)
            {
                notice.KeepBelow(NoticeTop);
            }
        }

        private void OnDestroy()
        {
            if (notice != null)
            {
                notice.KeepBelow(0f);
            }
        }

        private void Show(Row row, int index)
        {
            BossEight.Head head = boss.HeadAt((EightHead)index);
            bool acting = boss.Acting == (EightHead)index;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
            row.fill.rectTransform.anchorMax = new Vector2(head.IsOut ? 1f - head.Rest / Mathf.Max(0.1f, head.RestSeconds) : head.Share, 1f);
            row.fill.color = head.IsOut ? Grey : acting ? Color.Lerp(Tints[index], Bright, 0.45f * pulse) : Tints[index];
            row.edge.color = acting ? Color.Lerp(Tints[index], Bright, pulse) : Back;
            string text = head.IsOut ? Loc.Format("ui.boss.eight_rest", Loc.Get(Keys[index]), Mathf.CeilToInt(head.Rest)) : Loc.Get(Keys[index]);
            if (row.shown != text)
            {
                row.shown = row.label.text = text;
            }
        }

        private void Build()
        {
            holder = Rect("EightHeads", bar.Bar);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 1f);
            holder.anchoredPosition = new Vector2(0f, Top);
            holder.sizeDelta = new Vector2((Width + Gap) * 3f, Height);
            Notch(boss.SecondPartAt);
            Notch(boss.ThirdPartAt);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = new Row { root = Rect("Head" + i, holder) };
                row.root.anchorMin = row.root.anchorMax = row.root.pivot = new Vector2(0.5f, 1f);
                row.root.sizeDelta = new Vector2(Width, Height);
                row.edge = Paint(row.root, Back);
                RectTransform inside = Rect("Inside", row.root);
                Fill(inside, 3f);
                Paint(inside, Back);
                RectTransform fill = Rect("Fill", inside);
                Fill(fill, 0f);
                row.fill = Paint(fill, Tints[i]);
                RectTransform text = Rect("Label", row.root);
                Fill(text, 2f);
                row.label = text.gameObject.AddComponent<Text>();
                row.label.font = UiSkin.Heavy;
                row.label.fontSize = 22;
                row.label.resizeTextForBestFit = true;
                row.label.resizeTextMinSize = 14;
                row.label.resizeTextMaxSize = 22;
                row.label.alignment = TextAnchor.MiddleCenter;
                row.label.color = Color.white;
                row.label.raycastTarget = false;
                UiText.Track(row.label);
                var shadow = text.gameObject.AddComponent<Outline>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
                rows[i] = row;
            }
        }

        /// <summary>Засечка на полоске здоровья: здесь бой изменится.</summary>
        private void Notch(float share)
        {
            if (share <= 0f || !(bar.Bar.Find("Background/Fill") is RectTransform fill))
            {
                return;
            }
            RectTransform notch = Rect("Notch", fill);
            notch.anchorMin = new Vector2(share, 0f);
            notch.anchorMax = new Vector2(share, 1f);
            notch.sizeDelta = new Vector2(5f, 0f);
            Paint(notch, new Color(0.06f, 0.04f, 0.03f, 0.9f));
        }

        private static RectTransform Rect(string id, Transform parent)
        {
            var rect = (RectTransform)new GameObject(id, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Fill(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        private static Image Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
