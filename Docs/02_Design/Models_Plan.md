# 3D-модели и анимации

Стиль: **реалистично с мультяшными отголосками** (чуть утрированные пропорции, читаемый силуэт сверху, стилизованные текстуры без мелкого шума).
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

1. «Якорный» концепт героя (Text-to-Image): `stylized semi-realistic zombie apocalypse survivor, slightly exaggerated chunky proportions, bold readable silhouette for top-down isometric view, clean hand-painted textures, no micro-noise, A-pose, arms away from body, legs apart, facing camera, neutral solid background`.
2. Остальные — Image-to-Image от героя, описываем только отличия: `zombie runner in ripped sports hoodie, decaying skin, same art style and proportions, A-pose`.
3. Image-to-3D → **Remesh** (персонаж 5–8 тыс. треугольников, босс до 10–12 тыс., оружие/проп 1–3 тыс.) → **Rigging** (humanoid, скелет Mixamo) → экспорт **FBX** без анимаций.
4. Анимации — отдельными FBX (In Place), из Meshy или Mixamo, имена по таблице выше.
5. Вариации зомби (полицейский, обугленный, рабочий) — **Retexture** базового тела; каски/жилеты — деталями на костях (`CharacterSkin.attachments`).

## Порядок моделей

1. Герой + обычный зомби (`walker`) — проверка всей цепочки.
2. Остальные зомби (база + перекраски, уникальные — толстяк, плевун, личинка).
3. Боссы. 4. Рейдеры + оружие. 5. Пропы (библиотека пропов — следующий шаг кода). 6. Постройки базы (LoGGerty).
