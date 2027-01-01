using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Items;
using SurvivalLife.Quests;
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
        /// <summary>Ячеек рейдового рюкзака (патроны, гранаты и лечение — в карманах, <see cref="PocketLimits"/>). Должно совпадать с Inventory в сцене рейда.</summary>
        public const int RaidBackpackSlots = 12;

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
            public readonly ItemData[] Worn = new ItemData[Inventory.EquipmentCount + 1];
            /// <summary>Что не занимает ячеек: надетое и стволы в слотах.</summary>
            public readonly HashSet<ItemData> OnHero = new HashSet<ItemData>();
            public int Weapons;
            public int Backpack;
            /// <summary>Гранат всех видов в карманах.</summary>
            public int Throwables;
            /// <summary>Что-то не влезает: ячейки кончились или в кармане больше предела. Лишнее останется на базе.</summary>
            public bool Over;
        }

        /// <summary>
        /// Ячеек рейдового рюкзака с навыком героя «Грузоподъёмность» (+1 за каждые 5 очков, до +4) — как считает
        /// PlayerSkills в рейде. Значение навыка — после HeroProgress.SetSettings (на базе его вызывает кнопка «Герой»).
        /// </summary>
        public int RaidBackpackCapacity => RaidBackpackSlots + CarryBonusSlots + LastingGifts.PackSlots;

        /// <summary>Сколько сейв-слотов у героя: с жетоном Бенно на один больше.</summary>
        public int SafeSlots => Inventory.SafeSlotCount + LastingGifts.SafeSlots;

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
            int stack = Inventory.StackSize(item);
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
            return Mathf.Max(0, SpaceInPack(use, item) + (GoesOnHero(use, item) ? 1 : 0) - LooseCount(item));
        }

        /// <summary>Сколько штук войдёт в карман этого вида или в оставшиеся ячейки рюкзака.</summary>
        private int SpaceInPack(PackUse use, ItemData item)
        {
            return PocketLimits.InPocket(item) ? PocketLimits.Load().Room(item, 0, use.Throwables)
                : Mathf.Max(0, RaidBackpackCapacity - use.Backpack) * Inventory.StackSize(item);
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
                int inSafe = SafeCount(item); // в сейв-слотах своё место
                int count = CountCarried(item) - inSafe;
                int onHero = count > 0 && GoesOnHero(use, item) ? 1 : 0;
                int inCells = count - onHero;
                int free = SpaceInPack(use, item);
                int fit = inSafe + onHero + Mathf.Min(inCells, free);
                use.Over |= inCells > free;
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
                if (item.category == ItemCategory.Throwable)
                {
                    use.Throwables += inCells;
                }
                else if (!PocketLimits.InPocket(item))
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
            IsWearable(item) && CountCarried(item) == 0 && WornOn(item.equipSlot).Count > 0;

        /// <summary>Броня на это место, которая при герое не в сейв-слотах.</summary>
        private List<ItemData> WornOn(EquipmentSlot slot) =>
            carried.Where(s => !s.IsEmpty && IsWearable(s.item) && s.item.equipSlot == slot && LooseCount(s.item) > 0).Select(s => s.item).ToList();

        /// <summary>Надеть броню со склада вместо той, что на этом месте: прежняя уходит на склад и не занимает ячейку рюкзака.</summary>
        private bool SwapWorn(ItemData item)
        {
            if (!CanSwapWorn(item) || RemoveFromStash(item, 1) == 0)
            {
                return false;
            }
            foreach (ItemData old in WornOn(item.equipSlot))
            {
                PutToStash(old, LooseCount(old));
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

        // ---------- Сейв-слоты ----------

        // Что из рюкзака (carried) лежит в сейв-слотах, по ячейкам. Вещи посчитаны и там, и там: тратится сначала то, что
        // не в сейве, а когда при герое осталось меньше, чем записано здесь, лишнее отсюда убирает SafeStacks.
        private readonly List<ItemStack> safe = new List<ItemStack>();

        /// <summary>Сейв-слоты героя на базе (занятые, до <see cref="SafeSlots"/>): при гибели в рейде не пропадут.</summary>
        public IReadOnlyList<ItemStack> Safe => SafeStacks();

        /// <summary>Сколько этого предмета в сейв-слотах.</summary>
        public int SafeCount(ItemData item)
        {
            int total = 0;
            foreach (ItemStack stack in SafeStacks())
            {
                if (stack.item == item)
                {
                    total += stack.count;
                }
            }
            return total;
        }

        /// <summary>Сколько этого предмета при герое, но не в сейв-слотах.</summary>
        public int LooseCount(ItemData item) => CountCarried(item) - SafeCount(item);

        private List<ItemStack> SafeStacks()
        {
            for (int i = 0; i < safe.Count; i++)
            {
                int before = 0;
                for (int j = 0; j < i; j++)
                {
                    before += safe[j].item == safe[i].item ? safe[j].count : 0;
                }
                safe[i].count = Mathf.Min(safe[i].count, CountCarried(safe[i].item) - before);
            }
            safe.RemoveAll(stack => stack.IsEmpty);
            return safe;
        }

        /// <summary>Герой вернулся: в сейв-слотах то же, что было в рейде. Сюжетному сейв не нужен: на базе оно не пропадёт.</summary>
        private void SetSafe(IReadOnlyList<ItemStack> from)
        {
            safe.Clear();
            foreach (ItemStack stack in from)
            {
                if (!stack.IsEmpty && !stack.item.IsStory)
                {
                    safe.Add(new ItemStack(stack.item, stack.count));
                }
            }
        }

        /// <summary>Сколько штук ещё влезет в сейв-слоты.</summary>
        public int SafeRoom(ItemData item)
        {
            if (item == null || item.IsStory)
            {
                return 0;
            }
            int size = Inventory.StackSize(item);
            int room = (SafeSlots - SafeStacks().Count) * size;
            foreach (ItemStack stack in safe)
            {
                room += stack.item == item ? Mathf.Max(0, size - stack.count) : 0;
            }
            return room;
        }

        /// <summary>Из рюкзака в сейв-слот — до одной стопки за раз. Возвращает, сколько переложили.</summary>
        public int MoveToSafe(ItemData item)
        {
            int count = item == null ? 0 : Mathf.Min(LooseCount(item), Mathf.Min(SafeRoom(item), Inventory.StackSize(item)));
            if (count > 0)
            {
                PutToSafe(item, count);
                CarriedChanged?.Invoke();
            }
            return count;
        }

        /// <summary>Со склада сразу в сейв-слот — до одной стопки. Место в рюкзаке для этого не нужно.</summary>
        public int MoveStashToSafe(ItemData item)
        {
            if (!IsRaidItem(item))
            {
                return 0;
            }
            EnsureKit();
            int count = RemoveFromStash(item, Mathf.Min(SafeRoom(item), Inventory.StackSize(item)));
            if (count > 0)
            {
                Merge(carried, item, count);
                PutToSafe(item, count);
                kit[item] = Mathf.Max(KitCount(item), CountCarried(item));
                CarriedChanged?.Invoke();
            }
            return count;
        }

        private void PutToSafe(ItemData item, int count)
        {
            int size = Inventory.StackSize(item);
            foreach (ItemStack stack in safe)
            {
                if (stack.item == item && stack.count < size)
                {
                    int take = Mathf.Min(count, size - stack.count);
                    stack.count += take;
                    count -= take;
                }
            }
            for (; count > 0; count -= size)
            {
                safe.Add(new ItemStack(item, Mathf.Min(count, size)));
            }
        }

        /// <summary>Освободить сейв-слот: вещи остаются при герое, в рюкзаке.</summary>
        public void EmptySafe(int index)
        {
            if (index >= 0 && index < SafeStacks().Count)
            {
                safe.RemoveAt(index);
                CarriedChanged?.Invoke();
            }
        }

        // ---------- Улучшение брони и оружия ----------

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
            return IsWearable(item) ? WornOn(item.equipSlot).Count == 0
                : Inventory.IsSlotWeapon(item) && CountCarried(item) == 0 && GetPackUse().Weapons < Inventory.WeaponSlotCount;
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
            return Mathf.Max(0, CountCarried(item) - (IsRaidItem(item) ? OwnCount(item) : 0));
        }

        /// <summary>
        /// Сколько из набора и правда можно носить. В старых сохранениях гранат и аптечек при герое бывает больше, чем входит
        /// в карман: лишнее — добыча, и «Сложить добычу» унесёт его на склад.
        /// </summary>
        private int OwnCount(ItemData item)
        {
            int own = KitCount(item);
            if (own == 0 || !PocketLimits.InPocket(item))
            {
                return own;
            }
            int throwables = 0;
            if (item.category == ItemCategory.Throwable)
            {
                // Общий предел занимают по порядку базы предметов, как при укладке
                foreach (ItemData other in database.Items)
                {
                    if (other == item)
                    {
                        break;
                    }
                    if (other != null && other.category == ItemCategory.Throwable)
                    {
                        int loose = Mathf.Min(KitCount(other), LooseCount(other));
                        throwables += Mathf.Min(loose, PocketLimits.Load().Room(other, 0, throwables));
                    }
                }
            }
            return Mathf.Min(own, PocketLimits.Load().Room(item, 0, throwables) + SafeCount(item));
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
                SetKit(ammo, Mathf.Min(CountCarried(ammo), Inventory.StackSize(ammo)));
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
            raidSafe.Clear();
            raidSafe.AddRange(SafeStacks());
            safe.Clear();
            inRaid = true;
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
            var left = new List<ItemStack>();
            foreach (ItemStack taken in loadout)
            {
                Merge(left, taken.item, taken.count);
            }
            KeepForDeath(left, raidSafe);
            RememberBrought(loadout);
            return loadout;
        }

        /// <summary>Сейв-слоты для рейдового рюкзака — вместе с <see cref="TakePendingLoadout"/>, где эти вещи тоже посчитаны.</summary>
        public List<ItemStack> TakePendingSafe()
        {
            var cells = new List<ItemStack>();
            for (int i = 0; i < SafeSlots; i++)
            {
                cells.Add(i < raidSafe.Count ? new ItemStack(raidSafe[i].item, raidSafe[i].count) : new ItemStack());
            }
            return cells;
        }

        // ---------- Гибель ----------

        // Надетая броня и стволы в слотах, с которыми герой ушёл в этот рейд
        private readonly HashSet<ItemData> raidGear = new HashSet<ItemData>();
        // Сейв-слоты идущего рейда: для сохранения посреди него
        private readonly List<ItemStack> raidSafe = new List<ItemStack>();
        private bool inRaid;
        // Что останется, если игру закроют посреди рейда (пишется в сохранение вместе с рюкзаком)
        private readonly List<ItemStack> raidKeep = new List<ItemStack>();

        /// <summary>Записать, что останется, если игру закроют посреди рейда: то же, что при гибели прямо сейчас.</summary>
        private void KeepForDeath(List<ItemStack> items, IReadOnlyList<ItemStack> inSafe)
        {
            if (inSafe != raidSafe)
            {
                raidSafe.Clear();
                raidSafe.AddRange(inSafe.Where(s => !s.IsEmpty && !s.item.IsStory).Select(s => new ItemStack(s.item, s.count)));
            }
            raidKeep.Clear();
            raidKeep.AddRange(KeptAfterDeath(items, inSafe));
        }

        /// <summary>
        /// Герой в рейде переложил вещи в сейв-слот или из него. <paramref name="save"/> — сразу на диск: игру могут закрыть
        /// без предупреждения. Рейд, запущенный из редактора мимо базы, сохранения не касается.
        /// </summary>
        public void KeepSafe(Inventory raidPack, bool save)
        {
            if (!inRaid)
            {
                return;
            }
            KeepForDeath(AllOf(raidPack), raidPack.Safe);
            if (save)
            {
                Save();
            }
        }

        // Рюкзак идущего рейда: перед записью на диск пересчитать, что от него останется
        private Inventory raidPack;

        /// <summary>Рейдовый рюкзак забрал сборы и дальше живёт сам.</summary>
        public void TrackRaidPack(Inventory pack) => raidPack = pack;

        /// <summary>Патроны и бинты в рейде тратятся: закрыть игру должно быть не выгоднее, чем погибнуть.</summary>
        private void RefreshRaidKeep()
        {
            if (inRaid && raidPack != null)
            {
                KeepForDeath(AllOf(raidPack), raidPack.Safe);
            }
        }

        /// <summary>Что останется и что пропадёт, если уйти из рейда или погибнуть прямо сейчас, — теми же правилами.</summary>
        public void PreviewLoss(Inventory pack, out List<ItemStack> kept, out List<ItemStack> lost)
        {
            lost = AllOf(pack);
            kept = KeptAfterDeath(lost, pack.Safe);
        }

        private static List<ItemStack> AllOf(Inventory pack)
        {
            var all = new List<ItemStack>();
            foreach (ItemStack stack in pack.AllStacks)
            {
                if (stack != null && !stack.IsEmpty)
                {
                    Merge(all, stack.item, stack.count);
                }
            }
            return all;
        }

        /// <summary>
        /// Что остаётся у погибшего героя: всё из сейв-слотов (<paramref name="inSafe"/>), а из остального — броня и стволы,
        /// с которыми он пришёл (даже если снял их в рюкзак), и половина каждого вида патронов, с округлением вверх. Найденное в этом рейде пропадает. Оставленное вычитается из
        /// <paramref name="items"/>: там остаётся только потерянное.
        /// </summary>
        private List<ItemStack> KeptAfterDeath(List<ItemStack> items, IReadOnlyList<ItemStack> inSafe)
        {
            var kept = new List<ItemStack>();
            foreach (ItemStack stack in items)
            {
                int saved = inSafe.Where(s => s.item == stack.item).Sum(s => s.count);
                int rest = stack.count - saved;
                int count = saved + (raidGear.Contains(stack.item) ? Mathf.Min(1, rest)
                    : stack.item.category == ItemCategory.Ammo ? (rest + 1) / 2 : 0);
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
