using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Общие многоразовые эффекты из Resources (одна копия на сцену): попадание пули в стену/ящик и т. п.
    /// Нужны, когда у стреляющего нет своего префаба: пули героя, пули рейдеров, турели.
    /// Нет префаба в Resources (не создан меню Survival Life → Effects) — просто ничего не показывает.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class EffectPool
    {
        public const string ImpactPath = "Effects/FX_Impact";

        private static readonly Dictionary<string, EffectBurst> instances = new Dictionary<string, EffectBurst>();
        private static readonly HashSet<string> missing = new HashSet<string>();

        public static EffectBurst Get(string resourcePath)
        {
            if (instances.TryGetValue(resourcePath, out EffectBurst burst) && burst != null)
            {
                return burst; // копия живёт до смены сцены, потом создаётся заново
            }
            if (missing.Contains(resourcePath))
            {
                return null;
            }
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                missing.Add(resourcePath);
                return null;
            }
            GameObject go = Object.Instantiate(prefab);
            go.name = prefab.name + " (pool)";
            burst = go.GetComponent<EffectBurst>();
            instances[resourcePath] = burst;
            return burst;
        }

        /// <summary>Пуля попала в стену, ящик, бочку: искры, пыль и крошки цвета поверхности.</summary>
        public static void Impact(Vector3 point, Vector3 normal, Collider surface)
        {
            EffectBurst burst = Get(ImpactPath);
            if (burst == null)
            {
                return;
            }
            if (normal.sqrMagnitude < 0.001f)
            {
                normal = Vector3.up;
            }
            burst.Fire(point + normal * 0.03f, Quaternion.LookRotation(normal), 1f, SurfaceColor(surface));
        }

        private static Color SurfaceColor(Collider surface)
        {
            Renderer renderer = null;
            if (surface != null && !surface.TryGetComponent(out renderer))
            {
                renderer = surface.GetComponentInParent<Renderer>();
            }
            Material material = renderer != null ? renderer.sharedMaterial : null;
            if (material != null && material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }
            return new Color(0.55f, 0.52f, 0.48f);
        }
    }
}
