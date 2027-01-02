using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Что даёт комната вместе с теми, с кем она объединилась.</summary>
    public struct BunkerYield
    {
        public ItemData Item;
        public float PerHour;
        /// <summary>Сколько помещается до сбора.</summary>
        public int Room;
        /// <summary>Сколько целых можно забрать.</summary>
        public int Ready;

        public bool Active => Item != null;
    }

    /// <summary>
    /// Польза комнат: еда и вода копятся по часам (и при закрытой игре), забирают их нажатием; склады дают место. Числа — из построек
    /// фермы (<see cref="BunkerRules.RoomRule.building"/>). Сезонов под землёй нет. Вещи стройки — склад и рюкзак, как на ферме.
    /// </summary>
    public partial class BunkerWork
    {
        /// <summary>Штук в час от одной клетки; work — прибавка работников. Управляющий и курс появятся вместе с переездом.</summary>
        private float RateOf(string kind, int level, int together, float work)
        {
            BuildingLevel data = rules.LevelOf(kind, level);
            return data == null || data.producedItem == null ? 0f : CampController.HarvestRate(data, work, 0f, 0f) * (1f + rules.Merge(together));
        }

        private float RoomFor(string kind, int level, int together) => (rules.LevelOf(kind, level)?.productionCapacity ?? 0) * (1f + rules.Merge(together));

        public BunkerYield YieldOf(BunkerCell cell) => cell.Open && !string.IsNullOrEmpty(cell.kind) ? YieldOf(cell, cell.level) : default;

        /// <summary>То же, если поднять комнаты до level.</summary>
        public BunkerYield YieldOf(BunkerCell cell, int level)
        {
            ItemData item = rules.LevelOf(cell.kind, level)?.producedItem;
            if (item == null)
            {
                return default;
            }
            List<BunkerCell> group = grid.Group(cell);
            float stored = 0f;
            group.ForEach(c => stored += c.stored);
            return new BunkerYield
            {
                Item = item,
                PerHour = RateOf(cell.kind, level, group.Count, WorkBonus(cell)) * group.Count,
                Room = Mathf.FloorToInt(RoomFor(cell.kind, level, group.Count) * group.Count + 0.001f),
                Ready = Mathf.FloorToInt(stored + 0.001f),
            };
        }

        /// <summary>Досчитать накопленное и лечение до этого момента. Кто поправился по дороге, дальше снова работает.</summary>
        private void Accrue(long until)
        {
            for (int i = 0; i < 64; i++)
            {
                long healed = NextHealed();
                if (healed >= until)
                {
                    break;
                }
                Grow(healed);
                Mend(healed);
            }
            Grow(until);
            Mend(until);
        }

        private void Grow(long until)
        {
            long from = state.healUtcTicks > 0 ? state.healUtcTicks : until;
            foreach (BunkerCell cell in grid.Cells)
            {
                if (!cell.Open || rules.LevelOf(cell.kind, cell.level)?.producedItem == null)
                {
                    continue;
                }
                if (cell.sinceUtcTicks > 0 && until > cell.sinceUtcTicks)
                {
                    int together = grid.Group(cell).Count;
                    double grown = RateOf(cell.kind, cell.level, together, WorkBonus(cell, from)) * hurry * (until - cell.sinceUtcTicks) / TimeSpan.TicksPerHour;
                    cell.stored = Mathf.Max(cell.stored, (float)Math.Min(RoomFor(cell.kind, cell.level, together), cell.stored + grown));
                }
                // Только что построенную ставят с момента окончания стройки: раньше него ей считать нечего
                if (cell.sinceUtcTicks <= 0 || until > cell.sinceUtcTicks || cell.sinceUtcTicks > DateTime.UtcNow.Ticks)
                {
                    cell.sinceUtcTicks = until;
                }
            }
        }

        /// <summary>Забрать накопленное на склад, сколько влезет; остальное ждёт в комнате.</summary>
        public int Collect(BunkerCell cell)
        {
            Accrue(DateTime.UtcNow.Ticks);
            BunkerYield yield = YieldOf(cell);
            int added = yield.Ready > 0 ? Session.AddToStash(yield.Item, yield.Ready) : 0;
            if (added <= 0)
            {
                return 0;
            }
            float left = added;
            foreach (BunkerCell one in grid.Group(cell))
            {
                float take = Mathf.Min(left, one.stored);
                one.stored -= take;
                left -= take;
            }
            Session.AddStat(GameSession.StatHarvested, added, false);
            Store();
            return added;
        }

        // ---------- Склад и траты ----------

        /// <summary>Сколько места дадут склады, если поднять комнаты рядом с raised до level; null — как сейчас.</summary>
        public (int things, int food, int water, int ammo) StoreRoom(BunkerCell raised = null, int level = 0)
        {
            float things = 0f, food = 0f, water = 0f, ammo = 0f;
            foreach (BunkerCell cell in grid.Cells)
            {
                if (!cell.Open || string.IsNullOrEmpty(cell.kind))
                {
                    continue;
                }
                List<BunkerCell> group = grid.Group(cell);
                BuildingLevel data = rules.LevelOf(cell.kind, raised != null && group.Contains(raised) ? level : cell.level);
                if (data != null)
                {
                    float more = 1f + rules.Merge(group.Count);
                    things += data.storageCapacity * more;
                    food += data.foodCapacity * more;
                    water += data.waterCapacity * more;
                    ammo += data.ammoCapacity * more;
                }
            }
            return (Mathf.RoundToInt(things), Mathf.RoundToInt(food), Mathf.RoundToInt(water), Mathf.RoundToInt(ammo));
        }

        private void Resize()
        {
            (int things, int food, int water, int ammo) = StoreRoom();
            Session.SetStashCapacity(things, food, water, ammo);
        }

        public List<ItemStack> Stacks(List<BunkerRules.Price> cost) => cost.ConvertAll(p => new ItemStack(Session.Items.GetById(p.item), p.count));

        /// <summary>На склад, а что не влезло — в рюкзак: не пропадёт.</summary>
        private void Give(List<BunkerRules.Price> things)
        {
            foreach (ItemStack stack in Stacks(things))
            {
                int added = Session.AddToStash(stack.item, stack.count);
                if (added < stack.count)
                {
                    Session.AddToCarried(stack.item, stack.count - added);
                }
            }
        }
    }
}
