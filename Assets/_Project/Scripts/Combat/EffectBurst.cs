using System;
using SurvivalLife.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Многоразовый эффект (вспышка выстрела, гильзы): один экземпляр на стрелка, на каждый выстрел
    /// <see cref="Fire"/> переносит его к стволу и выпускает частицы (Emit) — без создания объектов на каждый выстрел.
    /// Частицы в мировых координатах, так что старые не дёргаются вслед за стволом.
    /// На низком качестве графики частиц вдвое меньше и без света. Струя огнемёта — <see cref="FireAt"/>.
    /// </summary>
    public class EffectBurst : MonoBehaviour
    {
        [Serializable]
        public struct Part
        {
            public ParticleSystem system;
            public int min;
            public int max;
            [Tooltip("Пропускать на низком качестве (дым и т. п.)")]
            public bool skipOnLow;
            [Tooltip("Красить в цвет поверхности (пыль, крошки) — если Fire вызван с цветом")]
            public bool tintable;
            [Tooltip("Рождается на земле под точкой (пятно гари, ударная волна)")]
            public bool onGround;
            [Tooltip("Летит к цели (FireAt): струя огнемёта")]
            public bool aimed;
            [Tooltip("Вытянутые языки и искры: Unity рисует хвост назад от частицы, поэтому она встаёт впереди на свою длину")]
            public bool ahead;
        }

        [SerializeField] private Part[] parts = new Part[0];
        [SerializeField] private Light flashLight;
        [SerializeField] private float lightTime = 0.045f;

        private float lightOff;
        private ParticleSystem.Particle[] fresh;

        public void Fire(Vector3 position, Quaternion rotation, float scale = 1f) => Fire(position, rotation, scale, null);

        /// <summary>То же, но частицы с tintable — в цвет <paramref name="tint"/> (с разбросом яркости).</summary>
        public void Fire(Vector3 position, Quaternion rotation, float scale, Color? tint)
        {
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * scale;
            bool low = GameSettings.Quality == 0;
            foreach (Part part in parts)
            {
                if (part.system == null || (low && part.skipOnLow))
                {
                    continue;
                }
                int count = Random.Range(part.min, part.max + 1);
                if (low)
                {
                    count = Mathf.Max(part.min > 0 ? 1 : 0, count / 2);
                }
                if (count <= 0)
                {
                    continue;
                }
                if (part.onGround)
                {
                    var ground = new ParticleSystem.EmitParams
                    {
                        position = new Vector3(position.x, 0.04f, position.z),
                        applyShapeToPosition = false,
                    };
                    if (tint.HasValue && part.tintable)
                    {
                        Color c = tint.Value * 0.7f; // пятна на земле темнее
                        c.a = part.system.main.startColor.color.a;
                        ground.startColor = c;
                    }
                    part.system.Emit(ground, count);
                }
                else if (tint.HasValue && part.tintable)
                {
                    var emit = new ParticleSystem.EmitParams { applyShapeToPosition = true };
                    for (int i = 0; i < count; i++)
                    {
                        float shade = Random.Range(0.75f, 1.1f);
                        Color c = tint.Value * shade;
                        c.a = part.system.main.startColor.color.a;
                        emit.startColor = c;
                        part.system.Emit(emit, 1);
                    }
                }
                else
                {
                    part.system.Emit(count);
                    if (part.ahead) PushAhead(part.system, count);
                }
            }
            if (flashLight != null && !low)
            {
                flashLight.enabled = true;
                lightOff = Time.time + lightTime;
            }
        }

        /// <summary>
        /// Струя (огнемёт): частицы с aimed летят от <paramref name="from"/> к <paramref name="to"/> и долетают
        /// к концу жизни, остальные части вспыхивают у ствола.
        /// </summary>
        public void FireAt(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            float distance = path.magnitude;
            if (distance < 0.05f)
            {
                return;
            }
            Vector3 dir = path / distance;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            transform.localScale = Vector3.one;
            bool low = GameSettings.Quality == 0;
            foreach (Part part in parts)
            {
                if (part.system == null || (low && part.skipOnLow))
                {
                    continue;
                }
                int count = Random.Range(part.min, part.max + 1);
                if (low)
                {
                    count = Mathf.Max(part.min > 0 ? 1 : 0, count / 2);
                }
                if (!part.aimed)
                {
                    part.system.Emit(count);
                    continue;
                }
                ParticleSystem.MinMaxCurve life = part.system.main.startLifetime;
                var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                for (int i = 0; i < count; i++)
                {
                    float lifetime = Random.Range(life.constantMin, Mathf.Max(life.constantMin, life.constantMax));
                    if (lifetime <= 0f)
                    {
                        lifetime = life.constant > 0f ? life.constant : 0.4f;
                    }
                    float speed = distance / lifetime * Random.Range(0.85f, 1.05f);
                    Vector3 spread = (dir + Random.insideUnitSphere * 0.09f).normalized;
                    emit.position = from + dir * Random.Range(0f, Mathf.Min(distance * 0.3f, 1.3f)); // струя сплошная, без просветов между залпами
                    emit.velocity = spread * speed;
                    emit.startLifetime = lifetime;
                    part.system.Emit(emit, 1);
                }
            }
            if (flashLight != null && !low)
            {
                flashLight.transform.position = from + dir * Mathf.Min(distance * 0.5f, 3f);
                flashLight.enabled = true;
                lightOff = Time.time + lightTime;
            }
        }

        // Только что выпущенные частицы — вперёд на длину: хвост начинается у дула, а не на руках стрелка
        private void PushAhead(ParticleSystem system, int count)
        {
            var look = system.GetComponent<ParticleSystemRenderer>();
            int room = system.main.maxParticles;
            if (fresh == null || fresh.Length < room) fresh = new ParticleSystem.Particle[room];
            int all = system.GetParticles(fresh);
            for (int i = Mathf.Max(0, all - count); i < all; i++)
            {
                Vector3 speed = fresh[i].velocity;
                float length = fresh[i].startSize * look.lengthScale + speed.magnitude * look.velocityScale;
                fresh[i].position += speed.normalized * length;
            }
            system.SetParticles(fresh, all);
        }

        /// <summary>Вспышка идёт за дулом, пока горит: на бегу она иначе остаётся позади ствола. Искры и дым живут сами.</summary>
        public void Follow(Vector3 muzzle) => transform.position = muzzle;

        private void Update()
        {
            if (flashLight != null && flashLight.enabled && Time.time >= lightOff)
            {
                flashLight.enabled = false;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Part[] value, Light light, float lightSeconds = 0.045f)
        {
            parts = value;
            flashLight = light;
            lightTime = lightSeconds;
        }
#endif
    }
}
