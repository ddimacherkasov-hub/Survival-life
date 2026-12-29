using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Готовность к «Последнему рубежу»: строки списка подготовки и общая оценка. Считает только то, что правда помогает в бою.
    /// Тексты строк: ui.stand.row.&lt;id&gt; — название, .have — что есть, .tip — что сделать.
    /// </summary>
    public class LastStandReadiness
    {
        public class Row
        {
            public string Id;
            public float Share;
            public float Weight;
            public string Have;
            public string Tip;
            public bool Done => Share >= 0.995f;
        }

        public readonly List<Row> Rows = new List<Row>();

        /// <summary>Общая готовность 0..1.</summary>
        public float Total { get; private set; }

        public static LastStandReadiness Of(CampController camp, GameSession session, LastStandSettings goals)
        {
            var result = new LastStandReadiness();

            float intact = 1f - camp.FenceDamageFraction;
            result.Add("fence", 0.2f, Part(camp.FenceLevel, goals.goalFence) * intact,
                Loc.Format("ui.stand.row.fence.have", camp.FenceLevel, Mathf.FloorToInt(intact * 100f)),
                Loc.Get(intact < 0.995f ? "ui.stand.row.fence.tip_repair" : "ui.stand.row.fence.tip"));

            int turrets = camp.DefenseLots().FindAll(l => camp.FirePower(l) > 0 && !camp.IsBroken(l)).Count;
            result.Add("turrets", 0.24f, Part(camp.TurretsPower, goals.goalTurretFire),
                Loc.Format("ui.stand.row.turrets.have", turrets, camp.TurretsPower, goals.goalTurretFire));

            List<SurvivorState> guards = camp.Guards;
            int healthy = guards.FindAll(g => !g.IsInjuredNow).Count;
            int want = Mathf.Min(goals.goalGuards, Mathf.Max(1, camp.MaxGuards));
            result.Add("guards", 0.16f, Part(healthy, want), Loc.Format("ui.stand.row.guards.have", healthy, want, camp.GuardsPower),
                Loc.Get(healthy < guards.Count ? "ui.stand.row.guards.tip_injured" : "ui.stand.row.guards.tip"));

            int mines = 0;
            for (int side = 0; side < 4; side++)
            {
                mines += camp.MinesLeft(side);
            }
            result.Add("mines", 0.12f, Part(mines, goals.goalMines), Loc.Format("ui.stand.row.mines.have", mines, goals.goalMines),
                camp.MinesUnlocked ? Loc.Get("ui.stand.row.mines.tip") : Loc.Format("ui.stand.row.mines.tip_locked", camp.MineWorkshopLevel));

            float magazines = 0f;
            int heals = 0;
            var guns = new HashSet<WeaponData>();
            var medicine = new HashSet<ItemData>();
            foreach (ItemStack stack in session.Carried)
            {
                WeaponData gun = stack != null && !stack.IsEmpty ? stack.item.weapon : null;
                if (gun != null && gun.ammoItem != null && guns.Add(gun))
                {
                    magazines += session.CountForCamp(gun.ammoItem) / (float)Mathf.Max(1, WeaponStats.Of(gun).Magazine);
                }
                CountHeal(stack);
            }
            foreach (ItemStack stack in session.Stash)
            {
                CountHeal(stack);
            }
            void CountHeal(ItemStack stack)
            {
                if (stack != null && !stack.IsEmpty && stack.item.category == ItemCategory.Medical && stack.item.healAmount > 0f && medicine.Add(stack.item))
                {
                    heals += session.CountForCamp(stack.item);
                }
            }
            result.Add("ammo", 0.14f, magazines / goals.goalMagazines, guns.Count == 0 ? Loc.Get("ui.stand.row.ammo.none")
                : Loc.Format("ui.stand.row.ammo.have", Mathf.FloorToInt(magazines), goals.goalMagazines));
            result.Add("heal", 0.06f, Part(heals, goals.goalHeals), Loc.Format("ui.stand.row.heal.have", heals, goals.goalHeals));

            float health = session.HeroHealth / Mathf.Max(1f, session.HeroMaxHealth);
            result.Add("hero", 0.04f, health, Loc.Format("ui.stand.row.hero.have", Mathf.RoundToInt(health * 100f)));

            ItemData wood = session.Items.GetById("wood"), metal = session.Items.GetById("metal");
            int haveWood = session.CountForCamp(wood), haveMetal = session.CountForCamp(metal);
            result.Add("supplies", 0.04f, (Part(haveWood, goals.goalWood) + Part(haveMetal, goals.goalMetal)) * 0.5f,
                Loc.Format("ui.stand.row.supplies.have", haveWood, goals.goalWood, haveMetal, goals.goalMetal));

            float sum = 0f;
            foreach (Row row in result.Rows)
            {
                result.Total += row.Share * row.Weight;
                sum += row.Weight;
            }
            result.Total /= sum;
            return result;
        }

        private static float Part(int have, int want) => have / (float)Mathf.Max(1, want);

        private void Add(string id, float weight, float share, string have, string tip = null) => Rows.Add(new Row
        {
            Id = id, Weight = weight, Share = Mathf.Clamp01(share), Have = have, Tip = tip ?? Loc.Get("ui.stand.row." + id + ".tip"),
        });
    }
}
