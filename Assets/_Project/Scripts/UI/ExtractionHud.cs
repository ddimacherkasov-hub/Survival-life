using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Надпись «Эвакуация… 2.4» по центру экрана, пока герой стоит в зоне выхода.
    /// </summary>
    public class ExtractionHud : MonoBehaviour
    {
        [SerializeField] private ExtractionZone zone;
        [SerializeField] private Text text;

        private void Update()
        {
            if (zone == null || text == null)
            {
                return;
            }

            bool visible = zone.PlayerInside;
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
