using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Предмет на земле. Подбирается сам, когда герой подходит близко.
    /// Если рюкзак полон — остаётся лежать (или остаётся часть, что не влезла).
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

        public ItemData Item => item;
        public int Amount => amount;

        /// <summary>Выброшено героем: не подбирать, пока он не отойдёт.</summary>
        public void MarkDropped() => waitForLeave = true;

        public void Setup(ItemData newItem, int newAmount)
        {
            item = newItem;
            amount = newAmount;
            ApplyColor();
        }

        private void Start()
        {
            if (visual != null)
            {
                visualBasePosition = visual.localPosition;
            }
            phase = Random.value * Mathf.PI * 2f;
            ApplyColor();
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
                return;
            }

            int added = target.Add(item, amount);
            amount -= added;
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

        private void ApplyColor()
        {
            if (visual == null || item == null)
            {
                return;
            }
            var rend = visual.GetComponent<Renderer>();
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
