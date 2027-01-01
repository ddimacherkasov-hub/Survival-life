using System;
using System.Collections;
using System.Collections.Generic;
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
    /// белые лампы гаснут, остаются красные и сами колбы. В третьей части зал бьётся как сердце: красный свет пульсирует, и всё чаще,
    /// чем меньше у Восьмого осталось; в створки колотят изнутри. Повержен — свет возвращается.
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

        [Header("Третья часть: зал бьётся")]
        [Tooltip("Секунд между ударами: в начале и под конец")]
        [SerializeField] private Vector2 beatSeconds = new Vector2(1.25f, 0.62f);
        [Tooltip("Красный свет между ударами и на самом ударе")]
        [SerializeField] private Vector2 beatLight = new Vector2(0.6f, 1.7f);
        [SerializeField] private float knockEvery = 5f;

        private readonly List<(int index, NightLamps.Lamp lamp)> redLamps = new List<(int, NightLamps.Lamp)>();
        private int heart = -1;    // лампа, которая ходит вместе с тушей
        private float beat;        // 0–1: от удара до удара
        private float nextKnock;
        private bool[] sliding = new bool[0];

        private NightLamps night;
        private LowerLevel level;

        public SerumFlask[] Flasks => flasks;
        public Gate[] Gates => gates;
        public bool Dark { get; private set; }

        private void Start()
        {
            night = FindAnyObjectByType<NightLamps>();
            level = FindAnyObjectByType<LowerLevel>();
            sliding = new bool[gates.Length];
            Light(true);
            if (boss != null)
            {
                boss.Enraged += OnEnraged;
                boss.Frenzied += OnFrenzied;
                boss.Defeated += OnDefeated;
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Enraged -= OnEnraged;
                boss.Frenzied -= OnFrenzied;
                boss.Defeated -= OnDefeated;
            }
        }

        private void OnEnraged() => StartCoroutine(GoDark());

        /// <summary>Зал бьётся как сердце. Для проверок.</summary>
        public bool Beating { get; private set; }

        private void OnFrenzied()
        {
            if (night == null)
            {
                return;
            }
            Beating = true;
            nextKnock = Time.time + 2.5f;
            redLamps.Clear();
            for (int i = 0; i < night.All.Count; i++)
            {
                if (night.All[i].group == redGroup)
                {
                    redLamps.Add((i, night.All[i]));
                }
            }
            heart = night.Add(Heart(1f));
        }

        private NightLamps.Lamp Heart(float light) => new NightLamps.Lamp
        {
            group = redGroup, range = 7f, color = new Color(1f, 0.10f, 0.06f) * light, plain = true,
            at = boss.transform.position + Vector3.up * 1.2f, bounds = new Vector4(-1000f, -1000f, 1000f, 1000f),
        };

        private void Update()
        {
            if (!Beating || boss == null)
            {
                return;
            }
            float left = Mathf.Clamp01(boss.Health.Current / Mathf.Max(1f, boss.Health.Max * (boss is BossEight eight ? eight.ThirdPartAt : 0.35f)));
            float before = beat;
            beat += Time.deltaTime / Mathf.Lerp(beatSeconds.y, beatSeconds.x, left);
            if (beat >= 1f)
            {
                beat %= 1f;
                SoundPlayer.PlayAt("stomp", boss.transform.position, 0.3f, 0.5f);
            }
            else if (before < SecondBeat && beat >= SecondBeat)
            {
                SoundPlayer.PlayAt("stomp", boss.transform.position, 0.18f, 0.6f);
            }
            float pulse = Mathf.Max(Mathf.Exp(-beat * 7f), beat >= SecondBeat ? 0.6f * Mathf.Exp(-(beat - SecondBeat) * 7f) : 0f); // «тук-тук»
            float light = Mathf.Lerp(beatLight.x, beatLight.y, pulse);
            foreach (var (index, lamp) in redLamps)
            {
                NightLamps.Lamp lit = lamp;
                lit.color = lamp.color * light;
                night.Set(index, lit);
            }
            night.Set(heart, Heart(light));
            Knock();
        }

        private const float SecondBeat = 0.24f, KnockSeconds = 0.9f;

        /// <summary>В закрытые створки колотят изнутри: дрожат все, что сейчас не открываются.</summary>
        private void Knock()
        {
            if (Time.time >= nextKnock + KnockSeconds)
            {
                nextKnock = Time.time + knockEvery;
            }
            float since = Time.time - nextKnock;
            for (int i = 0; i < gates.Length; i++)
            {
                if (!sliding[i])
                {
                    SetPanel(gates[i], since > 0f ? 0.09f * Mathf.Abs(Mathf.Sin(since * 22f + i)) * (1f - since / KnockSeconds) : 0f);
                }
            }
            if (since > 0f && since <= Time.deltaTime && gates.Length > 0)
            {
                SoundPlayer.PlayAt("gate_metal", gates[UnityEngine.Random.Range(0, gates.Length)].panel.position, 0.5f, 0.75f);
            }
        }

        private void Calm()
        {
            if (!Beating)
            {
                return;
            }
            Beating = false;
            foreach (var (index, lamp) in redLamps)
            {
                night.Set(index, lamp);
            }
            night.Remove(heart);
            heart = -1;
        }

        private void OnDefeated()
        {
            StopAllCoroutines();
            Calm();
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
                StartCoroutine(LetOut(i % gates.Length, prefab, i / gates.Length * 1.2f, came));
            }
        }

        private IEnumerator LetOut(int number, ZombieAI prefab, float delay, Action<ZombieAI> came)
        {
            yield return new WaitForSeconds(delay);
            Gate gate = gates[number];
            sliding[number] = true;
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
            sliding[number] = false;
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
