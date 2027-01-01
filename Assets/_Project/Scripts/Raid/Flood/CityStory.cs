using SurvivalLife.Camp;
using SurvivalLife.Save;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Сюжет Затопленного города в сохранении: что уже случилось и что решил игрок. Все ключи — счётчики <see cref="GameSession"/>, не менять.
    /// </summary>
    public static class CityStory
    {
        public const string LocationId = "flooded_city";
        /// <summary>Поговорил с Адой: мостки в порт открыты навсегда.</summary>
        public const string StatAda = "city_ada";
        /// <summary>Открыл шлюз рынка.</summary>
        public const string StatMarket = "city_market_sluice";
        /// <summary>Нашёл приказ Заказчика в щитовой плотины.</summary>
        public const string StatOrder = "city_order_page";
        /// <summary>Решение у главного затвора: 0 — ещё нет, <see cref="Drained"/> или <see cref="Kept"/>.</summary>
        public const string StatWater = "city_water";
        /// <summary>«Список Элиаса»: нашёл журнал в кассе; кто из пятерых спасён; говорил с Лукасом; сети (какие именно — city_net:1…3).</summary>
        public const string StatList = "city_list_page", StatMarta = "city_saved_marta", StatLucas = "city_saved_lucas",
            StatLucasMet = "city_lucas_met", StatNet = "city_net:", StatGordon = "city_saved_gordon", StatIrene = "city_saved_irene",
            StatBenno = "city_benno_token";
        /// <summary>Письмо Бенно: <see cref="LetterGiven"/> — отдал Марте, <see cref="LetterHidden"/> — сказал, что ничего не нашёл.</summary>
        public const string StatLetter = "city_letter";
        public const int LetterGiven = 1, LetterHidden = 2;
        /// <summary>«Вечерний рейс»: отстояли лодку, последние с крыш уехали. Список закончен.</summary>
        public const string StatEvening = "city_evening";
        /// <summary>Сколько сетей просит Лукас.</summary>
        public const int Nets = 3;
        /// <summary>Задание Ады про лодку: есть только у тех, кто оставил воду.</summary>
        public const string BoatQuest = "city_boat";
        public const int Drained = 1, Kept = 2;

        /// <summary>Все пятеро из списка: четверо спасены, жетон Бенно найден.</summary>
        public static bool ListDone => Is(StatMarta) && Is(StatLucas) && Is(StatGordon) && Is(StatIrene) && Is(StatBenno);

        /// <summary>Все дома, а последнего рейса ещё не было.</summary>
        public static bool EveningReady => ListDone && !Is(StatEvening);

        private static GameSession Session => GameSession.Instance;

        public static bool Is(string stat) => Session != null && Session.GetStat(stat) > 0;
        public static bool MetAda => Session != null && Session.GetStat(StatAda) > 0;
        public static int Water => Session != null ? Session.GetStat(StatWater) : 0;
        /// <summary>Воду спустили: город сухой, «Причал» ушёл с крыш.</summary>
        public static bool IsDry => Water == Drained;
        /// <summary>Воду оставили: «Причал» живёт на крышах и торгует с нами.</summary>
        public static bool IsKept => Water == Kept;

        /// <summary>Ада починила лодку: отдали ей доски, детали и топливо.</summary>
        public static bool BoatReady => Session != null && IsBoatReady(Session.Camp);

        /// <summary>Дорога к Научному комплексу открыта: тоннелем посуху или лодкой Ады.</summary>
        public static bool RoadOpen => Session != null && IsRoadOpen(Session.Camp);

        /// <summary>То же по лагерю из файла — для карточек прохождений в главном меню.</summary>
        public static bool IsRoadOpen(CampState camp)
        {
            int water = GameSession.StatOf(camp, StatWater);
            return water == Drained || water == Kept && IsBoatReady(camp);
        }

        private static bool IsBoatReady(CampState camp) =>
            camp.quests != null && camp.quests.Exists(q => q.id == BoatQuest && q.status == QuestState.Claimed);
    }
}
