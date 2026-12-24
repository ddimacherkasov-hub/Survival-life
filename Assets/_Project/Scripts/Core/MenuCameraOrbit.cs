using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Главное меню: камера стоит перед лагерем и медленно покачивается вокруг точки взгляда. Полный круг нельзя: у моделей базы
    /// подробны только перед и левый бок. На узком экране (планшет) угол обзора растёт, чтобы лагерь не обрезало.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MenuCameraOrbit : MonoBehaviour
    {
        [SerializeField] private Vector3 center = Vector3.zero;
        [SerializeField] private float radius = 30f;
        [Tooltip("Градусов от горизонта")]
        [SerializeField] private float pitch = 14f;
        [Tooltip("Куда смотрит, градусы (45 — как на базе)")]
        [SerializeField] private float yaw = 40f;
        [Tooltip("Размах покачивания, градусов в каждую сторону")]
        [SerializeField] private float swing = 5f;
        [Tooltip("Секунд на полный мах туда и обратно")]
        [SerializeField] private float period = 48f;
        [Tooltip("Угол обзора по высоте на экране 16:9 и шире")]
        [SerializeField] private float fieldOfView = 30f;

        private Camera cam;

        private void Awake() => cam = GetComponent<Camera>();

        private void LateUpdate() => Place(Time.unscaledTime);

        private void Place(float time)
        {
            float phase = time * Mathf.PI * 2f / Mathf.Max(1f, period);
            Quaternion look = Quaternion.Euler(pitch + Mathf.Sin(phase * 0.7f) * 0.7f, yaw + Mathf.Sin(phase) * swing, 0f);
            transform.SetPositionAndRotation(center - look * Vector3.forward * radius, look);
            // Лагерь помещается по ширине: на 4:3 обзор по высоте больше
            float narrow = Mathf.Max(1f, 16f / 9f / Mathf.Max(0.5f, cam.aspect));
            cam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * narrow) * Mathf.Rad2Deg;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector3 target, float distance, float angle, float direction, float view)
        {
            center = target;
            radius = distance;
            pitch = angle;
            yaw = direction;
            fieldOfView = view;
            Awake();
            Place(0f);
        }
#endif
    }
}
