using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Строка про выжившего в рейде (под надписью выхода): «Кто-то зовёт на помощь», «Развязываю…»,
    /// «Выживший с тобой: 64/80», «Выживший отстал», «Выживший погиб». Текст создаётся кодом.
    /// </summary>
    public class RescueHud : MonoBehaviour
    {
        private const float DeadMessageTime = 5f;

        [SerializeField] private RescueSpawner spawner;

        private const float Top = 240f;

        private Text text;
        private ExtractionHud leaving;
        private float deadUntil;
        private RescueSurvivor watched;

        private void Awake()
        {
            var go = new GameObject("RescueText", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -Top);
            rect.sizeDelta = new Vector2(1100f, 60f);
            text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 38;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.55f, 0.85f, 1f);
            text.raycastTarget = false;
            UiText.Track(text);
            go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            text.text = string.Empty;
        }

        private void OnDestroy()
        {
            if (watched != null)
            {
                watched.Died -= OnSurvivorDied;
            }
        }

        private void Update()
        {
            RescueSurvivor s = spawner != null ? spawner.Survivor : null;
            if (s != watched)
            {
                if (watched != null)
                {
                    watched.Died -= OnSurvivorDied;
                }
                watched = s;
                if (watched != null)
                {
                    watched.Died += OnSurvivorDied;
                }
            }
            text.text = CurrentLine(s);
            if (text.text.Length > 0)
            {
                if (leaving == null)
                {
                    leaving = FindAnyObjectByType<ExtractionHud>();
                }
                text.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Max(Top, leaving != null ? leaving.Bottom : 0f));
            }
        }

        private void OnSurvivorDied() => deadUntil = Time.time + DeadMessageTime;

        private string CurrentLine(RescueSurvivor s)
        {
            if (s == null)
            {
                return string.Empty;
            }
            if (s.IsDead)
            {
                return Time.time < deadUntil ? Loc.Get("ui.raid.rescue.dead") : string.Empty;
            }
            if (s.IsCaptive)
            {
                if (s.PlayerFreeing)
                {
                    return Loc.Format("ui.raid.rescue.freeing", Mathf.RoundToInt(s.FreeProgress * 100f));
                }
                return s.PlayerInCallRange ? Loc.Get("ui.raid.rescue.call") : string.Empty;
            }
            if (s.IsFollowing)
            {
                if (s.IsWaiting)
                {
                    return Loc.Format("ui.raid.rescue.waiting", s.Person.DisplayName);
                }
                return Loc.Format("ui.raid.rescue.following", s.Person.DisplayName, Mathf.CeilToInt(s.Health.Current), Mathf.RoundToInt(s.Health.Max));
            }
            return string.Empty;
        }
    }
}
