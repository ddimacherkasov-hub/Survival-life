# 3D-модели и анимации

Стиль: **графическая новелла / комикс** (решено 17.12, по мотивам The Walking Dead от Telltale; раньше — «реалистично с мультяшными отголосками»): жирные чёрные контуры «тушью», рисованные текстуры с плоскими пятнами цвета и нарисованными тенями, реалистичные, чуть упрощённые пропорции, приглушённая тёплая палитра (охра, ржавчина, выцветшая олива, пыльный бурый, тёплые тени), читаемый силуэт сверху, без мелкого шума.
Окружение использует `SurvivalLife/Toon` и экранные контуры `ComicOutline`. На низком качестве контуры отключаются. Персонажи используют мягкий свет `SurvivalLife/Lab/Studio`, как у героя. Материалы скинов рисуются после обводки окружения (Render Queue 2501). Значение `_HeroMask = 1` нужно только игровому герою для силуэта за стеной.
Источник — Meshy (Image-to-3D по «якорному» концепту), анимации — Meshy или Mixamo.

## Как это устроено в игре

- Модель — только внешний вид. Коллайдеры, хитбоксы, ИИ, пули, баланс — у «кубиков», их не трогаем.
- `CharacterSkin` (ассет `Data/Skins/Skin_<id>`, у героя `Resources/Skins/Skin_Hero`): модель, вид (Zombie/Human), рост, свой аниматор (необязательно), детали на костях, какие кубики оставить.
- `CharacterVisual` вешается сам при появлении персонажа (`ZombieData.skin`, `RaiderData.skin`, герой — из Resources): ставит модель ступнями на землю нужного роста (рост × размер типа), прячет кубики, ведёт аниматор. Нет модели — остаются кубики.
- Аниматор получает: `Speed` (0 — стоит, 0.5 — идёт, 1 — бежит), `MoveX/MoveZ` (герой ходит боком и спиной, пока целится), триггеры `Attack`, `Hit` (сам по урону), `Shoot`, `Reload`, `Throw`, флаг `Dead`. Есть анимация смерти — тело падает анимацией, нет — по-старому кладётся на спину.
- Оружие в руке: `WeaponData.model` + `gripPosition/gripRotation/modelScale` (метры/градусы от кисти). У героя меняется вместе с текущим стволом, узи — в обеих руках. У рейдеров — `RaiderData.heldWeapon`.
- Боссы: ходьба, попадания и смерть — общие клипы. Свои анимации — у Крикуна и Мясника (ниже, «Боссы со своими анимациями»); остальным подключим, когда будут модели.
- База (сторона LoGGerty): выжившие, охрана, гости у ворот и дед — `ResidentFigure` (клипы Idle, Walk, Guard, Sleep и меш `Gun` внутри FBX; у выживших ещё Dig, Repair, Heal и меши `Hoe`, `Hammer`, `Bandage`); кто как выглядит — `Data/Survivors/SurvivorLooks.asset`; наряд по имени — `Data/Survivors/Wardrobes/`, вещи на том же скелете — `Art/Models/Wear/`; радистка у вышки — `RadioOperator`.

## Куда класть файлы (меню Survival Life → Models → Create Model Folders)

