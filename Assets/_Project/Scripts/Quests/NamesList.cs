using System;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// «Семь имён»: шестеро беженцев из папки приёма. По порядку: примета (names.trait_N), вещь (names.thing_N) и имя (names.who_N), N — с единицы.
    /// Седьмая примета (names.trait_7) — без вещи. Порядок людей хранится в сохранениях номерами (names_item:N, names_put:N), не менять.
    /// Ассет Resources/NamesList собирает Survival Life → Raid → Build Seven Names.
    /// </summary>
    public class NamesList : ScriptableObject
    {
        public const string ResourcePath = "NamesList";

        [Serializable]
        public class Person
        {
            [Tooltip("Картинка вещи")]
            public Sprite icon;
        }

        public Person[] people = new Person[0];
        [Tooltip("В каком порядке вещи лежат в окне")]
        public int[] shown = new int[0];

        public static NamesList Load() => Resources.Load<NamesList>(ResourcePath);

        public static string Trait(int row) => "names.trait_" + (row + 1);
        public static string Thing(int thing) => "names.thing_" + (thing + 1);
        public static string Who(int thing) => "names.who_" + (thing + 1);
    }
}
