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

        /// <summary>
        /// Где снаряд на самом деле остановится (на земле): по пути его может поймать укрытие.
        /// Красный круг надо рисовать здесь, а не там, куда целились.
        /// </summary>
        public static Vector3 LandingPoint(Vector3 start, Vector3 target, float flightTime)
        {
            const float step = 1f / 60f;
            flightTime = Mathf.Max(0.1f, flightTime);
            Vector3 speed = (target - start) / flightTime - 0.5f * flightTime * Physics.gravity;
            Vector3 at = start;
            for (float t = 0f; t < flightTime * 2f && (at.y > GroundHeight || t <= 0f); t += step)
            {
                speed += Physics.gravity * step;
                Vector3 move = speed * step;
                if (Physics.Raycast(at, move.normalized, out RaycastHit hit, move.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    at = hit.point + hit.normal * GroundHeight;
                    break;
                }
                at += move;
            }
            return new Vector3(at.x, 0f, at.z);
        }

        /// <summary>Сразу после броска.</summary>
        protected virtual void OnLaunched()
        {
        }

        /// <summary>Ударился о стену/землю/врага (point — точка удара, normal — нормаль поверхности).</summary>
        protected virtual void OnLanded(Vector3 point, Vector3 normal)
        {
        }

        /// <summary>Поворот в полёте: брошенное кувыркается.</summary>
        protected virtual void Turn(Vector3 speed) => transform.Rotate(speed.magnitude * 60f * Time.deltaTime, 0f, 0f, Space.Self);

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
            Turn(velocity);

            if (transform.position.y <= GroundHeight)
            {
                transform.position = new Vector3(transform.position.x, GroundHeight, transform.position.z);
                Flying = false;
                OnLanded(new Vector3(transform.position.x, 0f, transform.position.z), Vector3.up);
            }
        }
    }
}
