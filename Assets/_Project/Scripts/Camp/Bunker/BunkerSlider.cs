using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Вещь ездит туда и обратно: мишени в тире третьего уровня.</summary>
    public class BunkerSlider : MonoBehaviour
    {
        [Tooltip("На сколько отъезжает в каждую сторону, м")]
        public Vector3 reach = new Vector3(0f, 0f, 0.45f);
        [Tooltip("Секунд туда и обратно")]
        public float period = 5f;

        private Vector3 home;

        private void Awake() => home = transform.localPosition;

        private void Update() => transform.localPosition = home + reach * Mathf.Sin(Time.time * Mathf.PI * 2f / period);
    }
}
