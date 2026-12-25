using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Значок над постройкой «готово, забирай»: круглая табличка (Resources/UI/ReadyBadge) с иконкой предмета, лицом к камере.</summary>
    public class ReadyBadge : MonoBehaviour
    {
        private const string PlatePath = "UI/ReadyBadge";
        private const float Size = 1.5f;       // метров
        private const float IconShare = 0.56f; // доля таблички под иконку
        private const float IconRise = 0.08f;  // круг таблички выше её середины: снизу указка

        private SpriteRenderer icon;
        private Camera cam;
        private ItemData shown;

        public static ReadyBadge Create(Transform parent)
        {
            var go = new GameObject("ReadyMarker");
            go.transform.SetParent(parent, false);
            var badge = go.AddComponent<ReadyBadge>();
            var plate = go.AddComponent<SpriteRenderer>();
            plate.sprite = Resources.Load<Sprite>(PlatePath);
            plate.sortingOrder = 1;
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            badge.icon = iconGo.AddComponent<SpriteRenderer>();
            badge.icon.sortingOrder = 2;
            if (plate.sprite != null)
            {
                go.transform.localScale = Vector3.one * (Size / plate.sprite.bounds.size.y);
                iconGo.transform.localPosition = new Vector3(0f, plate.sprite.bounds.size.y * IconRise, -0.01f);
            }
            var tap = go.AddComponent<SphereCollider>(); // по значку тоже можно попасть пальцем
            tap.radius = 0.5f * (plate.sprite != null ? plate.sprite.bounds.size.y : 1f);
            return badge;
        }

        public void Show(ItemData item)
        {
            gameObject.SetActive(true);
            if (shown == item)
            {
                return;
            }
            shown = item;
            icon.sprite = item != null ? item.icon : null;
            if (icon.sprite != null)
            {
                Vector2 size = icon.sprite.bounds.size;
                float plate = Size / transform.localScale.x;
                icon.transform.localScale = Vector3.one * (plate * IconShare / Mathf.Max(size.x, size.y));
            }
        }

        private void LateUpdate()
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }
        }
    }
}
