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
        public const string ExplosionPath = "Effects/FX_Explosion";
        public const string FlameShotPath = "Effects/FX_FlameShot";
        public const string AcidSplashPath = "Effects/FX_AcidSplash";
        public const string AcidDripPath = "Effects/FX_AcidDrip";
        public const string AcidGeyserPath = "Effects/FX_AcidGeyser";
        public const string AcidGlobPath = "Effects/AcidGlob";
        public const string DeathPath = "Effects/FX_Death";
        public const string StompPath = "Effects/FX_Stomp";
        private const float ExplosionBaseRadius = 4.5f;

        private static readonly Dictionary<string, EffectBurst> instances = new Dictionary<string, EffectBurst>();
        private static readonly HashSet<string> missing = new HashSet<string>();

        /// <summary>Показан эффект: (путь, где, размер, по чему попали — только у Impact). На это подписан звук.</summary>
        public static event System.Action<string, Vector3, float, Collider> Played;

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
            Played?.Invoke(ImpactPath, point, 1f, surface);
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

        /// <summary>
        /// Взрыв: вспышка, огненный шар, ударная волна по земле, дым, искры, обломки, пятно гари, свет.
        /// Размер — по радиусу урона. false — эффекта нет (не создан), вызывающий покажет старую вспышку-шар.
        /// </summary>
        public static bool Explosion(Vector3 center, float radius)
        {
            Played?.Invoke(ExplosionPath, center, radius, null);
            EffectBurst burst = Get(ExplosionPath);
            if (burst == null)
            {
                return false;
            }
            burst.Fire(center, Quaternion.identity, Mathf.Max(0.3f, radius / ExplosionBaseRadius));
            return true;
        }

        /// <summary>Удар по земле: кольцо пыли от центра к краю зоны и комья земли. Размер — по радиусу удара.</summary>
        public static void Stomp(Vector3 center, float radius)
        {
            Played?.Invoke(StompPath, center, radius, null);
            EffectBurst burst = Get(StompPath);
            if (burst != null)
            {
                burst.Fire(new Vector3(center.x, 0.6f, center.z), Quaternion.identity, Mathf.Max(0.3f, radius / 5f));
            }
        }

        /// <summary>
        /// Струя огнемёта от ствола до цели: языки пламени, клубы огня, искры, дымок, свет у ствола.
        /// Вызывать на каждый «выстрел» (раз в 0.1–0.2 с) — струя выходит сплошной.
        /// false — эффекта нет (не создан), вызывающий покажет свою старую линию.
        /// </summary>
        public static bool FlameShot(Vector3 from, Vector3 to)
        {
            Played?.Invoke(FlameShotPath, from, 1f, null);
            EffectBurst burst = Get(FlameShotPath);
            if (burst == null)
            {
                return false;
            }
            burst.FireAt(from, to);
            return true;
        }

        /// <summary>
        /// Шлепок кислоты: зелёные брызги во все стороны, клякса на земле, облачко пара.
        /// <paramref name="radius"/> — размер лужи (плевок — около 0.6).
        /// </summary>
        public static void AcidSplash(Vector3 point, float radius)
        {
            Played?.Invoke(AcidSplashPath, point, radius, null);
            EffectBurst burst = Get(AcidSplashPath);
            if (burst != null)
            {
                burst.Fire(point, Quaternion.identity, Mathf.Clamp(radius, 0.4f, 3f));
            }
        }

        /// <summary>Выброс гейзера: столб кислоты, сгустки, пар. Длится около двух секунд и убирает себя сам.</summary>
        public static void AcidGeyser(Vector3 point)
        {
            Played?.Invoke(AcidGeyserPath, point, 1f, null);
            var prefab = Resources.Load<GameObject>(AcidGeyserPath);
            if (prefab != null)
            {
                Object.Destroy(Object.Instantiate(prefab, new Vector3(point.x, 0.12f, point.z), Quaternion.identity), 4f);
            }
        }

        /// <summary>Капля из летящего плевка: зелёный след и падающие капли. Звать часто (раз в 0.04 с).</summary>
        public static void AcidDrip(Vector3 point)
        {
            EffectBurst burst = Get(AcidDripPath);
            if (burst != null)
            {
                burst.Fire(point, Quaternion.identity);
            }
        }

        /// <summary>
        /// Смерть: фонтан крови вверх, облачко брызг, ошмётки и лужа, которая растекается под телом и через
        /// ~10 с тает. <paramref name="scale"/> — размер тела (1 — обычный зомби), <paramref name="blood"/> —
        /// цвет крови (null — красная).
        /// </summary>
        public static void Death(Vector3 position, float scale, Color? blood = null)
        {
            Played?.Invoke(DeathPath, position, scale, null);
            EffectBurst burst = Get(DeathPath);
            if (burst != null)
            {
                burst.Fire(new Vector3(position.x, Mathf.Max(0.3f, position.y), position.z), Quaternion.identity,
                    Mathf.Clamp(scale, 0.5f, 2.5f), blood);
            }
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
