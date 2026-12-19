# Модели, которые осталось сделать, и промпты для концептов

_Собрано 19.12.2026 (LoGGerty) из `Models_Plan.md`, `Locations_and_Bosses.md`, `Raiders.md`, `Survivors.md`, `Story_and_Quests.md` и данных в `Data/`._

**Уже есть:** герой `hero` (Вилли, Дмитро, 19.12 — его концепт и есть якорь для людей), постройки базы (37 процедурных моделей, `Building_Models.md`), забор и ворота, инструменты (`Art/Models/Props/Tools/`), анимации людей и работы (`Art/Animations/Human`, `Crafting`). **Нет:** остальных персонажей, оружия, предмета, мебели и пропа локаций — всё ниже.

## Как пользоваться

1. Картинка: **Nano Banana Pro**, 1:1. Промпт = `[СТИЛЬ]` + середина из таблицы + блок ракурса (`[ПОЗА]`, `[ОРУЖИЕ]` или `[ПРЕДМЕТ]`).
2. «Якоря»: **герой** (уже сделан — бери его картинку) и **ходок**. Все остальные персонажи — Image-to-Image от подходящего якоря (люди — от героя, зомби — от ходока, чтобы стиль и пропорции совпали). Предметы и пропы — от одного удачного предмета-якоря (например, ящика патронов).
3. Meshy: Image-to-3D → **Remesh** (бюджет в таблице) → персонажи — **Rigging** (humanoid, скелет Mixamo), остальное — без скелета → **FBX**. Симметрию у персонажей включить, у предметов — по виду.
4. Плохой концепт (тень на полу, обрезано, два персонажа, оружие в руках у персонажа) — перегенерировать картинку, а не чинить модель.
5. Название игры и реальные бренды в промпт не пишем.

### Общие блоки (копировать как есть)

`[СТИЛЬ]`
```
drawn in a graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look with flat color areas and painted ink-hatched shadows, realistic proportions slightly simplified and stylized, gritty but clean. Muted warm earthy palette: ochre, rust, faded olive, dusty brown, deep warm shadows. Simple large shapes, readable silhouette from above, no fine noise.
```

`[ПОЗА]` — персонажи
```
Strict A-pose: arms straight and angled 45 degrees away from the body, legs apart, hands open, fingers separated, standing straight, facing the camera at eye level, symmetrical front view. Neutral flat light-grey background, even soft lighting, no ground shadows, no weapons, single character, centered.
```

`[ОРУЖИЕ]` — оружие
```
Clean side view (profile), the weapon lying horizontally, muzzle pointing right, whole weapon fully visible and centered, isolated on a neutral flat light-grey background, even soft lighting, no hands, no shadows, no text, single object.
```

`[ПРЕДМЕТ]` — предметы, мебель, пропы
```
Isometric three-quarter view from above (about 35 degrees), the whole object fully visible and centered, isolated on a neutral flat light-grey background, even soft lighting, no ground plane, no cast shadows, no people, no text, single object.
```

Шаблон персонажа: `Full-body character concept of <кто> for an isometric top-down survival game, [СТИЛЬ] <внешность>. [ПОЗА]`
Шаблон вещи: `Game asset concept of <что> for an isometric top-down zombie survival game, [СТИЛЬ] <описание>. [ПРЕДМЕТ или ОРУЖИЕ]`

---

## 1. Люди на базе — `Art/Models/Characters/` (5–8 тыс. треугольников, Rigging)

