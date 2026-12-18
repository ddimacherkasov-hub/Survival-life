using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Помощник Сорванца (рейдер с красной повязкой): крепче обычного, носит цифру кода от сейфа главаря
    /// (<see cref="SafeLock"/>). Убит — цифра у героя.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class CodeCarrier : MonoBehaviour
    {
        [SerializeField] private float healthMultiplier = 1.8f;

        public Health Health { get; private set; }

        private void Awake()
        {
            Health = GetComponent<Health>();
        }

        private void Start()
        {
            Health.SetMaxHealth(Health.Max * healthMultiplier);
            Health.ResetHealth();
        }
    }
}
