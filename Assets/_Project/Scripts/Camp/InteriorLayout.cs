using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Мебель в интерьере: что, где (левый нижний угол в клетках), повёрнута ли.</summary>
    [Serializable]
    public class FurnitureState
    {
        public string id;
        public int x;
        public int y;
        public bool rotated;
    }

    /// <summary>Почему нельзя поставить / убрать мебель.</summary>
    public enum FurnitureCheck
    {
        Ok,
        NoInterior,
        OutOfBounds,
        Blocked,
        NotEnoughResources,
        TooFar,
        BedInUse,
        /// <summary>Такой мебели в лагере уже столько, сколько можно (FurnitureData.maxCount).</summary>
        MaxCount,
        /// <summary>Кроватей в этой постройке уже предел для её уровня (BuildingLevel.interiorBeds).</summary>
        BedLimit,
    }

    /// <summary>
    /// Сетка интерьера: размер — из уровня постройки (interiorWidth × interiorHeight), клетка (0,0) — дверь.
    /// Только расчёты над данными (без состояния).
    /// </summary>
    public static class InteriorLayout
    {
        public static readonly Vector2Int Door = Vector2Int.zero;

        public static bool HasInterior(BuildingLevel level) => level != null && level.interiorWidth > 0 && level.interiorHeight > 0;

        public static Vector2Int Size(BuildingLevel level) =>
            HasInterior(level) ? new Vector2Int(level.interiorWidth, level.interiorHeight) : Vector2Int.zero;

        /// <summary>Занятость клеток: -1 — свободно, -2 — дверь, иначе индекс мебели в state.furniture. ignore — эту мебель не считать.</summary>
        public static int[,] Occupancy(LotState state, BuildingData building, Vector2Int size, int ignore = -1)
        {
            var grid = new int[size.x, size.y];
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    grid[x, y] = -1;
                }
            }
            if (size.x > Door.x && size.y > Door.y)
            {
                grid[Door.x, Door.y] = -2;
            }
            for (int i = 0; i < state.furniture.Count; i++)
            {
                FurnitureState item = state.furniture[i];
                FurnitureData data = building.GetFurniture(item.id);
                if (data == null || i == ignore)
                {
                    continue;
                }
                Vector2Int footprint = data.Size(item.rotated);
                for (int x = item.x; x < item.x + footprint.x; x++)
                {
                    for (int y = item.y; y < item.y + footprint.y; y++)
                    {
                        if (x >= 0 && y >= 0 && x < size.x && y < size.y)
                        {
                            grid[x, y] = i;
                        }
                    }
                }
            }
            return grid;
        }

        /// <summary>Поместится ли мебель (границы, дверь, другая мебель). ignore — индекс самой этой мебели, когда её двигают.</summary>
        public static FurnitureCheck Fits(LotState state, BuildingData building, BuildingLevel level, FurnitureData data,
            int x, int y, bool rotated, int ignore = -1)
        {
            if (!HasInterior(level) || data == null)
            {
                return FurnitureCheck.NoInterior;
            }
            Vector2Int size = Size(level);
            Vector2Int footprint = data.Size(rotated);
            if (x < 0 || y < 0 || x + footprint.x > size.x || y + footprint.y > size.y)
            {
                return FurnitureCheck.OutOfBounds;
            }
            int[,] grid = Occupancy(state, building, size, ignore);
            for (int cx = x; cx < x + footprint.x; cx++)
            {
                for (int cy = y; cy < y + footprint.y; cy++)
                {
                    if (grid[cx, cy] != -1)
                    {
                        return FurnitureCheck.Blocked;
                    }
                }
            }
            return FurnitureCheck.Ok;
        }

        /// <summary>
        /// Место для мебели, которое закрывает клетку cell: сначала в том же положении, потом повёрнутой.
        /// Из нескольких — ближайшее к from (для новой мебели — к самой клетке).
        /// </summary>
        public static bool FindPlace(LotState state, BuildingData building, BuildingLevel level, FurnitureData data,
            Vector2Int cell, bool rotated, int ignore, Vector2Int from, out Vector2Int place, out bool turned)
        {
            place = default;
            turned = rotated;
            for (int pass = 0; pass < 2; pass++)
            {
                turned = pass == 0 ? rotated : !rotated;
                Vector2Int footprint = data.Size(turned);
                int best = int.MaxValue;
                for (int x = cell.x - footprint.x + 1; x <= cell.x; x++)
                {
                    for (int y = cell.y - footprint.y + 1; y <= cell.y; y++)
                    {
                        int far = Mathf.Abs(x - from.x) + Mathf.Abs(y - from.y);
                        if (far < best && Fits(state, building, level, data, x, y, turned, ignore) == FurnitureCheck.Ok)
                        {
                            best = far;
                            place = new Vector2Int(x, y);
                        }
                    }
                }
                if (best < int.MaxValue)
                {
                    return true;
                }
            }
            turned = rotated;
            return false;
        }

        /// <summary>Кроватей от мебели.</summary>
        public static int Beds(LotState state, BuildingData building)
        {
            int beds = 0;
            foreach (FurnitureState item in state.furniture)
            {
                FurnitureData data = building.GetFurniture(item.id);
                if (data != null)
                {
                    beds += data.beds;
                }
            }
            return beds;
        }

        /// <summary>Расставить count штук бесплатно, куда влезет (стоя, потом лёжа; снизу вверх, слева направо). Возвращает, сколько встало.</summary>
        public static int AutoPlace(LotState state, BuildingData building, BuildingLevel level, FurnitureData data, int count)
        {
            int placed = 0;
            Vector2Int size = Size(level);
            for (int pass = 0; pass < 2 && placed < count; pass++)
            {
                bool rotated = pass == 1;
                for (int y = 0; y < size.y && placed < count; y++)
                {
                    for (int x = 0; x < size.x && placed < count; x++)
                    {
                        if (Fits(state, building, level, data, x, y, rotated) == FurnitureCheck.Ok)
                        {
                            state.furniture.Add(new FurnitureState { id = data.id, x = x, y = y, rotated = rotated });
                            placed++;
                        }
                    }
                }
            }
            return placed;
        }
    }
}
