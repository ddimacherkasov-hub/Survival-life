using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Молнии «Разряда»: ломаные линии, которые дрожат и гаснут за долю секунды, и одна общая вспышка света.</summary>
    public class ArcBolts : MonoBehaviour
    {
        public const string MaterialPath = "Effects/ArcBolt";
        private const int Lines = 16;
        private const int Points = 9;
        private const float Life = 0.24f;
        private const float Jitter = 0.035f; // как часто линия ломается заново

        private sealed class Bolt
        {
            public LineRenderer Core, Glow;
            public Vector3 From, To;
            public float Size, Until, NextJitter;
        }

        private readonly Bolt[] bolts = new Bolt[Lines];
        private readonly Vector3[] path = new Vector3[Points];
        private Light flash;
        private float power;
        private int last;

        private void Awake()
        {
            var material = Resources.Load<Material>(MaterialPath);
            for (int i = 0; i < Lines; i++)
            {
                bolts[i] = new Bolt { Glow = Line(material, new Color(0.1f, 0.42f, 1f, 0.75f)), Core = Line(material, new Color(0.62f, 0.9f, 1f, 1f)) };
            }
            flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(0.45f, 0.75f, 1f);
            flash.range = 7f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
        }

        private LineRenderer Line(Material material, Color color)
        {
            var line = new GameObject("Bolt").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = material;
            line.positionCount = Points;
            line.startColor = line.endColor = color;
            line.numCornerVertices = 1;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        public void Strike(Vector3 from, Vector3 to, float size)
        {
            last = (last + 1) % Lines;
            Bolt bolt = bolts[last];
            bolt.From = from;
            bolt.To = to;
            bolt.Size = size;
            bolt.Until = Time.time + Life * Random.Range(0.75f, 1.1f);
            bolt.NextJitter = 0f;
            bolt.Core.enabled = bolt.Glow.enabled = true;
            Break(bolt);
        }

        public void Flash(Vector3 at, float strength)
        {
            flash.transform.position = at + Vector3.up * 0.4f;
            power = strength;
            flash.enabled = true;
        }

        private void LateUpdate()
        {
            foreach (Bolt bolt in bolts)
            {
                if (!bolt.Core.enabled)
                {
                    continue;
                }
                float left = (bolt.Until - Time.time) / Life;
                if (left <= 0f)
                {
                    bolt.Core.enabled = bolt.Glow.enabled = false;
                    continue;
                }
                if (Time.time >= bolt.NextJitter)
                {
                    Break(bolt);
                }
                float thin = Mathf.Clamp01(left * 2f) * bolt.Size;
                bolt.Core.widthMultiplier = 0.05f * thin;
                bolt.Glow.widthMultiplier = 0.3f * thin;
            }
            if (flash.enabled)
            {
                power = Mathf.MoveTowards(power, 0f, Time.deltaTime * 9f);
                flash.intensity = power * 3f;
                flash.enabled = power > 0f;
            }
        }

        private void Break(Bolt bolt)
        {
            bolt.NextJitter = Time.time + Jitter;
            Vector3 way = bolt.To - bolt.From;
            float wild = Mathf.Min(0.34f, way.magnitude * 0.13f);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                path[i] = bolt.From + way * t + Random.insideUnitSphere * (wild * Mathf.Sin(t * Mathf.PI));
            }
            bolt.Core.SetPositions(path);
            bolt.Glow.SetPositions(path);
        }
    }
}
