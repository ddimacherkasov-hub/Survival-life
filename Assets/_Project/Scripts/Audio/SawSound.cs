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
        private readonly float[] fades = new float[2];
        private float revs;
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
            if (AudioListener.pause)
            {
                return;
            }
            // Под нагрузкой цепь чуть замедляется, после выхода из реза снова набирает обороты.
            float throttle = running ? (cutting ? 0.62f : 1f) : 0f;
            revs = Mathf.MoveTowards(revs, throttle, Time.deltaTime / (running ? 0.22f : FadeSeconds));
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource source = sources[i];
                if (source.clip == null)
                {
                    continue;
                }
                // Время перехода не зависит от ползунка эффектов и громкости каждой петли.
                float target = running && cutting == (i == 1) ? 1f : 0f;
                fades[i] = Mathf.MoveTowards(fades[i], target, Time.deltaTime / FadeSeconds);
                source.pitch = Mathf.Lerp(0.78f, 1.08f, revs);
                source.volume = Mathf.Sqrt(fades[i]) * cues[i].volume * GameSettings.Volume(cues[i].channel);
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
