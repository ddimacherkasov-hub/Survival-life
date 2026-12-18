using SurvivalLife.UI;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>Отладка в редакторе.</summary>
    public static class DebugMenu
    {
        private const string TouchMenu = "Survival Life/Debug/Touch Controls in Editor";

        /// <summary>Показывать экранные кнопки телефона в редакторе на ПК (по умолчанию — нет, играем мышью).</summary>
        [MenuItem(TouchMenu)]
        private static void ToggleTouch()
        {
            bool on = PlayerPrefs.GetInt(TouchControlsVisibility.EditorPrefKey, 0) == 1;
            PlayerPrefs.SetInt(TouchControlsVisibility.EditorPrefKey, on ? 0 : 1);
            PlayerPrefs.Save();
            Debug.Log("[Survival Life] Экранные кнопки в редакторе: " + (on ? "выключены" : "включены") +
                      " (со следующего запуска Play).");
        }

        private const string PerfMenu = "Survival Life/Debug/Perf Overlay in Editor";

        /// <summary>Счётчик FPS и зомби в редакторе (в сборке он сам включается галочкой Development Build).</summary>
        [MenuItem(PerfMenu)]
        private static void TogglePerf()
        {
            bool on = PlayerPrefs.GetInt(PerfOverlay.EditorPrefKey, 0) == 1;
            PlayerPrefs.SetInt(PerfOverlay.EditorPrefKey, on ? 0 : 1);
            PlayerPrefs.Save();
            Debug.Log("[Survival Life] Счётчик FPS в редакторе: " + (on ? "выключен" : "включён") + " (со следующего Play).");
        }

        [MenuItem(PerfMenu, true)]
        private static bool TogglePerfValidate()
        {
            Menu.SetChecked(PerfMenu, PlayerPrefs.GetInt(PerfOverlay.EditorPrefKey, 0) == 1);
            return true;
        }

        [MenuItem(TouchMenu, true)]
        private static bool ToggleTouchValidate()
        {
            Menu.SetChecked(TouchMenu, PlayerPrefs.GetInt(TouchControlsVisibility.EditorPrefKey, 0) == 1);
            return true;
        }
    }
}
