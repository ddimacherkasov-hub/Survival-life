# Модели построек по уровням (18.12.2026)

Каждый уровень постройки — своя модель: дом на максимуме не должен быть тем же ржавым сараем. Всего **48 моделей** (18 построек; у турели — 2 уровня и 2 ветки). Как модели встают в игру — `Models_Plan.md`, раздел «Постройки базы»: файл `Art/Models/Buildings/<имя>.fbx`, имя — в заголовке каждой строки ниже.

**Сейчас в игре — модели, собранные кодом (18.12):** все 37 моделей, для которых есть концепт, собирает генератор `Scripts/Editor/ProceduralBuildings*.cs` (меню **Survival Life → Models → Build Procedural Buildings**) — без Meshy: доски, профнастил, кирпич, мешки, брезент из коробок/призм/труб, текстуры рисуются кодом, всё ~115 тыс. треугольников на 37 моделей. После разбора арт-критика (18.12) приглушена палитра (металл темнее, горчица и красный — с ржавчиной), у построек разные крыши (склад — доски, дровяник — цветные доски, генератор — оцинковка), признаки уровня вынесены на крышу и вперёд, к камере; новые материалы `Shade` (проёмы), `RoofYellow`/`RoofGreen`, `Rope`, `GreenPaint`. Префабы `<имя>.prefab` в `Art/Models/Buildings/`, меши/текстуры/материалы — в `Procedural/`. Модель Meshy (FBX с тем же именем) заменит префаб — тогда префаб с этим именем удалить. Нет: `truck_3`, вышка, минное поле, торговый пост, штаб (нет концептов) — там коробка/младший уровень.

**С 24.12.2026 модели есть у всех 48 уровней** (вид заставы ещё не утверждён): `truck_3`, `watchtower_1–2`, `minefield_1–3`, `trading_post_1–2`, `hq_1–3` собраны в Blender в стиле базы от 22.12, без концептов. Кнопка Build Procedural Buildings их не трогает.

**Как меняется постройка от уровня к уровню** (общее правило): 1 — собрано из найденного, ржавое, заколоченное; 2 — залатано и укреплено (свежие листы металла, мешки с песком); 3 — крепкое и обжитое (прожектор, антенна, флаг, порядок); 4 — крепость (сталь, колючая проволока, огневые точки). Силуэт и основа те же — меняются детали и «достроенность».

**Как генерировать в Meshy:** Text to 3D, промпт целиком (он уже со стилем), модель **Realistic**, симметрия выкл., без риггинга, экспорт FBX. Remesh: большие постройки 6–8 тыс. треугольников, малые 2–4 тыс., частокол 1–2 тыс. Чтобы уровни были похожи друг на друга, надёжнее Image-to-3D: концепт 1 ур. → Image-to-Image «the same building, upgraded: …» → 3D (нужен платный тариф Meshy или картинки из Gemini).

**Готовые концепты (Gemini, Nano Banana Pro, 18.12):** 37 из 48 в `Docs/Concepts/Buildings/` (имя = имя модели, `_sheet.jpg` — все на одном листе): Дом, Склад, Мастерская, Частокол, Турель (с ветками), Дровяник, Огород, Колодец, Лазарет, Генератор, Радиовышка, Палатка, Тир, Грузовик 1–2. Не сделаны (кончились кредиты Gemini) — 11: `truck_3`, `watchtower_1–2`, `minefield_1–3`, `trading_post_1–2`, `hq_1–3`; промпты для картинок — в конце файла. Замечание: на палатке Gemini нарисовал красные кресты-заплатки — похоже на лазарет, при случае перерисовать. Каждый следующий уровень — правка картинки предыдущего («Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only…» + отличия), ветки турели — от `turret_2`. Скрипт — `Tools/gemini_image.py` (ключ — `~/.config/gemini/api_key.txt`). Дальше: Meshy → **Image to 3D** по картинке → FBX с тем же именем в `Art/Models/Buildings/`.

**Порядок:** сначала то, что видно всегда — Дом, Склад, Частокол, Турель, Мастерская (19 моделей), потом остальное.


## Дом деда — участок большой 8 × 6

