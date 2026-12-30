using System;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Щиток в зале Седьмого. Перед ним мокрый пол: заманил туда босса, постоял у щитка — ток идёт по воде.
    /// Пока босса в луже нет, щиток не включается: заряд впустую не потратить. Потом заряжается заново.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class ShockBreaker : MonoBehaviour
    {
        private static readonly int LiveId = Shader.PropertyToID("_Live");

        [SerializeField] private Renderer water;
        [SerializeField] private Renderer lamp;
        [SerializeField] private Material lampReady, lampWait;
        [SerializeField] private float radius = 5f;
        [SerializeField] private float recharge = 20f;

        private HoldSpot spot;
        private ArcBolts bolts;
        private MaterialPropertyBlock block;
        private float readyAt, live, liveUntil, nextSpark;
        private bool shownReady = true;

        /// <summary>Ток пошёл: этот щиток и попал ли в лужу босс, решает зал.</summary>
        public event Action<ShockBreaker> Fired;
        /// <summary>Стоит ли босс в этой луже. Ставит зал.</summary>
        public Func<Vector3, float, bool> BossInside { get; set; }

        public Vector3 WaterCenter => water != null ? water.transform.position : transform.position;
        public float Radius => radius;
        public bool Ready => Time.time >= readyAt;
        public ArcBolts Bolts => bolts != null ? bolts : bolts = new GameObject("BreakerBolts").AddComponent<ArcBolts>();

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => Ready && BossInside != null && BossInside(WaterCenter, radius);
            spot.Done += Fire;
        }

        private void Fire()
        {
            readyAt = Time.time + recharge;
            liveUntil = Time.time + 1.4f;
            nextSpark = 0f;
            SoundPlayer.PlayAt("switch_heavy", transform.position);
            SoundPlayer.PlayAt("arc_full", WaterCenter);
            Fired?.Invoke(this);
        }

        private void Update()
        {
            bool shock = Time.time < liveUntil;
            bool lure = Ready && BossInside != null && BossInside(WaterCenter, radius);
            float goal = shock ? 1f : lure ? 0.55f + 0.2f * Mathf.Sin(Time.time * 9f) : Ready ? 0.3f : 0f;
            live = Mathf.MoveTowards(live, goal, Time.deltaTime * (shock ? 9f : 2.5f));
            if (water != null)
            {
                block.SetFloat(LiveId, live);
                water.SetPropertyBlock(block);
            }
            if (Ready != shownReady && lamp != null)
            {
                shownReady = Ready;
                lamp.sharedMaterial = Ready ? lampReady : lampWait;
            }
            if (shock && Time.time >= nextSpark)
            {
                nextSpark = Time.time + 0.05f;
                Vector2 a = UnityEngine.Random.insideUnitCircle * radius, b = a + UnityEngine.Random.insideUnitCircle * 2.4f;
                b = Vector2.ClampMagnitude(b, radius);
                Vector3 c = WaterCenter;
                Bolts.Strike(c + new Vector3(a.x, 0.12f, a.y), c + new Vector3(b.x, 0.3f, b.y), 1f);
            }
            else if (Ready && !shock && Time.time >= nextSpark)
            {
                nextSpark = Time.time + UnityEngine.Random.Range(0.6f, 1.9f); // искрит: видно и в темноте
                Vector3 top = transform.position + Vector3.up * 2.5f;
                Bolts.Strike(top + Vector3.left * 0.3f, top + Vector3.right * UnityEngine.Random.Range(0.1f, 0.4f) + Vector3.up * 0.2f, 0.6f);
                Bolts.Flash(top, 0.7f);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Renderer puddle, float size, Renderer bulb, Material ready, Material wait)
        {
            water = puddle;
            radius = size;
            lamp = bulb;
            lampReady = ready;
            lampWait = wait;
        }
#endif
    }
}
