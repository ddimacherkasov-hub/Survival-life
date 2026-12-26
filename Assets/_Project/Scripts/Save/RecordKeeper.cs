using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Следит за рекордами, которые видно только по ходу боя: в рейде засекает время боя с боссом (от пробуждения, пауза не
    /// в счёт), на базе — сколько зомби Вилли уложил за ночь. Ставит себя сам, сцены пересоздавать не нужно.
    /// </summary>
    public class RecordKeeper : MonoBehaviour
    {
        private BossBase boss;
        private NightAttackController nights;
        private float awake;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (BossBase found in FindObjectsByType<BossBase>())
            {
                if (!string.IsNullOrEmpty(found.LocationId))
                {
                    RecordKeeper keeper = Create();
                    keeper.boss = found;
                    found.Awakened += keeper.OnAwakened;
                    found.Defeated += keeper.OnDefeated;
                }
            }
            var attacks = FindAnyObjectByType<NightAttackController>();
            if (attacks != null)
            {
                RecordKeeper keeper = Create();
                keeper.nights = attacks;
                attacks.Resolved += keeper.OnNight;
            }
        }

        private static RecordKeeper Create() => new GameObject("RecordKeeper").AddComponent<RecordKeeper>();

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Awakened -= OnAwakened;
                boss.Defeated -= OnDefeated;
            }
            if (nights != null)
            {
                nights.Resolved -= OnNight;
            }
        }

        private void OnAwakened() => awake = Time.time;

        private void OnDefeated() => GameSession.Instance.RecordBossTime(boss.LocationId, Time.time - awake);

        private void OnNight(NightAttackReport report)
        {
            if (report != null && report.live)
            {
                GameSession.Instance.RaiseRecord(GameSession.BestNightKills, report.heroKills); // сохранит сам конец ночи
            }
        }
    }
}
