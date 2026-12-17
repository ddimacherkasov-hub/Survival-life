namespace SurvivalLife.Combat
{
    /// <summary>Тип урона — для брони, сопротивлений и уязвимостей.</summary>
    public enum DamageType
    {
        /// <summary>Пули, удары.</summary>
        Physical,
        /// <summary>Огонь (Молотов, зажигательные, горение).</summary>
        Fire,
        /// <summary>Кислота (кислотная граната, плевок).</summary>
        Acid,
        /// <summary>Взрыв (граната).</summary>
        Explosive,
    }

    /// <summary>
    /// Кто умеет менять входящий урон (броня, сопротивления, уязвимости). Реализует ZombieAI по данным ZombieData.
    /// </summary>
    public interface IDamageModifier
    {
        /// <param name="armorPiercing">Бронебойный (игнорирует броню).</param>
        /// <param name="kind">Куда попали (хедшот / по ногам) — для особых слабостей.</param>
        float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind);
    }

    /// <summary>Итоговый урон по цели с учётом её брони и сопротивлений.</summary>
    public static class DamageCalc
    {
        public static float Resolve(Health target, float amount, DamageType type, bool armorPiercing = false,
            HitKind kind = HitKind.Normal)
        {
            if (target != null && target.TryGetComponent(out IDamageModifier modifier))
            {
                return modifier.ModifyDamage(amount, type, armorPiercing, kind);
            }
            return amount;
        }

        /// <summary>Нанести урон с учётом брони/сопротивлений. Возвращает итоговый урон.</summary>
        public static float Apply(Health target, float amount, DamageType type, HitKind kind = HitKind.Normal,
            bool armorPiercing = false)
        {
            if (target == null)
            {
                return 0f;
            }
            float final = Resolve(target, amount, type, armorPiercing, kind);
            if (final > 0f)
            {
                target.TakeDamage(final, kind);
            }
            return final;
        }

        /// <summary>Иммунитет к типу урона (например, обугленный к огню).</summary>
        public static bool IsImmune(Health target, DamageType type)
        {
            return Resolve(target, 1f, type) <= 0.0001f;
        }
    }
}
