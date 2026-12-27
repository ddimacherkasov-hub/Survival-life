using System;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Числа первого рейда на ферму (<see cref="FarmLesson"/>): что лежит в ящиках и какие мертвецы приходят на урок.
    /// Ассет — Data/Locations/FarmLesson.asset, создаёт Survival Life → Raid → Setup Farm Lesson.
    /// </summary>
    [CreateAssetMenu(fileName = "FarmLesson", menuName = "Survival Life/Farm Lesson")]
    public class FarmLessonSettings : ScriptableObject
    {
        [Serializable]
        public class Kit
        {
            public ItemStack[] items = new ItemStack[0];
        }

        [Header("Ящики")]
        [Tooltip("Что в ящиках, в том порядке, в каком их открывают. Хватает на огород, частокол и колодец на базе")]
        public Kit[] kits = new Kit[0];
        [Tooltip("Сколько ящиков обыскать по заданию")]
        [Min(1)] public int cratesToSearch = 3;

        [Header("Мертвецы урока (доля от обычного ходока)")]
        [Range(0.1f, 1f)] public float zombieHealth = 0.5f;
        [Range(0.1f, 1f)] public float zombieSpeed = 0.5f;
        [Range(0f, 1f)] public float zombieDamage = 0.35f;
        [Tooltip("Через сколько секунд приходит следующий, если нужен")]
        [Min(0f)] public float zombieDelay = 1.5f;

        [Header("Погибнуть нельзя")]
        [Tooltip("Ниже этой доли здоровье героя и спасённого не опускается")]
        [Range(0.05f, 1f)] public float lowestHealth = 0.4f;
        [Tooltip("Здоровья меньше этой доли — урок «Перевяжи рану»")]
        [Range(0.1f, 1f)] public float healLessonBelow = 0.85f;
        [Tooltip("Патроны кончились, а стрелять ещё учимся — столько появится в кармане")]
        [Min(0)] public int spareAmmo = 12;
    }
}
