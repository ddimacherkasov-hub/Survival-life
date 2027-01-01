using System.Collections.Generic;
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

        private const float Top = 140f;

        private ExtractionZone[] zones;
        private RaidTutorial tutorial;

        /// <summary>Низ надписи от верха экрана (0 — её нет).</summary>
        public float Bottom => text != null && text.enabled ? text.rectTransform.rect.height - text.rectTransform.anchoredPosition.y : 0f;

        private void Start()
        {
            tutorial = FindAnyObjectByType<RaidTutorial>();
            zones = FindObjectsByType<ExtractionZone>();
        }

        /// <summary>Ещё один выход появился посреди рейда (броневик).</summary>
        public void Add(ExtractionZone zone) => zones = new List<ExtractionZone>(zones) { zone }.ToArray();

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
                float plate = tutorial != null ? tutorial.PlateBottom : 0f; // под табличкой обучения, а не за ней
                text.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Max(Top, plate));
                text.text = Loc.Format(zone.WaitKey, zone.TimeLeft.ToString("0.0"));
            }
        }
    }
}
