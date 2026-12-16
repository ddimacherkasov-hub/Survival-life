using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Осколочная граната: летит по дуге, падает, через <see cref="fuseTime"/> секунд взрывается.
    /// Урон по всем Health в радиусе (сильнее в центре), стены защищают. Взрыв очень громкий — зомби сбегаются.
    /// </summary>
    public class Grenade : MonoBehaviour
    {
        [SerializeField] private float fuseTime = 1.8f;
        [SerializeField] private float radius = 4.5f;
        [SerializeField] private float damage = 120f;
        [Tooltip("Доля урона на краю радиуса")]
        [Range(0f, 1f)] [SerializeField] private float edgeDamageFraction = 0.25f;
        [SerializeField] private float noiseRadius = 28f;

        [Header("Вспышка взрыва")]
        [SerializeField] private Material explosionMaterial;

        private Vector3 velocity;
        private bool flying;
        private float explodeTime;

        /// <summary>Бросок так, чтобы граната упала в точку target через flightTime секунд.</summary>
        public void Launch(Vector3 start, Vector3 target, float flightTime)
        {
            transform.position = start;
            flightTime = Mathf.Max(0.1f, flightTime);
            Vector3 gravity = Physics.gravity;
            velocity = (target - start) / flightTime - 0.5f * flightTime * gravity;
            flying = true;
            explodeTime = Time.time + fuseTime;
        }

        private void Update()
        {
            if (flying)
            {
                Fly();
            }

            if (Time.time >= explodeTime)
            {
                Explode();
            }
        }

        private void Fly()
        {
            Vector3 previous = transform.position;
            velocity += Physics.gravity * Time.deltaTime;
            Vector3 next = previous + velocity * Time.deltaTime;
            Vector3 step = next - previous;
            float distance = step.magnitude;

            if (distance > 0.0001f &&
                Physics.Raycast(previous, step / distance, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // Ударилась о стену/землю — останавливаемся там
                transform.position = hit.point + hit.normal * 0.15f;
                flying = false;
                return;
            }

            transform.position = next;
            transform.Rotate(velocity.magnitude * 60f * Time.deltaTime, 0f, 0f, Space.Self);

            if (transform.position.y <= 0.15f)
            {
                transform.position = new Vector3(transform.position.x, 0.15f, transform.position.z);
                flying = false;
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
                health.TakeDamage(damage * Mathf.Lerp(1f, edgeDamageFraction, t));
                damaged.Add(health);
            }

            SpawnFlash(center);
            Destroy(gameObject);
        }

        private void SpawnFlash(Vector3 center)
        {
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
