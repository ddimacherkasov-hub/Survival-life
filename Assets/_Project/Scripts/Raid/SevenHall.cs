using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Круглый зал изолятора: заваренная дверь, свет, щитки. Дверь уходит в пол, когда крутятся все три генератора:
    /// подошёл и подержал рычаг. В ярости Седьмой гасит свет, а каждый удар током зажигает его на пару секунд.
    /// </summary>
    public class SevenHall : MonoBehaviour
    {
        [SerializeField] private Transform seal;
        [SerializeField] private HoldSpot sealLever;
        [SerializeField] private NoticeSpot sealSign;
        [SerializeField] private ShockBreaker[] breakers = new ShockBreaker[0];
        [SerializeField] private int lampGroup = 4;
        [SerializeField] private Renderer[] lamps = new Renderer[0];
        [SerializeField] private Material lampOn, lampOff;
        [SerializeField] private float flashSeconds = 3.4f;

        private LowerPower[] generators;
        private NightLamps night;
        private BossSeven boss;
        private bool sealOpen, toldPower, lit;
        private float flashUntil;

        public bool IsSealOpen => sealOpen;
        public bool AllPower
        {
            get
            {
                foreach (LowerPower g in generators)
                {
                    if (!g.IsOn)
                    {
                        return false;
                    }
                }
                return generators.Length > 0;
            }
        }
        public bool Dark { get; private set; }

        private void Start()
        {
            generators = FindObjectsByType<LowerPower>();
            night = FindAnyObjectByType<NightLamps>();
            boss = FindAnyObjectByType<BossSeven>();
            sealLever.Allowed = () => AllPower && !sealOpen;
            sealLever.Done += OpenSeal;
            foreach (ShockBreaker b in breakers)
            {
                b.BossInside = (at, radius) => boss != null && boss.IsAwake && !boss.IsDead && !boss.IsStunned && Near(boss.transform.position, at) <= radius + 0.4f;
                b.Fired += OnFired;
            }
            if (boss != null)
            {
                boss.Enraged += () => { Dark = true; RaidNotice.Show(Loc.Get("ui.raid.seven_dark"), 6f); };
                boss.Defeated += () => Dark = false;
            }
        }

        private static float Near(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private void OnFired(ShockBreaker b)
        {
            flashUntil = Time.time + flashSeconds;
            if (boss != null && Near(boss.transform.position, b.WaterCenter) <= b.Radius + 0.8f)
            {
                boss.Shock(b.Bolts, b.WaterCenter);
            }
        }

        private void OpenSeal()
        {
            sealOpen = true;
            RaidNotice.Show(Loc.Get("ui.raid.seal_open"), 6f);
            NoiseEvents.Emit(seal.position, 22f);
            StartCoroutine(Lift());
        }

        private IEnumerator Lift()
        {
            SoundPlayer.PlayAt("gate_metal", seal.position, 1f, 0.7f);
            Vector3 from = seal.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 2.6f)
            {
                seal.position = from + Vector3.down * (3.9f * t) + (Vector3)Random.insideUnitCircle * 0.03f;
                yield return null;
            }
            seal.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!toldPower && AllPower && !sealOpen)
            {
                toldPower = true;
                if (sealSign != null)
                {
                    sealSign.enabled = false; // ток есть: «заведи генераторы» уже не нужно
                }
                RaidNotice.Show(Loc.Get("ui.raid.seal_power"), 7f);
            }
            bool on = AllPower && (!Dark || Time.time < flashUntil && Mathf.PerlinNoise(Time.time * 14f, 0.3f) > 0.28f);
            if (on == lit)
            {
                return;
            }
            lit = on;
            if (night != null)
            {
                night.Power(lampGroup, on);
            }
            foreach (Renderer lamp in lamps)
            {
                lamp.sharedMaterial = on ? lampOn : lampOff;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform door, HoldSpot lever, NoticeSpot sign, ShockBreaker[] all, int group, Renderer[] bulbs, Material on, Material off)
        {
            seal = door;
            sealLever = lever;
            sealSign = sign;
            breakers = all;
            lampGroup = group;
            lamps = bulbs;
            lampOn = on;
            lampOff = off;
        }
#endif
    }
}
