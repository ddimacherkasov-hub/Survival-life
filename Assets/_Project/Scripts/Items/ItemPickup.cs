using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Предмет на земле. Подбирается сам, когда герой подходит близко.
    /// Если рюкзак полон — остаётся лежать (или остаётся часть, что не влезла). Сюжетные вещи берутся всегда.
    /// </summary>
    public class ItemPickup : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private ItemData item;
        [SerializeField] private int amount = 1;
        [SerializeField] private float pickupRadius = 1.3f;

        [Header("Анимация")]
        [SerializeField] private Transform visual;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobSpeed = 2.5f;
        [SerializeField] private float spinSpeed = 90f;

        private Inventory target;
        private Vector3 visualBasePosition;
        private float phase;
        private bool waitForLeave;
        private bool toldNoRoom;
        private ItemData shownItem;
        private GameObject model;

        public ItemData Item => item;
        public int Amount => amount;

        /// <summary>Выброшено героем: не подбирать, пока он не отойдёт.</summary>
        public void MarkDropped() => waitForLeave = true;

        public void Setup(ItemData newItem, int newAmount)
        {
            item = newItem;
            amount = newAmount;
            ApplyLook();
        }

        private void Start()
        {
            if (visual != null)
            {
                visualBasePosition = visual.localPosition;
            }
            phase = Random.value * Mathf.PI * 2f;
            ApplyLook();
            FindTarget();
        }

        private void Update()
        {
            Animate();

            if (item == null || amount <= 0)
            {
                Destroy(gameObject);
                return;
            }

            if (target == null)
            {
                FindTarget();
                return;
            }

            Vector3 offset = target.transform.position - transform.position;
            offset.y = 0f;
            if (waitForLeave)
            {
                if (offset.sqrMagnitude > pickupRadius * pickupRadius * 4f)
                {
                    waitForLeave = false;
                }
                return;
            }
            if (offset.sqrMagnitude > pickupRadius * pickupRadius)
            {
                toldNoRoom &= offset.sqrMagnitude < pickupRadius * pickupRadius * 4f; // отошёл — в следующий раз скажем снова
                return;
            }

            int added = target.PickUp(item, amount);
            amount -= added;
            if (amount > 0 && !toldNoRoom)
            {
                toldNoRoom = true;
                target.TellNoRoom(item);
            }
            if (amount <= 0)
            {
                Destroy(gameObject);
            }
        }

        private void FindTarget()
        {
            GameObject player = GameObject.FindWithTag("Player");
            target = player != null ? player.GetComponent<Inventory>() : null;
        }

        private void Animate()
        {
            if (visual == null)
            {
                return;
            }
            visual.localPosition = visualBasePosition +
                                   Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
            visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        }

        /// <summary>Модель предмета вместо кубика. Нет модели — кубик цвета предмета.</summary>
        private void ApplyLook()
        {
            if (visual == null || item == null || shownItem == item)
            {
                return;
            }
            shownItem = item;
            if (model != null)
            {
                Destroy(model);
            }
            var rend = visual.GetComponent<Renderer>();
            if (item.pickupModel != null)
            {
                if (rend != null)
                {
                    rend.enabled = false;
                }
                visual.localScale = Vector3.one;
                model = Instantiate(item.pickupModel, visual, false);
                return;
            }
            if (rend == null)
            {
                return;
            }
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, item.prototypeColor);
            rend.SetPropertyBlock(block);
        }
    }
}
