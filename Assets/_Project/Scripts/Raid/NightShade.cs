using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Тени живых в темноте: мягкое пятно под ногами у героя, зомби и рейдеров и тени, которые тянутся от фонарика и столбов.
    /// Настоящих источников света тут нет (их считают шейдеры), поэтому и тени считает шейдер — Art/Shaders/HeroLamp.hlsl,
    /// а здесь выбираются ближайшие к герою. Слушается настроек графики: тени выключены — остаётся только пятно.
    /// </summary>
    public class NightShade : MonoBehaviour
    {
        private const int Most = 10; // как SHADE_MEN в шейдере
        private const int MostOnPhone = 7;
        private const float CheckInterval = 0.2f;
        private const float Reach = 20f;     // дальше — за краем кадра
        private const float ReachOnBase = 28f; // на базе камера выше
        private const float FadeSpeed = 4f;
        private const float StepLength = 1.5f; // метров на два шага

        private static readonly int CountId = Shader.PropertyToID("_SLShadeCount");
        private static readonly int ManId = Shader.PropertyToID("_SLShadeMan");
        private static readonly int LookId = Shader.PropertyToID("_SLShadeLook");
        private static readonly int RulesId = Shader.PropertyToID("_SLShadeRules");

        private sealed class Man
        {
            public Health Life;
            public Collider Body;
            public float Height, Width, Level, Walked, Away;
            public Vector3 Feet;
            public bool Wanted;
        }

        private readonly Vector4[] places = new Vector4[Most], looks = new Vector4[Most];
        private readonly Dictionary<Health, Man> known = new Dictionary<Health, Man>();
        private readonly List<Man> near = new List<Man>();
        private readonly List<Man> shown = new List<Man>();
        private readonly List<Health> gone = new List<Health>();
        private Transform hero;
        private RaidConditionSettings settings;
        private bool lamps;
        private bool night;
        private float nextCheck;

        /// <summary>Сколько теней рисуется сейчас. Для проверок.</summary>
        public int Shown => shown.Count;

        /// <param name="withLamps">Рейд ночью: есть фонарик и столбы, и тени от луны нужны гуще</param>
        public void Setup(Transform target, RaidConditionSettings conditionSettings, bool isNight, bool withLamps)
        {
            hero = target;
            settings = conditionSettings;
            night = isNight;
            lamps = withLamps;
        }

        /// <summary>Есть ли кому отбросить тень у этого фонаря. Если нет, шейдер её не ищет.</summary>
        public bool AnyoneNear(Vector3 at, float range)
        {
            foreach (Man man in shown)
            {
                Vector3 to = man.Feet - at;
                float reach = range + man.Width;
                if (to.x * to.x + to.z * to.z < reach * reach)
                {
                    return true;
                }
            }
            return false;
        }

        private void LateUpdate()
        {
            if (hero == null)
            {
                return;
            }
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + CheckInterval;
                Choose();
            }
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                Man man = shown[i];
                bool here = man.Life != null && man.Life.IsAlive && man.Body != null && man.Life.isActiveAndEnabled;
                man.Level = Mathf.MoveTowards(man.Level, here && man.Wanted ? 1f : 0f, Time.deltaTime * FadeSpeed);
                if (man.Level <= 0f && !(here && man.Wanted))
                {
                    shown.RemoveAt(i);
                    continue;
                }
                if (here)
                {
                    Bounds box = man.Body.bounds;
                    var feet = new Vector3(box.center.x, box.min.y, box.center.z);
                    man.Walked += Mathf.Min(1f, (feet - man.Feet).magnitude);
                    man.Feet = feet;
                }
            }
            for (int i = 0; i < shown.Count; i++)
            {
                Man man = shown[i];
                places[i] = new Vector4(man.Feet.x, man.Feet.y, man.Feet.z, man.Width);
                looks[i] = new Vector4(man.Height, man.Level, 0.18f + 0.32f * Mathf.Abs(Mathf.Sin(man.Walked / StepLength * Mathf.PI)), 0f);
            }
            Shader.SetGlobalVectorArray(ManId, places);
            Shader.SetGlobalVectorArray(LookId, looks);
            Shader.SetGlobalFloat(CountId, shown.Count);
            Shader.SetGlobalVector(RulesId, new Vector4(lamps && GameSettings.Shadows ? settings.lampShade : 0f,
                night ? settings.feetShade : settings.feetShadeDay, lamps && GameSettings.Shadows ? settings.moonShade : 0f, 0f));
        }

        /// <summary>Герой всегда первый: свой фонарик он не загораживает.</summary>
        private void Choose()
        {
            near.Clear();
            float reach = (lamps ? Reach : ReachOnBase) * Mathf.Max(1f, GameSettings.CameraHeight);
            foreach (Health life in Health.All)
            {
                float away = life.transform == hero ? -1f : (life.transform.position - hero.position).magnitude;
                if (away > reach || !life.IsAlive)
                {
                    continue;
                }
                Man man = Look(life);
                if (man != null)
                {
                    man.Away = away;
                    near.Add(man);
                }
            }
            near.Sort((a, b) => a.Away.CompareTo(b.Away));
            int most = Application.isMobilePlatform || GameSettings.Quality < 2 ? MostOnPhone : Most;
            foreach (Man man in shown)
            {
                man.Wanted = false;
            }
            for (int i = 0; i < near.Count && i < most; i++)
            {
                near[i].Wanted = true;
            }
            for (int i = 0; i < near.Count && i < most && shown.Count < Most; i++)
            {
                Man man = near[i];
                if (!shown.Contains(man))
                {
                    man.Level = 0f;
                    man.Feet = new Vector3(man.Body.bounds.center.x, man.Body.bounds.min.y, man.Body.bounds.center.z);
                    if (man.Away < 0f)
                    {
                        shown.Insert(0, man);
                    }
                    else
                    {
                        shown.Add(man);
                    }
                }
            }
            if (known.Count > Health.All.Count + 40)
            {
                gone.Clear();
                foreach (Health life in known.Keys)
                {
                    if (life == null)
                    {
                        gone.Add(life);
                    }
                }
                foreach (Health life in gone)
                {
                    known.Remove(life);
                }
            }
        }

        /// <summary>Рост и ширина живого. null — бочка, машина и прочее, что само не ходит.</summary>
        private Man Look(Health life)
        {
            if (known.TryGetValue(life, out Man man))
            {
                return man;
            }
            if ((life.TryGetComponent(out NavMeshAgent _) || life.TryGetComponent(out CharacterController _)) && life.TryGetComponent(out Collider body))
            {
                Vector3 size = body.bounds.size;
                man = new Man
                {
                    Life = life, Body = body, Height = Mathf.Max(0.4f, size.y),
                    Width = Mathf.Max(0.2f, Mathf.Min(size.x, size.z) * 0.36f),
                };
            }
            known[life] = man;
            return man;
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(CountId, 0f);
            Shader.SetGlobalVector(RulesId, Vector4.zero);
        }
    }
}
