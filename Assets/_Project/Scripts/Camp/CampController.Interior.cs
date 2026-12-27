using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Интерьер построек (Дом): сетка клеток по уровню, мебель (кровати 1×2) ставит игрок, клетка (0,0) — дверь.
    /// Кровати Дома = кровати расставленной мебели. Дизайн — Docs/02_Design/Survivors.md (шаг 3.4).
    /// </summary>
    public partial class CampController
    {
        /// <summary>Интерьер построек изменился (мебель поставили / убрали).</summary>
        public event System.Action<BuildingLot> InteriorChanged;

        /// <summary>Есть ли у постройки интерьер на текущем (достроенном) уровне.</summary>
        public bool HasInterior(BuildingLot lot) => InteriorLayout.HasInterior(LevelData(GetState(lot)));

        public Vector2Int InteriorSize(BuildingLot lot) => InteriorLayout.Size(LevelData(GetState(lot)));

        public IReadOnlyList<FurnitureState> FurnitureOf(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? state.furniture : new List<FurnitureState>();
        }

        /// <summary>Какую мебель можно ставить.</summary>
        public IReadOnlyList<FurnitureData> FurnitureOptions(BuildingLot lot)
        {
            return lot != null && lot.Building != null ? lot.Building.interiorFurniture : new List<FurnitureData>();
        }

        public FurnitureData FurnitureDataOf(BuildingLot lot, FurnitureState item)
        {
            return lot != null && lot.Building != null && item != null ? lot.Building.GetFurniture(item.id) : null;
        }

        /// <summary>Индекс мебели в клетке, -1 — пусто, -2 — дверь.</summary>
        public int FurnitureAt(BuildingLot lot, int x, int y)
        {
            LotState state = GetState(lot);
            Vector2Int size = InteriorSize(lot);
            if (state == null || x < 0 || y < 0 || x >= size.x || y >= size.y)
            {
                return -1;
            }
            return InteriorLayout.Occupancy(state, lot.Building, size)[x, y];
        }

        /// <summary>Помещается ли мебель здесь (без цены и расстояния). ignore — индекс её самой, когда двигают.</summary>
        public FurnitureCheck FurnitureFits(BuildingLot lot, FurnitureData data, int x, int y, bool rotated, int ignore = -1)
        {
            LotState state = GetState(lot);
            return state == null || lot.IsEmpty ? FurnitureCheck.NoInterior
                : InteriorLayout.Fits(state, lot.Building, LevelData(state), data, x, y, rotated, ignore);
        }

        /// <summary>Место для мебели, накрывающее клетку (<see cref="InteriorLayout.FindPlace"/>).</summary>
        public bool FindFurniturePlace(BuildingLot lot, FurnitureData data, Vector2Int cell, bool rotated, int ignore,
            Vector2Int from, out Vector2Int place, out bool turned)
        {
            LotState state = GetState(lot);
            if (state == null || lot.IsEmpty || data == null)
            {
                place = default;
                turned = rotated;
                return false;
            }
            return InteriorLayout.FindPlace(state, lot.Building, LevelData(state), data, cell, rotated, ignore, from, out place, out turned);
        }

        /// <summary>Можно ли сейчас поставить ещё одну такую: предел, кровати по уровню, цена, герой рядом, есть ли где.</summary>
        public FurnitureCheck CanAddFurniture(BuildingLot lot, FurnitureData data)
        {
            FurnitureCheck rules = CheckFurnitureRules(lot, data);
            if (rules != FurnitureCheck.Ok)
            {
                return rules;
            }
            Vector2Int size = InteriorSize(lot);
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    if (FurnitureFits(lot, data, x, y, false) == FurnitureCheck.Ok || FurnitureFits(lot, data, x, y, true) == FurnitureCheck.Ok)
                    {
                        return CheckFurniturePrice(lot, data);
                    }
                }
            }
            return FurnitureCheck.OutOfBounds;
        }

        private FurnitureCheck CheckFurniturePrice(BuildingLot lot, FurnitureData data)
        {
            if (!Session.HasForCamp(data.cost))
            {
                return FurnitureCheck.NotEnoughResources;
            }
            return IsHeroNear(lot) ? FurnitureCheck.Ok : FurnitureCheck.TooFar;
        }

        /// <summary>Правила, не зависящие от места и цены: сколько такой мебели и кроватей можно.</summary>
        private FurnitureCheck CheckFurnitureRules(BuildingLot lot, FurnitureData data)
        {
            LotState state = GetState(lot);
            if (state == null || lot.IsEmpty || data == null || !lot.Building.interiorFurniture.Contains(data))
            {
                return FurnitureCheck.NoInterior;
            }
            if (data.maxCount > 0 && FurnitureCount(data.id) >= data.maxCount)
            {
                return FurnitureCheck.MaxCount;
            }
            BuildingLevel level = LevelData(state);
            if (data.beds > 0 && level != null && level.interiorBeds > 0 &&
                InteriorLayout.Beds(state, lot.Building) + data.beds > level.interiorBeds)
            {
                return FurnitureCheck.BedLimit;
            }
            return FurnitureCheck.Ok;
        }

        public FurnitureCheck CanPlaceFurniture(BuildingLot lot, FurnitureData data, int x, int y, bool rotated)
        {
            FurnitureCheck check = CheckFurnitureRules(lot, data);
            if (check == FurnitureCheck.Ok)
            {
                check = FurnitureFits(lot, data, x, y, rotated);
            }
            return check == FurnitureCheck.Ok ? CheckFurniturePrice(lot, data) : check;
        }

        public FurnitureCheck CanMoveFurniture(BuildingLot lot, int index, int x, int y, bool rotated)
        {
            LotState state = GetState(lot);
            if (state == null || lot.IsEmpty || index < 0 || index >= state.furniture.Count)
            {
                return FurnitureCheck.NoInterior;
            }
            FurnitureCheck fits = FurnitureFits(lot, lot.Building.GetFurniture(state.furniture[index].id), x, y, rotated, index);
            return fits != FurnitureCheck.Ok ? fits : IsHeroNear(lot) ? FurnitureCheck.Ok : FurnitureCheck.TooFar;
        }

        /// <summary>Передвинуть или повернуть стоящую мебель: бесплатно и сразу.</summary>
        public bool TryMoveFurniture(BuildingLot lot, int index, int x, int y, bool rotated)
        {
            if (CanMoveFurniture(lot, index, x, y, rotated) != FurnitureCheck.Ok)
            {
                return false;
            }
            FurnitureState item = GetState(lot).furniture[index];
            item.x = x;
            item.y = y;
            item.rotated = rotated;
            Debug.Log($"[Camp] Мебель {item.id} в {lot.Id} переставлена: ({x},{y}){(rotated ? " повёрнута" : string.Empty)}");
            OnInteriorChanged(lot);
            return true;
        }

        /// <summary>Поставить мебель (левый нижний угол — x, y) и списать цену. Герой — у постройки.</summary>
        public bool TryPlaceFurniture(BuildingLot lot, FurnitureData data, int x, int y, bool rotated)
        {
            if (CanPlaceFurniture(lot, data, x, y, rotated) != FurnitureCheck.Ok || !Session.TryPayForCamp(data.cost))
            {
                return false;
            }
            GetState(lot).furniture.Add(new FurnitureState { id = data.id, x = x, y = y, rotated = rotated });
            Debug.Log($"[Camp] Мебель {data.id} в {lot.Id}: ({x},{y}){(rotated ? " повёрнута" : string.Empty)}");
            OnInteriorChanged(lot);
            return true;
        }

        public FurnitureCheck CanRemoveFurniture(BuildingLot lot, int index)
        {
            LotState state = GetState(lot);
            if (state == null || index < 0 || index >= state.furniture.Count)
            {
                return FurnitureCheck.NoInterior;
            }
            FurnitureData data = lot.Building.GetFurniture(state.furniture[index].id);
            // Нельзя оставить выживших без кровати
            if (data != null && data.beds > 0 && State.bedCapacity - data.beds < State.SurvivorsInBeds)
            {
                return FurnitureCheck.BedInUse;
            }
            return IsHeroNear(lot) ? FurnitureCheck.Ok : FurnitureCheck.TooFar;
        }

        /// <summary>Убрать мебель: цена возвращается целиком — на склад, а что не влезло, в рюкзак.</summary>
        public bool TryRemoveFurniture(BuildingLot lot, int index)
        {
            if (CanRemoveFurniture(lot, index) != FurnitureCheck.Ok)
            {
                return false;
            }
            LotState state = GetState(lot);
            FurnitureState item = state.furniture[index];
            FurnitureData data = lot.Building.GetFurniture(item.id);
            state.furniture.RemoveAt(index);
            if (data != null)
            {
                foreach (ItemStack stack in data.cost)
                {
                    int added = Session.AddToStash(stack.item, stack.count);
                    if (added < stack.count)
                    {
                        Session.AddToCarried(stack.item, stack.count - added);
                    }
                }
            }
            Debug.Log($"[Camp] Убрана мебель {item.id} из {lot.Id}");
            OnInteriorChanged(lot);
            return true;
        }

        // ---------- Эффекты мебели (печь, стол, полки, верстак) ----------

        /// <summary>Сколько такой мебели стоит во всём лагере.</summary>
        public int FurnitureCount(string furnitureId)
        {
            int count = 0;
            foreach (var (_, data) in AllFurniture())
            {
                if (data.id == furnitureId)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Вся расставленная мебель в достроенных постройках.</summary>
        private IEnumerable<(LotState state, FurnitureData data)> AllFurniture()
        {
            if (State == null || buildingDatabase == null)
            {
                yield break;
            }
            foreach (LotState state in State.lots)
            {
                if (state.level < 1 || state.furniture.Count == 0)
                {
                    continue;
                }
                BuildingData building = buildingDatabase.GetById(state.buildingId);
                if (building == null)
                {
                    continue;
                }
                foreach (FurnitureState item in state.furniture)
                {
                    FurnitureData data = building.GetFurniture(item.id);
                    if (data != null)
                    {
                        yield return (state, data);
                    }
                }
            }
        }

        /// <summary>Дров на обогрев × (печи; без печи — 1).</summary>
        public float HeatingFactor
        {
            get
            {
                float factor = 1f;
                foreach (var (_, data) in AllFurniture())
                {
                    if (data.heatingFactor > 0f)
                    {
                        factor *= data.heatingFactor;
                    }
                }
                return factor;
            }
        }

        /// <summary>Настроение за приём пищи от уюта (стол, печь).</summary>
        public float FurnitureMoodPerMeal
        {
            get
            {
                float sum = 0f;
                foreach (var (_, data) in AllFurniture())
                {
                    sum += data.moodPerMeal;
                }
                return sum;
            }
        }

        /// <summary>Крафт быстрее на эту долю (верстак).</summary>
        public float FurnitureCraftBonus
        {
            get
            {
                float sum = 0f;
                foreach (var (_, data) in AllFurniture())
                {
                    sum += data.craftSpeedBonus;
                }
                return sum;
            }
        }

        /// <summary>Полки: прибавка к ящикам еды и воды.</summary>
        private (int food, int water) FurnitureBoxBonus()
        {
            int food = 0, water = 0;
            foreach (var (_, data) in AllFurniture())
            {
                food += data.foodBoxBonus;
                water += data.waterBoxBonus;
            }
            return (food, water);
        }

        private void OnInteriorChanged(BuildingLot lot)
        {
            RecalculateStorageCapacity(); // кровати, полки
            InteriorChanged?.Invoke(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
        }

        /// <summary>
        /// Постройки с интерьером, где мебель ещё не расставлялась (новая игра, сохранение до версии 8):
        /// бесплатно ставим кровати по survivorSlots уровня — столько же, сколько кроватей было раньше.
        /// </summary>
        private void EnsureInteriors()
        {
            foreach (LotState state in State.lots)
            {
                BuildingLevel level = LevelData(state);
                if (state.interiorReady || !InteriorLayout.HasInterior(level))
                {
                    continue;
                }
                BuildingData data = buildingDatabase.GetById(state.buildingId);
                FurnitureData bed = data != null ? data.interiorFurniture.Find(f => f != null && f.beds > 0) : null;
                if (bed != null && level.survivorSlots > 0)
                {
                    int need = Mathf.CeilToInt(level.survivorSlots / (float)bed.beds);
                    int placed = InteriorLayout.AutoPlace(state, data, level, bed, need);
                    Debug.Log($"[Camp] Интерьер {state.lotId}: расставлено кроватей {placed}");
                }
                state.interiorReady = true;
            }
        }
    }
}
