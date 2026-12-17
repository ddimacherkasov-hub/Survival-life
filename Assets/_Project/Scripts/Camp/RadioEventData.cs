using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Как отвечать на сигнал.</summary>
    public enum RadioEventType
    {
        /// <summary>Сигнал бедствия: выживший уходит на N часов и приводит к воротам спасённого (+ что нашёл).</summary>
        Distress,
        /// <summary>Потерянный караван: выживший уходит на N часов и приносит груз (риск ранения выше).</summary>
        Caravan,
        /// <summary>Тайник по координатам: герой сам идёт в рейд на указанную локацию — после возвращения тайник на складе.</summary>
        Cache,
    }

    /// <summary>
    /// Событие радиовышки (этап 8.3): что поймали в эфире и что за ответ. Data/RadioEvents/RE_*.asset,
    /// меню Survival Life → Create Default Radio Events. id хранится в сохранении — не менять.
    /// </summary>
    [CreateAssetMenu(fileName = "RE_New", menuName = "Survival Life/Radio Event")]
    public class RadioEventData : ScriptableObject
    {
        public string id;
        [Tooltip("Только для редактора")]
        public string devName;
        public string titleKey;
        [Tooltip("Перехват эфира (что слышно). {0} — локация тайника")]
        public string textKey;
        public RadioEventType type;

        [Header("Когда приходит")]
        [Tooltip("Нужен уровень радиовышки не ниже")]
        [Min(1)] public int minTowerLevel = 1;
        [Tooltip("Вес при выборе (больше — чаще)")]
        [Min(0)] public int weight = 10;
        [Tooltip("Сколько часов можно ответить (для тайника — сколько ждёт после «записать»)")]
        [Min(0.1f)] public float answerHours = 12f;

        [Header("Выживший (бедствие, караван)")]
        [Tooltip("Сколько часов реального времени идёт выживший")]
        [Min(0.01f)] public float tripHours = 4f;
        [Tooltip("Шанс ранения до учёта статов (меткость + сила, как у вылазок)")]
        [Range(0f, 1f)] public float injuryChance = 0.3f;
        [Tooltip("Сколько спасённых придёт к воротам (бедствие)")]
        [Min(0)] public int rescued;

        [Header("Награда")]
        public List<ItemStack> rewards = new List<ItemStack>();
    }
}
