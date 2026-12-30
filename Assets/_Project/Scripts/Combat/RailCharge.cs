using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Рельсовая винтовка «Гвоздь»: держишь спуск — заряд растёт, по линии выстрела разгорается тонкий луч;
    /// полный держится, пока держишь, отпустил — выстрел. Отпустил раньше — заряд быстро уходит, патрон цел. Сам выстрел считает <see cref="Bullet"/> (весь путь за один кадр),
    /// здесь заряд, прицельная линия, след гвоздя и звук. Ставит себя <see cref="PlayerShooter"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerShooter))]
    [DefaultExecutionOrder(50)] // после PlayerShooter: он в LateUpdate ставит руки и сообщает, где дуло
    public class RailCharge : MonoBehaviour
    {
        private const float LeakPerSecond = 2.5f;
        private const float BeamTime = 0.5f;
        private const int CoilPoints = 160;
        private static readonly Color Cold = new Color(0.10f, 0.45f, 1f);
        private static readonly Color Hot = new Color(0.72f, 0.95f, 1f);

        private readonly RaycastHit[] onLine = new RaycastHit[48];
        private readonly List<Vector3> pierced = new List<Vector3>();
        private readonly Vector3[] coil = new Vector3[CoilPoints];
        private PlayerShooter shooter;
        private ArcBolts bolts;
        private LineRenderer aim, core, glow, spiral;
        private AudioSource hum;
        private SoundCue humCue, fullCue, playing;
        private int heldFrame = -10;
        private Vector3 lineFrom, lineEnd, way;
        private Vector3 beamFrom, beamEnd;
        private float beamLeft;
        private bool shooting;
        private float fullAt = float.NegativeInfinity;

        /// <summary>Заряд, 0–1. По нему светятся рельсы и банки на стволе.</summary>
        public float Charge { get; private set; }
        /// <summary>Заряд полный: отпусти спуск — выстрелит.</summary>
        public bool Full => Charge >= 1f;
        /// <summary>Спуск держали в прошлом кадре или в этом.</summary>
        public bool Held => Time.frameCount - heldFrame <= 1 && Charge > 0f;
        /// <summary>0–1: только что набрался. По этой вспышке видно, что пора отпускать.</summary>
        public float JustFull => Mathf.Clamp01(1f - (Time.time - fullAt) / 0.3f);
        public float LastShot { get; private set; } = float.NegativeInfinity;
        /// <summary>Скольких прошил последний выстрел. Для проверок.</summary>
        public int LastPierced { get; private set; }
        /// <summary>Где сейчас дуло: ставит <see cref="PlayerShooter"/>, когда руки уже на месте.</summary>
        public Vector3 Muzzle { private get; set; }

        private void Awake()
        {
            shooter = GetComponent<PlayerShooter>();
            shooter.EnemyHit += OnEnemyHit;
            shooter.WeaponChanged += OnWeaponChanged;
            bolts = new GameObject("RailBolts").AddComponent<ArcBolts>();
            var material = Resources.Load<Material>(ArcBolts.MaterialPath);
            aim = Line(material, 2);
            glow = Line(material, 2);
            core = Line(material, 2);
            spiral = Line(material, CoilPoints);
            humCue = SoundPlayer.Library != null ? SoundPlayer.Library.Find("rail_charge") : null;
            fullCue = SoundPlayer.Library != null ? SoundPlayer.Library.Find("rail_hold") : null;
            hum = gameObject.AddComponent<AudioSource>();
            hum.playOnAwake = false;
            hum.spatialBlend = 0f; // винтовка всегда в руках у героя
        }

        private void OnDestroy()
        {
            shooter.EnemyHit -= OnEnemyHit;
            shooter.WeaponChanged -= OnWeaponChanged;
            if (bolts != null)
            {
                Destroy(bolts.gameObject);
            }
        }

        private LineRenderer Line(Material material, int points)
        {
            var line = new GameObject("RailLine").AddComponent<LineRenderer>();
            line.transform.SetParent(bolts.transform, false);
            line.sharedMaterial = material;
            line.positionCount = points;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void OnWeaponChanged(WeaponData weapon) => Charge = 0f;

        /// <summary>Спуск нажат: копим, полный заряд ждёт.</summary>
        public void Hold(WeaponData weapon, Vector3 origin, Vector3 direction, float range)
        {
            if (Charge <= 0f)
            {
                Play(humCue, false);
                RaidNotice.ShowOnce("rail", Loc.Get("ui.raid.rail"), 6f);
            }
            heldFrame = Time.frameCount;
            bool was = Full;
            Charge = Mathf.Min(1f, Charge + Time.deltaTime / weapon.rail.chargeTime);
            way = direction;
            lineFrom = origin;
            lineEnd = WallAhead(origin, direction, range);
            if (Full && !was)
            {
                fullAt = Time.time;
                SoundPlayer.Play("rail_ready");
                Play(fullCue, true);
            }
        }

        /// <summary>Спуск отпустили с полным зарядом: сейчас вылетит гвоздь, запоминаем, кого прошьёт.</summary>
        public void Release()
        {
            shooting = true;
            pierced.Clear();
        }

        private void Play(SoundCue cue, bool loop)
        {
            if (cue == null || cue.clips.Length == 0 || cue.clips[0] == null)
            {
                return;
            }
            playing = cue;
            hum.clip = cue.clips[0];
            hum.loop = loop;
            hum.time = 0f;
            hum.Play();
        }

        /// <summary>Линия упирается в первую стену, живые её не держат.</summary>
        private Vector3 WallAhead(Vector3 origin, Vector3 direction, float range)
        {
            float near = range;
            int count = Physics.RaycastNonAlloc(origin, direction, onLine, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (onLine[i].distance < near && onLine[i].collider.GetComponentInParent<Health>() == null)
                {
                    near = onLine[i].distance;
                }
            }
            return origin + direction * near;
        }

        private void OnEnemyHit(Health health)
        {
            if (shooting)
            {
                pierced.Add(health.transform.position);
            }
        }

        /// <summary>Гвоздь вылетел и уже остановился: запомнить путь.</summary>
        public void Shot(Vector3 from, Vector3 end)
        {
            shooting = false;
            Charge = 0f;
            LastShot = Time.time;
            LastPierced = pierced.Count;
            beamFrom = from;
            beamEnd = end;
            hum.Stop();
        }

        /// <summary>След от дула до конца пути: белая черта, голубое свечение и спираль, которая расходится и гаснет.</summary>
        public void ShowBeam(Vector3 muzzle, Transform barrel = null)
        {
            beamFrom = muzzle;
            beamLeft = BeamTime;
            core.enabled = glow.enabled = spiral.enabled = true;
            bolts.Flash(muzzle, 2.4f);
            Vector3 along = (beamEnd - beamFrom).normalized;
            for (int i = 0; i < 3; i++)
            {
                Vector3 spark = Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(-38f, 38f), 0f) * along * Random.Range(0.5f, 1.2f);
                if (barrel != null)
                {
                    bolts.StrikeFrom(bolts.Tip(barrel), spark, 0.6f);
                }
                else
                {
                    bolts.Strike(muzzle, muzzle + spark, 0.6f);
                }
            }
            for (int i = 0; i < Mathf.Min(pierced.Count, 5); i++)
            {
                // Искры там, где прошил
                Vector3 at = beamFrom + along * Vector3.Dot(pierced[i] - beamFrom, along);
                bolts.Strike(at, at + Random.onUnitSphere * 0.9f, 0.8f);
            }
        }

        private void LateUpdate()
        {
            bool held = Held;
            if (!held && Charge > 0f)
            {
                Charge = Mathf.Max(0f, Charge - LeakPerSecond * Time.deltaTime);
            }
            Hum(held);

            aim.enabled = held;
            if (held)
            {
                Vector3 from = Muzzle.sqrMagnitude > 0.001f && Vector3.Dot(Muzzle - lineFrom, way) > 0f ? Muzzle : lineFrom + way * 0.8f;
                aim.SetPosition(0, from);
                aim.SetPosition(1, lineEnd);
                // Набрался — линия вспыхивает и дальше ровно «дышит»: пора отпускать
                float tremble = Full ? 1.15f + 0.3f * Mathf.Sin((Time.time - fullAt) * 14f) + 1.8f * JustFull : 1f + 0.25f * Charge * Mathf.Sin(Time.time * 70f);
                aim.widthMultiplier = Mathf.Lerp(0.02f, 0.075f, Charge * Charge) * tremble;
                Color color = Color.Lerp(Cold, Hot, Charge * Charge);
                color.a = Mathf.Lerp(0.35f, 1f, Charge);
                aim.startColor = color;
                color.a *= Full ? 0.8f : 0.35f;
                aim.endColor = color;
            }
            Beam();
        }

        private void Beam()
        {
            if (beamLeft <= 0f)
            {
                return;
            }
            beamLeft -= Time.deltaTime;
            float left = Mathf.Clamp01(beamLeft / BeamTime);
            core.enabled = glow.enabled = spiral.enabled = beamLeft > 0f;
            foreach (LineRenderer line in new[] { core, glow })
            {
                line.SetPosition(0, beamFrom);
                line.SetPosition(1, beamEnd);
            }
            core.widthMultiplier = 0.11f * left * left;
            core.startColor = core.endColor = new Color(0.8f, 0.97f, 1f, left);
            glow.widthMultiplier = 0.55f * left;
            glow.startColor = glow.endColor = new Color(0.08f, 0.4f, 1f, 0.7f * left);

            Vector3 path = beamEnd - beamFrom;
            Quaternion turn = path.sqrMagnitude > 0.01f ? Quaternion.LookRotation(path) : Quaternion.identity;
            float radius = Mathf.Lerp(0.34f, 0.07f, left);
            for (int i = 0; i < CoilPoints; i++)
            {
                float t = i / (CoilPoints - 1f);
                float angle = t * CoilPoints * 0.62f + (1f - left) * 2f;
                coil[i] = beamFrom + path * t + turn * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            }
            spiral.SetPositions(coil);
            spiral.widthMultiplier = 0.045f * left;
            spiral.startColor = spiral.endColor = new Color(0.3f, 0.75f, 1f, left);
        }

        private void Hum(bool held)
        {
            if (playing == null || !hum.isPlaying)
            {
                return;
            }
            float goal = held ? playing.volume * GameSettings.Volume(playing.channel) : 0f;
            hum.volume = held ? goal : Mathf.MoveTowards(hum.volume, 0f, Time.deltaTime * 6f);
            if (!held && hum.volume <= 0f)
            {
                hum.Stop();
            }
        }
    }
}
