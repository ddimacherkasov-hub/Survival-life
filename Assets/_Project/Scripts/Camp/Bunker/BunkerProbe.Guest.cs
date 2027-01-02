using SurvivalLife.Localization;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Торговец в бункере: приходит по поверхности к гермодвери, спускается лифтом и встаёт за прилавок, потом уходит так же.
    /// Когда он здесь и что везёт, решает <see cref="TraderController"/>, здесь только вид.
    /// </summary>
    public partial class BunkerProbe
    {
        private const float Far = 7f; // за краем экрана

        [SerializeField] private TraderController trader;
        [SerializeField] private CharacterSkin traderSkin;
        [Tooltip("Здоровье Вилли и как заживает его рана")]
        [SerializeField] private Player.HeroProgressionSettings heroSettings;
        private bool leaves;

        public TraderController Trader => trader;
        /// <summary>Гость среди жителей; null — никого.</summary>
        public BunkerWalker Guest { get; private set; }
        /// <summary>Торговец приехал, и ему есть где торговать.</summary>
        public bool TraderHere => trader.IsHere && work.HasTradeRoom;

        /// <summary>Торговец уже за прилавком, с ним можно меняться.</summary>
        public bool Trades => TraderHere && Guest != null && Guest.AtOwn;

        private static BunkerSpot Outside => new BunkerSpot { At = new Vector3(BunkerSize.Reach + Far, 0f, 0.7f), Yaw = 180f, Floor = 0, DoingKey = "ui.bunker.walks", RoomKey = "building.trading_post.name" };

        private BunkerSpot Counter()
        {
            BunkerCell room = work.First("trade");
            return room == null ? null : Spot(s => s.Order == 0 && grid.Has(room, s));
        }

        /// <summary>Поставить торговца: walks — идёт с поверхности, иначе уже за прилавком (игру только что открыли).</summary>
        private void Welcome(bool walks)
        {
            BunkerSpot counter = TraderHere ? Counter() : null;
            if (counter == null || Guest != null || traderSkin == null)
            {
                return;
            }
            var who = new SurvivorState { id = "trader", name = "trader" };
            Guest = Enter(who, traderSkin, Loc.Get("ui.trader.title"), walks ? Outside : counter, false, 0);
            Guest.Work(counter, true);
            leaves = false;
        }

        private void Update()
        {
            if (Guest == null)
            {
                Welcome(trader.JustArrived);
            }
            else if (!TraderHere && !leaves)
            {
                leaves = true;
                Guest.Work(Outside, true);
            }
            else if (leaves && Guest.AtOwn)
            {
                people.Remove(Guest);
                Destroy(Guest.Shade.gameObject);
                Destroy(Guest.gameObject);
                Guest = null;
            }
        }

#if UNITY_EDITOR
        public void SetTraderInEditor(TraderController visitor, CharacterSkin skin, Player.HeroProgressionSettings hero)
        {
            heroSettings = hero;
            trader = visitor;
            traderSkin = skin;
        }
#endif
    }
}
