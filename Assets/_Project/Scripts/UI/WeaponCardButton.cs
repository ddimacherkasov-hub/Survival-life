using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Нажатие на строку с вещью (название или значок) открывает её карточку: оружие — <see cref="WeaponCard"/>, остальное —
    /// <see cref="ItemCard"/>. Для окон базы: склад, сборы и Мастерская. Ставится один раз на текст строки, вещь в строке меняется.
    /// </summary>
    public class WeaponCardButton : MonoBehaviour, IPointerClickHandler
    {
        private ItemData item;
        private ItemData compareFirst;
        private GameObject badge;

        public static void On(Text row, ItemData item, ItemData compareFirst = null)
        {
            if (row == null || !row.TryGetComponent(out WeaponCardButton button))
            {
                if (row == null || !Has(item))
                {
                    return;
                }
                button = row.gameObject.AddComponent<WeaponCardButton>();
                button.badge = Badge(row.transform.Find("ItemIcon"));
            }
            button.item = item;
            button.compareFirst = compareFirst;
            bool has = Has(item);
            row.raycastTarget = has;
            if (button.badge != null)
            {
                button.badge.SetActive(has);
            }
            Transform icon = row.transform.Find("ItemIcon");
            if (icon != null)
            {
                icon.GetComponent<Image>().raycastTarget = has; // нажатие по значку поднимается сюда же
            }
        }

        /// <summary>Жёлтый «i» в углу значка: видно, что на него можно нажать.</summary>
        private static GameObject Badge(Transform icon)
        {
            if (icon == null)
            {
                return null;
            }
            var go = new GameObject("InfoBadge", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(icon, false);
            MenuUi.Rect(go, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(6f, -5f), new Vector2(20f, 20f));
            var back = go.GetComponent<Image>();
            back.color = new Color(0.72f, 0.56f, 0.16f);
            back.raycastTarget = false;
            MenuUi.Label(go.transform, "Text", "i", 18, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(20f, 22f), Color.black);
            return go;
        }

        private static bool Has(ItemData item) => WeaponCard.Has(item) || ItemCard.Has(item);

        public void OnPointerClick(PointerEventData eventData) => Open(item, compareFirst);

        /// <summary>Открыть карточку на базе: сравнение с прошлым уровнем, потом со стволами героя и пистолетом.</summary>
        public static void Open(ItemData item, ItemData compareFirst = null)
        {
            var card = FindAnyObjectByType<WeaponCard>();
            if (card == null || !WeaponCard.Has(item))
            {
                ItemCard.Open(item);
                return;
            }
            GameSession session = GameSession.Instance;
            var others = new List<ItemData> { compareFirst };
            HashSet<ItemData> held = session.GetPackUse().OnHero;
            foreach (ItemData other in session.Items.Items)
            {
                if (held.Contains(other))
                {
                    others.Add(other);
                }
            }
            others.Add(session.Items.GetById(Inventory.StarterWeaponId));
            card.Show(item, others, true);
        }
    }
}