**`house_1`** — 1 ур.
```
Old one-storey rural wooden farmhouse: rusty patched corrugated metal roof, brick chimney, covered porch with two steps, faded ochre plank walls with peeling paint, windows boarded up with nailed planks, rain barrel at the corner. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`house_2`** — 2 ур.
```
The same one-storey rural farmhouse, repaired by survivors: roof patched with fresh metal sheets, walls reinforced with nailed scrap plates, window shutters with gun slits, sandbags by the porch, a small solar panel on the roof. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`house_3`** — 3 ур.
```
The same rural farmhouse turned into a fortified survivor home: a lookout platform with railing on the roof, metal plated walls, barred windows, a floodlight and radio antenna, firewood stacked under the porch, a hand-painted flag. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Склад — участок большой 8 × 6

**`storage_1`** — 1 ур.
```
Small old wooden barn used as a storage shed: sagging rusty metal roof, one wide plank door, a few crates and barrels by the wall. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`storage_2`** — 2 ур.
```
The same storage barn, repaired: patched roof, double doors with a metal bar lock, shelves of crates and jerrycans under a lean-to awning at the side. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`storage_3`** — 3 ур.
```
A bigger survivor warehouse built from the barn: added side extension from corrugated metal, stacked shipping crates, a hand crank hoist over the door, pallets of supplies. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`storage_4`** — 4 ур.
```
A fortified supply depot: corrugated metal warehouse with a reinforced steel door, a small loading ramp, rows of sealed crates and fuel drums, a wire mesh fence corner, a floodlight. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Мастерская — участок большой 8 × 6

**`workshop_1`** — 1 ур.
```
Makeshift open-sided workshop shed: rusty metal roof on wooden posts, a cluttered workbench with a vise, scrap metal pile, an old car tire. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`workshop_2`** — 2 ур.
```
The same workshop, enclosed: plank walls on two sides, a welding station with gas tanks, a tool wall with hanging tools, a scrap pile sorted into bins. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`workshop_3`** — 3 ур.
```
A proper survivor workshop: corrugated metal walls, a roll-up garage door half open, a lathe and a drill press, an engine on a stand, a smoking chimney pipe. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`workshop_4`** — 4 ур.
```
A large fortified machine workshop: metal plated building with a crane arm, a forge with glowing coals, a workbench with ammunition reloading press, power cables, a floodlight. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Дровяник — участок большой 8 × 6

**`woodpile_1`** — 1 ур.
```
Open woodpile shelter: a slanted plank roof on four posts over neatly stacked split firewood, a chopping block with an axe, a few logs on the side. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`woodpile_2`** — 2 ур.
```
A bigger wood yard: two roofed racks full of firewood, a sawhorse with a bow saw, a pile of fresh logs, a wheelbarrow. About 8 by 6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Огород — участок малый 4 × 4

**`garden_1`** — 1 ур.
```
Small survivor vegetable garden: two raised wooden planter boxes with cabbages, dark tilled soil, a low fence of mismatched planks, a watering can. About 4 by 4 meters, low and flat. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`garden_2`** — 2 ур.
```
The same garden, bigger: four raised planter boxes with cabbages, potatoes and tomatoes on stakes, a rain barrel with a gutter, chicken wire fence. About 4 by 4 meters, low. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`garden_3`** — 3 ур.
```
A small survivor greenhouse: wooden frame covered with clear plastic sheets, rows of green plants inside, a rain barrel and a hose, a scarecrow next to it. About 4 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Колодец — участок малый 4 × 4

**`well_1`** — 1 ур.
```
Old stone water well with a wooden roof and a hand crank with a bucket on a rope, a puddle and a tin cup. About 2 by 2 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`well_2`** — 2 ур.
```
The same well improved: a hand pump on a metal pipe, a wooden water tank on short legs, a trough and jerrycans. About 3 by 3 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Лазарет — участок малый 4 × 4

**`infirmary_1`** — 1 ур.
```
Makeshift field infirmary: a canvas army tent with a hand-painted red cross, a cot visible through the open flap, a crate of bandages. About 4 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`infirmary_2`** — 2 ур.
```
A small survivor clinic: a wooden shack with a red cross sign, a covered porch with a stretcher, medical cabinet and water tank on the side. About 4 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Генератор — участок малый 4 × 4

**`generator_1`** — 1 ур.
```
Diesel generator on a wooden pallet under a small rusty metal roof, fuel jerrycans, thick power cables coiled on the ground, exhaust pipe with soot. About 3 by 3 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Радиовышка — участок малый 4 × 4

**`radio_tower_1`** — 1 ур.
```
Makeshift radio tower: a tall thin lattice mast of welded pipes with a wire antenna, a small plank booth at its base with a radio set on a table. About 3 by 3 meters at the base, tall. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`radio_tower_2`** — 2 ур.
```
A taller improved radio tower: steel lattice mast with dish and whip antennas, a red warning light on top, guy wires, a metal radio booth with a speaker horn. About 3 by 3 meters at the base, tall. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Палатка — участок малый 4 × 4

**`tent_1`** — 1 ур.
```
Survivor sleeping tent: a patched canvas tent with two bedrolls inside, a small campfire ring with a kettle, a lantern on a pole. About 4 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Частокол — участок у ограды 3 × 1,5 (вдоль забора)

