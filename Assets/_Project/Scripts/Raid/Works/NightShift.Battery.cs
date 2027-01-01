using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Ночная смена», часть «Завести грузовик»: аккумулятор стоит у генератора подстанции, его несут в гараж на руках
    /// (<see cref="HeavyLoad"/>) и ставят под капот грузовика роты. Поставил — навсегда; не донёс — в новом рейде он снова на подстанции.
    /// </summary>
    public partial class NightShift
    {
        /// <summary>Счётчик в сохранениях, не менять.</summary>
        public const string StatBattery = "shift_battery_in";

        [Header("Аккумулятор")]
        [SerializeField] private GameObject batteryPlace;
        [SerializeField] private HeavyLoad battery;
        [Tooltip("Перед капотом грузовика в гараже")]
        [SerializeField] private HoldSpot hood;

        /// <summary>Для проверок.</summary>
        public HeavyLoad Battery => battery;
        public HoldSpot Hood => hood;

        private void StartBattery()
        {
            batteryPlace.SetActive(true);
            hood.Allowed = () => battery.Held;
            hood.Done += PlugBattery;
            battery.Taken += () =>
            {
                map.RemoveMark(battery.transform);
                map.AddMark(hood.transform, "truck", "ui.map.legend.truck");
                RaidNotice.Show(Loc.Get("ui.raid.battery_taken"), 7f);
            };
            battery.Dropped += () =>
            {
                map.RemoveMark(hood.transform);
                MarkBattery();
                RaidNotice.Show(Loc.Get("ui.raid.battery_dropped"), 4f);
            };
            MarkBattery();
            RaidNotice.Show(Loc.Get("ui.raid.battery_go"), 7f);
        }

        private void MarkBattery() => map.AddMark(battery.transform, "battery", "ui.map.legend.battery");

        private void PlugBattery()
        {
            battery.Give();
            map.RemoveMark(hood.transform);
            Session.AddStat(StatBattery);
            RaidXp.ReportXp(FoundXp);
            SoundPlayer.PlayAt("switch_heavy", hood.transform.position);
            StartCoroutine(Lines("ui.raid.battery_done_1", "ui.raid.battery_done_2"));
            StartGate(true);
        }

#if UNITY_EDITOR
        public void SetupBatteryInEditor(GameObject place, HeavyLoad load, HoldSpot truck)
        {
            batteryPlace = place;
            battery = load;
            hood = truck;
        }
#endif
    }
}
