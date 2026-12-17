using System.Collections;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Коротко подсвечивает объект цветом при получении урона.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class HitFlash : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Color flashColor = Color.white;
        [SerializeField] private float duration = 0.08f;

        private Health health;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private Coroutine routine;

        private void Awake()
        {
            health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        /// <summary>Заново собрать, что мигает (на персонажа повесили 3D-модель).</summary>
        public void Refresh() => renderers = GetComponentsInChildren<Renderer>();

        private void OnEnable() => health.Damaged += OnDamaged;

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            Clear();
        }

        private void OnDamaged(float amount)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
            }
            routine = StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            block.SetColor(BaseColorId, flashColor);
            foreach (Renderer r in renderers)
            {
                if (r != null)
                {
                    r.SetPropertyBlock(block);
                }
            }

            yield return new WaitForSeconds(duration);

            Clear();
            routine = null;
        }

        private void Clear()
        {
            if (renderers == null)
            {
                return;
            }
            foreach (Renderer r in renderers)
            {
                if (r != null)
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
