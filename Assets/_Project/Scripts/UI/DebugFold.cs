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
