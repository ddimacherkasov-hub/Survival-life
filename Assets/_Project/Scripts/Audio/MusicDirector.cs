using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Музыка: меню, база днём и ночью, оборона базы, рейд, бой, босс. Мелодии плавно сменяют друг друга.
    /// Спокойные играют пару раз и делают паузу, чтобы не надоедать; боевые — пока идёт бой.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        private const float CheckInterval = 0.4f;

        private AudioSource playing;
        private AudioSource fading;
        private SoundCue playingCue;
        private SoundCue fadingCue;
        private float playingFade;
        private float fadingFade;
        private float restAt;
        private float restUntil;
        private float nextCheck;
        private float fightUntil;
        private string wanted;

        private SceneKind scene;
        private DayCycle day;
        private NightBattleView battle;
        private BossBase[] bosses = new BossBase[0];

        private void Awake()
        {
            var player = GetComponent<SoundPlayer>();
            playing = MusicSource(player, "Music A");
            fading = MusicSource(player, "Music B");
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private static AudioSource MusicSource(SoundPlayer player, string sourceName)
        {
            AudioSource source = player.NewSource(sourceName);
            source.spatialBlend = 0f;
            source.loop = true;
            source.priority = 0;
            source.ignoreListenerPause = true; // в меню паузы музыка играет, только тише
            return source;
        }

        private void OnSceneLoaded(Scene loaded, LoadSceneMode mode) => Adopt();

        private void Adopt()
        {
            scene = SoundScene.Current;
            day = scene == SceneKind.Base ? FindAnyObjectByType<DayCycle>() : null;
            battle = scene == SceneKind.Base ? FindAnyObjectByType<NightBattleView>() : null;
            bosses = scene == SceneKind.Raid ? FindObjectsByType<BossBase>() : new BossBase[0];
            fightUntil = 0f;
            nextCheck = 0f;
        }

        private void Update()
        {
            SoundLibrary library = SoundPlayer.Library;
            if (library == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (now >= nextCheck)
            {
                nextCheck = now + CheckInterval;
                string id = Choose(library, now, out bool calm);
                if (id != wanted)
                {
                    wanted = id;
                    restUntil = 0f;
                    Begin(library.Find(id), calm, library, now);
                }
                else if (calm && playingCue == null && restUntil > 0f && now >= restUntil)
                {
                    Begin(library.Find(id), true, library, now);
                }
                else if (calm && playingCue != null && restAt > 0f && now >= restAt)
                {
                    Begin(null, true, library, now); // отыграла — тишина
                    restUntil = now + library.calmPause;
                }
            }
            Fade(library);
        }

        private string Choose(SoundLibrary library, float now, out bool calm)
        {
            calm = true;
            switch (scene)
            {
                case SceneKind.Menu:
                    return "music_menu";
                case SceneKind.Base:
                    if (battle != null && battle.IsActive)
                    {
                        calm = false;
                        return battle.Boss != null ? "music_boss" : "music_battle"; // Таран «Последнего рубежа»
                    }
                    return day != null && day.IsNight ? "music_base_night" : "music_base_day";
                case SceneKind.Raid:
                    foreach (BossBase boss in bosses)
                    {
                        if (boss != null && boss.IsAwake && !boss.IsDead && !boss.IsFinished)
                        {
                            calm = false;
                            return "music_boss";
                        }
                    }
                    if (CreatureSounds.CountFighting(library.fightDistance) >= library.fightEnemies)
                    {
                        fightUntil = now + library.fightHold;
                    }
                    if (now < fightUntil)
                    {
                        calm = false;
                        return "music_battle";
                    }
                    return "music_raid";
                default:
                    return null;
            }
        }

        /// <summary>Новая мелодия (null — тишина); прежняя затихает.</summary>
        private void Begin(SoundCue cue, bool calm, SoundLibrary library, float now)
        {
            if (cue == playingCue && cue != null)
            {
                return;
            }
            fading.Stop();
            (playing, fading) = (fading, playing);
            (playingCue, fadingCue) = (cue, playingCue);
            fadingFade = playingFade;
            playingFade = 0f;
            restAt = 0f;
            if (cue == null)
            {
                return;
            }
            playing.clip = cue.clips[Random.Range(0, cue.clips.Length)];
            playing.volume = 0f;
            playing.Play();
            restAt = calm ? now + playing.clip.length * library.calmRepeats - library.musicFade : 0f;
        }

        private void Fade(SoundLibrary library)
        {
            // После загрузки сцены кадр бывает длинным — без рывка громкости
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f) / Mathf.Max(0.1f, library.musicFade);
            playingFade = Mathf.MoveTowards(playingFade, 1f, step);
            fadingFade = Mathf.MoveTowards(fadingFade, 0f, step);
            float volume = GameSettings.Volume(VolumeChannel.Music) * (AudioListener.pause ? library.pausedMusic : 1f);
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
    }
}
