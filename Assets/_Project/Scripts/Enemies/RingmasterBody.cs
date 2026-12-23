using System.Collections.Generic;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Тело Конферансье и его двойников — только вид, на урон и время атак не влияет: кончик палочки (откуда летят коробки),
    /// его свечение и след, появление на сцене «из ничего» и призрак, который схлопывается там, откуда босс прыгнул.
    /// Нет модели — ничего нет, босс работает на кубиках.
    /// </summary>
    public class RingmasterBody : MonoBehaviour
    {
        /// <summary>Как уходит со сцены: уже взмахнул палочкой, второпях (герой подошёл) или ударив палочкой.</summary>
        public enum Exit { Vanished, Hurry, Strike }

        // Кончик палочки в позе покоя: x вправо, y вверх, z вперёд, единицы модели
        private static readonly Vector3 TipRest = new Vector3(0.658f, 0.606f, 0.57f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private const float GrowTime = 0.22f;
        private const float AppearRate = 1.2f;
        private const float AfterRelease = 1f;   // дальше жест идёт в темпе клипа, как бы коротко он ни начался
        private const float TrailTail = 0.3f;
        private const float TrailTime = 0.15f; // сколько живёт точка следа
        private const int TrailSteps = 5;       // точек следа на кадр: дуга гладкая и на 30 кадрах
        private const float DeathFade = 3f;
        private const float GhostSpin = 540f;

        private CharacterVisual visual;
        private Animator animator;
        private Transform model;
        private Transform wand;
        private Vector3 tipLocal;
        private Vector3 fullScale;
        private Renderer[] skins;
        private Material material;
        private Color glow;
        private LineRenderer trail;
        private readonly List<Vector3> trailPoints = new List<Vector3>(); // от старых к новым
        private readonly List<float> trailTimes = new List<float>();
        private float trailUntil;
        private Vector3 tipBefore;
        private Vector3 tipLast;
        private int tipsKnown;
        private string gesture;
        private float gestureStart;
        private float gestureRelease = -1f;
        private float grownAt;
        private float flash;
        private float diedAt = -1f;

        private Transform ghost;
        private Animator ghostAnimator;
        private Quaternion ghostTurn;
        private float ghostStart;
        private float ghostShrinkAt;
        private float ghostEnd;

        /// <summary>Светящийся кончик палочки: отсюда летят коробки.</summary>
        public Vector3 WandTip => wand.TransformPoint(tipLocal);

        /// <summary>Звать сразу после появления модели, пока она стоит в позе покоя: кончик привязывается к палочке.</summary>
        public static RingmasterBody Attach(CharacterVisual visual, Material trailMaterial)
        {
            if (visual == null || visual.Animator == null || visual.Model == null)
            {
                return null;
            }
            if (visual.TryGetComponent(out RingmasterBody existing))
            {
                return existing;
            }
            Transform wandBone = Find(visual.Model, "Wand");
            if (wandBone == null)
            {
                return null;
            }
            var body = visual.gameObject.AddComponent<RingmasterBody>();
            body.visual = visual;
            body.animator = visual.Animator;
            body.model = visual.Model;
            body.wand = wandBone;
            body.fullScale = visual.Model.localScale;
            body.tipLocal = wandBone.InverseTransformPoint(visual.Model.TransformPoint(TipRest));
            body.skins = visual.Model.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in body.skins)
            {
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionId))
                {
                    body.material = r.material; // своя копия: разгорается только эта
                    body.glow = body.material.GetColor(EmissionId);
                    break;
                }
            }
            body.AddTrail(trailMaterial);
            return body;
        }

        private void AddTrail(Material trailMaterial)
        {
            if (trailMaterial == null)
            {
                return;
            }
            var go = new GameObject("WandTrail");
            go.transform.SetParent(transform, false);
            trail = go.AddComponent<LineRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.useWorldSpace = true;
            trail.positionCount = 0;
            trail.widthCurve = AnimationCurve.Linear(0f, 0f, 1f, 0.34f); // у кончика широкий, хвост сходит на нет
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        /// <summary>Настоящий выше двойников: растёт только вид, коллайдер прежний.</summary>
        public void Grow(float times)
        {
            fullScale *= times;
            model.localScale = fullScale;
        }

        /// <summary>Двойник: тени нет.</summary>
        public void CastNoShadows()
        {
            foreach (Renderer r in skins)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Жест палочкой: пик движения и вспышка кончика — через <paramref name="windup"/> секунд.</summary>
        public void Perform(string action, float windup)
        {
            if (diedAt >= 0f)
            {
                return;
            }
            windup = Mathf.Max(0.12f, windup);
            visual.Action(action, windup);
            gesture = action;
            gestureStart = Time.time;
            gestureRelease = Time.time + windup;
            trailUntil = gestureRelease + TrailTail;
        }

        /// <summary>Возник на сцене: вырастает из пола и раскланивается. delay — пока на этом месте схлопывается призрак.</summary>
        public void Appear(float delay = 0f)
        {
            if (diedAt >= 0f)
            {
                return;
            }
            gestureRelease = -1f;
            flash = 1f;
            grownAt = Time.time + delay + GrowTime;
            model.localScale = Vector3.zero;
            visual.ActionRate("Appear", 1f / AppearRate);
            animator.Play("Appear", 0, 0f); // сразу, без перехода: на старом месте остался призрак
            if (trail != null)
            {
                trail.positionCount = 0;
                trailPoints.Clear();
                trailTimes.Clear();
            }
            trailUntil = 0f;
            tipsKnown = 0;
        }

        /// <summary>Повернуться к герою сразу, а не доворачиваться на глазах.</summary>
        public void LookAt(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(d);
            }
        }

        /// <summary>Перед прыжком: на старом месте остаётся копия без коллайдеров, доигрывает жест и схлопывается.</summary>
        /// <returns>Сколько секунд призрак ещё стоит.</returns>
        public float LeaveGhost(Exit exit)
        {
            if (diedAt >= 0f)
            {
                return 0f;
            }
            if (ghost == null)
            {
                BuildGhost();
            }
            ghost.SetPositionAndRotation(model.position, model.rotation);
            ghost.localScale = Vector3.Scale(fullScale, transform.lossyScale);
            ghostTurn = model.rotation;
            ghost.gameObject.SetActive(true);
            ghostStart = Time.time;
            switch (exit)
            {
                case Exit.Vanished:
                    PlayGhost("Vanish", 1f, 1f, 0f, 0.26f);
                    break;
                case Exit.Strike:
                    PlayGhost("Strike", 1f, 1.1f, 0.26f, 0.52f);
                    break;
                default:
                    PlayGhost("Vanish", 0.55f, 2.2f, 0.16f, 0.42f);
                    break;
            }
            return ghostEnd - ghostStart;
        }

        private void PlayGhost(string clip, float from, float rate, float shrinkAfter, float length)
        {
            ghostShrinkAt = ghostStart + shrinkAfter;
            ghostEnd = ghostStart + length;
            ghostAnimator.SetFloat(clip + "Rate", rate);
            ghostAnimator.PlayInFixedTime(clip, 0, from);
        }

        private void BuildGhost()
        {
            GameObject copy = Instantiate(model.gameObject);
            copy.name = "RingmasterGhost";
            ghost = copy.transform;
            ghostAnimator = copy.GetComponentInChildren<Animator>();
            foreach (Renderer r in copy.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.SetPropertyBlock(null); // босса могли ранить в этот миг — призрак не мигает
                if (material != null)
                {
                    r.sharedMaterials = new[] { material }; // без красного силуэта «враг за стеной»
                }
            }
        }

        public void Die()
        {
            if (diedAt < 0f)
            {
                diedAt = Time.time;
                gestureRelease = -1f;
                trailUntil = 0f;
                model.localScale = fullScale;
            }
        }

        private void Update()
        {
            float now = Time.time;
            if (gestureRelease > 0f && now >= gestureRelease)
            {
                gestureRelease = -1f;
                flash = 1f;
                visual.ActionRate(gesture, AfterRelease);
            }
            if (diedAt < 0f && model.localScale != fullScale)
            {
                float k = 1f - Mathf.Clamp01((grownAt - now) / GrowTime);
                float back = 1f + 1.9f * Mathf.Pow(k - 1f, 3f) + 0.9f * Mathf.Pow(k - 1f, 2f); // чуть больше, чем надо, и обратно
                float wide = k >= 1f ? 1f : Mathf.Max(0.02f, back);
                model.localScale = k >= 1f ? fullScale : k <= 0f ? Vector3.zero
                    : Vector3.Scale(fullScale, new Vector3(wide, Mathf.Max(0.02f, Mathf.Sqrt(k)), wide));
            }
            UpdateGhost(now);
        }

        private void UpdateGhost(float now)
        {
            if (ghost == null || !ghost.gameObject.activeSelf)
            {
                return;
            }
            if (now >= ghostEnd)
            {
                ghost.gameObject.SetActive(false);
                return;
            }
            float k = Mathf.Clamp01((now - ghostShrinkAt) / (ghostEnd - ghostShrinkAt));
            Vector3 full = Vector3.Scale(fullScale, transform.lossyScale);
            float thin = 1f - k * k;
            ghost.localScale = new Vector3(full.x * thin, full.y * (1f + 0.25f * Mathf.Sin(k * Mathf.PI)) * (1f - k * k * k), full.z * thin);
            ghost.rotation = Quaternion.Euler(0f, GhostSpin * k * k, 0f) * ghostTurn;
        }

        // После анимации: свечение глаз и кончика палочки
        private void LateUpdate()
        {
            DrawTrail();
            if (material == null)
            {
                return;
            }
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 2.5f);
            float charge = gestureRelease > 0f
                ? Mathf.Clamp01((Time.time - gestureStart) / (gestureRelease - gestureStart)) : 0f;
            float life = diedAt < 0f ? 1f : 1f - Mathf.Clamp01((Time.time - diedAt) / DeathFade);
            float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 3.4f);
            material.SetColor(EmissionId, glow * ((pulse + charge * charge * 1.2f + flash * 1.6f) * life));
        }

        /// <summary>След кончика: между кадрами — кривая, а не прямые отрезки.</summary>
        private void DrawTrail()
        {
            if (trail == null)
            {
                return;
            }
            float now = Time.time;
            if (now < trailUntil)
            {
                Vector3 tip = WandTip;
                if (tipsKnown == 0)
                {
                    tipLast = tip;
                }
                Vector3 to = tip - tipLast;
                Vector3 from = tipsKnown > 1 ? (tip - tipBefore) * 0.5f : to;
                for (int i = 1; i <= TrailSteps; i++)
                {
                    float t = (float)i / TrailSteps;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    trailPoints.Add(tipLast * (2f * t3 - 3f * t2 + 1f) + from * (t3 - 2f * t2 + t) +
                                    tip * (3f * t2 - 2f * t3) + to * (t3 - t2));
                    trailTimes.Add(now - Time.deltaTime * (1f - t));
                }
                tipBefore = tipLast;
                tipLast = tip;
                tipsKnown++;
            }
            else
            {
                tipsKnown = 0;
            }

            int old = 0;
            while (old < trailTimes.Count && trailTimes[old] < now - TrailTime)
            {
                old++;
            }
            trailTimes.RemoveRange(0, old);
            trailPoints.RemoveRange(0, old);
            trail.positionCount = trailPoints.Count;
            for (int i = 0; i < trailPoints.Count; i++)
            {
                trail.SetPosition(i, trailPoints[i]);
            }
        }

        private static Transform Find(Transform root, string boneName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == boneName)
                {
                    return t;
                }
            }
            return null;
        }

        private void OnDestroy()
        {
            if (ghost != null)
            {
                Destroy(ghost.gameObject);
            }
            if (material != null)
            {
                Destroy(material);
            }
        }
    }
}
