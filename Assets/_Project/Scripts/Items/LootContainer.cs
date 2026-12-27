using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Ящик/шкаф, который можно обыскать (герой стоит рядом <see cref="SearchTime"/> секунд — см. LootSearcher).
    /// Добыча кладётся прямо в рюкзак; что не влезло — падает рядом на землю.
    /// Открытие немного шумит — зомби поблизости могут услышать.
    /// </summary>
    public class LootContainer : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private LootTable lootTable;
        [SerializeField] private float searchTime = 2f;
        [SerializeField] private ItemPickup pickupPrefab;
        [SerializeField] private float openNoiseRadius = 5f;
        [SerializeField] private Color searchedColor = new Color(0.32f, 0.27f, 0.22f);
        [Tooltip("Модель, которая темнеет после обыска, если она стоит отдельно от контейнера (верстаки)")]
        [SerializeField] private GameObject separateVisual;
        [Tooltip("Вид после обыска (открытый ящик): включается вместо separateVisual, цвет тогда не меняется")]
        [SerializeField] private GameObject searchedVisual;

        public bool IsSearched { get; private set; }

        private bool filled;

        /// <summary>Ящик вот-вот откроют: последний момент положить в него своё (<see cref="Fill"/>).</summary>
        public event System.Action<LootContainer> Opening;

        /// <summary>Ящик открыт (обыскан).</summary>
        public event System.Action<LootContainer> Opened;

        private readonly System.Collections.Generic.List<ItemStack> extraItems = new System.Collections.Generic.List<ItemStack>();

        /// <summary>Положить в ящик конкретные вещи сверх таблицы лута (склад украденного у рейдеров).</summary>
        public void AddExtra(ItemData item, int count)
        {
            if (item != null && count > 0)
            {
                extraItems.Add(new ItemStack(item, count));
            }
        }

        /// <summary>Ровно эти вещи вместо случайной добычи (первый рейд на ферму).</summary>
        public void Fill(System.Collections.Generic.IEnumerable<ItemStack> items)
        {
            filled = true;
            foreach (ItemStack stack in items)
            {
                AddExtra(stack.item, stack.count);
            }
        }

        public float SearchTime => searchTime;

        /// <summary>Коллайдер самого ящика или его модели, если она стоит отдельно.</summary>
        public bool IsPartOf(Transform part) => part.IsChildOf(transform) ||
            (separateVisual != null && part.IsChildOf(separateVisual.transform)) ||
            (searchedVisual != null && part.IsChildOf(searchedVisual.transform));

        public void Open(Inventory inventory)
        {
            if (IsSearched)
            {
                return;
            }
            IsSearched = true;
            Opening?.Invoke(this);

            if (lootTable != null && !filled)
            {
                var rolled = new System.Collections.Generic.List<ItemStack>(lootTable.Roll());

                // Удача (навык) и ночь: шанс на лишний предмет
                var skills = inventory != null ? inventory.GetComponent<SurvivalLife.Player.PlayerSkills>() : null;
                float luck = (skills != null ? skills.LuckChance : 0f) + RaidConditions.ExtraLoot; // ночью ящики богаче
                if (luck > 0f && Random.value < luck)
                {
                    foreach (ItemStack extra in lootTable.Roll())
                    {
                        rolled.Add(extra);
                        break;
                    }
                }

                foreach (ItemStack stack in rolled)
                {
                    int added = inventory != null ? inventory.PickUp(stack.item, stack.count) : 0;
                    int leftover = stack.count - added;
                    if (leftover > 0)
                    {
                        DropNearby(stack.item, leftover);
                    }
                }
            }

            foreach (ItemStack extra in extraItems)
            {
                int added = inventory != null ? inventory.PickUp(extra.item, extra.count) : 0;
                if (extra.count - added > 0)
                {
                    DropNearby(extra.item, extra.count - added);
                }
            }
            extraItems.Clear();

            MarkSearched();
            NoiseEvents.Emit(transform.position, openNoiseRadius);
            SurvivalLife.Raid.RaidStats.RecordCrate();
            Opened?.Invoke(this);
        }

        private void DropNearby(ItemData item, int amount)
        {
            if (pickupPrefab == null)
            {
                return;
            }

            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(1.6f, 2.2f);
            Vector3 position = new Vector3(transform.position.x + offset.x, 0.35f, transform.position.z + offset.y);
            ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
            pickup.Setup(item, amount);
        }

        private void MarkSearched()
        {
            if (searchedVisual != null)
            {
                if (separateVisual != null)
                {
                    separateVisual.SetActive(false);
                }
                searchedVisual.SetActive(true);
                return;
            }

            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, searchedColor);
            GameObject visual = separateVisual != null ? separateVisual : gameObject;
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
            {
                r.SetPropertyBlock(block);
            }
        }
    }
}
