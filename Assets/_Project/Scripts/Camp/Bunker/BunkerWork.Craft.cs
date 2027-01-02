using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Вещи делают в комнатах: рецепты, цены и время — те же, что у построек фермы (<see cref="CraftRules"/>). В каждой клетке свой
    /// заказ, поэтому двойная мастерская делает две вещи сразу. Заказ идёт и при закрытой игре, готовое забирают нажатием.
    /// </summary>
    public partial class BunkerWork
    {
        private readonly HashSet<string> told = new HashSet<string>(); // о чём уже сказали «готово»

        /// <summary>Заказ только что готов.</summary>
        public event Action<CraftInfo> Crafted;

        /// <summary>Здесь делают вещи: Мастерская, Лазарет.</summary>
        public bool Crafts(string kind)
        {
            BuildingData building = rules.Room(kind)?.building;
            return building != null && building.recipes.Count > 0;
        }

        private LotState OrderAt(BunkerCell cell) => state.crafts.Find(c => c.lotId == cell.Id && c.HasCraft);
        private CraftInfo Info(LotState order, string kind) => CraftRules.Info(order, rules.Room(kind).building, hurry);

        /// <summary>Что делается именно в этой клетке.</summary>
        public CraftInfo CraftAt(BunkerCell cell) => cell.Open && OrderAt(cell) is { } order ? Info(order, cell.kind) : default;

        /// <summary>Заказы комнаты вместе с объединёнными: сначала готовые.</summary>
        public List<CraftInfo> CraftsOf(BunkerCell cell)
        {
            var list = new List<CraftInfo>();
            foreach (BunkerCell one in grid.Group(cell))
            {
                CraftInfo craft = CraftAt(one);
                if (craft.Active)
                {
                    list.Insert(craft.Ready ? 0 : list.Count, craft);
                }
            }
            return list;
        }

        private BunkerCell FreeBench(BunkerCell cell) => At(cell) != null ? null : grid.Group(cell).Find(c => OrderAt(c) == null); // пока улучшают, новое не начать

        public BuildCheckResult CanCraft(BunkerCell cell, CraftRecipe recipe) => CraftRules.Check(rules.Room(cell.kind)?.building, cell.level, FreeBench(cell) == null, recipe);

        public float CraftSeconds(BunkerCell cell, CraftRecipe recipe) => recipe.craftTimeSeconds / (1f + WorkBonus(cell));

        public bool Craft(BunkerCell cell, CraftRecipe recipe)
        {
            BunkerCell bench = FreeBench(cell);
            if (!CanCraft(cell, recipe).Ok || !CraftRules.Pay(recipe))
            {
                return false;
            }
            var order = new LotState { lotId = bench.Id };
            order.StartCraft(recipe.id, recipe.outputCount, CraftSeconds(cell, recipe) / hurry, DateTime.UtcNow); // скорость — по работникам сейчас
            state.crafts.Add(order);
            told.Remove(bench.Id);
            Touch();
            return true;
        }

        /// <summary>Забрать всё готовое, сколько влезет. Возвращает, что забрали.</summary>
        public List<(CraftRecipe recipe, int count)> CollectCrafts(BunkerCell cell)
        {
            var taken = new List<(CraftRecipe, int)>();
            foreach (BunkerCell one in grid.Group(cell))
            {
                LotState order = OrderAt(one);
                CraftInfo craft = CraftAt(one);
                int added = craft.Ready ? CraftRules.Take(order, craft) : 0;
                if (added > 0)
                {
                    taken.Add((craft.Recipe, added));
                }
            }
            if (taken.Count > 0)
            {
                state.crafts.RemoveAll(c => !c.HasCraft);
                Touch();
            }
            return taken;
        }

        /// <summary>Сказать о заказах, которые закончились. quiet — только запомнить: это было, пока игра была закрыта.</summary>
        private void TellCrafts(bool quiet)
        {
            foreach (LotState order in state.crafts)
            {
                if (order.CraftRemainingSeconds(DateTime.UtcNow) > 0f || !told.Add(order.lotId))
                {
                    continue;
                }
                CraftInfo craft = CraftAt(grid.Cell(order.lotId));
                if (!quiet && craft.Active)
                {
                    Crafted?.Invoke(craft);
                    Changed?.Invoke();
                }
            }
        }

        public ICraftPlace BenchOf(BunkerCell cell) => new Bench(this, cell);

        private sealed class Bench : ICraftPlace
        {
            private readonly BunkerWork work;
            private readonly BunkerCell cell;
            private readonly string kind;

            public Bench(BunkerWork owner, BunkerCell room)
            {
                work = owner;
                cell = room;
                kind = room.kind;
            }

            public BuildingData Building => work.rules.Room(kind).building;
            public int Level => cell.level;
            public bool Valid => cell.Open && cell.kind == kind && work.grid.Cell(cell.Id) == cell && work.Crafts(kind);
            public bool Near => true;
            public List<CraftInfo> Crafts => work.CraftsOf(cell);
            public List<SurvivorState> Workers => work.WorkersOf(cell);
            public float WorkBonus => work.WorkBonus(cell);
            public SurvivorState FreeHelper => work.WorkersOf(cell).Count < work.PlacesOf(cell) ? work.BestFreeWorker(cell) : null;
            public float BonusOf(SurvivorState survivor) => work.BonusOf(cell, survivor);
            public string HelperKey => "ui.bunker.craft.helper";
            public BuildCheckResult Check(CraftRecipe recipe) => work.CanCraft(cell, recipe);
            public float Seconds(CraftRecipe recipe) => work.CraftSeconds(cell, recipe);
            public bool Make(CraftRecipe recipe) => work.Craft(cell, recipe);
            public void Collect() => work.CollectCrafts(cell);
        }
    }
}
