using SurvivalLife.Combat;
using SurvivalLife.Items;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Обвесы прямо на стволе: рецепт, цена и нужный уровень — те же, что в Мастерской, но без ожидания, и подходить к ней не
    /// нужно. Занятая или улучшаемая Мастерская не мешает: важен только её достроенный уровень.
    /// </summary>
    public partial class CampController
    {
        /// <summary>Как сделать обвес: рецепт, чья это постройка и какой у неё сейчас уровень (0 — не построена).</summary>
        public struct PartOrder
        {
            public CraftRecipe Recipe;
            public BuildingData Building;
            public int Level;
            /// <summary>Такой же уже делается или ждёт в постройке (иначе пусто).</summary>
            public CraftInfo InWork;

            public bool Unlocked => Recipe != null && Level >= Recipe.minLevel;
        }

        public PartOrder OrderOf(ItemData part)
        {
            var order = new PartOrder();
            foreach (BuildingData data in Buildings.Buildings)
            {
                order.Recipe = data != null ? data.recipes.Find(r => r != null && r.output == part && r.upgradeFrom == null) : null;
                if (order.Recipe != null)
                {
                    order.Building = data;
                    order.Level = State.MaxBuiltLevel(data.id);
                    break;
                }
            }
            foreach (LotState state in State.lots)
            {
                BuildingLot lot = state.HasCraft ? GetLot(state.lotId) : null;
                CraftInfo craft = lot != null ? GetCraft(lot) : default;
                if (craft.Active && craft.Recipe.output == part)
                {
                    order.InWork = craft;
                    break;
                }
            }
            return order;
        }

        public bool TryCraftOnGun(WeaponData gun, ItemData part)
        {
            PartOrder order = OrderOf(part);
            return order.Unlocked && Session.CraftOnGun(gun, part, order.Recipe.cost);
        }
    }
}
