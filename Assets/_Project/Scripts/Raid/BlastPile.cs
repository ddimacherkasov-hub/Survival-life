using System.Collections;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Завал из спрессованных кузовов (лабиринт Свалки): короткий путь закрыт, пока его не снесёт взрыв —
    /// граната или бочка рядом. Пули и огонь не берут (<see cref="ExplosiveOnlyTarget"/>).
    /// Для зомби это NavMeshObstacle: пока завал стоит, обходят, после взрыва идут напрямик.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BlastPile : MonoBehaviour
    {
        [Tooltip("Кузова: разлетаются от взрыва")]
        [SerializeField] private Transform[] pieces = new Transform[0];
        [SerializeField] private float hintDistance = 5f;
        [SerializeField] private float scatterTime = 1.1f;

        private Health health;
        private Transform player;
        private bool hinted;

        public bool IsOpen { get; private set; }

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += OnBlown;
        private void OnDisable() => health.Died -= OnBlown;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }

        private void Update()
        {
            if (hinted || IsOpen || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= hintDistance * hintDistance)
            {
                hinted = true;
                RaidNotice.Show(Loc.Get("ui.raid.pile_hint"));
            }
        }

        private void OnBlown()
        {
            if (IsOpen)
            {
                return;
            }
            IsOpen = true;
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            foreach (NavMeshObstacle obstacle in GetComponentsInChildren<NavMeshObstacle>())
            {
                obstacle.enabled = false;
            }
            EffectPool.Stomp(transform.position, 4f); // пыль
            RaidNotice.Show(Loc.Get("ui.raid.pile_blown"));
            StartCoroutine(Scatter());
        }

        /// <summary>Кузова подлетают, падают по сторонам и уходят под землю: проход чистый.</summary>
        private IEnumerator Scatter()
        {
            var from = new Vector3[pieces.Length];
            var speed = new Vector3[pieces.Length];
            var spin = new Vector3[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                from[i] = pieces[i].position;
                Vector3 away = from[i] - transform.position;
                away.y = 0f;
                away = away.normalized + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                speed[i] = away * Random.Range(1.5f, 3f) + Vector3.up * Random.Range(5f, 8f);
                spin[i] = Random.insideUnitSphere * 260f;
            }
            for (float t = 0f; t < scatterTime; t += Time.deltaTime)
            {
                float size = 1f - Mathf.SmoothStep(0f, 1f, (t / scatterTime - 0.35f) / 0.65f);
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i].position = from[i] + speed[i] * t + Vector3.down * (9.8f * t * t);
                    pieces[i].Rotate(spin[i] * Time.deltaTime, Space.World);
                    pieces[i].localScale = Vector3.one * Mathf.Max(0.02f, size);
                }
                yield return null;
            }
            foreach (Transform piece in pieces)
            {
                piece.gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform[] bales) => pieces = bales;
#endif
    }
}
