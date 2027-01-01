using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Список под заголовком склада или итогов рейда. Заголовок и кнопка остаются на месте.</summary>
    internal sealed class ItemListView
    {
        private readonly Text heading;
        private readonly ScrollRect scroll;
        private readonly float contentWidth;
        private readonly LayoutElement layout;
        private readonly List<(Text label, Image icon)> rows = new List<(Text, Image)>();
        private int used;
        private float height;

        public ItemListView(Text heading)
        {
            this.heading = heading;
            var panel = (RectTransform)heading.transform.parent;
            contentWidth = panel.rect.width - panel.GetComponent<VerticalLayoutGroup>().padding.horizontal;
            var view = new GameObject("ItemList", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
            view.transform.SetParent(heading.transform.parent, false);
            view.transform.SetSiblingIndex(heading.transform.GetSiblingIndex() + 1);
            view.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            layout = view.GetComponent<LayoutElement>();
            scroll = view.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            var content = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(view.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            scroll.content = content;
        }

        public void Begin()
        {
            used = 0;
            height = 0f;
        }

        public void AddItems(IEnumerable<ItemStack> items)
        {
            int start = used;
            foreach (ItemStack stack in items)
            {
                if (stack != null && !stack.IsEmpty)
                {
                    AddRow(UiFormat.ItemName(stack.item) + "  ×" + stack.count, stack.item);
                }
            }
            if (used == start)
            {
                AddRow(Loc.Get("ui.base.nothing"));
            }
        }

        public void AddRow(string text, ItemData item = null)
        {
            if (used == rows.Count)
            {
                var label = new GameObject("Row", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(scroll.content, false);
                label.font = heading.font;
                label.raycastTarget = false;
                UiText.Track(label);
                label.rectTransform.anchorMin = new Vector2(0f, 1f);
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.pivot = new Vector2(0f, 1f);
                var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(label.transform, false);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.sizeDelta = Vector2.one * 46f;
                icon.rectTransform.anchoredPosition = Vector2.left * 33f;
                rows.Add((label, icon));
            }

            var row = rows[used++];
            row.label.gameObject.SetActive(true);
            ItemIcon.Set(row.icon, item);
            WeaponCardButton.On(row.label, item); // нажал на вещь — карточка: что это и на что идёт
            row.label.text = text;
            row.label.fontSize = 26;
            row.label.color = item == null ? heading.color : Color.white;
            row.label.alignment = TextAnchor.MiddleLeft;
            float inset = item == null ? 0f : 58f;
            // Окно может быть скрыто, поэтому ширину берём у панели до прохода автолейаута.
            var settings = row.label.GetGenerationSettings(new Vector2(contentWidth - inset, 0f));
            float lines = row.label.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / row.label.pixelsPerUnit;
            float h = Mathf.Max(52f, Mathf.Ceil(lines) + 10f);
            row.label.rectTransform.sizeDelta = new Vector2(-inset, h);
            row.label.rectTransform.anchoredPosition = new Vector2(inset, -height);
            height += h;
        }

        public void End()
        {
            for (int i = used; i < rows.Count; i++)
            {
                rows[i].label.gameObject.SetActive(false);
            }
            scroll.content.sizeDelta = new Vector2(0f, height);
            layout.preferredHeight = Mathf.Min(560f, height);
            scroll.vertical = height > layout.preferredHeight;
            if (!scroll.vertical)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            scroll.gameObject.SetActive(used > 0);
        }
    }
}
