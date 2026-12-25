# CLAUDE.md — инструкции для Claude (и людей) в проекте Survival life

Читай этот файл перед любой задачей. Текущий статус и открытые решения — в `Docs/PROGRESS.md`.
Дизайн игры — в `Docs/` (концепт, механики, сюжет, архитектура, роадмап).

## Проект
- Игра: выживание в зомби-апокалипсисе на ферме деда + управление лагерем. Рабочее название в доках — ZombieFarm.
- Движок: **Unity 6.7 LTS (6000.7.0f1)**, URP, новый Input System. Другую версию не использовать.
- Платформы: мобильные (только горизонтальная ориентация) + ПК Windows.
- Команда: двое (ddimacherkasov-hub и LoGGerty), общий репо, ветка `main`.

## Структура
- Всё своё — в `Assets/_Project/`: `Scripts/<Система>/`, `Data/` (ScriptableObject-ассеты), `Prefabs/`, `Scenes/`, `Art/`.
- Неймспейсы: `SurvivalLife.<Папка>` (Core, Player, Combat, Enemies, Items, Raid, Camp, Quests, Save, UI, Localization, Visual, EditorTools).
- 3D-модели: FBX в `Art/Models/Characters/<id>.fbx` и `Art/Animations/Zombie|Human/`, меню **Survival Life → Models** (Build Animators, Setup Skins). Модель — только вид (`CharacterVisual`), коллайдеры и хитбоксы остаются у «кубиков». Подробно — `Docs/02_Design/Models_Plan.md`.
- Комиксы: картинки и места надписей — `Art/Comics/<имя>/`, меню **Survival Life → Comics → Build Comics** собирает `Resources/Comics/<имя>.asset`. `intro` — при новой игре, имя как id локации — после первой победы над её боссом. Тексты — ключи `comic.*`, переносы строк в них стоят под рисунок.
- Скрипты редактора — в `Scripts/Editor/` (отдельная editor-сборка).

## Как устроены сцены (ВАЖНО)
- Сцены `Base_Prototype` и `Raid_Prototype` **генерируются кодом** из меню **Survival Life**:
  - `Create Default Items` / `Create Default Buildings` — создают недостающие ассеты в `Data/` (существующие не трогают);
  - `Create Raid Prototype Scene` / `Create Base Prototype Scene` — пересоздают сцену целиком.
- Генераторы: `Scripts/Editor/PrototypeSceneBuilder.cs`, `BaseSceneBuilder.cs`, `ItemsMenu.cs`, `BuildingsMenu.cs`.
- Новое на сцене добавляй **через генератор**, а не руками в сцене — иначе пропадёт при пересоздании.
- Префабы `P_Zombie`, `P_ItemPickup`, `P_Grenade` пересоздаются генератором рейда; `P_Bullet` создаётся один раз.
- Пересоздаёт сцены **один человек за раз** (договориться в чате), потом коммит + пуш. Второй делает `git pull`.

## Правила кода
- **Данные — в ScriptableObject** (`ItemData`, `WeaponData`, `LootTable`, `BuildingData`...), баланс не хардкодить в логике.
- **Тексты только по ключам** через `Loc.Get("ключ")` / `Loc.Format(...)`. Русский (источник) — в `Scripts/Localization/Loc.cs`; украинский и английский — `Resources/Localization/uk.txt` и `en.txt` («ключ<TAB>текст», `\n` — перенос). Новый текст добавляй только в `Loc.cs` — пока нет перевода, показывается русский; недостающее — **Survival Life → Localization → Check Translations**. Ключи: `ui.<экран>.<что>`, `item.<id>.name`, `building.<id>.name`. `devName` у ассетов — только для редактора/отладки.
- **Статические поля/события/автосвойства**: Unity 6.7 требует `[AutoStaticsCleanup]` или `[NoAutoStaticsCleanup]` (`using Unity.Scripting.LifecycleManagement;`) **и** `partial` у класса — иначе предупреждения UAL0010/UAL0013, а без `partial` — ошибка компиляции. Лучше вообще избегать статики.
- `Object.FindFirstObjectByType` устарел — использовать `FindAnyObjectByType`.
- Ввод: `InputAction` в коде (клавиатура/мышь + геймпад). Экранные кнопки телефона — `OnScreenButton`/`OnScreenStick`, эмулирующие геймпад.
- **.meta-файлы** коммитить всегда. Если создаёшь .cs вне Unity — создай и `.meta` со случайным guid (иначе у двух людей Unity сгенерирует разные guid и сломаются ссылки).
- Герой на слое `Ignore Raycast` (2): свои пули/лучи видимости в него не упираются.
- Связь систем: события C# (`Health.Died`, `Inventory.Changed`, `NoiseEvents.NoiseMade`...).
- Сохранение: `Scripts/Save/GameSession.cs` (JSON в `Application.persistentDataPath/survival_life_save.json`, поле `version`, сейчас 34: набор героя `kit` + склад (с ящиками еды, воды и патронов) + лагерь (с ловушками у ограды, тиром, грузовиком, заставой у дороги и аванпостами на локациях) `CampState` (с крафтом в постройках, прочностью обороны, ночными нападениями, календарём сезонов, заданиями и счётчиками игры, деталями радио в вышке, выжившими (с вещами, охраной, вылазками и ранениями) и спасёнными, что ждут у ворот, радиовещанием с гостями у ворот, событиями радиовышки, торговцем, историями выживших (просьбы и ссоры), заказами на рейд, рейдерами (угроза, гонец, налёт, чёрный рынок, мягкий старт), журналом событий и мебелью в интерьере Дома, пройденными шагами обучения, судьбой деда, ветками улучшения построек, флагом «все участки открыты» для старых игр) + выбранная локация + рюкзак героя `carried` — неразгруженная добыча). id рецептов крафта тоже не менять. Меняешь формат — подними `version` и загружай старый. id предметов/построек/участков/локаций/мебели/заданий/событий вышки/обменов торговца, лотов чёрного рынка, шагов обучения и веток построек (`flamethrower`, `minigun`), ловушек (`stakes`, `wire`) (`lot_large_1`, `junkyard`, `bed`, `act1_garden`, `cache_hunter`...) в сохранениях — не менять. Таймеры — в реальном времени (UTC).

## Git
- Перед работой: `git pull`. После: `git status` → `git add -A && git commit -m "..." && git push`.
- `rejected (fetch first)` → `git pull --no-edit && git push`. При CONFLICT — остановиться и написать напарнику.
- Одну сцену/префаб одновременно не редактируем. Коммиты маленькие и частые.
- Большие файлы (модели, текстуры, звук) идут через Git LFS автоматически (`.gitattributes`).

## Порядок работы над фичей (из роадмапа)
Данные (SO) → логика → UI → ассеты → тест → баланс. Маленькими шагами, каждый шаг проверяется в Play.
