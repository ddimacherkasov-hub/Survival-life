using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Где делают вещи: постройка двора или комната бункера. Окно крафта (UI/CraftWindow) разницы не знает.</summary>
    public interface ICraftPlace
    {
        BuildingData Building { get; }
        int Level { get; }
        /// <summary>Ещё стоит и делает вещи; нет — окно закроется.</summary>
        bool Valid { get; }
        /// <summary>Вилли рядом. В бункере подходить не нужно.</summary>
        bool Near { get; }
        /// <summary>Что делается и что ждёт, пока заберут. У двойной мастерской заказов бывает два.</summary>
        List<CraftInfo> Crafts { get; }
        List<SurvivorState> Workers { get; }
        /// <summary>Ускорение от всех работников (0.5 = +50%).</summary>
        float WorkBonus { get; }
        /// <summary>Кого можно поставить в помощь; null — некого.</summary>
        SurvivorState FreeHelper { get; }
        float BonusOf(SurvivorState survivor);
        /// <summary>Как поставить помощника: ключ текста, {0} — кто, {1} — на сколько процентов быстрее.</summary>
        string HelperKey { get; }
        BuildCheckResult Check(CraftRecipe recipe);
        float Seconds(CraftRecipe recipe);
        bool Make(CraftRecipe recipe);
        /// <summary>Забрать готовое, сколько влезет.</summary>
        void Collect();
    }

    /// <summary>Правила крафта, одни на ферму и бункер: что идёт, можно ли начать, чем платим, куда уходит готовое.</summary>
    public static class CraftRules
    {
        private static GameSession Session => GameSession.Instance;

        /// <summary>hurry — во сколько раз быстрее идёт время (проба бункера).</summary>
        public static CraftInfo Info(LotState state, BuildingData building, float hurry = 1f)
        {
            CraftRecipe recipe = state != null && state.HasCraft && building != null ? building.GetRecipe(state.craftRecipeId) : null;
            if (recipe == null)
            {
                return default;
            }
            float remaining = state.CraftRemainingSeconds(DateTime.UtcNow);
            return new CraftInfo
            {
                Recipe = recipe,
                Count = state.craftCount,
                RemainingSeconds = remaining * hurry,
                Progress = state.craftDurationSeconds > 0f ? 1f - remaining / state.craftDurationSeconds : 1f,
            };
        }

        /// <summary>Можно ли начать. busy — место занято другим делом.</summary>
        public static BuildCheckResult Check(BuildingData building, int level, bool busy, CraftRecipe recipe)
        {
            if (building == null || recipe == null || !building.recipes.Contains(recipe))
            {
                return new BuildCheckResult(BuildCheck.WrongLot);
            }
            if (level < recipe.minLevel)
            {
                return new BuildCheckResult(BuildCheck.Requirement, new BuildingRequirement { building = building, level = recipe.minLevel });
            }
            if (recipe.needsEngineer && !NoraAtHome.IsHere)
            {
                return new BuildCheckResult(BuildCheck.EngineerNeeded);
            }
            if (busy)
            {
                return new BuildCheckResult(BuildCheck.LotBusy);
            }
            return new BuildCheckResult(Session.HasForCamp(recipe.cost) && (recipe.upgradeFrom == null || Session.CountOwned(recipe.upgradeFrom) > 0)
                ? BuildCheck.Ok : BuildCheck.NotEnoughResources);
        }

        /// <summary>Списать цену; улучшение забирает и саму вещь.</summary>
        public static bool Pay(CraftRecipe recipe)
        {
            if (!Session.TryPayForCamp(recipe.cost))
            {
                return false;
            }
            if (recipe.upgradeFrom != null)
            {
                Session.TakeForUpgrade(recipe.upgradeFrom);
            }
            return true;
        }

        /// <summary>Улучшенную вещь герой сразу надевает, если это место у него пустое. Обычный крафт идёт на склад.</summary>
        public static bool Wears(CraftInfo info) => info.Active && info.Recipe.upgradeFrom != null && Session.CanWearNow(info.Recipe.output);

        /// <summary>
        /// Есть куда забрать готовое: на героя или на склад. Когда получаем две вещи сразу (разборка оружия), на складе
        /// должно хватить места для обеих: частями их не отдаём.
        /// </summary>
        public static bool HasRoom(CraftInfo info)
        {
            if (!info.Active)
            {
                return false;
            }
            return info.Recipe.HasExtra
                ? Session.Fits(new[] { new ItemStack(info.Recipe.output, info.Count), info.Recipe.extraOutput })
                : Wears(info) || Session.FreeFor(info.Recipe.output) > 0;
        }

        /// <summary>Забрать готовое, сколько влезет. Забрали всё — заказ стирается. Возвращает, сколько штук.</summary>
        public static int Take(LotState state, CraftInfo info)
        {
            if (!info.Ready || !HasRoom(info))
            {
                return 0;
            }
            int added;
            if (Wears(info))
            {
                Session.Wear(info.Recipe.output);
                added = 1;
            }
            else
            {
                added = Session.AddToStash(info.Recipe.output, info.Count);
            }
            if (added <= 0)
            {
                return 0;
            }
            state.craftCount -= added;
            Session.AddStat(GameSession.StatCrafted, added, false);
            if (info.Recipe.HasExtra)
            {
                Session.AddToStash(info.Recipe.extraOutput.item, info.Recipe.extraOutput.count);
            }
            if (state.craftCount <= 0)
            {
                Session.AddStat(GameSession.StatCraftBatches, 1, false);
                state.ClearCraft();
            }
            Debug.Log($"[Camp] Забрано из крафта: {info.Recipe.output.id} ×{added} с {state.lotId}");
            return added;
        }
    }

    /// <summary>Крафт в постройке двора.</summary>
    public sealed class LotCraftPlace : ICraftPlace
    {
        private readonly CampController camp;
        private readonly BuildingLot lot;

        public LotCraftPlace(CampController controller, BuildingLot place)
        {
            camp = controller;
            lot = place;
        }

        public BuildingData Building => lot.Building;
        public int Level => lot.Level;
        public bool Valid => lot != null && !lot.IsEmpty && camp.RecipesOf(lot).Count > 0;
        public bool Near => camp.IsHeroNear(lot);
        public List<CraftInfo> Crafts => camp.GetCraft(lot) is { Active: true } craft ? new List<CraftInfo> { craft } : new List<CraftInfo>();
        public List<SurvivorState> Workers => camp.WorkersOf(lot);
        public float WorkBonus => camp.WorkBonus(lot);
        public SurvivorState FreeHelper => camp.BestFreeWorker(lot);
        public float BonusOf(SurvivorState survivor) => camp.WorkerBonus(survivor, camp.WorkStatOf(lot));
        public string HelperKey => "ui.craft.alone_free";
        public BuildCheckResult Check(CraftRecipe recipe) => camp.CanCraft(lot, recipe);
        public float Seconds(CraftRecipe recipe) => camp.CraftTime(lot, recipe);
        public bool Make(CraftRecipe recipe) => camp.TryCraft(lot, recipe);
        public void Collect() => camp.CollectCraft(lot);
    }
}
