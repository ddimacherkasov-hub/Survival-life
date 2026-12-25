using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Promo;
using UnityEngine;

namespace SurvivalLife.Save
{
    public enum PromoResult
    {
        Ok,
        /// <summary>Такого кода нет (или в нём опечатка).</summary>
        Wrong,
        /// <summary>В этом прохождении код уже вводили.</summary>
        Used,
        Expired,
        /// <summary>Подарок не влез на склад. Код не потрачен.</summary>
        NoRoom,
    }

    /// <summary>
    /// Подарочные коды (<see cref="PromoBook"/>). Введённые помнит само прохождение: CampState.usedCodes, отпечатки.
    /// Сервера у игры нет, поэтому на другом телефоне и в новой игре тот же код сработает ещё раз.
    /// </summary>
    public partial class GameSession
    {
        private PromoBook promoBook;

        /// <summary>Ввести код: подарок ложится на склад, игра сохраняется.</summary>
        public PromoResult RedeemCode(string typed, out List<ItemStack> gifts)
        {
            gifts = null;
            if (promoBook == null)
            {
                promoBook = Resources.Load<PromoBook>(PromoBook.ResourceName);
            }
            PromoBook.Entry entry = promoBook != null ? promoBook.Find(typed) : null;
            if (entry == null)
            {
                return PromoResult.Wrong;
            }
            if (Camp.usedCodes.Contains(entry.print))
            {
                return PromoResult.Used;
            }
            if (PromoBook.IsExpired(entry, DateTime.Now))
            {
                return PromoResult.Expired;
            }
            if (!Fits(entry.gifts))
            {
                return PromoResult.NoRoom;
            }
            Camp.usedCodes.Add(entry.print);
            foreach (ItemStack gift in entry.gifts)
            {
                AddToStash(gift.item, gift.count);
            }
            gifts = entry.gifts;
            Save();
            return PromoResult.Ok;
        }
    }
}
