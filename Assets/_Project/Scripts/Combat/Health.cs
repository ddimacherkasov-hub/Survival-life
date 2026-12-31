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
    /// Снижение любого входящего урона (броня героя). Ищется на том же объекте, что и Health.
    /// Не путать с <see cref="IDamageModifier"/> (сопротивления по типу урона у зомби/боссов).
    /// </summary>
    public interface IIncomingDamageReducer
    {
        float ReduceIncoming(float amount);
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
        [Tooltip("Приоритет для автоприцела героя (2 = целиться в первую очередь)")]
        [SerializeField] private float aimPriority = 1f;

        public static IReadOnlyList<Health> All => ActiveList;

        public float Current { get; private set; }
        public float Max => maxHealth;
        public Team Team => team;
        public bool IsAlive => Current > 0f;
        public float AimPriority => Mathf.Max(0.1f, aimPriority);

        /// <summary>
        /// Это обманка: вот настоящий (куклы Конферансье). Автоприцел не берёт её, пока видит настоящего. null — обычная цель.
        /// </summary>
        public Health DecoyOf { get; set; }

        /// <summary>Ниже этого урон здоровье не опускает (урок на ферме: погибнуть нельзя). 0 — как обычно.</summary>
        public float Lowest { get; set; }

        /// <summary>Не ранить совсем: герой стоит и смотрит показ (гермодверь).</summary>
        public bool Untouchable { get; set; }

        /// <summary>Получен урон (величина урона).</summary>
        public event Action<float> Damaged;

        /// <summary>Получен урон с указанием, куда попали (для цифр урона, эффектов).</summary>
        public event Action<float, HitKind> DamagedDetailed;

        public event Action Died;

        /// <summary>Вылечился (величина лечения).</summary>
        public event Action<float> Healed;

        private IIncomingDamageReducer reducer;

        private void Awake()
        {
            Current = maxHealth;
            TryGetComponent(out reducer);
        }

        private void OnEnable() => ActiveList.Add(this);

        private void OnDisable() => ActiveList.Remove(this);

        public void TakeDamage(float amount) => TakeDamage(amount, HitKind.Normal);

        public void TakeDamage(float amount, HitKind kind)
        {
            if (!IsAlive || Untouchable || amount <= 0f)
            {
                return;
            }

            if (reducer != null)
            {
                amount = reducer.ReduceIncoming(amount);
                if (amount <= 0f)
                {
                    return;
                }
            }

            Current = Mathf.Max(Mathf.Min(Lowest, Current), Current - amount);
            Damaged?.Invoke(amount);
            DamagedDetailed?.Invoke(amount, kind);

            if (Current <= 0f)
            {
                Died?.Invoke();
            }
        }

        /// <summary>Лечение. Возвращает, сколько реально вылечилось.</summary>
        public float Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return 0f;
            }

            float before = Current;
            Current = Mathf.Min(maxHealth, Current + amount);
            float healed = Current - before;
            if (healed > 0f)
            {
                Healed?.Invoke(healed);
            }
            return healed;
        }

        /// <summary>Задать максимум здоровья (и вылечить до полного). Для настройки из данных (ZombieData).</summary>
        /// <summary>Поменять максимум здоровья (прокачка героя). Текущее сдвигается на ту же разницу.</summary>
        public void SetMaxHealth(float newMaxHealth)
        {
            newMaxHealth = Mathf.Max(1f, newMaxHealth);
            float delta = newMaxHealth - maxHealth;
            maxHealth = newMaxHealth;
            if (Current > 0f)
            {
                Current = Mathf.Clamp(Current + delta, 1f, maxHealth);
            }
        }

        /// <summary>Сменить сторону (спасённый выживший в рейде создаётся кодом и должен быть «своим»).</summary>
        public void SetTeam(Team newTeam) => team = newTeam;

        public void Configure(float newMaxHealth, float newAimPriority)
        {
            maxHealth = Mathf.Max(1f, newMaxHealth);
            aimPriority = Mathf.Max(0.1f, newAimPriority);
            Current = maxHealth;
        }

        /// <summary>Здоровье, с которым герой пришёл с другой локации. Без события лечения: это не аптечка.</summary>
        public void SetCurrent(float value)
        {
            Current = Mathf.Clamp(value, 1f, maxHealth);
        }

        public void ResetHealth()
        {
            Current = maxHealth;
        }
    }
}
