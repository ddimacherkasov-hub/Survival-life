using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Трофей за босса: что висит в доме деда и что о нём сказано в окне трофеев.</summary>
    [Serializable]
    public class Trophy
    {
        [Tooltip("Чей босс: id локации. Так же называется деталь модели стены — не менять")]
        public string locationId;
        public Texture2D picture;
        public string nameKey;
        public string storyKey;
        [Tooltip("Счётчик, после которого история другая: <storyKey>_later")]
        public string laterStat;

        public string Story => !string.IsNullOrEmpty(laterStat) && GameSession.Instance.GetStat(laterStat) > 0 ? storyKey + "_later" : storyKey;
    }

    /// <summary>
    /// Трофеи боссов в доме деда: модель стены с трофеями и доской счёта, список с картинками. Есть трофей или нет, решает
    /// <see cref="IsWon"/> по сохранению, своего списка в сохранении нет — поэтому в старых играх трофеи за уже побеждённых
    /// боссов висят сразу. Ассет Resources/Trophies собирает Survival Life → Trophies → Build.
    /// </summary>
    public class TrophySet : ScriptableObject
    {
        public const string ResourcePath = "Trophies";

        /// <summary>Счётчик «трофей уже рассмотрели»: <c>trophy_seen:junkyard</c>.</summary>
        private const string SeenPrefix = "trophy_seen:";

        [Tooltip("Стена, доска и все трофеи: дети называются по id локации. Начало координат — как у комнаты Дома")]
        public GameObject wall;
        [Tooltip("По порядку на стене")]
        public List<Trophy> trophies = new List<Trophy>();

        public static TrophySet Load() => Resources.Load<TrophySet>(ResourcePath);

        /// <summary>Босс этой локации побеждён хотя бы раз (Сорванец — хотя бы раз ранен: убить его нельзя).</summary>
        public static bool IsWon(string locationId)
        {
            GameSession session = GameSession.Instance;
            LocationData location = session.Locations != null ? session.Locations.GetById(locationId) : null;
            return location != null ? session.IsLocationPassed(location)
                : session.IsBossDefeated(locationId) || session.BossWinsAt(locationId, 1) > 0;
        }

        /// <summary>Трофей есть, но в окне его ещё не открывали.</summary>
        public static bool IsNew(string locationId) => IsWon(locationId) && GameSession.Instance.GetStat(SeenPrefix + locationId) == 0;

        public static void MarkSeen(string locationId)
        {
            if (IsNew(locationId))
            {
                GameSession.Instance.AddStat(SeenPrefix + locationId);
            }
        }

        public int WonCount => trophies.FindAll(t => IsWon(t.locationId)).Count;

        public List<Trophy> NewOnes => trophies.FindAll(t => IsNew(t.locationId));
    }
}
