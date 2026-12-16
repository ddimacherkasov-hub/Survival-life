using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кольцо под врагом, на которого сейчас наведён автоприцел.
    /// </summary>
    public class AimTargetMarker : MonoBehaviour
    {
        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private float heightOffset = 0.03f;
        [SerializeField] private float spinSpeed = 90f;

        private Renderer[] renderers;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
        }

        private void LateUpdate()
        {
            Health target = shooter != null ? shooter.CurrentTarget : null;
            bool visible = target != null;

            foreach (Renderer r in renderers)
            {
                r.enabled = visible;
            }

            if (!visible)
            {
                return;
            }

            Vector3 position = target.transform.position;
            position.y = heightOffset;
            transform.position = position;
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        }
    }
}
