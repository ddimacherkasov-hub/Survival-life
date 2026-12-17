using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Вид сезона на базе (этап 6.5б): цвет земли (зимой снег, осенью рыжая, летом выгоревшая), снегопад и листопад
    /// над героем. Плавно переходит за blendHours от начала сезона (DayCycle). Внутри комнаты погоды нет.
    /// Свет и небо по сезону — в DayCycle.
    /// </summary>
    public class SeasonView : MonoBehaviour
    {
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private CampController camp;
        [SerializeField] private LivingRooms rooms;
        [Tooltip("Земля базы")]
        [SerializeField] private Renderer ground;
        [SerializeField] private ParticleSystem snow;
        [SerializeField] private ParticleSystem leaves;
        [Tooltip("На какой высоте над героем рождается погода")]
        [SerializeField] private float weatherHeight = 14f;

        private MaterialPropertyBlock block;
        private Color groundBase = Color.white;
        private float snowRate, leavesRate;

        public float SnowRate => snow != null ? snow.emission.rateOverTime.constant : 0f;
        public float LeavesRate => leaves != null ? leaves.emission.rateOverTime.constant : 0f;
        public Color GroundColor { get; private set; }

        private void Start()
        {
            if (ground != null && ground.sharedMaterial != null && ground.sharedMaterial.HasProperty("_BaseColor"))
            {
                groundBase = ground.sharedMaterial.GetColor("_BaseColor");
            }
            snowRate = snow != null ? snow.emission.rateOverTime.constant : 0f;
            leavesRate = leaves != null ? leaves.emission.rateOverTime.constant : 0f;
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            if (dayCycle == null || dayCycle.Seasons == null)
            {
                return;
            }
            if (ground != null)
            {
                block ??= new MaterialPropertyBlock();
                GroundColor = dayCycle.SeasonGround(groundBase);
                ground.GetPropertyBlock(block);
                block.SetColor("_BaseColor", GroundColor);
                block.SetColor("_Color", GroundColor);
                ground.SetPropertyBlock(block);
            }
            bool outside = rooms == null || !rooms.HeroInside;
            Vector3 center = camp != null && camp.Hero != null ? camp.Hero.position : Vector3.zero;
            SetWeather(snow, snowRate, outside ? dayCycle.WeatherAmount(SeasonWeather.Snow) : 0f, center);
            SetWeather(leaves, leavesRate, outside ? dayCycle.WeatherAmount(SeasonWeather.Leaves) : 0f, center);
        }

        private void SetWeather(ParticleSystem system, float fullRate, float amount, Vector3 center)
        {
            if (system == null)
            {
                return;
            }
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = fullRate * amount;
            system.transform.position = new Vector3(center.x, weatherHeight, center.z);
            if (amount <= 0f && system.particleCount > 0 && rooms != null && rooms.HeroInside)
            {
                system.Clear(); // зашёл в дом — снег за спиной не идёт внутрь
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(DayCycle cycle, CampController campController, LivingRooms livingRooms, Renderer groundRenderer,
            ParticleSystem snowSystem, ParticleSystem leavesSystem)
        {
            dayCycle = cycle;
            camp = campController;
            rooms = livingRooms;
            ground = groundRenderer;
            snow = snowSystem;
            leaves = leavesSystem;
        }
#endif
    }
}
