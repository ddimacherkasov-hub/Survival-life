using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Бросок, который разбивается при ударе и оставляет опасную зону (<see cref="HazardZone"/>).
    /// Коктейль Молотова: сильный урон, без замедления.
    /// Кислотная граната: слабый урон, сильное замедление.
    /// Настройки — в префабе (P_Molotov, P_AcidGrenade).
    /// </summary>
    public class ZoneThrowable : ThrownProjectile
    {
        [Header("Зона")]
        [SerializeField] private float radius = 3f;
        [SerializeField] private float duration = 6f;
        [Tooltip("Урон в секунду всем, кто стоит в зоне (и герою тоже)")]
        [SerializeField] private float damagePerSecond = 22f;
        [Tooltip("Скорость зомби в зоне: 1 = без замедления, 0.35 = 35% скорости")]
        [Range(0.05f, 1f)] [SerializeField] private float slowMultiplier = 1f;
        [SerializeField] private float noiseRadius = 10f;
        [SerializeField] private DamageType damageType = DamageType.Fire;
        [Tooltip("Поджог после выхода из зоны (урон/с; 0 — нет)")]
        [SerializeField] private float afterburnDps;
        [SerializeField] private float afterburnDuration;

        [Header("Вид")]
        [SerializeField] private Material zoneMaterial;
        [SerializeField] private Color outerColor = new Color(1f, 0.45f, 0.1f);
        [SerializeField] private Color innerColor = new Color(1f, 0.8f, 0.2f);

        protected override void OnLanded(Vector3 point, Vector3 normal)
        {
            // Зона всегда на земле (если ударился о стену — растекается у её основания)
            Vector3 ground = new Vector3(point.x, 0f, point.z) + new Vector3(normal.x, 0f, normal.z) * 0.5f;

            var zone = new GameObject("HazardZone_" + name.Replace("(Clone)", string.Empty));
            zone.transform.position = ground;
            zone.AddComponent<HazardZone>().Setup(radius, duration, damagePerSecond * DamageMultiplier, slowMultiplier,
                zoneMaterial, outerColor, innerColor, damageType, afterburnDps, afterburnDuration);

            NoiseEvents.Emit(ground, noiseRadius);
            IsometricCameraFollow.ShakeMain(0.15f, 0.2f);
            Destroy(gameObject);
        }
    }
}
