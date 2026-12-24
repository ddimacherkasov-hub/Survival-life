using SurvivalLife.Core;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    public enum SceneKind { Other, Menu, Base, Raid }

    /// <summary>Какая сейчас сцена — от этого зависят музыка, фон и шаги.</summary>
    public static class SoundScene
    {
        private const string FirstLocation = "farm_outskirts";

        public static SceneKind Current
        {
            get
            {
                string name = SceneManager.GetActiveScene().name;
                if (name == SceneNames.MainMenu)
                {
                    return SceneKind.Menu;
                }
                if (name == SceneNames.Base)
                {
                    return SceneKind.Base;
                }
                return name.StartsWith("Raid_", System.StringComparison.Ordinal) ? SceneKind.Raid : SceneKind.Other;
            }
        }

        /// <summary>id локации рейда; на сцене не подписана — ферма.</summary>
        public static string LocationId
        {
            get
            {
                var location = Object.FindAnyObjectByType<RaidLocation>();
                return location != null && !string.IsNullOrEmpty(location.LocationId) ? location.LocationId : FirstLocation;
            }
        }
    }
}
