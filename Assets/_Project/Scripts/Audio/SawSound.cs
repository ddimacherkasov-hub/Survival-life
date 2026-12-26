using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>Мотор бензопилы: завёлся, крутится вхолостую, рычит при резе. Две петли, громкость плавно переходит.</summary>
    public class SawSound : MonoBehaviour
    {
        private const float FadeSeconds = 0.12f;

        private readonly AudioSource[] sources = new AudioSource[2];
        private readonly SoundCue[] cues = new SoundCue[2];
        private bool running;
        private bool cutting;

        private void Awake()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                cues[i] = SoundPlayer.Library != null ? SoundPlayer.Library.Find(i == 0 ? "loop_chainsaw" : "loop_chainsaw_cut") : null;
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].loop = true;
                sources[i].spatialBlend = 0f; // всегда у героя в руках
                sources[i].volume = 0f;
                sources[i].clip = cues[i] != null && cues[i].clips.Length > 0 ? cues[i].clips[0] : null;
            }
        }

        public void Set(bool isRunning, bool isCutting)
        {
            if (isRunning && !running)
            {
                SoundPlayer.Play("chainsaw_start");
            }
            else if (!isRunning && running && SoundPlayer.Library != null && SoundPlayer.Library.Find("chainsaw_stop") != null)
            {
                SoundPlayer.Play("chainsaw_stop");
            }
            running = isRunning;
            cutting = isCutting;
        }

        private void Update()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource source = sources[i];
                if (source.clip == null)
                {
                    continue;
                }
                float target = running && cutting == (i == 1) ? cues[i].volume * GameSettings.Volume(cues[i].channel) : 0f;
                source.volume = Mathf.MoveTowards(source.volume, target, Time.deltaTime / FadeSeconds);
                if (source.volume > 0f && !source.isPlaying)
                {
                    source.Play();
                }
                else if (source.volume <= 0f && source.isPlaying)
                {
                    source.Stop();
                }
            }
        }
    }
}
