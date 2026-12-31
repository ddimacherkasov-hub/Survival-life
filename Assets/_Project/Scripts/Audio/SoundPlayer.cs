using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Проигрыватель звуков. Создаёт себя сам при запуске игры (на сцены ничего ставить не надо) и живёт всё время.
    /// Позвать звук из любого места: <c>SoundPlayer.Play("quest_done")</c> или <c>SoundPlayer.PlayAt("explosion", точка)</c>.
    /// Громкость: общая — <see cref="AudioListener.volume"/> (ставит GameSettings), музыка/эффекты/атмосфера —
    /// ползунки <see cref="GameSettings.Volume"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class SoundPlayer : MonoBehaviour
    {
        private const int VoiceCount = 28;
        private const int FlatVoiceCount = 10; // звуки без места: у героя в руках, сигналы
        private const int UiVoiceCount = 4;

        private class Voice
        {
            public AudioSource Source;
            public bool Flat;
            public SoundCue Cue;
            public double BusyUntil;
        }

        private static SoundPlayer instance;

        private readonly List<Voice> voices = new List<Voice>();
        private readonly List<AudioSource> uiVoices = new List<AudioSource>();
        private readonly Dictionary<SoundCue, float> lastPlayed = new Dictionary<SoundCue, float>();
        private readonly Dictionary<SoundCue, int> lastClip = new Dictionary<SoundCue, int>();
        private readonly Dictionary<string, float> hushed = new Dictionary<string, float>();
        private SoundLibrary library;
        private Transform ears;
        private int nextUiVoice;

        /// <summary>Библиотека звуков; null — звука в игре нет (не создан ассет).</summary>
        public static SoundLibrary Library => instance != null ? instance.library : null;

        /// <summary>Откуда «слышит» игрок.</summary>
        public static Vector3 EarPosition => instance != null && instance.ears != null ? instance.ears.position : Vector3.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }
            var loaded = Resources.Load<SoundLibrary>(SoundLibrary.ResourcePath);
            if (loaded == null)
            {
                Debug.LogWarning("[Sound] Нет Resources/SoundLibrary.asset — игра без звука. " +
                                 "Меню Survival Life → Sound → Build Sound Library.");
                return;
            }
            var go = new GameObject("[Sound]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SoundPlayer>();
            instance.library = loaded;
            instance.CreateVoices();

            var earsGo = new GameObject("Ears");
            earsGo.transform.SetParent(go.transform, false);
            instance.ears = earsGo.transform;
            earsGo.AddComponent<SoundEars>();

            go.AddComponent<MusicDirector>();
            go.AddComponent<AmbienceDirector>();
            go.AddComponent<HeroSounds>();
            go.AddComponent<CreatureSoundSpawner>();
            go.AddComponent<EnemySteps>();
            go.AddComponent<WorldSounds>();
            go.AddComponent<BaseSounds>();
            go.AddComponent<UiSounds>();
        }

        private void CreateVoices()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                voices.Add(new Voice { Source = NewSource("Voice " + i) });
            }
            // Отдельно: источник, который только что звучал вдалеке, первые миллисекунды играет тихо, и короткий удар теряется
            for (int i = 0; i < FlatVoiceCount; i++)
            {
                AudioSource source = NewSource("Flat " + i);
                source.spatialBlend = 0f;
                voices.Add(new Voice { Source = source, Flat = true });
            }
            for (int i = 0; i < UiVoiceCount; i++)
            {
                AudioSource source = NewSource("UI " + i);
                source.ignoreListenerPause = true; // кнопки слышно и на паузе
                source.priority = 0;
                uiVoices.Add(source);
            }
        }

        /// <summary>Пустой источник звука под общим объектом (для музыки, фона и постоянных звуков).</summary>
        public AudioSource NewSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.spread = 50f; // мягкая стереопанорама: звук сбоку не «прыгает» в одно ухо
            return source;
        }

        /// <summary>Звук без места: одинаково громко везде.</summary>
        public static void Play(string id, float volume = 1f, float pitch = 1f, float delay = 0f)
        {
            if (instance != null)
            {
                instance.PlayCue(id, null, volume, pitch, delay);
            }
        }

        /// <summary>Звук из точки мира: тише вдали, слева или справа.</summary>
        public static void PlayAt(string id, Vector3 position, float volume = 1f, float pitch = 1f, float delay = 0f)
        {
            if (instance != null)
            {
                instance.PlayCue(id, position, volume, pitch, delay);
            }
        }

        /// <summary>Есть ли у звука файлы: места под будущие звуки остаются пустыми, пока их не положили.</summary>
        public static bool Has(string id)
        {
            SoundCue cue = Library != null ? Library.Find(id) : null;
            return cue != null && cue.clips != null && cue.clips.Length > 0;
        }

        /// <summary>Первый из звуков, у которого есть файлы: сначала свой, потом запасной.</summary>
        public static string First(params string[] ids)
        {
            foreach (string id in ids)
            {
                if (Has(id))
                {
                    return id;
                }
            }
            return ids[ids.Length - 1];
        }

        public static void PlayFirst(params string[] ids) => Play(First(ids));

        public static void PlayFirstAt(Vector3 position, params string[] ids) => PlayAt(First(ids), position);

        /// <summary>Не играть этот звук ближайшие секунды: вместо него сейчас прозвучит другой.</summary>
        public static void Hush(string id, float seconds)
        {
            if (instance != null)
            {
                instance.hushed[id] = Time.unscaledTime + seconds;
            }
        }

        /// <summary>Оборвать звук на полуслове: того, кто кричал, заставили замолчать.</summary>
        public static void Cut(string id, float fade = 0.12f)
        {
            if (instance == null)
            {
                return;
            }
            foreach (Voice voice in instance.voices)
            {
                if (voice.Cue != null && voice.Cue.id == id && AudioSettings.dspTime < voice.BusyUntil)
                {
                    instance.StartCoroutine(FadeOut(voice, fade));
                }
            }
        }

        private static IEnumerator FadeOut(Voice voice, float seconds)
        {
            double mine = voice.BusyUntil;
            float from = voice.Source.volume;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                yield return null;
                if (voice.BusyUntil != mine)
                {
                    yield break; // голос уже отдали другому звуку
                }
                voice.Source.volume = from * (1f - Mathf.Clamp01(t / seconds));
            }
            voice.Source.Stop();
            voice.BusyUntil = 0.0;
        }

        /// <summary>Звук интерфейса: слышно и на паузе.</summary>
        public static void PlayUi(string id)
        {
            if (instance == null || !instance.TryTake(id, out SoundCue cue))
            {
                return;
            }
            AudioSource source = instance.uiVoices[instance.nextUiVoice];
            instance.nextUiVoice = (instance.nextUiVoice + 1) % instance.uiVoices.Count;
            source.spatialBlend = 0f;
            source.clip = instance.NextClip(cue);
            source.volume = cue.volume * GameSettings.Volume(cue.channel);
            source.pitch = Random.Range(cue.pitch.x, cue.pitch.y);
            source.Play();
        }

        /// <summary>Есть такой звук и он не звучал только что.</summary>
        private bool TryTake(string id, out SoundCue cue)
        {
            cue = library != null ? library.Find(id) : null;
            if (cue == null)
            {
                return false;
            }
            float now = Time.unscaledTime;
            if (hushed.TryGetValue(id, out float until) && now < until)
            {
                return false;
            }
            if (lastPlayed.TryGetValue(cue, out float last) && now - last < cue.cooldown)
            {
                return false;
            }
            return true;
        }

        private void PlayCue(string id, Vector3? position, float volume, float pitch, float delay)
        {
            if (!TryTake(id, out SoundCue cue))
            {
                return;
            }
            float loudness = cue.volume * volume * GameSettings.Volume(cue.channel);
            if (loudness <= 0.001f)
            {
                return;
            }
            bool spatial = cue.spatial && position.HasValue;
            if (spatial && (position.Value - EarPosition).sqrMagnitude > cue.maxDistance * cue.maxDistance)
            {
                return; // всё равно не слышно
            }
            Voice voice = FreeVoice(cue, !spatial);
            if (voice == null)
            {
                return;
            }

            AudioSource source = voice.Source;
            AudioClip clip = NextClip(cue);
            if (clip == null)
            {
                return;
            }
            source.Stop();
            source.clip = clip;
            source.volume = Mathf.Clamp01(loudness);
            source.pitch = Mathf.Clamp(Random.Range(cue.pitch.x, cue.pitch.y) * pitch, 0.3f, 3f);
            source.priority = cue.priority;
            if (spatial)
            {
                source.spatialBlend = 1f;
            }
            source.minDistance = cue.minDistance;
            source.maxDistance = Mathf.Max(cue.minDistance + 0.1f, cue.maxDistance);
            if (spatial)
            {
                source.transform.position = position.Value;
            }
            if (delay > 0f)
            {
                source.PlayDelayed(delay);
            }
            else
            {
                source.Play();
            }
            voice.Cue = cue;
            // dspTime стоит, пока звук на паузе, — голос не «освободится» посреди паузы
            voice.BusyUntil = AudioSettings.dspTime + delay + clip.length / source.pitch;
        }

        /// <summary>Свободный голос. Нет свободного — забираем у самого неважного звука. Лимит этого звука исчерпан — null
        /// или (выстрелы, replaceOldest) самый старый такой же: он уже почти отзвучал.</summary>
        private Voice FreeVoice(SoundCue cue, bool flat)
        {
            double now = AudioSettings.dspTime;
            Voice free = null;
            Voice weakest = null;
            Voice oldest = null;
            int same = 0;
            foreach (Voice voice in voices)
            {
                if (voice.Cue == null || now >= voice.BusyUntil)
                {
                    free ??= voice.Flat == flat ? voice : null;
                    continue;
                }
                if (voice.Cue == cue)
                {
                    same++;
                    if (voice.Flat == flat && (oldest == null || voice.BusyUntil < oldest.BusyUntil))
                    {
                        oldest = voice;
                    }
                }
                if (voice.Flat == flat && (weakest == null || voice.Cue.priority > weakest.Cue.priority))
                {
                    weakest = voice;
                }
            }
            if (same >= cue.maxVoices)
            {
                return cue.replaceOldest ? oldest : null;
            }
            return free ?? (weakest != null && weakest.Cue.priority > cue.priority ? weakest : null);
        }

        /// <summary>Случайная запись для тех, у кого свои голоса (<see cref="EnemySteps"/>).</summary>
        internal static AudioClip PickClip(SoundCue cue) => instance != null ? instance.NextClip(cue) : null;

        /// <summary>Случайная запись, но не та же, что в прошлый раз.</summary>
        private AudioClip NextClip(SoundCue cue)
        {
            lastPlayed[cue] = Time.unscaledTime;
            int count = cue.clips.Length;
            int index = Random.Range(0, count);
            if (count > 1 && lastClip.TryGetValue(cue, out int previous) && index == previous)
            {
                index = (index + 1 + Random.Range(0, count - 1)) % count;
            }
            lastClip[cue] = index;
            return cue.clips[index];
        }
    }
}
