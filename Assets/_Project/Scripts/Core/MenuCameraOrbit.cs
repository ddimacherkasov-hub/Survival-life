using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Главное меню: камера медленно облетает ферму по кругу и смотрит на центр.</summary>
    public class MenuCameraOrbit : MonoBehaviour
    {
        [SerializeField] private Vector3 center = Vector3.zero;
        [SerializeField] private float radius = 26f;
        [SerializeField] private float height = 9f;
        [SerializeField] private float lookHeight = 2f;
        [Tooltip("Градусов в секунду")]
        [SerializeField] private float speed = 2.5f;
        [SerializeField] private float startAngle = 200f;
        [Tooltip("Камера чуть «дышит» по высоте")]
        [SerializeField] private float bob = 0.6f;

        private float angle;

        private void Start() => angle = startAngle;

        private void LateUpdate()
        {
            angle += speed * Time.unscaledDeltaTime;
            float rad = angle * Mathf.Deg2Rad;
            float y = height + Mathf.Sin(Time.unscaledTime * 0.2f) * bob;
            transform.position = center + new Vector3(Mathf.Cos(rad) * radius, y, Mathf.Sin(rad) * radius);
            transform.LookAt(center + Vector3.up * lookHeight);
        }
    }
}
