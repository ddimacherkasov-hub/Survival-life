using System.Collections;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Карантинная плёнка (инфекционное отделение Больницы): мутная, сквозь неё проходишь и стреляешь,
    /// но не видно, кто за ней. Автоприцел не берёт цели за плёнкой, зомби за ней не замечают героя
    /// (кроме совсем близко — <see cref="SeeThroughDistance"/>). Коллайдер-триггер на слое TransparentFX:
    /// пули, NavMesh и карта его не замечают.
    /// </summary>
    public class QuarantineCurtain : MonoBehaviour
    {
        /// <summary>Слой плёнки (встроенный TransparentFX).</summary>
        public const int Layer = 1;

        /// <summary>Ближе этого сквозь плёнку видно силуэт.</summary>
        public const float SeeThroughDistance = 4f;

        [SerializeField] private Transform visual;

        private bool swaying;

        /// <summary>Есть ли плёнка между точками (взгляд и автоприцел).</summary>
        public static bool Blocks(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            if (d.sqrMagnitude < SeeThroughDistance * SeeThroughDistance)
            {
                return false;
            }
            return Physics.Linecast(from, to, 1 << Layer, QueryTriggerInteraction.Collide);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!swaying && visual != null && other.CompareTag("Player"))
            {
                StartCoroutine(Sway());
            }
        }

        private IEnumerator Sway()
        {
            // Плёнка колышется, когда сквозь неё проходишь
            swaying = true;
            Quaternion home = visual.localRotation;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                float fade = 1f - t / 1.2f;
                visual.localRotation = home * Quaternion.Euler(Mathf.Sin(t * 14f) * 12f * fade, 0f, 0f);
                yield return null;
            }
            visual.localRotation = home;
            swaying = false;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform visualTransform) => visual = visualTransform;
#endif
    }
}
