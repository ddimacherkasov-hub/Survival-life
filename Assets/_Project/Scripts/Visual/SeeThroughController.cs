using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Combat;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Просвет и силуэты (изометрия: стены закрывают героя и то, что рядом):
    /// • на базе действует круговой просвет, в рейде его можно временно включить левым Alt;
    /// • герой за стеной — синий силуэт поверх стены;
    /// • враг, которого герой видит (между ними ничего), а камере его закрывает стена, — красный силуэт.
    ///   Враг за стеной и для героя — без силуэта (честно: герой его тоже не видит).
    ///   Поверх самих персонажей силуэт не рисуется: видимых рядом с героем помечает SilhouetteMark.shader.
    /// Персонажи помечены битом 9 слоя рендера — просвет их не режет.
    /// Ставится сам на каждую сцену, где есть герой (тег Player).
    /// </summary>
    public class SeeThroughController : MonoBehaviour
    {
        private const uint SkipBit = 1u << 9;
        private const float GiantHeight = 3.2f; // выше — босс-великан: свои руки и ноги дальше друг от друга, чем у зомби
        private const float GiantBias = 3.5f;
        private const int TransparentQueue = 2900;

        [Tooltip("Радиус просвета вокруг героя, м")]
        [SerializeField] private float radius = 3.8f;
        [Tooltip("Дальше этого силуэты врагов не рисуются, м")]
        [SerializeField] private float silhouetteRange = 26f;
        [SerializeField] private Color heroColor = new Color(0.35f, 0.65f, 1f, 0.55f);
        [SerializeField] private Color enemyColor = new Color(1f, 0.22f, 0.15f, 0.6f);
        [SerializeField] private float scanInterval = 0.25f;

        private class Entry
        {
            public Renderer[] Renderers;
            public bool Silhouette;
            public bool Marked;
            public Material Material;
        }

        // Не readonly: после перезагрузки скриптов прямо в Play поля сбрасываются — создаём заново (EnsureState)
        private Dictionary<Health, Entry> enemies = new Dictionary<Health, Entry>();
        private List<Health> stale = new List<Health>();
        private Transform hero;
        private Collider heroCollider;
        private Entry heroEntry;
        private Health heroHealth;
        private Material heroMaterial;
        private Material enemyMaterial;
        private Material giantMaterial;
        private Material markMaterial;
        private Dictionary<float, Material> ownMaterials;
        private bool heroSilhouette;
        private bool inRaid;
        private int positionId;
        private float nextScan;
        private float nextHeroRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate();

        private static void TryCreate()
        {
            if (FindAnyObjectByType<SeeThroughController>() != null || GameObject.FindWithTag("Player") == null)
            {
                return; // меню или уже есть
            }
            new GameObject("SeeThrough").AddComponent<SeeThroughController>();
        }

        private void Awake()
        {
            positionId = Shader.PropertyToID("_SeeThroughPos");
            var shader = Resources.Load<Shader>("Shaders/Silhouette");
            if (shader != null)
            {
                heroMaterial = new Material(shader) { name = "Silhouette_Hero" };
                heroMaterial.SetColor("_SilhouetteColor", heroColor);
                enemyMaterial = new Material(shader) { name = "Silhouette_Enemy" };
                enemyMaterial.SetColor("_SilhouetteColor", enemyColor);
                giantMaterial = new Material(enemyMaterial) { name = "Silhouette_Giant" };
                giantMaterial.SetFloat("_Bias", GiantBias);
            }
            var mark = Resources.Load<Shader>("Shaders/SilhouetteMark");
            if (mark != null)
            {
                markMaterial = new Material(mark) { name = "Silhouette_Mark" };
            }
        }

        private void OnDisable() => Shader.SetGlobalVector(positionId, Vector4.zero);

        private void OnDestroy()
        {
            Shader.SetGlobalVector(positionId, Vector4.zero);
            if (heroMaterial != null)
            {
                Destroy(heroMaterial);
            }
            if (enemyMaterial != null)
            {
                Destroy(enemyMaterial);
            }
            if (giantMaterial != null)
            {
                Destroy(giantMaterial);
            }
            if (markMaterial != null)
            {
                Destroy(markMaterial);
            }
            if (ownMaterials != null)
            {
                foreach (Material material in ownMaterials.Values)
                {
                    Destroy(material);
                }
            }
        }

        private void LateUpdate()
        {
            EnsureState();
            if ((hero == null || heroEntry == null) && !FindHero())
            {
                Shader.SetGlobalVector(positionId, Vector4.zero);
                return;
            }
            Vector3 center = heroCollider != null ? heroCollider.bounds.center : hero.position + Vector3.up;
            // Погибший лежит на земле: силуэт красил бы всё, что чуть ушло в неё. Вместо силуэта — прозрачные стены
            bool fallen = heroHealth != null && !heroHealth.IsAlive;
            bool cutaway = !inRaid || !heroSilhouette || fallen || KeyBindings.IsHeld(KeyBindings.SeeThrough);
            Shader.SetGlobalVector(positionId, new Vector4(center.x, center.y, center.z, cutaway ? radius : 0f));

            // Оружие в руках меняется — новые части героя тоже помечаем
            if (fallen)
            {
                SetSilhouette(heroEntry, false, heroMaterial);
            }
            else if (Time.unscaledTime >= nextHeroRefresh)
            {
                nextHeroRefresh = Time.unscaledTime + 1f;
                Refresh(heroEntry, hero.gameObject, heroMaterial, true);
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + scanInterval;
                ScanEnemies(center);
            }
        }

        /// <summary>После перезагрузки скриптов в Play: словари и записи пропадают, а ссылка на героя остаётся.</summary>
        private void EnsureState()
        {
            if (enemies == null)
            {
                enemies = new Dictionary<Health, Entry>();
            }
            if (stale == null)
            {
                stale = new List<Health>();
            }
            if (positionId == 0)
            {
                positionId = Shader.PropertyToID("_SeeThroughPos");
            }
        }

        private bool FindHero()
        {
            GameObject go = GameObject.FindWithTag("Player");
            if (go == null)
            {
                return false;
            }
            hero = go.transform;
            heroCollider = go.GetComponent<Collider>();
            heroHealth = go.GetComponent<Health>();
            inRaid = go.TryGetComponent<PlayerShooter>(out _);
            // Only the Studio hero material writes the visible-player stencil bit.
            var body = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (heroMaterial && body && body.sharedMaterial && body.sharedMaterial.HasProperty("_HeroMask")
                && body.sharedMaterial.GetFloat("_HeroMask") > 0f)
            {
                var shader = Resources.Load<Shader>("Shaders/RaidSilhouette");
                if (shader && shader.isSupported)
                {
                    heroMaterial.shader = shader;
                    heroMaterial.SetColor("_SilhouetteColor", heroColor);
                    heroSilhouette = true;
                }
            }
            heroEntry = new Entry();
            Refresh(heroEntry, go, heroMaterial, true);
            return true;
        }

        private void ScanEnemies(Vector3 eye)
        {
            float rangeSqr = silhouetteRange * silhouetteRange;
            foreach (Health health in FindObjectsByType<Health>())
            {
                if (health == null || health == heroHealth)
                {
                    continue;
                }
                // Свои (жители, бойцы) силуэта не имеют, но и красное поверх них рисовать нельзя
                bool enemy = health.Team == Team.Enemy;
                if (!enemy && !health.TryGetComponent(out CharacterVisual _))
                {
                    continue;
                }
                Vector3 target = TargetPoint(health);
                bool near = (target - eye).sqrMagnitude <= rangeSqr * 1.4f;
                if (!near)
                {
                    if (enemies.TryGetValue(health, out Entry far))
                    {
                        SetSilhouette(far, false);
                        SetMark(far, false);
                    }
                    continue;
                }
                if (!enemies.TryGetValue(health, out Entry entry))
                {
                    bool giant = health.TryGetComponent(out Collider body) && body.bounds.size.y > GiantHeight;
                    entry = new Entry { Material = !enemy ? null : giant ? giantMaterial : enemyMaterial };
                    if (enemy && enemyMaterial != null && health.TryGetComponent(out CharacterVisual visual) && visual.Skin != null &&
                        visual.Skin.silhouetteBias > 0f)
                    {
                        entry.Material = OwnMaterial(visual.Skin.silhouetteBias);
                    }
                    enemies.Add(health, entry);
                    Refresh(entry, health.gameObject, entry.Material, false);
                }
                SetMark(entry, true);
                // Орда за забором базы (её ведут рукой) видна поверх досок — красными были бы одни ноги
                bool beyondFence = health.TryGetComponent(out Enemies.ZombieAI zombie) && zombie.IsLed;
                bool visible = enemy && !beyondFence && health.IsAlive && (target - eye).sqrMagnitude <= rangeSqr && HeroSees(eye, target, health);
                SetSilhouette(entry, visible);
            }

            // Убитые и исчезнувшие — без силуэта
            stale.Clear();
            foreach (KeyValuePair<Health, Entry> pair in enemies)
            {
                if (pair.Key == null)
                {
                    stale.Add(pair.Key);
                }
                else if (!pair.Key.IsAlive)
                {
                    SetSilhouette(pair.Value, false);
                }
            }
            foreach (Health dead in stale)
            {
                enemies.Remove(dead);
            }
        }

        /// <summary>Силуэт со своим запасом (CharacterSkin.silhouetteBias): один материал на запас.</summary>
        private Material OwnMaterial(float bias)
        {
            ownMaterials ??= new Dictionary<float, Material>();
            if (!ownMaterials.TryGetValue(bias, out Material material) || material == null)
            {
                material = new Material(enemyMaterial) { name = "Silhouette_Own" };
                material.SetFloat("_Bias", bias);
                ownMaterials[bias] = material;
            }
            return material;
        }

        private static Vector3 TargetPoint(Health target)
        {
            var col = target.GetComponent<Collider>();
            return col != null ? col.bounds.center : target.transform.position + Vector3.up;
        }

        /// <summary>Видит ли герой врага: луч без преград (как у автоприцела) и не через карантинную плёнку.</summary>
        private static bool HeroSees(Vector3 eye, Vector3 target, Health health)
        {
            Vector3 d = target - eye;
            float distance = d.magnitude;
            if (distance < 0.01f)
            {
                return true;
            }
            if (Physics.Raycast(eye, d / distance, out RaycastHit hit, distance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Health>() != health)
            {
                return false;
            }
            return !QuarantineCurtain.Blocks(eye, target);
        }

        /// <summary>Пометить части персонажа (просвет не режет) и добавить материал силуэта.</summary>
        private void Refresh(Entry entry, GameObject owner, Material silhouette, bool alwaysOn)
        {
            if (entry == null || owner == null)
            {
                return;
            }
            var list = new List<Renderer>();
            foreach (Renderer r in owner.GetComponentsInChildren<Renderer>(true))
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer)
                {
                    r.renderingLayerMask |= SkipBit;
                    // Прозрачное (пятно тени под ногами босса) — не тело: силуэта у него нет
                    if (r.sharedMaterial == null || r.sharedMaterial.renderQueue < TransparentQueue)
                    {
                        list.Add(r);
                    }
                }
            }
            entry.Renderers = list.ToArray();
            if (alwaysOn)
            {
                entry.Marked = false;
                SetMark(entry, true);
                entry.Silhouette = false;
                SetSilhouette(entry, true, silhouette);
            }
            else if (entry.Silhouette)
            {
                entry.Silhouette = false;
                SetSilhouette(entry, true, silhouette);
            }
        }

        private static void SetSilhouette(Entry entry, bool on) => SetSilhouette(entry, on, entry?.Material);

        private static void SetSilhouette(Entry entry, bool on, Material silhouette)
        {
            if (entry == null || entry.Renderers == null || silhouette == null || entry.Silhouette == on)
            {
                return;
            }
            entry.Silhouette = on;
            Toggle(entry.Renderers, silhouette, on);
        }

        private void SetMark(Entry entry, bool on)
        {
            if (entry.Renderers == null || markMaterial == null || entry.Marked == on)
            {
                return;
            }
            entry.Marked = on;
            Toggle(entry.Renderers, markMaterial, on);
        }

        private static void Toggle(Renderer[] renderers, Material extra, bool on)
        {
            foreach (Renderer r in renderers)
            {
                if (r == null)
                {
                    continue;
                }
                Material[] current = r.sharedMaterials;
                int index = System.Array.IndexOf(current, extra);
                if (on && index < 0)
                {
                    var next = new Material[current.Length + 1];
                    current.CopyTo(next, 0);
                    next[current.Length] = extra;
                    r.sharedMaterials = next;
                }
                else if (!on && index >= 0)
                {
                    var next = new List<Material>(current);
                    next.RemoveAt(index);
                    r.sharedMaterials = next.ToArray();
                }
            }
        }
    }
}
