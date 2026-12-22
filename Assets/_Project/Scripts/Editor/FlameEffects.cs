using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Общие заготовки живого огня для всех эффектов (FX_Fire, FX_FlameShot, FX_Pyro, FX_FireWave, PyroCoal): языки, клубы огня и дым.
    /// Форму рисует FlameTongue.shader. Прозрачность частицы там — «сила» пламени: растёт — язык поднимается, падает — его съедает по краям.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FlameNoisePath = EffectsArtFolder + "/T_FX_FlameNoise.png";

        /// <summary>kind: 0 — язык, 1 — клуб огня, 2 — дым.</summary>
        private static Material FlameMaterial(string name, float kind)
        {
            string path = EffectsArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(EffectsArtFolder + "/FlameTongue.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Noise", GroundTexture(FlameNoisePath, false, TextureWrapMode.Repeat, 256));
            material.SetFloat("_Kind", kind);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Земля под огнём — та же OilSurface.shader, что у луж Нефтебазы: горящая лужа и след Молотова выглядят одинаково.</summary>
        private static void CreateFireGround()
        {
            const string path = "Assets/_Project/Resources/Effects/M_FireGround.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(OilFolder + "OilSurface.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
            material.SetFloat("_Shape", 1f);
            material.SetFloat("_Radius", 0f);
            EditorUtility.SetDirty(material);
        }

        /// <summary>Языки пламени: низ стоит на точке вылета, ширина и высота — отдельно.</summary>
        private static void Tongues(ParticleSystem ps, Vector2 width, Vector2 height, Vector2 life)
        {
            FlameStreams(ps, new Vector3(0f, 0.5f, 0f));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(width.x, width.y);
            main.startSizeY = new ParticleSystem.MinMaxCurve(height.x, height.y);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.85f)));
            Strength(ps, 0.25f, 0.55f);
        }

        /// <summary>Клубы огня: летят куда угодно, раздуваются в <paramref name="grow"/> раз и рвутся на клочья.</summary>
        private static void Fireballs(ParticleSystem ps, Vector2 life, Vector2 startSize, float grow)
        {
            FlameStreams(ps, Vector3.zero);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, grow));
            Strength(ps, 0.06f, 0.35f);
        }

        /// <summary>Дым: рваные клубы, которые расползаются и тают.</summary>
        private static void Smoke(ParticleSystem ps, Vector2 life, Vector2 startSize, Color dark, Color light)
        {
            FlameStreams(ps, Vector3.zero);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
            main.gravityModifier = -0.05f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.1f));
            Strength(ps, 0.18f, 0.3f);
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        }

        /// <summary>Разгорается к доле жизни <paramref name="full"/>, после <paramref name="hold"/> его съедает до нуля.</summary>
        private static void Strength(ParticleSystem ps, float full, float hold)
        {
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.3f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void FlameStreams(ParticleSystem ps, Vector3 pivot)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.pivot = pivot;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX,
            });
        }
    }
}
