using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Аттракцион-ловушка Луна-парка с рубильником. Подошёл к рубильнику — аттракцион включается и работает до конца рейда:
    /// • <see cref="Kind.BumperCars"/> — машинки носятся по площадке, отскакивают от бортов, бьют и расталкивают всех;
    /// • <see cref="Kind.Carousel"/> — карусель крутится, лошадки сбивают тех, кто рядом.
    /// Зомби страдают сильнее героя — заманивай толпу.
    /// </summary>
    public class ParkRide : MonoBehaviour
    {
        public enum Kind { BumperCars, Carousel }

        [SerializeField] private Kind kind;
        [SerializeField] private Transform lever;
        [SerializeField] private float leverDistance = 2.6f;
        [Tooltip("Машинки (автодром) или лошадки (карусель)")]
        [SerializeField] private Transform[] movers = new Transform[0];
        [Tooltip("Автодром: полуразмер площадки (x, z) от этого объекта")]
        [SerializeField] private Vector2 halfSize = new Vector2(14f, 10f);
        [SerializeField] private float speed = 7f;
        [Tooltip("Карусель: что вращается")]
        [SerializeField] private Transform spinner;
        [SerializeField] private float spinSpeed = 70f;
        [SerializeField] private float hitRadius = 1.3f;
        [SerializeField] private float zombieDamage = 30f;
        [SerializeField] private float playerDamage = 8f;

        private readonly Dictionary<Health, float> cooldown = new Dictionary<Health, float>();
        private Vector3[] velocity = new Vector3[0];
        private Transform player;
        private bool running;
        private float nextHitCheck;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            velocity = new Vector3[movers.Length];
            for (int i = 0; i < movers.Length; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                velocity[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * speed;
            }
        }

        private void Update()
        {
            if (!running)
            {
                if (player != null && lever != null)
                {
                    Vector3 d = player.position - lever.position;
                    d.y = 0f;
                    if (d.magnitude <= leverDistance)
                    {
                        running = true;
                        lever.localRotation *= Quaternion.Euler(0f, 0f, 60f);
                        RaidNotice.Show(Loc.Get(kind == Kind.BumperCars ? "ui.raid.ride_bumper" : "ui.raid.ride_carousel"));
                    }
                }
                return;
            }

            if (kind == Kind.Carousel)
            {
                if (spinner != null)
                {
                    spinner.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
                }
            }
            else
            {
                MoveCars();
            }

            if (Time.time >= nextHitCheck)
            {
                nextHitCheck = Time.time + 0.15f;
                CheckHits();
            }
        }

        private void MoveCars()
        {
            for (int i = 0; i < movers.Length; i++)
            {
                Transform car = movers[i];
                if (car == null)
                {
                    continue;
                }
                Vector3 local = transform.InverseTransformPoint(car.position) + transform.InverseTransformDirection(velocity[i]) * Time.deltaTime;
                Vector3 v = transform.InverseTransformDirection(velocity[i]);
                if (Mathf.Abs(local.x) > halfSize.x)
                {
                    v.x = -v.x;
                    local.x = Mathf.Clamp(local.x, -halfSize.x, halfSize.x);
                }
                if (Mathf.Abs(local.z) > halfSize.y)
                {
                    v.z = -v.z;
                    local.z = Mathf.Clamp(local.z, -halfSize.y, halfSize.y);
                }
                // Иногда сворачивают сами — непредсказуемо
                if (Random.value < 0.004f)
                {
                    v = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * v;
                }
                velocity[i] = transform.TransformDirection(v);
                car.position = transform.TransformPoint(local);
                if (velocity[i].sqrMagnitude > 0.01f)
                {
                    car.rotation = Quaternion.Slerp(car.rotation, Quaternion.LookRotation(velocity[i]), Time.deltaTime * 8f);
                }
            }
        }

        private void CheckHits()
        {
            IReadOnlyList<Health> all = Health.All;
            float r2 = hitRadius * hitRadius;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team == Team.Neutral)
                {
                    continue;
                }
                if (cooldown.TryGetValue(h, out float until) && Time.time < until)
                {
                    continue;
                }
                foreach (Transform m in movers)
                {
                    if (m == null)
                    {
                        continue;
                    }
                    Vector3 d = h.transform.position - m.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > r2)
                    {
                        continue;
                    }
                    cooldown[h] = Time.time + 1f;
                    if (h.Team == Team.Player)
                    {
                        h.TakeDamage(playerDamage);
                        if (h.TryGetComponent(out PlayerMovement movement))
                        {
                            movement.AddImpulse((d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 10f);
                        }
                    }
                    else
                    {
                        DamageCalc.Apply(h, zombieDamage, DamageType.Physical);
                    }
                    break;
                }
            }
        }

#if UNITY_EDITOR
        public void SetupBumperInEditor(Transform leverTransform, Transform[] cars, Vector2 half)
        {
            kind = Kind.BumperCars;
            lever = leverTransform;
            movers = cars;
            halfSize = half;
        }

        public void SetupCarouselInEditor(Transform leverTransform, Transform spinTransform, Transform[] horses)
        {
            kind = Kind.Carousel;
            lever = leverTransform;
            spinner = spinTransform;
            movers = horses;
            hitRadius = 1.2f;
            zombieDamage = 25f;
        }
#endif
    }
}
