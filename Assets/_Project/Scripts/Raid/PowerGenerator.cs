using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Генератор в котельной Больницы: открывает электрозамок аптеки-тайника (<see cref="StashGate"/>).
    /// Подошёл вплотную — заводится (<see cref="spinUpTime"/> с, полоска над ним). Пока раскручивается — грохочет:
    /// шум каждые <see cref="noiseInterval"/> с зовёт зомби из ближних зон, надо держаться рядом и отбиваться.
    /// Отошёл дальше <see cref="stallDistance"/> — глохнет, заводить заново. Завёлся — свет в корпусе, замок открыт.
    /// </summary>
    public class PowerGenerator : MonoBehaviour
    {
        [SerializeField] private StashGate gate;
        [Tooltip("Лампы, которые загораются (меняют материал)")]
        [SerializeField] private Renderer[] lamps = new Renderer[0];
        [SerializeField] private Material lampOnMaterial;
        [Tooltip("Корпус — трясётся, пока работает")]
        [SerializeField] private Transform body;
        [Tooltip("Полоска над генератором: корень и заливка (масштаб по X)")]
        [SerializeField] private GameObject progressRoot;
        [SerializeField] private Transform progressFill;
        [SerializeField] private float spinUpTime = 8f;
        [SerializeField] private float startDistance = 3f;
        [SerializeField] private float stallDistance = 14f;
        [SerializeField] private float noiseRadius = 24f;
        [SerializeField] private float noiseInterval = 1.5f;

        private enum State { Off, Starting, On }

        private State state;
        private float progress;
        private float nextNoise;
        private Transform player;
        private Vector3 bodyHome;
        private float fillWidth = 1f;

        public bool IsOn => state == State.On;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            if (body != null)
            {
                bodyHome = body.localPosition;
            }
            if (progressFill != null)
            {
                fillWidth = progressFill.localScale.x;
            }
            ShowProgress(false);
        }

        private void Update()
        {
            if (state == State.On || player == null)
            {
                Shake(state == State.On ? 0.015f : 0f);
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            float distance = d.magnitude;

            if (state == State.Off)
            {
                if (distance <= startDistance)
                {
                    state = State.Starting;
                    progress = 0f;
                    nextNoise = 0f;
                    ShowProgress(true);
                    RaidNotice.Show(Loc.Get("ui.raid.generator_starting"));
                }
                return;
            }

            // Раскручивается
            if (distance > stallDistance)
            {
                state = State.Off;
                ShowProgress(false);
                Shake(0f);
                RaidNotice.Show(Loc.Get("ui.raid.generator_stalled"));
                return;
            }
            progress += Time.deltaTime / Mathf.Max(0.1f, spinUpTime);
            if (Time.time >= nextNoise)
            {
                NoiseEvents.Emit(transform.position, noiseRadius);
                nextNoise = Time.time + noiseInterval;
            }
            Shake(0.05f);
            if (progressFill != null)
            {
                Vector3 s = progressFill.localScale;
                s.x = fillWidth * Mathf.Clamp01(progress);
                progressFill.localScale = s;
                // Заливка растёт слева направо
                Vector3 p = progressFill.localPosition;
                p.x = -fillWidth * 0.5f + s.x * 0.5f;
                progressFill.localPosition = p;
            }
            if (progress >= 1f)
            {
                TurnOn();
            }
        }

        private void TurnOn()
        {
            state = State.On;
            ShowProgress(false);
            if (lampOnMaterial != null)
            {
                foreach (Renderer lamp in lamps)
                {
                    if (lamp != null)
                    {
                        lamp.sharedMaterial = lampOnMaterial;
                    }
                }
            }
            if (gate != null)
            {
                gate.PowerOpen();
            }
            RaidNotice.Show(Loc.Get("ui.raid.generator_on"));
        }

        private void ShowProgress(bool show)
        {
            if (progressRoot != null)
            {
                progressRoot.SetActive(show);
            }
        }

        private void Shake(float amount)
        {
            if (body == null)
            {
                return;
            }
            body.localPosition = amount > 0f
                ? bodyHome + new Vector3(Random.Range(-amount, amount), 0f, Random.Range(-amount, amount))
                : bodyHome;
        }

#if UNITY_EDITOR
        public void SetupInEditor(StashGate stashGate, Renderer[] lampList, Material onMaterial, Transform bodyTransform,
            GameObject barRoot, Transform barFill)
        {
            gate = stashGate;
            lamps = lampList;
            lampOnMaterial = onMaterial;
            body = bodyTransform;
            progressRoot = barRoot;
            progressFill = barFill;
        }
#endif
    }
}
