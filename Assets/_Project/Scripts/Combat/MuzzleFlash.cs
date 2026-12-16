using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Короткая вспышка у ствола при выстреле. Вешается на дочерний объект героя с Renderer.
    /// </summary>
    public class MuzzleFlash : MonoBehaviour
    {
        [SerializeField] private Renderer flashRenderer;
        [SerializeField] private float duration = 0.05f;
        [SerializeField] private Vector2 sizeRange = new Vector2(0.3f, 0.5f);

        private float hideTime;

        private void Awake()
        {
            if (flashRenderer == null)
            {
                flashRenderer = GetComponent<Renderer>();
            }
            if (flashRenderer != null)
            {
                flashRenderer.enabled = false;
            }
        }

        public void Flash(Vector3 position, Vector3 direction)
        {
            if (flashRenderer == null)
            {
                return;
            }

            transform.position = position;
            if (direction.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            }
            float size = Random.Range(sizeRange.x, sizeRange.y);
            transform.localScale = new Vector3(size, size, size * 1.6f);
            flashRenderer.enabled = true;
            hideTime = Time.time + duration;
        }

        private void LateUpdate()
        {
            if (flashRenderer != null && flashRenderer.enabled && Time.time >= hideTime)
            {
                flashRenderer.enabled = false;
            }
        }
    }
}
