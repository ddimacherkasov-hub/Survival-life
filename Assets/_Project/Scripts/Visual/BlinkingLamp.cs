using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>Мигающий фонарь дорожников: материал «горит / не горит» и слабый свет рядом.</summary>
    public class BlinkingLamp : MonoBehaviour
    {
        [SerializeField] private Renderer lamp;
        [SerializeField] private Material lit;
        [SerializeField] private Material dark;
        [SerializeField] private Light glow;
        [SerializeField] private float period = 1.1f;
        [Range(0.1f, 0.9f)] [SerializeField] private float litShare = 0.5f;

        private bool on = true;

        private void Update()
        {
            bool now = Mathf.Repeat(Time.time, period) < period * litShare;
            if (now == on)
            {
                return;
            }
            on = now;
            lamp.sharedMaterial = on ? lit : dark;
            glow.enabled = on;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Renderer body, Material bright, Material off, Light light)
        {
            lamp = body;
            lit = bright;
            dark = off;
            glow = light;
        }
#endif
    }
}
