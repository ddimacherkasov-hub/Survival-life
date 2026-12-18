using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Сирена лагеря рейдеров (Старый карьер). Рейдер рядом заметил героя — через <see cref="delay"/> с сирена воет:
    /// тревога всем рейдерам в <see cref="alarmRadius"/> (сбегаются к герою). Прострелил сирену заранее или успел
    /// за эти секунды — тревоги нет, каждый пост воюет сам. Срабатывает один раз.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class CampSiren : MonoBehaviour
    {
        [SerializeField] private float watchRadius = 45f;
        [SerializeField] private float alarmRadius = 120f;
        [SerializeField] private float delay = 5f;
        [Tooltip("Лампа — мигает, пока сирена раскручивается")]
        [SerializeField] private Renderer lamp;
        [SerializeField] private Material lampOnMaterial;

        private Health health;
        private Material lampOff;
        private Transform player;
        private float alarmAt = -1f;
        private bool done;
        private float nextCheck;

        private void Awake()
        {
            health = GetComponent<Health>();
            if (lamp != null)
            {
                lampOff = lamp.sharedMaterial;
            }
        }

        private void OnEnable() => health.Died += OnBroken;
        private void OnDisable() => health.Died -= OnBroken;

        private void Update()
        {
            if (done)
            {
                return;
            }
            if (alarmAt > 0f)
            {
                if (lamp != null && lampOnMaterial != null)
                {
                    lamp.sharedMaterial = Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? lampOnMaterial : lampOff;
                }
                if (Time.time >= alarmAt)
                {
                    Sound();
                }
                return;
            }
            if (Time.time < nextCheck)
            {
                return;
            }
            nextCheck = Time.time + 0.5f;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || !h.TryGetComponent(out RaiderAI raider) || !raider.InCombat)
                {
                    continue;
                }
                if ((h.transform.position - transform.position).sqrMagnitude <= watchRadius * watchRadius)
                {
                    alarmAt = Time.time + delay;
                    RaidNotice.Show(Loc.Get("ui.raid.siren_spinning"));
                    break;
                }
            }
        }

        private void Sound()
        {
            done = true;
            if (lamp != null && lampOnMaterial != null)
            {
                lamp.sharedMaterial = lampOnMaterial;
            }
            if (player == null)
            {
                GameObject go = GameObject.FindWithTag("Player");
                player = go != null ? go.transform : null;
            }
            Vector3 target = player != null ? player.position : transform.position;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || !h.TryGetComponent(out RaiderAI raider))
                {
                    continue;
                }
                if ((h.transform.position - transform.position).sqrMagnitude <= alarmRadius * alarmRadius)
                {
                    raider.Alert(target);
                }
            }
            NoiseEvents.Emit(transform.position, 60f);
            RaidNotice.Show(Loc.Get("ui.raid.siren_alarm"));
        }

        private void OnBroken()
        {
            if (done)
            {
                return;
            }
            done = true;
            if (lamp != null)
            {
                lamp.sharedMaterial = lampOff;
            }
            if (alarmAt > 0f)
            {
                RaidNotice.Show(Loc.Get("ui.raid.siren_stopped"));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Renderer lampRenderer, Material onMaterial)
        {
            lamp = lampRenderer;
            lampOnMaterial = onMaterial;
        }
#endif
    }
}
