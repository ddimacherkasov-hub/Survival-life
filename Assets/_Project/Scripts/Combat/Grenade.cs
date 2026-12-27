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
        [Tooltip("Снаряд гранатомёта: взрывается сразу, как ударился, и летит носом вперёд")]
        [SerializeField] private bool explodeOnImpact;
        [Tooltip("Доля урона по самому герою")]
        [Range(0f, 1f)] [SerializeField] private float heroDamageFraction = 1f;

        [Header("Вспышка взрыва")]
        [SerializeField] private Material explosionMaterial;

        private const float RestHeight = 0.15f; // на такой высоте останавливается и та, что упала сама

        private float explodeTime = float.PositiveInfinity;
        private bool dropping;
        private float dropSpeed;

        /// <summary>Урон в центре взрыва без множителей.</summary>
        public float FullDamage => damage;

        /// <summary>Урон в центре и радиус от ствола, который выстрелил.</summary>
        public void Arm(float blastDamage, float blastRadius)
        {
            damage = blastDamage;
            radius = blastRadius;
        }

        protected override void OnLaunched()
        {
            explodeTime = Time.time + fuseTime;
        }

        protected override void OnLanded(Vector3 point, Vector3 normal)
        {
            if (explodeOnImpact)
            {
                explodeTime = Time.time;
            }
            else if (normal.y > 0.5f)
            {
                LayDown(point.y);
            }
            else
            {
                dropping = true; // попала во врага или в стену — падает под ноги, а не висит в воздухе
            }
        }

        private void Drop()
        {
            dropSpeed += Physics.gravity.y * Time.deltaTime;
            Vector3 at = transform.position;
            float step = -dropSpeed * Time.deltaTime;
            if (Physics.Raycast(at, Vector3.down, out RaycastHit hit, step + RestHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                dropping = false;
                at.y = hit.point.y + RestHeight;
            }
            else
            {
                at.y -= step;
                dropping = at.y > RestHeight;
                at.y = Mathf.Max(at.y, RestHeight);
            }
            transform.position = at;
            if (!dropping)
            {
                LayDown(at.y - RestHeight);
            }
        }

        /// <summary>Модель ложится на землю: сама граната останавливается чуть выше, а она маленькая — висела бы в воздухе.</summary>
        private void LayDown(float ground)
        {
            float bottom = float.PositiveInfinity;
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                if (part.enabled)
                {
                    bottom = Mathf.Min(bottom, part.bounds.min.y);
                }
            }
            if (float.IsPositiveInfinity(bottom))
            {
                return;
            }
            foreach (Transform model in transform)
            {
                model.position += Vector3.up * (ground - bottom);
            }
        }

        protected override void Turn(Vector3 speed)
        {
            if (explodeOnImpact)
            {
                transform.rotation = Quaternion.LookRotation(speed);
            }
            else
            {
                base.Turn(speed);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (dropping)
            {
                Drop();
            }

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
                if (distance > 0.01f && Covered(origin, toTarget / distance, distance, health))
                {
                    continue;
                }

                float t = Mathf.Clamp01(distance / radius);
                DamageCalc.Apply(health, damage * DamageMultiplier * Mathf.Lerp(1f, edgeDamageFraction, t) * (health.CompareTag("Player") ? heroDamageFraction : 1f), DamageType.Explosive);
                damaged.Add(health);
            }

            SurvivalLife.Raid.OilPuddle.IgniteAround(center, radius); // масло рядом вспыхивает
            SpawnFlash(center);
            IsometricCameraFollow.ShakeMain(0.55f, 0.4f);
            Destroy(gameObject);
        }

        private bool Covered(Vector3 origin, Vector3 direction, float distance, Health health)
        {
            if (!explodeOnImpact)
            {
                return Physics.Raycast(origin, direction, out RaycastHit first, distance,
                           Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                       first.collider.GetComponentInParent<Health>() != health;
            }
            // Снаряд гранатомёта бьёт по толпе: стоящие впереди задних не закрывают, стена — закрывает
            foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Health>() == null)
                {
                    return true;
                }
            }
            return false;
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
