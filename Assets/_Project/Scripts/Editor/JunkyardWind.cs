using System.Collections.Generic;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ветер на Свалке: низкая пыль, соринки и перекати-поле (Visual/WindDrift.cs). Сетка клубка собирается здесь же из веток.
    /// Генератор Свалки вызывает это из DressJunkLook; для готовой сцены — Survival Life → Models → Dress Junkyard Wind.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Models/Dress Junkyard Wind")]
        public static void DressJunkyardWindInScene() => DressJunkyardScene("ветер, частей", DressJunkWind);

        private static int DressJunkWind(Transform environment)
        {
            Transform old = environment.Find("Wind");
            if (old)
                Object.DestroyImmediate(old.gameObject);
            Transform root = new GameObject("Wind").transform;
            root.SetParent(environment, false);
            var drift = root.gameObject.AddComponent<WindDrift>();
            Vector3 wind = drift.Wind;
            Material puff = EffectMaterial("M_FX_DustWisp", EffectTexture("T_FX_DustWisp", 512, DustWispAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));

            ParticleSystem Air(string name, Material material, float rate, int max, Vector3 box, float height)
            {
                ParticleSystem ps = ChildSystem(root, name);
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startSpeed = 0f;
                main.maxParticles = max;
                var emission = ps.emission;
                emission.rateOverTime = rate;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.position = new Vector3(0f, height, 0f);
                shape.scale = box;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return ps;
            }
            void Blow(ParticleSystem ps, float from, float to, float lift)
            {
                var velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(wind.x * from, wind.x * to);
                velocity.y = new ParticleSystem.MinMaxCurve(-lift * 0.3f, lift);
                velocity.z = new ParticleSystem.MinMaxCurve(wind.z * from, wind.z * to);
            }

            // Пыль стелется по земле длинными полосами вдоль ветра
            ParticleSystem dust = Air("Dust", puff, 6f, 48, new Vector3(38f, 0.3f, 38f), 0.4f);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(8f, 14f);
                main.startSizeY = new ParticleSystem.MinMaxCurve(4f, 7f);
                main.startSizeZ = 1f;
                float yaw = Mathf.Atan2(-wind.z, wind.x);
                main.startRotation = new ParticleSystem.MinMaxCurve(yaw - 0.15f, yaw + 0.15f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.72f, 0.50f, 0.24f), new Color(0.96f, 0.86f, 0.66f, 0.38f));
                Blow(dust, 0.45f, 0.95f, 0.05f);
                var color = dust.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(FadeInOut());
                var sheet = dust.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = 2;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                dust.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0.5f, 0f);
                dust.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            // Соринки летят быстрее и выше
            ParticleSystem motes = Air("Motes", chip, 9f, 60, new Vector3(34f, 2.2f, 34f), 1.3f);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.46f, 0.24f, 0.9f), new Color(0.93f, 0.80f, 0.52f, 0.9f));
                Blow(motes, 0.8f, 1.6f, 0.35f);
                var noise = motes.noise;
                noise.enabled = true;
                noise.strength = 0.9f;
                noise.frequency = 0.45f;
                var spin = motes.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
                var color = motes.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(FadeInOut());
            }
            drift.SetupInEditor(new[] { dust, motes }, TumbleweedMesh(), JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
                new Vector2(JunkHalfWidth - 1f, JunkHalfLength - 1f));
            return 3;
        }

        // Рваные пряди пыли вдоль ветра, края сходят на нет
        private static float DustWispAlpha(float x, float y)
        {
            // Четыре разных рисунка на одной картинке
            float seed = (x > 0f ? 40f : 0f) + (y > 0f ? 80f : 0f);
            x = (x > 0f ? x : x + 1f) * 2f - 1f;
            y = (y > 0f ? y : y + 1f) * 2f - 1f;
            float mask = Mathf.Clamp01(1f - x * x * 1.05f - y * y * 1.15f);
            float bend = Mathf.PerlinNoise(x * 1.3f + 9f + seed, 2.3f) * 0.42f;
            float broad = Mathf.PerlinNoise(x * 1.5f + 20f + seed, (y + bend) * 4.5f + 7f);
            float fine = Mathf.PerlinNoise(x * 3.4f + 50f + seed, (y + bend) * 12f + 31f);
            float wisps = Mathf.InverseLerp(0.40f, 0.74f, broad * 0.68f + fine * 0.32f);
            return Mathf.SmoothStep(0f, 1f, mask) * wisps;
        }

        private static Gradient FadeInOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Клубок сухих веток радиусом 0,45 м: дуги от корня к поверхности шара и мелкие веточки.</summary>
        private static Mesh TumbleweedMesh()
        {
            const string path = JunkLookFolder + "Tumbleweed.asset";
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3 Any() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized;
            var v = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var t = new List<int>();

            void Twig(Vector3 at, Vector3 heading, float length, float width, int segments, Color root, Color tip, int depth)
            {
                Vector3 swirl = Any();
                float step = length / segments;
                int start = v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float k = i / (float)segments, w = width * Mathf.Lerp(1f, 0.35f, k);
                    Vector3 a = Vector3.Cross(heading, Mathf.Abs(heading.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(heading, a);
                    for (int side = 0; side < 3; side++)
                    {
                        float angle = side * Mathf.PI * 2f / 3f;
                        Vector3 off = a * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                        v.Add(at + off * w);
                        normals.Add((off * 0.5f + at.normalized).normalized); // свет ложится на клубок, как на шар
                        colors.Add(Color.Lerp(root, tip, k));
                    }
                    if (i < segments)
                        for (int side = 0; side < 3; side++)
                        {
                            int p = start + i * 3 + side, q = start + i * 3 + (side + 1) % 3;
                            t.AddRange(new[] { p, p + 3, q, q, p + 3, q + 3 });
                        }
                    if (depth > 0 && i > 0 && i < segments && rng.NextDouble() < 0.75)
                        Twig(at, (heading + Any() * 0.9f).normalized, length * R(0.3f, 0.5f), width * 0.65f, 3, Color.Lerp(root, tip, k), tip, depth - 1);
                    at += heading * step;
                    heading = (heading + Vector3.Cross(swirl, heading) * 0.55f + Any() * 0.18f).normalized;
                    if (at.magnitude > 0.40f) // у поверхности ветка стелется вдоль шара
                        heading = (Vector3.ProjectOnPlane(heading, at.normalized) - at.normalized * 0.12f).normalized;
                }
            }

            for (int i = 0; i < 46; i++)
            {
                Vector3 d = Any();
                Twig(d * 0.05f + Any() * 0.06f, d, R(0.6f, 1.0f), R(0.016f, 0.024f), 7,
                    new Color(0.30f, 0.19f, 0.10f), Color.Lerp(new Color(0.50f, 0.34f, 0.17f), new Color(0.68f, 0.50f, 0.27f), (float)rng.NextDouble()), 1);
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool known = mesh;
            if (known) mesh.Clear();
            else mesh = new Mesh { name = "Tumbleweed" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, new Vector2[v.Count]);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            if (known) EditorUtility.SetDirty(mesh);
            else AssetDatabase.CreateAsset(mesh, path);
            Debug.Log("[Survival Life] Перекати-поле: " + t.Count / 3 + " треугольников.");
            return mesh;
        }
    }
}
