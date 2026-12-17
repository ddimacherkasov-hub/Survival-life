# 3D-модели и анимации

Стиль: **графическая новелла / комикс** (решено 17.12, по мотивам The Walking Dead от Telltale; раньше — «реалистично с мультяшными отголосками»): жирные чёрные контуры «тушью», рисованные текстуры с плоскими пятнами цвета и нарисованными тенями, реалистичные, чуть упрощённые пропорции, приглушённая тёплая палитра (охра, ржавчина, выцветшая олива, пыльный бурый, тёплые тени), читаемый силуэт сверху, без мелкого шума.
В игре стиль доводят шейдеры: `SurvivalLife/Toon` (свет и тень ступенькой, тёплая тень, контровой свет; материалы моделей переводятся на него сами при импорте) и экранные контуры `ComicOutline` по силуэтам и изломам (на низком качестве выключены). Меню **Survival Life → Graphics → Setup Comic Style** / **Revert to URP Lit**.
Источник — Meshy (Image-to-3D по «якорному» концепту), анимации — Meshy или Mixamo.

## Как это устроено в игре

- Модель — только внешний вид. Коллайдеры, хитбоксы, ИИ, пули, баланс — у «кубиков», их не трогаем.
- `CharacterSkin` (ассет `Data/Skins/Skin_<id>`, у героя `Resources/Skins/Skin_Hero`): модель, вид (Zombie/Human), рост, свой аниматор (необязательно), детали на костях, какие кубики оставить.
- `CharacterVisual` вешается сам при появлении персонажа (`ZombieData.skin`, `RaiderData.skin`, герой — из Resources): ставит модель ступнями на землю нужного роста (рост × размер типа), прячет кубики, ведёт аниматор. Нет модели — остаются кубики.
- Аниматор получает: `Speed` (0 — стоит, 0.5 — идёт, 1 — бежит), `MoveX/MoveZ` (герой ходит боком и спиной, пока целится), триггеры `Attack`, `Hit` (сам по урону), `Shoot`, `Reload`, `Throw`, флаг `Dead`. Есть анимация смерти — тело падает анимацией, нет — по-старому кладётся на спину.
- Оружие в руке: `WeaponData.model` + `gripPosition/gripRotation/modelScale` (метры/градусы от кисти). У героя меняется вместе с текущим стволом, узи — в обеих руках. У рейдеров — `RaiderData.heldWeapon`.
- Боссы: пока ходьба, попадания и смерть. Свои атаки (`Visual.Attack()` в наследниках `BossBase`) — подключим, когда будут модели боссов.
- База (сторона LoGGerty): выжившим и охране можно вешать `CharacterVisual.Attach(объект, скин)`.

## Куда класть файлы (меню Survival Life → Models → Create Model Folders)

| Папка | Что | Имя файла |
|---|---|---|
| `Art/Models/Characters/` | персонажи (FBX со скелетом, Mixamo-скелет) | **id**: `hero`, `walker`, `runner`, `brute`, `spitter`, `police`, `armored`, `charred`, `larva`, `animator`, `boss_brute`, `boss_screamer`, `boss_butcher`, `boss_matriarch`, `boss_pyro`, `boss_ringmaster`, `boss_sorvanets`, `raider_shooter`, `raider_brawler`, `raider_sniper` |
| `Art/Models/Weapons/` | оружие (без скелета) | имя ассета без `W_`: `Pistol`, `Shotgun`, `Rifle`, `AssaultRifle`, `UziDual` |
| `Art/Models/Props/` | ящики, машины, бочки… | (следующий шаг — библиотека пропов) |
| `Art/Animations/Zombie/` | анимации зомби (FBX, In Place) | `Idle`, `Walk`, `Run`, `Attack`, `Hit`, `Death` |
| `Art/Animations/Human/` | анимации людей | `Idle`, `Walk`, `Run`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Aim`, `Shoot`, `Reload`, `Throw`, `Hit`, `Death` |

Имена анимаций можно с приставками: «Zombie Walk», «zombie_attack_bite» — роль ищется по слову (death/dying, reload, throw, shoot/fire, hit/impact, attack/punch/bite, aim, strafe left/right, walk back/backward, run, walk, idle). Обязателен только `Idle`; нет `Run` — бег ходьбой, нет `WalkBack` — ходьба задом наперёд, нет одного стрейфа — зеркало другого.

Текстуры кладём рядом с FBX. Карта нормалей — в имени `normal`, `nrm` или `_n`.

## Что Unity делает сама (ModelImportRules, при первом импорте)

- FBX: Bake Axis Conversion, масштаб из файла, без камер/света, материалы URP; персонажи и анимации — Humanoid; оружие/пропы — без скелета.
- Анимации: на месте (корень не уезжает и не крутится, высота — как в клипе), Idle/Walk/Run/Aim/стрейфы — по кругу.
- Текстуры: нормали по имени, 1024 на ПК, ASTC 1024 на телефоне (оружие и пропы — 512), металл/шероховатость/AO — линейные.
- Материалы пришли серыми — выдели FBX → **Survival Life → Models → Extract Materials (URP) for Selected**.

## Порядок действий

1. Положить FBX по папкам (имя = id).
2. **Survival Life → Models → Build Animators** — после добавления/замены анимаций.
3. **Survival Life → Models → Setup Skins** — после добавления моделей персонажей и оружия.
4. Play. Сцены пересоздавать не нужно. Подправить рост/поворот — в `Data/Skins/Skin_<id>` (`height`, `yawOffset`), хват оружия — в `W_*`.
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

## Порядок моделей

1. Герой + обычный зомби (`walker`) — проверка всей цепочки.
2. Остальные зомби (база + перекраски, уникальные — толстяк, плевун, личинка).
3. Боссы. 4. Рейдеры + оружие. 5. Пропы (библиотека пропов — следующий шаг кода). 6. Постройки базы (LoGGerty).
