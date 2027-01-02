using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Торговый пост бункера: без него торговец под землю не приходит, с ним — чаще и с большим выбором, как на ферме.</summary>
    public partial class BunkerWork
    {
        private BuildingLevel Stall => First("trade") is { } cell ? rules.LevelOf(cell.kind, cell.level) : null;

        public bool HasTradeRoom => First("trade") != null;
        public float TraderIntervalFactor => Stall is { traderIntervalFactor: > 0f } post ? Mathf.Min(1f, post.traderIntervalFactor) : 1f;
        public int TraderExtraBarters => Stall?.traderExtraBarters ?? 0;
    }
}
