using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Поход по нескольким локациям: с зачищенной локации можно уйти не домой, а на другую зачищенную. Для базы весь поход —
    /// один рейд: добыча, опыт и итог засчитываются при возвращении домой, гибель в любом месте похода — гибель в рейде.
    /// </summary>
    public partial class GameSession
    {
        private RaidTrip pendingTrip;

        /// <summary>Локация, где герой сейчас. null — не в рейде или сцена запущена прямо из редактора.</summary>
        public LocationData CurrentLocation =>
            locationDatabase != null && !string.IsNullOrEmpty(currentLocationId) ? locationDatabase.GetById(currentLocationId) : null;

        /// <summary>Куда можно уйти отсюда, кроме дома: другие зачищенные локации. Эта ещё не зачищена — список пуст.</summary>
        public List<LocationData> TravelTargets()
        {
            var result = new List<LocationData>();
            LocationData here = CurrentLocation;
            if (here == null || !IsLocationPassed(here))
            {
                return result;
            }
            foreach (LocationData location in locationDatabase.Locations)
            {
                if (location != null && location != here && IsLocationPassed(location) && CanStartRaid(location))
                {
                    result.Add(location);
                }
            }
            return result;
        }

        /// <summary>Что показать в выборе на выходе: все локации по порядку, кроме этой и ещё не найденного лагеря рейдеров.</summary>
        public List<LocationData> OtherLocations()
        {
            var result = new List<LocationData>();
            LocationData here = CurrentLocation;
            foreach (LocationData location in locationDatabase.Locations)
            {
                if (location != null && location != here && !IsLocationHidden(location) && !IsLocationFinished(location))
                {
                    result.Add(location);
                }
            }
            return result;
        }

        /// <summary>Уйти на другую зачищенную локацию со всем, что при герое.</summary>
        public bool Travel(LocationData location, RaidTrip trip)
        {
            if (trip == null || !TravelTargets().Contains(location))
            {
                return false;
            }
            AddStat(StatRaidsSurvivedAtPrefix + currentLocationId, 1, false); // отсюда герой ушёл живым

            // Закроют игру посреди похода — останется то же, что при гибели, но уже из нынешнего рюкзака
            var left = new List<ItemStack>();
            foreach (ItemStack stack in trip.Items)
            {
                if (!stack.IsEmpty)
                {
                    Merge(left, stack.item, stack.count);
                }
            }
            KeepForDeath(left, trip.Safe);

            pendingTrip = trip;
            currentLocationId = location.id;
            currentDanger = TravelDanger(location);
            Save();
            SceneManager.LoadScene(location.sceneName);
            return true;
        }

        /// <summary>Забрать принесённое с прошлой локации — один раз, при загрузке новой. null — рейд начат с базы.</summary>
        public RaidTrip TakeTrip()
        {
            RaidTrip trip = pendingTrip;
            pendingTrip = null;
            return trip;
        }
    }
}
