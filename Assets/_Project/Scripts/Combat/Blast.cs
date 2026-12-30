using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Взрыв одним вызовом: урон вокруг (дальше — слабее), вспышка, шум, тряска, масло рядом вспыхивает.</summary>
    public static class Blast
    {
        public static void At(Vector3 center, float radius, float damage, float edgeShare, float noise, Health except = null)
        {
            var hurt = new HashSet<Health>();
            foreach (Collider body in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = body.GetComponentInParent<Health>();
                if (target == null || target == except || !target.IsAlive || !hurt.Add(target))
                {
                    continue;
                }
                Vector3 d = target.transform.position - center;
                d.y = 0f;
                DamageCalc.Apply(target, damage * Mathf.Lerp(1f, edgeShare, Mathf.Clamp01(d.magnitude / radius)), DamageType.Explosive);
            }
            EffectPool.Explosion(center, radius);
            OilPuddle.IgniteAround(center, radius);
            NoiseEvents.Emit(center, noise);
            IsometricCameraFollow.ShakeMain(0.4f, 0.3f);
        }
    }
}
