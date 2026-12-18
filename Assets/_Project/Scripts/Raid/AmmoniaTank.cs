using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Баллон с аммиаком (Мясокомбинат): прострелил — вырывается ядовитое облако на <see cref="cloudSeconds"/>,
    /// травит всех внутри (и героя тоже) и чуть замедляет. Инструмент против толпы с риском для себя.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class AmmoniaTank : MonoBehaviour
    {
        [SerializeField] private float radius = 4.5f;
        [SerializeField] private float cloudSeconds = 15f;
        [SerializeField] private float dps = 10f;
        [SerializeField] private Material hazardMaterial;
        [Tooltip("Материал дыма для облака (Art/Effects/M_FX_Smoke); пусто — без облака частиц")]
        [SerializeField] private Material gasMaterial;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Died += Burst;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Died -= Burst;
            }
        }

        private void Burst()
        {
            Vector3 ground = new Vector3(transform.position.x, 0f, transform.position.z);
            var zone = new GameObject("AmmoniaCloud");
            zone.transform.position = ground;
            zone.AddComponent<HazardZone>().Setup(radius, cloudSeconds, dps, 0.75f, hazardMaterial,
                new Color(0.80f, 0.85f, 0.45f), new Color(0.92f, 0.95f, 0.65f), DamageType.Physical, 0f, 0f);
            if (gasMaterial != null)
            {
                SpawnCloud(ground);
            }
            NoiseEvents.Emit(ground, 14f); // шипение
            Destroy(gameObject);
        }

        /// <summary>Облако частиц: бледно-жёлтый пар, висит и расползается, гаснет вместе с зоной.</summary>
        private void SpawnCloud(Vector3 ground)
        {
            var go = new GameObject("AmmoniaGas");
            go.transform.position = ground + Vector3.up * 0.6f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = cloudSeconds;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.85f, 0.88f, 0.55f, 0.35f);
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var emission = ps.emission;
            emission.rateOverTime = GameSettings.Quality == 0 ? 6f : 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.7f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(g);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = gasMaterial;
            ps.Play();
            Destroy(go, cloudSeconds + 4.5f);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Material hazard, Material gas)
        {
            hazardMaterial = hazard;
            gasMaterial = gas;
        }
#endif
    }
}
