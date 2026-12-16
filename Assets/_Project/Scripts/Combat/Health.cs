using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Combat
{
    public enum Team
    {
        Player,
        Enemy,
        Neutral,
    }

    /// <summary>
    /// Здоровье любого существа или объекта, который можно ранить.
    /// Все активные экземпляры доступны через <see cref="All"/> (нужно автоприцелу и ИИ).
    /// </summary>
    [AutoStaticsCleanup]
    public partial class Health : MonoBehaviour
    {
        private static readonly List<Health> ActiveList = new List<Health>();

        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private Team team = Team.Enemy;

        public static IReadOnlyList<Health> All => ActiveList;

        public float Current { get; private set; }
        public float Max => maxHealth;
        public Team Team => team;
        public bool IsAlive => Current > 0f;

        /// <summary>Получен урон (величина урона).</summary>
        public event Action<float> Damaged;

        public event Action Died;

        private void Awake()
        {
            Current = maxHealth;
        }

        private void OnEnable() => ActiveList.Add(this);

        private void OnDisable() => ActiveList.Remove(this);

        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount);

            if (Current <= 0f)
            {
                Died?.Invoke();
            }
        }

        public void ResetHealth()
        {
            Current = maxHealth;
        }
    }
}
