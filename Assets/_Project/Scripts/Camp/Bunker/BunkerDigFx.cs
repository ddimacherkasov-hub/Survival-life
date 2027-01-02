using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Кирка в руках копателей, крошка, пыль и звук удара; вспышка выстрела в тире. Копают в такт движению «рыхлит тяпкой»: в нём четыре удара, потом передышка.
    /// Частиц два общих облака на весь бункер, сколько бы людей ни копало.
    /// </summary>
    public class BunkerDigFx : MonoBehaviour
    {
        private static float[] Hits => new[] { 0.115f, 0.278f, 0.435f, 0.578f }; // доли клипа, когда инструмент внизу
        private const float Reach = 0.95f; // м от ног до острия

        [SerializeField] private BunkerProbe home;

        private readonly Dictionary<BunkerWalker, float> beats = new Dictionary<BunkerWalker, float>();
        private readonly float[] hits = Hits;
        private readonly Dictionary<BunkerWalker, float> shots = new Dictionary<BunkerWalker, float>();
        private EffectBurst flash;
        private ParticleSystem crumbs, dust;
        private Mesh chip, puff;

        private void Start()
        {
            BunkerKit kit = home.Grid.Kit;
            var stone = new BunkerMesh();
            stone.Box(Vector3.one * -0.5f, Vector3.one * 0.5f, Color.white);
            chip = new Mesh { name = "Chip" };
            stone.Fill(chip);
            chip.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), chip.vertexCount).ToArray(); // частицы читают только байтовый цвет
            puff = Puff();
            crumbs = Cloud("Crumbs", kit.plain, chip, 1.1f, 90);
            dust = Cloud("Dust", kit.dust, puff, -0.03f, 40);
            ParticleSystem.SizeOverLifetimeModule grow = dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = ramp;
        }

        private void OnDestroy()
        {
            Destroy(chip);
            Destroy(puff);
        }

        private ParticleSystem Cloud(string title, Material material, Mesh shape, float weight, int most)
        {
            var go = new GameObject(title, typeof(ParticleSystem));
            go.transform.SetParent(transform, false);
            var cloud = go.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = cloud.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = weight;
            main.maxParticles = most;
            main.startRotation3D = true;
            ParticleSystem.EmissionModule emission = cloud.emission;
            emission.enabled = false;
            var look = go.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = shape;
            look.alignment = ParticleSystemRenderSpace.World;
            look.sharedMaterial = material;
            look.enableGPUInstancing = false; // цвет вершин и частицы перемножаются только так
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return cloud;
        }

        /// <summary>Круг лицом к камере, прозрачный к краю.</summary>
        private static Mesh Puff()
        {
            const int sides = 14;
            var points = new List<Vector3> { Vector3.zero };
            var colors = new List<Color32> { new Color32(255, 255, 255, 140) };
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                points.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.5f);
                colors.Add(new Color32(255, 255, 255, 0));
                triangles.AddRange(new[] { 0, 1 + (i + 1) % sides, 1 + i });
            }
            var mesh = new Mesh { name = "Puff" };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            foreach (BunkerWalker walker in home.People)
            {
                Range(walker);
                bool digs = walker.AtDuty;
                walker.Figure.Pick(home.Grid.Kit.pick, home.Grid.Kit.plain, walker.Duty != null);
                if (!digs)
                {
                    beats.Remove(walker);
                    continue;
                }
                float now = walker.Figure.WorkBeat;
                if (beats.TryGetValue(walker, out float was))
                {
                    foreach (float hit in hits)
                    {
                        if (was < hit && now >= hit)
                        {
                            Strike(walker);
                        }
                    }
                }
                beats[walker] = now;
            }
        }

        /// <summary>Тир: целится и раз в несколько секунд стреляет. Только вид: патроны не тратит, звука нет.</summary>
        private void Range(BunkerWalker walker)
        {
            if (!walker.Aims)
            {
                shots.Remove(walker);
                return;
            }
            bool ready = walker.Figure.Aim();
            if (!shots.TryGetValue(walker, out float next))
            {
                shots[walker] = Time.time + 1.2f;
            }
            else if (ready && Time.time >= next)
            {
                float pause = Random.Range(2.2f, 4f);
                shots[walker] = Time.time + pause;
                walker.Figure.Fire(pause);
                flash = flash != null ? flash : Instantiate(home.Grid.Kit.flash, transform);
                flash.Fire(walker.Figure.Barrel, Quaternion.LookRotation(walker.transform.forward), 0.8f);
            }
        }

        private void Strike(BunkerWalker walker)
        {
            Transform body = walker.transform;
            Vector3 at = body.position + body.forward * Reach + Vector3.up * 0.12f;
            for (int i = 0; i < 6; i++)
            {
                crumbs.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.10f, velocity = (Random.insideUnitSphere * 0.9f + Vector3.up * 1.7f - body.forward * 0.4f), startLifetime = Random.Range(0.35f, 0.65f),
                    startSize = Random.Range(0.03f, 0.085f), rotation3D = Random.insideUnitSphere * 180f, startColor = Color.Lerp(new Color(0.42f, 0.32f, 0.22f), new Color(0.62f, 0.54f, 0.44f), Random.value),
                }, 1);
            }
            for (int i = 0; i < 2; i++)
            {
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.15f + Vector3.back * 0.1f, velocity = Random.insideUnitSphere * 0.22f + Vector3.up * 0.25f, startLifetime = Random.Range(1.1f, 1.9f),
                    startSize = Random.Range(0.7f, 1.2f), startColor = new Color(0.94f, 0.86f, 0.74f, 0.9f), // шейдер возводит цвет в квадрат: темнее сольётся с породой
                }, 1);
            }
            SoundPlayer.PlayAt("build_hammer", at, 0.35f, Random.Range(0.62f, 0.74f)); // кирка глуше молотка
        }

#if UNITY_EDITOR
        public void SetupInEditor(BunkerProbe owner) => home = owner;
#endif
    }
}
