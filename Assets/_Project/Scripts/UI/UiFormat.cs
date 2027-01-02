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
        private const string PurposeColor = "#e8d9a8";

        /// <summary>«Зачем она» — одна короткая строка про постройку (или её ветку: огнемёт, миниган).</summary>
        public static string Purpose(BuildingData data, BuildingBranch branch = null) =>
            $"<color={PurposeColor}>{Loc.Get(branch != null ? branch.descriptionKey : data.descriptionKey)}</color>";

        /// <summary>« (ещё 5 в рюкзаке)» — оружие, броню и обвесы база берёт только со склада, а вещь, может, при герое. Нет в рюкзаке — пусто.</summary>
        public static string InPack(ItemData item, GameSession session)
        {
            int carried = session.CountCarried(item);
            return carried > 0 ? " (" + Loc.Format("ui.build.in_pack", carried) + ")" : string.Empty;
        }

        /// <summary>
        /// Чего не хватает до цены и где это искать: «Не хватает: Дерево 12, Металл 4 · дерево: Окрестности фермы, Свалка».
        /// Пусто — всего хватает. Где искать — для первого недостающего (настройки вылазок: lootSources).
        /// </summary>
        public static string Missing(List<ItemStack> cost, GameSession session, ExpeditionSettings sources)
        {
            if (cost == null || session == null)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            ItemData first = null;
            foreach (ItemStack stack in cost)
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                int lack = stack.count - session.CountForCamp(stack.item);
                if (lack > 0)
                {
                    parts.Add(Loc.Format("ui.build.missing_item", Loc.Get(stack.item.nameKey), lack)
                        + (GameSession.PaysFromPack(stack.item) ? string.Empty : InPack(stack.item, session)));
                    first ??= stack.item;
                }
            }
            if (parts.Count == 0)
            {
                return string.Empty;
            }
            string text = Loc.Format("ui.build.missing", string.Join(", ", parts));
            string where = Places(first, session, sources);
            return where.Length > 0 ? text + " · " + Loc.Format("ui.build.where", Loc.Get(first.nameKey), where) : text;
        }

        /// <summary>Открытые локации, где лежит этот предмет: «Окрестности фермы, Свалка». Нигде — пусто. limit — не больше стольких.</summary>
        public static string Places(ItemData item, GameSession session, ExpeditionSettings sources, int limit = int.MaxValue)
        {
            var names = new List<string>();
            if (sources != null && item != null)
            {
                foreach (SurvivalLife.Core.LocationData location in sources.SourcesOf(item, l => session.IsLocationUnlocked(l) && !session.IsLocationFinished(l)))
                {
                    if (names.Count < limit && !session.IsLocationFinished(location))
                    {
                        names.Add(Loc.Get(location.nameKey));
                    }
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>
        /// «8 Дерево, 2 Ткань»; чего не хватает — красным. Пусто — «бесплатно». Считает склад и рюкзак героя (так платит стройка);
        /// stashOnly — только склад (так платят торговцам).
        /// </summary>
        public static string Cost(List<ItemStack> cost, GameSession session, bool stashOnly = false)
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
                    int have = session == null ? 0 : stashOnly ? session.CountInStash(stack.item) : session.CountForCamp(stack.item);
                    // Фрагменты копятся рейд за рейдом — показываем, сколько уже есть: «Фрагмент автомата 5/8»
                    string part = session != null && stack.item.category == ItemCategory.WeaponFragment
                        ? Loc.Format("ui.camp.cost_progress", Loc.Get(stack.item.nameKey), Mathf.Min(have, stack.count), stack.count)
                        : Loc.Format("ui.camp.cost_item", Loc.Get(stack.item.nameKey), stack.count);
                    bool enough = session == null || have >= stack.count;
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

        /// <summary>Что получится; разборка даёт две вещи: «Детали ×3 + Металл» (количество основной окна пишут сами).</summary>
        public static string CraftName(CraftRecipe recipe)
        {
            string name = ItemName(recipe.output);
            return recipe.HasExtra ? ItemName(recipe.extraOutput.item) + " ×" + recipe.extraOutput.count + " + " + name : name;
        }

        /// <summary>Чем занят житель бункера.</summary>
        public static string BunkerJob(BunkerWork bunker, SurvivorState who) => who.IsAway ? bunker.TripText(who) : who.IsInjuredNow ? Loc.Format(bunker.InBed(who) ? "ui.bunker.care.lies" : "ui.bunker.care.waits", Time(bunker.CareLeft(who)))
            : bunker.Learns(who) ? Loc.Format("ui.bunker.range.learns", Time(bunker.LessonLeft(bunker.LessonOf(who))))
            : bunker.Digs(who) ? Loc.Get("ui.bunker.do.pick")
            : bunker.WorkCell(who) is { } cell ? Loc.Format("ui.survivors.works_at", Loc.Get(bunker.TitleOf(cell))) : Loc.Get(who.IsGrandpa && bunker.RadioLevel > 0 ? "ui.bunker.air.grandpa" : "ui.survivors.no_job");

        /// <summary>Заказ одной строкой: «Делается: … осталось …» или «Готово: … забери».</summary>
        public static string CraftState(CraftInfo craft) => craft.Ready
            ? Loc.Format("ui.camp.craft_ready", CraftName(craft.Recipe), craft.Count)
            : Loc.Format("ui.camp.craft_in_progress", CraftName(craft.Recipe), craft.Count, Time(craft.RemainingSeconds), Mathf.FloorToInt(craft.Progress * 100f));

        /// <summary>Кнопка «Забрать»: «6 × Металл, 3 × Детали».</summary>
        public static string CraftCollect(CraftInfo craft)
        {
            string text = Loc.Format("ui.camp.craft_collect", craft.Count, ItemName(craft.Recipe.output));
            ItemStack extra = craft.Recipe.extraOutput;
            return craft.Recipe.HasExtra ? text + ", " + extra.count + " × " + ItemName(extra.item) : text;
        }

        /// <summary>Число с одним знаком после точки, если он нужен: 15.1, 22.</summary>
        public static string Tenth(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>0:45, 5:00, 1:30:00 — без слов, одинаково на всех языках.</summary>
        public static string Time(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int h = total / 3600;
            int m = total / 60 % 60;
            int s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        /// <summary>Долго: «5 ч 12 мин», «2 д 3 ч», «40 мин» (сводка «Пока тебя не было», журнал).</summary>
        public static string Duration(float seconds)
        {
            int minutes = Mathf.Max(1, Mathf.FloorToInt(seconds / 60f));
            int hours = minutes / 60;
            if (hours >= 24)
            {
                return Loc.Format("ui.time.dh", hours / 24, hours % 24);
            }
            return hours > 0 ? Loc.Format("ui.time.hm", hours, minutes % 60) : Loc.Format("ui.time.m", minutes);
        }

        public static string LotNameKey(LotSize size)
        {
            switch (size)
            {
                case LotSize.Perimeter: return "ui.camp.lot_perimeter";
                case LotSize.Outpost: return "ui.camp.lot_outpost";
                case LotSize.Fence: return "ui.camp.lot_fence";
                default: return "ui.camp.lot_yard";
            }
        }

        /// <summary>Цвет редкости (null — обычная, без цвета).</summary>
        public static string RarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Uncommon: return "#8bd26b";
                case ItemRarity.Rare: return "#5ab4ff";
                case ItemRarity.Epic: return "#c38cff";
                case ItemRarity.Legendary: return "#ffb340";
                default: return null;
            }
        }

        /// <summary>Название предмета; необычные и реже — цветом редкости.</summary>
        /// <summary>Что даст человек в управляющих: «смекалка 9 · крафт быстрее на 28%, починка дешевле».</summary>
        public static string ManagerGain(SurvivalLife.Camp.CampController camp, SurvivalLife.Camp.SurvivorState survivor)
        {
            SurvivalLife.Camp.SurvivorStat side = SurvivalLife.Camp.CampController.ManagerSide(survivor);
            return Loc.Get(StatKey(side)) + " " + camp.StatWithGear(survivor, side) + " · " +
                   Loc.Format("ui.hq.gain_" + side.ToString().ToLowerInvariant(), Mathf.RoundToInt(camp.ManagerBonusOf(survivor) * 100f));
        }

        /// <summary>Ключ названия стата выжившего.</summary>
        public static string StatKey(SurvivalLife.Camp.SurvivorStat stat)
        {
            return "ui.stat." + stat.ToString().ToLowerInvariant();
        }

        /// <summary>«Склад полон» или «Ящик еды/воды/патронов полон» — по ящику предмета.</summary>
        public static string FullText(ItemData item) => (item != null ? item.Box : StashBox.General) switch
        {
            StashBox.Food => Loc.Get("ui.camp.box_full_food"),
            StashBox.Water => Loc.Get("ui.camp.box_full_water"),
            StashBox.Ammo => Loc.Get("ui.camp.box_full_ammo"),
            _ => Loc.Get("ui.camp.stash_full"),
        };

        /// <summary>«Нет места: ящик патронов» — одной строкой, полон ровно тот ящик, куда просится предмет.</summary>
        /// <summary>«81/150».</summary>
        public static string OfLimit(int count, int limit) => count + "/" + limit;

        /// <summary>
        /// Почему вещь не взять с собой: карман этого вида полон, гранат уже предел или в рюкзаке нет места.
        /// inPocket — сколько такого уже в кармане.
        /// </summary>
        public static string NoRoom(ItemData item, int inPocket)
        {
            if (!PocketLimits.InPocket(item))
            {
                return Loc.Get("ui.raid.bag.no_space");
            }
            PocketLimits limits = PocketLimits.Load();
            int limit = limits.Of(item);
            return item.category == ItemCategory.Throwable && inPocket < limit
                ? Loc.Format("ui.pocket.throw_full", limits.ThrowableTotal)
                : Loc.Format("ui.pocket.full", Loc.Get(item.nameKey), limit);
        }

        public static string NoPlace(ItemData item) => NoPlace(new[] { item != null ? item.Box : StashBox.General });

        public static string NoPlace(IEnumerable<StashBox> boxes) => Loc.Format("ui.stash.no_place", BoxNames(boxes));

        /// <summary>«ящик еды, ящик патронов».</summary>
        public static string BoxNames(IEnumerable<StashBox> boxes)
        {
            var names = new List<string>();
            foreach (StashBox box in boxes)
            {
                names.Add(Loc.Get("ui.stash.box_" + box.ToString().ToLowerInvariant()));
            }
            return string.Join(", ", names);
        }

        /// <summary>«хватит на 16 ч» / «на 3 д» — запас еды или воды для выживших. hours &lt; 0 — некому есть.</summary>
        public static string SupplyTime(float hours)
        {
            if (hours < 0f)
            {
                return "—";
            }
            return hours >= 48f
                ? Loc.Format("ui.stash.supply_days", Mathf.FloorToInt(hours / 24f))
                : Loc.Format("ui.stash.supply_hours", Mathf.FloorToInt(hours));
        }

        public static string ItemName(ItemData item)
        {
            if (item == null)
            {
                return string.Empty;
            }
            string name = Loc.Get(item.nameKey);
            string color = RarityColor(item.rarity);
            return color == null ? name : "<color=" + color + ">" + name + "</color>";
        }

        /// <summary>«Уже построено (максимум N)»; если с Домом выше можно больше (турели) — сколько.</summary>
        public static string MaxCount(BuildingData data, CampController camp)
        {
            int now = camp.MaxCountOf(data);
            BuildingData house = camp.Buildings != null ? camp.Buildings.GetById(CampController.HouseId) : null;
            int next = camp.HomeLevel + 1;
            return house != null && next <= house.MaxLevel && data.MaxCountAt(next) > now
                ? Loc.Format("ui.camp.reason_max_count_home", now, next, data.MaxCountAt(next))
                : Loc.Format("ui.camp.reason_max_count", now);
        }

        /// <summary>Текст-предупреждение (оранжевый).</summary>
        public static string Warning(string text)
        {
            return "<color=" + WarningColor + ">" + text + "</color>";
        }
    }
}
