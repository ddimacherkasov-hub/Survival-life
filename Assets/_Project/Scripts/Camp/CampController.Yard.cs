using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Встанет ли постройка на это место двора.</summary>
    public enum PlaceCheck
    {
        Ok,
        /// <summary>Тут стоит постройка такого же размера: поменяются местами (только при переносе).</summary>
        Swap,
        /// <summary>Место занято другой постройкой.</summary>
        Busy,
        /// <summary>До другой постройки меньше прохода.</summary>
        TooClose,
        /// <summary>За краем двора: у забора места для турелей.</summary>
        Edge,
        /// <summary>Въезд, пост охраны и прочее (<see cref="YardPlan.Block"/>).</summary>
        Blocked,
    }

    public struct PlaceResult
    {
        public PlaceCheck Code;
        /// <summary>Какая постройка мешает или меняется местами.</summary>
        public BuildingLot Other;
        /// <summary>Почему нельзя (ключ текста), для <see cref="PlaceCheck.Blocked"/>.</summary>
        public string ReasonKey;

        public bool Fits => Code == PlaceCheck.Ok || Code == PlaceCheck.Swap;
    }

    /// <summary>
    /// Свободная расстановка во дворе: участков там нет, постройка стоит где угодно (<see cref="LotState.x"/>, z), лишь бы
    /// остался проход. У каждой постройки двора свой <see cref="BuildingLot"/>, он появляется вместе с ней.
    /// У забора и на заставе — по-прежнему готовые места. Выбор места на экране — <see cref="YardPlacer"/>.
    /// </summary>
    public partial class CampController
    {
        [Header("Двор")]
        [SerializeField] private YardPlan yardPlan;
        [Tooltip("Неактивный образец места под постройку двора")]
        [SerializeField] private BuildingLot yardLotTemplate;

        private const string YardLotPrefix = "lot_yard_";

        public YardPlan Yard => yardPlan;
        public BuildingLot YardLotTemplate => yardLotTemplate;

        /// <summary>Во дворе что-то поставили, передвинули или убрали.</summary>
        public event Action YardChanged;

        /// <summary>Дом вырос, и двор вмещает больше: (уровень Дома, сколько построек; int.MaxValue — без предела).</summary>
        public event Action<int, int> YardGrew;

        public static bool IsYardLot(BuildingLot lot) => lot != null && YardPlan.IsYard(lot.Size);

        /// <summary>Сейчас выбирают место во дворе (а не клетку у забора или на заставе).</summary>
        public bool IsYardPlacing => Placing != null && YardPlan.IsYard(Placing.lotSize);

        // ---------- Сколько построек ----------

        /// <summary>Входит ли постройка в предел двора: Дом, Склад и грузовик — нет.</summary>
        private static bool Counts(BuildingData data) =>
            data != null && !data.builtAtStart && data.lotSize != LotSize.Garage && YardPlan.IsYard(data.lotSize);

        public int YardCount
        {
            get
            {
                int count = 0;
                foreach (BuildingLot lot in lots)
                {
                    count += Counts(lot.Building) ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Сколько построек вмещает двор; в играх, начатых до версии сохранения 25, предела нет.</summary>
        public int YardLimitAt(int homeLevel) => State.allLotsOpen ? int.MaxValue : yardPlan.LimitAt(homeLevel);

        public int YardLimit => YardLimitAt(HomeLevel);

        private bool YardFull(BuildingData data) => Counts(data) && YardCount >= YardLimit;

        // ---------- Правило места ----------

        /// <summary>Встанет ли постройка такого размера серединой в point. moving — её саму не считаем.</summary>
        public PlaceResult CheckPlace(LotSize size, Vector2 point, BuildingLot moving = null)
        {
            if (moving != null && (point - new Vector2(moving.Center.x, moving.Center.z)).sqrMagnitude < 0.0001f)
            {
                return default; // вернуть туда, где стояла, можно всегда (места старых игр)
            }
            Rect rect = yardPlan.RectAt(size, point);
            BuildingLot busy = null, close = null;
            float covered = 0f;
            foreach (BuildingLot lot in lots)
            {
                if (lot == moving || !IsYardLot(lot))
                {
                    continue;
                }
                Rect other = RectOf(lot);
                if (YardPlan.Overlap(rect, other))
                {
                    float area = (Mathf.Min(rect.xMax, other.xMax) - Mathf.Max(rect.xMin, other.xMin)) *
                                 (Mathf.Min(rect.yMax, other.yMax) - Mathf.Max(rect.yMin, other.yMin));
                    if (area > covered)
                    {
                        covered = area;
                        busy = lot;
                    }
                }
                else if (close == null && YardPlan.Overlap(YardPlan.Grow(rect, yardPlan.passage), other))
                {
                    close = lot;
                }
            }
            if (busy != null)
            {
                bool swap = moving != null && busy.Size == size && covered > rect.width * rect.height * 0.5f && CanLift(busy) == MoveCheck.Ok;
                return new PlaceResult { Code = swap ? PlaceCheck.Swap : PlaceCheck.Busy, Other = busy };
            }
            Rect area2 = yardPlan.area;
            const float slack = 0.01f;
            if (rect.xMin < area2.xMin - slack || rect.xMax > area2.xMax + slack || rect.yMin < area2.yMin - slack || rect.yMax > area2.yMax + slack)
            {
                return new PlaceResult { Code = PlaceCheck.Edge };
            }
            foreach (YardPlan.Block block in yardPlan.blocks)
            {
                if (YardPlan.Overlap(rect, block.rect))
                {
                    return new PlaceResult { Code = PlaceCheck.Blocked, ReasonKey = block.reasonKey };
                }
            }
            return close != null ? new PlaceResult { Code = PlaceCheck.TooClose, Other = close } : default;
        }

        public static Rect RectOf(BuildingLot lot)
        {
            Vector3 center = lot.Center;
            return new Rect(new Vector2(center.x, center.z) - lot.Footprint * 0.5f, lot.Footprint);
        }

        /// <summary>Ближайшее к near подходящее место; false — двор забит. spare — сколько ещё метров вокруг держать свободными.</summary>
        public bool FindPlace(LotSize size, Vector2 near, out Vector2 place, float spare = 0f)
        {
            place = near;
            float best = float.MaxValue;
            Rect area = yardPlan.area;
            for (float x = Mathf.Ceil(area.xMin); x <= area.xMax; x += 1f)
            {
                for (float z = Mathf.Ceil(area.yMin); z <= area.yMax; z += 1f)
                {
                    var point = new Vector2(x, z);
                    float distance = (point - near).sqrMagnitude;
                    if (distance < best && CheckPlace(size, point).Code == PlaceCheck.Ok && (spare <= 0f || IsClear(YardPlan.Grow(yardPlan.RectAt(size, point), yardPlan.passage + spare))))
                    {
                        best = distance;
                        place = point;
                    }
                }
            }
            return best < float.MaxValue;
        }

        private bool IsClear(Rect rect) => !lots.Exists(lot => IsYardLot(lot) && YardPlan.Overlap(rect, RectOf(lot)));

        // ---------- Постройки двора на сцене ----------

        /// <summary>Поставить на сцену всё, что стоит во дворе по сохранению. Постройки старых игр — на местах прежних участков.</summary>
        private void CreateYardLots()
        {
            foreach (LotState state in new List<LotState>(State.lots))
            {
                BuildingData data = buildingDatabase != null ? buildingDatabase.GetById(state.buildingId) : null;
                if (data == null || !YardPlan.IsYard(data.lotSize) || GetLot(state.lotId) != null)
                {
                    continue;
                }
                if (!state.placed)
                {
                    YardPlan.Place old = yardPlan.FindPlace(state.lotId);
                    Vector2 point = old != null ? old.position : Vector2.zero;
                    if (old == null && !FindPlace(data.lotSize, Vector2.zero, out point))
                    {
                        Debug.LogWarning($"[Camp] Во дворе нет места для «{state.buildingId}» ({state.lotId})");
                    }
                    state.PutAt(point);
                }
                CreateYardLot(state, data);
            }
            YardChanged?.Invoke();
        }

        private BuildingLot CreateYardLot(LotState state, BuildingData data)
        {
            BuildingLot lot = Instantiate(yardLotTemplate, transform);
            lot.SetupYard(state.lotId, data.lotSize, yardPlan.SizeOf(data.lotSize));
            lot.transform.localPosition = new Vector3(state.x, 0f, state.z);
            lot.gameObject.SetActive(true);
            lots.Add(lot);
            return lot;
        }

        /// <summary>Постройки больше нет (отменили первую стройку) — двор на этом месте снова пуст.</summary>
        private void RemoveYardLot(BuildingLot lot)
        {
            lots.Remove(lot);
            if (Selected == lot)
            {
                ClearSelection();
            }
            if (NearbyLot == lot)
            {
                NearbyLot = null;
                NearbyLotChanged?.Invoke(null);
            }
            LotChanged?.Invoke(lot);
            Destroy(lot.gameObject);
            YardChanged?.Invoke();
        }

        // ---------- Поставить и перенести ----------

        /// <summary>Построить во дворе на выбранном месте. Подходить не нужно: место игрок указывает на экране.</summary>
        public bool TryBuildAt(BuildingData data, Vector2 point)
        {
            if (data == null || !YardPlan.IsYard(data.lotSize) || !CanBuildAnywhere(data).Ok ||
                CheckPlace(data.lotSize, point).Code != PlaceCheck.Ok)
            {
                return false;
            }
            BuildingLevel level = data.GetLevel(1);
            if (!Session.TryPayForCamp(level.cost))
            {
                return false;
            }
            int number = 1;
            while (State.Get(YardLotPrefix + number) != null)
            {
                number++;
            }
            LotState state = State.GetOrCreate(YardLotPrefix + number);
            state.buildingId = data.id;
            state.level = 0;
            state.PutAt(point);
            state.StartConstruction(1, BuildSeconds(level), DateTime.UtcNow);
            BuildingLot lot = CreateYardLot(state, data);
            AfterChange(lot, state);
            FreeHeroFrom(lot);
            YardChanged?.Invoke();
            CancelPlacement();
            Select(lot);
            return true;
        }

        /// <summary>Перенести постройку двора. На месте другой такого же размера — они меняются.</summary>
        public bool TryMoveAt(BuildingLot lot, Vector2 point)
        {
            if (CanLift(lot) != MoveCheck.Ok || !IsYardLot(lot))
            {
                return false;
            }
            PlaceResult check = CheckPlace(lot.Size, point, lot);
            if (!check.Fits)
            {
                return false;
            }
            LotState state = GetState(lot);
            if (check.Code == PlaceCheck.Swap)
            {
                LotState other = GetState(check.Other);
                point = new Vector2(other.x, other.z);
                other.PutAt(new Vector2(state.x, state.z));
                Put(check.Other, other);
            }
            state.PutAt(point);
            Put(lot, state);
            Debug.Log($"[Camp] Перестановка: {state.buildingId} ({lot.Id}) → {point}" +
                      (check.Code == PlaceCheck.Swap ? $", {check.Other.Building.id} — обратно" : string.Empty));
            CancelPlacement();
            AfterYardMove(lot);
            if (check.Code == PlaceCheck.Swap)
            {
                AfterYardMove(check.Other);
            }
            YardChanged?.Invoke();
            Session.NotifySurvivorsChanged();
            Session.Save();
            Select(lot);
            return true;
        }

        private static void Put(BuildingLot lot, LotState state) => lot.transform.localPosition = new Vector3(state.x, 0f, state.z);

        private void AfterYardMove(BuildingLot lot)
        {
            Physics.SyncTransforms();
            lot.PlayArrived();
            FreeHeroFrom(lot);
            LotMoved?.Invoke(lot, lot);
            LotChanged?.Invoke(lot);
        }

#if UNITY_EDITOR
        public void SetYardInEditor(YardPlan plan, BuildingLot template)
        {
            yardPlan = plan;
            yardLotTemplate = template;
        }
#endif
    }
}
