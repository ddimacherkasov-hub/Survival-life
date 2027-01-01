using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Что герой только что подобрал: строки «+3 Дерево» с картинкой справа от карты. Одинаковое складывается, через пару секунд
    /// гаснет. Крупная надпись по центру (<see cref="RaidNotice"/>) достаёт до строк — они на это время опускаются под неё. Показывает только находки (<see cref="Inventory.PickedUp"/>): вещи со сборов и разряженный магазин — нет.
    /// Ставит себя сам рядом с <see cref="AmmoHud"/>: пересоздавать сцены не нужно.
    /// </summary>
    public class PickupFeed : MonoBehaviour
    {
        private const int MaxRows = 6;
        private const int MaxRowsTouch = 4; // ниже — стик
        private const float ShowSeconds = 2.6f;
        private const float StorySeconds = 6f; // деталь радио легко проглядеть в бою
        private const float FadeSeconds = 0.35f;
        private const float RowHeight = 46f;
        private const float RowWidth = 372f;
        private const float NoticeGap = 10f;
        private const float DropSpeed = 420f;

        private static Color NoRoomColor => new Color(1f, 0.6f, 0.42f);
        private static Color StoryColor => new Color(1f, 0.86f, 0.42f);

        private class Row
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Icon;
            public Text Label;
            public ItemData Item; // пусто — строка дневника
            public int Count;
            public float HideAt;
            public float Bump;
        }

        private readonly List<Row> shown = new List<Row>(); // сверху вниз, новые — внизу
        private readonly Stack<Row> spare = new Stack<Row>();
        private Inventory inventory;
        private int maxRows = MaxRows;
        private RaidNotice notice;
        private float nextLook;
        private float drop; // на сколько лента сейчас опущена

        public static void Install(Transform canvas, PlayerShooter shooter)
        {
            if (canvas == null || shooter == null || canvas.Find("PickupFeed") != null ||
                !shooter.TryGetComponent(out Inventory inventory))
            {
                return;
            }
            var go = new GameObject("PickupFeed", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetAsFirstSibling(); // под окнами
            MenuUi.Rect(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(336f, -176f), new Vector2(RowWidth, RowHeight * MaxRows));
            var feed = go.AddComponent<PickupFeed>();
            feed.inventory = inventory;
            feed.maxRows = FindAnyObjectByType<TouchControlsVisibility>() != null ? MaxRowsTouch : MaxRows;
            inventory.PickedUp += feed.Show;
            inventory.NoRoom += feed.ShowNoRoom;
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.PickedUp -= Show;
                inventory.NoRoom -= ShowNoRoom;
            }
        }

        /// <summary>То же из любого места рейда; ленты на экране нет — ничего.</summary>
        public static void Tell(Sprite icon, string text)
        {
            var feed = FindAnyObjectByType<PickupFeed>();
            if (feed != null)
            {
                feed.Note(icon, text);
            }
        }

        /// <summary>Находка осталась лежать: карман или рюкзак полон. Рядом несколько таких — строка одна.</summary>
        private void ShowNoRoom(ItemData item)
        {
            string text = UiFormat.NoRoom(item, inventory.CountInPocket(item));
            Row old = shown.Find(r => r.Item == null && r.Label.text == text);
            if (old != null)
            {
                old.HideAt = Time.unscaledTime + ShowSeconds;
                return;
            }
            Note(item.icon, text);
            Row row = shown[shown.Count - 1];
            row.Label.color = NoRoomColor;
            row.HideAt = Time.unscaledTime + ShowSeconds;
        }

        /// <summary>Строка не о вещи: «В дневнике: Бронированный». Висит дольше находок, в бою её легко проглядеть.</summary>
        public void Note(Sprite icon, string text)
        {
            Row row = Add(null);
            row.Icon.sprite = icon;
            row.Icon.color = Color.white;
            row.Icon.enabled = true;
            row.Label.color = StoryColor;
            row.Label.text = text;
            row.Bump = 1f;
            row.HideAt = Time.unscaledTime + StorySeconds;
        }

        private Row Add(ItemData item)
        {
            if (shown.Count >= maxRows)
            {
                Hide(shown[0]);
            }
            Row row = spare.Count > 0 ? spare.Pop() : Create();
            row.Item = item;
            row.Count = 0;
            row.Rect.anchoredPosition = new Vector2(-30f, -shown.Count * RowHeight);
            row.Rect.gameObject.SetActive(true);
            shown.Add(row);
            return row;
        }

        private void Show(ItemData item, int count)
        {
            Row row = shown.Find(r => r.Item == item);
            if (row == null)
            {
                row = Add(item);
                ItemIcon.Set(row.Icon, item);
                row.Label.color = item.IsStory ? StoryColor : MenuUi.TextColor;
            }
            row.Count += count;
            row.Bump = 1f;
            row.HideAt = Time.unscaledTime + (item.IsStory ? StorySeconds : ShowSeconds);
            row.Label.text = Loc.Format("ui.raid.pickup", row.Count, Loc.Get(item.nameKey));

            LocationDatabase locations = GameSession.Instance.Locations;
            if (item.IsStory && locations != null)
            {
                foreach (LocationData location in locations.Locations)
                {
                    if (location != null && location.radioPartReward == item)
                    {
                        RaidNotice.Show(Loc.Get("ui.raid.pickup_radio"));
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                Row row = shown[i];
                float left = row.HideAt - Time.unscaledTime;
                if (left <= 0f)
                {
                    Hide(row);
                    continue;
                }
                row.Group.alpha = Mathf.Clamp01(left / FadeSeconds);
                row.Bump = Mathf.MoveTowards(row.Bump, 0f, dt * 5f);
                row.Rect.localScale = Vector3.one * (1f + 0.08f * row.Bump);
                row.Rect.anchoredPosition = Vector2.Lerp(row.Rect.anchoredPosition, new Vector2(0f, -i * RowHeight), 1f - Mathf.Exp(-14f * dt));
            }
        }

        /// <summary>Надпись рейда шире свободной середины и ложилась на верхние строки.</summary>
        private void LateUpdate()
        {
            if (notice == null && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.25f;
                notice = FindAnyObjectByType<RaidNotice>();
            }
            var rect = (RectTransform)transform;
            Vector2 home = rect.anchoredPosition + Vector2.up * drop; // вырез экрана мог сдвинуть ленту
            float need = 0f;
            if (notice != null && notice.Edges(out float left, out float bottom) && left < home.x + RowWidth)
            {
                need = Mathf.Max(0f, bottom + NoticeGap + home.y);
            }
            if (need > 0f && maxRows == MaxRowsTouch && shown.Count == maxRows)
            {
                Hide(shown[0]); // опущенная лента на строку короче: ниже стик
            }
            // Пустая лента встаёт на место сразу: новая строка появится уже там, где надо
            drop = shown.Count == 0 ? need : Mathf.MoveTowards(drop, need, DropSpeed * Time.unscaledDeltaTime);
            rect.anchoredPosition = home + Vector2.down * drop;
        }

        private void Hide(Row row)
        {
            shown.Remove(row);
            row.Item = null;
            row.Rect.gameObject.SetActive(false);
            spare.Push(row);
        }

        private Row Create()
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            var row = new Row
            {
                Rect = MenuUi.Rect(go, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(RowWidth, RowHeight)),
                Group = go.GetComponent<CanvasGroup>(),
            };
            row.Group.blocksRaycasts = false;
            row.Group.interactable = false;

            var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(go.transform, false);
            MenuUi.Rect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            row.Icon = icon.GetComponent<Image>();

            row.Label = MenuUi.Heading(go.transform, "Label", string.Empty, 28, TextAnchor.MiddleLeft,
                new Vector2(26f, 0f), new Vector2(RowWidth - 52f, RowHeight));
            row.Label.resizeTextForBestFit = true; // длинные названия ужимаются, а не лезут на героя
            row.Label.resizeTextMinSize = 15;
            row.Label.resizeTextMaxSize = 28;
            row.Label.verticalOverflow = VerticalWrapMode.Truncate;
            return row;
        }
    }
}
