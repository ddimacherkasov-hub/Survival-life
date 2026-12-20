# Иконки предметов: промпты для Nano Banana Pro

_19.12.2026. Предметы взяты из `Assets/_Project/Data/Items/` (37 штук, все `I_*.asset`)._

Сейчас иконок нет ни у одного предмета: поле `ItemData.icon` пустое, поэтому в полосе ресурсов на базе цветные квадраты, а рюкзак и склад показывают текст. Полоса ресурсов (`UI/ResourceBar.cs`) уже берёт `item.icon`, значит иконки ресурсов и еды появятся в игре сразу, как только их назначить. Рюкзак, склад и окна рейда пока рисуют текст, туда иконки встанут после правки их UI (это зоны LoGGerty и Димы).

## Как генерировать

1. **Nano Banana Pro, формат 1:1.** Референсы: концепт Вилли (`willy_concept.png`), чтобы совпал стиль. После первой удачной иконки (якорь) прикладывай и её тоже, чтобы все иконки были одного размера, ракурса и толщины контура.
2. **Промпт** = `[СТИЛЬ]` + `[ИКОНКА]` + середина из таблицы. Шаблон:
   `Game inventory icon of <середина> for an isometric top-down zombie survival game, [СТИЛЬ] [ИКОНКА]`
3. **Якорь: начни с `medkit`** (аптечка). Это простая и понятная форма, по ней легко судить о стиле. Когда понравится, делай остальные с ней в референсах.
4. **Варианты** (бронебойные и зажигательные патроны, второй фрагмент) делай правкой готовой картинки (Image-to-Image), промпт правки дан в таблице. Так коробка останется той же, поменяется только метка.
5. **Фон.** Nano Banana не умеет прозрачный фон, поэтому просим ровный ярко-пурпурный (magenta). В нашей палитре такого цвета нет, поэтому он легко вырезается. Вырезать можно в Photopea («Волшебная палочка» по фону → Delete) или пришли мне PNG как есть: я вырежу фон и уменьшу до 256×256 сам.
6. **Плохая иконка** (обрезана, есть тень или подставка, текст, два предмета, предмет маленький в центре) — перегенерировать.

### Общие блоки (копировать как есть)

`[СТИЛЬ]` (тот же, что в `Art_Prompts.md`)
```
drawn in a graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look with flat color areas and painted ink-hatched shadows, realistic proportions slightly simplified and stylized, gritty but clean. Muted warm earthy palette: ochre, rust, faded olive, dusty brown, deep warm shadows. Simple large shapes, readable silhouette from above, no fine noise.
```

`[ИКОНКА]`
```
Single object, slight three-quarter view from above, centered, filling about 85% of a square frame with even margins, whole object fully visible, extra-thick black outline around the whole silhouette so it reads at 64 pixels. Solid flat pure magenta background (#FF00FF), no gradient, no vignette, no frame, no ground, no cast shadow, no text, no numbers, no logos, no hands, no people.
```

Для оружия к `[ИКОНКА]` добавь в конец:
```
The weapon is placed diagonally, muzzle pointing to the upper right, side view.
```
Можно взять твой готовый концепт оружия как второй референс и написать `Turn this weapon into an inventory icon, keep its design exactly.`

## Куда класть

- Папка: `Assets/_Project/Art/UI/Icons/Items/` (папку `Art/UI` уже есть, пустая).
- Имя файла = `id` предмета, например `food_can.png`. id в сохранениях не меняется, поэтому по нему иконку не потеряем.
- PNG с прозрачным фоном, 256×256 (генерировать можно в 1024, уменьшить потом).
- В Unity запусти **Survival Life → Assign Item Icons** (`Scripts/Editor/IconsMenu.cs`): он сам ставит картинкам импорт Sprite (2D and UI), 256 px, и назначает спрайт в поле **Icon** каждого `I_*.asset` по id. В Console пишет, у каких предметов нет картинки.
- **Статус 19.12.2026:** все 37 иконок сделаны (Алекс), фон вырезан.
- **Статус 20.12.2026:** в `Art/UI/Icons/Items/` и назначены предметам иконки: ресурсы, еда и медицина, все 7 патронов, всё оружие и оба фрагмента, метательное (`grenade`, `molotov`, `acid_grenade`) снаряжение мародёра (`helmet_scavenger`, `armor_scavenger`, `pants_scavenger`, `boots_scavenger`) и блок питания радио (`radio_power_unit`) — всего 31. Фон (magenta) вырезан, 256×256. Остались 6 сюжетных (`radio_copper_coil`, `radio_amplifier`, `radio_antenna_cable`, `radio_decoder`, `serum`, `grandpa_headphones`): положить PNG и снова запустить **Assign Item Icons**.

## 1. Ресурсы и еда (первыми: видны сразу в полосе ресурсов базы)

| Файл | Предмет | Середина промпта |
|---|---|---|
| `wood.png` | Дерево | `a bundle of three old weathered wooden planks tied with a rope` |
| `metal.png` | Металл | `a small pile of rusty scrap metal: a bent sheet piece, a short pipe and a few bolts` |
| `cloth.png` | Ткань | `a folded stack of old faded fabric and rags tied with string` |
| `parts.png` | Детали | `a handful of mechanical parts: a gear, a coiled spring, a small electric motor with wires` |
| `fuel.png` | Топливо | `a red metal jerrycan with dents and fuel stains` |
| `food_can.png` | Консервы | `a dented tin food can with a faded paper label of beans` |
| `water.png` | Вода | `a plastic water bottle, half-full of clear water, with a scratched blue cap` |

