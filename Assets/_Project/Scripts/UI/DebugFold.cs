using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Отладочные кнопки базы свёрнуты в одну «Отладка»: нажал — столбец раскрылся слева, ещё раз — спрятался.
    /// В релизной сборке (не Development) кнопки нет вовсе.
    /// </summary>
    public class DebugFold : MonoBehaviour
    {
        [SerializeField] private Button toggle;
        [SerializeField] private Text label;
        [SerializeField] private GameObject tray;

        private void Start()
        {
            if (!Debug.isDebugBuild)
            {
                if (toggle != null)
                {
                    toggle.gameObject.SetActive(false);
                }
                SetOpen(false);
                return;
            }
            toggle?.onClick.AddListener(() => SetOpen(tray != null && !tray.activeSelf));
            SetOpen(false);
        }

        /// <summary>Ещё одна кнопка под последней в столбце (копия, чтобы не пересобирать сцену).</summary>
        public void Add(string text, UnityEngine.Events.UnityAction action)
        {
            if (!Debug.isDebugBuild || tray == null)
            {
                return;
            }
            Button last = null;
            float low = float.MaxValue, step = 0f;
            foreach (Button button in tray.GetComponentsInChildren<Button>(true))
            {
                float y = ((RectTransform)button.transform).anchoredPosition.y;
                if (button.transform.parent == tray.transform && y < low)
                {
                    step = last != null ? low - y : step;
                    low = y;
                    last = button;
                }
            }
            if (last == null)
            {
                return;
            }
            Button added = Instantiate(last, last.transform.parent);
            added.name = "DebugAdded";
            added.gameObject.SetActive(true);
            var rect = (RectTransform)added.transform;
            rect.anchoredPosition += Vector2.down * (step > 0f ? step : rect.rect.height + 8f);
            added.onClick = new Button.ButtonClickedEvent();
            added.onClick.AddListener(action);
            Text caption = added.GetComponentInChildren<Text>(true);
            if (caption != null)
            {
                caption.text = text;
            }
        }

        private void SetOpen(bool open)
        {
            if (tray != null)
            {
                tray.SetActive(open);
            }
            if (label != null)
            {
                label.text = Loc.Get("ui.base.debug_fold") + (open ? " ▴" : " ▾");
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Button toggleButton, Text toggleLabel, GameObject trayRoot)
        {
            toggle = toggleButton;
            label = toggleLabel;
            tray = trayRoot;
        }
#endif
    }
}
