using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Шаги врагов: зомби и рейдеры в рейде, орда и рейдеры в бою за базу; личинки не шагают, а хлюпают на каждом рывке тела.
    /// Слышно, кто подходит, с какой стороны и насколько близко. Чтобы толпа не гудела, звучат только несколько ближайших
    /// (в рейде кого игрок не видит — раньше тех, кто перед глазами; на базе — только те, кто идёт, а не стоит у ограды),
    /// каждый следующий тише. Голоса у шагов свои: выстрелам и рыку они места не занимают.
    /// Громкость и дальность — звуки step_zombie_…, step_raider_… и step_larva в SoundLibrary.asset, остальное — раздел
    /// «Шаги врагов» там же.
    /// </summary>
    public class EnemySteps : MonoBehaviour
    {
        private const float ChooseInterval = 0.2f;
        private const float WalkSpeed = 1.2f;   // шагом — тише…
        private const float RunSpeed = 4f;      // …бегом — в полную силу
        private const float UnseenFirst = 0.15f; // насколько «ближе» считается тот, кого не видно

        private struct Near
        {
            public EnemyFeet Feet;
            public float Score;
        }

        private readonly List<Near> near = new List<Near>();
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly Dictionary<BattleFigure, EnemyFeet> figures = new Dictionary<BattleFigure, EnemyFeet>();
        private Transform hero;
        private Camera cam;
        private NightBattleView battle;
        private SceneKind scene;
        // По одному звуку на поверхность; первый — на случай, если карты сцены нет
        private readonly SoundCue[] zombieCues = new SoundCue[StepGround.Names.Length];
        private readonly SoundCue[] raiderCues = new SoundCue[StepGround.Names.Length];
        private SoundCue zombieCue, raiderCue, larvaCue;
        private StepGround ground;
        private float nextChoose;

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene loaded, LoadSceneMode mode) => Adopt();

        private void Adopt()
        {
            near.Clear();
            figures.Clear();
            nextChoose = 0f;
            scene = SoundScene.Current;
            var movement = scene == SceneKind.Raid ? FindAnyObjectByType<PlayerMovement>() : null;
            hero = movement != null ? movement.transform : null;
            battle = scene == SceneKind.Base ? FindAnyObjectByType<NightBattleView>() : null;
            SoundLibrary library = SoundPlayer.Library;
            LocationSound place = library == null ? null
                : scene == SceneKind.Raid ? library.ForLocation(SoundScene.LocationId)
                : scene == SceneKind.Base ? library.baseCamp : null;
            string usual = place != null ? place.steps : "step_dirt";
            usual = usual.Substring(usual.LastIndexOf('_') + 1);
            zombieCue = CueFor(library, usual, "zombie");
            raiderCue = CueFor(library, usual, "raider");
            larvaCue = library != null ? library.Find("step_larva") : null;
            for (int i = 0; i < StepGround.Names.Length; i++)
            {
                zombieCues[i] = CueFor(library, StepGround.Names[i], "zombie");
                raiderCues[i] = CueFor(library, StepGround.Names[i], "raider");
            }
            ground = place != null ? StepGround.Load(SceneManager.GetActiveScene().name) : null;
        }

        /// <summary>Металл → step_zombie_metal; такого звука нет — шаги по грунту.</summary>
        private static SoundCue CueFor(SoundLibrary library, string surface, string who) =>
            library == null ? null : library.Find("step_" + who + "_" + surface) ?? library.Find("step_" + who + "_dirt");

        private SoundCue CueOf(EnemyFeet feet)
        {
            if (feet.Kind == StepKind.Larva)
            {
                return larvaCue;
            }
            bool raider = feet.Kind == StepKind.Raider;
            if (Raid.FloodWater.IsWet(feet.Position))
            {
                return (raider ? raiderCues : zombieCues)[(int)StepSurface.Water];
            }
            if (ground == null || !ground.TryGet(feet.Position, out StepSurface surface, out _))
            {
                return raider ? raiderCue : zombieCue;
            }
            return (raider ? raiderCues : zombieCues)[(int)surface];
        }

        /// <summary>На базе «уши» — центр экрана, а не герой, и ограда от них далеко: шаги слышны с большего расстояния.</summary>
        private float Reach(SoundLibrary library) => battle != null ? library.stepBaseReach : 1f;

        private void LateUpdate()
        {
            SoundLibrary library = SoundPlayer.Library;
            if (library == null || Time.timeScale <= 0f)
            {
                return;
            }
            bool fight = battle != null && battle.IsActive;
            if (hero == null && !fight)
            {
                if (figures.Count > 0)
                {
                    figures.Clear();
                    near.Clear();
                }
                return;
            }
            if (Time.time >= nextChoose)
            {
                nextChoose = Time.time + ChooseInterval;
                Choose(library);
            }
            for (int i = 0; i < near.Count; i++)
            {
                EnemyFeet feet = near[i].Feet;
                if (feet.Alive && feet.Step(library, Time.deltaTime))
                {
                    Play(library, feet, i);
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
            if (battle != null && !battle.IsLive) // ночная орда настоящая — как в рейде
            {
                ChooseInBattle(library);
                return;
            }
            IReadOnlyList<CreatureSounds> all = CreatureSounds.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Feet != null)
                {
                    Consider(library, all[i].Feet);
                }
            }
        }

        /// <summary>Бой за базу: фигуры — картинка без событий, поэтому берём их прямо из-под NightBattleView.</summary>
        private void ChooseInBattle(SoundLibrary library)
        {
            Transform root = battle.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                if (!root.GetChild(i).TryGetComponent(out BattleFigure figure))
                {
                    continue;
                }
                if (!figures.TryGetValue(figure, out EnemyFeet feet))
                {
                    feet = new EnemyFeet(figure.transform, figure is RaidFigure ? StepKind.Raider : StepKind.Zombie);
                    figures.Add(figure, feet);
                }
                // Ближе всех всегда те, кто уже стоит у ограды: они бы заняли все места и молчали
                if (feet.MovedSinceLastCheck() && feet.Alive)
                {
                    Consider(library, feet);
                }
            }
        }

        private void Consider(SoundLibrary library, EnemyFeet feet)
        {
            SoundCue cue = CueOf(feet);
            if (cue == null)
            {
                return;
            }
            float distance = (feet.Position - SoundPlayer.EarPosition).sqrMagnitude;
            float reach = cue.maxDistance * Reach(library);
            if (distance > reach * reach)
            {
                return;
            }
            float score = distance * Mathf.Lerp(1f, UnseenFirst, Unseen(feet.Position));
            int at = near.Count;
            while (at > 0 && near[at - 1].Score > score)
            {
                at--;
            }
            if (at >= library.stepEnemies)
            {
                return;
            }
            near.Insert(at, new Near { Feet = feet, Score = score });
            if (near.Count > library.stepEnemies)
            {
                near.RemoveAt(near.Count - 1);
            }
        }

        /// <summary>0 — враг перед глазами, 1 — у героя за спиной или за краем экрана. На базе спины нет: всегда 0.</summary>
        private float Unseen(Vector3 position)
        {
            if (hero == null)
            {
                return 0f;
            }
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

        private void Play(SoundLibrary library, EnemyFeet feet, int rank)
        {
            SoundCue cue = CueOf(feet);
            if (cue == null)
            {
                return;
            }
            Vector3 position = feet.Position;
            float reach = Mathf.Max(cue.minDistance + 0.1f, cue.maxDistance * Reach(library));
            // Источник сам затихает с расстоянием по прямой; ещё раз то же — и по громкости ясно, далеко враг или рядом.
            // На базе второй раз не нужно: орда всегда за оградой, далеко от центра экрана, и её бы не было слышно
            float closeness = battle != null ? 1f
                : Mathf.InverseLerp(reach, cue.minDistance, Vector3.Distance(position, SoundPlayer.EarPosition));
            float seen = battle != null ? library.stepBaseVolume
                : Mathf.Lerp(library.stepInFront, 1f, Mathf.SmoothStep(0f, 1f, Unseen(position)));
            float volume = cue.volume * GameSettings.Volume(cue.channel) * closeness * seen
                * Mathf.Lerp(library.stepWalking, 1f, Mathf.InverseLerp(WalkSpeed, RunSpeed, feet.Speed))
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
            source.pitch = Random.Range(cue.pitch.x, cue.pitch.y) * feet.Pitch;
            source.priority = cue.priority;
            source.spatialBlend = 1f;
            source.spread = library.stepSpread;
            source.minDistance = cue.minDistance;
            source.maxDistance = reach;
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
