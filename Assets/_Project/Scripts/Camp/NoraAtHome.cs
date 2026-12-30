using System;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Нора Кейн, инженер: герой вывел её из Военского сектора (Raid/NoraRescue) — живёт на ферме. Кровать ей не нужна (спит в мастерской),
    /// из лагеря не уходит. С ней починка дешевле (SurvivorSettings.noraRepairDiscount) и открыты улучшения «Разряда» и «Гвоздя»
    /// (CraftRecipe.needsEngineer). Ставит себя на объект лагеря само, в сцене его нет.
    /// </summary>
    [DefaultExecutionOrder(28)]
    public class NoraAtHome : MonoBehaviour
    {
        /// <summary>id задания о ней. Не менять.</summary>
        public const string QuestId = "mil_home";

        /// <summary>Вывели из Военского сектора живой (NoraRescue): сразу живёт на ферме. Ключ в сохранениях, не менять.</summary>
        public const string StatSaved = "nora_home";

        private const float CheckSeconds = 1f;
        private SurvivorController survivors;
        private CampJournal journal;
        private float nextCheck;

        private static CampState State => GameSession.Instance.Camp;

        /// <summary>Нора живёт в лагере.</summary>
        public static bool IsHere => GameSession.Instance != null && State.survivors.Exists(s => s != null && s.IsNora);

        /// <summary>Её уже спасли: вывели из подземелья или (старые игры) сдали задание с аванпостом.</summary>
        public static bool IsSaved => IsHere || GameSession.Instance != null && (GameSession.Instance.GetStat(StatSaved) > 0 ||
            State.quests.Exists(q => q.id == QuestId && q.status == QuestState.Claimed));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SurvivorController found = FindAnyObjectByType<SurvivorController>();
            if (found != null && found.GetComponent<NoraAtHome>() == null)
            {
                found.gameObject.AddComponent<NoraAtHome>();
            }
        }

        private void Awake()
        {
            survivors = GetComponent<SurvivorController>();
            journal = GetComponent<CampJournal>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck || GameSession.Instance == null)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            if (!IsHere && IsSaved)
            {
                MoveIn();
            }
        }

        /// <summary>Сама Нора: имя, статы, вид.</summary>
        public static SurvivorState Create(SurvivorSettings settings) => new SurvivorState
        {
            id = SurvivorState.NoraId,
            name = SurvivorState.NoraLook,
            strength = settings.noraStrength,
            aim = settings.noraAim,
            wits = settings.noraWits,
            endurance = settings.noraEndurance,
            mood = 85f,
        };

        private void MoveIn()
        {
            SurvivorSettings settings = survivors.Settings;
            survivors.Admit(Create(settings));
            string text = Loc.Format("ui.nora.arrived", Mathf.RoundToInt(settings.noraRepairDiscount * 100f));
            if (journal != null)
            {
                journal.Add(text, false);
            }
            FindAnyObjectByType<UI.QuestToast>()?.Show(Loc.Get("ui.nora.toast"), null);
        }
    }
}
