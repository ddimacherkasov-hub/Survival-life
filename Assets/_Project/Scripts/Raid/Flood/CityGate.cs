using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Главный затвор на пароме. Паромщик и Капитан побеждены — над штурвалом загорается знак, герой держит штурвал, и окно
    /// (<see cref="CityWaterWindow"/>) спрашивает, что будет с водой. Решают один раз (<see cref="CityStory.StatWater"/>), отложить можно
    /// сколько угодно. Без разговора с Адой не решить: это её вода.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class CityGate : MonoBehaviour
    {
        private const float AfterBoss = 9f;       // надписи о победе и выходах успеют прочитаться
        private const float DrainSeconds = 24f;
        private const float DrainNoise = 45f;

        [SerializeField] private FloodCity city;
        [SerializeField] private Transform wheel;
        [Tooltip("Знак «!» над штурвалом")]
        [SerializeField] private Transform sign;

        private HoldSpot spot;
        private BossBase boss;
        private RaidMap map;
        private CityWaterWindow window;
        private float signBase, spinUntil;
        private bool marked;

        public HoldSpot Spot => spot;
        public CityWaterWindow Window => window;

        /// <summary>Можно подойти и решать.</summary>
        public bool IsReady => CityStory.Water == 0 && CityStory.MetAda && BossGone;

        private bool BossGone => boss == null || boss.FightOver || !boss.IsAwake && GameSession.Instance.IsBossDefeated(CityStory.LocationId);

        private void Awake()
        {
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => IsReady && (window == null || !window.IsOpen);
            spot.Done += Ask;
            signBase = sign.localPosition.y;
            sign.gameObject.SetActive(false);
        }

        private void Start()
        {
            boss = FindAnyObjectByType<BossFerryman>();
            if (boss != null)
            {
                boss.Defeated += OnBossDefeated;
            }
        }

        private void OnDestroy()
        {
            spot.Done -= Ask;
            if (boss != null)
            {
                boss.Defeated -= OnBossDefeated;
            }
        }

        private void OnBossDefeated()
        {
            if (CityStory.Water == 0 && boss.FightOver)
            {
                StartCoroutine(Tell());
            }
        }

        private IEnumerator Tell()
        {
            yield return new WaitForSeconds(AfterBoss);
            RaidNotice.Show(Loc.Get(CityStory.MetAda ? "ui.raid.gate_ready" : "ui.raid.gate_ada"), 9f);
        }

        private void Update()
        {
            bool ready = IsReady;
            if (sign.gameObject.activeSelf != ready)
            {
                sign.gameObject.SetActive(ready);
            }
            if (ready != marked)
            {
                Mark(ready);
            }
            if (ready)
            {
                Vector3 p = sign.localPosition;
                p.y = signBase + Mathf.Sin(Time.time * 3f) * 0.18f;
                sign.localPosition = p;
                sign.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            }
            if (spot.Running || Time.time < spinUntil)
            {
                wheel.Rotate(0f, 0f, (spot.Running ? 160f : 50f) * Time.deltaTime, Space.Self);
            }
        }

        private void Mark(bool on)
        {
            map = map != null ? map : FindAnyObjectByType<RaidMap>();
            if (map == null || !map.IsReady)
            {
                return;
            }
            marked = on;
            if (on)
            {
                map.AddMark(transform, "lever", "ui.map.legend.city_gate");
            }
            else
            {
                map.RemoveMark(transform);
            }
        }

        private void Ask()
        {
            if (window == null)
            {
                window = gameObject.AddComponent<CityWaterWindow>();
            }
            window.Open(Decide);
        }

        /// <summary>Решил: <see cref="CityStory.Drained"/> или <see cref="CityStory.Kept"/>.</summary>
        public void Decide(int choice)
        {
            if (CityStory.Water != 0)
            {
                return;
            }
            SoundPlayer.PlayAt("switch_heavy", transform.position);
            GameSession.Instance.AddStat(CityStory.StatWater, choice);
            if (choice == CityStory.Drained)
            {
                city.DrainAll(DrainSeconds);
                spinUntil = Time.time + DrainSeconds;
                NoiseEvents.Emit(transform.position, DrainNoise);
                RaidNotice.Show(Loc.Get("ui.raid.gate_drained"), 9f);
            }
            else
            {
                RaidNotice.Show(Loc.Get("ui.raid.gate_kept"), 9f);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(FloodCity owner, Transform turning, Transform mark)
        {
            city = owner;
            wheel = turning;
            sign = mark;
        }
#endif
    }
}
