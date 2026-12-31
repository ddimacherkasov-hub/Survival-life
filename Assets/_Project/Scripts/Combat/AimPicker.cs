using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Кто под прицелом. Камера смотрит под углом, поэтому точка «под курсором» на высоте пули — это место ЗА тем, кому навели в голову,
    /// и ПЕРЕД тем, кому навели в ноги: пуля летела мимо. Здесь ищем по экрану, на чьей фигуре стоит прицел, и стреляем в неё саму.
    /// </summary>
    public static class AimPicker
    {
        private const float EdgeSlack = 0.08f;   // модель чуть шире коллайдера: руки, одежда
        private const float MaxPropSize = 3f;    // бочка и машина с сигнализацией — цель, стена ангара — нет

        /// <summary>
        /// На ком стоит прицел. Сначала те, на кого навели точно (враги, бочки), потом — враг не дальше assist метров от прицела,
        /// если до него долетит. Середину экранной фигуры считаем в метрах, поэтому от приближения камеры ничего не зависит.
        /// </summary>
        public static Health Find(Camera cam, Vector2 screen, Vector3 muzzle, float range, float assist)
        {
            Ray ray = cam.ScreenPointToRay(screen);
            Health exact = null, near = null;
            float exactDistance = float.MaxValue, nearDistance = assist;
            IReadOnlyList<Health> all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health health = all[i];
                if (health == null || !health.IsAlive || health.Team == Team.Player || !Body(health, out Vector3 low, out Vector3 high, out float radius))
                {
                    continue;
                }
                float off = DistanceToRay(ray, low, high);
                if (off <= radius + EdgeSlack)
                {
                    if (off / radius < exactDistance)
                    {
                        exactDistance = off / radius;
                        exact = health;
                    }
                }
                else if (health.Team == Team.Enemy && off - radius < nearDistance && WillHit(muzzle, health, range))
                {
                    nearDistance = off - radius;
                    near = health;
                }
            }
            Health found = exact != null ? exact : near;
            if (found != null && found.TryGetComponent(out IAimParts parts))
            {
                parts.Point(ray); // у Восьмого — в какую из голов
            }
            return found;
        }

        /// <summary>Выстрел отсюда долетит до врага: хватает дальности и первым на пути не стена и не ящик.</summary>
        public static bool WillHit(Vector3 muzzle, Health target, float range)
        {
            Vector3 way = Center(target) - muzzle;
            way.y = 0f;
            float distance = way.magnitude;
            if (distance < 0.01f)
            {
                return true;
            }
            if (!Physics.SphereCast(muzzle, 0.15f, way / distance, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return distance <= range; // вплотную: луч начался внутри врага
            }
            Health first = hit.collider.GetComponentInParent<Health>();
            return first != null && first.IsAlive && first.Team == Team.Enemy && hit.distance <= range;
        }

        /// <summary>Середина тела — сюда и стреляем. У кого есть отдельные части (<see cref="IAimParts"/>) — в нужную.</summary>
        public static Vector3 Center(Health target)
        {
            if (target.TryGetComponent(out IAimParts parts))
            {
                return parts.AimPoint;
            }
            var body = target.GetComponentInChildren<Collider>();
            return body != null ? body.bounds.center : target.transform.position;
        }

        /// <summary>На сколько враг сместится, пока летит пуля.</summary>
        public static Vector3 Lead(Health target, Vector3 muzzle, float bulletSpeed, float maxLead)
        {
            if (target.Team != Team.Enemy || !target.TryGetComponent(out NavMeshAgent agent) || !agent.enabled)
            {
                return Vector3.zero;
            }
            Vector3 speed = agent.velocity;
            speed.y = 0f;
            Vector3 way = Center(target) - muzzle;
            way.y = 0f;
            float time = way.magnitude / Mathf.Max(1f, bulletSpeed);
            time = (way + speed * time).magnitude / Mathf.Max(1f, bulletSpeed); // бежит на нас или от нас
            return Vector3.ClampMagnitude(speed * time, maxLead);
        }

        /// <summary>Фигура на экране: стоячая капсула от земли до макушки.</summary>
        private static bool Body(Health health, out Vector3 low, out Vector3 high, out float radius)
        {
            low = high = Vector3.zero;
            radius = 0f;
            var body = health.GetComponentInChildren<Collider>();
            if (body == null || !body.enabled)
            {
                return false;
            }
            Bounds bounds = body.bounds;
            Vector3 size = bounds.size;
            bool enemy = health.Team == Team.Enemy;
            if (!enemy && Mathf.Max(size.x, size.y, size.z) > MaxPropSize)
            {
                return false;
            }
            radius = Mathf.Max(0.2f, (size.x + size.z) * 0.25f);
            // У мелких врагов коллайдер выше модели; середина врага — середина его тела
            float middle = health.transform.position.y - bounds.min.y;
            float height = enemy && middle > 0.25f ? Mathf.Min(size.y, middle * 2f) : size.y;
            float inset = Mathf.Min(radius, height * 0.5f);
            low = new Vector3(bounds.center.x, bounds.min.y + inset, bounds.center.z);
            high = new Vector3(bounds.center.x, bounds.min.y + height - inset, bounds.center.z);
            return true;
        }

        /// <summary>Самое малое расстояние от луча прицела до отрезка (ось фигуры), м.</summary>
        private static float DistanceToRay(Ray ray, Vector3 low, Vector3 high)
        {
            // Смотрим вдоль луча: он превращается в точку, отрезок — в отрезок на плоскости
            Vector3 a = Vector3.ProjectOnPlane(low - ray.origin, ray.direction);
            Vector3 b = Vector3.ProjectOnPlane(high - ray.origin, ray.direction);
            Vector3 along = b - a;
            float length = along.sqrMagnitude;
            float t = length > 0.0001f ? Mathf.Clamp01(-Vector3.Dot(a, along) / length) : 0f;
            return (a + along * t).magnitude;
        }
    }
}
