using System.Collections;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Манекен для проверки стрельбы: мигает при попадании, «умирает» и через пару секунд возвращается.
    /// Позже заменится настоящим зомби.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TargetDummy : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private float respawnDelay = 2.5f;
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField] private float hitFlashDuration = 0.08f;

        private Health health;
        private Renderer[] renderers;
        private Collider[] colliders;
        private MaterialPropertyBlock propertyBlock;
        private Coroutine flashRoutine;

        private void Awake()
        {
            health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            propertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void OnDamaged(float amount)
        {
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }
            flashRoutine = StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            propertyBlock.SetColor(BaseColorId, hitFlashColor);
            foreach (Renderer r in renderers)
            {
                r.SetPropertyBlock(propertyBlock);
            }

            yield return new WaitForSeconds(hitFlashDuration);

            foreach (Renderer r in renderers)
            {
                r.SetPropertyBlock(null);
            }
            flashRoutine = null;
        }

        private void OnDied()
        {
            SetVisible(false);
            StartCoroutine(Respawn());
        }

        private IEnumerator Respawn()
        {
            yield return new WaitForSeconds(respawnDelay);
            health.ResetHealth();
            SetVisible(true);
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in renderers)
            {
                r.enabled = visible;
                if (visible)
                {
                    r.SetPropertyBlock(null);
                }
            }
            foreach (Collider c in colliders)
            {
                c.enabled = visible;
            }
        }
    }
}
