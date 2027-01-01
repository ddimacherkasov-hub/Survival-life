using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalLife.Raid
{
    /// <summary>Помощь, которую зовут раз за рейд: ракетница Элиаса, «Рейс домой», броневик. Новый вызов — новый класс и строка в <see cref="RaidCalls"/>.Order.</summary>
    public interface IRaidCall
    {
        /// <summary>id подарка: по нему берутся имя и описание (gift.&lt;id&gt;.name, .about).</summary>
        string GiftId { get; }
        /// <summary>id клавиши на ПК (<see cref="Core.KeyBindings"/>).</summary>
        string KeyId { get; }
        Sprite Icon { get; }
        bool Used { get; }
        /// <summary>Позвать. false — сейчас нельзя: надпись говорит почему.</summary>
        bool TryCall();
    }

    /// <summary>
    /// Кнопка «Вызов»: на телефоне три отдельные ячейки не помещаются, поэтому когда вызовов два и больше, ячейка одна и открывает выбор
    /// (<see cref="RaidCallWindow"/>). Один вызов работает сразу. На ПК у каждого своя клавиша, на геймпаде крестовина влево — то же, что кнопка.
    /// </summary>
    public class RaidCalls : MonoBehaviour
    {
        private static readonly string[] Order = { "flare", "haul", "apc" };

        private const float TipAfter = 36f; // после подсказок самих вызовов

        private readonly List<IRaidCall> all = new List<IRaidCall>();
        private RaidCallWindow window;
        private InputAction action;

        /// <summary>Что у героя есть, всегда в одном порядке.</summary>
        public IReadOnlyList<IRaidCall> All
        {
            get
            {
                GetComponents(all);
                all.Sort((a, b) => Array.IndexOf(Order, a.KeyId).CompareTo(Array.IndexOf(Order, b.KeyId)));
                return all;
            }
        }

        public RaidCallWindow Window => window;

        public int Left
        {
            get
            {
                int left = 0;
                foreach (IRaidCall call in All)
                {
                    left += call.Used ? 0 : 1;
                }
                return left;
            }
        }

        /// <summary>Каждый вызов ставит это на героя сам.</summary>
        public static void Attach(GameObject hero)
        {
            if (!hero.TryGetComponent(out RaidCalls _))
            {
                hero.AddComponent<RaidCalls>();
            }
        }

        private void Awake()
        {
            window = gameObject.AddComponent<RaidCallWindow>();
            action = new InputAction("RaidCalls", InputActionType.Button, "<Gamepad>/dpad/left");
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(TipAfter);
            if (All.Count > 1 && FindAnyObjectByType<TouchControlsVisibility>() != null)
            {
                RaidNotice.ShowOnce("calls", Loc.Get("ui.calls.tip"), 7f); // было две ячейки, стала одна
            }
        }

        private void OnEnable() => action.Enable();

        private void OnDisable() => action.Disable();

        private void OnDestroy() => action.Dispose();

        private void Update()
        {
            if (action.WasPressedThisFrame() && !window.Busy)
            {
                Press();
            }
        }

        /// <summary>Нажали «Вызов».</summary>
        public void Press()
        {
            if (Time.timeScale <= 0f || window.IsOpen)
            {
                return;
            }
            if (All.Count == 1)
            {
                all[0].TryCall();
            }
            else if (all.Count > 1)
            {
                window.Open(all.ToArray());
            }
        }
    }
}
