using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Строка под здоровьем: «Ур. 7 · опыт 120/340 · +85 за рейд», и подсказка про свободные очки.</summary>
    public class XpHud : MonoBehaviour
    {
        [SerializeField] private RaidXp raidXp;
        [SerializeField] private Text text;

        private HeroProgress progress;

        private void Start()
        {
            progress = HeroProgress.Instance;
            progress.Changed += Refresh;
            GameSettings.Changed += Refresh; // в строке есть клавиша рюкзака
            if (raidXp != null)
            {
                raidXp.Changed += Refresh;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Refresh;
            if (progress != null)
            {
                progress.Changed -= Refresh;
            }
            if (raidXp != null)
            {
                raidXp.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            if (text == null || progress == null)
            {
                return;
            }
            int pending = raidXp != null ? raidXp.Pending : 0;
            string line = progress.IsMaxLevel
                ? Loc.Format("ui.raid.xp_max", progress.Level, pending)
                : Loc.Format("ui.raid.xp", progress.Level, progress.Xp, progress.XpToNext, pending);
            if (progress.UnspentPoints > 0)
            {
                bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null; // на телефоне клавиши Tab нет
                line += "   " + Loc.Format(touch ? "ui.raid.xp_points_touch" : "ui.raid.xp_points", progress.UnspentPoints);
            }
            text.text = line;
        }
    }
}
