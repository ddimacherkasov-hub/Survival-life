using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Строка под здоровьем: «Ур. 7 · опыт 120/340 · +85 за рейд», и подсказка про свободные очки. Если в бою с боссом строка
    /// достаёт до таблички с его именем, она укорачивается: сначала прячутся очки, потом опыт за рейд.
    /// </summary>
    public class XpHud : MonoBehaviour
    {
        [SerializeField] private RaidXp raidXp;
        [SerializeField] private Text text;

        private const float RemindDelay = 5f; // после надписей о погоде и уровне опасности

        private const float PlateGap = 14f;

        private HeroProgress progress;
        private readonly string[] lines = new string[3]; // от полной к короткой
        private readonly float[] widths = new float[3];
        private int measuredSize;
        private int cut; // какая из них на экране
        private BossHealthBar[] bossBars;
        private float nextLook;
        private readonly Vector3[] corners = new Vector3[4];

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
            string line = lines[1] = progress.IsMaxLevel
                ? Loc.Format("ui.raid.xp_max", progress.Level, pending)
                : Loc.Format("ui.raid.xp", progress.Level, progress.Xp, progress.XpToNext, pending);
            if (progress.PointsToSpend > 0)
            {
                line += "   <color=#FFC94D>" + Loc.Format(IsTouch ? "ui.raid.xp_points_touch" : "ui.raid.xp_points", progress.PointsToSpend) + "</color>";
            }
            lines[0] = line;
            lines[2] = progress.IsMaxLevel
                ? Loc.Format("ui.raid.xp_max", progress.Level, pending)
                : Loc.Format("ui.raid.xp_short", progress.Level, progress.Xp, progress.XpToNext);
            measuredSize = 0;
            text.text = lines[cut];
        }

        private void LateUpdate()
        {
            if (text == null || lines[0] == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.5f; // вторая полоска появляется посреди боя
                bossBars = FindObjectsByType<BossHealthBar>();
            }
            int want = 0;
            if (PlateLeft(out float edge))
            {
                Measure();
                RectTransform rect = text.rectTransform;
                float scale = rect.lossyScale.x;
                rect.GetWorldCorners(corners);
                float room = (edge - corners[0].x) / scale - PlateGap;
                while (want < lines.Length - 1 && widths[want] > room)
                {
                    want++;
                }
            }
            if (want != cut)
            {
                cut = want;
                text.text = lines[cut];
            }
        }

        /// <summary>Левый край ближней таблички с именем босса. false — боя нет.</summary>
        private bool PlateLeft(out float edge)
        {
            edge = float.MaxValue;
            foreach (BossHealthBar bar in bossBars)
            {
                if (bar != null && bar.Shown && bar.Plate != null)
                {
                    bar.Plate.GetWorldCorners(corners);
                    edge = Mathf.Min(edge, corners[0].x);
                }
            }
            return edge < float.MaxValue;
        }

        private void Measure()
        {
            if (measuredSize == text.fontSize)
            {
                return;
            }
            measuredSize = text.fontSize;
            TextGenerationSettings settings = text.GetGenerationSettings(Vector2.zero);
            for (int i = 0; i < lines.Length; i++)
            {
                widths[i] = text.cachedTextGeneratorForLayout.GetPreferredWidth(lines[i], settings) / text.pixelsPerUnit;
            }
        }
    }
}
