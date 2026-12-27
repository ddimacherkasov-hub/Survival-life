using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Вид выхода из рейда: метка краской на земле (ExitMark.shader), труба с зелёным флажком на ветру и шашка с зелёным дымом — видно издалека.
    /// Один префаб на все локации (Resources/Effects/FX_Exit, меню Survival Life → Effects → Create Exit): заменяет ровный диск и столбик,
    /// которые ставит генератор, поэтому сцены пересоздавать не нужно. Нет префаба — остаются диск и столбик.
    /// </summary>
    public class ExitLook : MonoBehaviour
    {
        private const string PrefabPath = "Effects/FX_Exit";
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color ClosedPaint = new Color(0.72f, 0.2f, 0.14f);

        [SerializeField] private Material groundMaterial;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private Light glow;

        private Renderer mark;
        private MaterialPropertyBlock block;
        private float glowPower;
        private float shown = -1f;

        /// <summary>ring — диск генератора (станет меткой на земле), beacon — столбик (на его месте встанет флажок с шашкой).</summary>
        public static ExitLook Attach(Transform zone, Transform ring, float radius)
        {
            var prefab = Resources.Load<GameObject>(PrefabPath);
            if (prefab == null || ring == null || !ring.TryGetComponent(out Renderer disc))
            {
                return null;
            }
            Transform beacon = zone.Find("Beacon");
            Vector3 place = new Vector3(radius * 0.87f, 0f, -radius * 0.5f);
            if (beacon != null)
            {
                place = new Vector3(beacon.localPosition.x, 0f, beacon.localPosition.z);
                beacon.gameObject.SetActive(false);
            }
            var look = Instantiate(prefab, zone, false).GetComponent<ExitLook>();
            look.name = "ExitLook";
            look.transform.localPosition = place;
            look.mark = disc;
            disc.sharedMaterial = look.groundMaterial;
            ring.localScale = new Vector3(radius * 2f, ring.localScale.y, radius * 2f); // край метки — край зоны
            look.block = new MaterialPropertyBlock();
            look.Show(0f);
            return look;
        }

        private void Awake()
        {
            glowPower = glow != null ? glow.intensity : 0f;
            if (GameSettings.Quality == 0)
            {
                if (glow != null)
                {
                    glow.enabled = false;
                }
                if (smoke != null)
                {
                    var emission = smoke.emission;
                    emission.rateOverTimeMultiplier *= 0.5f;
                }
            }
        }

        /// <summary>Сколько герой уже прождал (0…1): круг заливается.</summary>
        public void Show(float progress)
        {
            if (Mathf.Approximately(progress, shown))
            {
                return;
            }
            shown = progress;
            block.SetFloat(ProgressId, progress);
            mark.SetPropertyBlock(block);
        }

        /// <summary>Закрытый выход: красный круг, без зелёного дыма и света.</summary>
        public void SetClosed(bool closed)
        {
            block.SetColor(ColorId, closed ? ClosedPaint : groundMaterial.GetColor(ColorId));
            mark.SetPropertyBlock(block);
            foreach (ParticleSystem part in GetComponentsInChildren<ParticleSystem>(true)) // дым и искры шашки
            {
                part.gameObject.SetActive(!closed);
            }
            if (glow != null)
            {
                glow.gameObject.SetActive(!closed);
            }
        }

        private void Update()
        {
            if (glow != null && glow.enabled)
            {
                glow.intensity = glowPower * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5f, 0.3f));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Material ground, ParticleSystem smokeSystem, Light light)
        {
            groundMaterial = ground;
            smoke = smokeSystem;
            glow = light;
        }
#endif
    }
}
