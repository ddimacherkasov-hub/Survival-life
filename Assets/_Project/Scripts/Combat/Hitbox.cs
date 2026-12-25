using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Куда пришлось попадание.</summary>
    public enum HitKind
    {
        Normal,
        Headshot,
        Legshot,
        /// <summary>Крит (навык героя): урон ×2. Хедшот/ноги важнее — крит ставится только на обычное попадание.</summary>
        Critical,
        /// <summary>Кровотечение (<see cref="BleedEffect"/>): мелкий красный урон.</summary>
        Bleed,
    }

    public enum HitboxZone
    {
        /// <summary>Тело/руки: голова и ноги — по шансу оружия (изометрия: высоту не прицелить).</summary>
        Body,
        /// <summary>Голова: всегда хедшот (для будущих моделей с отдельной головой).</summary>
        Head,
        /// <summary>Ноги: всегда попадание по ногам (замедляет).</summary>
        Legs,
    }

    /// <summary>
    /// Часть хитбокса (коллайдер руки, головы...). Коллайдер без Hitbox считается телом.
    /// Урон уходит в Health родителя.
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        [SerializeField] private HitboxZone zone = HitboxZone.Body;
        [Tooltip("Множитель урона по этой части")]
        [SerializeField] private float damageMultiplier = 1f;

        private Health owner;

        public HitboxZone Zone => zone;
        public float DamageMultiplier => damageMultiplier;

        public Health Owner
        {
            get
            {
                if (owner == null)
                {
                    owner = GetComponentInParent<Health>();
                }
                return owner;
            }
        }

        public void Configure(HitboxZone newZone, float multiplier)
        {
            zone = newZone;
            damageMultiplier = multiplier;
        }
    }
}