**`wall_1`** — 1 ур.
```
One straight segment of a makeshift palisade wall: sharpened vertical wooden logs of uneven height bound with wire and rope. About 4 meters long, 2.5 meters tall, thin, flat ends so segments line up. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`wall_2`** — 2 ур.
```
One straight segment of a reinforced palisade: sharpened logs with nailed rusty metal sheets and an old car door, diagonal planks bracing the back. About 4 meters long, 2.5 meters tall, thin, flat ends. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`wall_3`** — 3 ур.
```
One straight segment of a strong wall: logs and corrugated metal panels, barbed wire on top, a narrow walkway on the back side. About 4 meters long, 3 meters tall, flat ends. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`wall_4`** — 4 ур.
```
One straight segment of a fortified wall: steel plates welded over logs, barbed wire coils on top, sandbag firing step behind, spikes in front. About 4 meters long, 3 meters tall, flat ends. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Турель (2 ур. + 2 ветки) — участок у ограды 3 × 1,5 (~1,5 м)

**`turret_1`** — 1 ур.
```
Makeshift gun turret: a scavenged heavy machine gun on a rotating base made from a truck wheel hub, a welded rusty shield plate, ring of sandbags, an ammo box with a belt. About 2 by 2 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`turret_2`** — 2 ур.
```
A twin machine gun turret: two scavenged machine guns side by side on a rotating wheel-hub base, a larger welded shield plate with hazard stripes, sandbags, two ammo boxes. About 2 by 2 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`turret_flamethrower`** — Турель — ветка «Огнемёт»
```
Makeshift flamethrower turret: a welded nozzle with a pilot flame on a rotating wheel-hub base, two red fuel tanks on the back with hoses, a scorched metal shield plate, sandbags. About 2 by 2 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`turret_minigun`** — Турель — ветка «Миниган»
```
Makeshift minigun turret: a six-barrel rotary gun on a heavy rotating base, a big ammo drum with a long belt, a thick welded shield plate with hazard stripes, sandbags. About 2 by 2 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Тир — участок у ограды 3 × 1,5

**`range_1`** — 1 ур.
```
Survivor shooting range: a wooden shooting bench and three targets on posts (painted wooden boards and tin cans), a stack of tires. About 3 by 1.5 meters, low. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`range_2`** — 2 ур.
```
An improved shooting range: covered shooting bench under a plank roof, a row of human-shaped targets, sandbag backstop. About 3 by 1.5 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`range_3`** — 3 ур.
```
A training range: two covered shooting lanes, metal targets on frames, a weapons rack, an ammo crate, sandbag backstop. About 3 by 1.5 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Грузовик деда — участок гараж 7 × 3,6

**`truck_1`** — 1 ур.
```
Grandpa's old rusty pickup truck in a simple carport: flat tire replaced with a mismatched one, plank roof on posts over it, jerrycans in the bed. About 7 by 3.6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`truck_2`** — 2 ур.
```
The same old pickup, repaired: welded metal plates on the doors, a bull bar on the front, a roof rack with spare wheel, a cleaner carport with a tool shelf. About 7 by 3.6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`truck_3`** — 3 ур.
```
Grandpa's pickup turned into an armored survivor truck: steel plated sides and window grilles, a big bull bar with spikes, extra fuel tanks, spotlights on the roof, in a metal carport. About 7 by 3.6 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Сторожевая вышка — участок застава 8 × 5

**`watchtower_1`** — 1 ур.
```
Wooden watchtower on four log legs with a ladder, a small platform with a plank railing and a tin roof, sandbags on the platform. About 3 by 3 meters at the base, tall. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`watchtower_2`** — 2 ур.
```
A taller reinforced watchtower: log legs with cross bracing, a metal plated platform with a sniper slot, a big searchlight on top, sandbags. About 3 by 3 meters at the base, tall. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Минное поле — участок застава 8 × 5

