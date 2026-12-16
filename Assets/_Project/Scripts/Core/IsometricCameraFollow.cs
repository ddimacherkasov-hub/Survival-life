using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Ортографическая изометрическая камера, плавно следующая за целью.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;

        [Header("Ракурс")]
        [Tooltip("Наклон (X) и поворот (Y) камеры")]
        [SerializeField] private Vector3 angles = new Vector3(35f, 45f, 0f);
        [Tooltip("Расстояние от цели вдоль взгляда камеры")]
        [SerializeField] private float distance = 30f;
        [Tooltip("Размер обзора: больше = виднее больше карты")]
        [SerializeField] private float orthographicSize = 9f;

        [Header("Плавность")]
        [SerializeField] private float smoothTime = 0.15f;

        private Camera cam;
        private Vector3 velocity;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void Awake()
        {
            ApplyLens();
            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            transform.rotation = Quaternion.Euler(angles);
            transform.position = Vector3.SmoothDamp(
                transform.position, DesiredPosition(), ref velocity, smoothTime);
        }

        /// <summary>Мгновенно ставит камеру в нужную позицию (без сглаживания).</summary>
        public void SnapToTarget()
        {
            transform.rotation = Quaternion.Euler(angles);
            if (target != null)
            {
                transform.position = DesiredPosition();
            }
            velocity = Vector3.zero;
        }

        private Vector3 DesiredPosition()
        {
            return target.position - Quaternion.Euler(angles) * Vector3.forward * distance;
        }

        private void ApplyLens()
        {
            if (cam == null)
            {
                cam = GetComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = orthographicSize;
        }

        private void OnValidate()
        {
            ApplyLens();
        }
    }
}
