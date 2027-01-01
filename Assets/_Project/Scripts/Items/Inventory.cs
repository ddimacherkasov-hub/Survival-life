using System;
using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>Ячейка: какой предмет и сколько штук.</summary>
    [Serializable]
    public class ItemStack
    {
        public ItemData item;
        public int count;

        public ItemStack()
        {
        }

        public ItemStack(ItemData item, int count)
        {
            this.item = item;
            this.count = count;
        }

        public bool IsEmpty => item == null || count <= 0;

        public void Clear()
        {
            item = null;
            count = 0;
        }
    }

    /// <summary>
    /// Рюкзак героя в рейде: экипировка (по слоту на шлем/броню/штаны/ботинки — <see cref="Equipped"/>),
    /// три слота оружия (<see cref="Weapons"/>), ячейки рюкзака (<see cref="Slots"/>), карманы (<see cref="Pockets"/>)
    /// для патронов, гранат и лечения — рюкзак они не занимают, у каждого вида свой предел (<see cref="PocketLimits"/>) —
    /// и три сейв-слота (<see cref="Safe"/>) для чего угодно: что в них лежит, при гибели не пропадает.
    /// В ячейке рюкзака и в сейв-слоте — стопка одного предмета (до <see cref="StackSize"/>).
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Сколько ячеек в рюкзаке (патроны, гранаты и лечение их не занимают)")]
        [SerializeField] private int slotCount = 12;
        [Tooltip("Что лежит в рюкзаке при старте (если рейд запущен не с базы — для тестов в редакторе)")]
        [SerializeField] private List<ItemStack> startingItems = new List<ItemStack>();
        [Tooltip("Брать содержимое из сборов на базе (GameSession), если они есть")]
        [SerializeField] private bool useSessionLoadout = true;

        private readonly List<ItemStack> slots = new List<ItemStack>();
        // Патроны, гранаты и лечение: по одной стопке на вид, пустых нет
        private readonly List<ItemStack> pockets = new List<ItemStack>();
        // Индекс = (int)EquipmentSlot - 1: Head, Body, Legs, Feet, Melee
        private readonly ItemStack[] equipment =
        {
            new ItemStack(), new ItemStack(), new ItemStack(), new ItemStack(), new ItemStack(),
        };

        /// <summary>Сколько слотов экипировки, вместе с ближним боем.</summary>
        public const int EquipmentCount = 5;

        /// <summary>Сколько стволов герой держит под рукой. Бесплатный пистолет занимает один слот, пока его не заменили.</summary>
        public const int WeaponSlotCount = 3;
        /// <summary>id бесплатного пистолета: он у героя всегда. Такой же предмет — просто груз (для жителей).</summary>
        public const string StarterWeaponId = "pistol";

        // Своё оружие без пустот между слотами; бесплатный пистолет сюда не входит — см. HasStarterWeapon
        private readonly List<ItemStack> weapons = new List<ItemStack>();
        /// <summary>Сколько сейв-слотов в рюкзаке с самого начала и сколько бывает (жетон Бенно). Сколько сейчас — GameSession.SafeSlots.</summary>
        public const int SafeSlotCount = 3, SafeSlotMax = 4;

        private readonly List<ItemStack> safe = new List<ItemStack> { new ItemStack(), new ItemStack(), new ItemStack() };
        // Сюжетные вещи: ячеек не занимают, полный рюкзак им не помеха
        private readonly List<ItemStack> story = new List<ItemStack>();

        [Tooltip("Максимальное суммарное снижение урона бронёй")]
        [Range(0f, 0.9f)] [SerializeField] private float maxArmor = 0.75f;

        /// <summary>Ячейки рюкзака (без патронов, гранат и лечения).</summary>
        public IReadOnlyList<ItemStack> Slots => slots;

        /// <summary>Карманы: патроны, гранаты и лечение, по одной стопке на вид. Пустых стопок нет.</summary>
        public IReadOnlyList<ItemStack> Pockets => pockets;

        /// <summary>Надетая экипировка (пустые ячейки — IsEmpty).</summary>
        public IReadOnlyList<ItemStack> Equipped => equipment;

        /// <summary>Стволы в слотах (до трёх), без бесплатного пистолета. Стрелять можно только из них: ствол в рюкзаке — груз.</summary>
        public IReadOnlyList<ItemStack> Weapons => weapons;

        /// <summary>Сюжетные находки (<see cref="ItemData.IsStory"/>): ячеек не занимают, выбросить нельзя.</summary>
        public IReadOnlyList<ItemStack> Story => story;

        /// <summary>
        /// Сейв-слоты: при гибели остаются целиком. Кладёт сюда только игрок, находки сами не попадают. Патроны, лечение
        /// и гранаты отсюда тоже идут в дело, но последними — когда в рюкзаке кончились.
        /// </summary>
        public IReadOnlyList<ItemStack> Safe => safe;

        /// <summary>Бесплатный пистолет под рукой: есть свободный слот. Заняли все три — вернётся, когда слот освободится.</summary>
        public bool HasStarterWeapon => weapons.Count < WeaponSlotCount;

        /// <summary>Суммарное снижение урона от надетого (0..maxArmor).</summary>
        public float TotalArmor
        {
            get
            {
                float total = 0f;
                foreach (ItemStack s in equipment)
                {
                    if (!s.IsEmpty)
                    {
                        total += s.item.armor;
                    }
                }
                return Mathf.Clamp(total, 0f, maxArmor);
            }
        }

        /// <summary>Всё содержимое: надетое + оружие + рюкзак + карманы + сейв-слоты (для итогов рейда).</summary>
        public IEnumerable<ItemStack> AllStacks
        {
            get
            {
                foreach (ItemStack s in equipment)
                {
                    yield return s;
                }
                foreach (ItemStack s in weapons)
                {
                    yield return s;
                }
                foreach (ItemStack s in slots)
                {
                    yield return s;
                }
                foreach (ItemStack s in pockets)
                {
                    yield return s;
                }
                foreach (ItemStack s in safe)
                {
                    yield return s;
                }
                foreach (ItemStack s in story)
                {
                    yield return s;
                }
            }
        }

        public int SlotCount => slots.Count;
        public int UsedSlots => CountUsed(slots);
        public int UsedSafeSlots => CountUsed(safe);

        /// <summary>Содержимое рюкзака изменилось.</summary>
        public event Action Changed;

        /// <summary>Герой что-то нашёл в рейде (предмет, сколько влезло) — для списка на экране.</summary>
        public event Action<ItemData, int> PickedUp;

        /// <summary>Находка не влезла совсем: рюкзак или карман полон — чтобы сказать игроку почему.</summary>
        public event Action<ItemData> NoRoom;

        private void Awake()
        {
            // Доп. ячейки навыка могли добавиться раньше (PlayerSkills работает первым)
            while (slots.Count < slotCount)
            {
                slots.Insert(0, new ItemStack());
            }

            List<ItemStack> initial = startingItems;
            if (useSessionLoadout)
            {
                List<ItemStack> loadout = GameSession.Instance.TakePendingLoadout();
                if (loadout != null)
                {
                    initial = loadout;
                    Replace(safe, GameSession.Instance.TakePendingSafe());
                    GameSession.Instance.TrackRaidPack(this);
                }
            }

            foreach (ItemStack start in initial)
            {
                if (start != null && !start.IsEmpty)
                {
                    int loose = start.count - CountIn(safe, start.item); // в сборах посчитано всё вместе с сейв-слотами
                    if (PocketLimits.InPocket(start.item))
                    {
                        Merge(pockets, start.item, loose); // предел уже учли сборы, а взятое пропасть не должно
                        continue;
                    }
                    // Собрал на базе три ствола — пистолет остаётся дома: выбор игрока
                    int inSlot = loose > 0 && CanHoldWeapon(start.item) ? 1 : 0;
                    if (inSlot > 0)
                    {
                        weapons.Add(new ItemStack(start.item, 1));
                    }
                    Add(start.item, loose - inSlot);
                }
            }
        }

        /// <summary>Патроны, гранаты и лечение — в карманах, сюжетное — отдельно, всё остальное — в рюкзаке.</summary>
        private List<ItemStack> ListFor(ItemData item)
        {
            return item == null ? slots : item.IsStory ? story : PocketLimits.InPocket(item) ? pockets : slots;
        }

        /// <summary>Сколько штук вида ещё влезет в карман.</summary>
        private int PocketRoom(ItemData item) =>
            PocketLimits.Load().Room(item, CountIn(pockets, item), PocketThrowables);

        /// <summary>Сколько гранат всех видов в карманах (сейв-слоты не в счёт).</summary>
        public int PocketThrowables
        {
            get
            {
                int total = 0;
                foreach (ItemStack stack in pockets)
                {
                    total += stack.item.category == ItemCategory.Throwable ? stack.count : 0;
                }
                return total;
            }
        }

        /// <summary>Сколько таких в кармане (сейв-слоты не в счёт).</summary>
        public int CountInPocket(ItemData item) => CountIn(pockets, item);

        /// <summary>Положить, сколько влезет, в карман или в рюкзак (без надевания).</summary>
        private int Stow(ItemData item, int amount)
        {
            if (!PocketLimits.InPocket(item))
            {
                return AddToList(slots, item, amount);
            }
            int fit = Mathf.Min(amount, PocketRoom(item));
            if (fit > 0)
            {
                Merge(pockets, item, fit);
            }
            return fit;
        }

        /// <summary>
        /// Вернуть в карман патроны, вынутые из магазина. Предел не мешает: они и так были при герое, а терять их
        /// при смене вида нельзя.
        /// </summary>
        public void PutBack(ItemData item, int amount)
        {
            if (item != null && amount > 0)
            {
                Merge(pockets, item, amount);
                Changed?.Invoke();
            }
        }

        /// <summary>Доп. ячейки рюкзака (навык «Грузоподъёмность»). Только добавляет — вещи не теряются.</summary>
        public void SetBonusSlots(int bonus)
        {
            int target = slotCount + Mathf.Max(0, bonus);
            if (slots.Count >= target)
            {
                return;
            }
            while (slots.Count < target)
            {
                slots.Add(new ItemStack());
            }
            Changed?.Invoke();
        }

        /// <summary>Подобрать найденное: как <see cref="Add"/>, но игрок увидит, что взял. Возвращает, сколько влезло.</summary>
        public int PickUp(ItemData item, int amount)
        {
            int added = Add(item, amount);
            if (added > 0)
            {
                PickedUp?.Invoke(item, added);
            }
            return added;
        }

        /// <summary>Сказать, что находка не влезла (<see cref="NoRoom"/>). Зовёт предмет на земле, один раз за подход.</summary>
        public void TellNoRoom(ItemData item)
        {
            NoRoom?.Invoke(item);
        }

        /// <summary>Положить предметы. Возвращает, сколько реально поместилось.</summary>
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            if (item.IsStory)
            {
                Merge(story, item, amount);
                Changed?.Invoke();
                return amount;
            }

            int remaining = amount;
            bool equippedNow = TryEquip(item, ref remaining);
            if (remaining > 0 && AutoWeaponSlot(item))
            {
                weapons.Add(new ItemStack(item, 1));
                remaining--;
            }
            remaining -= Stow(item, remaining);

            int added = amount - remaining;
            if (added > 0 || equippedNow)
            {
                Changed?.Invoke();
            }
            return added;
        }

        private static void Merge(List<ItemStack> list, ItemData item, int amount)
        {
            ItemStack held = list.Find(s => s.item == item);
            if (held != null)
            {
                held.count += amount;
            }
            else
            {
                list.Add(new ItemStack(item, amount));
            }
        }

        /// <summary>
        /// Сколько штук входит в одну ячейку рюкзака или в сейв-слот: maxStack предмета и навык «Плотная укладка». На базе и в рейде
        /// считается одинаково (после HeroProgress.SetSettings), с округлением вниз. Стопку лечения и гранат в сейв-слоте навык
        /// не увеличивает. Пределы карманов — отдельно, в <see cref="PocketLimits"/>.
        /// </summary>
        public static int StackSize(ItemData item)
        {
            if (item.category == ItemCategory.Medical || item.category == ItemCategory.Throwable)
            {
                return Mathf.Max(1, item.maxStack);
            }
            return Mathf.Max(1, Mathf.FloorToInt(item.maxStack * (1f + HeroProgress.Instance.Value(HeroSkills.Stacks)) + 0.001f));
        }

        /// <summary>Разложить по стопкам списка (без надевания). Возвращает, сколько положили.</summary>
        private static int AddToList(List<ItemStack> list, ItemData item, int amount)
        {
            int remaining = amount;
            int maxStack = StackSize(item);

            // Сначала докладываем в уже начатые стопки
            foreach (ItemStack slot in list)
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (slot.item == item && slot.count < maxStack)
                {
                    int take = Mathf.Min(remaining, maxStack - slot.count);
                    slot.count += take;
                    remaining -= take;
                }
            }

            // Потом в пустые ячейки
            foreach (ItemStack slot in list)
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (slot.IsEmpty)
                {
                    int take = Mathf.Min(remaining, maxStack);
                    slot.item = item;
                    slot.count = take;
                    remaining -= take;
                }
            }

            return amount - remaining;
        }

        // ---------- Слоты оружия ----------

        /// <summary>Настоящее оружие, которому нужен слот (второй бесплатный пистолет — нет).</summary>
        public static bool IsSlotWeapon(ItemData item)
        {
            return item != null && item.category == ItemCategory.Weapon && item.weapon != null && item.id != StarterWeaponId;
        }

        private int WeaponIndex(ItemData item) => weapons.FindIndex(s => s.item == item);

        /// <summary>1, если такой ствол уже в слоте.</summary>
        public int CountHeld(ItemData item) => WeaponIndex(item) >= 0 ? 1 : 0;

        /// <summary>Есть слот (в том числе занятый бесплатным пистолетом), и такого ствола под рукой ещё нет.</summary>
        private bool CanHoldWeapon(ItemData item) =>
            IsSlotWeapon(item) && weapons.Count < WeaponSlotCount && WeaponIndex(item) < 0;

        /// <summary>Находка сама встаёт в пустой слот, но пистолет не вытесняет: это решает игрок в рюкзаке.</summary>
        private bool AutoWeaponSlot(ItemData item) => CanHoldWeapon(item) && weapons.Count < WeaponSlotCount - 1;

        /// <summary>
        /// Взять ствол из ячейки рюкзака в слот. <paramref name="replace"/> — какой из <see cref="Weapons"/> уходит на его место;
        /// -1 — занять свободный слот или слот бесплатного пистолета.
        /// </summary>
        public bool HoldWeapon(int slotIndex, int replace = -1)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count || slots[slotIndex].IsEmpty)
            {
                return false;
            }
            ItemStack stack = slots[slotIndex];
            if (!IsSlotWeapon(stack.item) || WeaponIndex(stack.item) >= 0 || replace >= weapons.Count ||
                replace < 0 && weapons.Count >= WeaponSlotCount)
            {
                return false;
            }
            ItemData taken = stack.item;
            ItemData old = replace >= 0 ? weapons[replace].item : null;
            if (stack.count > 1 && old != null && !slots.Exists(s => s.IsEmpty))
            {
                return false; // ячейка не освободится — старый ствол некуда положить
            }
            stack.count--;
            if (stack.count <= 0)
            {
                stack.Clear();
            }
            if (old == null)
            {
                weapons.Add(new ItemStack(taken, 1));
            }
            else
            {
                weapons[replace].item = taken;
                AddToList(slots, old, 1);
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Убрать ствол из слота в рюкзак. false — в рюкзаке нет места.</summary>
        public bool StowWeapon(int weaponIndex)
        {
            if (weaponIndex < 0 || weaponIndex >= weapons.Count || AddToList(slots, weapons[weaponIndex].item, 1) <= 0)
            {
                return false;
            }
            weapons.RemoveAt(weaponIndex);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Забрать ствол из слота (для «Выбросить»).</summary>
        public ItemStack TakeWeapon(int weaponIndex)
        {
            if (weaponIndex < 0 || weaponIndex >= weapons.Count)
            {
                return null;
            }
            ItemStack taken = weapons[weaponIndex];
            weapons.RemoveAt(weaponIndex);
            Changed?.Invoke();
            return taken;
        }

        // ---------- Сейв-слоты ----------

        /// <summary>
        /// Убрать в сейв-слоты: <paramref name="from"/> — любая ячейка этого рюкзака (надетое, оружие, карман, сюжетное — тоже).
        /// За раз — до одной стопки, чтобы патроны не заняли сразу все три слота. Возвращает, сколько штук поместилось.
        /// </summary>
        public int MoveToSafe(ItemStack from)
        {
            if (from == null || from.IsEmpty || safe.Contains(from))
            {
                return 0;
            }
            int moved = AddToList(safe, from.item, Mathf.Min(from.count, StackSize(from.item)));
            if (moved > 0)
            {
                TakeFrom(from, moved);
                SafeChanged(true);
                Changed?.Invoke();
            }
            return moved;
        }

        /// <summary>Достать из сейв-слота в карман или в рюкзак. Возвращает, сколько поместилось.</summary>
        public int TakeOutOfSafe(int index)
        {
            if (index < 0 || index >= safe.Count || safe[index].IsEmpty)
            {
                return 0;
            }
            ItemStack from = safe[index];
            int moved = from.count;
            if (from.item.IsStory)
            {
                Merge(story, from.item, from.count);
            }
            else
            {
                moved = Stow(from.item, from.count);
            }
            if (moved > 0)
            {
                TakeFrom(from, moved);
                SafeChanged(true);
                Changed?.Invoke();
            }
            return moved;
        }

        /// <summary>Забрать всю стопку из сейв-слота (для «Выбросить»).</summary>
        public ItemStack TakeSafeStack(int index)
        {
            if (index < 0 || index >= safe.Count || safe[index].IsEmpty)
            {
                return null;
            }
            var taken = new ItemStack(safe[index].item, safe[index].count);
            safe[index].Clear();
            SafeChanged(true);
            Changed?.Invoke();
            return taken;
        }

        private void TakeFrom(ItemStack from, int count)
        {
            from.count -= count;
            if (from.count <= 0)
            {
                from.Clear();
            }
            weapons.RemoveAll(s => s.IsEmpty);
            pockets.RemoveAll(s => s.IsEmpty);
            story.RemoveAll(s => s.IsEmpty);
        }

        /// <summary>Игру закроют посреди рейда — в сохранении должно остаться то, что в сейв-слотах сейчас.</summary>
        private void SafeChanged(bool save) => GameSession.Instance.KeepSafe(this, save);

        private static int CountIn(List<ItemStack> list, ItemData item)
        {
            int total = 0;
            foreach (ItemStack slot in list)
            {
                if (slot.item == item)
                {
                    total += slot.count;
                }
            }
            return total;
        }

        // ---------- Экран рюкзака: надеть / снять / выбросить ----------

        /// <summary>Снять вещь в рюкзак. false — в рюкзаке нет места.</summary>
        public bool Unequip(int equipIndex)
        {
            if (equipIndex < 0 || equipIndex >= equipment.Length || equipment[equipIndex].IsEmpty)
            {
                return false;
            }
            ItemData item = equipment[equipIndex].item;
            if (AddToList(slots, item, 1) <= 0)
            {
                return false;
            }
            equipment[equipIndex].Clear();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Надеть вещь из ячейки рюкзака; надетая раньше в этом слоте уходит на её место.</summary>
        public bool EquipFromBackpack(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count || slots[slotIndex].IsEmpty)
            {
                return false;
            }
            ItemStack stack = slots[slotIndex];
            int equipIndex = EquipIndex(stack.item);
            if (equipIndex < 0)
            {
                return false;
            }

            ItemData newItem = stack.item;
            ItemData oldItem = equipment[equipIndex].IsEmpty ? null : equipment[equipIndex].item;
            stack.count--;
            if (stack.count <= 0)
            {
                stack.Clear();
            }
            equipment[equipIndex].item = newItem;
            equipment[equipIndex].count = 1;
            if (oldItem != null && AddToList(slots, oldItem, 1) <= 0)
            {
                // Некуда положить старую — откат
                equipment[equipIndex].item = oldItem;
                AddToList(slots, newItem, 1);
                return false;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Забрать всю стопку из ячейки рюкзака (для «Выбросить»).</summary>
        public ItemStack TakeStack(int index)
        {
            if (index < 0 || index >= slots.Count || slots[index].IsEmpty)
            {
                return null;
            }
            var taken = new ItemStack(slots[index].item, slots[index].count);
            slots[index].Clear();
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Взять из ячейки рюкзака столько штук («Рейс домой»). Возвращает, сколько взяли; в ячейке уже другое — 0.</summary>
        public int TakeFromCell(int index, ItemData item, int amount)
        {
            if (index < 0 || index >= slots.Count || slots[index].IsEmpty || slots[index].item != item || amount <= 0)
            {
                return 0;
            }
            ItemStack slot = slots[index];
            int taken = Mathf.Min(amount, slot.count);
            slot.count -= taken;
            if (slot.count <= 0)
            {
                slot.Clear();
            }
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Забрать из кармана всё одного вида (для «Выбросить»); null — такого там нет.</summary>
        public ItemStack TakePocket(ItemData item)
        {
            ItemStack taken = pockets.Find(s => s.item == item);
            if (taken != null)
            {
                pockets.Remove(taken);
                Changed?.Invoke();
            }
            return taken;
        }

        /// <summary>Снять и забрать надетое (для «Выбросить»).</summary>
        public ItemStack TakeEquipped(int equipIndex)
        {
            if (equipIndex < 0 || equipIndex >= equipment.Length || equipment[equipIndex].IsEmpty)
            {
                return null;
            }
            var taken = new ItemStack(equipment[equipIndex].item, 1);
            equipment[equipIndex].Clear();
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Экипировка в пустой слот надевается сама; остальное — в рюкзак.</summary>
        private bool TryEquip(ItemData item, ref int remaining)
        {
            int index = EquipIndex(item);
            if (index < 0 || remaining <= 0 || !equipment[index].IsEmpty)
            {
                return false;
            }
            equipment[index].item = item;
            equipment[index].count = 1;
            remaining--;
            return true;
        }

        private static int EquipIndex(ItemData item)
        {
            if (item == null || item.category != ItemCategory.Equipment || item.equipSlot == EquipmentSlot.None)
            {
                return -1;
            }
            int index = (int)item.equipSlot - 1;
            return index >= 0 && index < EquipmentCount ? index : -1;
        }

        /// <summary>Забрать предметы. Возвращает, сколько реально забрали.</summary>
        public int Remove(ItemData item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            int remaining = amount - RemoveFromList(ListFor(item), item, amount);
            pockets.RemoveAll(s => s.IsEmpty);
            story.RemoveAll(s => s.IsEmpty);
            int held = remaining > 0 ? WeaponIndex(item) : -1;
            if (held >= 0)
            {
                weapons.RemoveAt(held);
                remaining--;
            }
            int fromSafe = RemoveFromList(safe, item, remaining); // сейв-слоты — в последнюю очередь
            remaining -= fromSafe;
            if (fromSafe > 0)
            {
                SafeChanged(false);
            }

            int removed = amount - remaining;
            if (removed > 0)
            {
                Changed?.Invoke();
            }
            return removed;
        }

        private static int RemoveFromList(List<ItemStack> list, ItemData item, int amount)
        {
            int remaining = amount;
            // С конца — чтобы первыми опустошались последние стопки
            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                ItemStack slot = list[i];
                if (slot.item != item)
                {
                    continue;
                }

                int take = Mathf.Min(remaining, slot.count);
                slot.count -= take;
                remaining -= take;
                if (slot.count <= 0)
                {
                    slot.Clear();
                }
            }
            return amount - remaining;
        }

        /// <summary>Сколько всего с собой, вместе с сейв-слотами.</summary>
        public int Count(ItemData item)
        {
            if (item == null)
            {
                return 0;
            }

            int total = CountIn(ListFor(item), item) + CountIn(safe, item);
            int equipIndex = EquipIndex(item);
            if (equipIndex >= 0 && equipment[equipIndex].item == item)
            {
                total += equipment[equipIndex].count;
            }
            if (WeaponIndex(item) >= 0)
            {
                total++;
            }
            return total;
        }

        /// <summary>Сколько ещё штук этого предмета влезет (сейв-слоты не в счёт: в них кладёт только игрок).</summary>
        public int SpaceFor(ItemData item)
        {
            if (item == null)
            {
                return 0;
            }

            if (item.IsStory)
            {
                return int.MaxValue;
            }

            if (PocketLimits.InPocket(item))
            {
                return PocketRoom(item);
            }

            int maxStack = StackSize(item);
            int space = 0;
            int equipIndex = EquipIndex(item);
            if (equipIndex >= 0 && equipment[equipIndex].IsEmpty)
            {
                space += 1; // наденется сам
            }
            if (AutoWeaponSlot(item))
            {
                space += 1;
            }
            foreach (ItemStack slot in slots)
            {
                if (slot.IsEmpty)
                {
                    space += maxStack;
                }
                else if (slot.item == item)
                {
                    space += Mathf.Max(0, maxStack - slot.count);
                }
            }
            return space;
        }

        /// <summary>Содержимое по ячейкам — чтобы на другой локации всё лежало там же.</summary>
        public class Contents
        {
            internal List<ItemStack> Equipment;
            internal List<ItemStack> Weapons;
            internal List<ItemStack> Slots;
            internal List<ItemStack> Pockets;
            internal List<ItemStack> Story;
            internal List<ItemStack> InSafe;

            public IReadOnlyList<ItemStack> Safe => InSafe;
            public IEnumerable<ItemStack> All => Equipment.Concat(Weapons).Concat(Slots).Concat(Pockets).Concat(Story).Concat(InSafe);
        }

        public Contents Capture()
        {
            return new Contents
            {
                Equipment = Copy(equipment), Weapons = Copy(weapons), Slots = Copy(slots), Pockets = Copy(pockets), Story = Copy(story),
                InSafe = Copy(safe),
            };
        }

        /// <summary>Разложить всё как было. Прежнее содержимое пропадает.</summary>
        public void Restore(Contents saved)
        {
            for (int i = 0; i < equipment.Length; i++)
            {
                equipment[i] = saved.Equipment[i];
            }
            Replace(weapons, saved.Weapons);
            Replace(slots, saved.Slots);
            Replace(pockets, saved.Pockets);
            Replace(story, saved.Story);
            Replace(safe, saved.InSafe);
            Changed?.Invoke();
        }

        private static List<ItemStack> Copy(IEnumerable<ItemStack> from) => from.Select(s => new ItemStack(s.item, s.count)).ToList();

        private static void Replace(List<ItemStack> list, List<ItemStack> with)
        {
            list.Clear();
            list.AddRange(with);
        }

        public void Clear()
        {
            foreach (ItemStack slot in slots)
            {
                slot.Clear();
            }
            foreach (ItemStack slot in equipment)
            {
                slot.Clear();
            }
            foreach (ItemStack slot in safe)
            {
                slot.Clear();
            }
            weapons.Clear();
            pockets.Clear();
            story.Clear();
            Changed?.Invoke();
        }

        private static int CountUsed(List<ItemStack> list)
        {
            int used = 0;
            foreach (ItemStack slot in list)
            {
                if (!slot.IsEmpty)
                {
                    used++;
                }
            }
            return used;
        }
    }
}
