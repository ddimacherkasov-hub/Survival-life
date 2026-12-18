using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Шлюз в насосной (Очистные): подошёл — насосы запускаются и сливают кислоту из бассейна-тайника
    /// за <see cref="drainTime"/> с (уровень видно опускается). Пока качают — шумят, сбегаются плевуны.
    /// Слили — решётка у пандуса поднимается (<see cref="StashGate.PowerOpen"/>): спускайся на дно к ящикам.
    /// </summary>
    public class SluiceDrain : MonoBehaviour
    {
        [SerializeField] private StashGate gate;
        [Tooltip("Поверхность кислоты в бассейне — опускается")]
        [SerializeField] private Transform acidSurface;
        [SerializeField] private float drainedHeight = -2.95f;
        [Tooltip("Рычаг/штурвал — крутится")]
        [SerializeField] private Transform wheel;
        [Tooltip("Кислота в бассейне (урон) — убирается, когда слита")]
        [SerializeField] private GameObject acidHazard;
        [SerializeField] private float useDistance = 2.6f;
        [SerializeField] private float drainTime = 20f;
        [SerializeField] private float noiseRadius = 28f;
        [SerializeField] private float noiseInterval = 1.5f;

        private Transform player;
        private bool started;
        private bool done;
        private float startY;
        private float progress;
        private float nextNoise;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            if (acidSurface != null)
            {
                startY = acidSurface.position.y;
            }
        }

        private void Update()
        {
            if (done)
            {
                return;
            }
            if (!started)
            {
                if (player == null)
                {
                    return;
                }
                Vector3 d = player.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= useDistance)
                {
                    started = true;
                    RaidNotice.Show(Loc.Get("ui.raid.sluice_open"));
                }
                return;
            }

            progress += Time.deltaTime / Mathf.Max(0.1f, drainTime);
            if (wheel != null && progress < 0.1f)
            {
                wheel.Rotate(0f, 0f, 400f * Time.deltaTime, Space.Self);
            }
            if (acidSurface != null)
            {
                Vector3 p = acidSurface.position;
                p.y = Mathf.Lerp(startY, drainedHeight, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress)));
                acidSurface.position = p;
            }
            if (Time.time >= nextNoise)
            {
                NoiseEvents.Emit(transform.position, noiseRadius); // насосы
                nextNoise = Time.time + noiseInterval;
            }
            if (progress >= 1f)
            {
                done = true;
                if (acidHazard != null)
                {
                    Destroy(acidHazard);
                }
                if (acidSurface != null)
                {
                    acidSurface.gameObject.SetActive(false);
                }
                if (gate != null)
                {
                    gate.PowerOpen();
                }
                RaidNotice.Show(Loc.Get("ui.raid.pit_drained"));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(StashGate stashGate, Transform surface, Transform wheelTransform, GameObject hazard)
        {
            gate = stashGate;
            acidSurface = surface;
            wheel = wheelTransform;
            acidHazard = hazard;
        }
#endif
    }
}
