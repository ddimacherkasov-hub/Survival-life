using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Подземный этаж «Карьера-4»: приехал — название этажа; босс побеждён раньше — его тут нет; выход — та же кабина лифта,
    /// и везёт она только ниже или сразу домой (<see cref="LiftWindow"/>). Свет и тьму ведёт <see cref="LowerLevel"/>.
    /// </summary>
    [DefaultExecutionOrder(-190)] // после SessionBootstrap, раньше босса и подсказок о нём
    public class LabFloor : MonoBehaviour
    {
        private const float DarkSeconds = 0.35f, LightSeconds = 0.7f, ClearNoticeDelay = 4f;

        [Tooltip("Какой этаж: 1 — это −1")]
        [SerializeField] private int number = 1;
        [SerializeField] private BossBase boss;
        [SerializeField] private ExtractionZone lift;

        private LiftWindow window;

        public int Number => number;
        public BossBase Boss => boss;
        public LiftWindow Window => window;

        private void Awake()
        {
            if (boss != null && LabFloors.BossGone(number))
            {
                boss.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            window = gameObject.AddComponent<LiftWindow>();
            lift.Stay(); // герой только что приехал: окно откроется, когда он выйдет из кабины и вернётся
            if (boss != null)
            {
                boss.Defeated += OnDefeated;
            }
            StartCoroutine(Arrive());
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Defeated -= OnDefeated;
            }
        }

        private IEnumerator Arrive()
        {
            ScreenFade fade = ScreenFade.Create();
            StartCoroutine(fade.To(1f, 0f));
            yield return new WaitForSeconds(DarkSeconds);
            yield return fade.To(0f, LightSeconds);
            Destroy(fade.gameObject);
            string text = Loc.Get(LabFloors.NameKey(number)) + (RaidDanger.Level > 1 ? " · " + RaidDangerText.Number(RaidDanger.Level) : string.Empty);
            bool quiet = boss == null || !boss.gameObject.activeSelf;
            RaidNotice.Show(text + "\n<size=28>" + Loc.Get(quiet ? "ui.raid.lab_floor_quiet" : number == LabFloors.Count ? "ui.raid.lab_floor_5_hint" :
                LabFloors.Beaten(number) ? "ui.raid.lab_floor_back" : "ui.raid.lab_floor_hint") + "</size>", 7f);
        }

        private void OnDefeated() => StartCoroutine(TellClear());

        private IEnumerator TellClear()
        {
            yield return new WaitForSeconds(ClearNoticeDelay);
            RaidNotice.Show(Loc.Get(LabFloors.Built(number + 1) ? "ui.raid.lab_floor_clear" : "ui.raid.lab_floor_clear_home"), 7f);
        }

        /// <summary>Герой постоял в кабине.</summary>
        public void AskLift(ExtractionZone zone) =>
            window.Open(number, zone.GoHome, floor => StartCoroutine(LabFloors.Ride(floor)), zone.Stay);

#if UNITY_EDITOR
        public void SetupInEditor(int floor, BossBase guard, ExtractionZone cabin)
        {
            number = floor;
            boss = guard;
            lift = cabin;
        }
#endif
    }
}
