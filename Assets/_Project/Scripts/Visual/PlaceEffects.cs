using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Эффекты, стоящие на карте (пар, искры, лампы, дымка завода): работают только рядом с героем, поэтому их может быть
    /// много. На телефоне и на низкой графике остаются только главные: пар у труб, дымка над лужами, часть ламп.
    /// Ставит генератор сцены; каждый дочерний объект — один эффект.
    /// </summary>
    public class PlaceEffects : MonoBehaviour
    {
        private const float CheckInterval = 0.35f;
        private const float PoorRate = 0.55f; // на телефоне клубов вдвое меньше
        private static readonly int KindId = Shader.PropertyToID("_Kind"); // 2 — дым (Flame.shader)
        private static readonly Color NightAir = new Color(0.40f, 0.46f, 0.60f);

        [Tooltip("Ближе этого к герою эффект включён: чуть дальше края кадра")]
        [SerializeField] private float reach = 25f;
        [Tooltip("Украшения: на телефоне и низкой графике их нет")]
        [SerializeField] private List<GameObject> extras = new List<GameObject>();

        private readonly List<GameObject> spots = new List<GameObject>();
        private Transform hero;
        private float nextCheck;

        /// <summary>Сколько эффектов сейчас работает. Для проверок.</summary>
        public int Running { get; private set; }

        private void Awake()
        {
            bool poor = Application.isMobilePlatform || GameSettings.Quality == 0;
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                if (!poor || !extras.Contains(child.gameObject))
                {
                    spots.Add(child.gameObject);
                }
            }
            if (poor)
            {
                foreach (ParticleSystem cloud in Clouds())
                {
                    ParticleSystem.EmissionModule emission = cloud.emission;
                    emission.rateOverTimeMultiplier *= PoorRate;
                }
            }
        }

        /// <summary>Дым и пар сами не темнеют: ночью их красим под ночной воздух, иначе они светились бы.</summary>
        private void Start()
        {
            if (!RaidConditions.Current.Night)
            {
                return;
            }
            foreach (ParticleSystem cloud in Clouds())
            {
                ParticleSystem.MainModule main = cloud.main;
                main.startColor = new ParticleSystem.MinMaxGradient(main.startColor.colorMin * NightAir, main.startColor.colorMax * NightAir);
            }
        }

        private IEnumerable<ParticleSystem> Clouds()
        {
            foreach (GameObject spot in spots)
            {
                foreach (ParticleSystem cloud in spot.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Material look = cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    if (look != null && look.HasProperty(KindId) && look.GetFloat(KindId) > 1.5f)
                    {
                        yield return cloud;
                    }
                }
            }
        }

        private void Update()
        {
            if (Time.time < nextCheck)
            {
                return;
            }
            nextCheck = Time.time + CheckInterval;
            if (hero == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null)
                {
                    return;
                }
                hero = player.transform;
            }
            Running = 0;
            float far = reach * Mathf.Max(1f, GameSettings.CameraHeight);
            foreach (GameObject spot in spots)
            {
                Vector3 to = spot.transform.position - hero.position;
                bool near = to.x * to.x + to.z * to.z < far * far;
                if (spot.activeSelf != near)
                {
                    spot.SetActive(near);
                }
                Running += near ? 1 : 0;
            }
        }

#if UNITY_EDITOR
        public void AddInEditor(GameObject spot, bool extra)
        {
            spot.transform.SetParent(transform, true);
            if (extra)
            {
                extras.Add(spot);
            }
        }
#endif
    }
}
