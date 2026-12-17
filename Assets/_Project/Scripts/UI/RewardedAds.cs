using System;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Видеореклама за награду. Окна вызывают <see cref="Show"/> и выдают награду, только если пришло true
    /// (досмотрел). Сейчас на сцене — заглушка <see cref="RewardedAdsStub"/>; настоящий сервис (Unity LevelPlay и т.п.)
    /// подключается наследником этого класса — окна менять не придётся.
    /// </summary>
    public abstract class RewardedAds : MonoBehaviour
    {
        /// <summary>Реклама загружена и её можно показать.</summary>
        public abstract bool IsReady { get; }

        /// <summary>Идёт показ.</summary>
        public abstract bool IsShowing { get; }

        /// <summary>Показать рекламу; done(true) — досмотрел, награду выдать; done(false) — закрыл или ошибка.</summary>
        /// <param name="placement">Место показа (для аналитики): «trader_special»...</param>
        public abstract void Show(string placement, Action<bool> done);
    }
}
