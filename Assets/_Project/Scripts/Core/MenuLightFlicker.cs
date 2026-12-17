using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Главное меню: лампа на крыльце мерцает, иногда гаснет на мгновение.</summary>
    [RequireComponent(typeof(Light))]
    public class MenuLightFlicker : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 2.5f;
        [SerializeField] private float flicker = 0.35f;
        [SerializeField] private float dropoutChance = 0.006f;

        private Light lamp;
        private float dropoutUntil;

        private void Awake() => lamp = GetComponent<Light>();

        private void Update()
        {
            if (Time.unscaledTime < dropoutUntil)
            {
                lamp.intensity = baseIntensity * 0.1f;
                return;
            }
            if (Random.value < dropoutChance)
            {
                dropoutUntil = Time.unscaledTime + Random.Range(0.05f, 0.2f);
            }
            float noise = Mathf.PerlinNoise(Time.unscaledTime * 6f, 0.3f);
            lamp.intensity = baseIntensity * (1f - flicker + flicker * 2f * noise);
        }
    }
}
