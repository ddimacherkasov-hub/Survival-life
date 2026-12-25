using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Ветер на локации, только для настроения: низкая пыль и соринки вокруг героя и перекати-поле, которое катится по ветру,
    /// подпрыгивает и цепляется за машины. На игру не влияет: у клубков нет коллайдеров, пули, зомби и герой их не замечают.
    /// </summary>
    public class WindDrift : MonoBehaviour
    {
        private class Weed
        {
            public Transform Body;
            public Vector3 Velocity;
            public float Radius;
            public float Stuck; // сколько секунд почти стоит на месте
            public bool Active;
        }

        [Tooltip("Куда и с какой силой дует, м/с")]
        [SerializeField] private Vector3 wind = new Vector3(4.2f, 0f, -1.7f);
        [SerializeField] private ParticleSystem[] dust = new ParticleSystem[0];
        [SerializeField] private Mesh weedMesh;
        [SerializeField] private Material weedMaterial;
        [SerializeField] private int weedCount = 4;
        [SerializeField] private Vector2 weedPause = new Vector2(3f, 8f);
        [Tooltip("Дальше этого от героя клубок уже за кадром")]
        [SerializeField] private float hideDistance = 21f;
        [Tooltip("За ограду не выкатываются: половина ширины и длины карты")]
        [SerializeField] private Vector2 halfArea = new Vector2(104f, 224f);

        private readonly List<Weed> weeds = new List<Weed>();
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private readonly Collider[] around = new Collider[8];
        private float[] dustRate;
        private Transform hero;
        private IsometricCameraFollow view;
        private float nextWeed;

        /// <summary>Камеру отдалили — край кадра дальше.</summary>
        private float HideDistance => hideDistance * (view != null ? Mathf.Max(1f, view.Zoom) : 1f);

        /// <summary>Ночью пыль темнее; в дождь и туман (<paramref name="calm"/>) её нет совсем. Звать до Start.</summary>
        public void SetAir(Color tint, bool calm)
        {
            if (calm)
            {
                dust = new ParticleSystem[0]; // без Start не заиграет: сама по себе пыль не включается
            }
            foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = system.main;
                Color color = main.startColor.color * tint;
                color.a = main.startColor.color.a;
                main.startColor = color;
                if (calm)
                {
                    system.gameObject.SetActive(false);
                }
            }
        }

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            if (go == null)
            {
                enabled = false;
                return;
            }
            hero = go.transform;
            view = FindAnyObjectByType<IsometricCameraFollow>();
            dustRate = new float[dust.Length];
            for (int i = 0; i < dust.Length; i++)
            {
                dustRate[i] = dust[i].emission.rateOverTime.constant;
                dust[i].transform.position = DustPlace();
                dust[i].Simulate(dust[i].main.startLifetime.constantMax, true, true);
                dust[i].Play();
            }
            for (int i = 0; i < weedCount; i++)
            {
                var body = new GameObject("Tumbleweed_" + (i + 1), typeof(MeshFilter), typeof(MeshRenderer)).transform;
                body.SetParent(transform, false);
                body.GetComponent<MeshFilter>().sharedMesh = weedMesh;
                body.GetComponent<MeshRenderer>().sharedMaterial = weedMaterial;
                body.gameObject.SetActive(false);
                float size = Random.Range(0.7f, 1.15f);
                body.localScale = Vector3.one * size;
                weeds.Add(new Weed { Body = body, Radius = 0.45f * size });
            }
            nextWeed = Time.time + 1.5f;
        }

        private Vector3 DustPlace() => new Vector3(hero.position.x, 0f, hero.position.z) - wind * 1.6f;

        private void Update()
        {
            // Порывы: то гуще, то почти нет
            float gust = Mathf.PerlinNoise(Time.time * 0.13f, 3.7f);
            for (int i = 0; i < dust.Length; i++)
            {
                dust[i].transform.position = DustPlace();
                var emission = dust[i].emission;
                emission.rateOverTime = dustRate[i] * Mathf.Lerp(0.35f, 1.7f, gust);
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }
            foreach (Weed weed in weeds)
            {
                if (weed.Active)
                {
                    Roll(weed, dt, 0.75f + gust * 0.6f);
                }
                else if (Time.time >= nextWeed)
                {
                    nextWeed = Time.time + (Launch(weed) ? Random.Range(weedPause.x, weedPause.y) : 0.4f);
                }
            }
        }

        /// <summary>Появляется за кадром с подветренной стороны, на свободном месте.</summary>
        private bool Launch(Weed weed)
        {
            Vector3 along = wind.normalized, across = new Vector3(-along.z, 0f, along.x);
            Vector3 p = hero.position - along * (HideDistance - 2f) + across * Random.Range(-9f, 9f);
            p.y = weed.Radius;
            if (Mathf.Abs(p.x) > halfArea.x || Mathf.Abs(p.z) > halfArea.y ||
                Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.4f, weed.Radius, around, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) > 0)
            {
                return false;
            }
            weed.Body.SetPositionAndRotation(p, Random.rotation);
            weed.Velocity = wind;
            weed.Stuck = 0f;
            weed.Active = true;
            weed.Body.gameObject.SetActive(true);
            return true;
        }

        private void Roll(Weed weed, float dt, float strength)
        {
            Vector3 p = weed.Body.position, flat = p - hero.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > HideDistance * HideDistance)
            {
                weed.Active = false;
                weed.Body.gameObject.SetActive(false);
                return;
            }

            Vector3 v = weed.Velocity, push = wind * strength;
            float grip = 1f - Mathf.Exp(-1.1f * dt);
            v.x = Mathf.Lerp(v.x, push.x, grip);
            v.z = Mathf.Lerp(v.z, push.z, grip);
            v.y -= 7f * dt; // лёгкий, падает медленнее камня

            Vector3 ahead = new Vector3(v.x, 0f, v.z);
            float speed = ahead.magnitude;
            if (speed > 0.05f && Obstacle(p, ahead / speed, weed.Radius, speed * dt + 0.05f, out Vector3 normal))
            {
                normal.y = 0f;
                normal.Normalize();
                Vector3 bounced = Vector3.Reflect(ahead, normal);
                // Отскок слабый, дальше тянет вдоль препятствия
                Vector3 slide = Vector3.ProjectOnPlane(ahead, normal);
                ahead = bounced * 0.35f + slide * 0.5f;
                v.x = ahead.x;
                v.z = ahead.z;
                v.y = Mathf.Max(v.y, Random.Range(0.6f, 1.8f));
            }

            p += v * dt;
            if (p.y < weed.Radius)
            {
                p.y = weed.Radius;
                float hop = -v.y * 0.45f;
                v.y = hop > 0.5f ? hop : speed > 2f && Random.value < 0.35f ? Random.Range(0.9f, 2.4f) : 0f;
            }
            weed.Velocity = v;

            Vector3 moved = p - weed.Body.position;
            moved.y = 0f;
            float step = moved.magnitude;
            weed.Body.position = p;
            if (step > 0.0001f)
            {
                weed.Body.Rotate(Vector3.Cross(Vector3.up, moved / step), step / weed.Radius * Mathf.Rad2Deg, Space.World);
            }
            weed.Stuck = step / dt < 0.7f ? weed.Stuck + dt : 0f;
            if (weed.Stuck > 2.5f)
            {
                // Зацепился: порыв перекидывает его вбок
                weed.Stuck = 0f;
                Vector3 across = new Vector3(-wind.z, 0f, wind.x) * (Random.value < 0.5f ? 0.8f : -0.8f);
                weed.Velocity = across - wind * 0.2f + Vector3.up * 2.4f;
            }
        }

        private bool Obstacle(Vector3 from, Vector3 direction, float radius, float distance, out Vector3 normal)
        {
            normal = -direction;
            from.y = Mathf.Max(from.y, radius) + 0.12f; // пол не считаем
            int count = Physics.SphereCastNonAlloc(from, radius, direction, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance < nearest && hits[i].normal.y < 0.7f && hits[i].collider.GetComponentInParent<Health>() == null)
                {
                    nearest = hits[i].distance;
                    if (hits[i].distance > 0f)
                    {
                        normal = hits[i].normal;
                    }
                }
            }
            return nearest < float.MaxValue;
        }

#if UNITY_EDITOR
        public void SetupInEditor(ParticleSystem[] systems, Mesh mesh, Material material, Vector2 half)
        {
            dust = systems;
            weedMesh = mesh;
            weedMaterial = material;
            halfArea = half;
        }

        public Vector3 Wind => wind;
#endif
    }
}
