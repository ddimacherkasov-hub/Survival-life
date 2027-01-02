using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Барабан гранатомёта: выстрел проворачивает его на одну камеру, перезарядка прокручивает на несколько оборотов.
    /// Только вид. Ставит на модель ArsenalMenu, зовёт CharacterVisual.
    /// </summary>
    public class DrumSpin : MonoBehaviour
    {
        [SerializeField] private int chambers = 6;
        [SerializeField] private float stepTime = 0.22f;
        [SerializeField] private int reloadTurns = 2;

        private float from;
        private float to;
        private float start;
        private float duration;
        private float shown;

        private Vector3 seat;
        private Quaternion open = Quaternion.identity; // барабан откинут вбок на кронштейне

        /// <summary>Угол, к которому барабан сейчас доворачивается.</summary>
        public float Target => to;

        private void Awake()
        {
            seat = transform.localPosition;
            enabled = false;
        }

        /// <summary>Откинуть вбок: поворот вокруг оси кронштейна. 0 градусов — на месте.</summary>
        public void Swing(Vector3 hinge, float degrees)
        {
            open = Quaternion.Euler(0f, 0f, degrees);
            transform.localPosition = hinge + open * (seat - hinge);
            transform.localRotation = open * Quaternion.Euler(0f, 0f, enabled ? shown : to);
        }

        /// <summary>Подставить под руку следующее пустое гнездо.</summary>
        public void Next() => Turn(-360f / chambers, stepTime);

        /// <summary>Подать следующую камеру под ствол.</summary>
        public void Step() => Turn(360f / chambers, stepTime);

        /// <summary>Прокрутить барабан, пока его набивают: останавливается вместе с концом перезарядки.</summary>
        public void Reload(float seconds) => Turn(360f * reloadTurns, seconds * 0.9f);

        private void Turn(float angle, float seconds)
        {
            // Прошлый поворот считается доведённым: барабан всегда встаёт камерой напротив ствола
            from = to;
            to = from + angle;
            start = Time.time;
            duration = Mathf.Max(0.05f, seconds);
            enabled = true;
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - start) / duration);
            float angle = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f)
            {
                angle = from = to = Mathf.Repeat(to, 360f);
                enabled = false;
            }
            shown = angle;
            transform.localRotation = open * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
