using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Американские горки Луна-парка: вагонетка ездит по замкнутым рельсам через полкарты, на станции стоит.
    /// Путь впереди подсвечивается красным примерно за секунду. Сбивает всех: героя (урон и отброс) и зомби —
    /// можно заманить толпу на рельсы. Работает, только когда герой в округе.
    /// </summary>
    public class ParkCoaster : MonoBehaviour
    {
        [SerializeField] private Vector3[] loop = new Vector3[0];
        [SerializeField] private Transform cart;
        [SerializeField] private float speed = 16f;
        [SerializeField] private float stationPause = 7f;
        [SerializeField] private float playerDamage = 35f;
        [SerializeField] private float zombieDamage = 120f;
        [SerializeField] private float hitRadius = 1.8f;
        [SerializeField] private float activeRange = 120f;
        [SerializeField] private Material telegraphMaterial;

        private readonly HashSet<Health> hitThisLap = new HashSet<Health>();
        private Transform player;
        private int segment;
        private float waitUntil;
        private float nextWarning;
        private float lapLength;
        private Vector3 center;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            for (int i = 0; i < loop.Length; i++)
            {
                lapLength += (loop[(i + 1) % loop.Length] - loop[i]).magnitude;
                center += loop[i] / loop.Length;
            }
            if (cart != null && loop.Length > 0)
            {
                cart.position = loop[0] + Vector3.up * 0.8f;
            }
            waitUntil = Time.time + stationPause;
        }

        private void Update()
        {
            if (cart == null || loop.Length < 2)
            {
                return;
            }
            if (Time.time < waitUntil)
            {
                return;
            }
            if (segment == 0 && player != null &&
                (player.position - center).sqrMagnitude > activeRange * activeRange)
            {
                waitUntil = Time.time + 2f; // герой далеко — стоим на станции
                return;
            }

            if (Time.time >= nextWarning)
            {
                nextWarning = Time.time + 0.35f;
                WarnAhead(speed * 1.1f);
            }

            float step = speed * Time.deltaTime;
            while (step > 0f)
            {
                Vector3 target = loop[(segment + 1) % loop.Length] + Vector3.up * 0.8f;
                Vector3 to = target - cart.position;
                float dist = to.magnitude;
                if (dist <= step)
                {
                    cart.position = target;
                    step -= dist;
                    segment = (segment + 1) % loop.Length;
                    if (segment == 0)
                    {
                        // Круг пройден — стоянка на станции
                        hitThisLap.Clear();
                        waitUntil = Time.time + stationPause;
                        IsometricCameraFollow.ShakeMain(0.1f, 0.15f);
                        break;
                    }
                }
                else
                {
                    cart.position += to / dist * step;
                    cart.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
                    step = 0f;
                }
            }
            CheckHits();
        }

        /// <summary>Красная полоса по рельсам на расстояние <paramref name="ahead"/> впереди вагонетки.</summary>
        private void WarnAhead(float ahead)
        {
            Vector3 from = cart.position;
            int seg = segment;
            float left = ahead;
            for (int guard = 0; guard < 6 && left > 0.5f; guard++)
            {
                Vector3 to = loop[(seg + 1) % loop.Length];
                Vector3 d = to - from;
                d.y = 0f;
                float len = Mathf.Min(d.magnitude, left);
                if (len > 0.2f)
                {
                    TelegraphMarker.SpawnLine(new Vector3(from.x, 0f, from.z), d, len, 2.6f, 0.45f, telegraphMaterial);
                }
                left -= len;
                from = to;
                seg = (seg + 1) % loop.Length;
                if (seg == 0)
                {
                    break; // станция — дальше не едет
                }
            }
        }

        private void CheckHits()
        {
            IReadOnlyList<Health> all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team == Team.Neutral || hitThisLap.Contains(h))
                {
                    continue;
                }
                Vector3 d = h.transform.position - cart.position;
                d.y = 0f;
                if (d.magnitude > hitRadius)
                {
                    continue;
                }
                hitThisLap.Add(h);
                if (h.Team == Team.Player)
                {
                    h.TakeDamage(playerDamage);
                    if (h.TryGetComponent(out PlayerMovement movement))
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, cart.forward);
                        side *= Mathf.Sign(Vector3.Dot(d, side) + 0.001f);
                        movement.AddImpulse((side * 1.5f + cart.forward).normalized * 16f);
                    }
                    IsometricCameraFollow.ShakeMain(0.4f, 0.35f);
                }
                else
                {
                    DamageCalc.Apply(h, zombieDamage, DamageType.Physical);
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector3[] points, Transform cartTransform, Material telegraph)
        {
            loop = points;
            cart = cartTransform;
            telegraphMaterial = telegraph;
        }
#endif
    }
}
