using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.UI;
using SurvivalLife.Localization;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Бенно, машинист насосов, муж Марты. Держал воду, пока люди шли тоннелем, и не ушёл. В насосной его жетон и письмо. Окно даёт прочесть
    /// письмо и решить: отдать Марте или сказать, что ничего не нашёл. Награда одна, меняются слова Марты на крышах и запись в дневнике.
    /// Решают один раз; закрыл окно — письмо лежит, где лежало.
    /// </summary>
    public partial class CityList
    {
        private const float MartaTalk = 4f;

        [Header("Бенно")]
        [SerializeField] private Transform benno;
        [Tooltip("Само письмо: после выбора его нет, Бенно остаётся")]
        [SerializeField] private Transform bennoPage;
        [Tooltip("Здесь спускаются в тоннель: наверху значок на карте стоит у ворот")]
        [SerializeField] private Transform tunnelGate;

        private CityWaterWindow letter;
        private LowerLevel tunnel;
        private bool bennoArmed = true, markedBelow, martaSpoke;

        /// <summary>Для проверок.</summary>
        public Transform Benno => benno;
        public CityWaterWindow Letter => letter;

        private void ShowBenno()
        {
            benno.gameObject.SetActive(true);
            map.AddMark(tunnelGate, "page", "ui.map.legend.benno");
            tunnel = FindAnyObjectByType<LowerLevel>();
        }

        private void TickBenno()
        {
            if (benno.gameObject.activeSelf && bennoPage.gameObject.activeSelf)
            {
                if (!markedBelow && tunnel != null && tunnel.IsBelow)
                {
                    MarkBelow();
                }
                bool near = Near(benno, reach);
                if (!near && !Near(benno, reach + 1.5f))
                {
                    bennoArmed = true;
                }
                else if (near && bennoArmed)
                {
                    bennoArmed = false;
                    letter = letter != null ? letter : gameObject.AddComponent<CityWaterWindow>();
                    SoundPlayer.PlayAt("pickup", benno.position);
                    letter.OpenLetter(Decide);
                }
            }
            int choice = Session.GetStat(CityStory.StatLetter);
            if (!martaSpoke && !speaking && choice > 0 && !CityStory.IsDry && CityStory.Is(CityStory.StatMarta) && Flat(hero.position - martaHome.at).magnitude < MartaTalk)
            {
                martaSpoke = true;
                StartCoroutine(Lines("ui.raid.marta_letter_" + choice));
            }
        }

        /// <summary>Внизу у карты свой снимок и свои значки.</summary>
        private void MarkBelow()
        {
            foreach (RaidMap one in FindObjectsByType<RaidMap>())
            {
                if (one != map && one.IsReady)
                {
                    markedBelow = true;
                    one.AddMark(benno, "page", "ui.map.legend.benno");
                }
            }
        }

        private void Decide(int choice)
        {
            foreach (RaidMap one in FindObjectsByType<RaidMap>(FindObjectsInactive.Include))
            {
                one.RemoveMark(benno);
                one.RemoveMark(tunnelGate);
            }
            bennoPage.gameObject.SetActive(false);
            Session.AddStat(CityStory.StatLetter, choice);
            Saved(CityStory.StatBenno);
            StartCoroutine(Lines("ui.raid.benno_" + choice, "ui.raid.benno_token"));
        }

#if UNITY_EDITOR
        public void SetupTunnelInEditor(Transform place, Transform page, Transform gate)
        {
            benno = place;
            bennoPage = page;
            tunnelGate = gate;
        }
#endif
    }
}
