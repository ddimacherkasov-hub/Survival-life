using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Вилли отбивает ночную орду на базе (<c>Camp/NightDefense</c>): его рюкзак и здоровье те же, что в рейде и на базе.
    /// В отличие от рейда вещи не «уходят»: во время боя рюкзак всё время переписывается из рук героя
    /// (<see cref="SyncDefense"/>), поэтому закрыть игру посреди боя не страшно, и потерять вещи тут нельзя.
    /// </summary>
    public partial class GameSession
    {
        // Что в рейдовый рюкзак не влезло: лежит на базе, пока герой дерётся
        private readonly List<ItemStack> defenseRest = new List<ItemStack>();

        /// <summary>Идёт бой за базу: рюкзак сейчас в руках у героя.</summary>
        public bool InDefense { get; private set; }

        /// <summary>
        /// Собрать героя к бою: дальше рюкзак берут <see cref="TakePendingLoadout"/> и <see cref="TakePendingSafe"/>
        /// (так делает Inventory, когда появляется герой). После появления героя — <see cref="ArmDefense"/>.
        /// </summary>
        public void PrepareDefense()
        {
            var loadout = new List<ItemStack>();
            defenseRest.Clear();
            if (database != null)
            {
                MeasurePack(null, loadout);
                foreach (ItemStack stack in carried)
                {
                    int left = stack.count;
                    foreach (ItemStack taken in loadout)
                    {
                        left -= taken.item == stack.item ? taken.count : 0;
                    }
                    if (left > 0)
                    {
                        defenseRest.Add(new ItemStack(stack.item, left));
                    }
                }
                // Аварийные патроны, как в рейде: без единого выстрела орду не отбить
                ItemData emergency = database.GetById(EmergencyAmmoId);
                int have = emergency != null ? CountCarried(emergency) : 0;
                if (emergency != null && have < EmergencyAmmo)
                {
                    Merge(loadout, emergency, EmergencyAmmo - have);
                }
            }
            raidSafe.Clear();
            raidSafe.AddRange(SafeStacks());
            pendingLoadout = loadout;
        }

        /// <summary>Герой появился: здоровье — какое есть, раненый раненым и дерётся.</summary>
        public void ArmDefense(Inventory pack, Health body)
        {
            pendingLoadout = null;
            raidSafe.Clear();
            InDefense = true;
            if (body != null)
            {
                body.SetCurrent(HeroHealth);
            }
            SyncDefense(pack, body);
        }

        /// <summary>Переписать рюкзак и раны из рук героя. На диск — отдельно (<see cref="Save"/>).</summary>
        public void SyncDefense(Inventory pack, Health body)
        {
            if (!InDefense || pack == null)
            {
                return;
            }
            carried.Clear();
            foreach (ItemStack stack in defenseRest)
            {
                Merge(carried, stack.item, stack.count);
            }
            foreach (ItemStack stack in pack.AllStacks)
            {
                if (stack != null && !stack.IsEmpty)
                {
                    Merge(carried, stack.item, stack.count);
                }
            }
            SetSafe(pack.Safe);
            if (body != null)
            {
                // Пока новичок не сходил в первые рейды, раны не остаются — как после рейда
                SetWounds(GetStat(StatRaids) > FreeRaids ? HeroMaxHealth - body.Current : 0f, DateTime.UtcNow.Ticks);
            }
        }

        /// <summary>Бой кончился: последний раз переписать рюкзак. Упал — раны как после гибели, но вещи все на месте.</summary>
        public void EndDefense(Inventory pack, Health body)
        {
            if (!InDefense)
            {
                return;
            }
            SyncDefense(pack, body);
            InDefense = false;
            defenseRest.Clear();
            HeroWoundsChanged?.Invoke();
            CarriedChanged?.Invoke();
        }

        /// <summary>
        /// Добрать со склада до своего набора прямо в бою (герой у Склада). Возвращает, сколько штук взял.
        /// </summary>
        public int RefillDefense(Inventory pack)
        {
            if (!InDefense || pack == null)
            {
                return 0;
            }
            EnsureKit();
            int moved = 0;
            var wanted = new Dictionary<ItemData, int>(kit);
            foreach (ItemStack stack in new List<ItemStack>(pack.AllStacks))
            {
                // Патроны к стволам в руках — хоть три магазина, даже если в наборе их нет (ствол принёс из рейда)
                WeaponData gun = stack != null && !stack.IsEmpty ? stack.item.weapon : null;
                if (gun != null && gun.ammoItem != null)
                {
                    wanted.TryGetValue(gun.ammoItem, out int have);
                    wanted[gun.ammoItem] = Mathf.Max(have, gun.magazineSize * 3);
                }
            }
            foreach (KeyValuePair<ItemData, int> pair in wanted)
            {
                ItemData item = pair.Key;
                bool supply = item.category == ItemCategory.Ammo || item.category == ItemCategory.Medical ||
                              item.category == ItemCategory.Throwable;
                int want = supply ? Mathf.Min(pair.Value - pack.Count(item), CountInStash(item)) : 0;
                if (want <= 0)
                {
                    continue;
                }
                int added = pack.Add(item, want);
                if (added > 0)
                {
                    RemoveFromStash(item, added);
                    moved += added;
                }
            }
            return moved;
        }
    }
}
