using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Core
{
    public enum ComicTextKind { Caption, Say, Shout, Think, Note }

    /// <summary>Надпись поверх рисунка: табличка или пузырь на картинке пустые, буквы ставит игра на языке из настроек.</summary>
    [Serializable]
    public class ComicText
    {
        public string key;
        public ComicTextKind kind;
        [Tooltip("Кегль в пикселях страницы; длинный перевод ужимается сам")]
        public float size = 18f;
        [Tooltip("Наклон, градусы против часовой стрелки")]
        public float angle;
        [Tooltip("Выровнять по левому краю (иначе по центру)")]
        public bool left;
        [Tooltip("Светлые буквы (на тёмном фоне)")]
        public bool light;
        [Tooltip("Только для этого языка (ru, uk, en): у табличек ширина своя. Пусто — для всех")]
        public string language;
        public Rect box;
    }

    /// <summary>Кусочек рисунка, который в другом языке нарисован иначе: «БАХ!» и «BANG!», вывеска, ширина таблички.</summary>
    [Serializable]
    public class ComicPatch
    {
        public string language;
        public Texture2D image;
        public Rect box;
    }

    /// <summary>Один рисунок комикса. Рамка — в пикселях экрана комикса, у надписей и кусочков — от угла рисунка.</summary>
    [Serializable]
    public class ComicPanel
    {
        public Texture2D image;
        public Rect box;
        [Tooltip("Вспышка при появлении (выстрел)")]
        public bool flash;
        [Tooltip("Рисунок вздрагивает (удар); отключается вместе с тряской камеры")]
        public bool shake;
        public List<ComicText> texts = new List<ComicText>();
        public List<ComicPatch> patches = new List<ComicPatch>();
    }

    /// <summary>Один экран: ряд рисунков страницы, появляются по одному.</summary>
    [Serializable]
    public class ComicPage
    {
        public Vector2 size;
        public List<ComicPanel> panels = new List<ComicPanel>();
    }

    /// <summary>
    /// Комикс. Лежит в Resources/Comics, собирает меню Survival Life → Comics → Build Comics из Art/Comics/&lt;имя&gt;.
    /// <c>intro</c> — при новой игре; имя как id локации — после первой победы над её боссом.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Comic", fileName = "Comic")]
    public class ComicData : ScriptableObject
    {
        public const string Folder = "Comics/";
        public const string Intro = "intro";

        public List<ComicPage> pages = new List<ComicPage>();
        [Tooltip("Секунд на появление рисунка")]
        [Min(0f)] public float fadeTime = 0.35f;
        [Tooltip("Надпись на кнопке последнего экрана")]
        public string lastButtonKey = "ui.pause.resume";
    }
}
