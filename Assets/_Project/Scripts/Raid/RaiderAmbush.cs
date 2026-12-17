using System.Collections;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Засада рейдеров на обычной локации (этап 9.3). В начале рейда с шансом (зависит от угрозы банды)
    /// на одной из точек вдали от героя появляется отряд 3–5 рейдеров: стоят лагерем, слышат шум, лутать
    /// ящики им не мешай.
    /// Шанс: угроза 0–100 → 0–<see cref="maxChance"/>. Угроза — из базы (GameSession.RaiderThreat, этап 9.1).
    /// Отладка: Survival Life → Debug → Raider Ambush: Always / Off (только в редакторе).
    /// </summary>
    public class RaiderAmbush : MonoBehaviour
    {
        public const string DebugForcePref = "debug_force_raider_ambush";

        [SerializeField] private RaiderAI[] squadPrefabs = new RaiderAI[0];
        [Tooltip("Вес каждого префаба (стрелок, штурмовик, снайпер…)")]
        [SerializeField] private float[] weights = new float[0];
        [SerializeField] private Vector3[] campPoints = new Vector3[0];
        [SerializeField] private int minSquad = 3;
        [SerializeField] private int maxSquad = 5;
        [Range(0f, 1f)] [SerializeField] private float maxChance = 0.3f;
        [SerializeField] private float minDistanceFromPlayer = 35f;
        [SerializeField] private float spawnDelay = 1.5f;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(spawnDelay); // NavMesh строится при старте сцены

            float chance = CurrentThreat() / 100f * maxChance;
#if UNITY_EDITOR
            if (PlayerPrefs.GetInt(DebugForcePref, 0) == 1)
            {
                chance = 1f;
            }
#endif
            if (Random.value >= chance || squadPrefabs.Length == 0 || campPoints.Length == 0)
            {
                yield break;
            }
            SpawnSquad();
        }

        /// <summary>Угроза банды 0–100 — считает база (GameSession.RaiderThreat).</summary>
        private static float CurrentThreat()
        {
            return SurvivalLife.Save.GameSession.Instance != null ? SurvivalLife.Save.GameSession.Instance.RaiderThreat : 0f;
        }

        private void SpawnSquad()
        {
            GameObject player = GameObject.FindWithTag("Player");
            Vector3 heroPos = player != null ? player.transform.position : Vector3.zero;

            // Точка подальше от героя
            Vector3 camp = campPoints[0];
            float bestDistance = -1f;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 p = campPoints[Random.Range(0, campPoints.Length)];
                Vector3 d = p - heroPos;
                d.y = 0f;
                if (d.magnitude >= minDistanceFromPlayer)
                {
                    camp = p;
                    break;
                }
                if (d.magnitude > bestDistance)
                {
                    bestDistance = d.magnitude;
                    camp = p;
                }
            }

            int count = Random.Range(minSquad, maxSquad + 1);
            for (int i = 0; i < count; i++)
            {
                RaiderAI prefab = PickPrefab();
                if (prefab == null)
                {
                    continue;
                }
                float angle = 360f * i / count;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.5f;
                Vector3 position = camp + offset;
                position.y = prefab.Data != null ? prefab.Data.scale : 1f;
                Instantiate(prefab, position, Quaternion.Euler(0f, angle + 180f, 0f));
            }
            Debug.Log("[RaiderAmbush] Засада рейдеров: " + count + " у точки " + camp);
        }

        private RaiderAI PickPrefab()
        {
            float total = 0f;
            for (int i = 0; i < squadPrefabs.Length; i++)
            {
                total += i < weights.Length ? weights[i] : 1f;
            }
            float roll = Random.value * total;
            for (int i = 0; i < squadPrefabs.Length; i++)
            {
                roll -= i < weights.Length ? weights[i] : 1f;
                if (roll <= 0f)
                {
                    return squadPrefabs[i];
                }
            }
            return squadPrefabs[squadPrefabs.Length - 1];
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Survival Life/Debug/Raider Ambush: Always")]
        private static void DebugAlways()
        {
            PlayerPrefs.SetInt(DebugForcePref, 1);
            Debug.Log("[RaiderAmbush] Засада рейдеров будет в каждом рейде (отладка)");
        }

        [UnityEditor.MenuItem("Survival Life/Debug/Raider Ambush: Off")]
        private static void DebugOff()
        {
            PlayerPrefs.SetInt(DebugForcePref, 0);
            Debug.Log("[RaiderAmbush] Засады — по угрозе банды (как в игре)");
        }
#endif
    }
}
