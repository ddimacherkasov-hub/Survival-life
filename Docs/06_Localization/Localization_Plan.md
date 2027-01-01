# Локализация: шесть языков (первые три — 17.12.2026, этап 10Б; испанский, португальский и немецкий — 01.01.2027)

Решено: **свои файлы переводов поверх `Loc`** (не пакет Unity Localization — меньше риска, нет конфликтов в git, грузится сразу).

- **Русский — источник**, в `Scripts/Localization/Loc.cs` (как и раньше). Новые тексты добавляем только туда.
- **Украинский и английский** — `Assets/_Project/Resources/Localization/uk.txt` и `en.txt`: строка = `ключ<TAB>текст`, `\n` — перенос строки, `#` — комментарий. Испанский (Латинская Америка), португальский (Бразилия) и немецкий — `es.txt`, `pt.txt`, `de.txt` там же, в том же виде. Открываются в любом редакторе / Excel / Google Таблицах (как TSV).
- `Loc.Get`: текст на выбранном языке → нет перевода — русский → нет и его — ключ. У испанского, португальского и немецкого между ними стоит английский: игрок скорее поймёт его, чем русский. Пустых надписей не бывает.
- **Язык при первом запуске** — по языку устройства: украинский → uk, русский/белорусский → ru, испанский → es, португальский → pt, немецкий → de, остальные → en. Меняется в Настройки → Игра → Язык (`GameSettings.Language`, PlayerPrefs).
- Смена языка: главное меню и окно настроек перестраиваются сразу; уже открытые окна в игре — после выхода в меню.
- **Проверка:** Survival Life → Localization → **Check Translations** (сколько переведено, чего нет, где не совпадают `{0}`, лишние ключи); **Export Missing Keys** — недостающие строки с русским текстом в `Tools/Localization/missing_<язык>.txt` для перевода пачкой.
- **Новый язык:** файл `<код>.txt` с `.meta`, код в `Loc.Languages`, название языка — ключ `ui.settings.lang.<код>` во всех файлах, язык устройства — `GameSettings.SystemLanguageCode`. Дальше настройки и проверка подхватят сами. Картинки комиксов с надписями есть только русские, украинские и английские (`Loc.ArtLanguage`), остальные языки берут английские.
- **Почему эти три** (искали 01.01.2027): Бразилия и Мексика — среди первых стран по скачиваниям мобильных игр, похожую Last Day on Earth в Бразилии качают; немецкий пригодится для Steam. Следующие кандидаты — индонезийский и турецкий. Китайскому нужен другой шрифт.
- В комиксах строки сами не переносятся: держи столько же строк и примерно ту же длину, что в английском, иначе буквы станут мелкими.
- Кавычки: испанский и португальский “…”, немецкий „…“. Заглавной ẞ в шрифте нет, пиши SS.
- Шрифт (LegacyRuntime) поддерживает і, ї, є, ґ. При переходе на TextMeshPro — атлас с кириллицей и украинскими буквами.
- Множественное число почти не нужно (в игре «Патроны ×24»).

## Имена (договорённость переводов)
| RU | UA | EN |
|---|---|---|
| Вилли | Віллі | Willy |
| Бугай / Мясник / Крикун | Бугай / М'ясник / Крикун | the Brute / the Butcher / the Screamer |
| Пироман / Матка / Конферансье | Піроман / Матка / Конферансьє | the Pyro / the Matriarch / the Ringmaster |
| Сорванец | Шибеник | Rascal |
| Старый карьер | Старий кар'єр | Old Quarry |
| толстяк (зомби) | товстун | bloater |

Новые языки:
| RU | ES | PT | DE |
|---|---|---|---|
| дед | el Abuelo | o Vovô | Opa |
| рейд / вылазка | incursión / expedición | incursão / expedição | Raid / Expedition |
| Бугай / Мясник / Крикун | el Bruto / el Carnicero / la Gritona | o Bruto / o Açougueiro / a Gritadeira | der Koloss / der Metzger / die Kreischerin |
| Пироман / Матка / Конферансье | el Pirómano / la Matriarca / el Maestro de Ceremonias | o Piromaníaco / a Matriarca / o Mestre de Cerimônias | der Pyromane / die Brutmutter / der Zirkusdirektor |
| Сорванец / Вахтёр / Седьмой | el Bribón / el Vigilante / Siete | o Malandro / o Vigia / o Sete | der Halunke / der Wächter / Nummer Sieben |
| Паромщик / Капитан / Восьмой | el Barquero / el Capitán / Ocho | o Barqueiro / o Capitão / o Oito | der Fährmann / der Kapitän / Acht |
| Дорожник / Таран | el Vagabundo / el Ariete | o Andarilho / o Aríete | der Landstreicher / der Rammbock |
| ходячий / толстяк | caminante / hinchado | caminhante / inchado | Schlurfer / Fettwanst |
| рейдеры / Железная рота | saqueadores / la Compañía de Hierro | saqueadores / a Companhia de Ferro | Plünderer / die Eiserne Kompanie |
| Старый карьер / Последний рубеж | Vieja Cantera / El Último Bastión | Velha Pedreira / O Último Bastião | Alter Steinbruch / Das letzte Bollwerk |

В `location.<id>.boss_whom` испанский стоит с предлогом («al Bruto»), немецкий — в винительном падеже («den Koloss»).

Переводы — Claude; украинский вычитан носителем (ddimacherkasov-hub, 17.12.2026), 01.01.2027 поправлены ещё 109 его строк и 77 английских. Испанский, португальский и немецкий носители не читали.
