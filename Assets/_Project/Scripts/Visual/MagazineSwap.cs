using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Съёмный магазин («Гвоздь»): при перезарядке пустой выскальзывает и падает, левая рука ставит полный.
    /// Только вид. Ставит на модель ArsenalMenu, зовёт CharacterVisual.
    /// </summary>
    public class MagazineSwap : MonoBehaviour
    {
        [SerializeField] private float outAt = 0.16f;   // доли перезарядки: пустой пошёл вниз
        [SerializeField] private float newAt = 0.47f;   // полный уже в руке под стволом
        [SerializeField] private float seatedAt = 0.66f; // встал на место
        [SerializeField] private float handDrop = 0.17f; // насколько ниже своего места его держит рука, метры

        private Renderer body;
        private Vector3 seat;
        private float start;
        private float duration;

        private void Awake()
        {
            body = GetComponent<Renderer>();
            seat = transform.localPosition;
            enabled = false;
        }

        public void Reload(float seconds)
        {
            start = Time.time;
            duration = Mathf.Max(0.1f, seconds);
            enabled = true;
        }

        private void LateUpdate()
        {
            float t = (Time.time - start) / duration;
            Quaternion turn = Quaternion.identity;
            Vector3 place = seat;
            bool seen = true;
            if (t >= seatedAt)
            {
                enabled = false;
            }
            else if (t >= newAt)
            {
                float left = 1f - Mathf.SmoothStep(0f, 1f, (t - newAt) / (seatedAt - newAt));
                place += Vector3.down * (handDrop * left);
                turn = Quaternion.Euler(-14f * left, 0f, 0f);
            }
            else if (t >= outAt)
            {
                float fall = (t - outAt) * duration;
                float down = 0.35f * fall + 4.9f * fall * fall;
                place += transform.parent.InverseTransformDirection(Vector3.down) * down / Mathf.Max(0.01f, transform.parent.lossyScale.y);
                turn = Quaternion.Euler(60f * fall, 0f, 25f * fall);
                seen = down < 1.35f; // долетел до пола
            }
            body.enabled = seen;
            transform.localPosition = place;
            transform.localRotation = turn;
        }

        private void OnDisable()
        {
            transform.localPosition = seat;
            transform.localRotation = Quaternion.identity;
            if (body != null)
            {
                body.enabled = true;
            }
        }
    }
}
