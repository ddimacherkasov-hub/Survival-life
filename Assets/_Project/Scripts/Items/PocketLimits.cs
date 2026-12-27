using System;
using System.Collections.Generic;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Карманы героя: патроны, гранаты и лечение лежат отдельно от рюкзака. У каждого вида свой предел, один и тот же на сборах
    /// и в рейде; чужой вид места не отнимает. У гранат есть ещё и общий предел на все виды вместе.
    /// Все пределы растут с навыком «Плотная укладка». Числа — <c>Resources/PocketLimits.asset</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "PocketLimits", menuName = "Survival Life/Pocket Limits")]
    public class PocketLimits : ScriptableObject
    {
        public const string ResourcePath = "PocketLimits";

        [Serializable]
        public class Entry
        {
            public ItemData item;
            [Min(1)] public int limit = 1;
            [Tooltip("Ключ текста «где взять»")]
            public string whereKey = "ui.pocket.where.loot";
        }

        [Tooltip("Сколько штук каждого вида можно нести без навыка. Порядок — как на экране рюкзака")]
        [SerializeField] private List<Entry> items = new List<Entry>();
        [Tooltip("Сколько гранат всех видов вместе можно нести без навыка")]
        [SerializeField] [Min(1)] private int throwableTotal = 6;
        [Tooltip("Предел для вида, которого нет в списке: патроны")]
        [SerializeField] [Min(1)] private int otherAmmo = 60;
        [Tooltip("Предел для вида, которого нет в списке: гранаты и лечение")]
        [SerializeField] [Min(1)] private int otherSupply = 3;

        /// <summary>Что лежит в карманах, по порядку для экрана.</summary>
        public IReadOnlyList<Entry> Items => items;

        /// <summary>Сколько гранат всех видов вместе можно нести сейчас.</summary>
        public int ThrowableTotal => Grow(throwableTotal);

        /// <summary>Unity держит загруженный ассет у себя: повторный вызов дешёвый.</summary>
        public static PocketLimits Load() => Resources.Load<PocketLimits>(ResourcePath);

        /// <summary>Лежит в кармане, а не в рюкзаке.</summary>
        public static bool InPocket(ItemData item)
        {
            return item != null && (item.category == ItemCategory.Ammo || item.category == ItemCategory.Throwable ||
                                    item.category == ItemCategory.Medical);
        }

        /// <summary>Сколько штук этого вида можно нести сейчас, с навыком (на базе — после HeroProgress.SetSettings).</summary>
        public int Of(ItemData item)
        {
            foreach (Entry entry in items)
            {
                if (entry.item == item)
                {
                    return Grow(entry.limit);
                }
            }
            return Grow(item.category == ItemCategory.Ammo ? otherAmmo : otherSupply);
        }

        /// <summary>
        /// Сколько штук ещё влезет. <paramref name="have"/> — сколько этого вида уже в кармане,
        /// <paramref name="throwables"/> — сколько там гранат всех видов вместе с ним.
        /// </summary>
        public int Room(ItemData item, int have, int throwables)
        {
            int room = Of(item) - have;
            if (item.category == ItemCategory.Throwable)
            {
                room = Mathf.Min(room, ThrowableTotal - throwables);
            }
            return Mathf.Max(0, room);
        }

        private static int Grow(int limit)
        {
            return Mathf.FloorToInt(limit * (1f + HeroProgress.Instance.Value(HeroSkills.Stacks)) + 0.001f);
        }
    }
}
