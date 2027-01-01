# Откуда звуки и на каких условиях

Все чужие записи — **CC0 1.0** (общественное достояние): их можно менять, продавать в игре и выкладывать в открытый
репозиторий, указывать авторов не обязательно. Мы всё равно указываем: так видно, что взято честно.
Лицензия: https://creativecommons.org/publicdomain/zero/1.0/

Файлы обрезаны, выровнены по громкости и местами смешаны из нескольких записей; исходники сюда не положены.
Сами сайты kenney.nl и opengameart.org из облака не открывались, поэтому записи взяты из их копий на GitHub и npm,
а лицензия сначала проверена по описаниям этих копий: `github.com/zuujis-cc0/opengameart-sound-effect-3, 8…12`,
`npm game-sound-effects`, `npm sfx-brain-kit`. Часть авторов OpenGameArt предлагает несколько лицензий на выбор, мы берём CC0.
24.12.2026 лицензии сверены на самих страницах всех наборов из таблицы: везде указана CC0.

## Сделано нами

Синтезировано кодом с нуля, без чужих записей: `exit_tick`, `march`, `music_base_day`, `music_base_night`, `music_battle`, `music_boss`, `music_menu`, `music_raid`.

Шаги врагов `step_zombie_…` и `step_raider_…`: своё шарканье, стук и щелчок каблука, синтезированные кодом, поверх записей, которые уже есть в игре
(шаги `step_dirt`, `step_grass`, `step_concrete` — Kenney; звяканье снаряжения — `hit_metal`, `weapon_swap`, тоже Kenney). Новых чужих записей нет.

Звуки дробовика «Разряд» `shot_arc`, `arc_jump`, `arc_full`: треск и гул разряда синтезированы кодом, выстрел поверх записи `shot_combat`, которая уже есть в игре. Новых чужих записей нет.

Шаги по железу, дереву и воде `step_metal`, `step_wood`, `step_water` и такие же у врагов: звон, стук доски и всплеск с пузырьками, синтезированные кодом, поверх записей,
которые уже есть в игре (`step_concrete`, `step_dirt`, `step_zombie_…`, `step_raider_…`). Новых чужих записей нет.

Шуршание личинок `step_larva_…`: свои пузырьки и мокрое скольжение, синтезированные кодом, поверх записей, которые уже есть в игре
(`hit_head`, `larva_death`, `acid_splash` — их авторы в таблице ниже). Новых чужих записей нет.

## Взято (CC0)

