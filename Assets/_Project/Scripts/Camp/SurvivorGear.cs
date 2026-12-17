using System;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Куда выживший надевает вещь: 4 места экипировки (как у героя) и оружие.</summary>
    public enum GearSlot
    {
        None,
        Head,
        Body,
        Legs,
        Feet,
        Weapon,
    }

    /// <summary>Бонус вещи выжившему (строка в SurvivorSettings.gear).</summary>
    [Serializable]
    public class SurvivorGearBonus
    {
        public ItemData item;
        [Tooltip("Какой стат растёт")]
        public SurvivorStat stat = SurvivorStat.None;
        [Tooltip("На сколько")]
        public int bonus = 1;
        [Tooltip("Для оружия: сила в охране периметра")]
        [Min(0)] public int guardPower;
    }

    /// <summary>Правила вещей на выживших (без состояния).</summary>
    public static class SurvivorGear
    {
        /// <summary>Место вещи: оружие → Weapon, экипировка → по equipSlot, остальное нельзя надеть (None).</summary>
        public static GearSlot SlotOf(ItemData item)
        {
            if (item == null)
            {
                return GearSlot.None;
            }
            if (item.category == ItemCategory.Weapon)
            {
                return GearSlot.Weapon;
            }
            if (item.category != ItemCategory.Equipment)
            {
                return GearSlot.None;
            }
            switch (item.equipSlot)
            {
                case EquipmentSlot.Head: return GearSlot.Head;
                case EquipmentSlot.Body: return GearSlot.Body;
                case EquipmentSlot.Legs: return GearSlot.Legs;
                case EquipmentSlot.Feet: return GearSlot.Feet;
                default: return GearSlot.None;
            }
        }

        /// <summary>Все места по порядку (для окна вещей).</summary>
        public static readonly GearSlot[] Slots = { GearSlot.Head, GearSlot.Body, GearSlot.Legs, GearSlot.Feet, GearSlot.Weapon };

        public static string SlotKey(GearSlot slot) => "ui.gear.slot." + slot.ToString().ToLowerInvariant();
    }
}
