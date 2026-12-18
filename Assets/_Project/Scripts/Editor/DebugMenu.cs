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

        [MenuItem(TouchMenu, true)]
        private static bool ToggleTouchValidate()
        {
            Menu.SetChecked(TouchMenu, PlayerPrefs.GetInt(TouchControlsVisibility.EditorPrefKey, 0) == 1);
            return true;
        }
    }
}