| id | Кто | Середина промпта |
|---|---|---|
| `hero` ⚓ ✅ | Вилли, герой (сделан) | `a teenage boy survivor, about 15 years old, slim build: faded red hooded sweatshirt under an oversized dark-blue police windbreaker that belonged to his father, worn jeans with a torn knee, dirty sneakers, a small canvas backpack, a leather pistol holster on the belt, fingerless gloves, messy brown hair, a bandage plaster on the cheek, determined tired face` |
| `grandpa` | Дед (после финала живёт в лагере) | `an old farmer about 70 years old, lean but strong, grey stubble and bushy eyebrows: patched denim overalls over a faded checked shirt, a worn straw hat, old radio headphones around the neck, rubber farm boots, a bandaged forearm (healed bite), kind stubborn face` |
| `survivor_1` | Выживший (мужчина, рабочий) | `an adult man survivor in his 40s, stocky: grease-stained mechanic coveralls with sleeves tied at the waist, grey t-shirt, work boots, a cap, short beard` |
| `survivor_2` | Выжившая (женщина, фермер) | `an adult woman survivor in her 30s, athletic: olive canvas jacket, rolled-up jeans, rubber boots, a scarf tied over her hair, work gloves tucked in a pocket` |
| `survivor_3` | Выживший (парень, городской) | `a young man survivor in his 20s, thin: torn hoodie, cargo pants with many pockets, sneakers wrapped with duct tape, a knit beanie, glasses mended with tape` |
| `survivor_4` | Выжившая (пожилая, медсестра) | `an older woman survivor in her 50s: faded teal nurse scrubs under a long brown cardigan, comfortable shoes, grey hair in a bun, reading glasses on a cord` |
| `trader` | Торговец у ворот | `a wandering trader man in his 50s, heavy-set: long dusty duster coat with many sewn-on pouches, wide-brimmed hat, a big frame backpack piled with goods, scarf, goggles pushed up on the hat, sly friendly grin` |

Выжившие — 4 базовых тела; дальше варианты — **Retexture** (другие цвета одежды, волосы). В коде скин выжившим вешается через `CharacterVisual.Attach` (`Survivors.md`).

## 2. Зомби — `Art/Models/Characters/` (5–8 тыс., Rigging)

| id | Кто | Середина промпта |
|---|---|---|
| `walker` ⚓ | Ходок | `a shambling zombie "walker". Average-build adult man, rural town civilian: torn plaid flannel shirt, dirty work jeans, worn boots. Pale grey-green decaying skin with a warm tint, sunken eyes, messy hair, dark dried blood stains and rips, no exposed organs` |
| `runner` | Бегун | `a fast lean zombie "runner", young adult in a ripped running tracksuit and one sneaker, wiry starved body, hunched aggressive posture still kept in A-pose, pale grey-green skin, wild hair, blood around the mouth` |
| `brute` | Толстяк | `a huge obese zombie "brute", bald, a stained sleeveless undershirt stretched over a massive belly, suspenders, butcher-style apron remains, thick arms, swollen grey-green skin with dark bruises` |
| `spitter` | Плевун | `a ranged zombie "spitter", thin woman with a bloated glowing yellow-green throat sac, acid stains running down the chin and chest, torn sundress and cardigan, sickly yellow-green skin patches` |
| `police` | Полицейский | `a zombie police officer: dark-blue uniform shirt with a badge, utility belt, torn trousers, cracked riot helmet with the visor up, grey-green skin, blood on the collar` (можно Retexture ходока + шлем деталью) |
| `armored` | Бронированный (охрана нефтебазы) | `a zombie security guard in heavy protective gear: scratched tactical vest with plates, kneepads, hard hat, high-visibility stripes faded and dirty, gas mask hanging on the neck, grey-green skin` |
| `charred` | Обугленный | `a burned zombie: charred black cracked skin with glowing ember-orange cracks, scraps of a melted firefighter-like jacket, smoke-stained, hairless head` |
| `larva` | Личинка (рост ~0,6 м) | `a small crawling larva creature spawned by a mutant mother: pale fleshy segmented grub body the size of a dog, six short claws, round mouth with tiny teeth, acid-green glowing spots, slimy` (без A-позы: `side three-quarter view, neutral grey background, single creature`; риг — свой или без, согласовать с рейдом) |
| `animator` | Аниматор в ростовом костюме | `a zombie amusement-park mascot performer in a torn plush bear costume, the oversized costume head pushed back revealing a grey-green zombie face, dirty faded pink and yellow fur, stuffing coming out` |

## 3. Боссы — `Art/Models/Characters/` (10–12 тыс., Rigging)

