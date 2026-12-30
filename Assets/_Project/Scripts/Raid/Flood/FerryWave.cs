using System;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Волна Паромщика: гребень бежит по красной полосе и бьёт, когда докатился до героя. За ящиком не достанет: полоса уже
    /// обрезана о преграду.
    /// </summary>
    public class FerryWave : MonoBehaviour
    {
        [SerializeField] private ParticleSystem spray;

        private Transform hero;
        private Action hit;
        private Vector3 from, way;
        private float length, half, speed, gone;
        private bool done;

        public void Run(Vector3 start, Vector3 direction, float distance, float width, float metresPerSecond, Transform target, Action onHit)
        {
            from = new Vector3(start.x, 0f, start.z);
            way = direction;
            length = distance;
            half = width * 0.5f;
            speed = metresPerSecond;
            hero = target;
            hit = onHit;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            if (spray != null)
            {
                spray.Play();
            }
        }

        private void Update()
        {
            gone += speed * Time.deltaTime;
            float share = Mathf.Clamp01(gone / length);
            transform.position = from + way * Mathf.Min(gone, length);
            // Растёт из-под весла, в конце опадает
            transform.localScale = new Vector3(1f, Mathf.Clamp01(share * 7f) * Mathf.Clamp01((1f - share) * 5f), 1f);
            if (!done && hero != null)
            {
                Vector3 d = hero.position - from;
                d.y = 0f;
                float along = Vector3.Dot(d, way);
                if (along >= 0f && along <= gone && along <= length + 0.3f)
                {
                    if ((d - way * along).magnitude <= half + 0.35f && along >= gone - 2.5f)
                    {
                        done = true;
                        hit?.Invoke();
                    }
                }
            }
            if (gone >= length)
            {
                if (spray != null)
                {
                    spray.transform.SetParent(null, true);
                    spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    Destroy(spray.gameObject, 1.5f);
                }
                Destroy(gameObject);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(ParticleSystem drops) => spray = drops;
#endif
    }
}
