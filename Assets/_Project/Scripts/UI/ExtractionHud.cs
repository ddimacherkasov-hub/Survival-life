using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Надпись «Эвакуация… 2.4» по центру экрана, пока герой стоит в зоне любого из выходов.
    /// </summary>
    public class ExtractionHud : MonoBehaviour
    {
        [SerializeField] private Text text;

        private ExtractionZone[] zones;

        private void Start()
        {
            zones = FindObjectsByType<ExtractionZone>();
        }

        private void Update()
        {
            if (text == null)
            {
                return;
            }

            ExtractionZone zone = null;
            foreach (ExtractionZone z in zones)
            {
                if (z != null && z.PlayerInside)
                {
                    zone = z;
                }
            }
            bool visible = zone != null;
            if (text.enabled != visible)
            {
                text.enabled = visible;
            }
            if (visible)
            {
                text.text = Loc.Format("ui.raid.extracting", zone.TimeLeft.ToString("0.0"));
            }
        }
    }
}
