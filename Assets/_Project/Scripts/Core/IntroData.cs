using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Один экран вступления: текст по ключу Loc и (позже) картинка комикса.</summary>
    [Serializable]
    public class IntroSlide
    {
        public string textKey = "intro.1";
        [Tooltip("Картинка комикса (пока пусто — только текст на тёмном фоне)")]
        public Sprite image;
        [Tooltip("Крупный текст по центру (например «БАМ.»)")]
        public bool big;
        public Color textColor = new Color(0.92f, 0.9f, 0.85f);
        [Tooltip("Вспышка экрана при появлении (выстрел)")]
        public bool flash;
    }

    /// <summary>
    /// Вступление при новой игре (сюжет — Docs/03_Story). Лежит в Resources/Intro.asset
    /// (создаёт меню Survival Life → Create Intro). Нет ассета — «Новая игра» сразу ведёт на базу.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Intro", fileName = "Intro")]
    public class IntroData : ScriptableObject
    {
        public const string ResourcePath = "Intro";

        public List<IntroSlide> slides = new List<IntroSlide>();
        [Tooltip("Секунд на проявление текста")]
        [Min(0f)] public float fadeTime = 0.8f;
    }
}
