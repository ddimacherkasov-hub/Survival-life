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
            if (lootTable == null || pickupPrefab == null || Random.value > dropChance * SurvivalLife.Raid.RaidLocation.DropShare())
            {
                return;
            }

            var rolled = new System.Collections.Generic.List<ItemStack>(lootTable.Roll());

            // Удача героя: шанс на лишний предмет
            GameObject player = GameObject.FindWithTag("Player");
            var skills = player != null ? player.GetComponent<SurvivalLife.Player.PlayerSkills>() : null;
            if (skills != null && skills.LuckChance > 0f && Random.value < skills.LuckChance)
            {
                foreach (ItemStack extra in lootTable.Roll())
                {
                    rolled.Add(extra);
                    break;
                }
            }

            foreach (ItemStack stack in rolled)
            {
                Vector2 offset = Random.insideUnitCircle * 0.8f;
                Vector3 position = new Vector3(transform.position.x + offset.x, 0.35f, transform.position.z + offset.y);
                ItemPickup pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
                pickup.Setup(stack.item, stack.count);
            }
        }
    }
}
