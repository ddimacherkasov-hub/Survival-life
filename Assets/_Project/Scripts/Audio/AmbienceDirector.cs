using SurvivalLife.Camp;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Фон места: ветер, птицы, сверчки, гул цехов — тихая петля на весь рейд или базу, и редкие далёкие звуки
    /// вокруг (вороны, лай, скрип, стон). Громкость — ползунок «Атмосфера».
    /// </summary>
    public class AmbienceDirector : MonoBehaviour
    {
        private const float FadeSeconds = 3f;
        private const float CheckInterval = 0.5f;
        private const float SnowEnough = 0.5f;

        private AudioSource playing;
        private AudioSource fading;
        private SoundCue playingCue;
        private SoundCue fadingCue;
        private float playingFade;
        private float fadingFade;
        private float nextCheck;
        private float nextFar;

        private SceneKind scene;
        private LocationSound place;
        private DayCycle day;

        private void Awake()
        {
            var player = GetComponent<SoundPlayer>();
            playing = LoopSource(player, "Ambience A");
            fading = LoopSource(player, "Ambience B");
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private static AudioSource LoopSource(SoundPlayer player, string sourceName)
        {
            AudioSource source = player.NewSource(sourceName);
            source.spatialBlend = 0f;
            source.loop = true;
            source.priority = 10;
            return source;
        }

        private void OnSceneLoaded(Scene loaded, LoadSceneMode mode) => Adopt();

        private void Adopt()
        {
            SoundLibrary library = SoundPlayer.Library;
            scene = SoundScene.Current;
            day = scene == SceneKind.Base ? FindAnyObjectByType<DayCycle>() : null;
            place = null;
            if (library != null)
            {
                place = scene == SceneKind.Raid ? library.ForLocation(SoundScene.LocationId)
                    : scene == SceneKind.Base ? library.baseCamp : null;
            }
            nextCheck = 0f;
            ScheduleFar();
        }

        private void Update()
        {
            SoundLibrary library = SoundPlayer.Library;
            if (library == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckInterval;
                SoundCue cue = library.Find(ChooseLoop());
                if (cue != playingCue)
                {
                    Begin(cue);
                }
            }
            Fade();

            if (place != null && place.far.Length > 0 && Time.time >= nextFar)
            {
                PlayFar();
                ScheduleFar();
            }
        }

        private string ChooseLoop()
        {
            if (scene != SceneKind.Base)
            {
                if (place != null && place.indoors)
                {
                    return place.ambience;
                }
                RaidCondition now = RaidConditions.Current; // вне рейда — ясный день
                return now.Weather == RaidWeather.Rain ? "amb_rain" : now.Night ? "amb_base_night" : place?.ambience;
            }
            if (day != null && day.WeatherAmount(SeasonWeather.Snow) >= SnowEnough)
            {
                return "amb_winter";
            }
            return day != null && day.IsNight ? "amb_base_night" : "amb_base_day";
        }

        private void Begin(SoundCue cue)
        {
            fading.Stop();
            (playing, fading) = (fading, playing);
            (playingCue, fadingCue) = (cue, playingCue);
            fadingFade = playingFade;
            playingFade = 0f;
            if (cue != null)
            {
                playing.clip = cue.clips[0];
                playing.volume = 0f;
                playing.Play();
            }
        }

        private void Fade()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f) / FadeSeconds;
            playingFade = Mathf.MoveTowards(playingFade, 1f, step);
            fadingFade = Mathf.MoveTowards(fadingFade, 0f, step);
            float volume = GameSettings.Volume(VolumeChannel.Ambient);
            if (playingCue != null)
            {
                playing.volume = playingCue.volume * volume * playingFade;
            }
            if (fadingCue != null)
            {
                fading.volume = fadingCue.volume * volume * fadingFade;
                if (fadingFade <= 0f)
                {
                    fading.Stop();
                    fadingCue = null;
                }
            }
        }

        private void PlayFar()
        {
            Vector2 side = Random.insideUnitCircle.normalized * Random.Range(12f, 20f);
            SoundPlayer.PlayAt(place.far[Random.Range(0, place.far.Length)],
                SoundPlayer.EarPosition + new Vector3(side.x, 0f, side.y));
        }

        private void ScheduleFar()
        {
            nextFar = Time.time + (place != null ? Random.Range(place.farPause.x, place.farPause.y) : 10f);
        }
    }
}
