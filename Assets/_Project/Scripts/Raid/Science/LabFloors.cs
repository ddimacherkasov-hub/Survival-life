using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Player;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Подземные этажи «Карьера-4»: у каждого своя сцена и свой босс, а локация для сохранения одна — science_complex.
    /// Лифт помнит победы (счётчики <c>boss_kills:lab_floor_N</c>, ключи не менять): ниже он идёт, только если босс этажа над ним
    /// хоть раз побеждён. Пока жив Восьмой, побеждённые боссы не возвращаются.
    /// </summary>
    public static class LabFloors
    {
        public const int Count = 5;
        public const string LocationId = "science_complex";
        private const float FadeSeconds = 0.45f;

        public static string Scene(int floor) => "Raid_ScienceFloor" + floor;
        /// <summary>id босса этажа в счётчиках: победа на этаже не идёт в зачёт Свалке или Мясокомбинату.</summary>
        public static string BossId(int floor) => "lab_floor_" + floor;
        public static string NameKey(int floor) => "ui.raid.lab_floor_" + floor;

        public static bool Beaten(int floor) => GameSession.Instance.GetStat(RaidStats.BossKillsAtPrefix + BossId(floor)) > 0;
        /// <summary>Сцена этажа уже есть в игре.</summary>
        public static bool Built(int floor) => floor >= 1 && floor <= Count && GameSession.HasRaidScene(Scene(floor));
        public static bool Unlocked(int floor) => Built(floor) && (floor == 1 || Beaten(floor - 1));
        /// <summary>Босса на этаже сейчас нет: побеждён раньше, а Восьмой ещё жив.</summary>
        public static bool BossGone(int floor) => Beaten(floor) && GameSession.Instance.GetStat(RaidStats.BossKillsAtPrefix + LocationId) == 0;

        /// <summary>Поехали: экран темнеет, дальше — сцена этажа с тем же рюкзаком, патронами и здоровьем.</summary>
        public static IEnumerator Ride(int floor)
        {
            GameObject hero = GameObject.FindWithTag("Player");
            var body = hero.GetComponent<Health>();
            if (!body.IsAlive)
            {
                yield break;
            }
            body.Untouchable = true; // двери закрылись: в темноте не достанут
            if (hero.TryGetComponent(out PlayerMovement walk))
            {
                walk.enabled = false;
            }
            SoundPlayer.Play("gate");
            yield return ScreenFade.Create().To(1f, FadeSeconds);
            GameSession.Instance.RideLift(Scene(floor), new RaidTrip(hero));
        }
    }
}
