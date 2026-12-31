using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Шлюз Затопленного города: постоял у штурвала (<see cref="HoldSpot"/>) — вода района уходит (<see cref="FloodWater.Drain"/>).
    /// Пока уходит, шумит и зовёт врагов.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class FloodSluice : MonoBehaviour
    {
        [SerializeField] private FloodWater water;
        [SerializeField] private Transform wheel;
        [SerializeField] private float drainSeconds = 20f;
        [SerializeField] private float noise = 30f;
        [SerializeField] private float noiseEvery = 1.5f;
        [SerializeField] private float doneSeconds = 4f;

        [Tooltip("Что сказать, когда вода ушла")]
        [SerializeField] private string doneKey = "ui.raid.flood_drained";

        [Tooltip("Счётчик сохранения: шлюз открыт (пусто — не считать)")]
        [SerializeField] private string stat = "";

        private HoldSpot spot;
        private float until, nextNoise;

        private void Awake()
        {
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => !water.Open; // город уже сухой: крутить нечего
            spot.Done += OnDone;
        }

        private void OnDestroy() => spot.Done -= OnDone;

        private void OnDone()
        {
            water.Drain(drainSeconds);
            until = Time.time + drainSeconds;
            RaidNotice.Show(Loc.Get("ui.raid.flood_drain"));
            if (stat.Length > 0)
            {
                GameSession.Instance.AddStat(stat);
            }
        }

        private void Update()
        {
            bool flows = until > 0f;
            if (wheel != null && (spot.Running || flows))
            {
                wheel.Rotate(0f, 0f, (spot.Running ? 160f : 40f) * Time.deltaTime, Space.Self);
            }
            if (!flows)
            {
                return;
            }
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + noiseEvery;
                NoiseEvents.Emit(transform.position, noise);
            }
            if (Time.time >= until)
            {
                until = 0f;
                RaidNotice.Show(Loc.Get(doneKey), doneSeconds);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(FloodWater target, Transform turning, string done, string counter)
        {
            stat = counter;
            water = target;
            wheel = turning;
            if (done.Length > 0) // особые слова длиннее: дать время прочитать
            {
                doneKey = done;
                doneSeconds = 8f;
            }
        }
#endif
    }
}
