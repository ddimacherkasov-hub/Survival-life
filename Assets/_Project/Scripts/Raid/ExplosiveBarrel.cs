using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Бочка с топливом: прострелил — через мгновение взрыв (урон всем вокруг, и герою тоже)
    /// и горящая лужа. Соседние бочки взрываются цепочкой.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ExplosiveBarrel : MonoBehaviour
    {
        [SerializeField] private float radius = 4.5f;
        [SerializeField] private float damage = 110f;
        [Range(0f, 1f)] [SerializeField] private float edgeDamageFraction = 0.3f;
        [SerializeField] private float fuse = 0.15f;
        [SerializeField] private float noiseRadius = 25f;
        [SerializeField] private Material explosionMaterial;

        [Header("Горящая лужа после взрыва")]
        [SerializeField] private float fireRadius = 2.6f;
        [SerializeField] private float fireDuration = 7f;
        [SerializeField] private float fireDps = 12f;
        [SerializeField] private Material hazardMaterial;

        private Health health;
        private float explodeAt = -1f;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += OnDied;
        private void OnDisable() => health.Died -= OnDied;

        private void OnDied()
        {
            if (explodeAt < 0f)
            {
                explodeAt = Time.time + fuse; // небольшая задержка — цепочка бочек «бежит»
            }
        }

        private void Update()
        {
            if (explodeAt >= 0f && Time.time >= explodeAt)
            {
                Explode();
            }
        }

        private void Explode()
        {
            explodeAt = -1f;
            Vector3 center = transform.position;
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            var damaged = new HashSet<Health> { health };
            foreach (Collider col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = col.GetComponentInParent<Health>();
                if (target == null || !target.IsAlive || damaged.Contains(target))
                {
                    continue;
                }
                damaged.Add(target);
                Vector3 d = target.transform.position - center;
                d.y = 0f;
                float t = Mathf.Clamp01(d.magnitude / radius);
                DamageCalc.Apply(target, damage * Mathf.Lerp(1f, edgeDamageFraction, t), DamageType.Explosive);
            }

            if (!SurvivalLife.Combat.EffectPool.Explosion(center, radius))
            {
                SpawnOldFlash(center);
            }
            if (fireDps > 0f && fireDuration > 0f)
            {
                var zone = new GameObject("BarrelFire");
                zone.transform.position = new Vector3(center.x, 0f, center.z);
                zone.AddComponent<HazardZone>().Setup(fireRadius, fireDuration, fireDps, 1f, hazardMaterial,
                    new Color(1f, 0.45f, 0.1f), new Color(1f, 0.8f, 0.2f), DamageType.Fire, 4f, 2f);
            }

            OilPuddle.IgniteAround(center, radius); // масло рядом вспыхивает
            NoiseEvents.Emit(center, noiseRadius);
            IsometricCameraFollow.ShakeMain(0.45f, 0.35f);
            Destroy(gameObject);
        }

        /// <summary>Старая вспышка-шар — если эффект взрыва не создан (Survival Life → Effects).</summary>
        private void SpawnOldFlash(Vector3 center)
        {
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "BarrelExplosion";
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
