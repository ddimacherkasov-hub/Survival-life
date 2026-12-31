using System;
using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Круглый зал Сектора 5: колбы R-7, створки, из которых на хор выходят лаборанты, и свет. Потерял Восьмой треть здоровья —
    /// белые лампы гаснут, остаются красные и сами колбы. Повержен — свет возвращается.
    /// </summary>
    public class EightHall : MonoBehaviour
    {
        [Serializable]
        public class Gate
        {
            public Transform panel;
            [Tooltip("Где появляется лаборант: на пороге, лицом в зал")]
            public Vector3 inside;
        }

        private const float SlideSeconds = 0.7f, OpenSeconds = 2.2f, PanelHeight = 2.9f, HuntSeconds = 60f;

        [SerializeField] private BossBase boss;
        [SerializeField] private SerumFlask[] flasks = new SerumFlask[0];
        [SerializeField] private Gate[] gates = new Gate[0];
        [SerializeField] private int whiteGroup = 5, redGroup = 6;
        [SerializeField] private Renderer[] whiteBulbs = new Renderer[0], redBulbs = new Renderer[0];
        [SerializeField] private Material whiteOn, redOn, off;
        [Tooltip("Сколько остаётся от ровного света, когда лампы погасли")]
        [Range(0f, 1f)] [SerializeField] private float gloom = 0.34f;

        private NightLamps night;
        private LowerLevel level;

        public SerumFlask[] Flasks => flasks;
        public Gate[] Gates => gates;
        public bool Dark { get; private set; }

        private void Start()
        {
            night = FindAnyObjectByType<NightLamps>();
            level = FindAnyObjectByType<LowerLevel>();
            Light(true);
            if (boss != null)
            {
                boss.Enraged += OnEnraged;
                boss.Defeated += OnDefeated;
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Enraged -= OnEnraged;
                boss.Defeated -= OnDefeated;
            }
        }

        private void OnEnraged() => StartCoroutine(GoDark());

        private void OnDefeated()
        {
            StopAllCoroutines();
            foreach (Gate gate in gates)
            {
                SetPanel(gate, 0f);
            }
            Dark = false;
            Light(true);
            level.Gloom(1f);
        }

        private IEnumerator GoDark()
        {
            Dark = true;
            SoundPlayer.PlayAt("gate_metal", transform.position, 0.8f, 0.6f);
            foreach (float wait in new[] { 0.12f, 0.3f, 0.08f, 0.22f, 0.1f }) // лампы моргают и сдаются
            {
                bool on = level.GloomNow < 0.9f;
                Light(on);
                level.Gloom(on ? 1f : gloom);
                yield return new WaitForSeconds(wait);
            }
            Light(false);
            level.Gloom(gloom);
            RaidNotice.Show(Loc.Get("ui.raid.eight_dark"), 6f);
        }

        private void Light(bool white)
        {
            if (night != null)
            {
                night.Power(whiteGroup, white);
                night.Power(redGroup, !white);
            }
            foreach (Renderer bulb in whiteBulbs)
            {
                bulb.sharedMaterial = white ? whiteOn : off;
            }
            foreach (Renderer bulb in redBulbs)
            {
                bulb.sharedMaterial = white ? off : redOn;
            }
        }

        // ---------- Хор ----------

        /// <summary>Открыть створки: из каждой выходит по одному и сразу идёт на героя.</summary>
        public void CallChoir(ZombieAI prefab, int count, Action<ZombieAI> came)
        {
            for (int i = 0; i < count && gates.Length > 0; i++)
            {
                StartCoroutine(LetOut(gates[i % gates.Length], prefab, i / gates.Length * 1.2f, came));
            }
        }

        private IEnumerator LetOut(Gate gate, ZombieAI prefab, float delay, Action<ZombieAI> came)
        {
            yield return new WaitForSeconds(delay);
            SoundPlayer.PlayAt("gate_metal", gate.panel.position, 0.7f, 1.2f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / SlideSeconds)
            {
                SetPanel(gate, t);
                yield return null;
            }
            SetPanel(gate, 1f);
            if (NavMesh.SamplePosition(gate.inside, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                Vector3 way = transform.position - gate.inside;
                way.y = 0f;
                ZombieAI one = Instantiate(prefab, hit.position + Vector3.up, Quaternion.LookRotation(way));
                one.name = prefab.name + "_Choir";
                one.gameObject.AddComponent<HuntOnStart>().Seconds = HuntSeconds;
                came?.Invoke(one);
            }
            yield return new WaitForSeconds(OpenSeconds);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / SlideSeconds)
            {
                SetPanel(gate, t);
                yield return null;
            }
            SetPanel(gate, 0f);
        }

        private static void SetPanel(Gate gate, float open)
        {
            Vector3 at = gate.panel.localPosition;
            at.y = -PanelHeight * Mathf.SmoothStep(0f, 1f, open);
            gate.panel.localPosition = at;
        }

#if UNITY_EDITOR
        public void SetupInEditor(SerumFlask[] all, Gate[] doors, Renderer[] white, Renderer[] red, Material lit, Material alarm, Material dead)
        {
            flasks = all;
            gates = doors;
            whiteBulbs = white;
            redBulbs = red;
            whiteOn = lit;
            redOn = alarm;
            off = dead;
        }

        public void SetBossInEditor(BossBase eight) => boss = eight;
#endif
    }
}
