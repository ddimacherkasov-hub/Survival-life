using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>Общее форматирование текстов интерфейса базы (цены, время, типы участков).</summary>
    public static class UiFormat
    {
        private const string MissingColor = "#ff8a80";
        private const string WarningColor = "#ffb74d";

        /// <summary>«8 Дерево, 2 Ткань»; чего не хватает на складе — красным. Пусто — «бесплатно».</summary>
        public static string Cost(List<ItemStack> cost, GameSession session)
        {
            var builder = new StringBuilder();
            if (cost != null)
            {
                foreach (ItemStack stack in cost)
                {
                    if (stack == null || stack.IsEmpty)
                    {
                        continue;
                    }
                    if (builder.Length > 0)
                    {
                        builder.Append(", ");
                    }
                    string part = Loc.Format("ui.camp.cost_item", Loc.Get(stack.item.nameKey), stack.count);
                    bool enough = session == null || session.CountInStash(stack.item) >= stack.count;
                    if (enough)
                    {
                        builder.Append(part);
                    }
                    else
                    {
                        builder.Append("<color=").Append(MissingColor).Append('>').Append(part).Append("</color>");
                    }
                }
            }
            return builder.Length > 0 ? builder.ToString() : Loc.Get("ui.camp.free");
        }

        /// <summary>0:45, 5:00, 1:30:00 — без слов, одинаково на всех языках.</summary>
        public static string Time(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int h = total / 3600;
            int m = total / 60 % 60;
            int s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        public static string LotNameKey(LotSize size)
        {
            switch (size)
            {
                case LotSize.Large: return "ui.camp.lot_large";
                case LotSize.Perimeter: return "ui.camp.lot_perimeter";
                default: return "ui.camp.lot_small";
            }
        }

        /// <summary>Текст-предупреждение (оранжевый).</summary>
        public static string Warning(string text)
        {
            return "<color=" + WarningColor + ">" + text + "</color>";
        }
    }
}
