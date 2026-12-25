using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Клавиша Esc — одно правило на всю игру: открыто окно — закрыть верхнее (то, что открыли последним),
    /// окон нет — поставить паузу. Стоит рядом с паузой (рейд, база) и в главном меню (там паузы нет).
    /// </summary>
    public class EscapeKey : MonoBehaviour
    {
        private readonly List<IEscapeWindow> windows = new List<IEscapeWindow>();
        private readonly List<IEscapeWindow> open = new List<IEscapeWindow>(); // по порядку открытия, верхнее — последнее
        private PauseMenu pause;
        private bool collected;
        private bool armed;

        private void Awake()
        {
            pause = GetComponent<PauseMenu>();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (!armed || keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (IsOpen(open[i]))
                {
                    open[i].Escape();
                    return;
                }
            }
            if (pause != null)
            {
                pause.Open();
            }
        }

        private void LateUpdate()
        {
            if (!collected)
            {
                // Не в Start: часть окон ставится кодом в Start других объектов
                collected = true;
                foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    if (behaviour is IEscapeWindow window)
                    {
                        windows.Add(window);
                    }
                }
            }
            open.RemoveAll(window => !IsOpen(window));
            foreach (IEscapeWindow window in windows)
            {
                if (IsOpen(window) && !open.Contains(window))
                {
                    open.Add(window);
                }
            }
            // Пауза выключена — на экране комикс, Esc в нём «Пропустить». Включится — ждём следующего кадра
            armed = pause == null || pause.isActiveAndEnabled;
        }

        private static bool IsOpen(IEscapeWindow window) => window is MonoBehaviour behaviour && behaviour != null && window.IsOpen;
    }
}
