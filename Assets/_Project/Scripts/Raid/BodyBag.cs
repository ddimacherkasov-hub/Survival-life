using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Мешок с телом (морг Больницы). Часть мешков (<see cref="liveChance"/>, каждый рейд по-новому) — спящий зомби:
    /// подошёл ближе <see cref="riseDistance"/> или рядом шумно — мешок дёргается и из него встаёт зомби.
    /// Остальные — просто мешки. Внешне не отличить.
    /// </summary>
    public class BodyBag : MonoBehaviour
    {
        [SerializeField] private ZombieAI zombiePrefab;
        [Range(0f, 1f)] [SerializeField] private float liveChance = 0.4f;
        [SerializeField] private float riseDistance = 3f;
        [Tooltip("Сколько мешок дёргается перед тем, как зомби встанет (успеть отскочить)")]
        [SerializeField] private float riseDelay = 0.7f;
        [SerializeField] private Transform visual;
        [Tooltip("Встал — вид исчезает (манекен в комнате страха), иначе остаётся пустой мешок")]
        [SerializeField] private bool hideOnRise;

        private Transform player;
        private bool live;
        private bool rising;

        private void Start()
        {
            live = zombiePrefab != null && Random.value < liveChance;
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            if (!live)
            {
                enabled = false;
            }
        }

        private void OnEnable() => NoiseEvents.NoiseMade += OnNoise;

        private void OnDisable() => NoiseEvents.NoiseMade -= OnNoise;

        private void Update()
        {
            if (rising || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= riseDistance)
            {
                StartCoroutine(Rise());
            }
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (!live || rising || !enabled)
            {
                return;
            }
            // Стрельба совсем рядом будит
            if ((position - transform.position).sqrMagnitude <= Mathf.Pow(radius * 0.35f * RaidConditions.EnemyHearing, 2f))
            {
                StartCoroutine(Rise());
            }
        }

        private IEnumerator Rise()
        {
            rising = true;
            Quaternion home = visual != null ? visual.localRotation : Quaternion.identity;
            for (float t = 0f; t < riseDelay; t += Time.deltaTime)
            {
                if (visual != null)
                {
                    visual.localRotation = home * Quaternion.Euler(Mathf.Sin(t * 45f) * 8f, 0f, Mathf.Cos(t * 38f) * 6f);
                }
                yield return null;
            }
            if (visual != null)
            {
                visual.localRotation = home;
                if (hideOnRise)
                {
                    visual.gameObject.SetActive(false);
                    foreach (Collider c in GetComponentsInChildren<Collider>())
                    {
                        c.enabled = false;
                    }
                }
                else
                {
                    // Пустой разорванный мешок
                    visual.localScale = Vector3.Scale(visual.localScale, new Vector3(1f, 1f, 0.35f));
                }
            }
            Vector3 look = player != null ? player.position - transform.position : transform.forward;
            look.y = 0f;
            ZombieAI zombie = Instantiate(zombiePrefab, transform.position,
                look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
            if (player != null)
            {
                zombie.WakeAndInvestigate(player.position);
            }
            NoiseEvents.Emit(transform.position, 6f);
            enabled = false;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform visualTransform) => visual = visualTransform;

        /// <summary>Манекен: при подъёме вид исчезает, шанс «живого» свой.</summary>
        public void SetupMannequinInEditor(Transform visualTransform, float chance)
        {
            visual = visualTransform;
            hideOnRise = true;
            liveChance = chance;
        }

        public void SetPrefabInEditor(ZombieAI prefab) => zombiePrefab = prefab;
#endif
    }
}
