using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Можно ли строить/улучшать и если нет — почему.</summary>
    public enum BuildCheck
    {
        Ok,
        LotBusy,
        WrongLot,
        MaxCount,
        Requirement,
        MaxLevel,
        NotEnoughResources,
    }

    public struct BuildCheckResult
    {
        public BuildCheck Code;
        /// <summary>Для Requirement — какое требование не выполнено.</summary>
        public BuildingRequirement MissingRequirement;

        public bool Ok => Code == BuildCheck.Ok;

        public BuildCheckResult(BuildCheck code, BuildingRequirement missing = null)
        {
            Code = code;
            MissingRequirement = missing;
        }
    }

    /// <summary>
    /// Лагерь на сцене базы: участки, выбор тапом, строительство и улучшения.
    /// Состояние (что где стоит, таймеры) живёт в <see cref="GameSession.Camp"/> и переживает рейды;
    /// таймеры — в реальном времени (UTC), стройка идёт, даже пока игрок в рейде.
    /// </summary>
    public class CampController : MonoBehaviour
    {
        [SerializeField] private BaseCameraController cameraController;
        [SerializeField] private BuildingDatabase buildingDatabase;
        [Tooltip("Какие слои считаются при тапе по миру")]
        [SerializeField] private LayerMask tapMask = ~0;
        [SerializeField] private float tapMaxDistance = 200f;
        [Tooltip("Как часто проверять таймеры, секунд")]
        [SerializeField] private float timerCheckInterval = 0.25f;

        private readonly List<BuildingLot> lots = new List<BuildingLot>();
        private float nextTimerCheck;

        public IReadOnlyList<BuildingLot> Lots => lots;
        public BuildingDatabase Buildings => buildingDatabase;
        public BuildingLot Selected { get; private set; }

        private GameSession Session => GameSession.Instance;
        private CampState State => Session.Camp;

        /// <summary>Выбран другой участок (null — выбор снят).</summary>
        public event Action<BuildingLot> SelectionChanged;

        /// <summary>На участке что-то поменялось: начали/закончили стройку.</summary>
        public event Action<BuildingLot> LotChanged;

        private void Awake()
        {
            GetComponentsInChildren(true, lots);
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<BaseCameraController>();
            }
        }

        private void OnEnable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped += OnTapped;
            }
        }

        private void OnDisable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped -= OnTapped;
            }
        }

        private void Start()
        {
            InitializeNewGame();
            CompleteFinishedConstructions(); // то, что достроилось, пока были в рейде / игра была закрыта
            foreach (BuildingLot lot in lots)
            {
                ShowLot(lot);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextTimerCheck)
            {
                nextTimerCheck = Time.unscaledTime + timerCheckInterval;
                CompleteFinishedConstructions();
            }
        }

        // ---------- Запросы ----------

        public BuildingLot GetLot(string lotId) => lots.Find(l => l.Id == lotId);

        public LotState GetState(BuildingLot lot) => lot != null ? State.Get(lot.Id) : null;

        /// <summary>Сколько секунд до конца стройки на участке (0 — стройки нет или готово).</summary>
        public float RemainingSeconds(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? state.RemainingSeconds(DateTime.UtcNow) : 0f;
        }

        public float Progress(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? state.Progress(DateTime.UtcNow) : 1f;
        }

        /// <summary>Постройки, которые вообще ставятся на этот участок (по типу участка).</summary>
        public List<BuildingData> BuildingsFor(BuildingLot lot)
        {
            var result = new List<BuildingData>();
            if (buildingDatabase == null || lot == null)
            {
                return result;
            }
            foreach (BuildingData data in buildingDatabase.Buildings)
            {
                if (data != null && lot.CanHost(data) && data.MaxLevel > 0)
                {
                    result.Add(data);
                }
            }
            return result;
        }

        public BuildCheckResult CanBuild(BuildingLot lot, BuildingData data)
        {
            if (lot == null || data == null || !lot.CanHost(data) || data.MaxLevel == 0)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (!lot.IsEmpty)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            if (State.CountBuildings(data.id) >= data.maxCount)
            {
                return new BuildCheckResult(BuildCheck.MaxCount);
            }
            foreach (BuildingRequirement req in data.requirements)
            {
                if (req?.building != null && State.MaxBuiltLevel(req.building.id) < req.level)
                {
                    return new BuildCheckResult(BuildCheck.Requirement, req);
                }
            }
            if (!Session.HasInStash(data.GetLevel(1).cost))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        public BuildCheckResult CanUpgrade(BuildingLot lot)
        {
            if (lot == null || lot.IsEmpty)
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (lot.IsConstructing)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            BuildingLevel next = lot.Building.GetLevel(lot.Level + 1);
            if (next == null)
            {
                return new BuildCheckResult(BuildCheck.MaxLevel);
            }
            if (!Session.HasInStash(next.cost))
            {
                return new BuildCheckResult(BuildCheck.NotEnoughResources);
            }
            return new BuildCheckResult(BuildCheck.Ok);
        }

        // ---------- Действия ----------

        /// <summary>Начать постройку на пустом участке: списать цену со склада, запустить таймер.</summary>
        public bool TryBuild(BuildingLot lot, BuildingData data)
        {
            if (!CanBuild(lot, data).Ok)
            {
                return false;
            }
            BuildingLevel level = data.GetLevel(1);
            if (!Session.TryPayFromStash(level.cost))
            {
                return false;
            }

            LotState state = State.GetOrCreate(lot.Id);
            state.buildingId = data.id;
            state.level = 0;
            state.StartConstruction(1, level.buildTimeSeconds, DateTime.UtcNow);
            AfterChange(lot, state);
            return true;
        }

        /// <summary>Начать улучшение до следующего уровня.</summary>
        public bool TryUpgrade(BuildingLot lot)
        {
            if (!CanUpgrade(lot).Ok)
            {
                return false;
            }
            BuildingLevel next = lot.Building.GetLevel(lot.Level + 1);
            if (!Session.TryPayFromStash(next.cost))
            {
                return false;
            }

            LotState state = State.GetOrCreate(lot.Id);
            state.StartConstruction(lot.Level + 1, next.buildTimeSeconds, DateTime.UtcNow);
            AfterChange(lot, state);
            return true;
        }

        /// <summary>Отладка: достроить мгновенно.</summary>
        public void DebugFinishNow(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state == null || !state.IsConstructing)
            {
                return;
            }
            state.finishUtcTicks = DateTime.UtcNow.Ticks;
            CompleteFinishedConstructions();
        }

        public void Select(BuildingLot lot)
        {
            if (lot == Selected)
            {
                return;
            }
            if (Selected != null)
            {
                Selected.SetSelected(false);
            }
            Selected = lot;
            if (Selected != null)
            {
                Selected.SetSelected(true);
            }
            SelectionChanged?.Invoke(Selected);
        }

        public void ClearSelection() => Select(null);

        // ---------- Внутреннее ----------

        /// <summary>Новая игра: ставим стартовые постройки (дом, склад) на их участки.</summary>
        private void InitializeNewGame()
        {
            if (State.initialized)
            {
                return;
            }
            foreach (BuildingLot lot in lots)
            {
                BuildingData start = lot.StartBuilding;
                if (start == null || !lot.CanHost(start) || State.Get(lot.Id) != null)
                {
                    continue;
                }
                LotState state = State.GetOrCreate(lot.Id);
                state.buildingId = start.id;
                state.level = 1;
                state.targetLevel = 1;
            }
            State.initialized = true;
        }

        private void CompleteFinishedConstructions()
        {
            DateTime now = DateTime.UtcNow;
            foreach (LotState state in State.lots)
            {
                if (!state.IsConstructing || state.RemainingSeconds(now) > 0f)
                {
                    continue;
                }
                state.CompleteConstruction();
                BuildingLot lot = GetLot(state.lotId);
                if (lot != null)
                {
                    Debug.Log($"[Camp] Готово: {state.buildingId} ур. {state.level} на {state.lotId}");
                    ShowLot(lot);
                    LotChanged?.Invoke(lot);
                }
            }
        }

        private void AfterChange(BuildingLot lot, LotState state)
        {
            Debug.Log($"[Camp] Стройка: {state.buildingId} → ур. {state.targetLevel} на {lot.Id}, " +
                      $"{state.durationSeconds:0} с");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            CompleteFinishedConstructions(); // время 0 — готово сразу
        }

        private void ShowLot(BuildingLot lot)
        {
            LotState state = State.Get(lot.Id);
            BuildingData data = state != null && buildingDatabase != null
                ? buildingDatabase.GetById(state.buildingId)
                : null;
            if (state != null && !string.IsNullOrEmpty(state.buildingId) && data == null)
            {
                Debug.LogWarning($"[Camp] Неизвестная постройка «{state.buildingId}» на участке {lot.Id}", lot);
            }
            lot.Show(data, state?.level ?? 0, state != null && state.IsConstructing);
        }

        private void OnTapped(Vector2 screenPosition)
        {
            Camera cam = cameraController.Camera;
            if (cam == null)
            {
                return;
            }

            Ray ray = cam.ScreenPointToRay(screenPosition);
            BuildingLot lot = null;
            if (Physics.Raycast(ray, out RaycastHit hit, tapMaxDistance, tapMask, QueryTriggerInteraction.Ignore))
            {
                lot = hit.collider.GetComponentInParent<BuildingLot>();
            }
            Select(lot);
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(BaseCameraController controller, BuildingDatabase database)
        {
            cameraController = controller;
            buildingDatabase = database;
        }
#endif
    }
}
