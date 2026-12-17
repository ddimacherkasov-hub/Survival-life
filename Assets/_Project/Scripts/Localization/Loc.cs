using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace SurvivalLife.Localization
{
    /// <summary>
    /// ВРЕМЕННАЯ заглушка локализации: строки по ключам, пока только русский.
    /// Весь код уже обращается к текстам по ключам (ui.base.title, item.wood.name...).
    /// Когда подключим пакет Unity Localization, поменяется только тело <see cref="Get"/>,
    /// а ключи переедут в String Tables (UI, Items, ...).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static partial class Loc
    {
        private static readonly Dictionary<string, string> Ru = new Dictionary<string, string>
        {
            // База
            { "ui.base.title", "База — ферма деда" },
            { "ui.base.stash", "Склад" },
            { "ui.base.stash_capacity", "Склад {0}/{1}" },
            { "ui.base.raid_lost_backpack", "Пропало и то, что лежало в рюкзаке неразгруженным:" },
            { "ui.base.raid_unload_hint", "Добыча у тебя в рюкзаке — отнеси её на склад." },
            { "ui.loadout.title", "Сборы в рейд" },
            { "ui.loadout.cancel", "Отмена" },
            { "ui.loadout.empty", "На складе нет ни оружия, ни патронов, ни медицины. Возьмёшь только пистолет и аварийные патроны." },
            { "ui.loadout.row", "<b>{0}</b>\nна складе {1}" },
            { "ui.loadout.slots", "Рюкзак: {0}/{1} ячеек · Подсумок (патроны): {2}/{3}" },
            { "ui.loadout.no_room_for_loot", "Рюкзак забит — под добычу места не останется" },
            { "ui.loadout.emergency_ammo", "Пистолет с тобой всегда; 12 патронов 9 мм дадим бесплатно" },
            { "ui.base.raid_confirm", "Рюкзак не разгружен!\nНажми ещё раз — в рейд" },
            { "ui.base.backpack_banner", "Рюкзак: {0} шт. — отнеси на склад" },
            { "ui.base.carried", "В рюкзаке героя (не разгружено):" },
            { "ui.base.interact_unload", "Разгрузить рюкзак\n{0} шт." },
            { "ui.camp.unload", "Разгрузить рюкзак\n{0} шт." },
            { "ui.base.stash_empty", "Склад пуст" },
            { "ui.base.loadout_summary", "Куда: <b>{5}</b>\nБерёшь в рейд: {0} шт.\nРюкзак {1}/{2} · подсумок {3}/{4}" },
            { "ui.location.boss", "босс: {0}" },
            { "ui.base.location_closed", "{0} (закрыто)" },
            { "ui.location.locked", "Закрыто: поставь в радиовышку «{0}»" },
            { "ui.location.in_development", "Открыто, но локация ещё в разработке" },
            { "ui.location.reward", "босс охраняет: {0}" },
            { "ui.radio.status", "Деталей радио установлено: {0} из {1}" },
            { "ui.radio.next", "Следующая: {0} → откроет «{1}»" },
            { "ui.radio.all_installed", "Сигнал расшифрован — все детали на месте" },
            { "ui.radio.install", "Установить: {0}\nоткроет «{1}»" },
            // Локации (порядок и детали — Docs/02_Design/Locations_and_Bosses.md)
            { "location.farm_outskirts.name", "Окрестности фермы" },
            { "location.farm_outskirts.desc", "Тихие поля и дома вокруг фермы" },
            { "location.junkyard.name", "Автосвалка" },
            { "location.junkyard.desc", "Лабиринт из машин; много металла и деталей" },
            { "location.junkyard.boss", "Бугай" },
            { "location.meat_plant.name", "Мясокомбинат" },
            { "location.meat_plant.desc", "Холодильные камеры и цеха; еда и металл" },
            { "location.meat_plant.boss", "Мясник" },
            { "location.hospital.name", "Больница" },
            { "location.hospital.desc", "Длинные коридоры; главное место за лекарствами" },
            { "location.hospital.boss", "Крикун" },
            { "location.oil_depot.name", "Нефтебаза" },
            { "location.oil_depot.desc", "Цистерны и пожары; топливо и зажигательное" },
            { "location.oil_depot.boss", "Пироман" },
            { "location.treatment_plant.name", "Очистные сооружения" },
            { "location.treatment_plant.desc", "Кислотные отстойники и туннели; химикаты" },
            { "location.treatment_plant.boss", "Матка" },
            { "location.amusement_park.name", "Луна-парк" },
            { "location.amusement_park.desc", "Источник сигнала. Финал" },
            { "location.amusement_park.boss", "Конферансье" },
            { "ui.base.to_raid", "В РЕЙД" },
            { "ui.base.reset_save", "Сбросить сохранение" },
            { "ui.base.raid_success", "Рейд успешен! Вынесено:" },
            { "ui.base.raid_failed", "Ты погиб. Потеряно:" },
            { "ui.base.nothing", "ничего" },
            { "ui.base.first_visit", "Добро пожаловать на ферму.\nСходи в рейд за припасами." },
            { "ui.base.debug_resources", "+{0} ресурсов (отладка)" },

            // Общее
            { "ui.common.ok", "Понятно" },
            { "ui.common.close", "Закрыть" },

            // Меню построек
            { "ui.build.menu_button", "ПОСТРОЙКИ" },
            { "ui.build.title", "Постройки" },
            { "ui.build.card", "<b>{0}</b>  {1}\n{2}\n{3}" },
            { "ui.build.cost_line", "{0} · {1}" },
            { "ui.build.built_at_start", "Есть на ферме с начала игры" },
            { "ui.build.count", "{0}/{1}" },
            { "ui.build.status_ok", "{0}: свободно {1}" },
            { "ui.build.reason_no_lot", "Нет свободного места ({0})" },
            { "ui.build.reason_resources", "Не хватает ресурсов" },
            { "ui.build.choose_lot", "Куда поставить «{0}»? Подойди к мигающему участку и нажми «Построить здесь» (E)" },
            { "ui.build.cancel", "Отмена" },

            // Лагерь (участки)
            { "ui.camp.lot_small", "Малый участок" },
            { "ui.camp.lot_large", "Большой участок" },
            { "ui.camp.lot_perimeter", "Место у ограды" },
            { "ui.camp.lot_empty", "Свободно. Что построить?" },
            { "ui.camp.no_options", "Сюда пока нечего поставить" },
            { "ui.camp.lot_built", "Уровень {0} из {1} · {2}" },
            { "ui.camp.build_option", "{0}\n{1} · {2}" },
            { "ui.camp.upgrade", "Улучшить до ур. {0}\n{1} · {2}" },
            { "ui.camp.max_level", "Максимальный уровень" },
            { "ui.camp.constructing", "Стройка до ур. {0}: осталось {1} ({2}%)" },
            { "ui.camp.cost_item", "{1} {0}" },
            { "ui.camp.cost_progress", "{0} {1}/{2}" },
            { "ui.camp.free", "бесплатно" },
            { "ui.camp.reason_max_count", "Уже построено (максимум {0})" },
            { "ui.camp.reason_requires", "Нужно: {0} ур. {1}" },
            { "ui.camp.debug_finish", "Достроить сейчас\n(отладка)" },
            { "ui.camp.debug_skip_hour", "Промотать 1 час\n(отладка)" },
            { "ui.camp.next_level", "След. уровень:" },
            { "ui.camp.effect_storage", "склад +{0} мест" },
            { "ui.camp.effect_production", "{0}: {1} в час (запас до {2})" },
            { "ui.camp.stored", "· накоплено {0}/{1}" },
            { "ui.camp.collect", "Собрать\n{0} × {1}" },
            { "ui.camp.stash_full", "Склад полон\n(улучши склад)" },
            { "ui.camp.craft_open", "Крафт\n(боеприпасы, оружие, экипировка)" },
            { "ui.craft.title", "{0} — крафт (ур. {1} из {2})" },
            { "ui.craft.tab_ammo", "Боеприпасы" },
            { "ui.craft.tab_weapons", "Оружие" },
            { "ui.craft.tab_equipment", "Экипировка" },
            { "ui.craft.idle", "Сейчас ничего не делается" },
            { "ui.craft.in_stash", "на складе {0}" },
            { "ui.craft.locked", "Нужна {0} ур. {1}" },
            { "ui.craft.level_short", "Ур. {0}" },
            { "ui.craft.make", "Сделать" },
            { "ui.craft.busy", "Занято" },
            { "ui.craft.armor", "броня {0}%" },
            { "ui.craft.set", "сет «{0}»" },
            { "ui.craft.empty", "Здесь пока ничего нельзя сделать" },
            { "ui.craft.close", "Закрыть" },
            { "ui.equip.slot.head", "Голова" },
            { "ui.equip.slot.body", "Тело" },
            { "ui.equip.slot.legs", "Ноги" },
            { "ui.equip.slot.feet", "Ступни" },
            { "ui.equip.slot.none", "—" },
            { "ui.rarity.common", "Обычное" },
            { "ui.rarity.uncommon", "Необычное" },
            { "ui.rarity.rare", "Редкое" },
            { "ui.rarity.epic", "Эпическое" },
            { "ui.rarity.legendary", "Легендарное" },
            { "set.scavenger.name", "Мародёр" },
            { "ui.camp.craft_in_progress", "Делается: {0} ×{1} — осталось {2} ({3}%)" },
            { "ui.camp.craft_ready", "<color=#9be29b>Готово: {0} ×{1} — забери</color>" },
            { "ui.camp.craft_collect", "Забрать\n{0} × {1}" },
            { "ui.camp.debug_finish_craft", "Доделать сейчас\n(отладка)" },
            { "ui.camp.come_closer", "Подойди ближе, чтобы строить или собирать" },
            { "ui.base.interact_open", "Открыть\n{0}" },
            { "ui.base.interact_close", "Закрыть\n{0}" },
            { "ui.base.interact_build", "Построить здесь\n{0}" },

            // Рейд
            { "ui.raid.extracting", "Эвакуация… {0}" },
            { "ui.raid.exit", "ВЫХОД" },
            { "ui.raid.exit_distance", "ВЫХОД {0} м" },
            { "ui.boss.enraged", "ЯРОСТЬ" },
            { "ui.boss.defeated", "ПОВЕРЖЕН" },
            { "enemy.boss_brute.name", "Бугай" },

            // Предметы
            { "item.ammo_pistol.name", "Патроны 9 мм" },
            { "item.medkit.name", "Аптечка" },
            { "item.ammo_shotgun.name", "Патроны 12 калибра" },
            { "item.ammo_rifle.name", "Патроны 7.62" },
            { "item.shotgun.name", "Дробовик" },
            { "item.rifle.name", "Винтовка" },
            { "item.assault_rifle.name", "Автомат" },
            { "item.uzi_dual.name", "Два УЗИ" },
            { "item.molotov.name", "Коктейль Молотова" },
            { "item.acid_grenade.name", "Кислотная граната" },
            { "item.ammo_pistol_ap.name", "Бронебойные 9 мм" },
            { "item.ammo_rifle_ap.name", "Бронебойные 7.62" },
            { "item.ammo_rifle_inc.name", "Зажигательные 7.62" },
            { "item.ammo_shotgun_inc.name", "Зажигательные 12 кал." },
            { "item.bandage.name", "Бинт" },
            { "item.food_can.name", "Консервы" },
            { "item.water.name", "Вода" },
            { "item.wood.name", "Дерево" },
            { "item.metal.name", "Металл" },
            { "item.radio_power_unit.name", "Блок питания (радио)" },
            { "item.radio_copper_coil.name", "Медная обмотка (радио)" },
            { "item.radio_amplifier.name", "Усилитель сигнала (радио)" },
            { "item.radio_antenna_cable.name", "Антенный кабель (радио)" },
            { "item.radio_decoder.name", "Декодер (радио)" },
            { "item.cloth.name", "Ткань" },
            { "item.fuel.name", "Топливо" },
            { "item.parts.name", "Детали" },
            { "item.grenade.name", "Граната" },
            { "item.pistol.name", "Пистолет" },
            { "item.helmet_scavenger.name", "Шлем мародёра" },
            { "item.armor_scavenger.name", "Броня мародёра" },
            { "item.pants_scavenger.name", "Штаны мародёра" },
            { "item.boots_scavenger.name", "Ботинки мародёра" },
            { "item.assault_rifle_fragment.name", "Фрагмент автомата" },
            { "item.rifle_fragment.name", "Фрагмент винтовки" },

            // Постройки
            { "building.house.name", "Дом деда" },
            { "building.storage.name", "Склад" },
            { "building.garden.name", "Огород" },
            { "building.well.name", "Колодец" },
            { "building.workshop.name", "Мастерская" },
            { "building.infirmary.name", "Лазарет" },
            { "building.generator.name", "Генератор" },
            { "building.radio_tower.name", "Радиовышка" },
            { "building.wall.name", "Частокол" },
            { "building.turret.name", "Турель" },
        };

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }
            return Ru.TryGetValue(key, out string value) ? value : key;
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(Get(key), args);
        }
    }
}