| Набор | Автор | Что из него в игре |
|---|---|---|
| [Kenney: impact-sounds](https://kenney.nl/assets/impact-sounds) | Kenney | `body_fall`, `build_hammer`, `fence_break`, `hit_metal`, `hit_wall`, `night_alarm`, `step_boss`, `step_concrete`, `step_grass`, `step_snow` |
| [Kenney: interface-sounds](https://kenney.nl/assets/interface-sounds) | Kenney | `quest_new`, `ui_back`, `ui_error` |
| [Kenney: music-jingles](https://kenney.nl/assets/music-jingles) | Kenney | `build_done`, `exit_done`, `quest_done`, `ui_level_up` |
| [Kenney: rpg-audio](https://kenney.nl/assets/rpg-audio) | Kenney | `crate_open`, `fence_break`, `gate_metal`, `gate_wood`, `heal`, `pickup`, `rummage`, `step_dirt`, `ui_buy`, `ui_equip`, `weapon_swap` |
| [Kenney: sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | Kenney | `explosion`, `flame_shot` |
| [Kenney: ui-audio](https://kenney.nl/assets/ui-audio) | Kenney | `ui_click` |
| [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck | `build_hammer`, `fence_break`, `step_boss` |
| [100 CC0 SFX](https://opengameart.org/content/100-cc0-sfx) | rubberduck | `step_boss`, `stomp` |
| [100 CC0 SFX #2](https://opengameart.org/content/100-cc0-sfx-2) | rubberduck | `amb_treatment_plant`, `boss_ringmaster_special`, `throw` |
| [16 Monster Growls](https://opengameart.org/content/16-monster-growls) | StarNinjas | `boss_pyro_awake`, `boss_pyro_death`, `boss_pyro_rage`, `boss_pyro_voice`, `boss_screamer_voice` |
| [2 Gun Reloads](https://opengameart.org/content/2-gun-reloads) | StarNinjas | `reload_uzi` |
| [30 CC0 SFX loops](https://opengameart.org/content/30-cc0-sfx-loops) | rubberduck | `acid_geyser`, `amb_meat_plant`, `amb_treatment_plant`, `loop_acid`, `loop_conveyor` |
| [37 hits/punches](https://opengameart.org/content/37-hitspunches) | qubodup | `hit_flesh` |
| [4 Atmospheric ghostly loops](https://opengameart.org/content/4-atmospheric-ghostly-loops) | qubodup | `amb_amusement_park`, `amb_hospital`, `amb_meat_plant` |
| [40 CC0 water / splash / slime SFX](https://opengameart.org/content/40-cc0-water-splash-slime-sfx) | rubberduck | `far_drip` |
| [58 Random Sound Effects](https://opengameart.org/content/58-random-sound-effects) | TokyoGeisha | `far_chain` |
| [8 wet squish, slurp impacts](https://opengameart.org/content/8-wet-squish-slurp-impacts) | qubodup | `acid_splash`, `bag_burst`, `body_fall`, `hit_head` |
| [80 CC0 RPG SFX](https://opengameart.org/content/80-cc0-rpg-sfx) | rubberduck | `acid_splash`, `far_chain` |
| [Airvent Loop](https://opengameart.org/content/airvent-loop) | Longor | `amb_hospital`, `amb_junkyard` |
| [AMB Morning Sounds (Perfect Loop)](https://opengameart.org/content/amb-morning-sounds-perfect-loop) | Kresiek The Furry | `amb_base_day` |
| [Ambient Bird Sounds](https://opengameart.org/content/ambient-bird-sounds) | isaiah658 | `amb_farm` |
| [Big scary troll sounds](https://opengameart.org/content/big-scary-troll-sounds) | Darsycho | `boss_brute_death`, `boss_brute_rage`, `boss_brute_voice` |
| [Bird chirping sounds](https://opengameart.org/content/bird-chirping-sounds) | syncopika | `dawn` |
| [Bubble Sound Effects](https://opengameart.org/content/bubble-sound-effects) | BMacZero | `far_drip` |
| [Car Sound Effects Pack (Low Quality)](https://opengameart.org/content/car-sound-effects-pack-low-quality) | GGBotNet | `car_alarm`, `trader` |
| [CC0 Deep Monster Roar](https://opengameart.org/content/cc0-deep-monster-roar) | trazzz123 | `boss_brute_awake` |
| [Chainsaw #2 (0707)](https://bigsoundbank.com/chainsaw-2-s0707.html) | Joseph SARDIN, BigSoundBank | `chainsaw_start`, `chainsaw_stop`, `loop_chainsaw`, `loop_chainsaw_cut` |
| BigSoundBank: [Punches (0444)](https://bigsoundbank.com/punches-s0444.html), [Bones cracking (0596)](https://bigsoundbank.com/bones-cracking-s0596.html), [Ax on wood (0536)](https://bigsoundbank.com/ax-on-wood-s0536.html), [Gavel (1588)](https://bigsoundbank.com/gavel-1-blow-s1588.html), [Raw carrot (1598](https://bigsoundbank.com/raw-carrot-cut-1-s1598.html), [1599](https://bigsoundbank.com/raw-carrot-cut-2-s1599.html), [1600)](https://bigsoundbank.com/raw-carrot-cut-3-s1600.html) | Joseph SARDIN | `axe_hit`, `bat_hit`, `nails_hit`, `slash_hit`, `saw_hit` |
| [Chunky Explosion](https://opengameart.org/content/chunky-explosion) | Joth | `explosion` |
| [Creepy Incoherent Chanting](https://opengameart.org/content/creepy-incoherent-chanting) | OwlishMedia | `far_whisper` |
| [cricket sounds](https://opengameart.org/content/cricket-sounds) | syncopika | `amb_base_night` |
| [Crickets Ambient Noise - loopable](https://opengameart.org/content/crickets-ambient-noise-loopable) | Wolfgang_ | `amb_base_night` |
| [Crows singing](https://opengameart.org/content/crows-singing) | IgnasD | `amb_farm`, `far_crow` |
| [Dog sounds](https://opengameart.org/content/dog-sounds) | pauliuw | `far_dog` |
| [Dripping water loop](https://opengameart.org/content/dripping-water-loop) | qubodup | `amb_hospital` |
| [Evil Laugh](https://opengameart.org/content/evil-laugh) | AntumDeluge | `boss_ringmaster_voice` |
| [Evil Laugh 2](https://opengameart.org/content/evil-laugh-2) | AntumDeluge | `boss_sorvanets_awake` |
| [Evil laughter](https://opengameart.org/content/evil-laughter) | qubodup | `boss_ringmaster_awake`, `far_laugh` |
| [evil laughter](https://opengameart.org/content/evil-laughter-0) | VennStone | `boss_ringmaster_voice`, `far_laugh` |
| [Explosions](https://opengameart.org/content/explosions-4) | EZduzziteh | `boss_pyro_special`, `explosion` |
| [Fantasy Sound Effects (Tinysized SFX)](https://opengameart.org/content/fantasy-sound-effects-tinysized-sfx) | Vehicle | `far_twig`, `fence_break` |
| [Fire Crackling](https://opengameart.org/content/fire-crackling) | AntumDeluge | `loop_fire` |
| [Fireplace Sound loop](https://opengameart.org/content/fireplace-sound-loop) | PagDev | `amb_raider_camp`, `loop_fire` |
| [Forest bird sounds](https://opengameart.org/content/forest-bird-sounds) | pauliuw | `far_bird` |
| [Girly Scream](https://opengameart.org/content/girly-scream) | Ferk | `boss_screamer_death` |
| [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects) | BMacZero | `dry_fire`, `reload_shotgun` |
| [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) | SpringySpringo | `reload_assault`, `reload_rifle` |
| [Handgun Reload Sound Effect](https://opengameart.org/content/handgun-reload-sound-effect) | zer0_sol | `reload_pistol` |
| [Heartbeat sounds](https://opengameart.org/content/heartbeat-sounds) | bart | `heartbeat` |
| [Horror scream1](https://opengameart.org/content/horror-scream1) | Vinrax | `boss_screamer_awake`, `boss_screamer_special` |
| [Insect or alien scream](https://opengameart.org/content/insect-or-alien-scream) | qubodup | `boss_matriarch_death`, `boss_screamer_rage` |
| [Iron Door](https://opengameart.org/content/iron-door) | themightyglider | `gate_metal` |
| [Loopable Dungeon Ambience](https://opengameart.org/content/loopable-dungeon-ambience) | JaggedStone | `amb_oil_depot`, `amb_raider_camp`, `amb_treatment_plant` |
| [Man hurt sounds](https://opengameart.org/content/man-hurt-sounds) | Aharabada | `hero_death` |
| [Metal clang sounds](https://opengameart.org/content/metal-clang-sounds) | bart | `far_metal` |
| [Metal Impact Sounds](https://opengameart.org/content/metal-impact-sounds) | BMacZero | `far_metal` |
| [Monster Sound Effects 2](https://opengameart.org/content/monster-sound-effects-2) | Ogrebane | `boss_butcher_awake`, `boss_butcher_death`, `boss_butcher_voice` |
| [Monster Sound Effects Pack](https://opengameart.org/content/monster-sound-effects-pack) | Ogrebane | `boss_butcher_rage`, `boss_butcher_special` |
| [Monster Sound Pack, Volume 1](https://opengameart.org/content/monster-sound-pack-volume-1) | Ogrebane | `boss_matriarch_awake`, `boss_matriarch_rage`, `boss_matriarch_special`, `boss_matriarch_voice`, `larva_alert`, `larva_death`, `larva_idle` |
| [Pain sounds by EmoPreben](https://opengameart.org/content/pain-sounds-by-emopreben) | EmoPreben | `boss_sorvanets_voice`, `hero_hurt` |
| [Punch](https://opengameart.org/content/punch) | qubodup | `punch` |
| [Rage Mode](https://opengameart.org/content/rage-mode) | TinyWorlds | `boss_sorvanets_rage` |
| [Shotgun Reload Sound effects](https://opengameart.org/content/shotgun-reload-sound-effects) | zer0_sol | `reload_shotgun` |
| [Sinister Laugh](https://opengameart.org/content/sinister-laugh) | WeaponGuy | `boss_ringmaster_rage` |
| [Sirens and Alarm Noise](https://opengameart.org/content/sirens-and-alarm-noise) | aquinn | `siren` |
| [Skippy Fish Water Sound Collection](https://opengameart.org/content/skippy-fish-water-sound-collection) | jcpmcdonald | `acid_splash` |
| [Slimy monster or murder sounds(9)](https://opengameart.org/content/slimy-monster-or-murder-sounds9) | pauliuw | `boss_matriarch_voice` |
| [Sound Effects Pack](https://opengameart.org/content/sound-effects-pack) | OwlishMedia | `boss_ringmaster_death` |
| [Squish Sounds Effects](https://opengameart.org/content/squish-sounds-effects) | EZduzziteh | `larva_death`, `spit` |
| [Steam boiler sound loop](https://opengameart.org/content/steam-boiler-sound-loop) | bart | `amb_meat_plant`, `amb_oil_depot`, `loop_generator` |
| [Steam release sounds](https://opengameart.org/content/steam-release-sounds) | bart | `steam` |
| [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | `throw` |
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | bart | `shot_assault`, `shot_pistol`, `shot_rifle`, `shot_shotgun`, `shot_sks`, `shot_turret`, `shot_uzi` |
| [Tiny Naval Battle Sounds Set](https://opengameart.org/content/tiny-naval-battle-sounds-set) | qubodup | `acid_geyser` |
| [Tree Creaking](https://opengameart.org/content/tree-creaking) | AntumDeluge | `amb_junkyard`, `far_creak` |
| [Undead Moans](https://opengameart.org/content/undead-moans) | AntumDeluge | `far_moan`, `zombie_idle` |
| [wind1](https://opengameart.org/content/wind1) | Luke.RUSTLTD | `amb_amusement_park`, `amb_base_day`, `amb_base_night`, `amb_farm`, `amb_junkyard`, `amb_oil_depot`, `amb_raider_camp`, `amb_winter` |
| [Zombie / Skeleton / Monster Voice Effects](https://opengameart.org/content/zombie-skeleton-monster-voice-effects) | ArcadeParty | `boss_sorvanets_death`, `raider_death`, `raider_hurt`, `zombie_death`, `zombie_hurt` |
| [Zombie Moans 01 - By EmoPreben](https://opengameart.org/content/zombie-moans-01-by-emopreben) | EmoPreben | `brute_idle` |
| [Zombie noises and moans](https://opengameart.org/content/zombie-noises-and-moans) | ianzazz | `zombie_idle` |
| [Zombies Sound Pack](https://opengameart.org/content/zombies-sound-pack) | artisticdude | `brute_idle`, `far_moan`, `zombie_alert`, `zombie_attack`, `zombie_death`, `zombie_idle` |
| [SFX Kit (npm: sfx-brain-kit)](https://www.npmjs.com/package/sfx-brain-kit) | Wyzowl | `far_drip`, `radio`, `switch_heavy`, `valve` |

## Свои звуки (26.12, оружие)

`shot_wasp`, `shot_scar`, `shot_combat`, `shot_launcher`, `reload_launcher` — свои миксы из CC0-выстрелов выше плюс синтез; `slash_swing`, `axe_swing`, `bat_swing` — синтез с нуля; `axe_hit`, `bat_hit`, `nails_hit`, `slash_hit`, `saw_hit` — миксы из CC0-записей BigSoundBank (таблица выше).

## Повторное сведение 26.12.2026

Использованы только записи проекта из таблицы выше и собственный синтез. Таблица сохраняет историю исходников.

- В `hit_head` и `body_fall` прежние всплески заменены ударами, шагами и синтезированным шумом. Для оружия ближнего боя и `hit_flesh` использованы также `punch`, `bat_hit`, `nails_hit`, `slash_hit` и `step_dirt`.
- Пила — переработанная запись BigSoundBank, слои мотора и щелчки из `reload_uzi`, `dry_fire`. Контакт цепи — `saw_hit`, `axe_hit` и синтез.
- Голоса зомби дополнены слоями `brute_idle`, `zombie_attack` и `zombie_idle`. Выстрелы, взрывы, перезарядки и интерфейс используют слои из оружия и `crate_open`.
- Для пролома забора и попаданий использованы удары, `build_hammer` и шаги. В механизмах и радио — `gate_metal`, `crate_open`, `dry_fire`, `reload_uzi`, `hit_metal` и синтез.

- События рейда: `plane` — чистый синтез (винты, мотор, ветер). `supply_land` — `stomp`, `crate_open`, `gate_metal` и синтез. Голос Дорожника (`roadman_roar`, `roadman_far`, `roadman_idle`) — замедленные `zombie_alert`, `brute_idle` и `hit_metal` с эхом.

Новый звук добавил — допиши строку сюда. Берём только CC0 или своё: репозиторий открытый.

## Голос Вахтёра (30.12.2026)

`boss_watchman_*` собраны из файлов, которые уже есть в игре: `boss_butcher_*` (Ogrebane) и `boss_brute_*` (Darsycho), обе записи CC0.
Тон ниже, верх срезан, добавлен короткий отзвук, как из-под противогаза. Из сети ничего нового не бралось.

## Голос Седьмого и «Гвоздь» (30.12.2026)

`boss_seven_*` собраны из файлов, которые уже есть в игре: `boss_matriarch_*` и `boss_butcher_*` (Ogrebane), `boss_brute_*` (Darsycho), `boss_screamer_rage` (qubodup), все CC0. Тон ниже, добавлен отзвук пустого зала.
`shot_rail_*` — выстрел винтовки `shot_rifle_*` из игры плюс синтез (щелчок, низкий удар, звон рельсов), `rail_charge_1`, `rail_ready_1`, `rail_hold_1` — чистый синтез. Из сети ничего нового не бралось.

## Голоса Паромщика и Капитана, вода города (31.12.2026)

`boss_ferryman_*` и `boss_captain_*` собраны из файлов, которые уже есть в игре: `boss_matriarch_*` и `boss_butcher_*` (Ogrebane), `boss_brute_*` (Darsycho), `boss_seven_*` (они сами сведены из тех же записей), `acid_splash_*`, `step_water_*`. Тон ниже, добавлены клокотание, пузыри и отзвук. Пузыри, стук весла и гудок парома — чистый синтез.
`amb_flooded_city_1` — чистый синтез: плеск о стены, ветер, пузыри. Из сети ничего нового не бралось.

## Стекло колб R-7 (31.12.2026)

`glass_1`…`glass_3` — чистый синтез: треск, звон осколков, плеск. Из сети ничего не бралось.

## Голос Восьмого и звук Научного комплекса (31.12.2026)

`boss_eight_*` собраны из файлов, которые уже есть в игре: `boss_butcher_*`, `boss_matriarch_*` (Ogrebane), `boss_screamer_*`, `boss_sorvanets_*` (авторы — в таблице выше), `brute_idle_*`, `larva_idle_*`, `larva_death_*`, `spit_*`, `slash_hit_*`, `bat_hit_*`, `hit_flesh_*`, `body_fall_1`, `stomp_1`, `step_water_*`, `acid_splash_*`, `far_whisper_*`. Тон ниже, голоса наложены вразнобой, добавлен отзвук зала. Свист хлыста, пузыри, низкие удары и гул хора — синтез.
`amb_science_complex_1`, `amb_lab_deep_1`, `amb_lab_wet_1`, `amb_lab_hall_1`, `far_knock_1`…`far_knock_3` — синтез: ветер, гул ламп и вытяжки, капли, дыхание, стук в стекло; хлопки железа на площадке — `far_metal_*`. Из сети ничего нового не бралось.

## «Список Элиаса» (01.01.2027)

`flare_shot_1`, `boat_horn_1`, `dock_bell_1`, `flood_rush_1`, `net_pull_1`…`net_pull_2`, `pipe_knock_1`…`pipe_knock_3`, `loop_boat_1` — чистый синтез. Из сети ничего не бралось.

## «Семь имён» (01.01.2027)

`probe_beep_1`…`probe_beep_2` (щуп Норы) — чистый синтез. Из сети ничего не бралось.

## Звуки «Ночной смены» и «Семи имён» (01.01.2027)

`truck_start_1`, `truck_stall_1`, `truck_horn_1`, `loop_truck_1`, `gate_big_1`, `barricade_drag_1`, `wagon_knock_1`…`wagon_knock_2`, `guard_whistle_1`, `mic_on_1`, `call_name_1`, `weapon_drop_1`…`weapon_drop_2`, `apc_horn_1`, `lamp_on_1`, `tag_chain_1` — чистый синтез. Из сети ничего не бралось.
