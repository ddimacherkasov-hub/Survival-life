using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ящик с припасами на парашюте: тень самолёта и гул → ящик спускается, купол ложится рядом, шашка дымит, пока ящик не открыли.
    /// Префаб собирает <b>Survival Life → Raid Events → Build</b>.
    /// </summary>
    public class SupplyDrop : MonoBehaviour
    {
        private const float PlaneSpeed = 17f;
        private const float PlaneHeight = 20f;
        private const float PropellerSpeed = 1300f; // градусов в секунду
        private const float PlaneNoise = 5.2f;    // секунда записи, на которой самолёт над головой
        private const float SmallCanopy = 0.7f;
        private const float CrushRadius = 1.3f;
        private const float CrushDamage = 150f;   // зомби под ящиком не повезло

        [SerializeField] private LootContainer crate;
        [SerializeField] private Collider body;
        [SerializeField] private GameObject obstacle;
        [SerializeField] private Transform canopy;
        [SerializeField] private Transform fallen;
        [Tooltip("Самолёт: видно только его тень")]
        [SerializeField] private Transform plane;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private Light glow;
        [SerializeField] private float startHeight = 24f;
        [SerializeField] private float fallSpeed = 4.2f;
        [SerializeField] private float landNoise = 14f;

        private enum Phase { Plane, Fall, Collapse, Ground, Opened }

        private RaidEvents raid;
        private SupplyDropEvent data;
        private Vector3 place;
        private Vector3 course;
        private Phase phase;
        private float time;
        private float planeTime;
        private float sway;
        private float glowPower;
        private float lyingSize = 1f;
        private Vector3 toSun = Vector3.up;

        public bool Landed => phase >= Phase.Collapse;
        public LootContainer Crate => crate;

        public void Launch(RaidEvents events, SupplyDropEvent settings, Vector3 ground)
        {
            raid = events;
            data = settings;
            place = ground;
            sway = Random.value * 10f;
            if (!TryFreeYaw(1f, out float yaw) && !TryFreeYaw(SmallCanopy, out yaw))
            {
                yaw = Random.Range(0f, 360f);
            }
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));

            // Самолёт проходит над героем и дальше — над местом сброса
            course = place - raid.Hero.position;
            course.y = 0f;
            course = course.sqrMagnitude > 1f ? course.normalized : Vector3.forward;
            plane.SetParent(null, true);
            plane.rotation = Quaternion.LookRotation(course);
            Light sun = RenderSettings.sun;
            if (sun != null && sun.transform.forward.y < -0.2f)
            {
                toSun = sun.transform.forward / sun.transform.forward.y; // тень должна пройти над местом, а не в стороне от него
            }
            MovePlane();

            crate.gameObject.SetActive(false);
            canopy.gameObject.SetActive(false);
            fallen.gameObject.SetActive(false);
            obstacle.SetActive(false);
            body.enabled = false;
            glowPower = glow.intensity;
            glow.enabled = false;
            SoundPlayer.Play("plane");
        }

        private void OnDestroy()
        {
            if (plane != null)
            {
                Destroy(plane.gameObject);
            }
        }

        /// <summary>Повернуть так, чтобы купол лёг на свободное место, а не на стену. Тесно — купол комкается: size меньше 1.</summary>
        private bool TryFreeYaw(float size, out float yaw)
        {
            float start = Random.Range(0f, 360f);
            lyingSize = size;
            for (int i = 0; i < 18; i++)
            {
                yaw = start + i * 20f;
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                if (!Physics.CheckBox(place + turn * (new Vector3(-2.3f, 0f, 0.65f) * size) + Vector3.up * 1.1f,
                        new Vector3(1.9f * size, 0.7f, 1.6f * size), turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    return true;
                }
            }
            yaw = start;
            return false;
        }

        private void Update()
        {
            time += Time.deltaTime;
            if (plane != null)
            {
                planeTime += Time.deltaTime;
                MovePlane();
            }
            switch (phase)
            {
                case Phase.Plane:
                    if (time >= PlaneNoise)
                    {
                        Release();
                    }
                    break;
                case Phase.Fall:
                    Fall();
                    break;
                case Phase.Collapse:
                    Collapse();
                    break;
            }
            if (glow.enabled)
            {
                float target = phase == Phase.Opened ? 0f : glowPower * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 7f, sway));
                glow.intensity = Mathf.MoveTowards(glow.intensity, target, glowPower * Time.deltaTime);
                glow.enabled = glow.intensity > 0.01f;
            }
        }

        /// <summary>Тень над местом сброса — ровно когда гул громче всего.</summary>
        private void MovePlane()
        {
            float along = (planeTime - PlaneNoise) * PlaneSpeed;
            plane.position = place + course * along + toSun * PlaneHeight;
            foreach (Transform part in plane)
            {
                part.Rotate(course, PropellerSpeed * Time.deltaTime, Space.World); // дети самолёта — четыре винта
            }
            if (along > 90f)
            {
                Destroy(plane.gameObject);
                plane = null;
            }
        }

        private void Release()
        {
            Next(Phase.Fall);
            crate.gameObject.SetActive(true);
            canopy.gameObject.SetActive(true);
            smoke.Play(true);
            glow.enabled = true;
            PlaceInAir(startHeight);
            raid.Mark(transform, data);
            RaidNotice.Show(Loc.Get("ui.event.supply") + "\n<size=26>" + Loc.Get("ui.event.supply_hint") + "</size>", 6f);
            raid.GatherCrowd(place, data.CrowdSize(raid.LocationOrder));
        }

        private void Fall()
        {
            float height = startHeight - fallSpeed * time;
            PlaceInAir(Mathf.Max(0f, height));
            if (height < 2.6f)
            {
                PushHeroAway();
            }
            if (height <= 0f)
            {
                Land();
            }
        }

        private void PlaceInAir(float height)
        {
            float swing = Mathf.Clamp01(height / 6f);
            float a = Time.time * 1.5f + sway;
            Transform box = crate.transform;
            var lean = Quaternion.Euler(Mathf.Sin(a) * 5f * swing, 0f, Mathf.Cos(a * 0.8f) * 5f * swing);
            // Качается вокруг купола, а не вокруг себя
            Vector3 top = Vector3.up * (height + 4.5f) + new Vector3(Mathf.Sin(a * 0.4f), 0f, Mathf.Cos(a * 0.33f)) * (0.9f * swing);
            box.localPosition = top + lean * Vector3.down * 4.5f;
            box.localRotation = lean;
            canopy.localPosition = top + lean * Vector3.down * 3.5f;
            canopy.localRotation = lean;
        }

        private void PushHeroAway()
        {
            Vector3 off = raid.Hero.position - place;
            off.y = 0f;
            if (off.magnitude < CrushRadius + 0.5f && raid.Hero.TryGetComponent(out CharacterController mover) && mover.enabled)
            {
                mover.Move((off.sqrMagnitude > 0.01f ? off.normalized : transform.forward) * (7f * Time.deltaTime));
            }
        }

        private void Land()
        {
            Next(Phase.Collapse);
            PlaceInAir(0f);
            body.enabled = true;
            obstacle.SetActive(true);
            dust.Play(true);
            SoundPlayer.PlayAt("supply_land", place);
            NoiseEvents.Emit(place, landNoise);
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health unlucky = all[i];
                if (unlucky != null && unlucky.IsAlive && unlucky.Team == Team.Enemy && RaidEvents.Flat(unlucky.transform.position - place) < CrushRadius)
                {
                    unlucky.TakeDamage(CrushDamage);
                }
            }
            crate.Opened += OnOpened;
        }

        /// <summary>Купол теряет воздух и заваливается набок.</summary>
        private void Collapse()
        {
            const float seconds = 1.3f;
            float t = Mathf.Clamp01(time / seconds);
            float drop = t * t;
            canopy.localPosition = Vector3.up * Mathf.Lerp(1f, 0.3f, drop);
            canopy.localRotation = Quaternion.Euler(0f, 0f, 74f * drop); // к локальному −X — там же лежит fallen
            canopy.localScale = new Vector3(Mathf.Lerp(1f, 0.55f, t), Mathf.Lerp(1f, 0.6f, t), Mathf.Lerp(1f, 0.8f, t));
            if (t >= 1f)
            {
                canopy.gameObject.SetActive(false);
                fallen.gameObject.SetActive(true);
                fallen.localScale = new Vector3(lyingSize, 1f, lyingSize);
                Next(crate.IsSearched ? Phase.Opened : Phase.Ground);
            }
            else if (t > 0.55f)
            {
                // Ткань оседает: лежащий купол разрастается под падающим
                fallen.gameObject.SetActive(true);
                float grow = Mathf.InverseLerp(0.55f, 1f, t);
                fallen.localScale = new Vector3(lyingSize, Mathf.Lerp(2.2f, 1f, grow), lyingSize);
            }
        }

        private void OnOpened(LootContainer opened)
        {
            crate.Opened -= OnOpened;
            if (phase == Phase.Ground)
            {
                Next(Phase.Opened);
            }
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            raid.Unmark(transform);
        }

        private void Next(Phase to)
        {
            phase = to;
            time = 0f;
        }

#if UNITY_EDITOR
        public void SetupInEditor(LootContainer box, Collider boxBody, GameObject block, Transform open, Transform lying, Transform shadow,
            ParticleSystem signal, ParticleSystem landing, Light signalLight)
        {
            crate = box;
            body = boxBody;
            obstacle = block;
            canopy = open;
            fallen = lying;
            plane = shadow;
            smoke = signal;
            dust = landing;
            glow = signalLight;
        }
#endif
    }
}
