using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Фонари на карте: горят только ночью. Как и фонарь героя, свет считают шейдеры (Art/Shaders/HeroLamp.hlsl), поэтому
    /// источники света не тратятся и на телефоне земля освещена целиком. Светят ближайшие к герою, остальные за кадром.
    /// Расставляет генератор сцены; днём компонент убирает себя, если нет ламп со своей сетью (<see cref="Power"/>).
    /// </summary>
    public class NightLamps : MonoBehaviour
    {
        [Serializable]
        public struct Lamp
        {
            [Tooltip("Где сама лампа")]
            public Vector3 at;
            [Tooltip("Радиус пятна на земле")]
            public float range;
            public Color color;
            [Tooltip("Куда светит прожектор: x, z — направление, угол — половина луча в градусах. Угол 0 — светит вокруг")]
            public Vector2 aim;
            public float angle;
            [Tooltip("Докуда доходит свет: x, z от и до. Стены цеха его не пропускают")]
            public Vector4 bounds;
            public bool flickers;
            [Tooltip("Костёр: свет дрожит, сияния у лампы нет — вместо него сам огонь")]
            public bool fire;
            [Tooltip("Чья сеть: 0 — обычный фонарь, горит только ночью; остальные ждут тока (подземелье) и горят и днём")]
            public int group;
            /// <summary>Только пятно света, без сияния у лампы (луч прожектора рисует себя сам).</summary>
            [NonSerialized] public bool plain;
        }

        private const int Most = 12; // как NIGHT_LAMPS в шейдере
        private const int MostOnPhone = 6;
        private const float CheckInterval = 0.25f;
        private const float Reach = 24f;    // дальше этого края пятна в кадр не попадают
        private const float GlowWidth = 5f;

        private static readonly int CountId = Shader.PropertyToID("_SLNightCount");
        private static readonly int PlaceId = Shader.PropertyToID("_SLNightPlace");
        private static readonly int TintId = Shader.PropertyToID("_SLNightTint");
        private static readonly int AimId = Shader.PropertyToID("_SLNightAim");
        private static readonly int BoundsId = Shader.PropertyToID("_SLNightBounds");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowShapeId = Shader.PropertyToID("_GlowShape");

        [SerializeField] private List<Lamp> lamps = new List<Lamp>();

        private readonly Vector4[] place = new Vector4[Most], tint = new Vector4[Most], aim = new Vector4[Most], bounds = new Vector4[Most];
        private readonly List<int> near = new List<int>();
        private readonly MeshRenderer[] glows = new MeshRenderer[Most];
        private MaterialPropertyBlock block;
        private Material glowMaterial;
        private Mesh quad;
        private Transform hero;
        private Transform view;
        private NightShade shade;
        private int most;
        private float nextCheck;
        private bool dark;
        private readonly HashSet<int> powered = new HashSet<int>();
        private readonly Stack<int> spare = new Stack<int>();

        /// <summary>Сколько фонарей светит сейчас. Для проверок.</summary>
        public int Burning => near.Count;
        public IReadOnlyList<Lamp> All => lamps;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            dark = RaidConditions.Current.Night;
            if ((!dark && !lamps.Exists(l => l.group != 0)) || player == null || Camera.main == null)
            {
                Destroy(this);
                return;
            }
            hero = player.transform;
            view = Camera.main.transform;
            most = Application.isMobilePlatform || GameSettings.Quality == 0 ? MostOnPhone : Most;
            BuildGlows();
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
                if (shade == null)
                {
                    shade = FindAnyObjectByType<NightShade>();
                }
            }
            for (int i = 0; i < near.Count; i++)
            {
                Lamp lamp = lamps[near[i]];
                float level = lamp.fire ? 0.82f + 0.3f * Mathf.PerlinNoise(Time.time * 2.6f, lamp.at.x) : lamp.flickers ? FlickerLight.LampLevel(Time.time, lamp.at) : 1f;
                place[i] = new Vector4(lamp.at.x, lamp.at.y, lamp.at.z, lamp.range);
                tint[i] = (Vector4)(lamp.color * level);
                aim[i] = new Vector4(lamp.aim.x, lamp.aim.y, lamp.angle > 0f ? Mathf.Cos(lamp.angle * Mathf.Deg2Rad) : -2f,
                    shade != null && shade.AnyoneNear(lamp.at, lamp.range) ? 1f : 0f);
                bounds[i] = lamp.bounds;
                Glow(i, lamp, level);
            }
            for (int i = near.Count; i < Most; i++)
            {
                glows[i].enabled = false;
            }
            Shader.SetGlobalVectorArray(PlaceId, place);
            Shader.SetGlobalVectorArray(TintId, tint);
            Shader.SetGlobalVectorArray(AimId, aim);
            Shader.SetGlobalVectorArray(BoundsId, bounds);
            Shader.SetGlobalFloat(CountId, near.Count);
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(CountId, 0f);
            if (glowMaterial != null)
            {
                Destroy(glowMaterial);
            }
            if (quad != null)
            {
                Destroy(quad);
            }
        }

        private float Away(int index)
        {
            Vector3 to = lamps[index].at - hero.position;
            return new Vector2(to.x, to.z).magnitude - lamps[index].range;
        }

        private void Choose()
        {
            near.Clear();
            float reach = Reach * Mathf.Max(1f, GameSettings.CameraHeight) - 8f;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i].range > 0f && (lamps[i].group == 0 ? dark : powered.Contains(lamps[i].group)) && Away(i) < reach)
                {
                    near.Add(i);
                }
            }
            if (near.Count > most)
            {
                near.Sort((a, b) => Away(a).CompareTo(Away(b)));
                near.RemoveRange(most, near.Count - most);
            }
        }

        // ---------- Сияние у самой лампы и столб света под ней ----------

        private void BuildGlows()
        {
            quad = new Mesh { name = "NightGlow" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            block = new MaterialPropertyBlock();
            glowMaterial = new Material(Resources.Load<Shader>("Shaders/NightGlow"));
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Glow", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = quad;
                glows[i] = go.GetComponent<MeshRenderer>();
                glows[i].sharedMaterial = glowMaterial;
                glows[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                glows[i].receiveShadows = false;
                glows[i].enabled = false;
            }
        }

        private void Glow(int index, Lamp lamp, float level)
        {
            MeshRenderer glow = glows[index];
            glow.enabled = level > 0.1f && !lamp.fire && !lamp.plain;
            if (!glow.enabled)
            {
                return;
            }
            float down = lamp.angle > 0f ? GlowWidth * 0.5f : lamp.at.y * 0.8f, up = GlowWidth * 0.5f, height = down + up;
            glow.transform.SetPositionAndRotation(lamp.at + view.up * ((up - down) * 0.5f) - view.forward * 0.4f, view.rotation);
            glow.transform.localScale = new Vector3(GlowWidth, height, 1f);
            block.SetColor(GlowColorId, lamp.color * level);
            block.SetVector(GlowShapeId, new Vector4(GlowWidth, height, down, lamp.angle > 0f ? 0f : 1f));
            glow.SetPropertyBlock(block);
        }

        /// <summary>Дать ток этой сети ламп (или снять).</summary>
        public void Power(int group, bool on)
        {
            if (on ? powered.Add(group) : powered.Remove(group))
            {
                nextCheck = 0f;
            }
        }

        /// <summary>Лампа, которая ходит по карте: номер вернётся, дальше — <see cref="Set"/>.</summary>
        public int Add(Lamp lamp)
        {
            if (spare.Count > 0)
            {
                int free = spare.Pop();
                lamps[free] = lamp;
                return free;
            }
            lamps.Add(lamp);
            return lamps.Count - 1;
        }

        public void Set(int index, Lamp lamp) => lamps[index] = lamp;

        public void Remove(int index)
        {
            lamps[index] = default;
            spare.Push(index);
            nextCheck = 0f;
        }

#if UNITY_EDITOR
        public void AddInEditor(Lamp lamp) => lamps.Add(lamp);
#endif
    }
}
