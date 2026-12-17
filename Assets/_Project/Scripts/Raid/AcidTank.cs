using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Цистерна с кислотой: прострелил — разливается большая кислотная лужа (урон и замедление всем, кто зайдёт).
    /// Против Пиромана: кислота ×2 — заманить его в лужу.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class AcidTank : MonoBehaviour
    {
        [SerializeField] private float spillRadius = 5f;
        [SerializeField] private float spillDuration = 15f;
        [SerializeField] private float spillDps = 10f;
        [Range(0.05f, 1f)] [SerializeField] private float spillSlow = 0.55f;
        [SerializeField] private Material hazardMaterial;
        [Tooltip("Что спрятать после пробоя (корпус цистерны); пусто — всё")]
        [SerializeField] private GameObject[] hideOnBreak = new GameObject[0];

        private Health health;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += OnDied;
        private void OnDisable() => health.Died -= OnDied;

        private void OnDied()
        {
            Vector3 center = transform.position;
            var zone = new GameObject("AcidSpill");
            zone.transform.position = new Vector3(center.x, 0f, center.z);
            zone.AddComponent<HazardZone>().Setup(spillRadius, spillDuration, spillDps, spillSlow, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), DamageType.Acid);

            NoiseEvents.Emit(center, 15f);
            IsometricCameraFollow.ShakeMain(0.2f, 0.3f);

            if (hideOnBreak.Length == 0)
            {
                Destroy(gameObject);
                return;
            }
            foreach (GameObject go in hideOnBreak)
            {
                if (go != null)
                {
                    go.SetActive(false);
                }
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
        }
    }
}
