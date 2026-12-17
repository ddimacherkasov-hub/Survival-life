using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Главное меню: фигура зомби у забора покачивается, будто стоит и ждёт.</summary>
    public class MenuSway : MonoBehaviour
    {
        [SerializeField] private float angle = 6f;
        [SerializeField] private float speed = 0.9f;

        private Quaternion baseRotation;
        private float phase;

        private void Start()
        {
            baseRotation = transform.localRotation;
            phase = Random.value * 10f;
        }

        private void Update()
        {
            float t = Time.unscaledTime * speed + phase;
            transform.localRotation = baseRotation * Quaternion.Euler(Mathf.Sin(t) * angle * 0.4f, 0f, Mathf.Sin(t * 0.7f) * angle);
        }
    }
}
