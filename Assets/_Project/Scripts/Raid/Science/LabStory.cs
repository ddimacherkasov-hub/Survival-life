using SurvivalLife.Camp;
using SurvivalLife.Save;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Сюжет «Карьера-4» в сохранении. Все ключи — счётчики <see cref="GameSession"/> и id заданий, не менять.
    /// Гермодверь — <see cref="LabSite.StatGate"/>, карта от лифта — <see cref="LiftCard.StatCard"/>.
    /// </summary>
    public static class LabStory
    {
        /// <summary>Завёл генератор на площадке.</summary>
        public const string StatPower = "lab_power_on";
        /// <summary>Сколько страниц журнала Хейла найдено; какие именно — lab_page:1…4 (номер этажа).</summary>
        public const string StatPages = "lab_pages", StatPage = "lab_page:";
        /// <summary>Про очищенную R-7 в рейде уже сказали.</summary>
        public const string StatSerumTold = "lab_serum_told";
        /// <summary>Последнее задание: за Восьмого Вилли получает очищенную R-7 — навсегда.</summary>
        public const string SerumQuest = "lab_eight";
        /// <summary>По странице на этажах −1…−4.</summary>
        public const int Pages = 4;

        /// <summary>Очищенная R-7 введена: вне боя здоровье само поднимается до половины.</summary>
        public static bool HasSerum
        {
            get
            {
                GameSession session = GameSession.Instance;
                return session != null && session.Camp.quests != null && session.Camp.quests.Exists(q => q.id == SerumQuest && q.status == QuestState.Claimed);
            }
        }
    }
}
