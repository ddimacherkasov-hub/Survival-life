using System.Collections;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Закопанная вещь на минном поле («Семь имён», <see cref="SevenNames"/>). Сначала не видно ничего; щуп нашёл — проступает рыхлая земля;
    /// постоял над ней — земля раскидана, чемодан наверху.
    /// </summary>
    public class BuriedThing : MonoBehaviour
    {
        private const float ShowTime = 0.5f, DigTime = 0.55f, Deep = 0.75f;

        [SerializeField] private HoldSpot spot;
        [SerializeField] private Transform mound, view;

        private Vector3 moundSize, viewPlace;
        private bool ready;

        public HoldSpot Spot => spot;
        public bool Shown { get; private set; }
        public bool Dug { get; private set; }

        public void Bury()
        {
            if (!ready)
            {
                ready = true;
                moundSize = mound.localScale;
                viewPlace = view.localPosition;
            }
            mound.gameObject.SetActive(false);
            view.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (!Shown)
            {
                Shown = true;
                StartCoroutine(Rise());
            }
        }

        private IEnumerator Rise()
        {
            mound.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / ShowTime)
            {
                mound.localScale = Vector3.Scale(moundSize, new Vector3(1f, Mathf.SmoothStep(0.05f, 1f, t), 1f));
                yield return null;
            }
            mound.localScale = moundSize;
        }

        public void Dig()
        {
            Dug = true;
            StartCoroutine(Lift());
        }

        private IEnumerator Lift()
        {
            view.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / DigTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                mound.localScale = Vector3.Scale(moundSize, new Vector3(1f + 0.25f * k, 1f - 0.75f * k, 1f + 0.25f * k));
                view.localPosition = viewPlace + Vector3.down * (Deep * (1f - k)) + Vector3.up * (0.25f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            view.localPosition = viewPlace;
        }

#if UNITY_EDITOR
        public void SetupInEditor(HoldSpot place, Transform soil, Transform thing)
        {
            spot = place;
            mound = soil;
            view = thing;
        }
#endif
    }
}
