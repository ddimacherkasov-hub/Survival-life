using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Ортографическая изометрическая камера рейда, плавно следующая за целью. Умеет трястись (<see cref="Shake"/>),
    /// поворачиваться в стороны от обычного ракурса (<see cref="Turn"/>) и приближаться (<see cref="Zoom"/>).
    /// Что нажал игрок — решает <see cref="Raid.RaidCameraControl"/>, здесь только сама камера.
    /// По кругу не крутится намеренно: у домов за забором есть только южная и западная стены.
    /// </summary>
    [DefaultExecutionOrder(-50)] // раньше тех, кто ставит надписи и стрелки по камере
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

        [Header("Поворот в стороны")]
        [Tooltip("Насколько камера поворачивается от обычного ракурса, градусов. Больше 45 — видны пустые спины домов")]
        [Range(0f, 45f)]
        [SerializeField] private float maxTurn = 45f;
        [SerializeField] private float turnSmoothTime = 0.16f;

        [Header("Плавность")]
        [SerializeField] private float smoothTime = 0.15f;
        [Tooltip("Плавность приближения: больше — быстрее")]
        [SerializeField] private float zoomSpeed = 12f;

        [Header("Тряска")]
        [Tooltip("Общий множитель тряски (0 — выключить)")]
        [SerializeField] private float shakeMultiplier = 1f;

        private Camera cam;
        private Vector3 focus;      // куда смотрит камера; сглаживаем её, а не место камеры — иначе при повороте герой уплывает
        private Vector3 velocity;
        private float turn;
        private float turnTarget;
        private float turnVelocity;
        private float zoom = 1f;
        private float zoomTarget = 1f;
        private float shakeIntensity;
        private float shakeDuration;
        private float shakeEnd;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        public float MaxTurn => maxTurn;

        /// <summary>Куда повернуть, градусов от обычного ракурса: + вправо, − влево. Поворачивается плавно.</summary>
        public float Turn
        {
            get => turnTarget;
            set => turnTarget = Mathf.Clamp(value, -maxTurn, maxTurn);
        }

        /// <summary>Доля обычного обзора: меньше 1 — ближе, больше 1 — дальше (выше). Меняется плавно.</summary>
        public float Zoom
        {
            get => zoomTarget;
            set => zoomTarget = Mathf.Clamp(value, GameSettings.MinCameraHeight, GameSettings.MaxCameraHeight);
        }

        private Quaternion Rotation => Quaternion.Euler(angles.x, angles.y + turn, angles.z);

        private void Awake()
        {
            Zoom = GameSettings.CameraHeight;
            zoom = zoomTarget;
            ApplyLens();
            SnapToTarget();
        }

        private void OnDestroy() => GameSettings.SetSceneShadowDistance(0f);

        private void LateUpdate()
        {
            // На паузе тоже: высоту меняют в настройках, и сразу видно как
            zoom = Mathf.Abs(zoomTarget - zoom) < 0.001f
                ? zoomTarget
                : Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-zoomSpeed * Time.unscaledDeltaTime));
            ApplyLens();
            ApplyShadows();

            if (target == null)
            {
                return;
            }
            if (Time.deltaTime > 0f) // SmoothDamp с нулевым шагом даёт NaN
            {
                turn = Mathf.SmoothDamp(turn, turnTarget, ref turnVelocity, turnSmoothTime);
                focus = Vector3.SmoothDamp(focus, target.position, ref velocity, smoothTime);
            }
            Place();
            transform.position += ShakeOffset();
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
            if (target != null)
            {
                focus = target.position;
                velocity = Vector3.zero;
                Place();
            }
            else
            {
                transform.rotation = Rotation;
            }
        }

        private void Place()
        {
            Quaternion rotation = Rotation;
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }

        /// <summary>Отдалил камеру — дальний край экрана дальше обычной дальности теней: без этого тени там обрывались.</summary>
        private void ApplyShadows()
        {
            float depth = distance + cam.orthographicSize / Mathf.Tan(angles.x * Mathf.Deg2Rad);
            float side = cam.orthographicSize * cam.aspect;
            float need = Mathf.Sqrt(depth * depth + side * side) + 1f;
            GameSettings.SetSceneShadowDistance(
                zoom > 1.001f && need > GameSettings.Preset(GameSettings.Quality).shadowDistance ? need : 0f);
        }

        private void ApplyLens()
        {
            if (cam == null)
            {
                cam = GetComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = orthographicSize * zoom;
        }

        private void OnValidate()
        {
            ApplyLens();
        }
    }
}
