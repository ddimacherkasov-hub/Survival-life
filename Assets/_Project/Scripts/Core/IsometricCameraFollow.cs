using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Ортографическая изометрическая камера, плавно следующая за целью. Умеет трястись (<see cref="Shake"/>).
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
        [SerializeField] private float orthographicSize = 7f;

        [Header("Плавность")]
        [SerializeField] private float smoothTime = 0.15f;

        [Header("Тряска")]
        [Tooltip("Общий множитель тряски (0 — выключить)")]
        [SerializeField] private float shakeMultiplier = 1f;

        private Camera cam;
        private Vector3 velocity;
        private Vector3 basePosition;
        private float shakeIntensity;
        private float shakeDuration;
        private float shakeEnd;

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
            basePosition = Vector3.SmoothDamp(basePosition, DesiredPosition(), ref velocity, smoothTime);
            transform.position = basePosition + ShakeOffset();
        }

        /// <summary>Тряхнуть камеру. intensity — в метрах (0.1 слабо, 0.5 сильно).</summary>
        public void Shake(float intensity, float duration)
        {
            if (!GameSettings.CameraShake)
            {
                return;
            }
            float remaining = Time.time < shakeEnd ? shakeIntensity * (shakeEnd - Time.time) / shakeDuration : 0f;
            if (intensity * shakeMultiplier < remaining)
            {
                return; // уже трясёт сильнее
            }
            shakeIntensity = intensity * shakeMultiplier;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeEnd = Time.time + shakeDuration;
        }

        /// <summary>Тряхнуть основную камеру, если на ней есть этот компонент.</summary>
        public static void ShakeMain(float intensity, float duration)
        {
            Camera main = Camera.main;
            if (main != null && main.TryGetComponent(out IsometricCameraFollow follow))
            {
                follow.Shake(intensity, duration);
            }
        }

        private Vector3 ShakeOffset()
        {
            if (Time.time >= shakeEnd)
            {
                return Vector3.zero;
            }
            float k = (shakeEnd - Time.time) / shakeDuration;
            Vector2 r = Random.insideUnitCircle * (shakeIntensity * k);
            return transform.right * r.x + transform.up * r.y;
        }

        /// <summary>Мгновенно ставит камеру в нужную позицию (без сглаживания).</summary>
        public void SnapToTarget()
        {
            transform.rotation = Quaternion.Euler(angles);
            if (target != null)
            {
                transform.position = DesiredPosition();
            }
            basePosition = transform.position;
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
