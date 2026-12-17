using System;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Заглушка видеорекламы, пока не подключён рекламный SDK: затемнение на весь экран с отсчётом duration секунд
    /// (по реальному времени), потом — «досмотрел». «Пропустить» — без награды.
    /// </summary>
    public class RewardedAdsStub : RewardedAds
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text text;
        [SerializeField] private Button skipButton;
        [SerializeField] private Text skipLabel;
        [Min(0f)] [SerializeField] private float duration = 5f;

        private Action<bool> pending;
        private string placement;
        private float endTime;

        public override bool IsReady => true;
        public override bool IsShowing => pending != null;

        private void Start()
        {
            skipButton?.onClick.AddListener(() => Finish(false));
            if (skipLabel != null)
            {
                skipLabel.text = Loc.Get("ui.ads.skip");
            }
            if (root != null && pending == null)
            {
                root.SetActive(false);
            }
        }

        public override void Show(string where, Action<bool> done)
        {
            if (pending != null)
            {
                done?.Invoke(false); // уже показываем другую
                return;
            }
            pending = done ?? (_ => { });
            placement = where;
            endTime = Time.unscaledTime + duration;
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
            UpdateText();
        }

        private void Update()
        {
            if (pending == null)
            {
                return;
            }
            if (Time.unscaledTime >= endTime)
            {
                Finish(true);
                return;
            }
            UpdateText();
        }

        private void UpdateText()
        {
            if (text != null)
            {
                text.text = Loc.Format("ui.ads.playing", Mathf.CeilToInt(Mathf.Max(0f, endTime - Time.unscaledTime))) +
                            "\n<size=24>" + Loc.Get("ui.ads.stub") + " (" + placement + ")</size>";
            }
        }

        /// <summary>Досмотреть сразу (для тестов) или пропустить.</summary>
        public void Finish(bool watched)
        {
            if (pending == null)
            {
                return;
            }
            Action<bool> done = pending;
            pending = null;
            if (root != null)
            {
                root.SetActive(false);
            }
            done(watched);
        }

#if UNITY_EDITOR
        public void SetupInEditor(GameObject overlay, Text overlayText, Button skip, Text skipText)
        {
            root = overlay;
            text = overlayText;
            skipButton = skip;
            skipLabel = skipText;
        }
#endif
    }
}
