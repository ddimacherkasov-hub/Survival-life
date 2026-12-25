using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Promo
{
    /// <summary>
    /// Подарочные коды: Resources/PromoCodes.asset. САМИХ КОДОВ ЗДЕСЬ НЕТ И БЫТЬ НЕ ДОЛЖНО: репозиторий открытый.
    /// Лежат только отпечатки (SHA-256 с солью), подарок и срок. Код — 16 случайных знаков, по отпечатку его не подобрать.
    /// Новые коды — Survival Life → Promo Codes: список пишется в файл вне папки проекта.
    /// </summary>
    public class PromoBook : ScriptableObject
    {
        public const string ResourceName = "PromoCodes";
        public const int CodeLength = 16;
        /// <summary>32 знака, без похожих: нет O и 0, I и 1.</summary>
        public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

        // Русские буквы, которые выглядят как латинские: код могли набрать в другой раскладке
        private const string Cyrillic = "АВЕКМНРСТУХ";
        private const string Latin = "ABEKMHPCTYX";

        [Serializable]
        public class Entry
        {
            [Tooltip("Отпечаток кода. Он же лежит в сохранении у того, кто код ввёл, — не менять")]
            public string print;
            [Tooltip("Последний день, год-месяц-день (2027-03-31). Пусто — без срока")]
            public string lastDay;
            [Tooltip("Для себя: какая партия. Имена людей и сами коды не писать, репозиторий открытый")]
            public string note;
            public List<ItemStack> gifts = new List<ItemStack>();
        }

        [Tooltip("Случайная добавка к коду перед отпечатком. Поменять — все выданные коды перестанут работать")]
        public string salt;
        public List<Entry> entries = new List<Entry>();

        /// <summary>Код в том виде, в каком считается отпечаток: большие латинские буквы и цифры, без чёрточек и пробелов.</summary>
        public static string Normalize(string typed)
        {
            var code = new StringBuilder();
            foreach (char c in (typed ?? string.Empty).ToUpperInvariant())
            {
                int twin = Cyrillic.IndexOf(c);
                char plain = twin >= 0 ? Latin[twin] : c;
                if (char.IsLetterOrDigit(plain))
                {
                    code.Append(plain);
                }
            }
            return code.ToString();
        }

        public string PrintOf(string code)
        {
            using (var sha = new SHA256Managed()) // не SHA256.Create(): он ищет класс по имени, а сборка под телефон лишнее вырезает
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(salt + ":" + Normalize(code)));
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        /// <summary>Что даёт код; null — такого нет.</summary>
        public Entry Find(string typed)
        {
            if (Normalize(typed).Length != CodeLength)
            {
                return null;
            }
            string print = PrintOf(typed);
            return entries.Find(e => e.print == print);
        }

        /// <summary>Срок прошёл — по часам телефона. Срок с опечаткой считаем прошедшим: лучше заметить сразу.</summary>
        public static bool IsExpired(Entry entry, DateTime today)
        {
            if (string.IsNullOrEmpty(entry.lastDay))
            {
                return false;
            }
            return !DateTime.TryParseExact(entry.lastDay, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateTime last) || today.Date > last;
        }
    }
}
