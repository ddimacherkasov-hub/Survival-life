using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Осколочная граната: летит по дуге, падает, через <see cref="fuseTime"/> секунд взрывается.
    /// Урон по всем Health в радиусе (сильнее в центре), стены защищают. Взрыв очень громкий — зомби сбегаются.
    /// </summary>
    public class Grenade : ThrownProjectile
    {
        [SerializeField] private float fuseTime = 1.8f;
        [SerializeField] private float radius = 4.5f;
        [SerializeField] private float damage = 120f;
        [Tooltip("Доля урона на краю радиуса")]
        [Range(0f, 1f)] [SerializeField] private float edgeDamageFraction = 0.25f;
        [SerializeField] private float noiseRadius = 28f;

        [Header("Вспышка взрыва")]
        [SerializeField] private Material explosionMaterial;

        private float explodeTime = float.PositiveInfinity;

        /// <summary>Урон в центре взрыва без множителей.</summary>
        public float FullDamage => damage;

        protected override void OnLaunched()
        {
            explodeTime = Time.time + fuseTime;
        }

        protected override void Update()
        {
            base.Update();

            if (Time.time >= explodeTime)
            {
                Explode();
            }
        }

        private void Explode()
        {
            Vector3 center = transform.position;
            NoiseEvents.Emit(center, noiseRadius);

            var damaged = new HashSet<Health>();
            foreach (Collider col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health health = col.GetComponentInParent<Health>();
                if (health == null || !health.IsAlive || damaged.Contains(health))
                {
                    continue;
                }

                Vector3 targetPoint = col.bounds.center;
                Vector3 origin = center + Vector3.up * 0.3f;
                Vector3 toTarget = targetPoint - origin;
                float distance = toTarget.magnitude;

                // Стена между взрывом и целью — урона нет
                if (distance > 0.01f &&
                    Physics.Raycast(origin, toTarget / distance, out RaycastHit hit, distance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Health>() != health)
                {
                    continue;
                }

                float t = Mathf.Clamp01(distance / radius);
                DamageCalc.Apply(health, damage * DamageMultiplier * Mathf.Lerp(1f, edgeDamageFraction, t), DamageType.Explosive);
                damaged.Add(health);
            }

            SurvivalLife.Raid.OilPuddle.IgniteAround(center, radius); // масло рядом вспыхивает
            SpawnFlash(center);
            IsometricCameraFollow.ShakeMain(0.55f, 0.4f);
            Destroy(gameObject);
        }

        private void SpawnFlash(Vector3 center)
        {
            if (EffectPool.Explosion(center, radius))
            {
                return;
            }
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "ExplosionFlash";
            Destroy(flash.GetComponent<Collider>());
            flash.transform.position = center;
            var rend = flash.GetComponent<Renderer>();
            if (explosionMaterial != null)
            {
                rend.sharedMaterial = explosionMaterial;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash.AddComponent<ExplosionFlash>().Play(radius * 2f);
        }
    }
}
