using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Шаги зомби и рейдеров в рейде: слышно, кто подходит, с какой стороны и насколько близко.
    /// Чтобы толпа не гудела, звучат только несколько ближайших (кого игрок не видит — раньше тех, кто перед глазами), каждый
    /// следующий тише. Голоса у шагов свои: выстрелам и рыку они места не занимают.
    /// Громкость и дальность — звуки step_zombie_… и step_raider_… в SoundLibrary.asset, остальное — раздел «Шаги врагов» там же.
    /// </summary>
    public class EnemySteps : MonoBehaviour
    {
        private const float ChooseInterval = 0.2f;
        private const float WalkSpeed = 1.2f;   // шагом — тише…
        private const float RunSpeed = 4f;      // …бегом — в полную силу
        private const float UnseenFirst = 0.15f; // насколько «ближе» считается тот, кого не видно

        private struct Near
        {
            public CreatureSounds Creature;
            public float Score;
        }

        private readonly List<Near> near = new List<Near>();
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private Transform hero;
        private Camera cam;
        private bool raid;
        private string zombieCue;
        private string raiderCue;
        private float nextChoose;

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Adopt();

        private void Adopt()
        {
            near.Clear();
            nextChoose = 0f;
            raid = SoundScene.Current == SceneKind.Raid;
            var movement = raid ? FindAnyObjectByType<PlayerMovement>() : null;
            hero = movement != null ? movement.transform : null;
            SoundLibrary library = SoundPlayer.Library;
            LocationSound place = raid && library != null ? library.ForLocation(SoundScene.LocationId) : null;
            string ground = place != null ? place.steps : "step_dirt";
            zombieCue = CueFor(library, ground, "zombie");
            raiderCue = CueFor(library, ground, "raider");
        }

        /// <summary>step_grass героя → step_zombie_grass врага; такой земли нет — шаги по грунту.</summary>
        private static string CueFor(SoundLibrary library, string ground, string who)
        {
            string prefix = "step_" + who + "_";
            string cue = prefix + ground.Substring(ground.LastIndexOf('_') + 1);
            return library != null && library.Find(cue) != null ? cue : prefix + "dirt";
        }

        private void LateUpdate()
        {
            SoundLibrary library = SoundPlayer.Library;
            if (!raid || hero == null || library == null || Time.timeScale <= 0f)
            {
                return;
            }
            if (Time.time >= nextChoose)
            {
                nextChoose = Time.time + ChooseInterval;
                Choose(library);
            }
            for (int i = 0; i < near.Count; i++)
            {
                CreatureSounds creature = near[i].Creature;
                if (creature != null && creature.Feet != null && creature.Feet.Step(library, Time.deltaTime))
                {
                    Play(library, creature, i);
                }
            }
        }

        /// <summary>Кого слышно: ближайшие, а тот, кто за спиной или за краем экрана, важнее того, кого и так видно.</summary>
        private void Choose(SoundLibrary library)
        {
            near.Clear();
            if (cam == null)
            {
                cam = Camera.main;
            }
            SoundCue zombie = library.Find(zombieCue);
            SoundCue raider = library.Find(raiderCue);
            Vector3 ears = SoundPlayer.EarPosition;
            IReadOnlyList<CreatureSounds> all = CreatureSounds.All;
            for (int i = 0; i < all.Count; i++)
            {
                CreatureSounds creature = all[i];
                SoundCue cue = creature.IsRaider ? raider : zombie;
                if (cue == null || creature.Feet == null)
                {
                    continue;
                }
                Vector3 way = creature.transform.position - ears;
                float distance = way.sqrMagnitude;
                if (distance > cue.maxDistance * cue.maxDistance)
                {
                    continue;
                }
                float score = distance * Mathf.Lerp(1f, UnseenFirst, Unseen(creature.transform.position));
                int at = near.Count;
                while (at > 0 && near[at - 1].Score > score)
                {
                    at--;
                }
                if (at >= library.stepEnemies)
                {
                    continue;
                }
                near.Insert(at, new Near { Creature = creature, Score = score });
                if (near.Count > library.stepEnemies)
                {
                    near.RemoveAt(near.Count - 1);
                }
            }
        }

        /// <summary>0 — враг перед глазами, 1 — у героя за спиной или за краем экрана.</summary>
        private float Unseen(Vector3 position)
        {
            if (cam != null)
            {
                Vector3 view = cam.WorldToViewportPoint(position);
                if (view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f)
                {
                    return 1f;
                }
            }
            Vector3 way = position - hero.position;
            way.y = 0f;
            return way.sqrMagnitude < 0.01f ? 1f : 0.5f - 0.5f * Vector3.Dot(hero.forward, way.normalized);
        }

        private void Play(SoundLibrary library, CreatureSounds creature, int rank)
        {
            SoundCue cue = library.Find(creature.IsRaider ? raiderCue : zombieCue);
            if (cue == null)
            {
                return;
            }
            Vector3 position = creature.transform.position;
            // Источник сам затихает с расстоянием по прямой; ещё раз то же — и по громкости ясно, далеко враг или рядом
            float closeness = Mathf.InverseLerp(cue.maxDistance, cue.minDistance, Vector3.Distance(position, SoundPlayer.EarPosition));
            float volume = cue.volume * GameSettings.Volume(cue.channel) * closeness
                * Mathf.Lerp(library.stepInFront, 1f, Mathf.SmoothStep(0f, 1f, Unseen(position)))
                * Mathf.Lerp(library.stepWalking, 1f, Mathf.InverseLerp(WalkSpeed, RunSpeed, creature.Feet.Speed))
                * Mathf.Pow(library.stepCrowd, rank);
            if (volume <= 0.001f)
            {
                return;
            }
            AudioSource source = FreeSource(library.stepEnemies);
            AudioClip clip = SoundPlayer.PickClip(cue);
            if (source == null || clip == null)
            {
                return;
            }
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = Random.Range(cue.pitch.x, cue.pitch.y) * creature.Pitch;
            source.priority = cue.priority;
            source.spatialBlend = 1f;
            source.spread = library.stepSpread;
            source.minDistance = cue.minDistance;
            source.maxDistance = Mathf.Max(cue.minDistance + 0.1f, cue.maxDistance);
            source.transform.position = position;
            source.Play();
        }

        /// <summary>Свободный голос; все заняты — шаг пропускаем, рядом и так топают.</summary>
        private AudioSource FreeSource(int limit)
        {
            foreach (AudioSource source in sources)
            {
                if (!source.isPlaying)
                {
                    return source;
                }
            }
            if (sources.Count >= limit)
            {
                return null;
            }
            AudioSource added = GetComponent<SoundPlayer>().NewSource("Step " + sources.Count);
            sources.Add(added);
            return added;
        }
    }
}
