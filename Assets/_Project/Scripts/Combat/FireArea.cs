using SurvivalLife.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Живой огонь из частиц (префаб Resources/Effects/FX_Fire, меню Survival Life → Effects → Create Fire;
    /// кислота — тот же компонент в FX_Acid, меню Create Acid):
    /// языки пламени, угольки, дым, мерцающий свет. На земле (<see cref="SpawnGround"/>) — Молотов, след Пиромана,
    /// горящая бочка, сюрпризы Конферансье, вечный огонь Нефтебазы; гаснет и оставляет пятно гари.
    /// На теле (<see cref="SpawnOnBody"/>) — горящий зомби/герой.
    /// Нет префаба — методы возвращают null, вызывающий показывает старый вид.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class FireArea : MonoBehaviour
    {
        public const string ResourcePath = "Effects/FX_Fire";
        /// <summary>Кислотная лужа на том же компоненте: пузыри, брызги, ядовитый пар, зеленоватый свет, разъеденное пятно.</summary>
        public const string AcidPath = "Effects/FX_Acid";
        /// <summary>Живая кислота на земле (материал диска <see cref="HazardZone"/>).</summary>
        public const string AcidGroundPath = "Effects/M_AcidGround";
        /// <summary>Обугленная земля под огнём (материал дисков <see cref="HazardZone"/>).</summary>
        public const string GroundPath = "Effects/M_FireGround";

        /// <summary>Больше светящихся костров одновременно не надо: дорого для телефона.</summary>
        private const int MaxLights = 6;
        private const float ScorchLife = 12f;
        private const float LightFade = 0.6f;

        private static int activeLights;

        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem core;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem scorch;
        [SerializeField] private Light glow;
        [SerializeField] private float lightIntensity = 2.5f;

        private float radius = 1f;
        private float startTime;
        private float stopTime;
        private float endTime = float.MaxValue;
        private float destroyAt = float.MaxValue;
        private float seed;
        private bool burning;
        private bool hasLight;
        private bool ground;

        public bool IsBurning => burning;

        /// <summary>
        /// Огонь (или кислота — <paramref name="resourcePath"/> = <see cref="AcidPath"/>) на земле
        /// на <paramref name="duration"/> секунд, потом гаснет и оставляет пятно.
        /// </summary>
        public static FireArea SpawnGround(Vector3 position, float radius, float duration, string resourcePath = ResourcePath)
        {
            FireArea prefab = Resources.Load<FireArea>(resourcePath);
            if (prefab == null)
            {
                return null;
            }
            FireArea fire = Instantiate(prefab, new Vector3(position.x, 0.05f, position.z), Quaternion.identity);
            fire.ground = true;
            fire.endTime = Time.time + duration;
            fire.Configure(radius, 1f, 0.15f);
            fire.TryTakeLight();
            return fire;
        }

        /// <summary>Пар и капли над прямоугольным бассейном кислоты на весь рейд. Без света: иначе бассейны заняли бы все места у огня.</summary>
        public static FireArea SpawnPool(Vector3 center, Vector2 size)
        {
            FireArea prefab = Resources.Load<FireArea>(AcidPath);
            if (prefab == null)
            {
                return null;
            }
            FireArea pool = Instantiate(prefab, new Vector3(center.x, center.y, center.z), Quaternion.identity);
            pool.ground = true;
            pool.Configure(Mathf.Sqrt(size.x * size.y) * 0.5f, 1f, 0.15f);
            foreach (ParticleSystem part in new[] { pool.embers, pool.smoke })
            {
                if (part != null)
                {
                    var shape = part.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.rotation = new Vector3(-90f, 0f, 0f);
                    shape.scale = new Vector3(size.x * 0.92f, size.y * 0.92f, 0.01f);
                }
            }
            return pool;
        }

        /// <summary>Пламя на теле (без света и гари): висит на <paramref name="body"/>, гасится <see cref="Stop"/>.</summary>
        public static FireArea SpawnOnBody(Transform body, float height)
        {
            FireArea prefab = Resources.Load<FireArea>(ResourcePath);
            if (prefab == null || body == null)
            {
                return null;
            }
            FireArea fire = Instantiate(prefab, body);
            fire.transform.localPosition = Vector3.zero;
            fire.transform.position = body.position + Vector3.up * height;
            fire.transform.rotation = Quaternion.identity;
            // Пламя едет вместе с телом: у бегущего оно не остаётся хвостом позади
            foreach (ParticleSystem part in new[] { fire.flames, fire.core })
            {
                if (part != null)
                {
                    var main = part.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
            }
            fire.Configure(0.42f, 0.75f, 1.8f);
            return fire;
        }

        /// <summary>Снова разгореться (горящее тело подожгли ещё раз).</summary>
        public void Play()
        {
            if (burning)
            {
                return;
            }
            burning = true;
            startTime = Time.time;
            PlaySystem(flames);
            PlaySystem(core);
            PlaySystem(embers);
            PlaySystem(smoke);
        }

        /// <summary>Погаснуть: новые частицы не появляются, старые догорают.</summary>
        /// <summary>Погасить огонь на земле раньше срока (зону потушили): пламя опадает, остаётся гарь.</summary>
        public void Extinguish()
        {
            if (ground && burning)
            {
                endTime = Mathf.Min(endTime, Time.time + 0.3f);
            }
        }

        public void Stop()
        {
            if (!burning)
            {
                return;
            }
            burning = false;
            stopTime = Time.time;
            StopSystem(flames);
            StopSystem(core);
            StopSystem(embers);
            StopSystem(smoke);
        }

        private void Configure(float zoneRadius, float sizeScale, float minArea)
        {
            radius = Mathf.Max(0.2f, zoneRadius);
            seed = Random.value * 100f;
            bool low = GameSettings.Quality == 0;
            float area = Mathf.Clamp(radius * radius, minArea, 8f) * (low ? 0.5f : 1f);
            float size = Mathf.Clamp(0.7f + radius * 0.25f, 0.6f, 1.5f) * sizeScale;

            // Высокие языки держатся ближе к середине, низкие и угольки доходят до края опасного круга
            Prepare(flames, area, size, 0.68f);
            Prepare(core, area, size, 0.9f);
            Prepare(embers, area, 1f, 0.85f);
            if (low && smoke != null)
            {
                smoke.gameObject.SetActive(false);
                smoke = null;
            }
            Prepare(smoke, area * 0.7f, size, 0.7f);
            if (glow != null)
            {
                glow.enabled = false;
                glow.range = Mathf.Max(4f, radius * 4f);
            }
            burning = false;
            Play();
        }

        private void Prepare(ParticleSystem system, float rateScale, float sizeScale, float spread)
        {
            if (system == null)
            {
                return;
            }
            var shape = system.shape;
            shape.radius = radius * spread;
            var emission = system.emission;
            emission.rateOverTimeMultiplier *= rateScale;
            var main = system.main;
            if (main.startSize3D)
            {
                main.startSizeXMultiplier *= sizeScale;
                main.startSizeYMultiplier *= sizeScale;
            }
            else
            {
                main.startSizeMultiplier *= sizeScale;
            }
        }

        private static void PlaySystem(ParticleSystem system)
        {
            if (system != null)
            {
                system.Play(false);
            }
        }

        private static void StopSystem(ParticleSystem system)
        {
            if (system != null)
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void TryTakeLight()
        {
            if (glow == null || GameSettings.Quality == 0 || activeLights >= MaxLights)
            {
                return;
            }
            activeLights++;
            hasLight = true;
            glow.enabled = true;
            glow.intensity = 0f;
        }

        private void ReleaseLight()
        {
            if (!hasLight)
            {
                return;
            }
            hasLight = false;
            activeLights = Mathf.Max(0, activeLights - 1);
            if (glow != null)
            {
                glow.enabled = false;
            }
        }

        private void Update()
        {
            // Языки пламени гаснут чуть раньше конца зоны — вместе с её диском
            if (ground && burning && Time.time >= endTime - 0.3f)
            {
                Stop();
                LeaveScorch();
                destroyAt = Time.time + ScorchLife + 0.5f;
            }

            if (hasLight)
            {
                float fadeIn = Mathf.Clamp01((Time.time - startTime) / 0.25f);
                float fadeOut = burning ? 1f : Mathf.Clamp01(1f - (Time.time - stopTime) / LightFade);
                float flicker = 0.7f + 0.45f * Mathf.PerlinNoise(Time.time * 7f, seed);
                glow.intensity = lightIntensity * fadeIn * fadeOut * flicker;
                if (!burning && fadeOut <= 0f)
                {
                    ReleaseLight();
                }
            }

            if (Time.time >= destroyAt)
            {
                Destroy(gameObject);
            }
        }

        private void LeaveScorch()
        {
            if (scorch == null)
            {
                return;
            }
            var emit = new ParticleSystem.EmitParams
            {
                position = new Vector3(transform.position.x, 0.03f, transform.position.z),
                applyShapeToPosition = false,
                startSize = radius * 2.3f,
                startLifetime = ScorchLife,
                rotation = Random.Range(0f, 360f),
            };
            scorch.Emit(emit, 1);
        }

        private void OnDestroy()
        {
            ReleaseLight();
        }

#if UNITY_EDITOR
        public void SetupInEditor(ParticleSystem flameSystem, ParticleSystem coreSystem, ParticleSystem emberSystem,
            ParticleSystem smokeSystem, ParticleSystem scorchSystem, Light light, float intensity)
        {
            flames = flameSystem;
            core = coreSystem;
            embers = emberSystem;
            smoke = smokeSystem;
            scorch = scorchSystem;
            glow = light;
            lightIntensity = intensity;
        }
#endif
    }
}
