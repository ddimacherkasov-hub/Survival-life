using SurvivalLife.Localization;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Имена выживших. В сохранении (SurvivorState.name, отчёты) лежит имя латиницей из SurvivorSettings ("Walter"), на экране —
    /// его перевод: ключ survivor.walter.name. В старых сохранениях лежат прежние русские имена: они заменяются на новые на ходу,
    /// само сохранение не переписывается, внешность (SurvivorLooks) остаётся той же.
    /// </summary>
    public static class SurvivorNames
    {
        /// <summary>Имя для показа на языке игры. Незнакомое имя (дед, «#3») — как есть.</summary>
        public static string Show(string stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return stored;
            }
            string key = "survivor." + Key(stored).ToLowerInvariant() + ".name";
            string text = Loc.Get(key);
            return text == key ? stored : text;
        }

        /// <summary>Имя, под которым человек записан в SurvivorSettings и SurvivorLooks.</summary>
        public static string Key(string stored)
        {
            switch (stored)
            {
                case "Борис": return "Walter";
                case "Гриша": return "Greg";
                case "Игорь": return "Hank";
                case "Юра": return "Roy";
                case "Остап": return "Earl";
                case "Тарас": return "Dale";
                case "Степан": return "Clyde";
                case "Аня": return "Annie";
                case "Даша": return "Daisy";
                case "Катя": return "Carol";
                case "Маша": return "Molly";
                case "Таня": return "Tina";
                case "Уля": return "Rose";
                case "Яна": return "June";
                case "Злата": return "Sally";
                case "Егор": return "Eddie";
                case "Лёша": return "Leo";
                case "Никита": return "Nick";
                case "Паша": return "Pete";
                case "Саша": return "Sam";
                case "Федя": return "Ted";
                case "Матвей": return "Matt";
                case "Вера": return "Helen";
                case "Жанна": return "Jane";
                case "Зоя": return "Zoe";
                case "Оля": return "Holly";
                case "Рита": return "Ruth";
                case "Христя": return "Christie";
                case "Богдана": return "Donna";
                case "Оксана": return "Nora";
                default: return stored;
            }
        }
    }
}
