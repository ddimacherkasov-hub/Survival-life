using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Рация роты» — подарок за «Вычеркнутую графу» (<see cref="LastingGifts.CompanyRadio"/>): на картах рейда видно людей с оружием — роту,
    /// рейдеров, снайперов, — если они ближе стольких метров, какова сила подарка. Дальние из них — на ободке мини-карты, зомби не видно.
    /// Ставит себя на героя сама, пока подарка нет — не ставит.
    /// </summary>
    public class CompanyRadio : MonoBehaviour
    {
        private const float Every = 0.4f, Extra = 5f, MarkSize = 30f, TipAfter = 9f;

        private readonly List<RaiderAI> marked = new List<RaiderAI>();
        private RaidMap map;
        private float range, nextLook;

        /// <summary>Кто сейчас на карте. Для проверок.</summary>
        public IReadOnlyList<RaiderAI> Marked => marked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt(scene);
            }
        }

        private static void Adopt(Scene scene)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null && scene.name.StartsWith("Raid_", StringComparison.Ordinal) && !player.TryGetComponent(out CompanyRadio _) &&
                LastingGifts.Has(LastingGifts.CompanyRadio))
            {
                player.AddComponent<CompanyRadio>();
            }
        }

        private IEnumerator Start()
        {
            range = LastingGifts.Value(LastingGifts.CompanyRadio);
            yield return new WaitForSeconds(TipAfter);
            while (marked.Count == 0)
            {
                yield return new WaitForSeconds(1f);
            }
            RaidNotice.ShowOnce("company_radio", Loc.Format("ui.raid.radio_tip", Mathf.RoundToInt(range)), 7f);
        }

        private void Update()
        {
            if (Time.time < nextLook)
            {
                return;
            }
            nextLook = Time.time + Every;
            if (map == null || !map.isActiveAndEnabled)
            {
                Clear(); // спустился в подземелье или вышел: там своя карта
                map = Array.Find(FindObjectsByType<RaidMap>(), m => m.isActiveAndEnabled);
            }
            if (map == null || !map.IsReady)
            {
                return;
            }
            for (int i = marked.Count - 1; i >= 0; i--)
            {
                if (marked[i] == null || marked[i].IsDead || marked[i].GaveUp || Away(marked[i]) > range + Extra)
                {
                    map.RemoveMark(marked[i] != null ? marked[i].transform : null);
                    marked.RemoveAt(i);
                }
            }
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive && all[i].Team == Team.Enemy && all[i].TryGetComponent(out RaiderAI raider) && !marked.Contains(raider) &&
                    Away(raider) <= range && map.Covers(raider.transform.position))
                {
                    marked.Add(raider);
                    map.AddMark(raider.transform, "gunman", "ui.map.legend.gunman", MarkSize, false);
                }
            }
        }

        private void Clear()
        {
            foreach (RaiderAI raider in marked)
            {
                if (map != null && raider != null)
                {
                    map.RemoveMark(raider.transform);
                }
            }
            marked.Clear();
        }

        private float Away(RaiderAI raider)
        {
            Vector3 way = raider.transform.position - transform.position;
            way.y = 0f;
            return way.magnitude;
        }
    }
}
