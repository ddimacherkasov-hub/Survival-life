using System;
using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Щиток в постройке «Карьера-4». Из семи щитков живые только три, и каждый раз другие: над дверью такой постройки мигает
    /// жёлтая лампа. Постоял рядом — рубильник опущен, на гермодвери снят один замок. Кто живой, решает <see cref="LabSite"/>.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class LabSwitch : MonoBehaviour
    {
        private const float HintReach = 2.6f, HintPause = 14f, BlinkTime = 0.9f;

        [Tooltip("Лампа над дверью постройки")]
        [SerializeField] private Renderer doorLamp;
        [Tooltip("Лампочка на самом щитке")]
        [SerializeField] private Renderer boardLamp;
        [SerializeField] private Material off, yellow, green;
        [Tooltip("Группа ночных ламп: пятно света от лампы над дверью")]
        [SerializeField] private int group = 10;

        private HoldSpot spot;
        private NightLamps night;
        private Transform hero;
        private float hintAt;
        private bool lit;

        /// <summary>Рубильник опущен.</summary>
        public event Action<LabSwitch> Thrown;

        public bool Live { get; private set; }
        public bool IsThrown { get; private set; }
        /// <summary>Есть ли на площадке ток.</summary>
        public bool Powered { get; set; }
        public Vector3 Place => spot.Place;

        private void Awake()
        {
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => Live && !IsThrown;
            spot.Done += Throw;
            Paint(doorLamp, off);
            Paint(boardLamp, off);
        }

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            night = FindAnyObjectByType<NightLamps>();
        }

        /// <summary>Этот щиток нужен гермодвери: лампа над дверью начинает мигать.</summary>
        public void Wake()
        {
            Live = true;
            Paint(boardLamp, yellow);
        }

        /// <summary>Дверь открыли в прошлом рейде: щиток больше не нужен и молчит.</summary>
        public void Rest()
        {
            IsThrown = true;
            Paint(boardLamp, green);
        }

        private void Throw()
        {
            IsThrown = true;
            Blink(false);
            Paint(doorLamp, green);
            Paint(boardLamp, green);
            SoundPlayer.PlayAt("switch_heavy", transform.position);
            Thrown?.Invoke(this);
        }

        private void Update()
        {
            if (Live && !IsThrown)
            {
                Blink(Mathf.Repeat(Time.time, BlinkTime) < BlinkTime * 0.55f);
            }
            if (hero == null || Live || IsThrown || Time.time < hintAt)
            {
                return;
            }
            Vector3 away = hero.position - spot.Place;
            away.y = 0f;
            if (away.sqrMagnitude < HintReach * HintReach)
            {
                hintAt = Time.time + HintPause;
                RaidNotice.Show(Loc.Get(Powered ? "ui.raid.lab_switch_dead" : "ui.raid.lab_switch_dark"), 4.5f);
            }
        }

        private void Blink(bool on)
        {
            if (on == lit)
            {
                return;
            }
            lit = on;
            Paint(doorLamp, on ? yellow : off);
            if (night != null)
            {
                night.Power(group, on);
            }
        }

        private static void Paint(Renderer lamp, Material material)
        {
            if (lamp != null)
            {
                lamp.sharedMaterial = material;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Renderer overDoor, Renderer onBoard, int lampGroup, Material dark, Material warn, Material done)
        {
            doorLamp = overDoor;
            boardLamp = onBoard;
            group = lampGroup;
            off = dark;
            yellow = warn;
            green = done;
        }
#endif
    }
}
