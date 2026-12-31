using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Генератор отсека на нижнем ярусе. Постоял рядом — завёлся, в отсеке загорелся свет. Пока крутится и ещё
    /// <see cref="roarSeconds"/> после — ревёт на весь отсек, и зомби идут на звук: готовься встречать.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class LowerPower : MonoBehaviour
    {
        [SerializeField] private int group = 1;
        [Tooltip("Отсек (x, z): в нём после запуска светлее")]
        [SerializeField] private Rect area;
        [SerializeField] private Transform body;
        [SerializeField] private Renderer[] lamps = new Renderer[0];
        [SerializeField] private Material lampOn;
        [SerializeField] private float roarSeconds = 14f, roarNoise = 34f;
        [SerializeField] private string doneKey = "ui.raid.lower_power";

        private HoldSpot spot;
        private Vector3 home;
        private float roarUntil, nextRoar;

        public bool IsOn { get; private set; }
        public bool IsLoud => IsOn || spot != null && spot.Running;
        public Rect Area => area;
        public int Group => group;
        /// <summary>Герой завёл генератор.</summary>
        public event System.Action Started;

        private void Awake()
        {
            spot = GetComponent<HoldSpot>();
            spot.Done += TurnOn;
            if (body != null)
            {
                home = body.localPosition;
            }
        }

        private void TurnOn()
        {
            roarUntil = Time.time + roarSeconds;
            Light();
            SoundPlayer.PlayAt("switch_heavy", transform.position);
            RaidNotice.Show(Loc.Get(doneKey), 5f);
            Started?.Invoke();
        }

        /// <summary>Уже заведён раньше: ток есть, на шум никто не идёт.</summary>
        public void Restore()
        {
            GetComponent<HoldSpot>().Allowed = () => false;
            Light();
        }

        private void Light()
        {
            IsOn = true;
            foreach (Renderer lamp in lamps)
            {
                if (lamp != null)
                {
                    lamp.sharedMaterial = lampOn;
                }
            }
            var night = FindAnyObjectByType<NightLamps>();
            if (night != null)
            {
                night.Power(group, true);
            }
        }

        private void Update()
        {
            if (!IsLoud)
            {
                return;
            }
            if (body != null)
            {
                float shake = IsOn ? 0.012f : 0.045f;
                body.localPosition = home + new Vector3(Random.Range(-shake, shake), 0f, Random.Range(-shake, shake));
            }
            if (IsOn && Time.time < roarUntil && Time.time >= nextRoar)
            {
                nextRoar = Time.time + 3f;
                NoiseEvents.Emit(transform.position, roarNoise);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(int lampGroup, Rect room, Transform shaking, Renderer[] roomLamps, Material on, string started = "")
        {
            group = lampGroup;
            area = room;
            body = shaking;
            lamps = roomLamps;
            lampOn = on;
            if (started.Length > 0)
            {
                doneKey = started;
            }
        }
#endif
    }
}
