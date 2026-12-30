using System;
using SurvivalLife.Audio;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Вентиль на паромной пристани: постоял рядом — вода у пристани уходит на несколько секунд (<see cref="FerryPier"/>).
    /// Потом набирает давление заново: лампа красная, пока крутить нельзя.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class FerryValve : MonoBehaviour
    {
        [SerializeField] private Transform wheel;
        [SerializeField] private Renderer lamp;
        [SerializeField] private Material lampReady, lampWait;
        [SerializeField] private float recharge = 20f;

        private HoldSpot spot;
        private float readyAt, spinUntil;
        private bool shownReady = true;

        public event Action<FerryValve> Turned;
        /// <summary>Можно ли сейчас крутить. Ставит пристань: пока Паромщик спит, вентили молчат.</summary>
        public Func<bool> Allowed { get; set; }
        public bool Ready => Time.time >= readyAt;

        private void Awake()
        {
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => Ready && (Allowed == null || Allowed());
            spot.Done += OnDone;
        }

        private void OnDestroy() => spot.Done -= OnDone;

        private void OnDone()
        {
            readyAt = Time.time + recharge;
            spinUntil = Time.time + 1.5f;
            SoundPlayer.PlayAt("switch_heavy", transform.position);
            Turned?.Invoke(this);
        }

        private void Update()
        {
            if (wheel != null && (spot.Running || Time.time < spinUntil))
            {
                wheel.Rotate(0f, 0f, (spot.Running ? 220f : 90f) * Time.deltaTime, Space.Self);
            }
            if (Ready != shownReady && lamp != null)
            {
                shownReady = Ready;
                lamp.sharedMaterial = Ready ? lampReady : lampWait;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform turning, Renderer bulb, Material ready, Material wait)
        {
            wheel = turning;
            lamp = bulb;
            lampReady = ready;
            lampWait = wait;
        }
#endif
    }
}
