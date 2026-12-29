using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Условия «Новой цивилизации»: Штаб, пять оборудованных аванпостов, управляющий, оборона фермы (забор, турели, охрана — одно
    /// условие) и отбитый рубеж. Тексты строк: ui.civ.row.&lt;id&gt; — название, .tip — что сделать.
    /// </summary>
    public static class CivilizationGoals
    {
        public const int Count = 5;

        public class Row
        {
            public string Id;
            public float Share;
            public string Have;
            public string Tip;
            public bool Done => Share >= 0.995f;
        }

        /// <summary>Сколько условий выполнено. Базы на сцене нет (рейд, меню) — 0.</summary>
        public static int CountDone()
        {
            CampController camp = Object.FindAnyObjectByType<CampController>();
            return camp != null && camp.Civilization != null ? Rows(camp).FindAll(r => r.Done).Count : 0;
        }

        public static List<Row> Rows(CampController camp)
        {
            CivilizationSettings goals = camp.Civilization;
            CampState state = GameSession.Instance.Camp;
            var outposts = camp.GetComponent<OutpostController>();
            var rows = new List<Row>();

            int hq = 0;
            foreach (LotState lot in state.lots)
            {
                hq = lot.buildingId == CampController.HqId ? Mathf.Max(hq, lot.level) : hq;
            }
            Add(rows, "hq", Part(hq, goals.goalHq), Loc.Format("ui.civ.row.hq.have", hq, goals.goalHq));

            // Точка без укреплений — уже половина дела
            int held = Mathf.Min(state.outposts.Count, goals.goalOutposts);
            int equipped = Mathf.Min(outposts.CountEquipped(goals.goalFort), goals.goalOutposts);
            float forts = 0f;
            foreach (OutpostState outpost in state.outposts)
            {
                forts += Part(outpost.fort, goals.goalFort);
            }
            Add(rows, "outposts", equipped >= goals.goalOutposts ? 1f : Mathf.Min(0.99f, (Part(held, goals.goalOutposts) + Mathf.Min(1f, forts / goals.goalOutposts)) * 0.5f),
                Loc.Format("ui.civ.row.outposts.have", held, goals.goalOutposts, equipped),
                hq < goals.goalHq && held >= outposts.Slots ? Loc.Get("ui.civ.row.outposts.tip_hq")
                : held < goals.goalOutposts ? Loc.Get("ui.civ.row.outposts.tip") : Loc.Format("ui.civ.row.outposts.tip_fort", goals.goalFort));

            SurvivorState manager = camp.Manager;
            Add(rows, "manager", manager != null ? 1f : 0f, manager != null ? manager.DisplayName : Loc.Get("ui.hq.manager_none"));

            int turrets = camp.DefenseLots().FindAll(l => camp.FirePower(l) > 0 && !camp.IsBroken(l)).Count;
            int guards = camp.Guards.FindAll(g => !g.IsInjuredNow).Count;
            float fence = Part(camp.FenceLevel, goals.goalFence), guns = Part(turrets, goals.goalTurrets), crew = Part(guards, goals.goalGuards);
            Add(rows, "defense", (fence + guns + crew) / 3f,
                Loc.Format("ui.civ.row.defense.have", camp.FenceLevel, goals.goalFence, turrets, goals.goalTurrets, guards, goals.goalGuards),
                Loc.Get("ui.civ.row.defense.tip_" + (fence < 1f ? "fence" : guns < 1f ? "turrets" : "guards")));

            bool won = state.legacy.stand.won;
            Add(rows, "stand", won ? 1f : 0f, Loc.Get(won ? "ui.civ.row.stand.won" : "ui.civ.row.stand.waits"));
            if (camp.DebugCivilizationReady)
            {
                rows.ForEach(r => r.Share = 1f);
            }
            return rows;
        }

        private static float Part(int have, int want) => Mathf.Clamp01(have / (float)Mathf.Max(1, want));

        private static void Add(List<Row> rows, string id, float share, string have, string tip = null) => rows.Add(new Row
        {
            Id = id, Share = Mathf.Clamp01(share), Have = have, Tip = tip ?? Loc.Get("ui.civ.row." + id + ".tip"),
        });
    }
}
