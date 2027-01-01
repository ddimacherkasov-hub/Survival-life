using System.Collections;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Главные ворота завода. Том запер их в девятую ночь; открывает их только конец «Ночной смены» (<see cref="WorksConvoy"/>).
    /// Створки расходятся наружу. Герою за ворота нельзя: остаётся низкая невидимая преграда, пули над ней пролетают.
    /// </summary>
    public class WorksGate : MonoBehaviour
    {
        [SerializeField] private Transform left, right;
        [SerializeField] private BoxCollider block;
        [SerializeField] private float angle = 104f, seconds = 4.5f;
        [Tooltip("Высота преграды, когда ворота открыты, м")]
        [SerializeField] private float lowBlock = 0.9f;

        public bool IsOpen { get; private set; }
        /// <summary>Створки разошлись до конца.</summary>
        public bool IsWide { get; private set; }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }
            IsOpen = true;
            StartCoroutine(Swing());
        }

        private IEnumerator Swing()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                Turn(Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            Turn(1f);
            Vector3 size = block.size, centre = block.center;
            centre.y += (lowBlock - size.y) * 0.5f;
            size.y = lowBlock;
            block.size = size;
            block.center = centre;
            IsWide = true;
        }

        private void Turn(float share)
        {
            left.localRotation = Quaternion.Euler(0f, -angle * share, 0f);
            right.localRotation = Quaternion.Euler(0f, angle * share, 0f);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform leftLeaf, Transform rightLeaf, BoxCollider stop)
        {
            left = leftLeaf;
            right = rightLeaf;
            block = stop;
        }
#endif
    }
}
