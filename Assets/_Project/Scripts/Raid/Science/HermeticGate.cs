using System;
using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Гермодверь «Карьера-4». Три замка снимают рубильники (<see cref="LabSite"/>), потом герой подходит — и дверь открывается у него
    /// на глазах: сирена и маяки, три засова по очереди, пар и дрожь, створки уходят в стены, внутри по одной загораются лампы.
    /// Камера всё это время смотрит на дверь, герой стоит, и его никто не ранит.
    /// </summary>
    public class HermeticGate : MonoBehaviour
    {
        private const float HintPause = 18f;
        private const float AlarmAt = 0f, BoltsAt = 1.5f, BoltEvery = 1.05f, SteamAt = 4.7f, SlideAt = 5.3f, SlideTime = 3.6f, InsideAt = 6.6f, InsideEvery = 0.8f, RevealAt = 4.4f, LookIn = 5.5f, EndAt = 9.9f;

        [SerializeField] private Transform leftLeaf, rightLeaf;
        [Tooltip("На сколько метров расходится каждая створка")]
        [SerializeField] private float slide = 4.7f;
        [SerializeField] private Transform[] bolts = new Transform[0];
        [SerializeField] private float boltSlide = 2.2f;
        [Tooltip("Три лампы над створками")]
        [SerializeField] private Renderer[] lamps = new Renderer[0];
        [SerializeField] private Renderer[] beacons = new Renderer[0];
        [SerializeField] private Renderer[] inside = new Renderer[0];
        [SerializeField] private Material off, red, green, white;
        [Tooltip("Крыша шлюза: растворяется, когда дверь открывается")]
        [SerializeField] private Renderer roof;
        [SerializeField] private GameObject steam;
        [SerializeField] private NavMeshObstacle block;
        [Tooltip("Куда смотрит камера")]
        [SerializeField] private Transform look;
        [SerializeField] private float startReach = 11f;
        [Tooltip("Группы ночных ламп: тревога и свет внутри")]
        [SerializeField] private int alarmGroup = 2, insideGroup = 3;

        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

        private Transform hero;
        private NightLamps night;
        private MaterialPropertyBlock paint;
        private Vector3 leftHome, rightHome;
        private Vector3[] boltHome;
        private bool powered, unlocked, alarm;
        private int released;
        private float hintAt;
        // Пока идёт показ: что вернуть герою
        private PlayerMovement heldMovement;
        private PlayerShooter heldShooter;
        private Health heldHealth;
        private IsometricCameraFollow view;

        /// <summary>Створки вот-вот пойдут, крыша шлюза ещё цела: пора ставить того, кто внутри.</summary>
        public event Action Revealing;
        /// <summary>Внутри зажглась последняя лампа.</summary>
        public event Action Lit;
        /// <summary>Дверь открылась (показ закончился).</summary>
        public event Action Opened;
        public bool IsOpening { get; private set; }
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            paint = new MaterialPropertyBlock();
            leftHome = leftLeaf.localPosition;
            rightHome = rightLeaf.localPosition;
            boltHome = new Vector3[bolts.Length];
            for (int i = 0; i < bolts.Length; i++)
            {
                boltHome[i] = bolts[i].localPosition;
            }
            steam.SetActive(false);
        }

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
        }

        private NightLamps Night => night != null ? night : night = FindAnyObjectByType<NightLamps>();

        public void SetPower(bool on)
        {
            powered = on;
            for (int i = 0; i < lamps.Length; i++)
            {
                lamps[i].sharedMaterial = !on ? off : i < released ? green : red;
            }
        }

        /// <summary>Замок снят: лампа над дверью зелёная.</summary>
        public void Release(int index)
        {
            released = Mathf.Max(released, index + 1);
            SetPower(powered);
        }

        /// <summary>Все замки сняты: дверь ждёт героя.</summary>
        public void Unlock() => unlocked = true;

        /// <summary>Открыта с прошлого рейда.</summary>
        public void StandOpen()
        {
            released = lamps.Length;
            SetPower(true);
            unlocked = true;
            for (int i = 0; i < bolts.Length; i++)
            {
                bolts[i].localPosition = boltHome[i] + Vector3.left * boltSlide;
            }
            Slide(1f);
            Dissolve(1f);
            for (int i = 0; i < inside.Length; i++)
            {
                LightInside(i);
            }
            block.enabled = false;
            IsOpen = true;
        }

        private void Update()
        {
            if (IsOpen || IsOpening || hero == null)
            {
                return;
            }
            Vector3 away = hero.position - look.position;
            away.y = 0f;
            if (away.sqrMagnitude > startReach * startReach)
            {
                return;
            }
            if (unlocked)
            {
                StartCoroutine(Open());
            }
            else if (Time.time >= hintAt)
            {
                hintAt = Time.time + HintPause;
                RaidNotice.Show(powered ? Loc.Format("ui.raid.lab_gate_locked", released, lamps.Length) : Loc.Get("ui.raid.lab_gate_dark"), 6f);
            }
        }

        private IEnumerator Open()
        {
            IsOpening = true;
            HoldHero(true);
            float start = Time.time;
            float At() => Time.time - start;
            alarm = true;
            SoundPlayer.PlayAt("siren", look.position);
            int bolt = 0, lit = 0;
            Vector3 lookHome = look.position;
            bool revealed = false, steaming = false, moving = false, stopped = false;
            while (At() < EndAt)
            {
                float t = At();
                Beacons(Mathf.Repeat(t - AlarmAt, 0.7f) < 0.35f);
                while (bolt < bolts.Length && t >= BoltsAt + bolt * BoltEvery)
                {
                    StartCoroutine(PullBolt(bolt));
                    bolt++;
                }
                if (!revealed && t >= RevealAt)
                {
                    revealed = true;
                    Revealing?.Invoke();
                }
                if (!steaming && t >= SteamAt)
                {
                    steaming = true;
                    steam.SetActive(true);
                    SoundPlayer.PlayAt("steam", look.position, 1f, 0.75f);
                    IsometricCameraFollow.ShakeMain(0.16f, SlideAt + SlideTime - SteamAt);
                }
                if (t >= SlideAt)
                {
                    if (!moving)
                    {
                        moving = true;
                        SoundPlayer.PlayAt("valve", look.position, 1f, 0.6f);
                        SoundPlayer.PlayAt("stomp", look.position, 1f, 0.7f);
                    }
                    float share = Mathf.Clamp01((t - SlideAt) / SlideTime);
                    Slide(Creep(share));
                    Dissolve(Mathf.Clamp01((t - SlideAt) / 1.9f));
                    if (share >= 1f && !stopped)
                    {
                        stopped = true;
                        SoundPlayer.PlayAt("gate_metal", look.position, 1f, 0.7f);
                        IsometricCameraFollow.ShakeMain(0.35f, 0.5f);
                    }
                }
                look.position = lookHome + Vector3.forward * (LookIn * Mathf.SmoothStep(0f, 1f, (t - InsideAt) / 1.8f)); // камера заглядывает в шлюз
                while (lit < inside.Length && t >= InsideAt + lit * InsideEvery)
                {
                    LightInside(lit);
                    SoundPlayer.PlayAt("switch_heavy", inside[lit].transform.position, 0.8f);
                    lit++;
                    if (lit == inside.Length)
                    {
                        Lit?.Invoke();
                    }
                }
                yield return null;
            }
            look.position = lookHome;
            Slide(1f);
            Dissolve(1f);
            block.enabled = false;
            alarm = false;
            Beacons(false);
            IsOpening = false;
            IsOpen = true;
            HoldHero(false);
            RaidNotice.Show(Loc.Get("ui.raid.lab_gate_open"), 6f);
            Opened?.Invoke();
        }

        /// <summary>Створка трогается с усилием: дёрнулась, замерла и пошла.</summary>
        private static float Creep(float share)
        {
            const float jerk = 0.16f;
            if (share < jerk)
            {
                return 0.05f * Mathf.SmoothStep(0f, 1f, share / jerk * 2f);
            }
            float rest = (share - jerk) / (1f - jerk);
            return 0.05f + 0.95f * rest * rest * (3f - 2f * rest);
        }

        private IEnumerator PullBolt(int index)
        {
            SoundPlayer.PlayAt("gate_metal", bolts[index].position, 0.9f, 1.05f - index * 0.08f);
            IsometricCameraFollow.ShakeMain(0.14f, 0.35f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                bolts[index].localPosition = boltHome[index] + Vector3.left * (boltSlide * t * t);
                yield return null;
            }
            bolts[index].localPosition = boltHome[index] + Vector3.left * boltSlide;
        }

        private void Slide(float share)
        {
            leftLeaf.localPosition = leftHome + Vector3.left * (slide * share);
            rightLeaf.localPosition = rightHome + Vector3.right * (slide * share);
        }

        private void Dissolve(float share)
        {
            if (roof == null)
            {
                return;
            }
            roof.enabled = share < 1f;
            paint.SetFloat(CutoffId, Mathf.Lerp(0.02f, 1f, share));
            roof.SetPropertyBlock(paint);
        }

        private void LightInside(int index)
        {
            inside[index].sharedMaterial = white;
            Night?.Power(insideGroup + index, true);
        }

        private void Beacons(bool on)
        {
            on &= alarm;
            foreach (Renderer beacon in beacons)
            {
                beacon.sharedMaterial = on ? red : off;
            }
            Night?.Power(alarmGroup, on);
        }

        private void HoldHero(bool hold)
        {
            if (hold)
            {
                hero.TryGetComponent(out heldMovement);
                hero.TryGetComponent(out heldShooter);
                hero.TryGetComponent(out heldHealth);
                Camera main = Camera.main;
                view = main != null ? main.GetComponent<IsometricCameraFollow>() : null;
            }
            if (heldMovement != null)
            {
                if (hold)
                {
                    heldMovement.Hold(hero.position, EndAt + 1f);
                }
                else
                {
                    heldMovement.Release();
                }
            }
            if (heldShooter != null)
            {
                heldShooter.enabled = !hold;
            }
            if (heldHealth != null)
            {
                heldHealth.Untouchable = hold;
            }
            if (view != null)
            {
                view.Target = hold ? look : hero;
                view.Zoom = hold ? 1.1f : GameSettings.CameraHeight;
            }
        }

        private void OnDisable()
        {
            if (IsOpening && hero != null)
            {
                HoldHero(false);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform left, Transform right, float way, Transform[] bars, Renderer[] three, Renderer[] flashing, Renderer[] rooms,
            Material dark, Material alarmed, Material free, Material lit, Renderer lid, GameObject puffs, NavMeshObstacle closed, Transform cameraAt)
        {
            leftLeaf = left;
            rightLeaf = right;
            slide = way;
            bolts = bars;
            lamps = three;
            beacons = flashing;
            inside = rooms;
            off = dark;
            red = alarmed;
            green = free;
            white = lit;
            roof = lid;
            steam = puffs;
            block = closed;
            look = cameraAt;
        }
#endif
    }
}
