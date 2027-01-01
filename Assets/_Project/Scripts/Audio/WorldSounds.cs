using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Звуки предметов и локаций: взрывы, искры от пуль, кислота, рубильники, сирена, генератор, конвейер, огонь.
    /// Узнаёт о событиях из <see cref="EffectPool.Played"/> и <see cref="NoiseEvents.NoiseMade"/>:
    /// предмет «шумит» для зомби из своей точки — по точке и понятно, что именно зазвучало.
    /// </summary>
    public class WorldSounds : MonoBehaviour
    {
        private struct Noisy
        {
            public Vector3 Position;
            public string Cue;
        }

        /// <summary>Постоянный звук (огонь, генератор): играет у ближайшего к ушам источника.</summary>
        private class Loop
        {
            public string Cue;
            public AudioSource Source;
            public Transform Target;
            public float Fade;
        }

        private const float SamePoint = 1.2f;
        private const float RefreshInterval = 0.5f;
        private const float FadeSeconds = 0.6f;

        /// <summary>По имени предмета видно, что он железный: пуля звенит, а не бьёт в стену.</summary>
        private readonly string[] metalNames =
            { "Car", "Barrel", "Metal", "Tank", "Container", "Truck", "Generator", "Pipe", "Gate" };

        private readonly List<Noisy> noisy = new List<Noisy>();
        private readonly List<Loop> loops = new List<Loop>();
        private AcidPool[] acidPools = new AcidPool[0];
        private ToxicPuddle[] puddles = new ToxicPuddle[0];
        private PowerGenerator[] generators = new PowerGenerator[0];
        private LowerPower[] powers = new LowerPower[0];
        private CityList cityList; // генератор крана и лодка в Затопленном городе
        private ConveyorBelt[] conveyors = new ConveyorBelt[0];
        private WorksTruck truck; // грузовик с людьми на заводе
        private ApcCall apc; // броневик Дойла: зовут посреди рейда
        private AlarmCar[] cars = new AlarmCar[0];
        private StashGate[] gates = new StashGate[0];
        private bool[] gateOpen = new bool[0];
        private Camp.NightBattleView battle;
        private SceneKind scene;
        private float nextRefresh;

        private void Awake()
        {
            var player = GetComponent<SoundPlayer>();
            foreach (string cue in new[] { "loop_fire", "loop_fire", "loop_acid", "loop_generator", "loop_conveyor", "car_alarm", "loop_boat", "loop_truck" })
            {
                AudioSource source = player.NewSource("Loop " + cue);
                source.loop = true;
                source.spatialBlend = 1f;
                loops.Add(new Loop { Cue = cue, Source = source });
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            NoiseEvents.NoiseMade += OnNoise;
            EffectPool.Played += OnEffect;
            Adopt();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            NoiseEvents.NoiseMade -= OnNoise;
            EffectPool.Played -= OnEffect;
        }

        private void OnSceneLoaded(Scene loaded, LoadSceneMode mode) => Adopt();

        /// <summary>Генератор крана и лодка: «Список Элиаса» ставит себя сам, позже нас.</summary>
        public void Hear(CityList list) => cityList = list;

        private void Adopt()
        {
            scene = SoundScene.Current;
            battle = scene == SceneKind.Base ? FindAnyObjectByType<Camp.NightBattleView>() : null;
            noisy.Clear();
            bool raid = scene == SceneKind.Raid;
            acidPools = raid ? FindObjectsByType<AcidPool>() : new AcidPool[0];
            puddles = raid ? FindObjectsByType<ToxicPuddle>() : new ToxicPuddle[0];
            generators = raid ? FindObjectsByType<PowerGenerator>() : new PowerGenerator[0];
            powers = raid ? FindObjectsByType<LowerPower>() : new LowerPower[0];
            conveyors = raid ? FindObjectsByType<ConveyorBelt>() : new ConveyorBelt[0];
            truck = raid ? FindAnyObjectByType<WorksTruck>() : null;
            apc = raid ? FindAnyObjectByType<ApcCall>() : null;
            cars = raid ? FindObjectsByType<AlarmCar>() : new AlarmCar[0];
            gates = raid ? FindObjectsByType<StashGate>() : new StashGate[0];
            gateOpen = new bool[gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                gateOpen[i] = gates[i].IsOpen;
            }
            if (raid)
            {
                Listen(FindObjectsByType<ConveyorSwitch>(), "switch_heavy");
                Listen(FindObjectsByType<SluiceDrain>(), "valve");
                Listen(FindObjectsByType<FuelValve>(), "valve");
                Listen(FindObjectsByType<CampSiren>(), "siren");
                Listen(FindObjectsByType<Searchlight>(), "siren");
                Listen(FindObjectsByType<Loudspeaker>(), "march");
                Listen(FindObjectsByType<AmmoniaTank>(), "steam");
                Listen(FindObjectsByType<AcidTank>(), "acid_geyser");
                Listen(FindObjectsByType<BodyBag>(), "bag_burst");
            }
        }

        private void Listen(Component[] objects, string cue)
        {
            foreach (Component item in objects)
            {
                noisy.Add(new Noisy { Position = item.transform.position, Cue = cue });
            }
        }

        private void OnNoise(Vector3 position, float radius)
        {
            // Герой, враги и ящики озвучены отдельно: здесь только предметы, ближайший к точке шума
            string cue = null;
            float best = SamePoint * SamePoint;
            foreach (Noisy item in noisy)
            {
                Vector3 d = item.Position - position;
                d.y = 0f;
                if (d.sqrMagnitude < best)
                {
                    best = d.sqrMagnitude;
                    cue = item.Cue;
                }
            }
            if (cue != null)
            {
                SoundPlayer.PlayAt(cue, position);
            }
        }

        private void OnEffect(string path, Vector3 point, float size, Collider surface)
        {
            switch (path)
            {
                case EffectPool.ImpactPath:
                    SoundPlayer.PlayAt(IsMetal(surface) ? "hit_metal" : "hit_wall", point);
                    break;
                case EffectPool.ExplosionPath:
                    SoundPlayer.PlayAt("explosion", point, 1f, Mathf.Clamp(1.15f - size * 0.03f, 0.85f, 1.1f));
                    break;
                case EffectPool.StompPath:
                    SoundPlayer.PlayAt("stomp", point);
                    break;
                case EffectPool.FlameShotPath:
                    SoundPlayer.PlayAt("flame_shot", point);
                    break;
                case EffectPool.AcidSplashPath:
                    SoundPlayer.PlayAt("acid_splash", point, Mathf.Clamp(size, 0.5f, 1f));
                    break;
                case EffectPool.AcidGeyserPath:
                    SoundPlayer.PlayAt("acid_geyser", point);
                    break;
                case EffectPool.DeathPath:
                    if (battle != null && battle.IsActive && !battle.IsLive) // в рейде враг кричит сам (CreatureSounds)
                    {
                        SoundPlayer.PlayAt(battle.IsRaid ? "raider_death" : "zombie_death", point);
                    }
                    break;
            }
        }

        private bool IsMetal(Collider surface)
        {
            if (surface == null)
            {
                return false;
            }
            string n = surface.name;
            foreach (string word in metalNames)
            {
                if (n.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- Постоянные звуки ----------

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshInterval;
                ChooseLoops();
                CheckGates();
            }
            foreach (Loop loop in loops)
            {
                PlayLoop(loop);
            }
        }

        private void ChooseLoops()
        {
            foreach (Loop loop in loops)
            {
                loop.Target = null;
            }
            if (scene != SceneKind.Raid && scene != SceneKind.Base)
            {
                return;
            }
            foreach (FireArea area in FindObjectsByType<FireArea>())
            {
                if (area.IsBurning)
                {
                    bool acid = area.name.IndexOf("Acid", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    Offer(acid ? "loop_acid" : "loop_fire", area.transform);
                }
            }
            foreach (AcidPool pool in acidPools)
            {
                Offer("loop_acid", pool != null ? pool.transform : null);
            }
            foreach (ToxicPuddle puddle in puddles)
            {
                Offer("loop_acid", puddle != null ? puddle.transform : null);
            }
            foreach (PowerGenerator generator in generators)
            {
                Offer("loop_generator", generator != null && generator.IsOn ? generator.transform : null);
            }
            foreach (LowerPower power in powers)
            {
                Offer("loop_generator", power != null && power.IsLoud ? power.transform : null);
            }
            Offer("loop_generator", cityList != null ? cityList.Loud : null);
            Offer("loop_truck", truck != null && truck.Engine ? truck.transform : null);
            Offer("loop_truck", apc != null ? apc.Motor : null);
            Offer("loop_boat", cityList != null ? cityList.Engine : null);
            foreach (ConveyorBelt belt in conveyors)
            {
                Offer("loop_conveyor", belt != null && belt.IsRunning ? belt.transform : null);
            }
            foreach (AlarmCar car in cars)
            {
                Offer("car_alarm", car != null && car.Howling ? car.transform : null);
            }
        }

        /// <summary>Источник ближе уже выбранного — петля переходит к нему.</summary>
        private void Offer(string cue, Transform target)
        {
            foreach (Loop loop in loops)
            {
                if (target == null)
                {
                    return;
                }
                if (loop.Cue == cue && (loop.Target == null || Distance(target) < Distance(loop.Target)))
                {
                    (loop.Target, target) = (target, loop.Target); // прежний попробует занять следующую петлю
                }
            }
        }

        private static float Distance(Transform target) => (target.position - SoundPlayer.EarPosition).sqrMagnitude;

        private static void PlayLoop(Loop loop)
        {
            SoundCue cue = SoundPlayer.Library != null ? SoundPlayer.Library.Find(loop.Cue) : null;
            bool heard = cue != null && loop.Target != null && Distance(loop.Target) < cue.maxDistance * cue.maxDistance;
            loop.Fade = Mathf.MoveTowards(loop.Fade, heard ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            if (heard)
            {
                loop.Source.transform.position = loop.Target.position;
                if (loop.Source.clip == null)
                {
                    loop.Source.clip = cue.clips[0];
                    loop.Source.minDistance = cue.minDistance;
                    loop.Source.maxDistance = cue.maxDistance;
                    loop.Source.priority = cue.priority;
                    loop.Source.time = Random.Range(0f, loop.Source.clip.length * 0.9f);
                    loop.Source.Play();
                }
            }
            else if (loop.Fade <= 0f && loop.Source.clip != null)
            {
                loop.Source.Stop();
                loop.Source.clip = null;
            }
            loop.Source.volume = cue != null ? cue.volume * GameSettings.Volume(cue.channel) * loop.Fade : 0f;
        }

        private void CheckGates()
        {
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] != null && gates[i].IsOpen && !gateOpen[i])
                {
                    gateOpen[i] = true;
                    SoundPlayer.PlayAt("gate_metal", gates[i].transform.position);
                }
            }
        }
    }
}
