using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Молнии «Разряда»: ломаные линии, которые дрожат и гаснут за долю секунды, и одна общая вспышка света.
    /// Рисуются после рук (порядок 500): молния с дула держится за кончик ствола, пока гаснет.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class ArcBolts : MonoBehaviour
    {
        public const string MaterialPath = "Effects/ArcBolt";
        private const int Lines = 16;
        private const int Points = 12;
        private const string TipName = "Prong"; // точки на модели, откуда бьёт молния (ставит ArsenalMenu)
        private const float Life = 0.24f;
        private const float Jitter = 0.035f; // как часто линия ломается заново

        private sealed class Bolt
        {
            public LineRenderer Core, Glow;
            public Transform Root; // кончик ствола; null — молния висит в мире
            public Vector3 From, To, Ahead; // в осях Root, если он есть
            public readonly Vector3[] Path = new Vector3[Points];
            public bool Rooted;
            public float Size, Until, NextJitter;
        }

        private readonly Bolt[] bolts = new Bolt[Lines];
        private readonly Vector3[] path = new Vector3[Points];
        private Light flash;
        private float power;
        private int last;
        private AnimationCurve fromTip, between;
        private readonly System.Collections.Generic.List<Transform> tips = new System.Collections.Generic.List<Transform>();
        private Transform tipsOf;

        private void Awake()
        {
            var material = Resources.Load<Material>(MaterialPath);
            // С усика — нитка, дальше плавно шире и снова в точку. Между врагами тонкая с обоих концов
            fromTip = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.35f, 0.85f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0f));
            between = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.2f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.25f));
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
            line.numCornerVertices = 4;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        public void Strike(Vector3 from, Vector3 to, float size)
        {
            Launch(null, from, to, (to - from) * 0.5f, size, between);
        }

        /// <summary>Молния с кончика ствола: выходит вдоль ствола, потом уходит к <paramref name="way"/> и движется вместе с ним.</summary>
        public void StrikeFrom(Transform tip, Vector3 way, float size)
        {
            Vector3 local = tip.InverseTransformVector(way);
            Launch(tip, Vector3.zero, local, Vector3.forward * (local.magnitude * 0.5f), size, fromTip);
        }

        /// <summary>Кончики на стволе: усики «Разряда», жерла «Гвоздя». Нет отмеченных — само дуло.</summary>
        public Transform Tip(Transform muzzle)
        {
            if (tipsOf != muzzle)
            {
                tipsOf = muzzle;
                tips.Clear();
                foreach (Transform child in muzzle.parent)
                {
                    if (child.name == TipName)
                    {
                        tips.Add(child);
                    }
                }
            }
            return tips.Count > 0 ? tips[Random.Range(0, tips.Count)] : muzzle;
        }

        private void Launch(Transform root, Vector3 from, Vector3 to, Vector3 ahead, float size, AnimationCurve shape)
        {
            last = (last + 1) % Lines;
            Bolt bolt = bolts[last];
            bolt.Root = root;
            bolt.Rooted = root != null;
            bolt.Ahead = ahead;
            bolt.Core.widthCurve = bolt.Glow.widthCurve = shape;
            bolt.From = from;
            bolt.To = to;
            bolt.Size = size;
            bolt.Until = Time.time + Life * Random.Range(0.75f, 1.1f);
            bolt.NextJitter = 0f;
            bolt.Core.enabled = bolt.Glow.enabled = true;
            Break(bolt);
            Place(bolt);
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
                if (left <= 0f || (bolt.Rooted && (bolt.Root == null || !bolt.Root.gameObject.activeInHierarchy))) // ствол убрали
                {
                    bolt.Core.enabled = bolt.Glow.enabled = false;
                    continue;
                }
                if (Time.time >= bolt.NextJitter)
                {
                    Break(bolt);
                }
                Place(bolt);
                float thin = Mathf.Clamp01(left * 2f) * bolt.Size;
                bolt.Core.widthMultiplier = 0.085f * thin;
                bolt.Glow.widthMultiplier = 0.34f * thin;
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
            Vector3 middle = bolt.From + bolt.Ahead;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                Vector3 smooth = Vector3.Lerp(Vector3.Lerp(bolt.From, middle, t), Vector3.Lerp(middle, bolt.To, t), t);
                float loose = bolt.Rooted ? Mathf.Clamp01(t * 2.2f - 0.1f) * (1f - 0.4f * t) : Mathf.Sin(t * Mathf.PI); // у самого усика не мечется
                bolt.Path[i] = smooth + Random.insideUnitSphere * (wild * loose);
            }
        }

        private void Place(Bolt bolt)
        {
            for (int i = 0; i < Points; i++)
            {
                path[i] = bolt.Rooted ? bolt.Root.TransformPoint(bolt.Path[i]) : bolt.Path[i];
            }
            bolt.Core.SetPositions(path);
            // Свечение широкое: на острых изломах лента торчала бы углами, поэтому оно идёт по сглаженному пути
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 before = path[0];
                for (int i = 1; i < Points - 1; i++)
                {
                    Vector3 here = path[i];
                    path[i] = before * 0.25f + here * 0.5f + path[i + 1] * 0.25f;
                    before = here;
                }
            }
            bolt.Glow.SetPositions(path);
        }
    }
}