| id | Босс (локация) | Середина промпта |
|---|---|---|
| `boss_brute` | Бугай (Автосвалка) | `a giant zombie boss "the Brute of the junkyard", 2.5 meters tall, enormously muscular, very slow: a torn mechanic jumpsuit, a tire chain wrapped around one arm, scrap car-door plates strapped to the shins, massive feet, grey-green skin with rust stains` |
| `boss_butcher` | Мясник (Мясокомбинат) | `a huge armored zombie boss "the Butcher": bloody white butcher coat and a heavy rubber apron reinforced with riveted metal plates (heavy armor), a steel mesh glove, a meat hook hanging from the belt, a face mask, grey-green skin` (тесак — отдельной моделью) |
| `boss_screamer` | Крикун (Больница) | `a frail tall zombie boss "the Screamer": emaciated patient in a torn hospital gown, IV tube still in the arm, extremely wide unhinged jaw, stretched throat, long thin fingers, pale bluish skin` |
| `boss_pyro` | Пироман (Нефтебаза) | `a charred giant zombie boss "the Pyro": burned black body with glowing ember cracks, remains of a refinery worker's fire-resistant suit fused to the skin, a cracked welding mask, a leaking fuel tank strapped to the back, smoke rising from the shoulders` |
| `boss_matriarch` | Матка (Очистные) | `a monstrous mutant zombie boss "the Matriarch": bloated female body merged with a huge sac of eggs on the back, long arms, acid-green glowing veins, dripping acid, tattered wet clothes, slimy pale skin` (огромная, рост ~3 м; сидит в резервуаре — уточнить у рейда позу) |
| `boss_ringmaster` | Конферансье (Луна-парк) | `a creepy zombie boss "the Ringmaster": a tall thin former show host turned into a sinister clown, tattered red tailcoat with gold buttons, a battered top hat, white face paint cracked over grey skin, a painted wide smile, striped trousers, white gloves, still has an intelligent theatrical look` |
| `boss_sorvanets` | Сорванец, главарь рейдеров (Старый карьер) | `a human raider gang leader "the Tearaway", wiry man in his 30s: patched leather jacket with spikes on one shoulder, a red bandana, a mohawk, war paint stripes, combat boots, ammo belts across the chest, a smoke grenade on the belt, arrogant grin` (человек, не зомби; 6–8 тыс.) |

## 4. Рейдеры — `Art/Models/Characters/` (5–8 тыс., Rigging)

| id | Кто | Середина промпта |
|---|---|---|
| `raider_shooter` | Стрелок (и гонец у ворот) | `a raider bandit gunman: dark hoodie under a padded jacket with scrap-metal shoulder plate, a skull-painted bandana over the lower face, cargo pants, combat boots, a belt with pouches` |
| `raider_brawler` | Громила (ближний бой) | `a big raider brawler: bare muscular arms with tattoos, sleeveless leather vest, a welded scrap-metal chest plate, hockey-style face mask, knee pads made of tire rubber` (бита/труба — отдельной моделью) |
| `raider_sniper` | Снайпер | `a raider sniper: hooded ghillie-like poncho made of rags and netting, scavenged binoculars on the chest, a scarf over the face, goggles, olive pants, quiet and dangerous look` |

## 5. Оружие — `Art/Models/Weapons/` (1–3 тыс., без скелета, имя = id из `W_*`)

| id | Что | Середина промпта |
|---|---|---|
| `Pistol` | Пистолет отца | `a worn black semi-automatic police service pistol with scratched grips and a short tactical light under the barrel` |
| `Shotgun` | Дробовик (дедово ружьё) | `an old pump-action shotgun with a wooden stock and pump, darkened steel, the stock wrapped with tape` |
| `Rifle` | Винтовка | `a bolt-action hunting rifle with a polished wooden stock and a scope, a leather sling` |
| `AssaultRifle` | Автомат | `a battered military assault rifle with a curved magazine, wooden furniture and duct tape on the grip` |
| `UziDual` | Пистолет-пулемёт (в каждую руку по одному) | `a compact boxy submachine gun with a short magazine in the grip, worn black metal` (одна модель — в игре зеркалится во вторую руку) |
| `Grenade` | Граната | `a classic olive-green frag grenade with a pin and lever` (`[ПРЕДМЕТ]`, 300–500) |
| `Molotov` | Коктейль Молотова | `a glass bottle filled with orange fuel with a burning rag stuffed in the neck` (`[ПРЕДМЕТ]`, 300–500) |
| `AcidGrenade` | Кислотная граната | `a homemade grenade made from a glass jar with glowing acid-green liquid, wrapped in wire and tape with a fuse` (`[ПРЕДМЕТ]`, 300–500) |
| `Cleaver` | Тесак Мясника | `a huge rusty meat cleaver with a bloody blade and a wrapped handle` |
| `Bat` | Бита громилы | `a wooden baseball bat studded with nails and wrapped with barbed wire` |

