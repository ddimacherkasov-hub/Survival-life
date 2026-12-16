using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Простая вспышка взрыва: шар быстро раздувается и сдувается.</summary>
    public class ExplosionFlash : MonoBehaviour
    {
        [SerializeField] private float growTime = 0.12f;
        [SerializeField] private float shrinkTime = 0.25f;

        private float maxSize = 9f;
        private float startTime;

        public void Play(float diameter)
        {
            maxSize = diameter;
            startTime = Time.time;
            transform.localScale = Vector3.one * 0.2f;
        }

        private void Update()
        {
            float t = Time.time - startTime;
            float size;
            if (t < growTime)
            {
                size = Mathf.Lerp(0.2f, maxSize, t / growTime);
            }
            else if (t < growTime + shrinkTime)
            {
                size = Mathf.Lerp(maxSize, 0f, (t - growTime) / shrinkTime);
            }
            else
            {
                Destroy(gameObject);
                return;
            }
            transform.localScale = Vector3.one * size;
        }
    }
}
