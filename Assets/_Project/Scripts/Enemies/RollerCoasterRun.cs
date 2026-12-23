using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Ярость Конферансье: вагонетка американских горок проносится по ломаной через арену.
    /// Путь подсвечивается красными линиями за <c>warning</c> секунд, потом едет вагонетка — задела героя: урон и отброс.
    /// </summary>
    public class RollerCoasterRun : MonoBehaviour
    {
        private const float CartHeight = 0.8f; // середина вагонетки над землёй

        private Vector3[] path;
        private float speed;
        private float damage;
        private float hitRadius;
        private float startAt;
        private int segment;
        private Transform cart;
        private bool hitPlayer;

        public static void Launch(Vector3[] points, float warning, float speed, float damage, Material cartMaterial,
            Material telegraphMaterial, GameObject cartModel = null)
        {
            if (points == null || points.Length < 2)
            {
                return;
            }
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[i + 1];
                Vector3 d = b - a;
                d.y = 0f;
                TelegraphMarker.SpawnLine(a, d, d.magnitude, 2.4f, warning, telegraphMaterial);
            }

            var go = new GameObject("RollerCoasterRun");
            var run = go.AddComponent<RollerCoasterRun>();
            run.path = points;
            run.speed = speed;
            run.damage = damage;
            run.hitRadius = 1.6f;
            run.startAt = Time.time + warning;

            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "Cart";
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(go.transform, false);
            c.transform.localScale = new Vector3(1.8f, 1.3f, 3f);
            if (cartMaterial != null)
            {
                c.GetComponent<Renderer>().sharedMaterial = cartMaterial;
            }
            if (cartModel != null)
            {
                // Модель вместо кубика: колёса на земле
                Destroy(c);
                c = new GameObject("Cart");
                c.transform.SetParent(go.transform, false);
                Instantiate(cartModel, new Vector3(0f, -CartHeight, 0f), Quaternion.identity).transform.SetParent(c.transform, false);
            }
            c.SetActive(false);
            run.cart = c.transform;
            run.cart.position = points[0] + Vector3.up * CartHeight;
        }

        private void Update()
        {
            if (Time.time < startAt)
            {
                return;
            }
            if (!cart.gameObject.activeSelf)
            {
                cart.gameObject.SetActive(true);
                IsometricCameraFollow.ShakeMain(0.15f, 0.2f);
            }

            float step = speed * Time.deltaTime;
            while (step > 0f && segment < path.Length - 1)
            {
                Vector3 target = path[segment + 1] + Vector3.up * CartHeight;
                Vector3 to = target - cart.position;
                float dist = to.magnitude;
                if (dist <= step)
                {
                    cart.position = target;
                    step -= dist;
                    segment++;
                }
                else
                {
                    cart.position += to / dist * step;
                    cart.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
                    step = 0f;
                }
            }

            if (!hitPlayer)
            {
                CheckHit();
            }

            if (segment >= path.Length - 1)
            {
                Destroy(gameObject);
            }
        }

        private void CheckHit()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Player)
                {
                    continue;
                }
                Vector3 d = h.transform.position - cart.position;
                d.y = 0f;
                if (d.magnitude > hitRadius)
                {
                    continue;
                }
                hitPlayer = true;
                h.TakeDamage(damage);
                if (h.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 side = Vector3.Cross(Vector3.up, cart.forward);
                    side *= Mathf.Sign(Vector3.Dot(d, side) + 0.001f);
                    movement.AddImpulse((side * 1.5f + cart.forward).normalized * 16f);
                }
                IsometricCameraFollow.ShakeMain(0.4f, 0.35f);
            }
        }
    }
}