## 6. Предметы на земле (добыча) — `Art/Models/Props/Items/` (300–1000, без скелета)

Сейчас добыча — кубики (`P_ItemPickup`). Имя файла = id предмета без `I_`.

| id | Середина промпта |
|---|---|
| `FoodCan` | `a dented tin food can with a faded paper label of beans` |
| `Water` | `a plastic water bottle, half-full, with a scratched blue cap` |
| `Fuel` | `a red metal jerrycan with dents and fuel stains` |
| `Medkit` | `a white first-aid case with a red cross, a scratched plastic handle` |
| `Bandage` | `a rolled cloth bandage with a safety pin` |
| `Metal` | `a small pile of scrap metal: bent sheet pieces, a pipe and bolts` |
| `Parts` | `a handful of mechanical parts: gears, a spring, a small electric motor and wires` |
| `Wood` | `a bundle of three old wooden planks tied with rope` |
| `Cloth` | `a folded stack of old fabric and rags tied with string` |
| `AmmoPistol` | `a small cardboard box of pistol ammunition with a few brass rounds spilled` (AP и Inc — Retexture: синяя и красная полоса) |
| `AmmoRifle` | `a green metal ammo can with rifle rounds` (AP/Inc — так же) |
| `AmmoShotgun` | `a box of red shotgun shells` (Inc — оранжевые) |
| `RifleFragment`, `AssaultRifleFragment` | `a broken weapon part wrapped in oily cloth: a barrel and a bolt` |
| `RadioPowerUnit` | `a homemade power unit: car batteries wired together in a wooden crate` |
| `RadioCopperCoil` | `a large spool of copper wire salvaged from a fridge motor` |
| `RadioAmplifier` | `a medical-equipment signal amplifier module with knobs and a dial` |
| `RadioAntennaCable` | `a coiled thick antenna cable with brass connectors` |
| `RadioDecoder` | `a strange military decoder box with a small green screen and switches` |
| `Serum` | `a glass vial of glowing amber serum in a metal holder with a biohazard sticker` |
| `GrandpaHeadphones` | `old leather-padded radio headphones with a long coiled cord` |

## 7. Снаряжение выживших (детали на костях) — `Art/Models/Props/Gear/` (300–1000)

| id | Середина промпта |
|---|---|
| `HelmetScavenger` | `a scavenger helmet made from a bike helmet reinforced with riveted metal strips` |
| `ArmorScavenger` | `a scavenger armor vest: car-tire rubber and road-sign metal plates strapped with belts` |

Штаны и ботинки — без моделей (это вид тела).

## 8. Мебель Дома — `Art/Models/Props/Furniture/` (1–2 тыс.; id = `FurnitureData.id`)

| id | Середина промпта |
|---|---|
| `bed` | `a simple single bed: a metal frame, a thin striped mattress, a patched quilt and a pillow` |
| `stove` | `an old cast-iron wood-burning stove with a chimney pipe, a kettle on top and firewood beside it` |
| `table` | `a rough wooden farm table with a kerosene lamp, a map and tin mugs on it` |
| `shelves` | `tall wooden shelves filled with jars of preserves, food cans and water bottles` |
| `workbench` | `a sturdy workbench with a vise, hanging tools on a pegboard and scattered parts` |

## 9. Пропы локаций рейда — `Art/Models/Props/<локация>/` (1–3 тыс.)

_Сторона рейда (Дмитро) — список для справки, согласовать с ним. Сначала самые частые: их видно на каждой карте._

