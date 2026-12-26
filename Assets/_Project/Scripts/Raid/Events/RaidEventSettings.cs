using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// События рейда: как часто и когда. Лежит в Resources/RaidEvents.asset, сами события — ассеты <see cref="RaidEventData"/>
    /// в списке <see cref="events"/>. Новое событие: класс-наследник RaidEventData, его ассет — в этот список.
    /// </summary>
    [CreateAssetMenu(fileName = "RaidEvents", menuName = "Survival Life/Raid Events/Settings")]
    public class RaidEventSettings : ScriptableObject
    {
        public const string ResourcePath = "RaidEvents";

        [Tooltip("Первые рейды новой игры — без событий: сначала обучение")]
        [Min(0)] public int quietRaids = 2;
        [Tooltip("Шанс, что в рейде будет событие, по уровням опасности I, II, III")]
        public float[] chance = { 0.65f, 0.75f, 0.85f };
        [Tooltip("Шанс, что за первым событием придёт второе, другое")]
        public float[] secondChance = { 0.25f, 0.35f, 0.45f };
        [Tooltip("Через сколько секунд после начала рейда (от и до)")]
        public Vector2 firstDelay = new Vector2(35f, 80f);
        [Tooltip("Второе — через столько секунд после первого")]
        public Vector2 secondDelay = new Vector2(90f, 150f);
        [Tooltip("Не вышло начать (герой у выхода, идёт бой с боссом, нет места) — пробуем снова через столько секунд")]
        [Min(1f)] public float retry = 8f;
        public List<RaidEventData> events = new List<RaidEventData>();

        public static float ForLevel(float[] byLevel, int level) =>
            byLevel == null || byLevel.Length == 0 ? 0f : byLevel[Mathf.Clamp(level, 1, byLevel.Length) - 1];
    }

    /// <summary>
    /// Одно событие рейда. Числа — в ассете, что происходит — в <see cref="Begin"/> наследника.
    /// </summary>
    public abstract class RaidEventData : ScriptableObject
    {
        public string id = "event";
        [Tooltip("Только для редактора и логов")]
        public string devName = "";
        [Tooltip("Как часто выпадает относительно других событий")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("Множитель веса ночью")]
        [Min(0f)] public float nightWeight = 1f;
        [Tooltip("Множитель веса в туман")]
        [Min(0f)] public float fogWeight = 1f;
        [Tooltip("Где события не бывает (id локаций)")]
        public string[] notAt = new string[0];
        [Tooltip("Значок на карте: Resources/UI/MapIcons/<имя>")]
        public string mapIcon = "supply";
        [Tooltip("Подпись значка на большой карте")]
        public string legendKey = "";

        public bool FitsLocation(string locationId) => Array.IndexOf(notAt, locationId) < 0;

        /// <summary>Начать. false — сейчас некуда или нельзя, попробуем позже.</summary>
        public abstract bool Begin(RaidEvents raid);
    }
}