## 2. Медицина

| Файл | Предмет | Середина промпта |
|---|---|---|
| `medkit.png` ⚓ | Аптечка (якорь) | `a white first-aid case with a big red cross and a scratched plastic handle` |
| `bandage.png` | Бинт | `a rolled white cloth bandage, slightly dirty, with a safety pin` |

## 3. Патроны

| Файл | Предмет | Середина промпта |
|---|---|---|
| `ammo_pistol.png` | Патроны 9 мм | `a small cardboard box of pistol ammunition, lid open, with a few brass 9mm rounds spilled in front` |
| `ammo_pistol_ap.png` | Бронебойные 9 мм | правка `ammo_pistol.png`: `Same image, but the box has a wide blue stripe and the bullet tips are painted black` |
| `ammo_rifle.png` | Патроны 7.62 | `an olive-green metal ammo can, lid open, with long brass rifle rounds` |
| `ammo_rifle_ap.png` | Бронебойные 7.62 | правка `ammo_rifle.png`: `Same image, but the can has a wide blue stripe and the bullet tips are painted black` |
| `ammo_rifle_inc.png` | Зажигательные 7.62 | правка `ammo_rifle.png`: `Same image, but the can has a wide red stripe and the bullet tips are painted red, a tiny flame symbol stencil` |
| `ammo_shotgun.png` | Патроны 12 калибра | `an open small box of red plastic shotgun shells with brass bases, two shells lying in front` |
| `ammo_shotgun_inc.png` | Зажигательные 12 кал. | правка `ammo_shotgun.png`: `Same image, but the shells are bright orange with a small flame stencil on the box` |

## 4. Оружие (можно от твоих концептов оружия)

| Файл | Предмет | Середина промпта |
|---|---|---|
| `pistol.png` | Пистолет | `a worn black semi-automatic police service pistol with scratched grips and a short tactical light under the barrel` |
| `shotgun.png` | Дробовик | `an old pump-action shotgun with a wooden stock and pump, darkened steel, the stock wrapped with tape` |
| `rifle.png` | Винтовка | `a bolt-action hunting rifle with a polished wooden stock, a scope and a leather sling` |
| `assault_rifle.png` | Автомат | `a battered military assault rifle with a curved magazine, wooden furniture and duct tape on the grip` |
| `uzi_dual.png` | Два УЗИ | `two identical compact boxy submachine guns crossed in an X, short magazines in the grips, worn black metal` |

## 5. Фрагменты оружия

| Файл | Предмет | Середина промпта |
|---|---|---|
| `rifle_fragment.png` | Фрагмент винтовки | `a broken hunting rifle part: a piece of a wooden stock with a bolt mechanism, half-wrapped in oily cloth` |
| `assault_rifle_fragment.png` | Фрагмент автомата | правка `rifle_fragment.png`: `Same style, but the part is a short assault rifle receiver with a curved magazine stub, black metal and duct tape` |

## 6. Метательное

| Файл | Предмет | Середина промпта |
|---|---|---|
| `grenade.png` | Граната | `a classic olive-green frag grenade with a pin ring and lever` |
| `molotov.png` | Коктейль Молотова | `a glass bottle filled with orange fuel with a burning rag stuffed in the neck, small bright flame` |
| `acid_grenade.png` | Кислотная граната | `a homemade grenade made from a glass jar with glowing acid-green liquid, wrapped in wire and tape with a short fuse` |

## 7. Снаряжение мародёра (один сет: ржавый металл, резина, ремни)

| Файл | Предмет | Середина промпта |
|---|---|---|
| `helmet_scavenger.png` | Шлем | `a scavenger helmet made from a bike helmet reinforced with riveted rusty metal strips` |
| `armor_scavenger.png` | Броня | `a scavenger armor vest: car-tire rubber and road-sign metal plates strapped with leather belts` |
| `pants_scavenger.png` | Штаны | `scavenger cargo pants laid flat: worn olive canvas with rubber knee pads strapped with belts, patched with road-sign metal pieces` |
| `boots_scavenger.png` | Ботинки | `a pair of heavy worn leather work boots wrapped with duct tape and strips of car-tire rubber` |

## 8. Сюжетные предметы

| Файл | Предмет | Середина промпта |
|---|---|---|
| `radio_power_unit.png` | Блок питания (радио) | `a homemade power unit: two car batteries wired together in a small wooden crate` |
| `radio_copper_coil.png` | Медная обмотка (радио) | `a large spool of shiny copper wire salvaged from a fridge motor` |
| `radio_amplifier.png` | Усилитель сигнала (радио) | `a medical-equipment signal amplifier module with knobs, a dial and loose wires` |
| `radio_antenna_cable.png` | Антенный кабель (радио) | `a coiled thick black antenna cable with brass connectors` |
| `radio_decoder.png` | Декодер (радио) | `a strange military decoder box with a small glowing green screen and toggle switches` |
| `serum.png` | Сыворотка | `a glass vial of glowing amber serum in a metal holder with a biohazard sticker` |
| `grandpa_headphones.png` | Дедовы наушники | `old leather-padded radio headphones with a long coiled cord` |

Итого 37 иконок: 7 ресурсов и еды, 2 медицины, 7 патронов (4 из них правкой), 5 оружий, 2 фрагмента, 3 метательных, 4 снаряжения, 7 сюжетных.
