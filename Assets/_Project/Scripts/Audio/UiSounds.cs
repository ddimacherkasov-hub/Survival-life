using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Щелчки кнопок во всей игре разом: смотрит, на что нажали мышью или пальцем. К новым кнопкам и окнам
    /// ничего добавлять не нужно. Серая (недоступная) кнопка отвечает глухим звуком.
    /// </summary>
    public class UiSounds : MonoBehaviour
    {
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private EventSystem system;
        private PointerEventData pointer;

        private void Update()
        {
            if (EventSystem.current == null)
            {
                return;
            }
            Touchscreen touch = Touchscreen.current;
            if (touch != null)
            {
                foreach (var finger in touch.touches)
                {
                    if (finger.press.wasPressedThisFrame)
                    {
                        Press(finger.position.ReadValue());
                    }
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Press(mouse.position.ReadValue());
            }
        }

        private void Press(Vector2 position)
        {
            if (pointer == null || system != EventSystem.current)
            {
                system = EventSystem.current;
                pointer = new PointerEventData(system);
            }
            pointer.position = position;
            hits.Clear();
            system.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject == null)
            {
                return;
            }
            var target = hits[0].gameObject.GetComponentInParent<Selectable>();
            if (target == null)
            {
                return; // стик и кнопки боя — не меню
            }
            if (!target.IsInteractable())
            {
                SoundPlayer.PlayUi("ui_error");
            }
            else
            {
                SoundPlayer.PlayUi(IsBack(target.name) ? "ui_back" : "ui_click");
            }
        }

        private static bool IsBack(string buttonName)
        {
            foreach (string word in new[] { "Close", "Back", "Cancel", "Resume" })
            {
                if (buttonName.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return buttonName == "No";
        }
    }
}