| Папка | Что | Имя файла |
|---|---|---|
| `Art/Models/Characters/` | персонажи (FBX со скелетом, Mixamo-скелет) | **id**: `hero`, `walker`, `runner`, `brute`, `spitter`, `police`, `armored`, `charred`, `larva`, `animator`, `boss_brute`, `boss_screamer`, `boss_butcher`, `boss_matriarch`, `boss_pyro`, `boss_ringmaster`, `boss_sorvanets`, `raider_shooter`, `raider_brawler`, `raider_sniper`, `grandpa`, `survivor_1`…`survivor_4`, `fighter_1`…`fighter_4`, `radio_operator`, `tower_sniper` |
| `Art/Models/Weapons/` | оружие (без скелета) | имя ассета без `W_`: `Pistol`, `Shotgun`, `Rifle`, `AssaultRifle`, `UziDual` |
| `Art/Models/Props/` | ящики, машины, бочки… | (следующий шаг — библиотека пропов) |
| `Art/Animations/Zombie/` | анимации зомби (FBX, In Place) | `Idle`, `Walk`, `Run`, `Attack`, `Hit`, `Death` |
| `Art/Animations/Human/` | анимации людей | `Idle`, `Walk`, `Run`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Aim`, `Shoot`, `Reload`, `Throw`, `Hit`, `Death` |

**Несколько видов одного типа.** Второй, третий… вид — `<id>_2.fbx`, `<id>_3.fbx` (пример: `charred.fbx` и `charred_2.fbx` — два разных обугленных). Setup Skins кладёт первый в `ZombieData.skin`, остальные — в `skinVariants`; каждый зомби при появлении берёт случайный вид.

**Свои модели на одной локации.** Модель может заменять обычные виды зомби только на одной локации: `nurse.fbx`, `nurse_2.fbx`, `nurse_3.fbx` — медсёстры вместо ходоков в Больнице. Пара «модель → зомби@локация» — в `ModelsMenu.LocationVariant` (`nurse` → `walker@hospital`); Setup Skins кладёт такие скины в `ZombieData.locationSkins` (id локации + список). При появлении зомби (`ZombieAI`) берёт локацию сцены (`RaidLocation.LocationId`) и, если для неё есть свои модели, выбирает одну из них; на других локациях — обычные `skin`/`skinVariants`. Тип, сила и счётчики заданий (`kills:walker`) не меняются — это тот же ходок, только с другим видом. Сцены пересоздавать не нужно.

**Смерть героя (28.12).** Состояние `Death` и флаг `Dead` в `GraphicsLab/HeroMotion.controller`, клип `Art/Animations/Hero/Hero_Death.anim` (Quaternius, CC0, источник рядом в `SOURCES.md`). `PlayerDeath.LayDown` выключает управление и запускает падение, одинаково в рейде и в ночном бою. Оружие за спиной крепится к телу (`PlayerMelee.FallWithBody`), иначе висит в воздухе; силуэт погибшего выключен, стены рядом с ним прозрачные.

**Герой на бегу.** `CombatStride` подбирает смесь ходьбы и бега под скорость, чтобы ступни стояли на земле (клип бега — спринт 7,4 м/с, герой бежит 5): таблица `Paces` измерена по клипам, поменяли клип — измерить заново. `SidearmPose`: без стрельбы пистолет и узи просто в руках, руки машут как в клипе; прицел, выстрел и перезарядка возвращают стойку. Длинное оружие всегда в двух руках, качается корпус. После выстрела стойка держится 0,7 с (`PlayerShooter.AimHold`).

**Выстрел из дула.** Настоящая пуля (`Bullet`, корень префаба `P_Bullet`) летит на высоте пояса 0,9 м: так работают укрытия и попадания, это не трогать. Видны шарик и след на дочернем объекте `View`: `PlayerShooter.LateUpdate` после стойки зовёт `Bullet.ShowFrom(дуло)`, и они летят по прямой от дула к цели. У врага в рост человека пуля и кровь показаны на груди (`ShownHit`), у низких целей и стен — в точке попадания. Точка вылета настоящей пули — в 0,7 м от оси героя, поэтому `Bullet.Launch` сначала проверяет отрезок от оси до неё: враг вплотную получает урон, а тонкая стена между героем и дулом пулю держит.

**Быстрые зомби.** Клип бега рассчитан на `runSpeed` скина (×рост). Если зомби бежит быстрее (Бегун — 6 м/с), `CharacterVisual` поднимает параметр `MoveRate` аниматора (`AC_Zombie`, скорость состояния Locomotion) до `Speed` (не больше 2,5) — ноги успевают за телом. Медленнее клипа — `MoveRate` = 1, работает обычная смесь покой/ходьба/бег.

**Общие клипы зомби** (`Art/Animations/Zombie/`, сейчас свои — из Blender, с 20.12.2026) рассчитаны на рост скина 2.3 м и бег 4 м/с (`Skin_<id>.height` / `runSpeed` — Setup Skins ставит их новым скинам зомби). Модель Meshy с риггингом (`…_animate.fbx`, скелет `mixamorig:*`) подходит как есть: Humanoid сам сопоставит кости, встроенную анимацию можно выкинуть — зомби ходят на общих клипах. Если делаешь клипы сам в Blender — экспортируй **вместе с сеткой персонажа** (скелет + меш): без сетки в FBX нет bind pose, Unity берёт за исходную позу кадр 0 и теряет всё постоянное — наклон корпуса, согнутые колени.

Имена анимаций можно с приставками: «Zombie Walk», «zombie_attack_bite» — роль ищется по слову (death/dying, reload, throw, shoot/fire, hit/impact, attack/punch/bite, aim, strafe left/right, walk back/backward, run, walk, idle). Обязателен только `Idle`; нет `Run` — бег ходьбой, нет `WalkBack` — ходьба задом наперёд, нет одного стрейфа — зеркало другого.

**Свой скелет (Личинка `larva`, Матка `boss_matriarch`, Конферансье `boss_ringmaster`, Сорванец `boss_sorvanets`).** Скелет свой (Generic), клипы — в том же FBX, что и модель (дубли `Armature|Larva_Idle` → клип `Larva_Idle`; `*_Idle` и `*_Crawl` идут по кругу). Список таких id, их рост и скорость клипа ползания — в `Scripts/Editor/CreatureModels.cs`. Setup Skins собирает для них свой аниматор `Data/Skins/AC_<Имя>.controller`, если его ещё нет (Build Animators — пересобирает), из тех клипов, что есть, по окончанию имени: `_Idle`, `_Crawl`, `_Death` — обязательно; `_Bite`/`_Spit`/`_Attack` → Attack, `_Lob` → Throw, `_Burst` → Scream + ScreamRate (пик на 1 с), `_Hit` → добавочный слой. `_Birth` → Birth. Матка (23.12): скелет 72 кости и клипы Idle, Crawl, Spit, Lob, Burst, Birth, Hit, Death; в клипе Birth личинка исчезает на 2.5 с, и в этот миг `BossMatriarch` ставит на её место настоящую — меняешь клип, меняй и `BirthDropTime`. Конферансье (23.12): стоит на месте, действия `Vanish`, `Appear`, `Throw`, `Conduct`, `Strike`, `Sweep` — состояние аниматора и скорость `<имя>Rate`, пик на 1-й секунде; первый дубль в FBX — `Ringmaster_00_Bind` (поза покоя, по ней Unity меряет рост); кость `Wand` — палочка. Сорванец (23.12): четыре слоя аниматора (тело, руки от пояса, отдача очереди, попадание), клипы рук и тела запускает код (`SorvanetsBody`), а не параметры; у скина `silhouetteBias` 2.2 — иначе красный силуэт «сквозь стены» проступал на нём самом. Рейдеры `raider_shooter`, `raider_brawler`, `raider_sniper` (23.12) — так же, три слоя (тело, верх тела, попадание), клипы ставит `RaiderBody`; кости `Gun`, `Muzzle` (дуло), `Grenade`; оружие и граната на общем материале `M_raider_arms`; `RaiderData.heldWeapon` для них не нужен, вспышка и гильзы — `muzzleFlash` / `shellEject`.

**Боссы со своими анимациями (Мясник `boss_butcher`).** Скелет Humanoid (Meshy), клипы — в том же FBX (`Armature|Butcher_Cleaver` → клип `Butcher_Cleaver`). Список таких id, их рост, скорость и роли клипов — в `Scripts/Editor/BossModels.cs`; Setup Skins собирает аниматор `Data/Skins/AC_<Имя>.controller`, если его ещё нет (Build Animators — пересобирает). Обязательны `_Idle`, `_Walk`, `_Run`, `_Death`; `_Hit` — добавочный слой. Действия (Мясник: `Cleaver`, `Hook`, `ChargeWindup`) — триггер с тем же именем и скорость `<имя>Rate`: пик клипа на 1-й секунде, код зовёт `Visual.Action("Cleaver", windup)` — удар в анимации совпадает с концом предупреждения. Удержания (`Charge`, `Stunned`) — клип по кругу, пока `Visual.SetFlag(имя, true)`. Верх тела (`Roar`) — только руки и корпус, ноги идут дальше. Первым дублем в FBX — `*_Bind` (поза покоя): FBX берёт исходную позу модели из первого кадра первого дубля, иначе Unity строит рост и аватар по чужой позе; этот дубль не клип.

**Бугай (`boss_brute`).** Та же схема, действия `Punch`, `Stomp`, `Throw`. Клип ходьбы стоит на Speed 0.741 (`WalkAt` в `BossModels.cs`) — ровно его 2.1 м/с, бег (1) — шаг в ярости 2.84 м/с; меняешь `chaseSpeed` — поправь и их, иначе ноги заскользят. Модель в FBX должна смотреть в +Z Unity: настройка `axis_forward` в Blender этого не меняет, поворачивать надо сами данные.

**Пироман (`boss_pyro`).** Та же схема, действия `Wave`, `Throw`, `Slam`. Клип ходьбы стоит на Speed 0.741 — его 2.6 м/с, бег (1) — шаг в ярости 3.51 м/с; меняешь `chaseSpeed` — поправь `RunSpeed` и `WalkAt` в `BossModels.cs`. Карта свечения `boss_pyro_emission.png`: яркостью управляет `PyroFire.cs`.

**Мирные NPC (Торговец `trader`, гонец рейдеров `raider_envoy`).** Устроены как боссы со своими анимациями (`Scripts/Editor/BossModels.cs`, флаг `Npc`): Humanoid Meshy, клипы в том же FBX — только `<Имя>_Idle` и `<Имя>_Walk` (из Blender, бега, атак и смерти нет). Скины `Data/Skins/Skin_trader` / `Skin_raider_envoy` (рост 2.3 / 2.35 м — чуть ниже героя базы, `runSpeed` 3.2: ходьба 1.6 м/с = Speed 0.5), аниматоры `AC_Trader` / `AC_RaiderEnvoy`. На базе их ставит генератор (`BaseSceneBuilder.BuildArrivingFigure`): объект показывают, пока гость здесь, — `Camp/ArrivingFigure.cs` ведёт его от точки появления (Торговец — от кабины фургона, гонец — с дороги) к месту ожидания и разворачивает к воротам; покой без поворотов головы и тела. Нет скина — остаются кубики. Оружия у гонца пока нет (моделей оружия в проекте ещё нет).

Текстуры кладём рядом с FBX. Карта нормалей — в имени `normal`, `nrm` или `_n`. Карта свечения — `<id>_emission.png` (или `emissive`/`glow`) в `Textures/<id>/`: Setup Skins ставит её в материал Studio (Glow Map, яркость — Glow Color).

## Что Unity делает сама (ModelImportRules, при первом импорте)

- FBX: Bake Axis Conversion, масштаб из файла, без камер/света, материалы URP; персонажи и анимации — Humanoid; оружие/пропы — без скелета.
- Анимации: на месте (корень не уезжает и не крутится, высота — как в клипе), Idle/Walk/Run/Aim/стрейфы — по кругу.
- Для персонажей готовим текстуры 2048×2048. В группе `Characters` высокое, среднее и низкое качество дают до 2048, 1024 и 512 пикселей соответственно. На телефонах используется ASTC 6×6. Остальные модели используют до 1024 пикселей, оружие и пропы на телефоне до 512. Карты металла, шероховатости и AO импортируются в линейном пространстве.
- Материалы пришли серыми — выдели FBX → **Survival Life → Models → Extract Materials (URP) for Selected**.

## Порядок действий

1. Положить FBX по папкам (имя = id).
2. **Survival Life → Models → Build Animators** — после добавления/замены анимаций.
3. **Survival Life → Models → Setup Skins** — после добавления моделей персонажей и оружия.
4. Play. Сцены пересоздавать не нужно. Подправить рост/поворот — в `Data/Skins/Skin_<id>` (`height`, `yawOffset`), хват оружия — в `W_*`. Свет и тени модели — в её материале `Data/Skins/Materials/M_<id>`. Setup Skins создаёт материал один раз. Яркость задаёт `Exposure`, мягкость перехода в тень — `Diffuse wrap`, подсветку края — `Edge light`.
5. `git add -A && git commit -m "..." && git push` (FBX и текстуры идут через LFS).

## Meshy: как генерировать

Модель картинок — **Nano Banana Pro**, соотношение **1:1**; на какой модели сделан «якорь», на той и все остальные. Название игры в промпт не пишем — описываем стиль.

1. Общая часть стиля (в начало каждого промпта): `... drawn in a graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look with flat color areas and painted ink-hatched shadows, realistic proportions slightly simplified and stylized, gritty but clean. Muted warm earthy palette: ochre, rust, faded olive, dusty brown, deep warm shadows. Simple large shapes, readable silhouette from above, no fine noise.`
2. Общая часть позы (в конец): `Strict A-pose: arms straight and angled 45 degrees away from the body, legs apart, hands open, fingers separated, standing straight, facing the camera at eye level, symmetrical front view. Neutral flat light-grey background, even soft lighting, no ground shadows, no weapons, single character, centered.`
3. Первый «якорь» — ходок (готовый промпт ниже) или герой; остальные — Image-to-Image от якоря, в середине описываем только отличия.

Ходок (`walker`): `Full-body character concept of a shambling zombie "walker" for an isometric top-down survival game, <стиль>. Average-build adult man, rural town civilian: torn plaid flannel shirt, dirty work jeans, worn boots. Pale grey-green decaying skin with a warm tint, sunken eyes, messy hair, dark dried blood stains and rips, no exposed organs. <поза>`
3. Image-to-3D → **Remesh** (персонаж 5–8 тыс. треугольников, босс до 10–12 тыс., оружие/проп 1–3 тыс.) → **Rigging** (humanoid, скелет Mixamo) → экспорт **FBX** без анимаций.
4. Анимации — отдельными FBX (In Place), из Meshy или Mixamo, имена по таблице выше.
5. Вариации зомби (полицейский, обугленный, рабочий) — **Retexture** базового тела; каски/жилеты — деталями на костях (`CharacterSkin.attachments`).

## Постройки базы (с 18.12.2026, LoGGerty)

**Как работает.** FBX в `Art/Models/Buildings/` по имени `<id>_<уровень>.fbx` (`house_1`, `wall_2`, ветка турели — `turret_flamethrower` / `turret_minigun_2`) при импорте сам ставится в `BuildingLevel.model` (меню **Survival Life → Models → Assign Building Models** — то же вручную, в консоли — что встало и какие файлы не подошли по имени). Сцену пересоздавать не нужно.
- На участке модель **вписывается** в него пропорционально (`BuildingData.modelFill`, по умолчанию 0,9; у ограды — 1), низом на землю, по центру — масштаб из Meshy не важен.
- **Разворот** (по 4 сторонам): перед модели (+Z) — к центру базы (`modelFacing` = Двор: дверь во двор) или наружу (Наружу: частокол, турели, всё у ограды). Перед у FBX не тот — `modelYaw` (90 / 180 / −90).
- Кроме FBX подходят префабы с тем же именем: так встают модели, собранные кодом (`ProceduralBuildings`, меню **Survival Life → Models → Build Procedural Buildings**, 37 моделей по концептам — `Building_Models.md`).
- Нет модели уровня — модель младшего уровня; нет ни одной — коробка-заглушка (как раньше). Пока идёт первая стройка — тёмный фундамент.
- Коробка остаётся **невидимым коллайдером** (герой не проходит сквозь постройку, клики и просвет как раньше). Коллайдеры из FBX удаляются. Повреждение — модель темнеет и краснеет, удар — красная вспышка и дрожь.
- Размеры участков: большой 8 × 6 м, малый 4 × 4, у ограды 3 × 1,5 (вдоль забора), гараж и застава — свои.

**Все 48 моделей по уровням с готовыми промптами для Text to 3D** — `Docs/02_Design/Building_Models.md`.

**Стройка на участке:** первая стройка — тёмный фундамент, вокруг леса из брусков, над ним поднимается из-под земли модель 1 ур. (нет модели — коробка) по готовности стройки; улучшение — леса вокруг того, что стоит; достроили — облако пыли (`Camp/BuildDust`) и короткий «подпрыг». Отмена стройки — без пыли.

**Промпты (картинка — Nano Banana Pro 1:1, первой — Дом-«якорь», остальные — Image-to-Image от него).** Общий стиль — `<стиль>` из раздела выше. Ракурс для построек (вместо позы персонажа): `Isometric three-quarter view from above (about 35 degrees), the whole object fully visible and centered, isolated on a neutral flat light-grey background, even soft lighting, no ground plane, no cast shadows, no people, no text, single object.`

| id | Remesh | Промпт (середина) |
|---|---|---|
| `house` | 6–8 тыс. | `Game asset concept of grandpa's old farmhouse for an isometric top-down zombie survival game, <стиль> Small one-storey rural wooden farmhouse with a pitched corrugated-metal roof patched with rusty sheets, a brick chimney, a covered front porch with two steps, faded ochre-painted plank walls with peeling paint, windows boarded up with nailed planks, a rain barrel at the corner, a hand-painted warning sign on the porch. Rectangular footprint about 8 by 6 meters, compact solid shape.` |
| `garden` | 2–3 тыс. | `Game asset concept of a small survivor vegetable garden ..., <стиль> Raised wooden planter boxes with rows of cabbages, potatoes and tomatoes tied to stakes, dark tilled soil, a low fence of mismatched planks and chicken wire, a watering can and a hoe leaning on the fence. Square footprint 4 by 4 meters, low and flat.` |
| `wall` | 1–2 тыс. | `Game asset concept of one straight segment of a makeshift defensive palisade wall ..., <стиль> Sharpened vertical logs of uneven height bound with wire and rope, reinforced with nailed rusty scrap-metal sheets and an old car door, diagonal planks bracing the back side. Segment about 4 meters long, 2.5 meters tall, thin, flat ends so segments can line up end to end.` |
| `turret` | 3–4 тыс. | `Game asset concept of a makeshift survivor gun turret ..., <стиль> A scavenged heavy machine gun on a rotating base made from a truck wheel hub, a welded scrap-metal shield plate with rust and faded painted hazard stripes, sandbags stacked in a ring around the base, an ammo box with a belt feeding the gun, cables running to a car battery. Footprint about 2 by 2 meters.` (на участке у ограды — ~1,5 м) |

Meshy: Image-to-3D → Remesh → **без риггинга** → FBX. Текстура — да, PBR не нужен (Toon берёт цвет). Симметрию выключить. Концепт с землёй или травой под объектом — перегенерировать картинку.

## Порядок моделей

**Полный список моделей, которые осталось сделать (~118), с готовыми промптами для концептов — `Docs/02_Design/Art_Prompts.md`.**

1. Герой + обычный зомби (`walker`) — проверка всей цепочки.
2. Остальные зомби (база + перекраски, уникальные — толстяк, плевун, личинка).
3. Боссы. 4. Рейдеры + оружие. 5. Пропы (библиотека пропов — следующий шаг кода). 6. Постройки базы (LoGGerty).
