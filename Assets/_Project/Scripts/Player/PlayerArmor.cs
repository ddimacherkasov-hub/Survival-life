using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Броня героя: снижает любой входящий урон на сумму armor надетой экипировки
    /// (Inventory.Equipped: шлем, броня, штаны, ботинки; потолок — Inventory.maxArmor).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerArmor : MonoBehaviour, IIncomingDamageReducer
    {
        [SerializeField] private Inventory inventory;

        public float Armor => inventory != null ? inventory.TotalArmor : 0f;

        private void Awake()
        {
            if (inventory == null)
            {
                inventory = GetComponent<Inventory>();
            }
        }

        public float ReduceIncoming(float amount)
        {
            return amount * (1f - Armor);
        }
    }
}