**`minefield_1`** — 1 ур.
```
Small minefield: patch of dug earth with a few buried mines, a hand-painted DANGER MINES sign on a post, warning stakes with red rags. About 8 by 5 meters, flat. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`minefield_2`** — 2 ур.
```
A bigger minefield: rows of buried mines, a low barbed wire line in front, several skull warning signs, a detonator box on a crate. About 8 by 5 meters, flat. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`minefield_3`** — 3 ур.
```
A fortified minefield: tripwires between stakes, buried mines and a few spiked barricades, barbed wire, warning signs, a camouflaged detonator post. About 8 by 5 meters, flat. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Торговый пост — участок застава 8 × 5

**`trading_post_1`** — 1 ур.
```
Roadside trading stall: a wooden counter with a canvas awning, crates of goods, a hand-painted TRADE sign, a scale on the counter. About 4 by 3 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`trading_post_2`** — 2 ур.
```
A proper trading post: a small plank shop with a wide window counter, a striped awning, a parking spot for a van, shelves of goods and a lantern. About 6 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Штаб — участок застава 8 × 5

**`hq_1`** — 1 ур.
```
Small survivor command tent: army canvas tent with a folding table, a hand-drawn map pinned on a board, a radio set and a lantern. About 5 by 4 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`hq_2`** — 2 ур.
```
A command post: a plank cabin with a map table visible through the window, a radio antenna on the roof, sandbags by the door, a flag pole. About 7 by 5 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```

**`hq_3`** — 3 ур.
```
A fortified headquarters: metal plated cabin with a lookout on the roof, big map wall, radio mast, sandbag walls around the entrance, floodlights and a flag. About 8 by 5 meters. Stylized game asset, hand-painted graphic novel style, muted warm earthy colors: ochre, rust, dusty brown, faded olive. Flat colors, simple painted shadows, large clean shapes. Single object, no ground.
```


## Промпты картинок, которые ещё не сделаны (Gemini: первый — новым запросом, следующие — правкой предыдущей картинки)

**`truck_3`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same pickup, now an armored survivor truck: steel plated sides and window grilles, a big spiked bull bar, extra fuel tanks, spotlights on the roof, a metal carport.
```

**`watchtower_1`**
```
Game asset concept for an isometric top-down zombie survival game: a wooden watchtower on four log legs with a ladder, a small platform with a plank railing and a tin roof, sandbags on the platform. Graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look, flat color areas, painted shadows. Muted warm earthy palette: ochre, rust, faded olive, dusty brown. Isometric three-quarter view from above, whole object centered, neutral flat light-grey background, no ground, no shadows, no people, no text.
```

**`watchtower_2`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same watchtower, taller and reinforced: cross bracing on the log legs, a metal plated platform with a sniper slot, a big searchlight on top.
```

**`minefield_1`**
```
Game asset concept for an isometric top-down zombie survival game: a small minefield patch: dug earth with a few half-buried landmines, a hand-painted wooden DANGER sign on a post, warning stakes with red rags. Flat, low. Graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look, flat color areas, painted shadows. Muted warm earthy palette: ochre, rust, faded olive, dusty brown. Isometric three-quarter view from above, whole object centered, neutral flat light-grey background, no ground, no shadows, no people, no text.
```

**`minefield_2`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same minefield, bigger: more rows of half-buried mines, a low barbed wire line in front, more warning signs, a detonator box on a crate.
```

**`minefield_3`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same minefield, fortified: tripwires between stakes, a few spiked wooden barricades, coils of barbed wire, a camouflaged detonator post.
```

**`trading_post_1`**
```
Game asset concept for an isometric top-down zombie survival game: a roadside trading stall: a wooden counter with a canvas awning, crates of goods, a scale on the counter, a blank hand-painted sign board. Graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look, flat color areas, painted shadows. Muted warm earthy palette: ochre, rust, faded olive, dusty brown. Isometric three-quarter view from above, whole object centered, neutral flat light-grey background, no ground, no shadows, no people, no text.
```

**`trading_post_2`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same trading stall, now a proper trading post: a small plank shop with a wide window counter, a striped awning, shelves of goods, a lantern, a spot to park a van.
```

**`hq_1`**
```
Game asset concept for an isometric top-down zombie survival game: a small survivor command tent: an army canvas tent with a folding table, a hand-drawn map pinned on a board, a radio set and a lantern. Graphic-novel comic book art style: bold black ink outlines, hand-painted cel-shaded look, flat color areas, painted shadows. Muted warm earthy palette: ochre, rust, faded olive, dusty brown. Isometric three-quarter view from above, whole object centered, neutral flat light-grey background, no ground, no shadows, no people, no text.
```

**`hq_2`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same command post, now a plank cabin: a map table visible through the window, a radio antenna on the roof, sandbags by the door, a flag pole with a plain cloth flag.
```

**`hq_3`**
```
Edit this image. Keep exactly the same building, camera angle, art style, colors and plain light-grey background; change only what is described. The same headquarters, fortified: metal plated cabin with a lookout on the roof, a radio mast, sandbag walls around the entrance, floodlights, a plain cloth flag.
```

