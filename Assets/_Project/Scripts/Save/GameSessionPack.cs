using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Items;
using SurvivalLife.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Рюкзак героя на базе: что при нём, то он и возьмёт в рейд. После рейда снаряжение остаётся у героя,
    /// а добычу и лишнее одна кнопка уносит на склад (<see cref="UnloadLoot"/>).
    /// «Набор» — сколько чего игрок хочет носить с собой: по нему отличаем своё от добычи и пополняем со склада
    /// (<see cref="Refill"/>), в том числе после смерти. Набор меняется, только когда игрок сам перекладывает вещи,
    /// и по оружию с бронёй, с которыми герой вернулся.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Ячеек рейдового рюкзака (без патронов). Должно совпадать с Inventory в сцене рейда.</summary>
        public const int RaidBackpackSlots = 12;
        /// <summary>Ячеек подсумка для патронов. Должно совпадать с Inventory в сцене рейда.</summary>
        public const int RaidPouchSlots = 6;

        private const string EmergencyAmmoId = "ammo_pistol";

        // Набор новой игры и старых сохранений
        [NoAutoStaticsCleanup] private static readonly (string id, int count)[] DefaultKit =
        {
            ("ammo_pistol", 48), ("bandage", 2), ("medkit", 1), ("grenade", 2),
        };

        private readonly Dictionary<ItemData, int> kit = new Dictionary<ItemData, int>();
        private bool kitReady;

        /// <summary>Сколько места занимает рюкзак героя.</summary>
        public class PackUse
        {
            /// <summary>Что герой наденет: индекс = (int)EquipmentSlot.</summary>
            public readonly ItemData[] Worn = new ItemData[5];
            /// <summary>Что не занимает ячеек: надетое и стволы в слотах.</summary>
            public readonly HashSet<ItemData> OnHero = new HashSet<ItemData>();
            public int Weapons;
            public int Backpack;
            public int Pouch;
        }

        /// <summary>
        /// Ячеек рейдового рюкзака с навыком героя «Грузоподъёмность» (+1 за каждые 5 очков, до +4) — как считает
        /// PlayerSkills в рейде. Значение навыка — после HeroProgress.SetSettings (на базе его вызывает кнопка «Герой»).
        /// </summary>
        public int RaidBackpackCapacity => RaidBackpackSlots + CarryBonusSlots;

        /// <summary>Сколько ячеек рюкзака добавляет «Грузоподъёмность».</summary>
        public int CarryBonusSlots => Mathf.FloorToInt(HeroProgress.Instance.Value(HeroSkills.Carry) + 0.001f);

        /// <summary>Снаряжение для рейда: оружие, патроны, медицина, броски, экипировка. Остальное — добыча.</summary>
        public static bool IsRaidItem(ItemData item)
        {
            return item != null && (item.category == ItemCategory.Weapon || item.category == ItemCategory.Ammo ||
                                    item.category == ItemCategory.Medical || item.category == ItemCategory.Throwable ||
                                    item.category == ItemCategory.Equipment) &&
                   item.id != Inventory.StarterWeaponId; // бесплатный пистолет и так всегда с героем
        }

        /// <summary>Надевается на героя (шлем, броня, штаны, ботинки).</summary>
        public static bool IsWearable(ItemData item)
        {
            return item != null && item.category == ItemCategory.Equipment && item.equipSlot != EquipmentSlot.None;
        }

        /// <summary>Сколько ячеек займёт столько штук.</summary>
        public static int SlotsFor(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return 0;
            }
            int stack = Mathf.Max(1, item.maxStack);
            return (count + stack - 1) / stack;
        }

        /// <summary>Сколько этого предмета в рюкзаке героя.</summary>
        public int CountCarried(ItemData item)
        {
            ItemStack stack = carried.Find(s => s.item == item);
            return stack != null ? stack.count : 0;
        }

        // ---------- Место ----------

        /// <summary>
        /// Занято сейчас. Надетое (по вещи на слот) и стволы в слотах оружия (до трёх) ячеек не занимают.
        /// Рюкзак может быть забит сверх меры: лишнее останется на базе.
        /// </summary>
        public PackUse GetPackUse() => MeasurePack(null, null);

        /// <summary>Сколько штук предмета ещё влезет в рюкзак героя (склад не учитывает).</summary>
        public int PackRoom(ItemData item)
        {
            if (item == null)
            {
                return 0;
            }
            PackUse use = MeasurePack(item, null);
            int free = FreeCells(use, item) * Mathf.Max(1, item.maxStack);
            return Mathf.Max(0, free + (GoesOnHero(use, item) ? 1 : 0) - CountCarried(item));
        }

        private int FreeCells(PackUse use, ItemData item)
        {
            return Mathf.Max(0, item.category == ItemCategory.Ammo ? RaidPouchSlots - use.Pouch : RaidBackpackCapacity - use.Backpack);
        }

        /// <summary>Одна штука встанет в свободный слот: наденется или попадёт под руку.</summary>
        private static bool GoesOnHero(PackUse use, ItemData item)
        {
            return IsWearable(item) ? use.Worn[(int)item.equipSlot] == null
                : Inventory.IsSlotWeapon(item) && use.Weapons < Inventory.WeaponSlotCount;
        }

        /// <summary>Разложить рюкзак как в рейде. В <paramref name="fits"/> — что влезло, в порядке укладки.</summary>
        private PackUse MeasurePack(ItemData exclude, List<ItemStack> fits)
        {
            var use = new PackUse();
            foreach (ItemData item in PackOrder())
            {
                if (item == exclude || item.IsStory)
                {
                    continue; // сюжетное места не занимает и в рейд не идёт: ждёт на базе, пока не разгрузят
                }
                int count = CountCarried(item);
                int onHero = GoesOnHero(use, item) ? 1 : 0;
                int inCells = count - onHero;
                int fit = onHero + Mathf.Min(inCells, FreeCells(use, item) * Mathf.Max(1, item.maxStack));
                if (fits != null && fit > 0)
                {
                    fits.Add(new ItemStack(item, fit));
                }
                if (onHero > 0)
                {
                    use.OnHero.Add(item);
                }
                if (onHero > 0 && IsWearable(item))
                {
                    use.Worn[(int)item.equipSlot] = item;
                }
                else
                {
                    use.Weapons += onHero;
                }
                if (item.category == ItemCategory.Ammo)
                {
                    use.Pouch += SlotsFor(item, inCells);
                }
                else
                {
                    use.Backpack += SlotsFor(item, inCells);
                }
            }
            return use;
        }

        /// <summary>Что при герое: сначала свой набор, потом остальное снаряжение, в конце добыча. Внутри — как в базе предметов, броня — от крепкой к слабой: наденется лучшая.</summary>
        private List<ItemData> PackOrder()
        {
            EnsureKit();
            var order = new List<ItemData>();
            if (database == null)
            {
                return order;
            }
            // База уже разложена по категориям, а броня есть только у экипировки — остальное остаётся на своих местах
            List<ItemData> all = database.Items.Where(i => i != null).OrderBy(i => i.category).ThenByDescending(i => i.armor).ToList();
            for (int rank = 0; rank < 3; rank++)
            {
                foreach (ItemData item in all)
                {
                    if (CountCarried(item) > 0 &&
                        rank == (!IsRaidItem(item) ? 2 : kit.ContainsKey(item) ? 0 : 1))
                    {
                        order.Add(item);
                    }
                }
            }
            return order;
        }

        // ---------- Переложить ----------

        /// <summary>Со склада в рюкзак — сколько есть и сколько влезет. Броня меняется местами с надетой. Возвращает, сколько взяли.</summary>
        public int MoveToPack(ItemData item, int count)
        {
            if (!IsRaidItem(item))
            {
                return 0;
            }
            EnsureKit();
            count = SwapWorn(item) ? 1 : TakeFromStash(item, count);
            if (count > 0)
            {
                kit[item] = Mathf.Max(KitCount(item), CountCarried(item));
                ForgetReplaced(item);
                CarriedChanged?.Invoke();
            }
            return count;
        }

        /// <summary>Эта броня встанет вместо надетой: место в рюкзаке для неё не нужно.</summary>
        public bool CanSwapWorn(ItemData item) =>
            IsWearable(item) && CountCarried(item) == 0 && carried.Exists(s => !s.IsEmpty && IsWearable(s.item) && s.item.equipSlot == item.equipSlot);

        /// <summary>Надеть броню со склада вместо той, что на этом месте: прежняя уходит на склад и не занимает ячейку рюкзака.</summary>
        private bool SwapWorn(ItemData item)
        {
            if (!CanSwapWorn(item) || RemoveFromStash(item, 1) == 0)
            {
                return false;
            }
            List<ItemData> worn = carried.Where(s => IsWearable(s.item) && s.item.equipSlot == item.equipSlot).Select(s => s.item).ToList();
            foreach (ItemData old in worn)
            {
                PutToStash(old, CountCarried(old));
            }
            Merge(carried, item, 1);
            return true;
        }

        /// <summary>Из рюкзака на склад — сколько влезет. Возвращает, сколько положили.</summary>
        public int MoveToStash(ItemData item, int count)
        {
            EnsureKit();
            count = PutToStash(item, count);
            if (count > 0)
            {
                SetKit(item, Mathf.Min(KitCount(item), CountCarried(item)));
                CarriedChanged?.Invoke();
            }
            return count;
        }

        private int TakeFromStash(ItemData item, int count)
        {
            count = RemoveFromStash(item, Mathf.Min(count, PackRoom(item)));
            if (count > 0)
            {
                Merge(carried, item, count);
            }
            return count;
        }

        private int PutToStash(ItemData item, int count)
        {
            ItemStack stack = carried.Find(s => s.item == item);
            if (stack == null)
            {
                return 0;
            }
            count = Mathf.Min(count, Mathf.Min(stack.count, FreeFor(item)));
            if (count <= 0)
            {
                return 0;
            }
            // Сначала из рюкзака: склад сообщит об изменении, и окна уже покажут верные числа
            stack.count -= count;
            if (stack.count <= 0)
            {
                carried.Remove(stack);
            }
            return AddToStash(item, count);
        }

        // ---------- Улучшение брони ----------

        /// <summary>Сколько таких вещей всего: при герое и на складе.</summary>
        public int CountOwned(ItemData item) => CountCarried(item) + CountInStash(item);

        /// <summary>Отдать вещь в Мастерскую: сначала ту, что при герое, иначе со склада. false — нет ни там, ни там.</summary>
        public bool TakeForUpgrade(ItemData item)
        {
            EnsureKit();
            ItemStack stack = carried.Find(s => s.item == item);
            if (stack == null)
            {
                return RemoveFromStash(item, 1) > 0;
            }
            stack.count--;
            if (stack.count <= 0)
            {
                carried.Remove(stack);
            }
            SetKit(item, Mathf.Min(KitCount(item), CountCarried(item)));
            CarriedChanged?.Invoke();
            return true;
        }

        /// <summary>При герое нет ничего на это место — улучшенная вещь сразу наденется.</summary>
        public bool CanWearNow(ItemData item)
        {
            return IsWearable(item) && !carried.Exists(s => !s.IsEmpty && IsWearable(s.item) && s.item.equipSlot == item.equipSlot);
        }

        /// <summary>Надеть на героя готовую вещь, минуя склад.</summary>
        public void Wear(ItemData item)
        {
            EnsureKit();
            Merge(carried, item, 1);
            kit[item] = 1;
            ForgetReplaced(item);
            CarriedChanged?.Invoke();
        }

        // ---------- Добыча ----------

        /// <summary>Сколько этого предмета лишнего при герое: добыча целиком, снаряжение — сверх набора.</summary>
        public int LootCount(ItemData item)
        {
            EnsureKit();
            return Mathf.Max(0, CountCarried(item) - (IsRaidItem(item) ? KitCount(item) : 0));
        }

        /// <summary>Сколько всего штук унесёт на склад «Сложить добычу».</summary>
        public int LootTotal
        {
            get
            {
                int total = 0;
                foreach (ItemStack stack in carried)
                {
                    total += LootCount(stack.item);
                }
                return total;
            }
        }

        /// <summary>Какие ящики не принимают принесённую добычу: полны именно они, а не весь склад.</summary>
        public List<StashBox> FullForLoot()
        {
            var result = new List<StashBox>();
            foreach (ItemStack stack in carried)
            {
                if (LootCount(stack.item) > 0 && FreeFor(stack.item) <= 0 && !result.Contains(stack.item.Box))
                {
                    result.Add(stack.item.Box);
                }
            }
            return result;
        }

        /// <summary>Влезет ли на склад хоть что-то из добычи.</summary>
        public bool CanUnloadLoot => carried.Exists(stack => LootCount(stack.item) > 0 && FreeFor(stack.item) > 0);

        /// <summary>Добычу и лишнее — на склад (сколько влезет, остальное остаётся). Возвращает, сколько положено.</summary>
        public int UnloadLoot()
        {
            // Приоритет разгрузки (плейтест 17–18.12): сначала то, что лежит в своих ящиках (еда, вода, патроны — у них
            // своё место), потом в общий склад — то, чего на складе меньше всего: дерево при нуле раньше, чем ткань при 99.
            var order = new List<ItemStack>(carried);
            order.Sort((a, b) => UnloadRank(a).CompareTo(UnloadRank(b)));
            int moved = 0;
            foreach (ItemStack stack in order)
            {
                moved += PutToStash(stack.item, LootCount(stack.item));
            }
            if (moved > 0)
            {
                CarriedChanged?.Invoke();
                Save();
            }
            return moved;
        }

        /// <summary>Порядок разгрузки: меньше — раньше. Ящики — первыми, в общий склад — сначала то, чего меньше.</summary>
        private int UnloadRank(ItemStack stack) => stack.item.Box != StashBox.General ? -1 : CountInStash(stack.item);

        // ---------- Набор ----------

        /// <summary>Чего из набора не хватает, оно есть на складе и влезет.</summary>
        public bool CanRefill
        {
            get
            {
                EnsureKit();
                foreach (KeyValuePair<ItemData, int> pair in kit)
                {
                    if (pair.Value > CountCarried(pair.Key) && CountInStash(pair.Key) > 0 && PackRoom(pair.Key) > 0)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>Добрать со склада до набора. Возвращает, сколько взяли.</summary>
        public int Refill()
        {
            EnsureKit();
            int moved = 0;
            foreach (KeyValuePair<ItemData, int> pair in new List<KeyValuePair<ItemData, int>>(kit))
            {
                moved += TakeFromStash(pair.Key, pair.Value - CountCarried(pair.Key));
            }
            if (moved > 0)
            {
                CarriedChanged?.Invoke();
                Save();
            }
            return moved;
        }

        private int KitCount(ItemData item) => item != null && kit.TryGetValue(item, out int count) ? count : 0;

        private void SetKit(ItemData item, int count)
        {
            if (count > 0)
            {
                kit[item] = count;
            }
            else
            {
                kit.Remove(item);
            }
        }

        /// <summary>Взял другой ствол или броню — прежние, которых при герое нет, больше не часть набора.</summary>
        private void ForgetReplaced(ItemData item)
        {
            if (!IsWearable(item) && !Inventory.IsSlotWeapon(item))
            {
                return;
            }
            int same = 0;
            var missing = new List<ItemData>();
            foreach (ItemData other in kit.Keys)
            {
                bool sameSlot = IsWearable(item) ? IsWearable(other) && other.equipSlot == item.equipSlot : Inventory.IsSlotWeapon(other);
                if (!sameSlot)
                {
                    continue;
                }
                same++;
                if (CountCarried(other) == 0)
                {
                    missing.Add(other);
                }
            }
            int limit = IsWearable(item) ? 1 : Inventory.WeaponSlotCount;
            for (int i = 0; i < missing.Count && same > limit; i++, same--)
            {
                kit.Remove(missing[i]);
            }
        }

        private void EnsureKit()
        {
            if (kitReady || database == null)
            {
                return;
            }
            kitReady = true;
            foreach ((string id, int count) in DefaultKit)
            {
                ItemData item = database.GetById(id);
                if (item != null)
                {
                    kit[item] = count;
                }
            }
            // Старое сохранение: ствол с патронами и броня из неразгруженного рюкзака — свои, а не добыча
            var use = new PackUse();
            foreach (ItemData item in database.Items)
            {
                if (item == null || CountCarried(item) <= 0 || !GoesOnHero(use, item))
                {
                    continue;
                }
                kit[item] = 1;
                if (IsWearable(item))
                {
                    use.Worn[(int)item.equipSlot] = item;
                }
                else
                {
                    use.Weapons++;
                    KeepAmmoFor(item);
                }
            }
        }

        /// <summary>
        /// Вернулся из рейда: стволы в слотах и надетая броня теперь его набор (остальные стволы и броня — добыча).
        /// К новому стволу оставляем и одну стопку его патронов, чтобы он не остался пустым.
        /// </summary>
        private void AdoptGear(Inventory raidPack)
        {
            EnsureKit();
            foreach (ItemData item in new List<ItemData>(kit.Keys))
            {
                if (IsWearable(item) || item.category == ItemCategory.Weapon)
                {
                    kit.Remove(item);
                }
            }
            foreach (ItemStack stack in raidPack.Equipped)
            {
                if (!stack.IsEmpty)
                {
                    kit[stack.item] = 1;
                }
            }
            foreach (ItemStack stack in raidPack.Weapons)
            {
                kit[stack.item] = 1;
                KeepAmmoFor(stack.item);
            }
        }

        /// <summary>Одна стопка патронов к стволу — своя, а не добыча: обычные, а если при герое только особые — они.</summary>
        private void KeepAmmoFor(ItemData gun)
        {
            ItemData ammo = gun.weapon.ammoItem;
            if (ammo != null && KitCount(ammo) == 0 && CountCarried(ammo) == 0)
            {
                ammo = gun.weapon.altAmmoItems.Find(other => other != null && CountCarried(other) > 0);
            }
            if (ammo != null && KitCount(ammo) == 0)
            {
                SetKit(ammo, Mathf.Min(CountCarried(ammo), Mathf.Max(1, ammo.maxStack)));
            }
        }

        // ---------- В рейд ----------

        /// <summary>
        /// Забрать из рюкзака то, что влезет в рейдовый. Остальное ждёт на базе и не пропадёт, даже если герой погибнет.
        /// </summary>
        private List<ItemStack> PackForRaid()
        {
            var loadout = new List<ItemStack>();
            if (database == null)
            {
                return loadout;
            }
            PackUse use = MeasurePack(null, loadout);
            raidGear.Clear();
            raidGear.UnionWith(use.OnHero);
            foreach (ItemStack taken in loadout)
            {
                ItemStack stack = carried.Find(s => s.item == taken.item);
                stack.count -= taken.count;
                if (stack.count <= 0)
                {
                    carried.Remove(stack);
                }
            }

            // Аварийные патроны (бесплатно), чтобы не застрять в рейде без возможности стрелять
            ItemData emergency = database.GetById(EmergencyAmmoId);
            if (emergency != null)
            {
                ItemStack pistolAmmo = loadout.Find(stack => stack.item == emergency);
                if (pistolAmmo == null)
                {
                    loadout.Add(new ItemStack(emergency, EmergencyAmmo));
                }
                else if (pistolAmmo.count < EmergencyAmmo)
                {
                    pistolAmmo.count = EmergencyAmmo;
                }
            }
            raidKeep.Clear();
            var left = new List<ItemStack>();
            foreach (ItemStack taken in loadout)
            {
                Merge(left, taken.item, taken.count);
            }
            raidKeep.AddRange(KeptAfterDeath(left));
            return loadout;
        }

        // ---------- Гибель ----------

        // Надетая броня и стволы в слотах, с которыми герой ушёл в этот рейд
        private readonly HashSet<ItemData> raidGear = new HashSet<ItemData>();
        // Что останется, если игру закроют посреди рейда (пишется в сохранение вместе с рюкзаком)
        private readonly List<ItemStack> raidKeep = new List<ItemStack>();

        /// <summary>
        /// Что остаётся у погибшего героя: броня и стволы, с которыми он пришёл (даже если снял их в рюкзак), и половина
        /// каждого вида патронов, с округлением вверх. Найденное в этом рейде пропадает. Оставленное вычитается из
        /// <paramref name="items"/>: там остаётся только потерянное.
        /// </summary>
        private List<ItemStack> KeptAfterDeath(List<ItemStack> items)
        {
            var kept = new List<ItemStack>();
            foreach (ItemStack stack in items)
            {
                int count = raidGear.Contains(stack.item) ? 1
                    : stack.item.category == ItemCategory.Ammo ? (stack.count + 1) / 2 : 0;
                if (count > 0)
                {
                    kept.Add(new ItemStack(stack.item, count));
                    stack.count -= count;
                }
            }
            items.RemoveAll(stack => stack.IsEmpty);
            return kept;
        }
    }
}
