using System.Collections;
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

        private const float RemindDelay = 5f; // после надписей о погоде и уровне опасности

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
            StartCoroutine(Remind());
        }

        /// <summary>Один раз, в начале рейда: очки остались с базы. Строка в ленте находок, бою не мешает.</summary>
        private IEnumerator Remind()
        {
            yield return new WaitForSeconds(RemindDelay);
            int points = progress.PointsToSpend;
            if (points > 0 && FindAnyObjectByType<Raid.RaidLocation>() != null) // не в бою за базу
            {
                PickupFeed.Tell(Resources.Load<Sprite>("UI/TouchIcons/bag"),
                    Loc.Format(IsTouch ? "ui.raid.points_note_touch" : "ui.raid.points_note", points));
            }
        }

        private static bool IsTouch => FindAnyObjectByType<TouchControlsVisibility>() != null; // на телефоне клавиши Tab нет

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
            if (progress.PointsToSpend > 0)
            {
                line += "   <color=#FFC94D>" + Loc.Format(IsTouch ? "ui.raid.xp_points_touch" : "ui.raid.xp_points", progress.PointsToSpend) + "</color>";
            }
            text.text = line;
        }
    }
}
