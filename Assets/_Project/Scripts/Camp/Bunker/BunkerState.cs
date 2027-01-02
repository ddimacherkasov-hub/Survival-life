using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Бункер в сохранении лагеря (с версии 49): клетки, шахта, дела и уровни, которые он помнит с фермы.</summary>
    [Serializable]
    public class BunkerState
    {
        [Tooltip("Переехали: этаж −1 расставлен")]
        public bool settled;
        [Tooltip("До какого этажа доходит шахта лифта")]
        public int depth = 1;
        [Tooltip("Сколько выкопано под шахтой, 0–1")]
        public float pit;
        [Tooltip("Всё, что не порода")]
        public List<BunkerCell> cells = new List<BunkerCell>();
        public List<BunkerJob> jobs = new List<BunkerJob>();
        [Tooltip("Что делают в мастерской и лазарете: lotId — клетка")]
        public List<LotState> crafts = new List<LotState>();
        [Tooltip("Уроки в тире")]
        public List<BunkerLesson> lessons = new List<BunkerLesson>();
        [Tooltip("До какого момента досчитано лечение раненых")]
        public long healUtcTicks;
        [Tooltip("Уровни построек фермы в день переезда: id постройки и уровень. Новая комната сразу такая же")]
        public List<ItemCount> levels = new List<ItemCount>();

        public int Remembered(string building) => levels.Find(l => l.id == building)?.count ?? 0;
    }
}
