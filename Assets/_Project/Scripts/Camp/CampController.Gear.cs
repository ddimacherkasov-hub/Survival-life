using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Что мешает поставить в охрану.</summary>
    public enum GuardCheck
    {
        Ok,
        NoWeapon,
        Full,
        AlreadyGuard,
        /// <summary>На вылазке или ранен.</summary>
        Busy,
    }

    /// <summary>
    /// Вещи на выживших и охрана периметра (шаг 3.5). Вещь берётся со склада и возвращается на склад;
    /// бонусы к статам — SurvivorSettings.gear. Охрана — до maxGuards, только с оружием; днём спят, ночью на постах (CampLife).
    /// </summary>
    public partial class CampController
    {
        // ---------- Вещи ----------

        /// <summary>Надетая вещь на месте (null — пусто).</summary>
        public ItemData GearIn(SurvivorState survivor, GearSlot slot)
        {
            if (survivor?.gear == null)
            {
                return null;
            }
            foreach (string id in survivor.gear)
            {
                ItemData item = Session.Items != null ? Session.Items.GetById(id) : null;
                if (item != null && SurvivorGear.SlotOf(item) == slot)
                {
                    return item;
                }
            }
            return null;
        }

        public bool HasWeapon(SurvivorState survivor) => GearIn(survivor, GearSlot.Weapon) != null;

        /// <summary>Что со склада можно надеть на это место (по порядку базы предметов).</summary>
        public List<ItemData> GearOptions(GearSlot slot)
        {
            var options = new List<ItemData>();
            if (Session.Items == null)
            {
                return options;
            }
            foreach (ItemData item in Session.Items.Items)
            {
                if (SurvivorGear.SlotOf(item) == slot && Session.CountInStash(item) > 0)
                {
                    options.Add(item);
                }
            }
            return options;
        }

        /// <summary>Следующая вещь для кнопки «Сменить»: после надетой по порядку базы, по кругу. null — нечего.</summary>
        public ItemData NextGearOption(SurvivorState survivor, GearSlot slot)
        {
            List<ItemData> options = GearOptions(slot);
            ItemData current = GearIn(survivor, slot);
            options.Remove(current);
            if (options.Count == 0)
            {
                return null;
            }
            if (current == null)
            {
                return options[0];
            }
            int currentIndex = IndexInDatabase(current);
            foreach (ItemData option in options)
            {
                if (IndexInDatabase(option) > currentIndex)
                {
                    return option;
                }
            }
            return options[0];
        }

        private int IndexInDatabase(ItemData item)
        {
            IReadOnlyList<ItemData> all = Session.Items.Items;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == item)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Надеть вещь со склада (надетая на этом месте возвращается на склад).</summary>
        public bool TryEquip(SurvivorState survivor, ItemData item)
        {
            GearSlot slot = SurvivorGear.SlotOf(item);
            if (survivor == null || slot == GearSlot.None || Session.CountInStash(item) <= 0 ||
                !State.survivors.Contains(survivor) || survivor.IsAway)
            {
                return false;
            }
            BeforeStatsChange(survivor);
            Session.RemoveFromStash(item, 1);
            ItemData old = GearIn(survivor, slot);
            if (old != null)
            {
                survivor.gear.Remove(old.id);
                Session.AddToStash(old, 1); // место на складе только что освободилось
            }
            survivor.gear ??= new List<string>();
            survivor.gear.Add(item.id);
            Debug.Log($"[Camp] {survivor.name} надел(а): {item.id}");
            AfterStatsChange(survivor);
            return true;
        }

        /// <summary>
        /// Подарок (раз за игру): первый, кого ставят в охрану без оружия, получает пистолет, на склад — патроны.
        /// «О, кое-что завалялось на складе». false — уже дарили, нечего дарить или выжившего нельзя занять.
        /// </summary>
        public bool TryGiveStarterWeapon(SurvivorState survivor)
        {
            ItemData weapon = survivorSettings != null ? survivorSettings.starterWeapon : null;
            if (State.starterWeaponGiven || weapon == null || survivor == null || !State.survivors.Contains(survivor) ||
                survivor.IsAway || HasWeapon(survivor) || SurvivorGear.SlotOf(weapon) != GearSlot.Weapon)
            {
                return false;
            }
            BeforeStatsChange(survivor);
            survivor.gear ??= new List<string>();
            survivor.gear.Add(weapon.id);
            AfterStatsChange(survivor);
            if (survivorSettings.starterAmmo != null && survivorSettings.starterAmmoCount > 0)
            {
                Session.AddToStash(survivorSettings.starterAmmo, survivorSettings.starterAmmoCount);
            }
            State.starterWeaponGiven = true;
            Debug.Log($"[Camp] {survivor.name}: стартовый пистолет со склада");
            Session.Save();
            return true;
        }

        public int StarterAmmoCount => survivorSettings != null && survivorSettings.starterAmmo != null ? survivorSettings.starterAmmoCount : 0;

        /// <summary>Снять вещь можно, если на складе есть место.</summary>
        public bool CanUnequip(SurvivorState survivor, GearSlot slot) =>
            GearIn(survivor, slot) != null && Session.StashFree > 0 && !survivor.IsAway;

        /// <summary>Снять вещь на склад. Сняли оружие у охранника — он уходит с поста.</summary>
        public bool TryUnequip(SurvivorState survivor, GearSlot slot)
        {
            if (!CanUnequip(survivor, slot))
            {
                return false;
            }
            BeforeStatsChange(survivor);
            ItemData item = GearIn(survivor, slot);
            survivor.gear.Remove(item.id);
            Session.AddToStash(item, 1);
            if (slot == GearSlot.Weapon && survivor.IsGuard)
            {
                survivor.job = string.Empty;
                Debug.Log($"[Camp] {survivor.name}: без оружия — снят(а) с охраны");
            }
            Debug.Log($"[Camp] {survivor.name} снял(а): {item.id}");
            AfterStatsChange(survivor);
            return true;
        }

        /// <summary>Выживший уходит из лагеря: вещи остаются на складе (сколько поместится).</summary>
        public void ReturnGear(SurvivorState survivor)
        {
            if (survivor?.gear == null)
            {
                return;
            }
            foreach (string id in survivor.gear)
            {
                ItemData item = Session.Items != null ? Session.Items.GetById(id) : null;
                if (item != null)
                {
                    Session.AddToStash(item, 1);
                }
            }
            survivor.gear.Clear();
        }

        /// <summary>Сколько стату добавляют вещи.</summary>
        public int GearBonus(SurvivorState survivor, SurvivorStat stat)
        {
            int bonus = 0;
            if (survivor?.gear == null || survivorSettings == null || stat == SurvivorStat.None)
            {
                return 0;
            }
            foreach (string id in survivor.gear)
            {
                SurvivorGearBonus row = survivorSettings.GearFor(Session.Items != null ? Session.Items.GetById(id) : null);
                if (row != null && row.stat == stat)
                {
                    bonus += row.bonus;
                }
            }
            return bonus;
        }

        /// <summary>Стат с вещами — им считаются работа и охрана.</summary>
        public int StatWithGear(SurvivorState survivor, SurvivorStat stat) =>
            survivor == null ? 0 : survivor.GetStat(stat) + GearBonus(survivor, stat);

        /// <summary>Бонус вещи для подписи («+1 смекалка»), null — без бонуса.</summary>
        public SurvivorGearBonus GearBonusOf(ItemData item) => survivorSettings != null ? survivorSettings.GearFor(item) : null;

        // Работник: производство до смены статов досчитывается по старой скорости
        private void BeforeStatsChange(SurvivorState survivor)
        {
            string lotId = survivor.WorkLotId;
            LotState state = lotId != null ? State.lots.Find(l => l.lotId == lotId) : null;
            if (state != null)
            {
                AccrueProduction(state, DateTime.UtcNow.Ticks);
            }
        }

        private void AfterStatsChange(SurvivorState survivor)
        {
            string lotId = survivor.WorkLotId;
            OnWorkersChanged(lotId != null ? GetLot(lotId) : null);
        }

        // ---------- Охрана ----------

        public int MaxGuards => survivorSettings != null ? survivorSettings.maxGuards : 0;

        /// <summary>Охранники по порядку (порядок = номер поста).</summary>
        public List<SurvivorState> Guards => State.survivors.FindAll(s => s.IsGuard);

        public GuardCheck CanGuard(SurvivorState survivor)
        {
            if (survivor.IsGuard)
            {
                return GuardCheck.AlreadyGuard;
            }
            if (survivor.IsAway || survivor.IsInjuredNow)
            {
                return GuardCheck.Busy;
            }
            if (!HasWeapon(survivor))
            {
                return GuardCheck.NoWeapon;
            }
            return Guards.Count >= MaxGuards ? GuardCheck.Full : GuardCheck.Ok;
        }

        /// <summary>Поставить в охрану (с прежней работы снимается).</summary>
        public bool TryMakeGuard(SurvivorState survivor)
        {
            if (survivor == null || CanGuard(survivor) != GuardCheck.Ok)
            {
                return false;
            }
            ClearJob(survivor);
            survivor.job = SurvivorState.GuardJob;
            Debug.Log($"[Camp] {survivor.name} в охране");
            OnWorkersChanged(null);
            return true;
        }

        public bool RemoveGuard(SurvivorState survivor)
        {
            if (survivor == null || !survivor.IsGuard)
            {
                return false;
            }
            survivor.job = string.Empty;
            OnWorkersChanged(null);
            return true;
        }

        /// <summary>Сила охранника: (меткость + сила с вещами) × вес + сила оружия.</summary>
        public int GuardPower(SurvivorState survivor)
        {
            if (survivor == null)
            {
                return 0;
            }
            float weight = survivorSettings != null ? survivorSettings.guardStatWeight : 1f;
            SurvivorGearBonus weapon = GearBonusOf(GearIn(survivor, GearSlot.Weapon));
            return Mathf.RoundToInt((StatWithGear(survivor, SurvivorStat.Aim) + StatWithGear(survivor, SurvivorStat.Strength)) * weight) +
                   (weapon != null ? weapon.guardPower : 0);
        }

        /// <summary>Сила охраны — сумма сил охранников (часть огня в ночном бою, этап 6).</summary>
        public int GuardsPower
        {
            get
            {
                int power = 0;
                foreach (SurvivorState guard in Guards)
                {
                    if (guard.IsInjuredNow)
                    {
                        continue; // раненый лежит, на пост не выходит
                    }
                    power += GuardPower(guard);
                }
                // Прожектор сторожевой вышки на заставе
                return Mathf.RoundToInt(power * (1f + GuardFireBonus));
            }
        }
    }
}
