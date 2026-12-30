using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Почему нельзя починить.</summary>
    public enum RepairCheck
    {
        Ok,
        NotDamaged,
        Constructing,
        TooFar,
        NotEnoughResources,
    }

    /// <summary>
    /// Оборона (этап 6, шаг 6.1): прочность турелей, починка, огневая мощь турелей (с патронами со склада).
    /// Ночной бой (6.2) берёт отсюда огонь (охрана + турели) и прочность.
    /// </summary>
    public partial class CampController
    {
        [Header("Оборона (этап 6)")]
        [SerializeField] private NightAttackSettings attackSettings;

        public NightAttackSettings AttackSettings => attackSettings;

        // ---------- Прочность ----------

        /// <summary>Есть ли у постройки прочность (турели — достроенный уровень). Забор — отдельно, по секциям (CampController.Fence).</summary>
        public bool HasDurability(BuildingLot lot) => MaxDurability(lot) > 0f;

        public float MaxDurability(BuildingLot lot)
        {
            BuildingLevel level = LevelData(GetState(lot));
            return level != null ? level.defenseHealth : 0f;
        }

        public float Durability(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null ? Mathf.Max(0f, MaxDurability(lot) - state.damage) : 0f;
        }

        /// <summary>Доля поломки 0..1 (для вида и подписей).</summary>
        public float DamageFraction(BuildingLot lot)
        {
            if (IsFence(lot))
            {
                return FenceDamageFraction;
            }
            float max = MaxDurability(lot);
            return max > 0f ? Mathf.Clamp01(GetState(lot).damage / max) : 0f;
        }

        /// <summary>Разрушена: стоит, но не защищает и не стреляет, пока не починят.</summary>
        public bool IsBroken(BuildingLot lot) => HasDurability(lot) && Durability(lot) <= 0f;

        /// <summary>Повредить (ночной бой, отладка). Возвращает, сколько урона постройка приняла.</summary>
        public float DamageLot(BuildingLot lot, float amount)
        {
            if (!HasDurability(lot) || amount <= 0f)
            {
                return 0f;
            }
            float taken = Mathf.Min(amount, Durability(lot));
            GetState(lot).damage += taken;
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            return taken;
        }

        /// <summary>«Уровень лагеря» для силы ночной орды: сумма достроенных уровней всех построек, кроме обороны.</summary>
        public int CampLevel
        {
            get
            {
                int sum = 0;
                foreach (LotState state in State.lots)
                {
                    BuildingData data = state != null && state.level > 0 && buildingDatabase != null
                        ? buildingDatabase.GetById(state.buildingId) : null;
                    if (data != null && data.category != BuildingCategory.Defense)
                    {
                        sum += state.level;
                    }
                }
                return sum;
            }
        }

        /// <summary>
        /// Сколько уровней обороны сверх 1-го: турели (стреляют — огонь у 1-го уровня) или прочее без огня (забор — отдельно: FenceLevel).
        /// Орда и рейдеры растут от прокачки обороны (баланс 17.12).
        /// </summary>
        /// <summary>Есть достроенная турель (оборона, которая стреляет).</summary>
        public bool HasTurret
        {
            get
            {
                foreach (LotState state in State.lots)
                {
                    BuildingData data = state != null && state.level > 0 && buildingDatabase != null
                        ? buildingDatabase.GetById(state.buildingId) : null;
                    if (data != null && data.category == BuildingCategory.Defense && data.levels.Count > 0 &&
                        data.levels[0].defensePower > 0)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public int DefenseUpgrades(bool turrets)
        {
            int sum = 0;
            foreach (LotState state in State.lots)
            {
                BuildingData data = state != null && state.level > 1 && buildingDatabase != null
                    ? buildingDatabase.GetById(state.buildingId) : null;
                if (data == null || data.category != BuildingCategory.Defense || data.levels.Count == 0 || data.id == FenceId)
                {
                    continue;
                }
                bool shoots = data.levels[0].defensePower > 0;
                if (shoots == turrets)
                {
                    sum += state.level - 1;
                }
            }
            return sum;
        }

        /// <summary>
        /// Огонь турелей сверх первых free (сильнейшие — в счёт бесплатных): лишние стволы слышно дальше, орда растёт на долю их огня.
        /// </summary>
        public int ExtraTurretsFire(int free)
        {
            var fire = new List<int>();
            foreach (LotState state in State.lots)
            {
                BuildingLevel level = LevelData(state);
                if (level != null && level.defensePower > 0)
                {
                    fire.Add(level.defensePower);
                }
            }
            fire.Sort((a, b) => b.CompareTo(a));
            int sum = 0;
            for (int i = Mathf.Max(0, free); i < fire.Count; i++)
            {
                sum += fire[i];
            }
            return sum;
        }

        /// <summary>Все постройки с прочностью (по порядку участков).</summary>
        public List<BuildingLot> DefenseLots()
        {
            var list = new List<BuildingLot>();
            foreach (BuildingLot lot in lots)
            {
                if (HasDurability(lot))
                {
                    list.Add(lot);
                }
            }
            return list;
        }

        /// <summary>Сколько прочности у обороны всего (принимает удар орды).</summary>
        public float TotalDurability
        {
            get
            {
                float sum = 0f;
                foreach (BuildingLot lot in DefenseLots())
                {
                    sum += Durability(lot);
                }
                return sum;
            }
        }

        // ---------- Ловушки перед оградой ----------

        /// <summary>Какие ловушки бывают (колья, проволока).</summary>
        public IReadOnlyList<TrapData> Traps => attackSettings != null ? attackSettings.traps : new List<TrapData>();

        /// <summary>Ловушка на участке или null.</summary>
        public TrapData TrapOf(BuildingLot lot)
        {
            LotState state = GetState(lot);
            return state != null && attackSettings != null ? attackSettings.GetTrap(state.trapId) : null;
        }

        /// <summary>Ловушку ставят за забором, одну на место у ограды. Турель на этом месте не обязательна.</summary>
        public bool CanHaveTrap(BuildingLot lot) => lot != null && lot.Size == LotSize.Perimeter && IsLotOpen(lot);

        public RepairCheck CanPlaceTrap(BuildingLot lot, TrapData trap)
        {
            if (trap == null || !CanHaveTrap(lot) || TrapOf(lot) != null)
            {
                return RepairCheck.NotDamaged; // «нельзя» — кнопку не показываем
            }
            if (!IsHeroNear(lot))
            {
                return RepairCheck.TooFar;
            }
            return Session.HasForCamp(trap.cost) ? RepairCheck.Ok : RepairCheck.NotEnoughResources;
        }

        /// <summary>Поставить ловушку (герой рядом, цена со склада). Сгорит в ближайшее нападение.</summary>
        public bool TryPlaceTrap(BuildingLot lot, TrapData trap)
        {
            if (CanPlaceTrap(lot, trap) != RepairCheck.Ok || !Session.TryPayForCamp(trap.cost))
            {
                return false;
            }
            State.GetOrCreate(lot.Id).trapId = trap.id;
            Debug.Log($"[Camp] Ловушка {trap.id} у {lot.Id}");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            return true;
        }

        /// <summary>Места, за которыми стоит ловушка.</summary>
        public List<BuildingLot> TrapLots() => lots.FindAll(lot => TrapOf(lot) != null);

        /// <summary>Сколько силы орды снимут все стоящие ловушки.</summary>
        public int TrapsPower
        {
            get
            {
                int sum = 0;
                foreach (BuildingLot lot in lots)
                {
                    TrapData trap = TrapOf(lot);
                    sum += trap != null ? trap.power : 0;
                }
                return sum;
            }
        }

        /// <summary>Ловушка отработала — сгорела только она (бой вместе с Вилли).</summary>
        public void SpendTrap(BuildingLot lot)
        {
            if (TrapOf(lot) == null)
            {
                return;
            }
            GetState(lot).trapId = null;
            ShowLot(lot);
            LotChanged?.Invoke(lot);
        }

        /// <summary>Нападение: ловушки срабатывают и сгорают. Возвращает, сколько силы сняли.</summary>
        public int SpendTraps()
        {
            int sum = 0;
            foreach (BuildingLot lot in lots)
            {
                TrapData trap = TrapOf(lot);
                if (trap == null)
                {
                    continue;
                }
                sum += trap.power;
                GetState(lot).trapId = null;
                ShowLot(lot);
                LotChanged?.Invoke(lot);
            }
            return sum;
        }

        // ---------- Починка ----------

        /// <summary>Во сколько раз дешевле починка: смекалка управляющего и Нора в лагере.</summary>
        private float RepairDiscount
        {
            get
            {
                float price = 1f - ManagerBonus(SurvivorStat.Wits);
                if (NoraAtHome.IsHere && survivorSettings != null)
                {
                    price *= 1f - survivorSettings.noraRepairDiscount;
                }
                return price;
            }
        }

        /// <summary>Цена починки: доля цены уровня, пропорционально поломке (каждый ресурс — с округлением вверх).
        /// Боезапас турели (патроны, топливо огнемёта) в починку не входит.</summary>
        public List<ItemStack> RepairCost(BuildingLot lot)
        {
            if (IsFence(lot))
            {
                return FenceRepairCost();
            }
            var cost = new List<ItemStack>();
            BuildingLevel level = LevelData(GetState(lot));
            float fraction = DamageFraction(lot);
            if (level == null || fraction <= 0f)
            {
                return cost;
            }
            float factor = (attackSettings != null ? attackSettings.repairCostFactor : 0.3f) * fraction * RepairDiscount;
            foreach (ItemStack stack in level.cost)
            {
                int count = Mathf.CeilToInt(stack.count * factor - 0.001f);
                if (stack.item != null && count > 0 && !IsWarload(level, stack.item))
                {
                    cost.Add(new ItemStack(stack.item, count));
                }
            }
            return cost;
        }

        private static bool IsWarload(BuildingLevel level, ItemData item) =>
            level.defensePower > 0 && (item.category == ItemCategory.Ammo || item.id == "fuel");

        public RepairCheck CanRepair(BuildingLot lot)
        {
            if (DamageFraction(lot) <= 0f)
            {
                return RepairCheck.NotDamaged;
            }
            if (lot.IsConstructing)
            {
                return RepairCheck.Constructing;
            }
            if (!IsHeroNear(lot))
            {
                return RepairCheck.TooFar;
            }
            return Session.HasForCamp(RepairCost(lot)) ? RepairCheck.Ok : RepairCheck.NotEnoughResources;
        }

        /// <summary>Починить сразу (герой рядом, ресурсы со склада).</summary>
        public bool TryRepair(BuildingLot lot)
        {
            if (CanRepair(lot) != RepairCheck.Ok || !Session.TryPayForCamp(RepairCost(lot)))
            {
                return false;
            }
            if (IsFence(lot))
            {
                MendFence();
            }
            GetState(lot).damage = 0f;
            Debug.Log($"[Camp] Починено: {lot.Building.id} на {lot.Id}");
            ShowLot(lot);
            LotChanged?.Invoke(lot);
            Session.Save();
            return true;
        }

        public void DebugDamage(BuildingLot lot)
        {
            float fraction = attackSettings != null ? attackSettings.debugDamageFraction : 0.4f;
            if (IsFence(lot))
            {
                DamageSection(NearestSection(hero != null ? hero.position : Vector3.zero), FenceHealth * fraction);
                LotChanged?.Invoke(lot);
            }
            DamageLot(lot, MaxDurability(lot) * fraction);
            Session.Save();
        }

        // ---------- Огонь ----------

        /// <summary>Огневая мощь постройки сейчас (0 — не стреляет: разрушена или не хватит патронов на нападение).</summary>
        public int FirePower(BuildingLot lot) => FirePower(lot, new Dictionary<ItemData, int>());

        /// <summary>Огонь постройки против рейдеров (днём): огнемёт слабее, миниган сильнее.</summary>
        public int RaidFirePower(BuildingLot lot) => FirePower(lot, new Dictionary<ItemData, int>(), true);

        // reserved — сколько патронов уже «занято» турелями раньше по списку (патроны общие на складе)
        private int FirePower(BuildingLot lot, Dictionary<ItemData, int> reserved, bool raid = false)
        {
            BuildingLevel level = LevelData(GetState(lot));
            if (level == null || level.defensePower <= 0 || IsBroken(lot))
            {
                return 0;
            }
            if (level.ammoItem != null && level.ammoPerAttack > 0)
            {
                reserved.TryGetValue(level.ammoItem, out int used);
                if (Session.CountInStash(level.ammoItem) - used < level.ammoPerAttack)
                {
                    return 0;
                }
                reserved[level.ammoItem] = used + level.ammoPerAttack;
            }
            return raid ? level.RaidFirePower : level.defensePower;
        }

        /// <summary>Огонь турелей (с учётом общих патронов на складе).</summary>
        public int TurretsPower
        {
            get
            {
                var reserved = new Dictionary<ItemData, int>();
                int power = 0;
                foreach (BuildingLot lot in DefenseLots())
                {
                    power += FirePower(lot, reserved);
                }
                return power;
            }
        }

        /// <summary>Огонь турелей против рейдеров днём (те же патроны, другой множитель).</summary>
        public int TurretsRaidPower
        {
            get
            {
                var reserved = new Dictionary<ItemData, int>();
                int power = 0;
                foreach (BuildingLot lot in DefenseLots())
                {
                    power += FirePower(lot, reserved, true);
                }
                return power;
            }
        }

        /// <summary>
        /// Патроны на нападение со склада для построек, у которых задан ammoItem. Сейчас таких нет: ни турелям, ни снайперу, ни
        /// охране патроны не нужны (решение ddimacherkasov-hub, 27.12). Возвращает, сколько
        /// потрачено; в <paramref name="silent"/> — участки, которые не заряжены.
        /// </summary>
        public int SpendDefenseAmmo(List<string> silent = null)
        {
            var reserved = new Dictionary<ItemData, int>();
            foreach (BuildingLot lot in DefenseLots())
            {
                BuildingLevel level = LevelData(GetState(lot));
                if (FirePower(lot, reserved) <= 0 && level != null && level.ammoItem != null)
                {
                    silent?.Add(lot.Id);
                }
            }
            int spent = 0;
            foreach (KeyValuePair<ItemData, int> pair in reserved)
            {
                spent += Session.RemoveFromStash(pair.Key, pair.Value);
            }
            return spent;
        }

        /// <summary>
        /// Огонь турели или вышки, когда ночной бой уже идёт (патроны, если они нужны, списаны в начале). Разрушенная не стреляет, и та,
        /// которой не хватило патронов, — тоже, даже если игру закрыли посреди боя.
        /// </summary>
        public int LoadedFirePower(BuildingLot lot)
        {
            BuildingLevel level = LevelData(GetState(lot));
            return level == null || IsBroken(lot) || level.ammoItem != null && Session.Camp.attack.battleSilent.Contains(lot.Id)
                ? 0
                : level.defensePower;
        }

        /// <summary>Огонь лагеря ночью: охрана + турели.</summary>
        public int NightFirePower => GuardsPower + TurretsPower;

#if UNITY_EDITOR
        public void SetAttackSettingsInEditor(NightAttackSettings settings)
        {
            attackSettings = settings;
        }
#endif
    }
}