**Общие (все локации):** `Car_Wreck` — `a rusted abandoned sedan with broken windows and flat tires`; `Barrel` — `a rusty steel oil barrel`; `Barrel_Explosive` — `a red barrel with a flammable hazard sign`; `Crate` — `a wooden supply crate`; `Pallet` — `a stack of wooden pallets`; `Sandbags` — `a low curved wall of sandbags`; `Barricade` — `a makeshift barricade of planks, a mattress and a shopping cart`; `Fence_Chain` — `a section of a damaged chain-link fence`; `Dumpster` — `a dented green dumpster`; `Bodybag` — `a black body bag on the ground`.

| Локация | Пропы (середина промпта коротко) |
|---|---|
| Окрестности фермы | `Hay_Bale` — round hay bale; `Tractor_Old` — rusty old tractor; `Scarecrow` — scarecrow in a flannel shirt; `Mailbox` — dented rural mailbox on a post; `Well` — stone well with a wooden roof |
| Автосвалка | `Car_Crushed` — crushed car cube from a press; `Tire_Pile` — big pile of old tires; `Car_Press` — industrial car crusher machine; `Crane_Magnet` — scrapyard crane with a magnet (крупный, 3–5 тыс.); `Junk_Pile` — heap of scrap metal |
| Мясокомбинат | `Meat_Hook_Rail` — overhead rail with hanging meat hooks and carcasses; `Conveyor` — stainless steel conveyor belt; `Cold_Room_Door` — heavy insulated freezer door; `Cutting_Table` — steel cutting table; `Column_Steel` — thick steel support column |
| Больница | `Ambulance` — abandoned ambulance; `Hospital_Bed` — hospital bed on wheels; `Gurney` — gurney with a sheet; `Medical_Cabinet` — glass medicine cabinet; `Quarantine_Tent` — military quarantine tent; `Generator` — diesel generator; `Wheelchair` — wheelchair |
| Нефтебаза | `Tank_Car` — railway tank car (3–5 тыс.); `Valve_Wheel` — big pipe valve wheel; `Pipe_Rack` — pipeline rack; `Fuel_Truck` — fuel tanker truck; `Fire_Hydrant` — red fire hydrant; `Acid_Tank` — small chemical tank with a hazard sign |
| Очистные | `Grate_Walkway` — metal grating walkway with rails; `Sluice_Gate` — sluice gate with a wheel; `Chem_Drum` — blue chemical drum; `Egg_Cluster` — cluster of glowing acid-green eggs (кладка); `Pipe_Outlet` — large concrete pipe outlet |
| Луна-парк | `Ticket_Booth` — striped ticket booth; `Carousel_Horse` — carousel horse on a pole; `Bumper_Car` — bumper car; `Loudspeaker` — loudspeaker on a pole (простреливается); `Surprise_Box` — gift box with a bow (снаряд босса); `Mannequin_Clown` — clown mannequin (двойник); `Shooting_Target` — tin duck target; `Popcorn_Cart` — popcorn cart |
| Старый карьер (рейдеры) | `Excavator` — rusty excavator (3–5 тыс.); `Dump_Truck` — mining dump truck; `Site_Trailer` — construction site trailer (вагончик); `Watchtower` — makeshift wooden sniper tower; `Loot_Pile` — stolen goods piled under a tarp |

---

## Сводка

| Группа | Моделей | Бюджет |
|---|---|---|
| Люди на базе | 6 (+ герой готов) | 5–8 тыс. |
| Зомби | 9 | 5–8 тыс. |
| Боссы и главарь | 7 | 10–12 тыс. |
| Рейдеры | 3 | 5–8 тыс. |
| Оружие и метательное | 10 | 0,3–3 тыс. |
| Предметы добычи | 21 | 0,3–1 тыс. |
| Снаряжение | 2 | 0,3–1 тыс. |
| Мебель | 5 | 1–2 тыс. |
| Пропы локаций | ~55 | 1–5 тыс. |
| **Итого** | **~118** | |

Порядок (как в `Models_Plan.md`): ходок (герой уже есть — проверка цепочки на зомби) → остальные зомби → боссы → рейдеры + оружие → предметы и пропы → люди базы и мебель.

**Нужно в коде после моделей:** скины выживших/деда/торговца на базе (LoGGerty, `CharacterVisual.Attach`), модели добычи вместо кубиков `P_ItemPickup` и пропы в генераторе локаций (рейд), мебель в 3D-интерьере Дома (LoGGerty).
