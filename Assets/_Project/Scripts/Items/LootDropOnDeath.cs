using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// При смерти (Health.Died) с шансом роняет лут из таблицы на землю.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class LootDropOnDeath : MonoBehaviour
    {
        [SerializeField] private LootTable lootTable;
        [Range(0f, 1f)] [SerializeField] private float dropChance = 0.5f;
        [SerializeField] private ItemPickup pickupPrefab;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable() => health.Died -= OnDied;

        private void OnDied()
        {
            if (lootTable == null || pickupPrefab == null || Random.value > dropChance)
            {
                return;
            }

            foreach (ItemStack stack in lootTable.Roll())
            {
                Vector2 offset = Random.insideUnitCircle * 0.8f;
                Vector3 position = new Vector3(transform.position.x + offset.x, 0.35f, transform.position.z + offset.y);
                ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
                pickup.Setup(stack.item, stack.count);
            }
        }
    }
}
