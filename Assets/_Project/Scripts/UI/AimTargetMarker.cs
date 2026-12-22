using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Метка под врагом, на которого сейчас наведён автоприцел: четыре дуги, медленно крутятся.
    /// Под крупным врагом метка шире — иначе её закрывают ноги. Вид — шейдер SurvivalLife/AttackZone.
    /// </summary>
    public class AimTargetMarker : MonoBehaviour
    {
        private const float BodyMargin = 1.4f; // во сколько раз метка шире тела

        private static readonly int ZoneId = Shader.PropertyToID("_Zone");
        private static readonly int KindId = Shader.PropertyToID("_Kind");

        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private float heightOffset = 0.03f;
        [SerializeField] private float spinSpeed = 90f;

        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private Vector3 baseScale;
        private Health shown;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            baseScale = transform.localScale;
        }

        private void LateUpdate()
        {
            Health target = shooter != null ? shooter.CurrentTarget : null;
            bool visible = target != null;

            foreach (Renderer r in renderers)
            {
                r.enabled = visible;
            }

            if (!visible)
            {
                shown = null;
                return;
            }

            if (target != shown)
            {
                shown = target;
                Fit(target);
            }

            Vector3 position = target.transform.position;
            position.y = heightOffset;
            transform.position = position;
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        }

        private void Fit(Health target)
        {
            float size = baseScale.x;
            if (target.TryGetComponent(out CapsuleCollider body))
            {
                size = Mathf.Max(size, body.radius * 2f * target.transform.lossyScale.x * BodyMargin);
            }
            transform.localScale = new Vector3(size, baseScale.y, size);
            block.SetVector(ZoneId, new Vector4(size * 0.5f, size * 0.5f, 1f, 1f));
            block.SetFloat(KindId, 2f);
            foreach (Renderer r in renderers)
            {
                r.SetPropertyBlock(block);
            }
        }
    }
}
