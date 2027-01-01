using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Обход с фонарём в тёмном подземелье (<see cref="SevenNames"/>, «Сварщик»): боец роты идёт по кругу и видит только то, что попало
    /// в его луч. Луч нарисован на полу и обрезан стенами, так что видно, куда нельзя. Задел лучом — боец останавливается и
    /// присматривается, луч краснеет; не ушёл из света вовремя — узнал, дальше обычный бой. Ставится на готового рейдера кодом.
    /// </summary>
    [RequireComponent(typeof(RaiderAI))]
    public class TorchPatrol : MonoBehaviour
    {
        private const int Rays = 19;
        private const float Half = 25f, Reach = 10.5f, Touch = 1.7f; // вплотную слышит и за спиной
        private const float HeroTime = 0.9f, FriendTime = 1.7f, ForgetTime = 1.3f;
        private const float PauseSeconds = 2.2f, LookAround = 48f, TorchHeight = 1f, FloorGap = 0.08f, Shown = 48f;

        private static readonly int ColorId = Shader.PropertyToID("_BeamColor");
        private static readonly Color Calm = new Color(1f, 0.86f, 0.52f), Hot = new Color(1f, 0.20f, 0.10f);

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Dictionary<Collider, bool> solid = new Dictionary<Collider, bool>();
        private readonly float[] reach = new float[Rays];
        private readonly Vector3[] points = new Vector3[Rays * 5];

        private RaiderAI man;
        private Health health;
        private Transform hero, friend;
        private Func<bool> friendSeen;
        private Vector3[] way;
        private Vector3 post, lookAt;
        private int next;
        private float pauseUntil, seen, yaw;
        private bool pausing, odd, measured;
        private NightLamps night;
        private int lamp = -1, lampGroup;
        private Mesh fan;
        private MeshRenderer beam;
        private Material material;

        /// <summary>Насколько уже узнал: 0 — не видит, 1 — узнал.</summary>
        public float Suspicion => seen;
        public RaiderAI Man => man;
        /// <summary>Фонарь горит, боец спокоен.</summary>
        public bool Calmly => man != null && !man.IsDead && !man.InCombat;
        /// <summary>Тревога поднята: дальше он видит как обычно.</summary>
        public bool Roused { get; private set; }

        public void Setup(Vector3[] route, int from, Transform heroBody, Transform friendBody, Func<bool> friendCounts, int lampsOn)
        {
            man = GetComponent<RaiderAI>();
            health = GetComponent<Health>();
            way = route;
            next = (from + 1) % way.Length;
            hero = heroBody;
            friend = friendBody;
            friendSeen = friendCounts;
            lampGroup = lampsOn;
            man.Blind = true;
            health.Damaged += OnHurt;
            Go(way[next]);
            night = FindAnyObjectByType<NightLamps>();
            material = new Material(Resources.Load<Shader>("Shaders/SearchBeam"));
            BuildFan();
        }

        /// <summary>Тревога: больше не слепой, бежит туда.</summary>
        public void Rouse(Vector3 where)
        {
            Roused = true;
            if (man != null && !man.IsDead)
            {
                man.Blind = false;
                man.Alert(where);
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnHurt;
            }
            DropLamp();
            foreach (UnityEngine.Object made in new UnityEngine.Object[] { fan, material, beam != null ? beam.gameObject : null })
            {
                if (made != null)
                {
                    Destroy(made);
                }
            }
        }

        /// <summary>Ударил герой, а не зомби рядом: понял, с кем имеет дело.</summary>
        private void OnHurt(float amount)
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive && all[i].TryGetComponent(out ZombieAI _) && Flat(all[i].transform.position - transform.position).sqrMagnitude < 12f)
                {
                    return;
                }
            }
            man.Blind = false;
        }

        private void Update()
        {
            if (man == null)
            {
                return;
            }
            if (!Calmly)
            {
                seen = 0f;
                beam.enabled = false;
                DropLamp();
                if (man.IsDead)
                {
                    Destroy(this);
                }
                return;
            }
            if (!Roused)
            {
                man.Blind = true; // повоевал с зомби или потерял героя — снова смотрит только фонарём
            }
            Measure();
            Look();
            Walk();
            Draw();
        }

        // ---------- Обход ----------

        private void Walk()
        {
            if (seen > 0.12f)
            {
                pausing = true;
                pauseUntil = Time.time + 1.2f;
                yaw = transform.eulerAngles.y;
                Stand(lookAt); // присматривается
                return;
            }
            if (pausing)
            {
                float turn = yaw + Mathf.Sin((pauseUntil - Time.time) / PauseSeconds * Mathf.PI * 2f) * LookAround;
                Stand(transform.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 5f);
                if (Time.time >= pauseUntil)
                {
                    pausing = false;
                    Go(way[next]);
                }
                return;
            }
            if (Flat(way[next] - transform.position).sqrMagnitude < 1.7f)
            {
                next = (next + 1) % way.Length;
                pausing = true;
                pauseUntil = Time.time + PauseSeconds;
                yaw = transform.eulerAngles.y;
            }
        }

        private void Go(Vector3 to)
        {
            post = to;
            man.Watch(post, () => lookAt);
        }

        private void Stand(Vector3 look)
        {
            lookAt = look;
            if (Flat(post - transform.position).sqrMagnitude > 0.9f)
            {
                Go(transform.position);
            }
        }

        // ---------- Что в луче ----------

        private float Floor => transform.position.y - (man.Data != null ? man.Data.scale : 1f);

        private void Measure()
        {
            Vector3 from = new Vector3(transform.position.x, Floor + TorchHeight, transform.position.z);
            odd = !odd;
            for (int i = odd && measured ? 1 : 0; i < Rays; i += measured ? 2 : 1) // по половине лучей за кадр — дешевле
            {
                reach[i] = Free(from, Side(i));
            }
            measured = true;
        }

        private Vector3 Side(int ray) => Quaternion.Euler(0f, transform.eulerAngles.y + Mathf.Lerp(-Half, Half, ray / (Rays - 1f)), 0f) * Vector3.forward;

        private float Free(Vector3 from, Vector3 to)
        {
            float best = Reach;
            int count = Physics.RaycastNonAlloc(from, to, hits, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance < best && Blocks(hits[i].collider))
                {
                    best = hits[i].distance;
                }
            }
            return best;
        }

        private bool Blocks(Collider body)
        {
            if (!solid.TryGetValue(body, out bool blocking))
            {
                blocking = body.GetComponentInParent<NavMeshAgent>() == null && body.GetComponentInParent<Health>() == null;
                solid[body] = blocking;
            }
            return blocking;
        }

        private void Look()
        {
            bool seesHero = Lit(hero), seesFriend = friend != null && friendSeen() && Lit(friend);
            if (seesHero || seesFriend)
            {
                lookAt = (seesHero ? hero : friend).position;
                seen = Mathf.Min(1f, seen + Time.deltaTime / (seesHero ? HeroTime : FriendTime));
                if (seen >= 1f)
                {
                    SoundPlayer.PlayAt("guard_whistle", transform.position);
                    man.Blind = false;
                    man.Alert(lookAt);
                }
                return;
            }
            seen = Mathf.Max(0f, seen - Time.deltaTime / ForgetTime);
        }

        /// <summary>Стоит в нарисованном луче (или вплотную и не за стеной).</summary>
        private bool Lit(Transform who)
        {
            Vector3 to = Flat(who.position - transform.position);
            float away = to.magnitude;
            if (away > Reach)
            {
                return false;
            }
            if (away < Touch)
            {
                return Free(new Vector3(transform.position.x, Floor + TorchHeight, transform.position.z), to.normalized) > away;
            }
            float turn = Vector3.SignedAngle(Flat(transform.forward), to, Vector3.up);
            return Mathf.Abs(turn) <= Half && away <= reach[Mathf.RoundToInt((turn + Half) / (Half * 2f) * (Rays - 1))];
        }

        // ---------- Вид ----------

        private static readonly float[] Rings = { 0.05f, 0.45f, 0.9f, 0.965f, 1f }, Power = { 0.34f, 0.16f, 0.10f, 0.30f, 0f };

        private void BuildFan()
        {
            var colors = new Color[points.Length];
            var faces = new int[(Rays - 1) * (Rings.Length - 1) * 6];
            for (int k = 0, f = 0; k < Rings.Length; k++)
            {
                for (int i = 0; i < Rays; i++)
                {
                    bool edge = i == 0 || i == Rays - 1;
                    colors[k * Rays + i] = new Color(1f, 1f, 1f, edge ? 0f : Power[k]);
                    if (k == Rings.Length - 1 || i == Rays - 1)
                    {
                        continue;
                    }
                    int p = k * Rays + i;
                    foreach (int v in new[] { p, p + Rays, p + 1, p + 1, p + Rays, p + Rays + 1 })
                    {
                        faces[f++] = v;
                    }
                }
            }
            fan = new Mesh { name = "TorchFan", vertices = points, colors = colors, triangles = faces };
            fan.MarkDynamic();
            var go = new GameObject(name + "_Torch", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = fan;
            beam = go.GetComponent<MeshRenderer>();
            beam.sharedMaterial = material;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
        }

        private void Draw()
        {
            beam.enabled = Flat(hero.position - transform.position).sqrMagnitude < Shown * Shown;
            if (!beam.enabled)
            {
                DropLamp();
                return;
            }
            Vector3 from = new Vector3(transform.position.x, Floor + FloorGap, transform.position.z) + Flat(transform.forward) * 0.3f;
            for (int i = 0; i < Rays; i++)
            {
                Vector3 to = Side(i);
                for (int k = 0; k < Rings.Length; k++)
                {
                    points[k * Rays + i] = from + to * (reach[i] * Rings[k]);
                }
            }
            fan.vertices = points;
            fan.RecalculateBounds();
            Color color = Color.Lerp(Calm, Hot, Mathf.Clamp01(seen * 1.4f));
            material.SetColor(ColorId, color);
            if (night == null)
            {
                return;
            }
            Vector3 ahead = Flat(transform.forward).normalized;
            var light = new NightLamps.Lamp
            {
                at = new Vector3(transform.position.x, Floor + 1.5f, transform.position.z) + ahead * 0.35f, range = Mathf.Min(8f, reach[Rays / 2] + 0.6f), color = color * 0.8f,
                aim = new Vector2(ahead.x, ahead.z), angle = Half + 6f, bounds = new Vector4(-9999f, -9999f, 9999f, 9999f), plain = true, group = lampGroup,
            };
            if (lamp < 0)
            {
                lamp = night.Add(light);
            }
            else
            {
                night.Set(lamp, light);
            }
        }

        private void DropLamp()
        {
            if (night != null && lamp >= 0)
            {
                night.Remove(lamp);
            }
            lamp = -1;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
