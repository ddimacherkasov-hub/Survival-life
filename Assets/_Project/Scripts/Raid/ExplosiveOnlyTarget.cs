using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Цель, которую берёт только взрыв (замок тайника): пули, огонь и кислота — без урона.</summary>
    public class ExplosiveOnlyTarget : MonoBehaviour, IDamageModifier
    {
        public float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind) =>
            type == DamageType.Explosive ? amount : 0f;
    }
}
