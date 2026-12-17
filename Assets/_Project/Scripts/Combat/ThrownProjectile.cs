using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Общая часть всего, что бросается (граната, коктейль Молотова...):
    /// полёт по дуге в заданную точку и остановка при ударе о стену/землю.
    /// </summary>
    public abstract class ThrownProjectile : MonoBehaviour
    {
        private const float GroundHeight = 0.15f;

        private Vector3 velocity;

        protected bool Flying { get; private set; }

        /// <summary>Множитель урона (навык «Метание»). Задаёт тот, кто бросил.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        /// <summary>Бросок так, чтобы снаряд упал в точку target через flightTime секунд.</summary>
        public void Launch(Vector3 start, Vector3 target, float flightTime)
        {
            transform.position = start;
            flightTime = Mathf.Max(0.1f, flightTime);
            velocity = (target - start) / flightTime - 0.5f * flightTime * Physics.gravity;
            Flying = true;
            OnLaunched();
        }

        /// <summary>Сразу после броска.</summary>
        protected virtual void OnLaunched()
        {
        }

        /// <summary>Ударился о стену/землю/врага (point — точка удара, normal — нормаль поверхности).</summary>
        protected virtual void OnLanded(Vector3 point, Vector3 normal)
        {
        }

        protected virtual void Update()
        {
            if (Flying)
            {
                Fly();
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
                transform.position = hit.point + hit.normal * GroundHeight;
                Flying = false;
                OnLanded(hit.point, hit.normal);
                return;
            }

            transform.position = next;
            transform.Rotate(velocity.magnitude * 60f * Time.deltaTime, 0f, 0f, Space.Self);

            if (transform.position.y <= GroundHeight)
            {
                transform.position = new Vector3(transform.position.x, GroundHeight, transform.position.z);
                Flying = false;
                OnLanded(new Vector3(transform.position.x, 0f, transform.position.z), Vector3.up);
            }
        }
    }
}
