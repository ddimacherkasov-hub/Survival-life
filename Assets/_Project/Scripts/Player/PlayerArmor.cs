using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Броня героя: снижает любой входящий урон на сумму armor надетой экипировки + «Закалка»; «Уворот» — шанс не получить урон вовсе
    /// (Inventory.Equipped: шлем, броня, штаны, ботинки; потолок — Inventory.maxArmor).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerArmor : MonoBehaviour, IIncomingDamageReducer
    {
        [SerializeField] private Inventory inventory;

        private PlayerSkills skills;

        /// <summary>Итоговое снижение урона: броня + закалка (навык), не больше потолка.</summary>
        public float Armor
        {
            get
            {
                float armor = (inventory != null ? inventory.TotalArmor : 0f) + (skills != null ? skills.Toughness : 0f);
                return Mathf.Clamp(armor, 0f, skills != null ? skills.MaxDamageReduction : 0.75f);
            }
        }

        /// <summary>Увернулся от удара (навык «Уворот»).</summary>
        public event System.Action Dodged;

        private void Awake()
        {
            if (inventory == null)
            {
                inventory = GetComponent<Inventory>();
            }
            skills = GetComponent<PlayerSkills>();
        }

        public float ReduceIncoming(float amount)
        {
            if (skills != null && skills.DodgeChance > 0f && Random.value < skills.DodgeChance)
            {
                Dodged?.Invoke();
                return 0f;
            }
            return amount * (1f - Armor);
        }
    }
}
