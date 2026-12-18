using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Прямоугольный кислотный бассейн (Очистные): жжёт и замедляет всех, кто внутри (dps 0 — вода: только вязнут). Зомби в него не заходят
    /// (на объекте <see cref="NavMeshNoWalk"/> — NavMesh здесь нет), герой зайти может — жжёт.
    /// Размер — по BoxCollider на этом объекте (поверхность кислоты).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class AcidPool : MonoBehaviour
    {
        private const float TickInterval = 0.25f;

        [SerializeField] private float dps = 10f;
        [Range(0.1f, 1f)] [SerializeField] private float slow = 0.55f;
        [Tooltip("Пузыри кислоты (эффект Effects/FX_Acid), если он создан")]
        [SerializeField] private bool bubbles = true;

        private readonly HashSet<Health> hit = new HashSet<Health>();
        private BoxCollider box;
        private float nextTick;

        private void Start()
        {
            box = GetComponent<BoxCollider>();
            if (bubbles)
            {
                Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
                FireArea.SpawnGround(box.bounds.center, Mathf.Min(size.x, size.z) * 0.5f, 1e6f, FireArea.AcidPath);
            }
        }

        private void Update()
        {
            if (Time.time < nextTick || box == null)
            {
                return;
            }
            nextTick = Time.time + TickInterval;
            Bounds b = box.bounds;
            Vector3 half = new Vector3(b.extents.x, 1.2f, b.extents.z);
            hit.Clear();
            foreach (Collider c in Physics.OverlapBox(b.center + Vector3.up * 1f, half, Quaternion.identity, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                Health health = c.GetComponentInParent<Health>();
                if (health == null || !health.IsAlive || !hit.Add(health) || health.Team == Team.Neutral)
                {
                    continue;
                }
                if (dps > 0f)
                {
                    DamageCalc.Apply(health, dps * TickInterval, DamageType.Acid); // вода в пруду — без урона
                }
                if (slow < 1f && health.TryGetComponent(out ISlowable slowable))
                {
                    slowable.ApplySlow(slow, TickInterval * 2.5f);
                }
            }
        }
    }
}
