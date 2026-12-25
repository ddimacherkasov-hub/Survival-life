using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Опасная зона на земле (огонь от Молотова, кислота...): несколько секунд
    /// наносит урон всем Health внутри радиуса (и героя тоже) и может замедлять тех,
    /// кто умеет замедляться (<see cref="ISlowable"/> — зомби). Огонь и кислота дополнительно
    /// показывают живые частицы <see cref="FireArea"/>.
    /// </summary>
    public class HazardZone : MonoBehaviour
    {
        private const float TickInterval = 0.25f;
        private const string AcidShapeId = "_Froth"; // есть только у AcidSurface.shader
        private const string GasShapeId = "_Mist";   // есть только у GasGround.shader
        private const string RadiusId = "_Radius";   // OilSurface.shader: меньше нуля — лужа берёт радиус зоны

        private readonly HashSet<Health> affectedThisTick = new HashSet<Health>();

        private float radius;
        private float endTime;
        private float damagePerSecond;
        private float slowMultiplier = 1f;
        private DamageType damageType = DamageType.Fire;
        private float burnDps;
        private float burnDuration;
        private float nextTick;
        private float startTime;
        private Transform outer;
        private Transform inner;
        private bool calm; // кислота, ил и газ: один диск, растекается и не дрожит — всё движение в шейдере

        /// <summary>
        /// slow — множитель скорости внутри зоны (1 = без замедления, 0.4 = 40% скорости).
        /// </summary>
        public void Setup(float zoneRadius, float duration, float dps, float slow,
            Material material, Color outerColor, Color innerColor,
            DamageType type = DamageType.Fire, float afterburnDps = 0f, float afterburnDuration = 0f)
        {
            damageType = type;
            burnDps = afterburnDps;
            burnDuration = afterburnDuration;
            radius = zoneRadius;
            damagePerSecond = dps;
            slowMultiplier = Mathf.Clamp(slow, 0.05f, 1f);
            startTime = Time.time;
            endTime = Time.time + duration;
            nextTick = Time.time;

            if (type == DamageType.Fire)
            {
                Material burnt = Resources.Load<Material>(FireArea.GroundPath); // обугленная земля с жаром вместо ровного круга
                material = burnt != null ? burnt : material;
            }
            else if (type == DamageType.Acid && (material == null || !material.HasProperty(AcidShapeId)))
            {
                Material liquid = Resources.Load<Material>(FireArea.AcidGroundPath); // живая кислота; у бассейна в сцене материал свой
                material = liquid != null ? liquid : material;
            }
            calm = material != null && (material.HasProperty(AcidShapeId) || material.HasProperty(GasShapeId));
            outer = CreateDisc("Outer", 0.03f, material, outerColor);
            if (!calm)
            {
                inner = CreateDisc("Inner", 0.05f, material, innerColor);
            }

            // Живое пламя поверх диска (меню Survival Life → Effects → Create Fire); нет эффекта — только диск
            if (type == DamageType.Fire)
            {
                groundFire = FireArea.SpawnGround(transform.position, zoneRadius, duration);
                SurvivalLife.Raid.OilPuddle.IgniteAround(transform.position, zoneRadius); // масло рядом вспыхивает
            }
            else if (type == DamageType.Acid)
            {
                // Пузыри и пар (меню Survival Life → Effects → Create Acid); свежая лужа ещё и плещет брызгами
                groundFire = FireArea.SpawnGround(transform.position, zoneRadius, duration, FireArea.AcidPath);
                if (duration < 1000f)
                {
                    EffectPool.AcidSplash(transform.position, zoneRadius);
                }
            }
        }

        private FireArea groundFire;

        // Зону убрали раньше срока (потушили) — гасим и живое пламя
        private void OnDestroy()
        {
            if (groundFire != null)
            {
                groundFire.Extinguish();
            }
        }

        private Transform CreateDisc(string discName, float height, Material material, Color color)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = discName;
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, height, 0f);
            disc.transform.localScale = new Vector3(0.01f, 0.02f, 0.01f);

            var rend = disc.GetComponent<Renderer>();
            if (material != null)
            {
                rend.sharedMaterial = material;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            if (material != null && material.HasProperty(RadiusId) && material.GetFloat(RadiusId) < 0f)
            {
                block.SetFloat(RadiusId, radius); // лужи разного размера с одним материалом: берег у края зоны
            }
            rend.SetPropertyBlock(block);
            return disc.transform;
        }

        private void Update()
        {
            Animate();

            if (Time.time >= endTime)
            {
                Destroy(gameObject);
                return;
            }

            if (Time.time >= nextTick)
            {
                nextTick += TickInterval;
                Tick(damagePerSecond * TickInterval);
            }
        }

        private void Tick(float damage)
        {
            affectedThisTick.Clear();
            foreach (Collider col in Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health health = col.GetComponentInParent<Health>();
                if (health == null || !health.IsAlive || !affectedThisTick.Add(health))
                {
                    continue;
                }

                // Только те, кто реально стоит в зоне (по горизонтали)
                Vector3 offset = health.transform.position - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius)
                {
                    continue;
                }

                if (slowMultiplier < 1f && health.TryGetComponent(out ISlowable slowable))
                {
                    // Держим замедление чуть дольше тика — пока стоят в зоне, эффект не пропадает
                    slowable.ApplySlow(slowMultiplier, TickInterval * 2.5f);
                }

                if (damage > 0f)
                {
                    DamageCalc.Apply(health, damage, damageType);
                }

                // Огонь поджигает: горит ещё немного после того, как вышел из лужи
                if (burnDps > 0f)
                {
                    BurnEffect.Apply(health, burnDps, burnDuration);
                }
            }
        }

        private void Animate()
        {
            if (outer == null)
            {
                return;
            }

            float life = Time.time - startTime;
            float left = endTime - Time.time;
            float grow = Mathf.Clamp01(life / 0.2f);  // быстро растекается
            float fade = Mathf.Clamp01(left / 0.6f);  // исчезает в конце
            if (calm)
            {
                float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01(life / 0.45f), 3f);
                float size = radius * 2f * spread * Mathf.SmoothStep(0f, 1f, fade);
                outer.localScale = new Vector3(size, 0.02f, size);
                return;
            }
            float wobble = 1f + Mathf.Sin(Time.time * 18f) * 0.04f + Mathf.Sin(Time.time * 7.3f) * 0.03f;

            float k = grow * fade * wobble;
            outer.localScale = new Vector3(radius * 2f * k, 0.02f, radius * 2f * k);

            float kInner = grow * fade * (1f + Mathf.Sin(Time.time * 23f) * 0.08f);
            inner.localScale = new Vector3(radius * 1.2f * kInner, 0.02f, radius * 1.2f * kInner);
        }
    }

    /// <summary>Всё, что можно замедлить (зомби).</summary>
    public interface ISlowable
    {
        /// <summary>Замедлить: multiplier — доля скорости (0.4 = 40%), duration — на сколько секунд.</summary>
        void ApplySlow(float multiplier, float duration);
    }
}
